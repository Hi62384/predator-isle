using Godot;
using System;
using System.IO;
using System.Text.RegularExpressions;

namespace PredatorIsle.Animals;

/// <summary>Non-destructive rest-mesh edits. Retains triangle indices, UVs, colors, skin
/// weights and material slots. The original imported mesh is never mutated.</summary>
public static class AnimalMeshVariation
{
    public static Aabb TransformBounds(Aabb bounds, Transform3D transform)
    {
        var p=bounds.Position;var s=bounds.Size;
        var result=new Aabb(transform*p,Vector3.Zero);
        for(int i=1;i<8;i++)result=result.Expand(transform*(p+new Vector3(
            (i&1)!=0?s.X:0,(i&2)!=0?s.Y:0,(i&4)!=0?s.Z:0)));
        return result;
    }

    public static ArrayMesh? Deform(ArrayMesh source,Transform3D toModel,AnimalMorph morph,
        bool namedAppendage,float appendageScale,bool tusk=false)
    {
        // Morph-target deltas also need to be transformed to preserve expression animation.
        // Until that is supported, leave such meshes intact rather than destroying their keys.
        if(source.GetBlendShapeCount()!=0)return null;
        if(MathF.Abs(toModel.Basis.Determinant())<1e-10f)return null;
        var inverse=toModel.AffineInverse();
        var partBounds=TransformBounds(source.GetAabb(),toModel);
        var center=partBounds.GetCenter();
        var sideExtent=morph.LongZ?partBounds.Size.X:partBounds.Size.Z;
        var bodyCenter=morph.Bounds.GetCenter();
        float middle=morph.LongZ?bodyCenter.X:bodyCenter.Z;
        float low=morph.LongZ?partBounds.Position.X:partBounds.Position.Z;
        bool paired=low<middle&&low+sideExtent>middle&&sideExtent>.2f*(morph.LongZ?morph.Bounds.Size.X:morph.Bounds.Size.Z);
        Vector3 Map(Vector3 v)
        {
            var p=toModel*v;
            if(namedAppendage)
            {
                // Preserve the attachment plane. Paired antlers/horns expand about
                // their own side, rather than pulling both roots away from the skull.
                float baseY=tusk?partBounds.End.Y:partBounds.Position.Y;
                var anchor=new Vector3(center.X,baseY,center.Z);
                if(paired)
                {
                    float side=morph.LongZ?p.X:p.Z;
                    float w=Math.Clamp((side-middle)/Math.Max(sideExtent*.10f,.00001f)*.5f+.5f,0,1);
                    w=w*w*(3-2*w);
                    float sideCenter=Mathf.Lerp((low+middle)*.5f,(middle+low+sideExtent)*.5f,w);
                    if(morph.LongZ)anchor.X=sideCenter;else anchor.Z=sideCenter;
                }
                float t=Math.Clamp(MathF.Abs(p.Y-baseY)/Math.Max(partBounds.Size.Y*.28f,.00001f),0,1);
                float fade=t*t*(3-2*t);
                p=AnimalMorph.Appendage(p,anchor,1+(appendageScale-1)*fade);
            }
            else p=morph.Map(p);
            return inverse*p;
        }

        var result=new ArrayMesh{ResourceName=source.ResourceName+" (animal variation)"};
        float step=Math.Max(source.GetAabb().Size.Length()*.0001f,.000001f);
        var dx=new Vector3(step,0,0);var dy=new Vector3(0,step,0);var dz=new Vector3(0,0,step);
        for(int s=0;s<source.GetSurfaceCount();s++)
        {
            var arrays=source.SurfaceGetArrays(s);
            var points=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var normals=arrays[(int)Mesh.ArrayType.Normal].VariantType==Variant.Type.Nil?Array.Empty<Vector3>():arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            var tangents=arrays[(int)Mesh.ArrayType.Tangent].VariantType==Variant.Type.Nil?Array.Empty<float>():arrays[(int)Mesh.ArrayType.Tangent].AsFloat32Array();
            bool normalValid=normals.Length==points.Length,tangentValid=tangents.Length==points.Length*4;
            for(int i=0;i<points.Length;i++)
            {
                var v=points[i];
                if(normalValid||tangentValid)
                {
                    // Jacobian of the continuous map, evaluated in the original mesh frame.
                    var j=new Basis((Map(v+dx)-Map(v-dx))/(2*step),
                        (Map(v+dy)-Map(v-dy))/(2*step),(Map(v+dz)-Map(v-dz))/(2*step));
                    if(MathF.Abs(j.Determinant())>1e-6f)
                    {
                        if(normalValid)
                        {
                            var n=(j.Inverse().Transposed()*normals[i]).Normalized();
                            if(n.IsFinite()&&n.LengthSquared()>.1f)normals[i]=n;
                        }
                        if(tangentValid)
                        {
                            int t=i*4;var tangent=j*new Vector3(tangents[t],tangents[t+1],tangents[t+2]);
                            if(normalValid)tangent-=normals[i]*tangent.Dot(normals[i]);
                            tangent=tangent.Normalized();
                            if(tangent.IsFinite()&&tangent.LengthSquared()>.1f)
                            {tangents[t]=tangent.X;tangents[t+1]=tangent.Y;tangents[t+2]=tangent.Z;}
                        }
                    }
                }
                points[i]=Map(v);
            }
            arrays[(int)Mesh.ArrayType.Vertex]=points;
            if(normalValid)arrays[(int)Mesh.ArrayType.Normal]=normals;
            if(tangentValid)arrays[(int)Mesh.ArrayType.Tangent]=tangents;
            // Keep custom-channel encodings and eight-weight skin layout, not the
            // source compression/version flags (Godot rebuilds those).
            var flags=(Mesh.ArrayFormat)((ulong)source.SurfaceGetFormat(s)&((0xfffUL<<13)|(1UL<<27)));
            result.AddSurfaceFromArrays(source.SurfaceGetPrimitiveType(s),arrays,
                new Godot.Collections.Array<Godot.Collections.Array>(),new Godot.Collections.Dictionary(),flags);
            result.SurfaceSetName(s,source.SurfaceGetName(s));
            result.SurfaceSetMaterial(s,source.SurfaceGetMaterial(s));
        }
        return result;
    }
}

/// <summary>Conservative material routing: replace only a compatible authored coat
/// atlas, never eyes, teeth, claws, horns, transparent fur cards or wing membranes.</summary>
public static class AnimalAppearance
{
    private static string Key(string s)=>Regex.Replace(s.ToLowerInvariant(),"[^a-z0-9]","");
    private static bool Any(string s,params string[] words)
    {foreach(var word in words)if(s.Contains(word,StringComparison.Ordinal))return true;return false;}

    public static bool IsAppendage(string name)
    {
        foreach(string part in name.Split('/'))
        {
            string s=Key(part);
            if(Any(s,"antler","horn","tusk")&&!Any(s,"body","coat","fur","skin","head"))return true;
        }
        return false;
    }

    public static bool IsCoat(AnimalSpecies species,string meshName,BaseMaterial3D material,out bool atlasCompatible)
    {
        string mat=Key(material.ResourceName);
        string texture=material.AlbedoTexture==null?"":Key(material.AlbedoTexture.ResourceName+" "+Path.GetFileNameWithoutExtension(material.AlbedoTexture.ResourcePath));
        string mesh=Key(meshName);
        string identity=mat+" "+texture;
        atlasCompatible=false;
        if(Any(identity,"eye","teeth","tooth","tongue","mouth","gum","claw","hoof","horn","antler","tusk",
            "fang","mandible","wingalpha","wingrgba","membrane","accessory","whisker"))return false;
        if(Any(identity,"mane","furcard","tuft"))return true; // Tint only, keep alpha-bearing fur atlas.
        if(Any(mesh,"eye","teeth","tooth","tongue","mouth","claw","hoof","antler","tusk","fang","whisker")&&
            !Any(mesh,"body","coat","skin","main"))return false;
        if(IsAppendage(meshName))return false;
        // Avoid assigning a high-resolution atlas to a differently unwrapped LOD.
        if(Any(identity+mesh,"lod1","lod2","lod3","lod4"))return false;
        for(int i=1;i<species.Patterns.Length;i++)
        {
            string stem=Key(Path.GetFileNameWithoutExtension(species.Patterns[i].File));
            if(stem.Length>=5&&(texture.Contains(stem,StringComparison.Ordinal)||mat.Contains(stem,StringComparison.Ordinal)))
            {atlasCompatible=material.AlbedoTexture!=null;return true;}
        }
        // Embedded textures can be renamed by Blender's glTF exporter. A named,
        // opaque textured body/skin/coat is a candidate; do not guess on generic materials.
        bool tagged=Any(identity,"body","coat","hide","skin","shortfur","basecolor","albedo")||
            Any(mat,"fur","pelt","carapace","shell","scales")||Any(mesh,"body","coat","hide","skin","carapace");
        if(!tagged)return false;
        if(material.Transparency!=BaseMaterial3D.TransparencyEnum.Disabled)
            return Any(identity,"coat","fur","pelt","shortfur"); // Tint only; retain alpha texture.
        atlasCompatible=material.AlbedoTexture!=null&&(Any(identity,"body","coat","hide","skin","shortfur","carapace","shell","scales")||
            Any(mesh,"body","coat","hide","skin","carapace"));
        return true;
    }

    public static Material Variant(BaseMaterial3D original,Color tint,Texture2D? pattern)
    {
        var copy=(BaseMaterial3D)original.Duplicate();
        var c=original.AlbedoColor;
        copy.AlbedoColor=new Color(c.R*tint.R,c.G*tint.G,c.B*tint.B,c.A);
        if(pattern!=null)copy.AlbedoTexture=pattern;
        return copy;
    }
}

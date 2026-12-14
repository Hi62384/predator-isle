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
        bool namedAppendage,float appendageScale,bool tusk=false,
        AnimalRegionPattern region=AnimalRegionPattern.None,Func<int,bool>? regionSurface=null,
        Func<int,bool>? retainVertexColors=null)
    {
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

        var result=new ArrayMesh{ResourceName=source.ResourceName+" (animal variation)",
            BlendShapeMode=source.BlendShapeMode};
        int shapeCount=source.GetBlendShapeCount();
        bool relative=source.BlendShapeMode==Mesh.BlendShapeMode.Relative;
        for(int k=0;k<shapeCount;k++)result.AddBlendShape(source.GetBlendShapeName(k));
        float step=Math.Max(source.GetAabb().Size.Length()*.0001f,.000001f);
        var dx=new Vector3(step,0,0);var dy=new Vector3(0,step,0);var dz=new Vector3(0,0,step);
        Basis Jacobian(Vector3 v)=>new((Map(v+dx)-Map(v-dx))/(2*step),
            (Map(v+dy)-Map(v-dy))/(2*step),(Map(v+dz)-Map(v-dz))/(2*step));
        Vector3 Normal(Basis j,Vector3 n)
        {
            if(MathF.Abs(j.Determinant())<=1e-6f)return n;
            var mapped=(j.Inverse().Transposed()*n).Normalized();
            return mapped.IsFinite()&&mapped.LengthSquared()>.1f?mapped:n;
        }
        Vector3 Tangent(Basis j,Vector3 t,Vector3? n)
        {
            var mapped=j*t;
            if(n is Vector3 normal)mapped-=normal*mapped.Dot(normal);
            mapped=mapped.Normalized();
            return mapped.IsFinite()&&mapped.LengthSquared()>.1f?mapped:t;
        }
        for(int s=0;s<source.GetSurfaceCount();s++)
        {
            using var arrays=source.SurfaceGetArrays(s);
            var original=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var originalNormals=Vectors(arrays,Mesh.ArrayType.Normal);
            var originalTangents=Floats(arrays,Mesh.ArrayType.Tangent);
            bool normalValid=originalNormals.Length==original.Length,tangentValid=originalTangents.Length==original.Length*4;
            if(original.Length==0||(!normalValid&&originalNormals.Length!=0)||(!tangentValid&&originalTangents.Length!=0))return null;
            var points=new Vector3[original.Length];
            var normals=(Vector3[])originalNormals.Clone();
            var tangents=(float[])originalTangents.Clone();
            for(int i=0;i<points.Length;i++)
            {
                var v=original[i];points[i]=Map(v);
                if(!points[i].IsFinite())return null;
                if(normalValid||tangentValid)
                {
                    var j=Jacobian(v);
                    if(normalValid)normals[i]=Normal(j,originalNormals[i]);
                    if(tangentValid)
                    {
                        int t=i*4;
                        var tangent=Tangent(j,new Vector3(originalTangents[t],originalTangents[t+1],originalTangents[t+2]),
                            normalValid?normals[i]:null);
                        tangents[t]=tangent.X;tangents[t+1]=tangent.Y;tangents[t+2]=tangent.Z;
                    }
                }
            }
            // Transform absolute shape endpoints, then convert back to the imported
            // blend mode. Relative vertex deltas must not be mapped as world positions.
            // This preserves facial/mouth expressions and animation track names.
            using var originalShapes=source.SurfaceGetBlendShapeArrays(s);
            if(originalShapes.Count!=shapeCount)return null;
            using var shapes=new Godot.Collections.Array<Godot.Collections.Array>();
            for(int k=0;k<shapeCount;k++)
            {
                using var shape=originalShapes[k];
                var v=Vectors(shape,Mesh.ArrayType.Vertex);
                var n=Vectors(shape,Mesh.ArrayType.Normal);
                var t=Floats(shape,Mesh.ArrayType.Tangent);
                if(v.Length!=points.Length||(normalValid&&n.Length!=points.Length)||
                    (tangentValid&&t.Length!=points.Length*4))return null;
                for(int i=0;i<v.Length;i++)
                {
                    var endpoint=relative?original[i]+v[i]:v[i];
                    var mapped=Map(endpoint);
                    if(!mapped.IsFinite())return null;
                    v[i]=relative?mapped-points[i]:mapped;
                    if(normalValid||tangentValid)
                    {
                        var j=Jacobian(endpoint);
                        Vector3? mappedNormal=null;
                        if(normalValid)
                        {
                            var endpointNormal=relative?originalNormals[i]+n[i]:n[i];
                            mappedNormal=Normal(j,endpointNormal.Normalized());
                            n[i]=relative?mappedNormal.Value-normals[i]:mappedNormal.Value;
                        }
                        if(tangentValid)
                        {
                            int q=i*4;
                            var sourceTangent=new Vector3(originalTangents[q],originalTangents[q+1],originalTangents[q+2]);
                            var endpointTangent=new Vector3(t[q],t[q+1],t[q+2]);
                            if(relative)endpointTangent+=sourceTangent;
                            var transformed=Tangent(j,endpointTangent,mappedNormal);
                            if(relative)transformed-=new Vector3(tangents[q],tangents[q+1],tangents[q+2]);
                            t[q]=transformed.X;t[q+1]=transformed.Y;t[q+2]=transformed.Z;
                        }
                    }
                }
                using var output=new Godot.Collections.Array();
                output.Resize((int)Mesh.ArrayType.Max);
                output[(int)Mesh.ArrayType.Vertex]=v;
                if(normalValid)output[(int)Mesh.ArrayType.Normal]=n;
                if(tangentValid)output[(int)Mesh.ArrayType.Tangent]=t;
                shapes.Add(output);
            }
            if(region!=AnimalRegionPattern.None&&regionSurface?.Invoke(s)==true)
            {
                var slot=(int)Mesh.ArrayType.Color;
                var existing=arrays[slot].VariantType==Variant.Type.Nil?Array.Empty<Color>():arrays[slot].AsColorArray();
                bool preserve=retainVertexColors?.Invoke(s)==true&&existing.Length==points.Length;
                var colors=new Color[points.Length];
                for(int i=0;i<points.Length;i++)
                {
                    Color c=preserve?existing[i]:Colors.White;
                    float shade=AnimalRegionalCoat.Shade(morph,region,toModel*original[i]);
                    colors[i]=new Color(c.R*shade,c.G*shade,c.B*shade,c.A);
                }
                arrays[slot]=colors;
            }
            arrays[(int)Mesh.ArrayType.Vertex]=points;
            if(normalValid)arrays[(int)Mesh.ArrayType.Normal]=normals;
            if(tangentValid)arrays[(int)Mesh.ArrayType.Tangent]=tangents;
            // Keep custom-channel encodings and eight-weight skin layout, not the
            // source compression/version flags (Godot rebuilds those).
            var flags=(Mesh.ArrayFormat)((ulong)source.SurfaceGetFormat(s)&((0xfffUL<<13)|(1UL<<27)));
            result.AddSurfaceFromArrays(source.SurfaceGetPrimitiveType(s),arrays,shapes,
                new Godot.Collections.Dictionary(),flags);
            if(result.GetSurfaceCount()!=s+1)return null;
            result.SurfaceSetName(s,source.SurfaceGetName(s));
            result.SurfaceSetMaterial(s,source.SurfaceGetMaterial(s));
        }
        return result;
    }
    private static Vector3[] Vectors(Godot.Collections.Array arrays,Mesh.ArrayType slot) =>
        arrays[(int)slot].VariantType==Variant.Type.Nil?Array.Empty<Vector3>():arrays[(int)slot].AsVector3Array();
    private static float[] Floats(Godot.Collections.Array arrays,Mesh.ArrayType slot) =>
        arrays[(int)slot].VariantType==Variant.Type.Nil?Array.Empty<float>():arrays[(int)slot].AsFloat32Array();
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

    public static Material Variant(BaseMaterial3D original,Color tint,Texture2D? pattern,bool regional=false)
    {
        var copy=(BaseMaterial3D)original.Duplicate();
        var c=original.AlbedoColor;
        copy.AlbedoColor=new Color(c.R*tint.R,c.G*tint.G,c.B*tint.B,c.A);
        if(pattern!=null)copy.AlbedoTexture=pattern;
        if(regional)copy.VertexColorUseAsAlbedo=true;
        return copy;
    }
}

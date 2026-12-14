using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using PredatorIsle.Animals;

namespace PredatorIsle.Checks;

/// <summary>Source-independent regression tests plus opt-in real Blender asset checks.</summary>
public partial class AnimalLabChecks : Node
{
    private int count;
    private void Require(bool value,string reason)
    {count++;if(!value)throw new InvalidOperationException(reason);}
    private static bool Close(float a,float b,float epsilon=.0001f)=>MathF.Abs(a-b)<=epsilon;

    public override void _Ready()
    {
        try
        {
            Recipes();
            MeshAndRig();
            BlendShapes();
            RegionalCoat();
            if(OS.GetCmdlineUserArgs().Contains("real-assets")){RealAssets(false);LabIntegration();}
            if(OS.GetCmdlineUserArgs().Contains("all-assets")){RealAssets(true);LabIntegration();}
            GD.Print($"ANIMAL_LAB_PASS {count} checks");
            GetTree().CallDeferred(SceneTree.MethodName.Quit,0);
        }
        catch(Exception error)
        {
            GD.PushError(error.ToString());GetTree().CallDeferred(SceneTree.MethodName.Quit,1);
        }
    }
    private void Recipes()
    {
        Require(AnimalCatalog.All.Length>=30,"Catalog did not include existing animal diversity.");
        Require(AnimalCatalog.All.Select(x=>x.Model).Distinct().Count()==AnimalCatalog.All.Length,"Duplicate model identity.");
        foreach(var s in AnimalCatalog.All)
        {
            Require(s.ReferenceSize>0&&s.ReferenceMass>0&&s.ReferenceSpeed>0&&s.Patterns.Length>=1,"Invalid reference profile: "+s.Name);
            var defaults=AnimalRecipe.Default(s);
            var basic=defaults.Stats(s);
            var large=(defaults with{Size=s.ReferenceSize*1.5f}).Stats(s);
            Require(Close(large.MassKg/basic.MassKg,3.375f)&&large.Health>basic.Health&&large.RelativeStrength>basic.RelativeStrength,"Size does not affect allometry.");
            var heavy=(defaults with{Condition=1.15f}).Stats(s);
            Require(heavy.MassKg>basic.MassKg&&heavy.SpeedMps<basic.SpeedMps,"Condition should change mass and speed.");
            var invalid=(defaults with{Size=float.NaN,Condition=10,Horns=10,Pattern=-5,Tone=100}).Constrained(s);
            Require(invalid.Size==s.ReferenceSize&&invalid.Condition<=1.25f&&invalid.Pattern==0&&invalid.Tone==1&&invalid.Horns<=1.3f,"Invalid recipe is not clamped.");
            var seeds=new HashSet<AnimalRecipe>();var patterns=new HashSet<int>();
            for(int seed=-25;seed<75;seed++)
            {
                var r=AnimalRecipe.Randomized(s,seed);
                Require(r==AnimalRecipe.Randomized(s,seed)&&r==r.Constrained(s),"Seed is not reproducible or bounded.");
                seeds.Add(r);patterns.Add(r.Pattern);
                var tint=r.Tint(s);
                Require(tint.R>=.45f&&tint.G>=.45f&&tint.B>=.4f&&tint.R<=1&&tint.G<=1&&tint.B<=1&&tint.A==1,"Unnatural tint range.");
                var st=r.Stats(s);
                Require(float.IsFinite(st.MassKg)&&st.MassKg>0&&st.SpeedMps>0&&st.Stamina>0,"Invalid derived stats.");
                if(!s.Horns)Require(r.Horns==1,"Horn variation applied to hornless animal.");
            }
            Require(seeds.Count==100&&patterns.Count==s.Patterns.Length,"Seed variation lacks diversity: "+s.Name);
        }
        var wolf=AnimalCatalog.All[0];
        Require(wolf.Patterns.All(p=>!p.Name.Contains("white",StringComparison.OrdinalIgnoreCase)&&!p.Name.Contains("arctic",StringComparison.OrdinalIgnoreCase)),"Forest wolf uses an arctic pattern.");
        var bounds=new Aabb(new Vector3(-1,0,-2),new Vector3(2,2,4));
        var morph=new AnimalMorph(bounds,AnimalBody.Quadruped,1.2f,1.1f);
        var a=new Vector3(.7f,1.2f,0);var b=new Vector3(-.7f,1.2f,0);
        Require(morph.Map(a).X>a.X&&Close(morph.Map(a).X,-morph.Map(b).X),"Torso shape lacks symmetric girth.");
        Require(morph.Map(new Vector3(.3f,1,2))==new Vector3(.3f,1,2),"Tail/head boundary moved.");
        Require(morph.Map(new Vector3(.5f,0,-1))==new Vector3(.5f,0,-1),"Foot boundary moved.");
        Require(new AnimalMorph(bounds,AnimalBody.Quadruped,1,1).Map(a)==a,"Default morph changes source.");
        var anchor=new Vector3(1,1,1);
        Require(AnimalMorph.Appendage(anchor,anchor,1.3f)==anchor&&Close(AnimalMorph.Appendage(anchor+Vector3.Up,anchor,1.3f).Y,2.3f),"Horn anchor is not preserved.");
    }

    private static ArrayMesh FixtureMesh()
    {
        var arrays=new Godot.Collections.Array();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=new Vector3[]{
            new(-1,0,-2),new(1,0,-2),new(-1,2,2),new(1,2,2),
            new(.7f,1.2f,0),new(.8f,1.2f,.2f),new(.7f,1.5f,.1f)};
        arrays[(int)Mesh.ArrayType.Normal]=Enumerable.Repeat(Vector3.Up,7).ToArray();
        arrays[(int)Mesh.ArrayType.Tangent]=Enumerable.Range(0,7).SelectMany(_=>new[]{1f,0f,0f,1f}).ToArray();
        arrays[(int)Mesh.ArrayType.TexUV]=new Vector2[]{new(0,0),new(1,0),new(0,1),new(1,1),new(.4f,.4f),new(.5f,.4f),new(.4f,.6f)};
        arrays[(int)Mesh.ArrayType.Index]=new[]{0,2,1,1,2,3,4,5,6};
        var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        mesh.SurfaceSetName(0,"Body");
        using var img=Image.CreateEmpty(4,4,false,Image.Format.Rgba8);img.Fill(new Color(.45f,.4f,.35f));
        var tex=ImageTexture.CreateFromImage(img);tex.ResourceName="Gray_Timber_Albedo";
        mesh.SurfaceSetMaterial(0,new StandardMaterial3D{ResourceName="Wolf body coat",AlbedoTexture=tex,Roughness=.8f});
        return mesh;
    }

    private void BlendShapes()
    {
        var vertices=new Vector3[]{new(-1,0,-2),new(1,2,2),new(.7f,1.2f,0)};
        var bounds=new Aabb(new Vector3(-1,0,-2),new Vector3(2,2,4));
        var morph=new AnimalMorph(bounds,AnimalBody.Quadruped,1.2f,1);
        foreach(var mode in new[]{Mesh.BlendShapeMode.Relative,Mesh.BlendShapeMode.Normalized})
        {
            bool relative=mode==Mesh.BlendShapeMode.Relative;
            using var arrays=new Godot.Collections.Array();arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex]=vertices;
            var delta=new Vector3(.12f,.03f,0);
            using var target=new Godot.Collections.Array();target.Resize((int)Mesh.ArrayType.Max);
            target[(int)Mesh.ArrayType.Vertex]=relative?new[]{Vector3.Zero,Vector3.Zero,delta}:
                new[]{vertices[0],vertices[1],vertices[2]+delta};
            using var shapes=new Godot.Collections.Array<Godot.Collections.Array>();shapes.Add(target);
            var mesh=new ArrayMesh{BlendShapeMode=mode};mesh.AddBlendShape("Expression");
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays,shapes);
            var deformed=AnimalMeshVariation.Deform(mesh,Transform3D.Identity,morph,false,1);
            Require(deformed!=null,"Shape-bearing mesh was rejected.");
            Require(deformed!.GetBlendShapeCount()==1&&deformed.GetBlendShapeName(0).ToString()=="Expression"&&
                deformed.BlendShapeMode==mode,"Shape mode/name was lost.");
            using var bakedArrays=deformed.SurfaceGetArrays(0);
            using var bakedShapes=deformed.SurfaceGetBlendShapeArrays(0);
            var basePoints=bakedArrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            using var shape=bakedShapes[0];
            var targetPoints=shape[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var endpoint=relative?basePoints[2]+targetPoints[2]:targetPoints[2];
            Require(endpoint.DistanceTo(morph.Map(vertices[2]+delta))<.0001f,"Morph target endpoint did not follow anatomy.");
            Require(basePoints[2].DistanceTo(morph.Map(vertices[2]))<.0001f,"Base vertex did not follow anatomy.");
            using var originalShapes=mesh.SurfaceGetBlendShapeArrays(0);
            using var originalShape=originalShapes[0];
            Require(originalShape[(int)Mesh.ArrayType.Vertex].AsVector3Array()[2].DistanceTo(relative?delta:vertices[2]+delta)<.0001f,
                "Original expression mutated.");
        }
    }

    private void RegionalCoat()
    {
        var s=AnimalCatalog.All.Single(x=>x.Name=="Brown bear");
        Require(s.Patterns.Count(p=>p.Region!=AnimalRegionPattern.None)>=2,"Missing fallback coat patterns.");
        var original=FixtureMesh();
        var morph=new AnimalMorph(original.GetAabb(),AnimalBody.Quadruped,1,1);
        float shade=AnimalRegionalCoat.Shade(morph,AnimalRegionPattern.Saddle,new Vector3(0,1.75f,0));
        Require(shade<.85f&&shade>=.7f,"Saddle has no meaningful bounded contrast.");
        Require(AnimalRegionalCoat.Shade(morph,AnimalRegionPattern.Saddle,new Vector3(0,1.75f,2))==1,"Saddle shades head/tail boundary.");
        var changed=AnimalMeshVariation.Deform(original,Transform3D.Identity,morph,false,1,false,
            AnimalRegionPattern.Saddle,_=>true);
        Require(changed!=null,"Regional coat failed to build.");
        using var source=original.SurfaceGetArrays(0);
        using var result=changed!.SurfaceGetArrays(0);
        Require(source[(int)Mesh.ArrayType.Vertex].AsVector3Array().SequenceEqual(result[(int)Mesh.ArrayType.Vertex].AsVector3Array()),
            "Coat-only pattern displaced mesh.");
        var colors=result[(int)Mesh.ArrayType.Color].AsColorArray();
        Require(colors.Length==7&&colors.Any(c=>c.R<.99f)&&colors.All(c=>c.R>=.7f&&c.A==1),
            "Coat-only pattern is missing or out of range.");
        var mat=(BaseMaterial3D)original.SurfaceGetMaterial(0)!;
        var variant=(BaseMaterial3D)AnimalAppearance.Variant(mat,Colors.White,null,true);
        Require(variant.VertexColorUseAsAlbedo&&!mat.VertexColorUseAsAlbedo&&variant.AlbedoTexture==mat.AlbedoTexture,
            "Regional coat altered original texture/material.");
    }

    private void MeshAndRig()
    {
        var wolf=AnimalCatalog.All[0];
        var original=FixtureMesh();
        var source=original.SurfaceGetArrays(0);
        var originalVertices=source[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var morph=new AnimalMorph(original.GetAabb(),AnimalBody.Quadruped,1.2f,1.1f);
        var changed=AnimalMeshVariation.Deform(original,Transform3D.Identity,morph,false,1);
        Require(changed!=null,"Compatible mesh failed deformation.");
        var result=changed!.SurfaceGetArrays(0);
        var points=result[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        Require(points.Length==originalVertices.Length&&!points.SequenceEqual(originalVertices),"No geometry change.");
        Require(result[(int)Mesh.ArrayType.Index].AsInt32Array().SequenceEqual(source[(int)Mesh.ArrayType.Index].AsInt32Array()),"Topology changed.");
        Require(result[(int)Mesh.ArrayType.TexUV].AsVector2Array().SequenceEqual(source[(int)Mesh.ArrayType.TexUV].AsVector2Array()),"UVs changed.");
        Require(result[(int)Mesh.ArrayType.Normal].AsVector3Array().All(n=>n.IsFinite()&&Close(n.Length(),1,.02f)),"Invalid transformed normals.");
        Require(result[(int)Mesh.ArrayType.Tangent].AsFloat32Array().All(float.IsFinite),"Invalid transformed tangents.");
        Require(original.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array().SequenceEqual(originalVertices),"Original mesh mutated.");
        Require(changed.SurfaceGetMaterial(0)==original.SurfaceGetMaterial(0),"Original material slot lost.");
        var material=(BaseMaterial3D)original.SurfaceGetMaterial(0)!;
        Require(AnimalAppearance.IsCoat(wolf,"Body",material,out bool compatible)&&compatible,"Authored atlas not recognized.");
        var eye=new StandardMaterial3D{ResourceName="Wolf eye albedo",AlbedoTexture=material.AlbedoTexture};
        Require(!AnimalAppearance.IsCoat(wolf,"Eye",eye,out _),"Eye must never be recolored.");
        Require(AnimalAppearance.IsAppendage("Head/Antler_L")&&!AnimalAppearance.IsAppendage("Head/HornedBody"),"Named appendage routing failed.");
        var variant=(BaseMaterial3D)AnimalAppearance.Variant(material,new Color(.6f,.6f,.6f),null);
        Require(variant!=material&&variant.AlbedoColor.R<material.AlbedoColor.R&&variant.AlbedoTexture==material.AlbedoTexture&&Close(variant.Roughness,material.Roughness),"Material clone lost source detail or altered original.");

        var model=new Node3D{Name="AnimalFixture"};
        model.AddChild(new MeshInstance3D{Name="Body_LOD0",Mesh=original});
        model.AddChild(new MeshInstance3D{Name="Body_LOD1",Mesh=original});
        var skeleton=new Skeleton3D{Name="Skeleton"};model.AddChild(skeleton);
        skeleton.AddBone("root");skeleton.AddBone("front_leg_L");skeleton.AddBone("front_leg_R");
        skeleton.SetBoneParent(1,0);skeleton.SetBoneParent(2,0);
        skeleton.SetBoneRest(1,new Transform3D(Basis.Identity,new Vector3(-.5f,.8f,-1)));
        skeleton.SetBoneRest(2,new Transform3D(Basis.Identity,new Vector3(.5f,.8f,-1)));
        skeleton.ResetBonePoses();
        var preview=new AnimalPreview();AddChild(preview);
        Require(preview.Attach(wolf,model,out var error),error);
        Require(preview.MeshCount==1&&preview.LimbBones==2,"LOD filtering or named limb recognition failed.");
        var recipe=AnimalRecipe.Default(wolf) with{Condition=1.2f,Limbs=1.1f,Tone=-.5f};
        preview.Apply(recipe);
        Require(preview.ModifiedMeshes==1&&preview.TintedSurfaces==1,"Preview integration did not apply variation.");
        Require(Close(skeleton.GetBonePoseScale(1).X,1.1f),"Rig proportion not applied.");
        var firstMesh=model.GetNode<MeshInstance3D>("Body_LOD0").Mesh!;
        var firstVerts=firstMesh.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        preview.Apply(recipe with{Condition=.88f});
        preview.Apply(recipe);
        Require(model.GetNode<MeshInstance3D>("Body_LOD0").Mesh!.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array().SequenceEqual(firstVerts),"Repeated edits accumulated deformation.");
        Require(preview.SupportsMotion(AnimalMotion.Walk)&&!preview.SupportsMotion(AnimalMotion.Flight),"Rig motion options are not appropriate.");
        preview.SetMotion(AnimalMotion.Walk);
        preview.SetMotionParameters(1.3f,.85f);
        var animation=preview.BakeMotion();
        Require(animation!=null&&animation.GetTrackCount()==2&&animation.LoopMode==Animation.LoopModeEnum.Linear,"Walk baking failed.");
        Require(Close(animation!.Length,1/AnimalRigPreview.CycleRate(wolf,recipe,AnimalMotion.Walk,1.3f)),"Baked length diverges from preview.");
        for(int track=0;track<animation.GetTrackCount();track++)
        {
            int keys=animation.TrackGetKeyCount(track);
            Require(keys>=9&&animation.TrackGetKeyTime(track,0)==0&&Close((float)animation.TrackGetKeyTime(track,keys-1),animation.Length),"Baked loop timing invalid.");
            Require(animation.TrackGetKeyValue(track,0).AsQuaternion().IsEqualApprox(animation.TrackGetKeyValue(track,keys-1).AsQuaternion()),"Animation loop does not close.");
        }
        preview._Process(.2);
        Require(skeleton.GetBonePoseRotation(1)!=skeleton.GetBonePoseRotation(2),"Walk limbs do not alternate.");
        preview.SetMotion(AnimalMotion.Rest);
        Require(skeleton.GetBonePoseRotation(1).IsEqualApprox(Quaternion.Identity),"Rest does not restore baseline rotation.");
        preview.Apply(AnimalRecipe.Default(wolf));
        Require(model.GetNode<MeshInstance3D>("Body_LOD0").Mesh==original,"Reset does not restore original mesh.");
        Require(Close(preview.PreviewBounds.Position.Y,0,.001f)&&Close(preview.PreviewBounds.Size.Z,wolf.ReferenceSize,.001f),"Preview grounding/size normalization failed.");
        RemoveChild(preview);preview.Free();
    }

    private void LabIntegration()
    {
        var packed=ResourceLoader.Load<PackedScene>("res://scenes/labs/procedural_animal_lab.tscn");
        Require(packed!=null,"Standalone lab scene is missing.");
        var lab=packed!.Instantiate<ProceduralAnimalLab>();AddChild(lab);
        Require(lab.ActivePreview!=null,"Default lab failed to import the forest wolf.");
        var r=AnimalRecipe.Randomized(AnimalCatalog.All[0],42);
        lab.SetRecipe(r,true);
        Require(lab.CurrentRecipe==r&&lab.ActivePreview!.MeshCount>0,"Lab seed controls did not reach the preview.");
        lab.SelectSpecies(4);
        Require(lab.ActivePreview!=null&&Close(lab.CurrentRecipe.Size,AnimalCatalog.All[4].ReferenceSize),"Species selection failed to rebuild the lab preview.");
        RemoveChild(lab);lab.Free();
    }

    private void RealAssets(bool all)
    {
        var selected=all?AnimalCatalog.All:AnimalCatalog.All.Where(s=>s.Name is "Forest wolf" or "White-tailed deer" or "Corn snake" or "Wolf spider").ToArray();
        int animated=0;
        var failures=new List<string>();
        foreach(var s in selected)
        {
            var preview=new AnimalPreview();AddChild(preview);
            try
            {
                Require(preview.Load(s,out var error),s.Name+": "+error);
                var r=AnimalRecipe.Default(s) with{Condition=1.1f,Limbs=1.08f,Horns=1.15f,Tone=-.5f};
                preview.Apply(r);
                Require(preview.MeshCount>0&&preview.PreviewBounds.Size.IsFinite()&&preview.PreviewBounds.Size.Length()>0,"Invalid real preview: "+s.Name);
                Require(preview.TintedSurfaces>0,"No coat surface recognized: "+s.Name);
                int covered=0;
                for(int pattern=1;pattern<s.Patterns.Length;pattern++)
                {
                    preview.Apply(r with{Pattern=pattern});
                    if(preview.PatternSurfaces==0)
                        failures.Add(s.Name+" pattern "+s.Patterns[pattern].Name+" did not reach a compatible surface.");
                    else covered++;
                }
                foreach(var motion in Enum.GetValues<AnimalMotion>())
                {
                    if(motion==AnimalMotion.Rest||!preview.SupportsMotion(motion))continue;
                    animated++;
                    preview.SetMotion(motion);preview._Process(.15);
                    var clip=preview.BakeMotion();
                    Require(clip!=null&&clip.GetTrackCount()>0,"Supported animation could not be baked: "+s.Name+" "+motion);
                }
                GD.Print($"ANIMAL_REAL {s.Name}: meshes={preview.MeshCount}; shaped={preview.ModifiedMeshes}; patterns={covered}/{s.Patterns.Length-1}; rig={preview.AnimationBones}; {preview.Warning}");
                if(covered!=s.Patterns.Length-1||preview.ModifiedMeshes==0||preview.AnimationBones==0)
                    GD.Print("ANIMAL_ASSET_DIAGNOSTICS "+s.Name+" "+preview.AssetDiagnostics());
            }
            catch(Exception error)
            {
                failures.Add(s.Name+": "+error.Message);
                GD.Print("ANIMAL_ASSET_DIAGNOSTICS "+s.Name+" "+preview.AssetDiagnostics());
            }
            finally{RemoveChild(preview);preview.Free();}
        }
        Require(animated>0,"No real asset exposed a recognized animation rig.");
        Require(failures.Count==0,string.Join("\n",failures));
    }
}

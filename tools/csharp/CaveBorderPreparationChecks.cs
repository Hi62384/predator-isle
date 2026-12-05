using Godot;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Native border oracle plus actual staging-owner handoff/retirement.</summary>
internal static class CaveBorderPreparationChecks
{
    internal static void Run(Node parent,Action<bool,string> require)
    {
        using var shader=new Shader{Code="shader_type spatial; uniform sampler2D cave_surface_payload; void fragment(){ALBEDO=vec3(0.5);}"};
        using var image=Image.CreateEmpty(1,1,false,Image.Format.Rgba8);
        using var texture=ImageTexture.CreateFromImage(image);
        using var ground=new ShaderMaterial{Shader=shader};ground.SetShaderParameter("cave_surface_payload",texture);
        using var interior=new StandardMaterial3D();
        var meshes=new List<ArrayMesh>();var owner=new Node3D();parent.AddChild(owner);
        var terrain=new ChunkTerrain();using var cut=new CaveSurfaceTransaction();
        int comparisons=0;
        try
        {
            foreach(var cell in new[]{new Vector3I(-121,2,57),new Vector3I(4096,-2,-8192)})
            {
                var column=new Vector2I(cell.X,cell.Z);
                var mesh=Build(0);var node=Node(mesh,cell);using var pending=CaveTerrainSeamChecks.Columns(column,5);
                using var original=mesh.SurfaceGetArrays(0);byte[] originalBytes=GD.VarToBytes(original);
                var preparation=new CaveBorderPreparation();
                require(preparation.Prepare(node,pending)&&preparation.Count==1,"Exposed hidden ground did not create one compact preparation.");
                var prepared=preparation.Sources[node];var indices=prepared.FittingVertices(0);
                // The renderer already has these arrays during upload. Their
                // classification must match a fresh native mesh readback.
                using(var supplied=new D())
                {
                    supplied[0]=mesh.SurfaceGetArrays(0);supplied[1]=mesh.SurfaceGetArrays(1);
                    var fast=new CaveBorderPreparation();
                    require(fast.Prepare(node,pending,supplied),"Upload arrays did not prepare an exposed border.");
                    var cached=fast.Sources[node];var expected=new List<ChunkTerrain.CaveBorder>();var actual=new List<ChunkTerrain.CaveBorder>();
                    prepared.AppendBorders(node,15,32,expected);cached.AppendBorders(node,15,32,actual);
                    require(cached.SurfaceReadbacks==0&&expected.SequenceEqual(actual)&&
                        Enumerable.Range(0,2).All(i=>(prepared.FittingVertices(i)??Array.Empty<int>()).SequenceEqual(cached.FittingVertices(i)??Array.Empty<int>())),
                        "Upload-array border preparation differs from the native geometry oracle.");
                    fast.Clear();
                }
                require(prepared.Prepared&&prepared.SurfaceReadbacks==2&&prepared.Profile.Length==0,
                    "Preparation did not use the same two native ground surfaces or retained a dynamic fit profile.");
                require(preparation.Prepare(node,pending)&&ReferenceEquals(prepared,preparation.Sources[node])&&prepared.SurfaceReadbacks==2,
                    "Repeated preparation decoded or replaced the same immutable source.");
                cut.patches=new A{node};cut.columns=pending;cut.committed=false;
                require(preparation.TransferTo(terrain,cut)==0&&preparation.Count==1&&terrain.CachedCaveBorderSources.Count==0,
                    "An uncommitted cut consumed or published hidden border preparation.");
                cut.committed=true;
                require(preparation.TransferTo(terrain,cut)==1&&preparation.Count==0&&
                    ReferenceEquals(prepared,terrain.CachedCaveBorderSources[node]),"Commit did not transfer the same compact source exactly once.");
                require(preparation.TransferTo(terrain,cut)==0&&ReferenceEquals(prepared,terrain.CachedCaveBorderSources[node]),
                    "A completed staging owner transferred a source twice.");
                foreach(float size in new[]{2f,32f,64f})foreach(int exposed in new[]{5,10,15})
                {
                    cut.columns=CaveTerrainSeamChecks.Columns(column,exposed);terrain.RefreshCaveBorders(cut,size);
                    require(CaveTerrainSeamChecks.ReferenceBorders(node,mesh,cut.columns,size).SequenceEqual(terrain.CachedCaveBorders),
                        "Prewarmed border segments differ from the independent uploaded-mesh triangle oracle.");
                    require(ReferenceEquals(prepared,terrain.CachedCaveBorderSources[node])&&prepared.SurfaceReadbacks==2&&
                        ReferenceEquals(indices,prepared.FittingVertices(0)),"Visible exposure/size changes reread or replaced prepared source data.");
                    comparisons++;
                }
                using(var unchanged=mesh.SurfaceGetArrays(0))
                    require(originalBytes.AsSpan().SequenceEqual(GD.VarToBytes(unchanged))&&mesh.SurfaceGetMaterial(0)==ground,
                        "Preparation changed canonical uploaded channels or a borrowed material.");
                foreach(var field in typeof(ChunkTerrain.CaveBorderMesh).GetFields(BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic))
                    require(field.FieldType!=typeof(Vector3[])&&field.FieldType!=typeof(A)&&field.FieldType!=typeof(D),
                        "The compact border source retained a full decoded geometry array or native payload container.");

                // A display-only fit must retain the staged raw source even
                // when another cut exposes different sides.
                var fitted=Build(8);node.Mesh=prepared.Displayed=fitted;prepared.Profile=new float[]{1,2,3};
                cut.columns=CaveTerrainSeamChecks.Columns(column,10);terrain.RefreshCaveBorders(cut,32);
                require(ReferenceEquals(prepared,terrain.CachedCaveBorderSources[node])&&prepared.Original==mesh&&
                    CaveTerrainSeamChecks.ReferenceBorders(node,mesh,cut.columns,32).SequenceEqual(terrain.CachedCaveBorders),
                    "A fitted display mesh replaced the immutable staged source.");

                // An external source replacement can keep the node/mask/count.
                // Transfer must invalidate the ordered world-border snapshot.
                var replacement=Build(3);node.Mesh=replacement;
                var replacing=new CaveBorderPreparation();require(replacing.Prepare(node,cut.columns),"Replacement ground did not prepare.");
                var next=replacing.Sources[node];require(replacing.TransferTo(terrain,cut)==1&&next.Profile.Length==0,
                    "A replacement retained the obsolete profile or lost its source transfer.");
                terrain.RefreshCaveBorders(cut,32);
                require(ReferenceEquals(next,terrain.CachedCaveBorderSources[node])&&next.SurfaceReadbacks==2&&
                    CaveTerrainSeamChecks.ReferenceBorders(node,replacement,cut.columns,32).SequenceEqual(terrain.CachedCaveBorders),
                    "Same-node replacement failed to invalidate/rebuild the ordered border snapshot.");
                ClearCut();

                // If the mesh changes after preparation, reject that seed and
                // let the unchanged lazy path classify the actual new source.
                var stale=new CaveBorderPreparation();require(stale.Prepare(node,pending),"Stale-source control was not populated.");
                var newest=Build(4);node.Mesh=newest;cut.patches=new A{node};cut.columns=pending;cut.committed=true;
                require(stale.TransferTo(terrain,cut)==0&&stale.Count==0,"A changed source mesh published a stale compact record.");
                terrain.RefreshCaveBorders(cut,32);
                require(terrain.CachedCaveBorderSources[node].Original==newest&&
                    CaveTerrainSeamChecks.ReferenceBorders(node,newest,pending,32).SequenceEqual(terrain.CachedCaveBorders),
                    "Rejected source preparation broke the exact lazy fallback.");
                ClearCut();

                using var interiorCut=CaveTerrainSeamChecks.Columns(column,0);
                var skipped=new CaveBorderPreparation();
                require(!skipped.Prepare(node,interiorCut)&&skipped.Count==0,"Interior pending columns acquired prepared source arrays.");
                using var absent=new D();require(!skipped.Prepare(node,absent)&&skipped.Count==0,
                    "A node outside the pending cut acquired prepared source arrays.");
                cut.patches=new A{node};cut.columns=interiorCut;cut.committed=true;
                require(skipped.TransferTo(terrain,cut)==0,"An interior cut transferred a border preparation.");
                terrain.RefreshCaveBorders(cut,32);var interiorSource=terrain.CachedCaveBorderSources[node];
                require(interiorSource.SurfaceReadbacks==0&&terrain.CachedCaveBorders.Count==0,
                    "Interior ground ownership required a native array readback.");
                cut.columns=pending;terrain.RefreshCaveBorders(cut,32);
                require(ReferenceEquals(interiorSource,terrain.CachedCaveBorderSources[node])&&interiorSource.SurfaceReadbacks==2&&
                    CaveTerrainSeamChecks.ReferenceBorders(node,newest,pending,32).SequenceEqual(terrain.CachedCaveBorders),
                    "A retained cell newly exposed by the next cut lost its lazy exact fallback.");
                ClearCut();

                VerifyCancellation(terrain,node,pending,ground,require);
                var materialOnly=Build(0);for(int i=0;i<materialOnly.GetSurfaceCount();i++)materialOnly.SurfaceSetMaterial(i,interior);
                var nonGround=Node(materialOnly,cell);var unsupported=new CaveBorderPreparation();
                require(unsupported.Prepare(nonGround,pending)&&unsupported.Count==1&&
                    !unsupported.Sources[nonGround].HasGround&&unsupported.Sources[nonGround].SurfaceReadbacks==0,
                    "Interior materials acquired ground geometry classification or a native array readback.");
                var negative=unsupported.Sources[nonGround];
                cut.patches=new A{nonGround};cut.columns=pending;cut.committed=true;
                require(unsupported.TransferTo(terrain,cut)==1&&unsupported.Count==0,
                    "Negative material classification was lost instead of reused at publication.");
                terrain.RefreshCaveBorders(cut,32);
                require(ReferenceEquals(negative,terrain.CachedCaveBorderSources[nonGround])&&
                    negative.SurfaceReadbacks==0&&terrain.CachedCaveBorders.Count==0&&!terrain.CaveBorderDrawsColumn(column),
                    "A non-ground cell became drawn ground or repeated native extraction at publication.");
                ClearCut();unsupported.Clear();
            }
        }
        finally
        {
            cut.committed=false;terrain.Free();owner.Free();foreach(var mesh in meshes)mesh.Dispose();
        }
        GD.Print($"Cave border preparation: {comparisons} exact staged border comparisons; transfer, native source, cancellation, replacement, exposure and compact retention checks passed");

        ArrayMesh Build(float height){var mesh=CaveTerrainSeamChecks.BuildMesh(ground,interior,height);meshes.Add(mesh);return mesh;}
        MeshInstance3D Node(ArrayMesh mesh,Vector3I key)
        {var node=new MeshInstance3D{Mesh=mesh,Position=(Vector3)key*64,Visible=false};node.SetMeta("cave_cell",key);owner.AddChild(node);return node;}
        void ClearCut()
        {cut.committed=false;cut.patches=new A();cut.columns=new D();terrain.RefreshCaveBorders(cut,32);require(terrain.CachedCaveBorderSources.Count==0,"Retired cut retained a prepared source.");}
    }

    private static void VerifyCancellation(ChunkTerrain terrain,MeshInstance3D node,D columns,ShaderMaterial material,Action<bool,string> require)
    {
        const BindingFlags hidden=BindingFlags.Instance|BindingFlags.NonPublic;
        var stagingField=typeof(CaveStreamer).GetField("stagedBorderPreparation",hidden)!;
        var initialField=typeof(CaveStreamer).GetField("initialUpload",hidden)!;
        var initialType=typeof(CaveStreamer).GetNestedType("EntranceUpload",BindingFlags.NonPublic)!;
        var cancelInitial=typeof(CaveStreamer).GetMethod("CancelInitialUpload",hidden)!;
        var stream=new CaveStreamer{host=terrain};
        using var sources=new D();using var cells=new A();
        using var expectedCut=new CaveSurfaceTransaction();
        using var unrelatedCut=new CaveSurfaceTransaction{committed=true};
        using var unrelatedCells=new A();using var unrelatedColumns=new D();using var unrelatedSnapshot=new D();
        using var unrelatedData=new D{["cells"]=unrelatedCells,["columns"]=unrelatedColumns};
        try
        {
            var upload=Activator.CreateInstance(initialType,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,
                null,new object[]{columns,columns,sources,cells,Vector3.Zero,false},null)!;
            var initial=(CaveBorderPreparation)initialType.GetProperty("Borders")!.GetValue(upload)!;
            require(initial.Prepare(node,columns)&&initial.Count==1,"Initial cancellation control had no prepared source.");
            initialField.SetValue(stream,upload);cancelInitial.Invoke(stream,null);
            require(initial.Count==0&&initialField.GetValue(stream) is null,
                "Initial-upload cancellation retained its compact source owner.");
            var staged=new CaveBorderPreparation();require(staged.Prepare(node,columns),"Fallback cancellation control had no source.");
            stagingField.SetValue(stream,staged);stream.clear_surface_staging();
            require(staged.Count==0&&stagingField.GetValue(stream) is null,
                "Fallback staging cancellation retained a compact source.");

            // Call the real generic adoption method with a different committed
            // cut. Empty replacement/ownership lists keep this focused on the
            // staging identity: the independently held node stays hidden and
            // no synthetic CollisionShape/body setup is needed.
            var unrelatedStaging=new CaveBorderPreparation();
            require(unrelatedStaging.Prepare(node,columns),"Unrelated-adoption control had no staged source.");
            var retainedSource=unrelatedStaging.Sources[node];
            stagingField.SetValue(stream,unrelatedStaging);
            stream._surface_prepared=expectedCut;
            stream.adopt_surface(unrelatedCut,unrelatedSnapshot,unrelatedData);
            require(ReferenceEquals(stream._surface_transaction,unrelatedCut)&&unrelatedCut.committed,
                "Unrelated-adoption control did not execute the real committed adoption path.");
            require(ReferenceEquals(stagingField.GetValue(stream),unrelatedStaging)&&unrelatedStaging.Count==1&&
                ReferenceEquals(unrelatedStaging.Sources[node],retainedSource)&&
                ReferenceEquals(stream._surface_prepared,expectedCut)&&terrain.CachedCaveBorderSources.Count==0&&
                node.Mesh==retainedSource.Original&&!node.Visible,
                "An unrelated committed adoption consumed or published another fallback's staged source.");
            stream.clear_surface_staging();
            require(unrelatedStaging.Count==0&&stagingField.GetValue(stream) is null&&unrelatedCut.committed,
                "Canceling the retained staging owner altered the unrelated committed cut or kept source references.");

            var stopped=new CaveBorderPreparation();require(stopped.Prepare(node,columns),"Shutdown control had no source.");
            stagingField.SetValue(stream,stopped);stream.shutdown();stream.shutdown();
            require(stopped.Count==0&&stagingField.GetValue(stream) is null,
                "Repeated stream shutdown retained compact staging references.");
            require(GodotObject.IsInstanceValid(node)&&GodotObject.IsInstanceValid(node.Mesh)&&
                GodotObject.IsInstanceValid(material)&&node.Mesh.SurfaceGetMaterial(0)==material,
                "Dropping preparation disposed borrowed node, mesh or material resources.");
            initial.Clear();staged.Clear();stopped.Clear();
            bool rejected=false;try{stopped.Prepare(node,columns);}catch(InvalidOperationException){rejected=true;}
            require(rejected,"A completed staging owner accepted another upload.");
        }
        finally {stream.shutdown();stream.Free();}
    }
}

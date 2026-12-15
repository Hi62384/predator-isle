using Godot;
using System;
using System.Linq;
using System.Threading.Tasks;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CaveOceanPublicationChecks
{
    internal static async Task RunRender(Node owner,Action<bool,string> require)
    {
        using var terrain=new ChunkTerrain();using var streamer=new CaveStreamer();
        using var shader=new Shader{Code="""
            shader_type spatial;
            render_mode unshaded,cull_disabled;
            varying vec3 world_position;
            void vertex(){world_position=(MODEL_MATRIX*vec4(VERTEX,1.0)).xyz;}
            #include "res://shaders/cave_ocean_mask.gdshaderinc"
            void fragment(){if(dry_cave_ground(world_position))discard;ALBEDO=vec3(1,0,0);}
            """};
        using var material=new ShaderMaterial{Shader=shader};
        using var plane=new PlaneMesh{Size=Vector2.One*64,Material=material};
        var water=new MeshInstance3D{Mesh=plane};
        var viewport=new SubViewport{Size=new Vector2I(64,64),OwnWorld3D=true,TransparentBg=true,
            RenderTargetUpdateMode=SubViewport.UpdateMode.Always};
        var camera=new Camera3D{Projection=Camera3D.ProjectionType.Orthogonal,Size=64,Far=10000,Current=true};
        owner.AddChild(viewport);viewport.AddChild(water);viewport.AddChild(camera);
        terrain._water=water;terrain._cave_streamer=streamer;terrain._configure_noise();
        try
        {
            var cell=new Vector2I(-1,1);var columns=new D{[cell]=true};
            require(!terrain.PrepareCaveOceanMask(columns)&&terrain.PrepareCaveOceanMask(columns),
                "Rendered ocean fixture failed to publish a sampled mask");
            float Sample(Vector2I key)=>(float)terrain._get_height(key.X*64+36,key.Y*64+36);
            async Task<Color> Pixel(Vector2I key,float waterY)
            {
                float x=key.X*64+36,z=key.Y*64+36;
                water.Position=new Vector3(key.X*64+32,waterY,key.Y*64+32);
                camera.Position=new Vector3(x,waterY+100,z);
                camera.LookAt(new Vector3(x,waterY,z),Vector3.Forward);
                await owner.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                await owner.ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                using var image=viewport.GetTexture().GetImage();return image.GetPixel(32,32);
            }
            float sample=Sample(cell);
            var dry=await Pixel(cell,sample-20);var open=await Pixel(cell,sample+20);
            require(dry.A<.1f&&open.A>.9f&&open.R>.8f,
                $"GPU cave ocean mask did not distinguish covered and open water: dry={dry}, open={open}");
            streamer._surface_columns=columns;
            var distant=new Vector2I(-10000,10000);var extra=new D{[distant]=true};
            require(!terrain.PrepareCaveOceanMask(extra)&&terrain.PrepareCaveOceanMask(extra),
                "GPU fixture failed to add a distant exclusion");
            var distantDry=await Pixel(distant,Sample(distant)-20);
            var retainedDry=await Pixel(cell,sample-20);
            var absent=new Vector2I(-2,1);var absentWater=await Pixel(absent,Sample(absent)-20);
            require(distantDry.A<.1f&&retainedDry.A<.1f&&absentWater.A>.9f,
                $"GPU sparse lookup lost a distant, retained or absent column: distant={distantDry}, retained={retainedDry}, absent={absentWater}");
            // Retirement of one exclusion must not require retiring the last
            // cave in the world, and must not remove another live mouth.
            terrain.UpdateCaveOceanMask();
            var retiredWater=await Pixel(distant,Sample(distant)-20);
            var stillDry=await Pixel(cell,sample-20);
            require(retiredWater.A>.9f&&stillDry.A<.1f,
                $"GPU retired exclusion remained active or removed live exclusion: retired={retiredWater}, retained={stillDry}");
            GD.Print($"GPU cave ocean sparse mask passed: dry={dry}, open={open}");
        }
        finally
        {
            terrain._water=null;terrain._cave_streamer=null;water.Mesh=null;plane.Material=null;material.Shader=null;
            viewport.QueueFree();streamer.Free();terrain.Free();
        }
    }

    internal static void Run(Action<bool,string> require)
    {
        using var terrain=new ChunkTerrain();
        using var streamer=new CaveStreamer();
        using var shader=new Shader{Code="shader_type spatial; uniform sampler2D cave_ground_height; uniform sampler2D cave_ground_lookup; uniform int cave_ground_lookup_size; void fragment(){ALBEDO=vec3(1.0);}"};
        using var material=new ShaderMaterial{Shader=shader};
        using var plane=new PlaneMesh{Material=material};
        using var water=new MeshInstance3D{Mesh=plane};
        terrain._water=water;terrain._cave_streamer=streamer;terrain._configure_noise();
        var workerCell=new Vector3I(-3,0,2);var workerSamples=new float[64];
        for(int z=0;z<8;z++)for(int x=0;x<8;x++)
            workerSamples[x+z*8]=(float)terrain._get_height(workerCell.X*64+x*8+4,workerCell.Z*64+z*8+4);
        using(var work=new CaveWorkload())
        {
            require(work.configure(terrain.settings,terrain.cave_settings,terrain.world_seed,terrain.water_level),
                "Could not configure the real cave worker for ocean sampling");
            var payload=work.build_cell(workerCell);
            require(payload.TryGetValue("ocean_ground_samples",out var generated)&&
                generated.AsFloat32Array().AsSpan().SequenceEqual(workerSamples),
                "Cave worker ocean samples differ from the terrain's canonical heights");
        }
        var invalidSamples=(float[])workerSamples.Clone();invalidSamples[0]=float.NaN;
        long revision=terrain.CaveOceanRevision;
        require(!terrain.AcceptCaveOceanSamples(workerCell,new float[63],revision)&&
            !terrain.AcceptCaveOceanSamples(workerCell,invalidSamples,revision)&&
            !terrain.AcceptCaveOceanSamples(workerCell,workerSamples,revision-1)&&
            terrain.AcceptCaveOceanSamples(workerCell,workerSamples,revision),
            "Sea-level ocean samples accepted invalid data or rejected a complete worker result");
        require(terrain.PrepareCaveOceanCellMask(workerCell),
            "A worker-sampled sea-level cave cell still waited for main-thread height sampling");
        var entranceColumn=new Vector2I(5,-2);var entranceSamples=new float[64];
        for(int z=0;z<8;z++)for(int x=0;x<8;x++)
            entranceSamples[x+z*8]=(float)terrain._get_height(entranceColumn.X*64+x*8+4,entranceColumn.Y*64+z*8+4);
        require(!terrain.AcceptCaveOceanColumnSamples(entranceColumn,entranceSamples,revision-1)&&
            !terrain.AcceptCaveOceanColumnSamples(entranceColumn,invalidSamples,revision)&&
            terrain.AcceptCaveOceanColumnSamples(entranceColumn,entranceSamples,revision),
            "Entrance ocean column accepted stale or invalid samples.");
        using(var preparedEntrance=new D{[entranceColumn]=true})
            require(terrain.PrepareCaveOceanMask(preparedEntrance),
                "A worker-sampled entrance still waited for main-thread ocean heights.");
        streamer.host=terrain;
        var ownedColumn=new Vector2I(8,9);var foreignColumn=new Vector2I(9,9);
        var oceanResult=new D{["valid"]=true,["owned_columns"]=new D{[ownedColumn]=true},
            ["ocean_ground_columns"]=new D{[ownedColumn]=workerSamples,[foreignColumn]=workerSamples}};
        streamer.AcceptEntranceOceanSamples(oceanResult,new D{["ocean_revision"]=revision});
        using(var ownedMask=new D{[ownedColumn]=true})
            require(terrain.PrepareCaveOceanMask(ownedMask),"Validated owned entrance ocean samples were not retained.");
        using(var foreignMask=new D{[foreignColumn]=true})
            require(!terrain.PrepareCaveOceanMask(foreignMask),"An entrance result populated an unowned ocean column.");
        streamer.host=null;
        var first=new D{[new Vector2I(0,0)]=true};
        var beforePrewarm=material.GetShaderParameter("cave_ground_lookup").As<ImageTexture>();
        require(!terrain.TryPublishSampledCaveOceanMask(first)&&!terrain.TryPublishSampledCaveOceanMask(first),
            "Worker-pending ocean prewarm performed synchronous terrain sampling.");
        require(material.GetShaderParameter("cave_ground_lookup").As<ImageTexture>()==beforePrewarm,
            "Pending worker samples removed or replaced the previous ocean atlas.");
        require(!terrain.PrepareCaveOceanMask(first),"An unsampled entrance was marked water-ready");
        require(terrain.TryPublishSampledCaveOceanMask(first),"Sampled first entrance did not become ready");
        var previous=material.GetShaderParameter("cave_ground_lookup").As<ImageTexture>();
        require(material.GetShaderParameter("cave_ground_lookup_size").AsInt32()>=2,"Initial ocean lookup is missing");
        streamer._surface_columns=first;
        var next=new D{[new Vector2I(1,0)]=true};
        require(!terrain.TryPublishSampledCaveOceanMask(next)&&
            material.GetShaderParameter("cave_ground_lookup").As<ImageTexture>()==previous,
            "Worker-pending ocean prewarm removed the previously published atlas.");
        require(!terrain.PrepareCaveOceanMask(next),"New entrance bypassed ocean sampling");
        require(material.GetShaderParameter("cave_ground_lookup").As<ImageTexture>()==previous,
            "Sampling a new entrance invalidated the previous exclusion");
        require(terrain.TryPublishSampledCaveOceanMask(next),"Sampled replacement did not become water-ready");
        require(terrain.LastCaveOceanTilesWritten==1,
            "Adding one entrance rewrote unchanged ocean height tiles.");
        var texture=material.GetShaderParameter("cave_ground_height").As<ImageTexture>();
        using var image=texture.GetImage();
        using var lookup=material.GetShaderParameter("cave_ground_lookup").As<ImageTexture>().GetImage();
        int Find(Image table,Vector2I cell)
        {
            int size=table.GetWidth();uint hash=ChunkTerrain.CaveOceanHash(cell);
            for(uint probe=0;probe<16;probe++)
            {
                var entry=table.GetPixel((int)((hash+probe)&(uint)(size-1)),0);
                if(entry.A<.5f)return -1;
                if((int)entry.R==cell.X&&(int)entry.G==cell.Y)return (int)entry.B;
            }
            return -1;
        }
        int firstIndex=Find(lookup,new Vector2I(0,0)),nextIndex=Find(lookup,new Vector2I(1,0));
        require(firstIndex>=0&&nextIndex>=0,"Replacement failed to retain both published and requested exclusions");
        using(var oldLookup=previous.GetImage())
            require(Find(oldLookup,new Vector2I(0,0))==firstIndex,
                "Adding an entrance moved an unaffected ocean atlas slot.");
        float HeightAt(int index)=>image.GetPixel(index%32*8,index/32*8).R;
        require(Math.Abs(HeightAt(firstIndex)-(float)terrain._get_height(4,4))<.001f&&
                Math.Abs(HeightAt(nextIndex)-(float)terrain._get_height(68,4))<.001f,
            "Published mask changed or omitted canonical ground samples");
        streamer._surface_columns=next;
        var published=material.GetShaderParameter("cave_ground_lookup").As<ImageTexture>();
        terrain._configure_noise();
        require(!terrain.PrepareCaveOceanMask(next),"Changing terrain settings reused stale ocean samples");
        require(material.GetShaderParameter("cave_ground_lookup").As<ImageTexture>()==published,
            "Invalidating samples removed the currently published ocean mask");
        require(terrain.PrepareCaveOceanMask(next),"Invalidated ocean samples did not refresh");
        require(terrain.LastCaveOceanTilesWritten==1,"Changing terrain settings did not rewrite the retained ocean height tile.");
        // Widely separated mouths previously exceeded the rectangular mask
        // allocation cap and could hold a ready entrance forever.
        var distant=new D{[new Vector2I(-10000,10000)]=true};
        require(!terrain.PrepareCaveOceanMask(distant),"Distant entrance bypassed sampling");
        require(terrain.PrepareCaveOceanMask(distant),"A distant entrance could not share the sparse mask");
        using var distantLookup=material.GetShaderParameter("cave_ground_lookup").As<ImageTexture>().GetImage();
        using var distantHeights=material.GetShaderParameter("cave_ground_height").As<ImageTexture>().GetImage();
        int distantIndex=Find(distantLookup,new Vector2I(-10000,10000));
        require(distantLookup.GetWidth()<=8&&Find(distantLookup,new Vector2I(-10000,10000))>=0&&
                Find(distantLookup,new Vector2I(1,0))>=0&&Find(distantLookup,new Vector2I(333,333))<0,
            "Sparse mask did not preserve distant, previous and absent cell identities");
        require(terrain.LastCaveOceanTilesWritten==1&&distantIndex>=0&&
            Math.Abs(distantHeights.GetPixel(distantIndex%32*8,distantIndex/32*8).R-
                (float)terrain._get_height(-10000*64.0+4,10000*64.0+4))<.001f,
            "Reused ocean atlas slot retained an obsolete height tile.");
        var interior=new Vector3I(4,-1,-2);
        require(terrain.CaveCellTouchesOcean(interior)&&terrain.CaveCellTouchesOcean(new Vector3I(4,0,-2))&&
                !terrain.CaveCellTouchesOcean(new Vector3I(4,-2,-2)),
            "Ocean-plane intersection missed a boundary cell or included a deeper one");
        require(terrain.PrepareCaveOceanCellMask(new Vector3I(9,-2,9)),"Deep cell unnecessarily waited for ocean sampling");
        require(!terrain.PrepareCaveOceanCellMask(interior),"Sea-level interior bypassed water sampling");
        require(terrain.PrepareCaveOceanCellMask(interior),"Sampled sea-level interior never became publishable");
        streamer._cells[interior]=default(Variant);
        var nextInterior=new Vector3I(7,0,-3);
        require(!terrain.PrepareCaveOceanCellMask(nextInterior)&&terrain.PrepareCaveOceanCellMask(nextInterior),
            "Second interior exclusion did not finish sampling");
        using var interiorLookup=material.GetShaderParameter("cave_ground_lookup").As<ImageTexture>().GetImage();
        require(Find(interiorLookup,new Vector2I(interior.X,interior.Z))>=0&&
                Find(interiorLookup,new Vector2I(nextInterior.X,nextInterior.Z))>=0&&
                Find(interiorLookup,new Vector2I(1,0))>=0,
            "Publishing an interior lost its predecessor or entrance exclusion");
        // Exercise atlas growth, retained slot identity, and replacement of
        // freed slots across the 32-column row boundary.
        streamer._surface_columns=new D();streamer._cells.Clear();
        using var wide=new D();
        for(int i=0;i<40;i++)
        {
            var cell=new Vector2I(-100+i,30);var values=Enumerable.Repeat((float)(1000+i),64).ToArray();
            require(terrain.AcceptCaveOceanColumnSamples(cell,values,terrain.CaveOceanRevision),"Wide atlas sample was rejected.");
            if(i<32)wide[cell]=true;
        }
        require(terrain.PrepareCaveOceanMask(wide),"First atlas row failed to publish.");
        using var rowLookup=material.GetShaderParameter("cave_ground_lookup").As<ImageTexture>().GetImage();
        int retainedSlot=Find(rowLookup,new Vector2I(-80,30));
        for(int i=32;i<40;i++)wide[new Vector2I(-100+i,30)]=true;
        require(terrain.PrepareCaveOceanMask(wide)&&terrain.LastCaveOceanTilesWritten==8,
            "Growing the atlas rewrote unchanged height columns.");
        using var grownLookup=material.GetShaderParameter("cave_ground_lookup").As<ImageTexture>().GetImage();
        using var grownHeights=material.GetShaderParameter("cave_ground_height").As<ImageTexture>().GetImage();
        require(grownHeights.GetHeight()>=16&&Find(grownLookup,new Vector2I(-80,30))==retainedSlot,
            "Atlas growth lost the retained slot or failed to allocate a second row.");
        for(int i=0;i<40;i++)
        {
            int slot=Find(grownLookup,new Vector2I(-100+i,30));
            require(slot>=0&&grownHeights.GetPixel(slot%32*8,slot/32*8).R==1000+i,
                "Atlas growth corrupted a retained or new height column.");
        }
        for(int i=0;i<10;i++)wide.Remove(new Vector2I(-100+i,30));
        for(int i=40;i<50;i++)
        {
            var cell=new Vector2I(-100+i,30);wide[cell]=true;
            require(terrain.AcceptCaveOceanColumnSamples(cell,Enumerable.Repeat((float)(1000+i),64).ToArray(),terrain.CaveOceanRevision),
                "Replacement atlas sample was rejected.");
        }
        require(terrain.PrepareCaveOceanMask(wide)&&terrain.LastCaveOceanTilesWritten==10,
            "Replacing columns rewrote retained ocean tiles.");
        using var replacedLookup=material.GetShaderParameter("cave_ground_lookup").As<ImageTexture>().GetImage();
        using var replacedHeights=material.GetShaderParameter("cave_ground_height").As<ImageTexture>().GetImage();
        for(int i=10;i<50;i++)
        {
            int slot=Find(replacedLookup,new Vector2I(-100+i,30));
            require(slot>=0&&replacedHeights.GetPixel(slot%32*8,slot/32*8).R==1000+i,
                "Atlas slot reuse mixed a new column with old data.");
        }
        // Only one of the atlas columns remains live. Retirement changes the
        // lookup without replacing immutable retained height data.
        var liveColumn=new Vector2I(-80,30);var pendingColumn=new Vector2I(-79,30);
        streamer._surface_columns=new D{[liveColumn]=true};
        var oldHeightTexture=material.GetShaderParameter("cave_ground_height").As<ImageTexture>();
        terrain.UpdateCaveOceanMask();
        using(var pruned=material.GetShaderParameter("cave_ground_lookup").As<ImageTexture>().GetImage())
            require(Find(pruned,liveColumn)>=0&&Find(pruned,pendingColumn)<0&&
                terrain.LastCaveOceanTilesWritten==0&&material.GetShaderParameter("cave_ground_height").As<ImageTexture>()==oldHeightTexture,
                "Retirement did not prune stale exclusions while retaining the live height texture.");
        terrain.RequestCaveOceanMask(new D{[pendingColumn]=true});
        terrain.UpdateCaveOceanMask();
        var ordinary=new Vector3I(7,0,-3);
        require(terrain.PrepareCaveOceanCellMask(ordinary),"Interleaved interior exclusion did not publish.");
        streamer._cells[ordinary]=default(Variant);
        using(var interleaved=material.GetShaderParameter("cave_ground_lookup").As<ImageTexture>().GetImage())
            require(Find(interleaved,liveColumn)>=0&&Find(interleaved,pendingColumn)>=0&&Find(interleaved,new Vector2I(7,-3))>=0,
                "Interleaved publication lost a live or warmed exclusion.");
        var unsampled=new Vector2I(12000,-12000);var localColumn=new Vector2I(-78,30);
        terrain.RequestCaveOceanMask(new D{[unsampled]=true});
        require(terrain.PrepareCaveOceanMask(new D{[localColumn]=true}),
            "Unrelated unsampled entrance blocked an otherwise ready local exclusion.");
        streamer._surface_columns[localColumn]=true;
        var beforePending=material.GetShaderParameter("cave_ground_lookup").As<ImageTexture>();
        terrain.UpdateCaveOceanMask();
        require(material.GetShaderParameter("cave_ground_lookup").As<ImageTexture>()==beforePending,
            "Pending sample replaced the previous lookup before completion.");
        terrain.UpdateCaveOceanMask();
        using(var afterPending=material.GetShaderParameter("cave_ground_lookup").As<ImageTexture>().GetImage())
            require(Find(afterPending,unsampled)>=0&&Find(afterPending,pendingColumn)<0&&Find(afterPending,localColumn)>=0,
                "Completed prewarm retained a cancelled column or lost the committed local exclusion.");
        using(var replacement=new ShaderMaterial{Shader=shader})
        {
            var lookupBefore=material.GetShaderParameter("cave_ground_lookup").As<ImageTexture>();
            plane.Material=replacement;terrain.UpdateCaveOceanMask();
            require(replacement.GetShaderParameter("cave_ground_lookup").As<ImageTexture>()==lookupBefore&&
                replacement.GetShaderParameter("cave_ground_lookup_size").AsInt32()==material.GetShaderParameter("cave_ground_lookup_size").AsInt32(),
                "Recreated ocean material did not receive the active lookup.");
            plane.Material=material;terrain.UpdateCaveOceanMask();
        }
        streamer._surface_columns=new D();streamer._cells.Clear();terrain.RequestCaveOceanMask(new D());
        terrain.UpdateCaveOceanMask();
        require(material.GetShaderParameter("cave_ground_lookup_size").AsInt32()==0,
            "Retirement of the final exclusion did not disable the ocean lookup.");
        terrain._water=null;terrain._cave_streamer=null;
        water.Mesh=null;plane.Material=null;material.Shader=null;
        water.Free();streamer.Free();terrain.Free();
    }
}

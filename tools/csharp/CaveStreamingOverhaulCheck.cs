using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Threading.Tasks;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

public partial class CaveStreamingOverhaulCheck:Node3D
{
    private int checks;
    private void Require(bool condition,string message){checks++;if(!condition)throw new InvalidOperationException(message);}
    public override async void _Ready()
    {
        var evidence=new D();
        try
        {
            Priorities();Cache();PublicationBudget();StationaryEntranceRims();
            await PartitionsAndCollision();
            Frontiers();
            if(OS.GetCmdlineUserArgs().Contains("local"))evidence["local_discovery"]=new A
            {
                LocalDiscovery(new Vector3I(12,-3,12),Vector2I.Zero,2,false),
                LocalDiscovery(new Vector3I(41,0,8),new Vector2I(1,0),0,true)
            };
            evidence["checks"]=checks;MigrationEvidence.Write("cave-streaming-overhaul",checks,true,evidence);
            GD.Print($"CAVE_STREAMING_OVERHAUL PASS checks={checks}");GetTree().Quit();
        }
        catch(Exception error)
        {MigrationEvidence.Write("cave-streaming-overhaul",checks,false,evidence,error.ToString());GD.PushError(error.ToString());GetTree().Quit(1);}
    }
    private void Priorities()
    {
        var focus=new Vector3(32,-32,32);var cell=CaveStreamingPriority.CellAt(focus);
        Require(cell==new Vector3I(0,-1,0),"Negative depth was truncated toward zero");
        var current=CaveStreamingPriority.For(cell,focus,Vector3.Inf,Vector3.Down*100);
        var ahead=CaveStreamingPriority.For(cell+Vector3I.Down*2,focus,Vector3.Inf,Vector3.Down*100);
        var behind=CaveStreamingPriority.For(cell+Vector3I.Up*2,focus,Vector3.Inf,Vector3.Down*100);
        Require(current.Tier==0&&current.CompareTo(ahead)<0,"Prediction outranked the actor's current cell");
        Require(ahead.CompareTo(behind)<0,"Vertical descent did not prefetch the passage ahead");
        var boundary=new Vector3(63,-32,32);
        Require(CaveStreamingPriority.For(new Vector3I(1,-1,0),boundary,Vector3.Inf,Vector3.Left*100).Tier==1,
            "A capsule-adjacent neighbour lost priority to the old heading");
        var motion=new CaveMotionPrediction();motion.Update(Vector3.Zero,1);motion.Update(Vector3.Down*5,100001);
        Require(motion.Velocity.Y<0,"Vertical movement was discarded");motion.Update(Vector3.Up*5,200001);
        Require(motion.Velocity.Y>0,"Abrupt direction reversal retained old prediction");
        motion.Update(new Vector3(10000,-1000,10000),300001);
        Require(motion.Teleported&&motion.Velocity==Vector3.Zero,"Teleport was interpreted as predictive velocity");
    }
    private void Cache()
    {
        var cache=new CaveCellProductCache(1000,2);
        using var product=new D{["valid"]=true,["arrays"]=new A()};
        cache.Add(1,Vector3I.Zero,product,400);cache.Add(1,Vector3I.Right,product,400);
        Require(cache.TryGet(1,Vector3I.Zero,out var same)&&ReferenceEquals(same,product),"Warm product was copied or missed");
        cache.Add(1,Vector3I.Up,product,400);
        Require(!cache.TryGet(1,Vector3I.Right,out _)&&cache.TryGet(1,Vector3I.Zero,out _),"Product LRU did not retain recently visited geometry");
        Require(!cache.TryGet(2,Vector3I.Zero,out _),"A different compiled field reused stale geometry");
        cache.Add(1,Vector3I.Down,product,2000);
        Require(cache.ResidentBytes==800&&cache.Count==2,"Oversized product exceeded memory bound");
        cache.Clear();Require(cache.ResidentBytes==0&&cache.Count==0,"Product cache retained payloads after shutdown");
    }
    private void PublicationBudget()
    {
        Require(!CaveStreamer.CanAdmitNumericalJob(1,8,false),
            "Speculative interior work bypassed its ready-queue cap");
        Require(CaveStreamer.CanAdmitNumericalJob(1,8,true)&&CaveStreamer.CanAdmitNumericalJob(1,12,true),
            "A full interior queue deadlocked independent entrance or discovery dependencies");
        Require(!CaveStreamer.CanAdmitNumericalJob(0,12,true)&&CaveStreamer.CanAdmitNumericalJob(1,7,false),
            "The independent dependency exemption ignored worker allowance or blocked ordinary work");
        var budget=new CavePublicationBudget();
        Require(budget.Remaining(7,2000)==2000,"New frame did not receive its cave publication allowance");
        budget.Charge(7,1400);
        Require(budget.Remaining(7,2000)==600,"Entrance work received a fresh allowance after interior upload in the same frame");
        budget.Charge(7,900);
        Require(budget.Remaining(7,2000)==0,"A single native-operation overrun allowed more publication work");
        Require(budget.Remaining(8,2000)==2000,"Publication debt incorrectly throttled the following frame");
        Require(CavePublicationBudget.EntranceMilliseconds(1.5,16.7,1,true)==1.5&&
            CavePublicationBudget.EntranceMilliseconds(1.5,100,30,true)==1.5&&
            CavePublicationBudget.EntranceMilliseconds(1.5,100,1,false)==1.5&&
            CavePublicationBudget.EntranceMilliseconds(0,100,1,true)==0,
            "Urgent entrance budget changed normal, CPU-bound or disabled publication");
        Require(CavePublicationBudget.EntranceMilliseconds(1.5,100,1,true)==4.5&&
            CavePublicationBudget.EntranceMilliseconds(2,5000,1,true)==5&&
            CavePublicationBudget.EntranceMilliseconds(1.5,double.NaN,1,true)==1.5,
            "Slow-render allowance accumulated unbounded debt or ignored invalid frame time");
        Require(CaveWorkload.AuthoritativeLocalOwners(new Vector3I(41,1,8),0).Length==1&&
            CaveWorkload.AuthoritativeLocalOwners(new Vector3I(41,1,8),2).Length==2,
            "Initial authoritative scope does not isolate the current cell from an unrelated predictive owner");
    }
    private void StationaryEntranceRims()
    {
        using var host=new ChunkTerrain{nested_rings=true};
        using var cave=new CaveStreamer{host=host};
        using var terrain=new TerrainRingStream(new TerrainRingTopology());
        try
        {
            var layout=new TerrainRingLayout(32,1,320);
            terrain.Request(layout.Select(Vector2.Zero),32,1);
            typeof(ChunkTerrain).GetField("ringLayout",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(host,layout);
            typeof(ChunkTerrain).GetField("ringStream",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(host,terrain);
            cave._detail_columns=new D{[Vector2I.Zero]=true,[Vector2I.Right]=true};
            Require(cave.PendingRimColumns.Count==0&&cave._surface_transaction is null,
                "First entrance regression fixture already has lookahead or published ownership");
            host.RefreshCanonicalCaveRims(new[]{cave});
            terrain.FollowCamera(Vector2.Zero,false,Vector2.Zero);
            foreach(var cell in ChunkTerrain.CanonicalCaveRimCells(cave._detail_columns,32))
                Require(terrain.HasFlightTile(new Vector3I(cell.X,cell.Y,0)),
                    "A stationary first entrance did not request its exact terrain rim before preview initialization");
            Require(!host.HasCaveRimCoverage(cave._detail_columns),"Queued rim work was mistaken for exact published coverage");
            cave._detail_columns=new D();host.RefreshCanonicalCaveRims(new[]{cave});
            terrain.FollowCamera(Vector2.Zero,false,Vector2.Zero);
            Require(!terrain.HasFlightInterest,"Retired entrance kept a stationary rim queue alive");
        }
        finally
        {
            typeof(ChunkTerrain).GetField("ringStream",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(host,null);
            cave.Free();host.Free();
        }
    }
    private async Task PartitionsAndCollision()
    {
        var vertices=new List<Vector3>();var normals=new List<Vector3>();var colors=new List<Color>();var uv=new List<Vector2>();
        for(int z=0;z<10;z++)for(int x=0;x<10;x++)
            foreach(var p in new[]{new Vector3(x,0,z),new Vector3(x+1,0,z),new Vector3(x,0,z+1),
                new Vector3(x+1,0,z),new Vector3(x+1,0,z+1),new Vector3(x,0,z+1)})
            {vertices.Add(p);normals.Add(Vector3.Up);colors.Add(new Color(p.X/10,p.Z/10,.7f));uv.Add(new Vector2(p.X,p.Z));}
        using var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);arrays[(int)Mesh.ArrayType.Vertex]=vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Normal]=normals.ToArray();arrays[(int)Mesh.ArrayType.Color]=colors.ToArray();arrays[(int)Mesh.ArrayType.TexUV]=uv.ToArray();
        using var indexed=CaveRenderIndex.Weld(arrays,out var faces);
        var parts=CaveMeshPartitions.Split(indexed,11,faces);Require(parts.Count==19,"Large mesh was not split into bounded uploads");
        var reconstructed=new List<Vector3>();int offset=0;
        foreach(var raw in parts)
        {
            var part=raw.AsGodotDictionary();var output=part["arrays"].AsGodotArray();var positions=output[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var indices=output[(int)Mesh.ArrayType.Index].AsInt32Array();var texture=output[(int)Mesh.ArrayType.TexUV].AsVector2Array();
            var cs=output[(int)Mesh.ArrayType.Color].AsColorArray();var ns=output[(int)Mesh.ArrayType.Normal].AsVector3Array();
            Require(indices.Length<=33,"Mesh part exceeded per-operation triangle bound");
            foreach(int index in indices)
            {
                Require(positions[index]==vertices[offset]&&texture[index]==uv[offset]&&cs[index]==colors[offset]&&ns[index]==normals[offset],
                    "Partition changed a vertex attribute or triangle order");offset++;
            }
            reconstructed.AddRange(part["collision_faces"].AsVector3Array());
        }
        Require(reconstructed.SequenceEqual(faces),"Partition changed exact collision geometry");
        SurfacePartitions(indexed,faces);
        using var product=new D{["valid"]=true,["arrays"]=indexed,["mesh_parts"]=parts};
        using var material=new StandardMaterial3D();
        using var publication=new CaveCellPublication(Vector3I.Zero,product,material,true,false,(_,_)=>true,(_,_)=>{},(_,_,_)=>{});
        int operations=0;
        while(!publication.Complete)
        {
            int before=publication.UploadedParts;publication.Step();operations++;
            Require(publication.UploadedParts-before<=1,"One staging operation uploaded multiple large mesh parts");
        }
        Require(operations>=parts.Count,"Staging skipped geometry");
        var node=publication.Take();Require(!node.IsInsideTree(),"Incomplete cell leaked into live render/physics ownership");AddChild(node);
        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        for(int z=0;z<10;z++)for(int x=0;x<10;x++)
        {
            using var ray=PhysicsRayQueryParameters3D.Create(new Vector3(x+.37f,2,z+.41f),new Vector3(x+.37f,-2,z+.41f));
            var hit=GetWorld3D().DirectSpaceState.IntersectRay(ray);
            Require(hit.Count>0&&Math.Abs(hit["position"].AsVector3().Y)<.0001,"Staged collision has a gap or does not match the rendered surface");
        }
        node.QueueFree();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
    }
    private void SurfacePartitions(A arrays,Vector3[] collision)
    {
        var positions=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var lanes=new float[positions.Length*CaveSurfacePayload.Stride];
        for(int index=0;index<positions.Length;index++)
        {
            lanes[index*CaveSurfacePayload.Stride]=positions[index].X+.5f;
            lanes[index*CaveSurfacePayload.Stride+67]=positions[index].Z+4;
        }
        using var payload=new CaveSurfacePayload();var atlas=payload.CompactAtlas(lanes);
        using var product=new D{["valid"]=true,["key"]=Vector3I.Zero,
            ["groups"]=new D{["terrain"]=new D{["arrays"]=arrays,["atlas"]=atlas}},["collision_faces"]=collision};
        CaveMeshPartitions.PrepareSurface(product,11);
        int triangles=0;
        foreach(var value in product["surface_parts"].AsGodotArray())
        {
            var part=value.AsGodotDictionary();var mesh=part["arrays"].AsGodotArray();var points=mesh[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            int corners=mesh[(int)Mesh.ArrayType.Index].AsInt32Array().Length;
            Require(corners<=33,"Entrance render upload exceeded the declared triangle bound");triangles+=corners/3;
            var slice=part["atlas"].AsGodotDictionary();var values=MemoryMarshal.Cast<byte,float>(slice["bytes"].AsByteArray());
            int stride=slice["texels_per_vertex"].AsInt32()*4;
            Require(slice["vertices"].AsInt32()==points.Length,"Entrance material atlas lost its vertex correspondence");
            for(int index=0;index<points.Length;index++)
                Require(values[index*stride]==points[index].X+.5f&&values[index*stride+stride-1]==points[index].Z+4,
                    "Reindexed VERTEX_ID fetches the wrong entrance material payload");
        }
        Require(triangles==collision.Length/3,"Entrance partition lost a rendered triangle");
        var physical=new List<Vector3>();
        foreach(var value in product["collision_parts"].AsGodotArray())
        {
            var faces=value.AsVector3Array();Require(faces.Length<=33,"Entrance collision upload exceeded the declared triangle bound");physical.AddRange(faces);
        }
        Require(physical.SequenceEqual(collision),"Entrance publication changed canonical collision triangles");
        foreach(var value in product["surface_parts"].AsGodotArray())
            Require(!value.AsGodotDictionary().ContainsKey("collision_faces"),"Render-only partition retained a duplicate physical payload");
        // Exercise the same shared-source material path used by the live
        // default cave entrance. Separate parts must retain unique bindings.
        using var renderer=new CaveSurfaceRenderer();
        using var parentMaterial=new ShaderMaterial{Shader=CaveSurfaceShader.SharedTerrain(GD.Load<Shader>("res://shaders/terrain_biomes.gdshader"))};
        Require(CaveSurfaceShader.IsSharedTerrain(parentMaterial.Shader),"Shared terrain template fixture was not admitted");
        parentMaterial.SetShaderParameter("extension_payload_enabled",false);
        parentMaterial.SetShaderParameter("texture_blend_sharpness",7.25f);
        var compactShader=CaveSurfaceRenderer.SharedGrassAndCoastTerrain(parentMaterial.Shader);
        Require(compactShader is not null&&CaveSurfaceShader.IsSharedTerrain(compactShader)&&compactShader!=parentMaterial.Shader,
            "The built-in grass/coast-only entrance program was not specialized");
        var atlasBytes=atlas["bytes"].AsByteArray();
        Require(!PredatorIsle.Rendering.TerrainShaderPreparation.IsEntrancePrepared(compactShader!),
            "Source specialization alone incorrectly certified a rendered pipeline");
        Require(CaveSurfaceRenderer.SharedEntranceShader(parentMaterial,atlas,atlasBytes)==compactShader,
            "A grass/coast-only atlas did not select the cached specialized program");
        parentMaterial.SetShaderParameter("extension_payload_enabled",true);
        var extensionShader=CaveSurfaceRenderer.SharedEntranceShader(parentMaterial,atlas,atlasBytes);
        Require(extensionShader!=compactShader&&CaveSurfaceShader.IsSharedTerrain(extensionShader)&&
            extensionShader.Code.Contains("uniform bool extension_payload_enabled=false;",StringComparison.Ordinal),
            "An extension-enabled entrance discarded its extension sampler");
        parentMaterial.SetShaderParameter("extension_payload_enabled",false);
        var mixedLanes=(float[])lanes.Clone();mixedLanes[5]=.5f;
        using var mixed=payload.CompactAtlas(mixedLanes);
        var mixedBytes=mixed["bytes"].AsByteArray();
        Require(CaveSurfacePayload.LandBiomeMask(mixed,mixedBytes)==1,
            "A single nonzero jungle owner was not detected in a compact atlas");
        var mixedShader=CaveSurfaceRenderer.SharedEntranceShader(parentMaterial,mixed,mixedBytes);
        Require(mixedShader!=compactShader&&CaveSurfaceShader.IsSharedTerrain(mixedShader)&&
            mixedShader.Code.Contains("if(jungle_control.z>.001)",StringComparison.Ordinal)&&
            !mixedShader.Code.Contains("if(forest_control.z>.001)",StringComparison.Ordinal),
            "Mixed entrance specialization dropped an occupied branch or retained an absent one");
        mixed[CaveSurfacePayload.EntranceLandMask]=2;
        Require(CaveSurfacePayload.GroupLandBiomeMask(mixed,mixedBytes)==3,
            "Source-group classification omitted the local nonzero owner");
        var malformed=mixed.Duplicate();malformed["texels_per_vertex"]=0;
        Require(CaveSurfacePayload.LandBiomeMask(malformed,mixedBytes)==CaveSurfacePayload.AllLandBiomes,
            "Malformed material encoding incorrectly admitted a reduced shader");
        using var interior=new ShaderMaterial{Shader=GD.Load<Shader>("res://shaders/default_cave_rock.gdshader")};
        using var sources=new D{["terrain"]=new D{["origin"]=Vector3.Zero,["material"]=parentMaterial}};
        using var publication=renderer.BeginPublication(product,sources,interior,0,false,true);
        while(!publication.Complete)publication.Step();
        Require(publication.MaterialTemplateCount==1&&publication.UploadedSurfaceParts==product["surface_parts"].AsGodotArray().Count,
            "A single entrance source rebuilt its material template for every partition");
        var result=publication.TakeResult();var node=result["node"].As<MeshInstance3D>();
        try
        {
            Require(node.Mesh.GetSurfaceCount()==publication.UploadedSurfaceParts,"Template reuse changed the mesh surface inventory");
            var materials=new HashSet<ulong>();
            for(int i=0;i<node.Mesh.GetSurfaceCount();i++)
            {
                var material=node.Mesh.SurfaceGetMaterial(i) as ShaderMaterial;
                Require(material is not null&&material.Shader==compactShader&&materials.Add(material.GetInstanceId()),
                    "Independent VERTEX_ID partitions shared a mutable material or lost the correct specialized shader");
                Require(Math.Abs(material!.GetShaderParameter("texture_blend_sharpness").AsDouble()-7.25)<.0001,
                    "Shader specialization lost a retained parent material uniform");
            }
        }
        finally{node.Free();renderer.ReleaseCachedReferences();}
    }
    private void Frontiers()
    {
        using var helper=new CaveStreamFrontiers();using var cells=new D();using var material=new StandardMaterial3D();
        var nodes=new List<MeshInstance3D>();
        for(int x=0;x<20;x++)
        {
            var key=new Vector3I(x,0,0);var node=new MeshInstance3D();AddChild(node);nodes.Add(node);cells[key]=node;
            var face=new A();face.Resize((int)Mesh.ArrayType.Max);face[(int)Mesh.ArrayType.Vertex]=new[]{Vector3.Zero,Vector3.Up,Vector3.Back};
            helper.attach(node,new D{[0]=face,[1]=face},material,false);
        }
        helper.Synchronize(cells,true,false);cells.Remove(new Vector3I(10,0,0));nodes[10].QueueFree();
        int visited=helper.SynchronizeChanged(cells,new[]{new Vector3I(10,0,0)},true,false);
        Require(visited<=6,"One residency change scanned the entire resident cave set");
        string Snapshot()=>string.Join(";",cells.Select(p=>
        {
            var root=p.Value.As<Node>().GetNode<Node3D>("CaveFrontiers");
            return p.Key+":"+string.Join(",",root.GetChildren().Select(child=>child.GetNode<StaticBody3D>("FrontierCollision").CollisionLayer));
        }));
        string before=Snapshot();helper.Synchronize(cells,true,false);
        Require(before==Snapshot(),"Incremental frontier ownership differs from the complete safety recomputation");
        foreach(var node in nodes)if(GodotObject.IsInstanceValid(node)&&!node.IsQueuedForDeletion())node.QueueFree();
    }
    private D LocalDiscovery(Vector3I focus,Vector2I region,int margin,bool verifyExpansion)
    {
        using var keep=new TerrainBenchmarkResources();
        var terrain=keep.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
        var caves=keep.Retain(GD.Load<Resource>("res://config/caves/cave_settings.tres"));
        using var local=new CaveWorkload();using var regional=new CaveWorkload();using var expanded=new CaveWorkload();
        Require(local.configure(terrain,caves,73921,0)&&regional.configure(terrain,caves,73921,0)&&
            expanded.configure(terrain,caves,73921,0),"Local discovery configuration failed");
        var clock=System.Diagnostics.Stopwatch.StartNew();
        var map=local.BuildAuthoritativeLocalMap(focus,margin);double localMs=clock.Elapsed.TotalMilliseconds;
        Require(!map.ContainsKey("error"),"Authoritative local map failed: "+GetReason(map));
        Require(map["regions"].AsGodotArray().Count==1,"Central query waited for unrelated regional discovery");
        D? expansion=null;double expansionMs=0;
        if(verifyExpansion)
        {
            foreach(var owner in local.network._regions)
                Require(expanded.network.ImportCompletedRegion(owner.Key.AsVector2I(),owner.Value.AsGodotDictionary()),
                    "Expanded authoritative scope rejected a complete immutable regional plan");
            clock.Restart();expansion=expanded.BuildAuthoritativeLocalMap(focus,2);expansionMs=clock.Elapsed.TotalMilliseconds;
            Require(!expansion.ContainsKey("error")&&expansion["regions"].AsGodotArray().Count==2,
                "Predictive expansion did not complete both finite owners");
        }
        clock.Restart();var full=regional.discover(region);double regionalMs=clock.Elapsed.TotalMilliseconds;
        Require(!full.ContainsKey("error"),"Regional reference discovery failed: "+GetReason(full));
        var candidates=map["cells"].AsGodotArray().Select(v=>v.AsVector3I()).OrderBy(k=>k.DistanceSquaredTo(focus)).Take(2).ToArray();
        Require(candidates.Length>0,"Local parity fixture produced no cave geometry");
        foreach(var key in candidates)
        {
            var origin=(Vector3)key*64;
            for(int z=0;z<=64;z+=8)for(int y=0;y<=64;y+=8)for(int x=0;x<=64;x+=8)
            {
                var point=origin+new Vector3(x,y,z);
                Require(Math.Abs(((CaveField)local.field).sample(point)-((CaveField)regional.field).sample(point))<1e-9,
                    "Nearby geometry changes after the complete regional map arrives at "+point);
                if(verifyExpansion)Require(Math.Abs(((CaveField)local.field).sample(point)-((CaveField)expanded.field).sample(point))<1e-9,
                    "Predictive expansion changed the current cell's canonical density at "+point);
            }
            using var first=local.build(key,false);using var second=regional.build(key,false);
            Require(GD.VarToBytes(first).AsSpan().SequenceEqual(GD.VarToBytes(second)),"Local/full final decorated mesh or biome attributes differ at "+key);
            if(verifyExpansion)
            {
                using var widened=expanded.build(key,false);
                Require(GD.VarToBytes(first).AsSpan().SequenceEqual(GD.VarToBytes(widened)),
                    "Predictive expansion changed a complete decorated mesh at "+key);
            }
        }
        // The forecast-only path is a real production map, not a
        // region-coordinate cache alias or permission to publish incomplete
        // boundary geometry.
        var forecast=local.BuildProvisionalMap(region,local.network.region(region));
        Require(!forecast.ContainsKey("error")&&forecast.ContainsKey("authoritative_local")&&forecast.ContainsKey("partial_region"),
            "Forecast did not retain the authoritative owner contract");
        var coverage=forecast["authoritative_regions"].AsGodotDictionary();
        foreach(var raw in forecast["entrances"].AsGodotArray())
        {
            var mouth=raw.AsGodotDictionary();var columns=mouth["columns"].AsGodotDictionary();
            foreach(var columnRaw in columns.Keys)
            {
                var column=columnRaw.AsVector2I();
                Require(CaveTraversalPlan.LocalAffectedRegions(new Vector3I(column.X,0,column.Y)).All(owner=>coverage.ContainsKey(owner)),
                    "Forecast admitted a mouth requiring an uncompiled owner");
            }
            Require(full["entrances"].AsGodotArray().Any(v=>
                v.AsGodotDictionary()["point"].AsVector3()==mouth["point"].AsVector3()&&
                v.AsGodotDictionary()["columns"].AsGodotDictionary().RecursiveEqual(columns)),
                "Forecast entrance differs from full discovery");
        }
        foreach(var key in candidates)
        {
            using var anticipated=local.build(key,false);using var final=regional.build(key,false);
            Require(GD.VarToBytes(anticipated).AsSpan().SequenceEqual(GD.VarToBytes(final)),
                "Forecast mesh differs from the complete regional geometry at "+key);
        }
        Require(local.use_bundle(full),"Same-coordinate full bundle was rejected");
        var fullMembership=local.field.Get("chunks").AsGodotDictionary();
        Require(fullMembership.Count==full["cells"].AsGodotArray().Count&&
            full["cells"].AsGodotArray().All(key=>fullMembership.ContainsKey(key)),
            "Unstamped full bundle reused a different local scope with the same region coordinate");
        return new(){["focus"]=focus,["margin_cells"]=margin,["local_ms"]=localMs,["regional_ms"]=regionalMs,
            ["expanded_ms"]=expansionMs,["expanded_regions"]=expansion is null?0:expansion["regions"].AsGodotArray().Count,
            ["local_regions"]=map["regions"].AsGodotArray().Count,
            ["regional_regions"]=full["regions"].AsGodotArray().Count,["compared_final_cells"]=candidates.Length};
    }
    private static string GetReason(D map)=>map.TryGetValue("error",out var error)?error.AsString():"";
}

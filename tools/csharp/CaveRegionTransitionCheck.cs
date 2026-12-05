using Godot;
using System;
using System.Threading.Tasks;
using System.Reflection;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;

namespace PredatorIsle.Checks;

/// <summary>Exercises completed regional reuse across a real stream interest
/// transition, without waiting for an unrelated full cave map to finish.</summary>
internal static class CaveRegionTransitionCheck
{
    internal static async Task RunForecast(Node owner,Action<bool,string> require)
    {
        bool generated=Array.IndexOf(OS.GetCmdlineUserArgs(),"forecast-generated")>=0;
        var world=GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate();
        var terrain=world.GetNode<ChunkTerrain>("Terrain");terrain.world_seed=generated?2831:73921;
        var camera=world.GetNode<Camera3D>("FreeCamera");camera.Position=new Vector3(-20,250,70);
        owner.AddChild(world);camera.GlobalPosition=new Vector3(-20,250,70);
        var stream=terrain.GetNode<CaveStreamer>("CaveStreaming");
        ulong deadline=Time.GetTicksMsec()+(generated?120000UL:30000UL);
        try
        {
            while(stream._region!=new Vector2I(-1,0))
            {
                require(Time.GetTicksMsec()<deadline,"Forecast handoff fixture never entered its initial region");
                await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            using var worker=stream.worker();require(worker is not null,"Forecast handoff worker unavailable");
            Godot.Collections.Dictionary? map;
            if(generated)
            {
                var generation=Task.Run(()=>worker!.discover(Vector2I.Zero));
                while(!generation.IsCompleted)
                {
                    require(Time.GetTicksMsec()<deadline,"Generated forecast fixture did not finish its complete graph");
                    await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
                }
                map=await generation;
            }
            else map=worker!.ReadStartupMap(Vector2I.Zero);
            require(map is not null,"Forecast handoff fixture requires the validated full spawn map");
            var forecast=new Godot.Collections.Dictionary{["valid"]=true,["map"]=map!,
                ["map_bytes"]=TerrainPayloadMemory.Estimate(map!)};
            typeof(CaveStreamer).GetField("forecastSurface",BindingFlags.Instance|BindingFlags.NonPublic)!.SetValue(stream,forecast);
            camera.GlobalPosition=new Vector3(20,250,70);
            while(stream._region!=Vector2I.Zero)
            {
                require(Time.GetTicksMsec()<deadline,"Forecast handoff fixture never crossed the region boundary");
                await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            require(!stream._discovery_pending&&stream.discovery_progress["forecast"].AsBool()&&
                stream._bundle["cell"].AsVector2I()==Vector2I.Zero&&stream.CanRetireSurface,
                "A validated full forecast did not replace discovery on the actual stream transition");
            GD.Print($"CAVE_FORECAST_HANDOFF seed={terrain.world_seed} generated={generated} real stream adopted complete map without rediscovery");
        }
        finally { world.QueueFree(); }
    }

    internal static async Task Run(Node owner,Action<bool,string> require)
    {
        var world=GD.Load<PackedScene>("res://scenes/main.tscn").Instantiate();
        var terrain=world.GetNode<ChunkTerrain>("Terrain");terrain.world_seed=2831;
        var camera=world.GetNode<Camera3D>("FreeCamera");
        camera.Position=new Vector3(1526,250,100);
        owner.AddChild(world);camera.GlobalPosition=new Vector3(1526,250,100);
        var stream=terrain.GetNode<CaveStreamer>("CaveStreaming");
        ulong deadline=Time.GetTicksMsec()+90000;
        int Count()=>stream.EntranceDiagnostics["regional_cache"].AsGodotDictionary()["regions"].AsInt32();
        long Hits()=>stream.EntranceDiagnostics["regional_cache"].AsGodotDictionary()["hits"].AsInt64();
        try
        {
            while(stream._region!=Vector2I.Zero||Count()<3)
            {
                require(terrain.last_error.Length==0&&stream.last_error.Length==0,
                    "Initial cave region streaming failed: "+terrain.last_error+" "+stream.last_error);
                require(Time.GetTicksMsec()<deadline,"Initial regional products never completed");
                await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            int retained=Count();long before=Hits();long generation=stream._generation;
            camera.GlobalPosition=new Vector3(1546,250,100);
            while(stream._region!=Vector2I.Right||Hits()<=before)
            {
                require(terrain.last_error.Length==0&&stream.last_error.Length==0,
                    "Moved cave region streaming failed: "+terrain.last_error+" "+stream.last_error);
                require(Time.GetTicksMsec()<deadline,"Moved cave region did not reuse an overlapping completed product");
                await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            require(stream._generation>generation&&Count()>0&&Hits()>before,
                "Region transition did not preserve and reuse completed products");
            GD.Print($"CAVE_REGION_TRANSITION retained={retained} final={Count()} reused={Hits()-before} generation={stream._generation}");
        }
        finally { world.QueueFree(); }
    }
}

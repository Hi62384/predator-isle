using Godot;
using System;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Exercises the real authority scene with caves enabled. This is a
/// server/client generation and actor-residency check, not a network transport test.</summary>
internal static class CaveAuthorityChecks
{
    internal static async Task<D> Run(Node owner, Action<bool,string> require)
    {
        var terrain=GD.Load<PackedScene>("res://scenes/terrain_server.tscn").Instantiate<ChunkTerrain>();
        var actors=new[] { new Node3D{Name="CaveActor1"}, new Node3D{Name="CaveActor2"} };
        terrain.authority_radius_metres=32;
        owner.AddChild(terrain);
        foreach(var actor in actors)owner.AddChild(actor);
        try
        {
            require(terrain.cave_settings.Get("enabled").AsBool(),"Authority cave fixture silently disabled cave streaming");
            using var server=new CaveWorkload();using var client=new CaveWorkload();
            require(server.configure(terrain._settings_snapshot,terrain.cave_settings,terrain.world_seed,terrain.water_level),"Authority cave worker configuration rejected");
            require(client.configure(terrain._settings_snapshot,terrain.cave_settings,terrain.world_seed,terrain.water_level),"Client cave worker configuration rejected");
            D? selected=null;D[]? anchors=null;Vector2I selectedCell=default;
            // Fixed ordered production-world cohort. A rejection is reported;
            // selection only needs two safe residency targets for this fixture.
            var searched=new A();
            foreach(var cell in new[] { Vector2I.Zero,Vector2I.Right,Vector2I.Down,Vector2I.Left,Vector2I.Up })
            {
                var map=server.BuildLocalMap(cell);var region=map["regions"].AsGodotArray()[0].AsGodotDictionary();
                if(!region["valid"].AsBool()){searched.Add(new D{["cell"]=cell,["walking_anchors"]=0});continue;}
                var points=region["nodes"].AsGodotArray().Select(v=>v.AsGodotDictionary())
                    .Where(n=>n.ContainsKey("walking_anchor")&&n["walking_anchor"].AsBool()&&
                        terrain.get_height_at(n["point"].AsVector3())-n["point"].AsVector3().Y>100)
                    .OrderBy(n=>n["id"].AsString(),StringComparer.Ordinal).ToArray();
                searched.Add(new D{["cell"]=cell,["walking_anchors"]=points.Length});
                if(points.Length<2)continue;
                selected=map;anchors=new[]{points[0],points[1]};selectedCell=cell;break;
            }
            require(selected is not null&&anchors is not null,"Fixed authority cohort contains fewer than two supported buried anchors");
            // Discover neighbours first on the other peer. Streaming order and
            // graphics residency must not change canonical geometry or identity.
            client.BuildLocalMap(selectedCell+Vector2I.Right);
            client.BuildLocalMap(selectedCell+Vector2I.Down);
            var peer=client.BuildLocalMap(selectedCell);
            var canonical=selected!.Duplicate();canonical.Remove(CaveCompiledFields.BundleId);
            var peerCanonical=peer.Duplicate();peerCanonical.Remove(CaveCompiledFields.BundleId);
            require(GD.VarToBytes(canonical).AsSpan().SequenceEqual(GD.VarToBytes(peerCanonical)),"Authority/client geology changed with discovery order");
            require(server.MapSignature()==client.MapSignature(),"Authority/client baked geometry identity differs");
            require(server.use_bundle(selected)&&client.use_bundle(peer),"Authority/client local cave field rejected");
            var identity=terrain.get_world_identity()["sha256"].AsString();
            var clientIdentity=TerrainWorldIdentity.Create(terrain.world_seed,terrain.water_level,terrain._settings_snapshot,terrain.cave_settings);
            require(identity==clientIdentity["sha256"].AsString(),"Authority/client world handshake differs");
            var timings=new A();var positions=new A();
            for(int i=0;i<actors.Length;i++)
            {
                var point=anchors![i]["point"].AsVector3()+Vector3.Up*2;
                actors[i].GlobalPosition=point;positions.Add(new A{point.X,point.Y,point.Z});
                var cell=(Vector3I)(point/64).Floor();
                var a=server.build_cell(cell);var b=client.build_cell(cell);
                require(a["valid"].AsBool()&&a["arrays"].AsGodotArray().Count>0,"Authority anchor has no generated collision-source geometry");
                require(GD.VarToBytes(a).AsSpan().SequenceEqual(GD.VarToBytes(b)),"Authority/client mesh, collision or biome payload differs");
                ulong firstStream=terrain._cave_streamer?.GetInstanceId()??0;
                require(terrain.register_collision_actor(i+1,actors[i]),"Authority rejected a valid underground actor");
                if(i>0)require(terrain._cave_streamer?.GetInstanceId()==firstStream,"A joining cave actor replaced the existing primary stream");
                long began=Stopwatch.GetTimestamp();
                await WaitReady(i+1);
                timings.Add(Stopwatch.GetElapsedTime(began).TotalMilliseconds);
                for(int j=0;j<=i;j++)CheckFloor(j);
            }
            terrain.unregister_collision_actor(1);
            await WaitReady(2);
            CheckFloor(1);
            require(!terrain.collision_actor_ready(1),"Unregistered cave actor retained readiness");
            require(identity==terrain.get_world_identity()["sha256"].AsString(),"Actor admission changed canonical world identity");
            terrain.unregister_collision_actor(2);
            await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
            require(terrain.get_loaded_chunk_count()==0&&terrain._cave_streamer is null,"Authority retained residency after its last cave actor left");
            return new D{["seed"]=terrain.world_seed,["selected_region"]=selectedCell,["searched_regions"]=searched,
                ["actors"]=positions,["actor_ready_ms"]=timings,["world_identity"]=identity,
                ["scope"]="Actual authority scene, two buried actors, independent peer geometry/payload equality, live cave-floor rays, join retention, primary promotion and cleanup. No network transport or graphical performance assertion."};

            async Task WaitReady(int id)
            {
                long began=Stopwatch.GetTimestamp();
                while(!terrain.collision_actor_ready(id))
                {
                    require(terrain.last_error.Length==0,"Authority terrain worker failed: "+terrain.last_error);
                    foreach(var stream in terrain.GetChildren().OfType<CaveStreamer>())
                        require(stream.last_error.Length==0,"Authority cave worker failed: "+stream.last_error);
                    require(Stopwatch.GetElapsedTime(began).TotalSeconds<120,"Authority cave actor timed out: "+id+" "+terrain.get_partition_debug());
                    await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.PhysicsFrame);
                }
                await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.PhysicsFrame);
            }
            void CheckFloor(int index)
            {
                var point=actors[index].GlobalPosition;
                using var ray=PhysicsRayQueryParameters3D.Create(point,point-Vector3.Up*12,1);
                var hit=actors[index].GetWorld3D().DirectSpaceState.IntersectRay(ray);
                require(hit.Count>0&&hit["collider"].AsGodotObject() is StaticBody3D body&&body.Name=="CaveCollision",
                    "Authoritative cave actor has no matching live cave-floor collision: "+point);
            }
        }
        finally
        {
            terrain.Free();foreach(var actor in actors)actor.Free();
        }
    }
}

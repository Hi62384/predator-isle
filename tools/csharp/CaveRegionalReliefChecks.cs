using Godot;
using System;
using System.Linq;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>A remote crystal or magma chamber must not enable floor relief in
/// an already authoritative local chamber. Exercise the precise former leak,
/// then compare scalar, biome, final mesh and retained compiled snapshots.</summary>
internal static class CaveRegionalReliefChecks
{
    internal static D Run(Action<bool,string> require)
    {
        require(CaveTraversalPlan.FitsConnection(Vector2I.Zero,Vector2I.Right,
            new[]{new Vector3(1520,0,1700),new Vector3(1550,0,1700)},28),
            "Safe pair-owned connection was rejected");
        require(!CaveTraversalPlan.FitsConnection(Vector2I.Zero,Vector2I.Right,
            new[]{new Vector3(1520,0,1900),new Vector3(1550,0,1900)},28),
            "A cross-region connection escaped its owners along the shared border");
        var rows=new A();var surface=Callable.From<double,double,double>((x,z)=>200);
        using var regions=new CaveBiomeRegions();
        foreach(string biome in new[]{"crystal","magma"})
        {
            D Region(Vector2I key,string id,bool relief)
            {
                var point=new Vector3(key.X*1536+288,-20,key.Y*1536+288);
                var room=new D{["id"]=id,["level"]=1,["point"]=point,["chamber_radius"]=20d,["chamber_height"]=18d};
                var candidate=new D{["id"]=id+"/"+biome,["biome_id"]=biome,["anchor"]=id,
                    ["point"]=point,["reach_m"]=100d,["transition_m"]=20d,["distances"]=new D{[id]=0d},["connected_growth"]=true};
                return new D{["valid"]=true,["id"]=key,["nodes"]=new A{room},["edges"]=new A(),
                    ["traversability_first"]=true,["geological_seed"]=73921L,["geological_stratigraphy"]=true,
                    ["cave_floor_relief"]=relief?new D{[biome]=.65}:new D(),
                    ["cave_biome_regions"]=new D{["fallback"]="default",["candidates"]=new A{candidate},["edges"]=new A()}};
            }
            var local=Region(Vector2I.Zero,"local",false);var remote=Region(new Vector2I(3,0),"remote",true);
            var localRegions=new A{local};var fullRegions=new A{local,remote};var reverseRegions=new A{remote,local};
            using var a=new CaveField{maximum_depth=-1000,minimum_roof=10};
            using var b=new CaveField{maximum_depth=-1000,minimum_roof=10};
            using var reverse=new CaveField{maximum_depth=-1000,minimum_roof=10};
            using var former=new CaveField{maximum_depth=-1000,minimum_roof=10};
            require(a.compile(localRegions,surface,new A(),regions.combine(localRegions,new A()))&&
                b.compile(fullRegions,surface,new A(),regions.combine(fullRegions,new A()))&&
                reverse.compile(reverseRegions,surface,new A(),regions.combine(reverseRegions,new A()))&&
                former.compile(fullRegions,surface,new A(),regions.combine(fullRegions,new A())),
                "Regional relief regression field rejected");
            former.RegionalFloorRelief.Clear(); // Reproduce the original global-relief behavior.
            int samples=0;double oldMaximumDelta=0;
            var points=new System.Collections.Generic.List<Vector3>();
            foreach(float y in new[]{-.2f,.02f,.2f,.6f,1f,4f,6f})
                for(int z=-8;z<=8;z+=2)for(int x=-8;x<=8;x+=2)
                {
                    var point=new Vector3(288+x,-20+y,288+z);points.Add(point);
                    double value=a.sample(point);samples++;
                    require(value==b.sample(point)&&value==reverse.sample(point),
                        $"Remote {biome} relief changed authoritative local density at {point}");
                    require(a.biome_weights_at(point,new A{biome})==b.biome_weights_at(point,new A{biome}),
                        "Regional relief changed finalized biome weights");
                    oldMaximumDelta=Math.Max(oldMaximumDelta,Math.Abs(value-former.sample(point)));
                }
            require(oldMaximumDelta>.1,"Regional relief fixture did not reproduce the former remote-region leak");
            using var mesher=new CaveMesher{SmoothSurface=true};var cell=new Vector3I(4,-1,4);
            using var localMesh=mesher.build(a,cell,2);using var fullMesh=mesher.build(b,cell,2);
            require(localMesh.Count>0&&GD.VarToBytes(localMesh).AsSpan().SequenceEqual(GD.VarToBytes(fullMesh)),
                "Remote biome relief changed final local collision-source mesh bytes");
            using var adopted=new CaveField{maximum_depth=-1000,minimum_roof=10};
            adopted.AdoptGeometry(b.ShareGeometry(),surface);b.clear();
            foreach(var p in points)require(a.sample(p)==adopted.sample(p),
                "Compiled field sharing lost immutable regional floor relief");
            var localRelief=Region(Vector2I.Zero,"local",true);var withRelief=new A{localRelief};
            using var shaped=new CaveField{maximum_depth=-1000,minimum_roof=10};
            require(shaped.compile(withRelief,surface,new A(),regions.combine(withRelief,new A())),"Local biome relief failed compilation");
            require(points.Any(p=>Math.Abs(shaped.sample(p)-a.sample(p))>.1),
                "Regional determinism fix removed actual local biome floor relief");
            local["cave_thermal_sources"]=new A{new D{["point"]=new Vector3(5000,-20,288),["radius"]=16d,["height"]=12d,["heat"]=1d}};
            require(!a.compile(localRegions,surface,new A(),regions.combine(localRegions,new A())),
                "Hybrid thermal field escaped its source-region influence bound");
            rows.Add(new D{["biome"]=biome,["scalar_samples"]=samples,["former_maximum_scalar_error"]=oldMaximumDelta,
                ["final_mesh_byte_parity"]=true,["shared_snapshot_parity"]=true,["local_relief_retained"]=true});
        }
        return new D{["cases"]=rows,["scope"]="Remote relief activation, exact scalar/biome/final mesh parity, local biome relief preservation, and immutable compiled-snapshot lifetime."};
    }
}

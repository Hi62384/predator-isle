using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>
/// Captures a candidate layout baseline without changing acceptance hashes.
/// Selection requires separate final-mesh, traversal and rendering evidence.
/// </summary>
internal static class CaveLayoutBaselineCapture
{
    internal static D Run(Action<bool,string> require)
    {
        using var ground=new CaveDiscoveryFixture();
        CaveNetwork Network()
        {
            var graph=new CaveNetwork{activity=1};
            graph.configure(new Callable(ground,"_get_height"),new Callable(ground,"water"),17);return graph;
        }
        var fixture=new Vector2I(-1,1);
        using var synchronous=Network();using var sliced=Network();using var restarted=Network();
        var reference=synchronous.region(fixture);byte[] expected=GD.VarToBytes(reference);
        require(reference["valid"].AsBool()&&reference["traversability_first"].AsBool(),
            "New canonical synthetic fixture is not an active traversable region");
        int slices=0;D actual;
        while(!sliced.TryRegion(fixture,2,out actual))
        {
            require(++slices<100000&&!sliced._regions.ContainsKey(fixture),"Partial regional baseline leaked or did not progress");
        }
        require(expected.AsSpan().SequenceEqual(GD.VarToBytes(actual)),"Synchronous and sliced baseline bytes differ");
        require(!restarted.TryRegion(fixture,.000001,out _),"Cancellation baseline did not park an unfinished plan");
        using(var cancellation=new CancellationTokenSource())
        {
            cancellation.Cancel();bool observed=false;
            using(CaveJobCancellation.Enter(cancellation.Token))
                try{restarted.TryRegion(fixture,2,out _);}catch(OperationCanceledException){observed=true;}
            restarted.CancelPendingRegion();require(observed,"Baseline cancellation was not observed");
        }
        require(expected.AsSpan().SequenceEqual(GD.VarToBytes(restarted.region(fixture))),"Cancelled/restarted baseline bytes differ");
        using var sources=new CaveSavedConfigurationChecks.Anchor();
        using var forward=new CaveWorkload();using var reverse=new CaveWorkload();
        foreach(var work in new[]{forward,reverse})require(work.configure(sources.Roots[CaveSavedConfigurationChecks.RootPaths[0]],
            sources.Roots[CaveSavedConfigurationChecks.RootPaths[1]],73921,0),"Production baseline configuration failed");
        var fixedRegions=new[]{Vector2I.Zero,new Vector2I(-1,0),new Vector2I(-1,1)};
        var bytes=new Dictionary<Vector2I,byte[]>();var rows=new A();
        foreach(var region in fixedRegions)
        {
            GD.Print($"CAVE_LAYOUT_CAPTURE production seed73921 region={region}");
            var generated=forward.network.region(region);
            require(generated["valid"].AsBool()&&generated["traversability_first"].AsBool(),
                "Production baseline region became inactive or used a retired generator: "+region);
            bytes.Add(region,GD.VarToBytes(generated));
        }
        foreach(var region in fixedRegions.Reverse())
            require(bytes[region].AsSpan().SequenceEqual(GD.VarToBytes(reverse.network.region(region))),
                "Production baseline changes with region discovery order: "+region);
        foreach(var region in fixedRegions)rows.Add(Row(region,bytes[region]));
        return new D{["platform_key"]=CaveCanonicalBaselines.CurrentPlatform().ToString(),
            ["algorithm_revision"]=CaveTraversalPlan.AlgorithmRevision,["world_signature"]=forward.MapSignature(),
            ["synthetic_seed"]=17,["synthetic"]=Row(fixture,expected),["synthetic_slices"]=slices,
            ["production_seed"]=73921,["production"]=rows,["independent_generation_order_identical"]=true,
            ["cancelled_restart_identical"]=true,["acceptance_hashes_modified"]=false,
            ["scope"]="Candidate complete payload hashes from independently configured synchronous/sliced/restarted and reversed-order generation. Requires separate accepted final geometry, collision and rendered evidence before baseline selection."};
    }
    private static D Row(Vector2I region,byte[] bytes)=>new(){["region"]=new A{region.X,region.Y},
        ["payload_bytes"]=bytes.Length,["sha256"]=Convert.ToHexString(SHA256.HashData(bytes))};
}

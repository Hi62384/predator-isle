using Godot;
using System;
using System.Linq;
using PredatorIsle.Caves;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class SurfaceBatchChecks
{
    internal static void Run(Action<bool, string> require)
    {
        var shared=new CaveEntranceParentSnapshot();int builds=0;
        var sharedResults=new A?[8];
        System.Threading.Tasks.Parallel.For(0,sharedResults.Length,i=>
            sharedResults[i]=shared.GetOrBuild(()=>{System.Threading.Interlocked.Increment(ref builds);return new A{17};}));
        require(builds==1&&sharedResults.All(value=>ReferenceEquals(value,sharedResults[0])),
            "Parallel entrance jobs did not share exactly one parent snapshot.");
        var retry=new CaveEntranceParentSnapshot();bool failed=false;
        try{retry.GetOrBuild(()=>throw new InvalidOperationException("fixture"));}catch(InvalidOperationException){failed=true;}
        require(failed&&retry.GetOrBuild(()=>new A{23}) is {Count:1},
            "A failed parent snapshot build prevented a later entrance job from retrying.");
        var mouth=new Vector3(-130,20,198);
        foreach(float offset in new[]{-420f,-300f,-96f,0f,96f,420f})
            require(SurfaceStreamingPolicy.RetainPublishedMouth(mouth,mouth+new Vector3(0,100,offset),Vector3.Inf),
                "Published mouth lost its bounded flyby retention envelope");
        require(!SurfaceStreamingPolicy.RetainPublishedMouth(mouth,mouth+new Vector3(0,100,500),Vector3.Inf),
            "Distant published mouth never retired");
        require(SurfaceStreamingPolicy.RetainPublishedMouth(mouth,mouth+new Vector3(0,100,500),mouth+Vector3.Right*120),
            "Flyby retirement ignored the protected player's nearby entrance");

        bool Equal(Variant a, Variant b) => GD.VarToBytes(a).SequenceEqual(GD.VarToBytes(b));
        var script = GD.Load<GDScript>("res://scripts/caves/surface_batch.gd");
        foreach (int count in new[] { 0, 1, 2, 4, 9, 64, 65 })
        {
            using var old = script.New().AsGodotObject(); using var current = new SurfaceBatch();
            var columns = new D(); for (int i = count - 1; i >= 0; i--) columns[new Vector2I(i / 8 - 4, i % 8 - 4)] = true;
            var request = new D { ["columns"] = columns };
            bool accepted = old.Call("configure", 31, 9, request).AsBool();
            require(accepted == current.configure(31, 9, request), "Surface batch configuration differs");
            if (!accepted) continue;
            require(Equal(old.Call("assemble"), current.assemble()), "Incomplete batch accepted");
            var parts = new System.Collections.Generic.List<D>();
            while (current.pending())
            {
                var part = current.take(); require(Equal(old.Call("take"), part), "Surface work partition differs"); parts.Add(part);
            }
            foreach (var part in parts.AsEnumerable().Reverse())
            {
                int index = part["part"].AsInt32();
                var data = new D { ["valid"] = true, ["owned_columns"] = part["columns"], ["columns"] = columns,
                    ["cells"] = new A { new D { ["key"] = new Vector3I(-index, index, 2) } }, ["ground"] = new D { ["original"] = true } };
                require(!current.accept(30, 9, index, data) && !current.accept(31, 8, index, data), "Stale surface batch accepted");
                require(old.Call("accept", 31, 9, index, data).AsBool() == current.accept(31, 9, index, data), "Part acceptance differs");
                require(!current.accept(31, 9, index, data), "Duplicate part accepted");
            }
            require(current.complete() && Equal(old.Call("assemble"), current.assemble()), "Complete surface batch differs");
        }
        using(var append=new SurfaceBatch())
        {
            var full=new D{[Vector2I.Zero]=true,[Vector2I.Right]=true,[Vector2I.Down]=true};
            var added=new D{[Vector2I.Right]=true,[Vector2I.Down]=true};
            require(append.configure(12,3,new D{["columns"]=full,["source_columns"]=added}),"Append subset rejected");
            var seen=new D();
            while(append.pending())
            {
                var part=append.take();var owned=part["columns"].AsGodotDictionary();
                foreach(var key in owned.Keys){require(added.ContainsKey(key)&&!seen.ContainsKey(key),"Append batch regenerated a retained column");seen[key]=true;}
                require(append.accept(12,3,part["part"].AsInt32(),new D{["valid"]=true,["owned_columns"]=owned,
                    ["columns"]=full,["cells"]=new A(),["ground"]=new D{["original"]=true}}),"Append part rejected");
            }
            require(seen.RecursiveEqual(added)&&append.assemble()["columns"].AsGodotDictionary().RecursiveEqual(full),
                "Append batch did not preserve its full contextual cut and exact new subset");
            require(!append.configure(13,3,new D{["columns"]=full,["source_columns"]=new D{[new Vector2I(9,9)]=true}}),
                "Append batch accepted a column outside its contextual cut");
        }
        using(var granular=new SurfaceBatch())
        {
            var columns=new D();for(int i=0;i<9;i++)columns[new Vector2I(i%3,i/3)]=true;
            require(granular.configure(42,7,new D{["columns"]=columns,["max_parts"]=8}),
                "Granular entrance extraction rejected a valid footprint");
            var parts=new System.Collections.Generic.List<D>();var seen=new D();
            while(granular.pending())
            {
                var part=granular.take();parts.Add(part);
                foreach(var key in part["columns"].AsGodotDictionary().Keys)
                {require(!seen.ContainsKey(key),"Granular extraction duplicated a column");seen[key]=true;}
            }
            require(parts.Count==8&&seen.RecursiveEqual(columns),"Granular extraction lost part of the footprint");
            foreach(var part in parts.AsEnumerable().Reverse())
            {
                int index=part["part"].AsInt32();
                require(granular.accept(42,7,index,new D{["valid"]=true,["owned_columns"]=part["columns"],
                    ["columns"]=columns,["cells"]=new A(),["ground"]=index==0?new D{["original"]=true}:new D()}),
                    "Granular extraction rejected an out-of-order complete part");
            }
            require(granular.complete()&&granular.assemble()["valid"].AsBool(),
                "Granular extraction did not retain the first part's ground cut");
        }
        using(var prioritized=new SurfaceBatch())
        {
            var columns=new D();for(int i=-4;i<=4;i++)columns[new Vector2I(i,0)]=true;
            require(prioritized.configure(43,7,new D{["columns"]=columns,["max_parts"]=8,["focus"]=new Vector3(20,0,20)}),
                "Focused entrance extraction rejected its footprint");
            var first=prioritized.take()["columns"].AsGodotDictionary();
            require(first.Count==1&&first.ContainsKey(Vector2I.Zero),
                "The nearest entrance part must not wait for an extra distant column");
        }
        using var policy = new SurfaceStreamingPolicy(); var oldPolicy = GD.Load<GDScript>("res://scripts/caves/surface_streaming_policy.gd");
        foreach (double depth in new[] { 95.999, 96, 96.001, double.NaN })
        foreach (bool entrance in new[] { false, true })
            require(oldPolicy.Call("can_defer", Vector3.Zero, depth, true, entrance).AsBool() == policy.can_defer(Vector3.Zero, depth, true, entrance), "Deep cover scheduling differs");
    }
}

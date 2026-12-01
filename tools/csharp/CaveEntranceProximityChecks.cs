using Godot;
using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Linq;
using System.Reflection;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Frozen pre-optimization oracle plus live-mutation and allocation evidence.</summary>
internal static class CaveEntranceProximityChecks
{
    internal static D Run(Action<bool,string> require)
    {
        using var stream=new CaveStreamer();
        var method=typeof(CaveStreamer).GetMethod("ApproachingEntrance",BindingFlags.Instance|BindingFlags.NonPublic)!;
        var current=method.CreateDelegate<Func<Vector3,double,bool>>(stream);
        Func<Vector3,double,bool> reference=(point,radius)=>Legacy(stream,point,radius);
        int comparisons=0;
        void Same(Vector3 point,double radius,string phase)
        {
            bool expected=reference(point,radius),actual=current(point,radius);comparisons++;
            require(actual==expected,"Entrance proximity changed the frozen oracle in "+phase+" at "+point+" radius "+radius);
        }
        try
        {
            var columns=new D{[Vector2I.Zero]=false,[new Vector2I(5,0)]=true};
            var negative=new D{[new Vector2I(-3,-2)]=true,[new Vector2I(-2,-2)]=true};
            var mouth=new D{["point"]=new Vector3(0,25,0),["columns"]=columns};
            var mouths=new A{mouth,new D{["point"]=new Vector3(-160,-75,-96),["columns"]=negative},
                new D{["point"]=new Vector3(0,10000,0),["columns"]=new D{[Vector2I.Zero]=true}},
                new D{["point"]=Vector3.Zero,["columns"]=new D()}};
            stream._bundle=new D{["entrances"]=mouths};
            var masks=new[]{new D(),new D{[new Vector2I(100,100)]=true},
                new D{[Vector2I.Zero]=false},new D{[new Vector2I(5,0)]=true},negative.Duplicate(),
                new D{[Vector2I.Zero]=true,[new Vector2I(-3,-2)]=true}};
            byte[] mapBefore=GD.VarToBytes(stream._bundle);
            foreach(var mask in masks)
            {
                stream._surface_columns=mask;byte[] maskBefore=GD.VarToBytes(mask);
                foreach(double radius in new[]{96d,128d})
                {
                    float r=(float)radius;
                    var xs=new[]{-192f,-128f,-64f,0f,32f,64f,320f,384f,
                        64+r,MathF.BitDecrement(64+r),MathF.BitIncrement(64+r),-r,MathF.BitDecrement(-r),MathF.BitIncrement(-r)};
                    var ys=new[]{25f,25-r,MathF.BitDecrement(25-r),MathF.BitIncrement(25-r),
                        25+r,MathF.BitDecrement(25+r),MathF.BitIncrement(25+r),-75f};
                    foreach(float x in xs)foreach(float y in ys)foreach(float z in new[]{-128f,-64f,0f,32f,64f})
                        Same(new Vector3(x,y,z),radius,"boundary matrix");
                    Same(new Vector3(float.NaN,25,0),radius,"nonfinite X");
                    Same(new Vector3(0,float.NaN,0),radius,"nonfinite Y");
                    Same(new Vector3(float.PositiveInfinity,25,0),radius,"infinite X");
                }
                require(maskBefore.AsSpan().SequenceEqual(GD.VarToBytes(mask)),"Entrance proximity mutated its published mask");
            }
            require(mapBefore.AsSpan().SequenceEqual(GD.VarToBytes(stream._bundle)),"Entrance proximity mutated canonical mouth records");
            // The matching published column need not be the nearby column of
            // the same mouth. Values are ignored: false still means key present.
            stream._surface_columns=new D{[Vector2I.Zero]=false};
            require(current(new Vector3(352,25,32),96),"Proximity required the nearby column itself to be published or read mask values");

            int mutations=0;
            void Mutation(Vector3 point,double radius,bool expected,string name)
            {Same(point,radius,name);require(current(point,radius)==expected,"Mutation fixture did not exercise "+name);mutations++;}
            var focus=new Vector3(32,25,32);
            stream._bundle=new D{["entrances"]=new A{mouth}};stream._surface_columns=new D{[Vector2I.Zero]=true};
            Mutation(focus,96,true,"initial live cut");
            mouth["point"]=new Vector3(0,1000,0);Mutation(focus,96,false,"same-record changed height");
            mouth["point"]=new Vector3(0,25,0);Mutation(focus,96,true,"same-record restored height");
            stream._surface_columns.Remove(Vector2I.Zero);stream._surface_columns[new Vector2I(100,100)]=true;
            Mutation(focus,96,false,"equal-count in-place cut change");
            stream._surface_columns.Remove(new Vector2I(100,100));stream._surface_columns[Vector2I.Zero]=true;
            Mutation(focus,96,true,"equal-count cut restoration");
            columns.Remove(Vector2I.Zero);columns[new Vector2I(99,99)]=true;
            Mutation(focus,96,false,"equal-count in-place mouth-column change");
            columns.Remove(new Vector2I(99,99));columns[Vector2I.Zero]=false;
            Mutation(focus,96,true,"mouth-column restoration");
            stream._bundle["entrances"]=new A{new D{["point"]=new Vector3(0,25,0),["columns"]=negative}};
            Mutation(focus,96,false,"equal-count entrance-array replacement");
            stream._bundle["entrances"]=new A{mouth};Mutation(focus,96,true,"entrance-array restoration");
            stream._bundle=new D();Mutation(focus,96,false,"missing entrance member");
            stream._bundle=new D{["entrances"]=new A{mouth}};Mutation(focus,96,true,"bundle replacement");
            stream._surface_columns.Clear();Mutation(focus,96,false,"published cut cleared");

            int savedComparisons=SavedMap(stream,current,reference,require);
            var allocations=AllocationRows(stream,current,reference,require);
            var result=new D{["oracle_comparisons"]=comparisons,["live_mutation_cases"]=mutations,
                ["saved_map_comparisons"]=savedComparisons,["allocations"]=allocations,
                ["allocation_scope"]="Warmed exact current-thread managed allocations for identical production/oracle calls; no forced collections. Rows are baseline evidence, not an end-to-end timing claim. Require strict matching-workload reductions in the post-change comparison.",
                ["same_mouth_different_column_overlap"]=true,["mask_values_ignored"]=true,
                ["canonical_map_and_mask_bytes_unchanged"]=true};
            const string baselineArgument="cave-interest-allocation-baseline=";
            var baselines=OS.GetCmdlineUserArgs().Where(value=>value.StartsWith(baselineArgument,StringComparison.Ordinal)).ToArray();
            if(baselines.Length>0)
            {
                require(baselines.Length==1,"Supply exactly one entrance-interest allocation baseline");
                byte[] baselineBytes=File.ReadAllBytes(baselines[0][baselineArgument.Length..]);
                using var parsed=Json.ParseString(Encoding.UTF8.GetString(baselineBytes));
                using var receipt=parsed.AsGodotDictionary();
                require(receipt["passed"].AsBool(),"Entrance-interest baseline did not pass its semantic checks");
                using var measurements=receipt["measurements"].AsGodotDictionary();
                if(measurements.ContainsKey("entrance_proximity"))
                {using var before=measurements["entrance_proximity"].AsGodotDictionary();VerifyImprovement(before,result,require);}
                else VerifyImprovement(measurements,result,require);
                using var sources=receipt["source_sha256"].AsGodotDictionary();
                const string testPath="res://tools/csharp/CaveEntranceProximityChecks.cs";
                string currentTest=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ProjectSettings.GlobalizePath(testPath))));
                require(sources.TryGetValue(testPath,out var originalTest)&&currentTest.Equals(originalTest.AsString(),StringComparison.OrdinalIgnoreCase),
                    "Entrance-interest allocation comparison used a different C# fixture");
                result["comparison"]=new D{["baseline_receipt_sha256"]=Convert.ToHexString(SHA256.HashData(baselineBytes)),
                    ["baseline_assembly_sha256"]=receipt["assembly_sha256"],
                    ["same_fixture_workloads_and_results"]=true,["all_targeted_allocation_totals_lower"]=true};
            }
            return result;
        }
        finally{stream.shutdown();stream.Free();}
    }

    private static int SavedMap(CaveStreamer stream,Func<Vector3,double,bool> current,
        Func<Vector3,double,bool> reference,Action<bool,string> require)
    {
        string path=CaveWorkload.StartupMapPath(Vector2I.Zero);
        using var resource=ResourceLoader.Load<Resource>(path,"",ResourceLoader.CacheMode.Ignore);
        require(resource is not null,"Saved entrance-proximity map is unavailable");
        byte[] bytes=resource!.GetMeta("map").AsByteArray();
        var map=GD.BytesToVar(bytes).AsGodotDictionary();stream._bundle=map;
        var all=new D();var mouths=map["entrances"].AsGodotArray();
        require(mouths.Count>0,"Saved entrance-proximity map has no entrances");
        foreach(var raw in mouths)all.Merge(raw.AsGodotDictionary()["columns"].AsGodotDictionary());
        int comparisons=0;
        foreach(var raw in mouths)
        {
            var mouth=raw.AsGodotDictionary();var focus=mouth["point"].AsVector3();var columns=mouth["columns"].AsGodotDictionary();
            foreach(var cut in new[]{new D(),columns.Duplicate(),all})
            {
                stream._surface_columns=cut;byte[] cutBefore=GD.VarToBytes(cut);
                foreach(double radius in new[]{96d,128d})foreach(float y in new[]{-(float)radius,0f,(float)radius})
                    foreach(var offset in new[]{Vector3.Zero,Vector3.Right*(float)radius,Vector3.Left*(float)radius,
                        Vector3.Forward*(float)radius,Vector3.Back*(float)radius})
                    {
                        var point=focus+offset+Vector3.Up*y;comparisons++;
                        require(current(point,radius)==reference(point,radius),"Saved map entrance proximity differs from the frozen oracle");
                    }
                require(cutBefore.AsSpan().SequenceEqual(GD.VarToBytes(cut)),"Saved-map proximity mutated its cut");
            }
        }
        require(bytes.AsSpan().SequenceEqual(GD.VarToBytes(map)),"Saved-map proximity changed canonical serialized data");
        GC.KeepAlive(resource);GC.KeepAlive(map);GC.KeepAlive(mouths);GC.KeepAlive(all);
        return comparisons;
    }

    private static A AllocationRows(CaveStreamer stream,Func<Vector3,double,bool> current,
        Func<Vector3,double,bool> reference,Action<bool,string> require)
    {
        const int iterations=256;var mouths=new A();var unrelated=new D();var published=new D();
        for(int i=0;i<16;i++)
        {
            var column=new Vector2I(i*4,0);published[column]=true;
            mouths.Add(new D{["point"]=new Vector3(column.X*64,0,0),
                ["columns"]=new D{[column]=true,[column+Vector2I.Right]=true}});
        }
        for(int i=0;i<64;i++)unrelated[new Vector2I(-4000+i,-4000)]=true;
        for(int i=published.Count;i<64;i++)published[new Vector2I(-4000+i,-4000)]=true;
        stream._bundle=new D{["entrances"]=mouths};
        var scenarios=new[]{("no-published-cut",new D(),Vector3.Zero),
            ("no-overlap",unrelated,Vector3.Zero),
            ("published-outside-distance",published,new Vector3(100000,0,100000)),
            ("published-near-last-mouth",published,new Vector3(15*4*64+32,0,32))};
        var rows=new A();
        foreach(var (name,mask,point) in scenarios)
        {
            stream._surface_columns=mask;
            string inputHash=Convert.ToHexString(SHA256.HashData(GD.VarToBytes(new D{
                ["bundle"]=stream._bundle,["published_cut"]=mask,["point"]=point,["radius"]=96d})));
            for(int i=0;i<16;i++){current(point,96);reference(point,96);}
            (long Bytes,int Matches,double Milliseconds) Measure(Func<Vector3,double,bool> query)
            {
                long started=Stopwatch.GetTimestamp(),before=GC.GetAllocatedBytesForCurrentThread();int matches=0;
                for(int i=0;i<iterations;i++)if(query(point,96))matches++;
                long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
                return(allocated,matches,Stopwatch.GetElapsedTime(started).TotalMilliseconds);
            }
            var production=Measure(current);var oracle=Measure(reference);
            require(production.Matches==oracle.Matches,"Allocation fixture changed entrance-interest results in "+name);
            rows.Add(new D{["name"]=name,["iterations"]=iterations,["mouths"]=mouths.Count,
                ["published_columns"]=mask.Count,["matches"]=production.Matches,
                ["input_sha256"]=inputHash,["production_allocated_bytes"]=production.Bytes,["oracle_allocated_bytes"]=oracle.Bytes,
                ["production_ms"]=production.Milliseconds,["oracle_ms"]=oracle.Milliseconds});
        }
        GC.KeepAlive(mouths);GC.KeepAlive(unrelated);GC.KeepAlive(published);
        return rows;
    }

    private static void VerifyImprovement(D before,D after,Action<bool,string> require)
    {
        foreach(string key in new[]{"oracle_comparisons","live_mutation_cases","saved_map_comparisons"})
            require(before[key].AsInt64()==after[key].AsInt64(),"Entrance-interest allocation comparison changed "+key);
        using var priorRows=before["allocations"].AsGodotArray();
        using var currentRows=after["allocations"].AsGodotArray();
        require(priorRows.Count==4&&currentRows.Count==priorRows.Count,"Entrance-interest allocation scenarios changed");
        for(int i=0;i<priorRows.Count;i++)
        {
            using var old=priorRows[i].AsGodotDictionary();using var current=currentRows[i].AsGodotDictionary();
            foreach(string key in new[]{"name","input_sha256"})
                require(old[key].AsString()==current[key].AsString(),"Entrance-interest allocation workload changed "+key);
            foreach(string key in new[]{"iterations","mouths","published_columns","matches"})
                require(old[key].AsInt64()==current[key].AsInt64(),"Entrance-interest allocation result/workload changed "+key);
            long actual=current["production_allocated_bytes"].AsInt64();
            require(actual<old["production_allocated_bytes"].AsInt64()&&actual<current["oracle_allocated_bytes"].AsInt64(),
                "Entrance-interest allocation did not strictly fall against both original production and same-process oracle in "+current["name"].AsString());
        }
    }

    // Frozen checkpoint10 implementation. Deliberately retain its temporary
    // key arrays, fallback construction and LINQ closure as the old oracle.
    private static bool Legacy(CaveStreamer stream,Vector3 point,double radius=96)
    {
        foreach(var raw in Get(stream._bundle,"entrances",new A()).AsGodotArray())
        {
            var entrance=raw.AsGodotDictionary();
            var mouth=entrance["point"].AsVector3();
            if(Math.Abs(point.Y-mouth.Y)>radius)continue;
            var columns=entrance["columns"].AsGodotDictionary();
            if(!stream._surface_columns.Keys.Any(key=>columns.ContainsKey(key)))continue;
            foreach(var rawColumn in columns.Keys)
            {
                var first=(Vector2)rawColumn.AsVector2I()*64;
                var horizontal=new Vector2(point.X,point.Z);
                if(horizontal.DistanceSquaredTo(horizontal.Clamp(first,first+Vector2.One*64))<=radius*radius)return true;
            }
        }
        return false;
    }
    private static Variant Get(D data,string key,Variant fallback=default)=>data.ContainsKey(key)?data[key]:fallback;
}

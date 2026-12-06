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
        using(var reordered=new SurfaceBatch())
        {
            var columns=new D();for(int i=0;i<5;i++)columns[new Vector2I(i,0)]=true;
            require(reordered.configure(54,8,new D{["columns"]=columns,["max_parts"]=5,["bundle"]=new D()}),
                "Mouth priority fixture failed to configure");
            var first=reordered.take();var firstOwned=first["columns"].AsGodotDictionary();
            var mouthColumn=new Vector2I(4,0);
            require(reordered.PrioritizePendingColumn(mouthColumn),"Undispatched mouth could not be prioritized");
            var second=reordered.take();
            require(second["columns"].AsGodotDictionary().ContainsKey(mouthColumn),"Mouth did not become the next dispatched part");
            require(!reordered.PrioritizePendingColumn(mouthColumn),"Already dispatched mouth part could move");
            require(reordered.accept(54,8,0,new D{["valid"]=true,["owned_columns"]=firstOwned,
                ["columns"]=columns,["cells"]=new A()}),"Reprioritization invalidated an in-flight part index");
        }
        // Live products must own their actual cell keys, not just echo the
        // requested columns. Preserve the legacy synthetic parity fixtures.
        using(var production=new SurfaceBatch())
        {
            var columns=new D{[new Vector2I(-1,0)]=true,[Vector2I.Zero]=true};
            var request=new D{["columns"]=columns,["bundle"]=new D(),["max_parts"]=2};
            D Product(D part,A cells)=>new D{["valid"]=true,["owned_columns"]=part["columns"],
                ["columns"]=columns,["cells"]=cells,["ground"]=new D{["original"]=true}};
            Vector3I Key(D part)
            {
                var column=part["columns"].AsGodotDictionary().Keys.First().AsVector2I();
                return new Vector3I(column.X,-1,column.Y);
            }
            D Cell(Vector3I key)=>new D{["key"]=key};
            require(production.configure(44,8,request),"Production batch rejected its footprint");
            var first=production.take();var second=production.take();
            var firstData=Product(first,new A{Cell(Key(first))});
            var secondData=Product(second,new A{Cell(Key(second))});
            require(!production.accept(44,7,0,firstData),"Stale production result was accepted");
            require(production.accept(44,8,1,secondData)&&!production.assemble()["valid"].AsBool(),
                "Incomplete production batch bypassed the current publication gate");
            require(production.accept(44,8,0,firstData)&&production.assemble()["valid"].AsBool(),
                "Valid out-of-order production extraction was rejected");
            require(production.configure(45,8,request),"Production batch reset failed");
            first=production.take();second=production.take();
            require(!production.accept(45,8,0,Product(first,new A{Cell(Key(second))})),
                "Cell owned by another part was accepted");
            require(!production.complete(),"Foreign cell poisoned a complete batch");
            require(production.configure(46,8,request),"Duplicate-cell fixture reset failed");
            first=production.take();var key=Key(first);
            require(!production.accept(46,8,0,Product(first,new A{Cell(key),Cell(key)})),
                "Duplicate production cell was accepted");
            require(production.configure(47,8,request),"Missing-key fixture reset failed");
            first=production.take();
            require(!production.accept(47,8,0,Product(first,new A{new D()})),
                "Production cell without a key was accepted");
            require(production.configure(48,8,request),"Undispatched fixture reset failed");
            require(!production.accept(48,8,0,Product(first,new A{Cell(Key(first))})),
                "Undispatched production result was accepted");
        }
        using(var live=new SurfaceBatch())
        {
            var many=new D();for(int i=0;i<17;i++)many[new Vector2I(i,0)]=true;
            var request=new D{["columns"]=many,["source_columns"]=many.Duplicate(),["bundle"]=new D(),
                ["focus"]=Vector3.Zero,["max_parts"]=8,["live_sections"]=true};
            require(live.configure(55,8,request)&&live.LiveSectionMode&&!live.RequiresGroundPreparation&&live.groups.Count==17,
                "Live batch grouped unrelated columns or required a redundant canonical ground cut.");
            require(live.PrioritizePendingColumn(new Vector2I(16,0)),"Live mouth priority could not select its exact column.");
            var first=live.take();
            require(first["columns"].AsGodotDictionary().Count==1&&first["columns"].AsGodotDictionary().ContainsKey(new Vector2I(16,0)),
                "Prioritized live part included unrelated columns.");
            bool Accept(D part)=>live.accept(55,8,part["part"].AsInt32(),new D{["valid"]=true,
                ["owned_columns"]=part["columns"],["columns"]=many,["cells"]=new A(),["ground"]=new D()});
            require(Accept(first)&&!live.complete(),"Live batch certified an incomplete extraction.");
            while(live.pending())require(Accept(live.take()),"Live batch rejected a disjoint column.");
            require(live.complete()&&live.assemble()["valid"].AsBool(),
                "Live canonical batch could not use its actual-parent ground transaction.");
            request.Remove("live_sections");
            require(live.configure(56,8,request)&&live.RequiresGroundPreparation&&live.groups.Count==8,
                "Legacy ground-preparation or partition contract changed.");
        }
        foreach(bool strict in new[]{false,true})
        foreach(bool complete in new[]{false,true})
        foreach(bool ready in new[]{false,true})
            require(CaveStreamer.PromoteCompleteLocalBatch(strict,complete,ready)==(strict&&complete&&!ready),
                "Local publication promotion failed to remove an obsolete temporary rim dependency.");
        // The live section path accepts a complete column while its unrelated
        // sibling is absent. The full assembly contract remains unavailable
        // once the local coordinator owns the batch, even after all jobs finish.
        using(var sections=new SurfaceBatch())
        {
            var firstColumn=new Vector2I(-91,7);var secondColumn=firstColumn+Vector2I.Right;
            var columns=new D{[firstColumn]=true,[secondColumn]=true};
            var request=new D{["columns"]=columns,["source_columns"]=columns.Duplicate(),
                ["bundle"]=new D(),["max_parts"]=2,["focus"]=new Vector3(-5800,35,485)};
            D Product(D part,A cells)=>new D{["valid"]=true,["owned_columns"]=part["columns"],
                ["columns"]=columns,["cells"]=cells,["ground"]=new D{["original"]=true},
                ["surface_y_ranges"]=new D{[Column(part)]=new Vector2I(-1,0)}};
            Vector2I Column(D part)=>part["columns"].AsGodotDictionary().Keys.First().AsVector2I();
            D Cell(Vector2I column,int y)=>new D{["key"]=new Vector3I(column.X,y,column.Y),["valid"]=true,
                ["groups"]=new D{["ground"]=new D()},["collision_faces"]=new[]{Vector3.Zero,Vector3.Right,Vector3.Forward},
                ["water"]=new D(),["frontiers"]=new D()};
            require(sections.configure(49,8,request),"Local section batch rejected its footprint");
            var first=sections.take();var second=sections.take();var a=Column(first);var b=Column(second);
            var onlyA=new D{[a]=true};var onlyB=new D{[b]=true};
            require(!sections.TrySection(onlyA,out _),"Missing local column was certified");
            require(sections.accept(49,8,0,Product(first,new A{Cell(a,-1),Cell(a,0)})),"Complete local column rejected");
            require(sections.TrySection(onlyA,out var localCells)&&localCells.Count==2&&!sections.TrySection(onlyB,out _),
                "Unrelated missing extraction delayed the complete local section or certified missing cells");
            require(!sections.TrySection(columns,out _),"Incomplete union was certified");
            require(sections.BeginSectionPublication()&&!sections.BeginSectionPublication(),"Section ownership was not exclusive");
            require(sections.accept(49,8,1,Product(second,new A{Cell(b,-1),Cell(b,0)})),"Remaining section was rejected");
            require(sections.ExtractionComplete&&!sections.complete()&&!sections.assemble()["valid"].AsBool(),
                "Full assembly stole a locally owned batch");
            require(sections.TrySection(onlyB,out var remainder)&&remainder.Count==2&&
                remainder.All(raw=>raw.AsGodotDictionary()["key"].AsVector3I().X==b.X),
                "Remaining product repeated or lost an already-published column");
            require(sections.configure(50,8,request)&&!sections.SectionPublicationOwned,"Reconfiguration retained stale local ownership");
            first=sections.take();a=Column(first);onlyA=new D{[a]=true};
            require(sections.accept(50,8,0,Product(first,new A{Cell(a,-2),Cell(a,0)}))&&!sections.TrySection(onlyA,out _),
                "Local section accepted a missing vertical cell");
            require(sections.configure(51,8,request),"Missing payload fixture could not reset");
            first=sections.take();a=Column(first);onlyA=new D{[a]=true};var incomplete=Cell(a,0);incomplete.Remove("frontiers");
            require(sections.accept(51,8,0,Product(first,new A{incomplete}))&&!sections.TrySection(onlyA,out _),
                "Local section accepted a missing frontier product");
            require(sections.configure(52,8,request),"Truncated endpoint fixture could not reset");
            first=sections.take();a=Column(first);onlyA=new D{[a]=true};
            require(sections.accept(52,8,0,Product(first,new A{Cell(a,0)}))&&!sections.TrySection(onlyA,out _),
                "Contiguous product without its measured lower endpoint was certified.");
            require(sections.configure(53,8,request),"Truncated upper endpoint fixture could not reset");
            first=sections.take();a=Column(first);onlyA=new D{[a]=true};
            require(sections.accept(53,8,0,Product(first,new A{Cell(a,-1)}))&&!sections.TrySection(onlyA,out _),
                "Contiguous product without its measured upper endpoint was certified.");
            require(!CaveStreamer.LocalTargetCovered(columns,new D{[firstColumn]=true},new D()),
                "Local transaction accepted a missing retained predecessor");
            require(CaveStreamer.LocalTargetCovered(columns,new D{[firstColumn]=true},new D{[secondColumn]=true}),
                "Local transaction rejected a retained predecessor");
            var owned=new D{[new Vector3I(firstColumn.X,0,firstColumn.Y)]=true};
            var from=new Vector3I(firstColumn.X,0,firstColumn.Y);var to=from+Vector3I.Right;
            var pending=new System.Collections.Generic.HashSet<Vector2I>{secondColumn};
            require(CaveStreamFrontiers.HoldPortalBoundary(from,to,pending,owned)&&CaveStreamFrontiers.HoldPortalBoundary(to,from,pending,owned),
                "An ordinary neighbour could open an unfinished portal boundary");
            owned[to]=true;
            require(!CaveStreamFrontiers.HoldPortalBoundary(from,to,pending,owned),"A matching committed portal neighbour retained a temporary seal");
            require(!CaveStreamFrontiers.HoldPortalBoundary(from,from+Vector3I.Down,pending,owned),"Local guard blocked an ordinary vertical traversal boundary");
        }
        // A negative-world 64m column has eight independent 32m rim tiles.
        // The shared side disappears only when the adjacent column owns
        // committed cave ground, not merely when it is requested.
        using(var proposed=new D{[new Vector2I(-2,-1)]=true})
        {
            var column=new Vector2I(-2,-1);
            var rim=PredatorIsle.Terrain.ChunkTerrain.LocalCaveRimCells(proposed,new[]{column},32);
            require(rim.Length==8&&rim.Contains(new Vector2I(-5,-2))&&rim.Contains(new Vector2I(-2,-1))&&
                !rim.Contains(new Vector2I(-4,-2)),"Local rim generation lost negative-coordinate edge ownership.");
            proposed[column+Vector2I.Right]=true;
            var joined=PredatorIsle.Terrain.ChunkTerrain.LocalCaveRimCells(proposed,new[]{column},32);
            require(joined.Length==6&&!joined.Contains(new Vector2I(-2,-1)),
                "An already-owned adjoining column still requested a terrain rim.");
            var union=PredatorIsle.Terrain.ChunkTerrain.LocalCaveRimCells(proposed,new[]{column,column+Vector2I.Right},32);
            require(union.Length==12&&union.Distinct().Count()==union.Length,
                "Local rim union duplicated or omitted exterior fine tiles.");
            require(PredatorIsle.Terrain.ChunkTerrain.LocalRimFitsPreviewWindow(rim,new Vector2I(-4,-2),new Vector2I(-4,-2))&&
                !PredatorIsle.Terrain.ChunkTerrain.LocalRimFitsPreviewWindow(rim,Vector2I.Zero,Vector2I.Zero),
                "Hidden local upload admitted support outside the bounded preview window.");
        }
        var ticket=new CaveParentCollisionPreparation.Ticket(Array.Empty<Shape3D>());
        ticket.Cancel();ticket.Finish(false);ticket.Finish(true);
        require(ticket.Complete&&!ticket.Ready,"Collision ticket's terminal state changed during repeated retirement");
        using var policy = new SurfaceStreamingPolicy(); var oldPolicy = GD.Load<GDScript>("res://scripts/caves/surface_streaming_policy.gd");
        foreach (double depth in new[] { 95.999, 96, 96.001, double.NaN })
        foreach (bool entrance in new[] { false, true })
            require(oldPolicy.Call("can_defer", Vector3.Zero, depth, true, entrance).AsBool() == policy.can_defer(Vector3.Zero, depth, true, entrance), "Deep cover scheduling differs");
    }
}

using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;

namespace PredatorIsle.Checks;

internal static class TerrainRingChecks
{
    private static void CheckCanonicalTransferAdmission(Action<bool,string> require)
    {
        var topology=new TerrainRingTopology();
        using var stream=new TerrainRingStream(topology);
        var first=new TerrainRingLayout.Patch(new Vector3I(0,0,0),32,TerrainRingLayout.Mask.None);
        var second=new TerrainRingLayout.Patch(new Vector3I(1,0,0),32,TerrainRingLayout.Mask.None);
        var plan=new TerrainRingLayout.Plan(new[]{first,second},new Rect2(0,0,64,32),Vector2.Zero,32,0);
        stream.Request(plan,16,1);
        // Reproduce the exact inventory transition: a pinned remask result
        // already exists for a canonical key still in the pending queue.
        const System.Reflection.BindingFlags flags=System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic;
        var pending=(List<TerrainRingStream.Key>)typeof(TerrainRingStream).GetField("pending",flags)!.GetValue(stream)!;
        var transfers=(Dictionary<TerrainRingStream.Key,TerrainRingMeshGeometry.Data>)typeof(TerrainRingStream).GetField("transferReady",flags)!.GetValue(stream)!;
        var key=pending.Single(k=>k.Patch==first);
        transfers.Add(key,Surface(first,topology));
        require(stream.NextBuild(out var next)&&next.Patch==second&&stream.ReadyPatches==1&&transfers.Count==0,
            "A completed canonical remask was discarded instead of admitted to the exact ready inventory");
        // The second obligation was dequeued but no worker owns it. The
        // quiescent recovery must enqueue it once, without changing quality,
        // source revision, or any already-ready product.
        require(stream.ReconcileIdleCanonicalWork()==1&&stream.RecoveredCanonicalPatches==1&&
            pending.Count==1&&pending[0]==next&&stream.ReadyPatches==1,
            "A drained queue permanently lost an exact requested terrain owner");
        require(stream.ReconcileIdleCanonicalWork()==0&&pending.Count==1,
            "Idle canonical reconciliation duplicated pending work");
        long priorGeneration=stream.Generation;
        stream.AllowLocalPublication=false;
        require(stream.Request(plan,16,1,forceAtomic:true)&&stream.Generation>priorGeneration&&
            stream.ReadyPatches==1&&stream.PendingPatches==1,
            "An atomic teleport on the same requested cut kept a local transaction or discarded reusable numerical work");
        using var budgetSettings=new TerrainRingSettings{upload_budget_ms=1.5};
        var budget=new TerrainRingBudget(budgetSettings);
        require(budget.PublicationMilliseconds(false)==1.5&&budget.PublicationMilliseconds(true)==12,
            "Teleport staging budget leaked into normal streaming or remained frame-starved");
    }

    private static void CheckPreviewKnotScratch(Action<bool,string> require)
    {
        var reuse=new List<double>(128);
        int[] fine=Enumerable.Range(0,33).ToArray(),coarse=Enumerable.Range(0,17).Select(i=>i*2).ToArray();
        foreach(double origin in new[]{-800d,-32d,0d,160d})
        foreach(double fixedAxis in new[]{0d,1.25d,8d,31.999d,32d})
        for(int i=0;i<8;i++)
        {
            double start=origin+i*4,end=start+4;
            var expected=new SortedSet<double>{start,end};reuse.Clear();reuse.Add(start);reuse.Add(end);
            foreach(var axis in new[]{fine,coarse})
            {
                ChunkTerrain.AddPreviewKnots(expected,axis,1,origin,fixedAxis,start,end);
                ChunkTerrain.AddPreviewKnots(reuse,axis,1,origin,fixedAxis,start,end);
            }
            ChunkTerrain.SortPreviewKnots(reuse);
            require(expected.SequenceEqual(reuse),"Reused preview seam scratch changed exact sorted grid intersections");
        }
    }
    private static void CheckPublicationScratch(Action<bool,string> require)
    {
        // Exercise every class of mask, including arbitrary nonrectangular
        // ownership and a fully covered parent. Verify coverage independently
        // against the original 5x5 cell mask and the array API.
        var random=new Random(41129);
        Span<Rect2> scratch=stackalloc Rect2[TerrainRingLayout.Nesting*TerrainRingLayout.Nesting];
        for(int trial=0;trial<256;trial++)
        {
            uint visible=trial==0?0:trial==1?TerrainRingResidency.AllCells:
                (uint)random.Next(1<<25);
            var patch=new TerrainRingLayout.Patch(new Vector3I(-3,2,1),160,TerrainRingLayout.Mask.FromVisible(visible));
            int count=patch.CopyOwnedRegions(scratch);
            require(scratch[..count].SequenceEqual(patch.OwnedRegions()),"Stack ownership disagrees with array API.");
            for(int z=0;z<5;z++)for(int x=0;x<5;x++)
            {
                var cell=new Vector2(x*32+16,z*32+16);int owners=0;
                foreach(var rect in scratch[..count])if(rect.HasPoint(cell))owners++;
                require(owners==((visible&(1u<<(z*5+x)))!=0?1:0),"Ownership rectangles lost or duplicated a child cell.");
            }
        }
        // Compare whole cuts with the previous selector on realistic ring
        // recentering, incomplete incoming work and protected entrance owners.
        var layout=new TerrainRingLayout(32,3,4000);
        long oldBytes=0,newBytes=0;
        for(int trial=0;trial<12;trial++)
        {
            var focus=new Vector2(trial%3*800-3200,trial/3*160-640);
            var previous=layout.Select(focus);
            var requested=layout.Select(focus+new Vector2(32*(1+trial%4),trial%2==0?32:-64),previous);
            var previousSet=previous.Patches.ToHashSet();
            var ready=requested.Patches.Where(p=>previousSet.Contains(p)||p.Key.Z<2&&random.Next(4)!=0||random.Next(8)==0).ToHashSet();
            var protectedOwners=trial%3==0?requested.Patches.Where(p=>p.Key.Z==0&&p.Key.X%3==0).ToHashSet():null;
            int budget=trial%2==0?8:3;
            bool retire=trial%3==1;
            var expected=LegacyLocalPublicationSelector.Select(previous.Patches,requested.Patches,ready,
                additionBudget:budget,retireObsolete:retire,protectedOwners:protectedOwners);
            var actual=TerrainLocalPublication.Select(previous.Patches,requested.Patches,ready,
                additionBudget:budget,retireObsolete:retire,protectedOwners:protectedOwners);
            require(expected is null?actual is null:actual is not null&&expected.SequenceEqual(actual),
                "Allocation-free selector changed the exact published owner order.");
            // Warm both paths above; count only their managed allocations.
            long before=GC.GetAllocatedBytesForCurrentThread();
            _=LegacyLocalPublicationSelector.Select(previous.Patches,requested.Patches,ready,
                additionBudget:budget,retireObsolete:retire,protectedOwners:protectedOwners);
            oldBytes+=GC.GetAllocatedBytesForCurrentThread()-before;
            before=GC.GetAllocatedBytesForCurrentThread();
            _=TerrainLocalPublication.Select(previous.Patches,requested.Patches,ready,
                additionBudget:budget,retireObsolete:retire,protectedOwners:protectedOwners);
            newBytes+=GC.GetAllocatedBytesForCurrentThread()-before;
        }
        GD.Print($"Publication scratch allocation: prior={oldBytes} bytes, candidate={newBytes} bytes.");
        require(newBytes<oldBytes,"Publication selector did not reduce managed allocation.");
    }

    internal static void Run(Action<bool,string> require)
    {
        CheckPreviewKnotScratch(require);
        CheckCanonicalTransferAdmission(require);
        CheckPublicationScratch(require);
        TerrainSchedulingRepairChecks.Run(require);
        TerrainRingResidencyChecks.Run(require);
        TerrainRingSidecarChecks.Run(require);
        TerrainRingGroundChecks.Run(require);
        TerrainDistantNormalChecks.Run(require);
        CheckAlignedCoarseGrids(require);
        TerrainSharedSampleChecks.Run(require);
        // Shared biome caches keep hot entries across rollover and reset on
        // reconfiguration; replacing a key must not enqueue duplicate keys.
        var biomeCache=new PredatorIsle.Biomes.BoundedBiomeCache<int,int>(3);
        for(int i=0;i<3;i++)biomeCache[i]=i*7;
        biomeCache[1]=101;
        biomeCache[3]=21;
        require(biomeCache.Count==3&&!biomeCache.TryGetValue(0,out _)&&
            biomeCache.TryGetValue(1,out int cacheRetainedValue)&&cacheRetainedValue==101&&
            biomeCache.TryGetValue(2,out int cacheSecondValue)&&cacheSecondValue==14,
            "Biome cache discarded the entire hot working set on rollover");
        biomeCache[4]=28;biomeCache[5]=35;
        require(biomeCache.Count==3&&!biomeCache.TryGetValue(1,out _)&&
            biomeCache.TryGetValue(3,out int cacheThirdValue)&&cacheThirdValue==21,
            "Biome cache replacement duplicated its eviction key");
        biomeCache.Clear();biomeCache[1]=9;
        require(biomeCache.Count==1&&biomeCache.TryGetValue(1,out int cacheReconfiguredValue)&&cacheReconfiguredValue==9,
            "Biome cache retained stale entries across configuration");
        TerrainRingWaterChecks.Run(require);
        // In-flight and cancelled keys must never prevent later runnable work.
        var pending=new List<int>{1,2,3,4};var wanted=new HashSet<int>{1,2,3};var busy=new HashSet<int>{1,3};
        require(TerrainRingStream.TryDequeueAvailable(pending,wanted.Contains,busy.Contains,out int dequeuedKey)&&dequeuedKey==2&&
                pending.SequenceEqual(new[]{1,3,4}),"A busy terrain job starved runnable patches behind it");
        require(!TerrainRingStream.TryDequeueAvailable(pending,wanted.Contains,busy.Contains,out _)&&
                pending.SequenceEqual(new[]{1,3}),"A fully blocked terrain queue did not terminate safely");
        foreach(var point in new[]{new Vector2(-.001f,-16.01f),new Vector2(2,3),new Vector2(16384,-32768)})
        foreach(var velocity in new[]{Vector2.Zero,new Vector2(25,0),new Vector2(-100,80)})
        {
            var predicted=TerrainPrefetch.Select(point,velocity,.2,16);var again=TerrainPrefetch.Select(point,velocity,.2,16);
            require(predicted.Length<=24&&predicted.Length>=16&&predicted.SequenceEqual(again)&&predicted.Distinct().Count()==predicted.Length,"Prefetch rows are unbounded or unstable");
            foreach(var p in predicted)require(p.Key.Z==0&&Math.Abs(p.Key.X-(int)Math.Floor(point.X/16))<=4&&Math.Abs(p.Key.Y-(int)Math.Floor(point.Y/16))<=4,"Prefetch escaped its bounded local neighborhood");
        }
        var topology=new TerrainRingTopology();
        using(var ring=new TerrainRingStream(topology))
        {
            require(ring.GenerateShapeRefinement,"Production shape refinement was incorrectly disabled by default");
            ring.GenerateShapeRefinement=false;
            require(!ring.GenerateShapeRefinement,"Disabled selective refinement still schedules shape probes");
        }var layout=new TerrainRingLayout(16,3,4000);
        // All terrain above the maximum possible local-water excursion can
        // skip the expensive local-water builder without creating a surface.
        {
            var dry=Surface(new TerrainRingLayout.Patch(new Vector3I(0,0,0),16,TerrainRingLayout.Mask.None),topology);
            var dryArrays=dry.Arrays.Duplicate();
            var uv=dry.Arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array();
            for(int i=0;i<uv.Length;i++)uv[i]=new Vector2(-100,uv[i].Y);
            dryArrays[(int)Mesh.ArrayType.TexUV]=uv;
            require(TerrainRingWater.Build(dry with { Arrays=dryArrays },0,true,true).Count==0,
                "Dry terrain unexpectedly allocated a local-water mesh");
        }
        CheckMixedBackendSeams(require,topology);
        CheckIndependentPublication(require,topology);
        CheckPreviewIndexCoverage(require,topology);
        {
            var raw=Surface(new TerrainRingLayout.Patch(new Vector3I(-1,2,0),16,TerrainRingLayout.Mask.None),topology);var data=raw with{GpuPage=TerrainGpuGridPage.Create(raw.Arrays,raw.Topology.Axis.Length)};
            var grids=new TerrainGpuGrids();require(ReferenceEquals(grids.Template(data.Topology,data.Patch.Size),grids.Template(data.Topology,data.Patch.Size)),"Grid instances did not share the actual mesh resource");
            using var shader=new Shader{Code="shader_type spatial;uniform bool terrain_grid_enabled=false;uniform sampler2D terrain_grid_payload;uniform int terrain_grid_rows=17;uniform int terrain_grid_control_mask=15;uniform float terrain_grid_scale=1.0;"};using var material=new ShaderMaterial{Shader=shader};
            using var carrier=new ArrayMesh();var a=new A();a.Resize((int)Mesh.ArrayType.Max);a[(int)Mesh.ArrayType.Vertex]=new[]{data.GpuPage.Bounds.Position,data.GpuPage.Bounds.End,data.GpuPage.Bounds.Position};carrier.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,a);carrier.SurfaceSetMaterial(0,material);carrier.SetMeta("collision_data",new Godot.Collections.Dictionary{["proof"]=7});grids.AttachPayload(carrier,data);
            // An unchanged stitched product can be republished in another
            // mesh instance without another image transfer. Changing only
            // the source revision must allocate a distinct immutable page.
            using var sibling=new ArrayMesh();sibling.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,a);
            sibling.SurfaceSetMaterial(0,material);grids.AttachPayload(sibling,data);
            require(grids.PageUploads==1&&grids.PageReuseHits==1&&grids.CachedPages==1,
                "Repeated GPU mesh publication re-uploaded identical numerical pages");
            var firstTexture=carrier.GetMeta("terrain_gpu_material").As<ShaderMaterial>().GetShaderParameter("terrain_grid_payload").As<Texture2D>();
            var secondTexture=sibling.GetMeta("terrain_gpu_material").As<ShaderMaterial>().GetShaderParameter("terrain_grid_payload").As<Texture2D>();
            require(firstTexture.GetHeight()==data.GpuPage.Rows*data.GpuPage.Bands &&
                firstTexture.GetWidth()==data.GpuPage.Rows,
                "GPU cache uploaded a padded or incorrect texture instead of the compact numerical page");
            require(firstTexture.GetRid()==secondTexture.GetRid(),
                "GPU payload cache failed to share the same immutable image resource");
            grids.AttachPayload(sibling,data with{ProductRevision=TerrainRingMeshGeometry.Data.NewRevision()});
            require(grids.PageUploads==2&&grids.CachedPages==2&&grids.CachedPageOrderEntries==2,
                "Changed terrain products incorrectly reused a stale GPU image");
            // Revision reuse is not normal streaming, but it must never
            // alias stale textures or grow metadata beyond the byte bound.
            long replacementRevision=TerrainRingMeshGeometry.Data.NewRevision();
            for(int trial=0;trial<4;trial++)
            {
                var rebuilt=TerrainGpuGridPage.Create(raw.Arrays,raw.Topology.Axis.Length);
                grids.AttachPayload(sibling,data with{ProductRevision=replacementRevision,GpuPage=rebuilt});
                require(grids.CachedPages==3&&grids.CachedPageOrderEntries==3,
                    "Repeated same-revision GPU payload replacement leaked FIFO entries");
            }
            require(grids.PageUploads==6,
                "Different numerical payload objects incorrectly reused an older GPU upload");
            require(((ShaderMaterial)carrier.GetMeta("terrain_gpu_material").As<ShaderMaterial>()).GetShaderParameter("terrain_grid_control_mask").AsInt32()==data.GpuPage.ControlMask,
                "The GPU grid did not receive its exact per-patch control-bank mask");
            var node=new MeshInstance3D{Mesh=carrier};TerrainGpuGrids.Stage(node);var child=node.GetNode<MeshInstance3D>("TerrainGrid");require(child.Mesh==grids.Template(data.Topology,data.Patch.Size)&&((ShaderMaterial)child.MaterialOverride).GetShaderParameter("terrain_grid_enabled").AsBool()&&((ShaderMaterial)child.MaterialOverride).GetShaderParameter("terrain_grid_scale").AsDouble()==1,"Shared grid payload was not installed with exact local coordinates");
            require(node.Mesh.GetAabb().Size.IsEqualApprox(data.GpuPage.Bounds.Size),"Carrier bounds lost displaced terrain extent");
            TerrainGpuGrids.EnsureCpuSurface(node);require(node.Mesh!=carrier&&child.Mesh is null&&node.Mesh.GetMeta("collision_data").AsGodotDictionary()["proof"].AsInt32()==7,"Cave CPU fallback lost original collision or left the grid drawing");
            require(((ArrayMesh)node.Mesh).SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array().SequenceEqual(data.Arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array()),"Cave fallback changed emitted terrain positions");
            node.Free();grids.Clear();
            require(grids.CachedPages==0&&grids.CachedPageBytes==0,
                "GPU page cache retained native images after a scene shutdown");
        }
        foreach(var focus in new[]{new Vector2(1,1),new Vector2(-31,-31),new Vector2(16385,-32735)})
        foreach(var move in new[]{new Vector2(32,0),new Vector2(32,32)})
        {
            var old=layout.Select(focus);var next=layout.Select(focus+move,old);
            var available=next.Patches.Where(p=>p.Key.Z<=1||old.Patches.Contains(p)).ToHashSet();
            var local=TerrainLocalPublication.Select(old.Patches,next.Patches,available);
            require(local is not null,"Ready nearby replacement waited for unrelated distant patches");
            var plan=old with{Patches=local!,Camera=next.Camera};Check(plan);
            require(plan.Patches.Any(p=>p.Key.Z==3&&old.Patches.Contains(p)),"Local publication lost distant published coverage");
            var fineOnly=next.Patches.Where(p=>p.Key.Z==0||old.Patches.Contains(p)).ToHashSet();
            var partial=TerrainLocalPublication.Select(old.Patches,next.Patches,fineOnly);
            // A diagonal move can entirely fill a previously partial coarse cell;
            // that complete fine-only closure is safe without a replacement parent.
            if(partial is not null){require(partial.All(p=>fineOnly.Contains(p)||old.Patches.Contains(p)),"Unready owner entered a local cut");Check(old with{Patches=partial,Camera=next.Camera});}
            require(TerrainLocalPublication.Select(next.Patches,next.Patches,next.Patches.ToHashSet()) is null,"Unchanged owners triggered another transaction");
        }
        var parent=new TerrainRingLayout.Patch(new Vector3I(0,0,1),80,TerrainRingLayout.Mask.None);
        var children=Enumerable.Range(0,25).Select(i=>new TerrainRingLayout.Patch(new Vector3I(i%5,i/5,0),16,TerrainRingLayout.Mask.None)).ToArray();
        require(TerrainLocalPublication.Select(new[]{parent},children,children.Skip(1).ToHashSet()) is null,"Twenty-four ready children exposed the remaining child's hole");
        require(TerrainLocalPublication.Select(new[]{parent},children,children.ToHashSet())?.Length==25,"A complete twenty-five-child closure waited for unrelated data");
        // Opposite ownership masks are spatially disjoint but still identify
        // the very same coarse tile. Swapping them must include both child groups.
        var oldWest=parent with{Hole=new TerrainRingLayout.Mask(2,0,5,5)};
        var newEast=parent with{Hole=new TerrainRingLayout.Mask(0,0,2,5)};
        var westCut=new[]{oldWest}.Concat(children.Where(p=>p.Key.X>=2)).ToArray();
        var eastCut=new[]{newEast}.Concat(children.Where(p=>p.Key.X<2)).ToArray();
        require(TerrainLocalPublication.Select(westCut,eastCut,eastCut.Skip(1).ToHashSet()) is null,
            "Missing coarse replacement allowed a partially covered tile to disappear");
        var opposite=TerrainLocalPublication.Select(westCut,eastCut,eastCut.ToHashSet());
        require(opposite is not null&&opposite.ToHashSet().SetEquals(eastCut)&&opposite.Select(p=>p.Key).Distinct().Count()==opposite.Length,
            "Disjoint mask swap published duplicate tile identities or incomplete coverage");
        var distant = children.Select(p => p with { Key = p.Key + new Vector3I(3072, 3072, 0) }).ToArray();
        var edgeTargets=new[]{children[0],distant[0]};
        var edgeSwap=TerrainLocalPublication.Select(new[]{parent},edgeTargets,new[]{children[0]}.ToHashSet(),additionBudget:1);
        require(edgeSwap is not null && edgeSwap.SequenceEqual(new[]{children[0]}),"A ready edge replacement waited for unrelated terrain outside its footprint");
        var flightPlan = layout.Select(new Vector2(49160, 49160));
        var publishedPlan = layout.Select(Vector2.Zero);
        require(flightPlan.Patches.Where(p=>p.Key.Z<3).All(p=>TerrainRingStream.PriorityTier(p,flightPlan,publishedPlan)==0),
            "All three inner levels must precede distant terrain");
        var outer=publishedPlan.Patches.First(p=>p.Key.Z==3);
        var missing=outer with {Key=outer.Key+new Vector3I(10000,0,0)};
        require(TerrainRingStream.PriorityTier(missing,flightPlan,publishedPlan)==1 &&
                TerrainRingStream.PriorityTier(outer,flightPlan,publishedPlan)==2,
            "Uncovered outer ground must precede replacement detail");
        var incoming = TerrainLocalPublication.Select(new[]{parent}, distant, distant.Take(3).ToHashSet());
        require(incoming is not null && incoming.Contains(parent) && incoming.Length == 4,
            "A distant move waited for the full destination cut despite having independent nearby patches ready");
        var sparse=TerrainLocalPublication.Select(new[]{parent},distant,distant.Skip(1).Take(2).ToHashSet());
        require(sparse is not null && sparse.Contains(parent) && sparse.Contains(distant[1]) && sparse.Contains(distant[2]),
            "An unrelated missing chunk blocked ready terrain");
        foreach(var focus in new[]{Vector2.Zero,new Vector2(-.01f,-.01f),new Vector2(15.99f,47.99f),new Vector2(16,48),new Vector2(-49,-145),new Vector2(16384,-32768)})
        {
            var plan=layout.Select(focus);Check(plan);
            Check(TerrainRingRefinement.Apply(plan,new[]{new Rect2(focus-Vector2.One*24,Vector2.One*64)}));
        }
        var distantDetail=new Rect2(new Vector2(3008,3008),new Vector2(64,64));
        var unrefined=layout.Select(Vector2.Zero);
        var refined=TerrainRingRefinement.Apply(unrefined,new[]{distantDetail});
        require(refined.Patches.Length<unrefined.Patches.Length+25,
            "A small cave entrance replaced an entire distant parent");
        require(refined.Residency==unrefined.Residency,"Cave refinement moved a ring loading anchor");
        for(int z=0;z<64;z+=8)for(int x=0;x<64;x+=8)
            require(refined.Owner(distantDetail.Position.X+x+.5,distantDetail.Position.Y+z+.5)?.Key.Z==0,"Cave refinement left a coarse owner inside the entrance");
        Check(refined);
        void Check(TerrainRingLayout.Plan plan)
        {
            var regions=plan.Patches.SelectMany(p=>p.OwnedRegions().Select(r=>new Rect2(r.Position+new Vector2((float)p.OriginX,(float)p.OriginZ),r.Size))).ToArray();
            double area=regions.Sum(r=>(double)r.Size.X*r.Size.Y);require(Math.Abs(area-(double)plan.Bounds.Size.X*plan.Bounds.Size.Y)<.01,"Ring cut does not cover its complete bounds");
            for(int i=0;i<regions.Length;i++)for(int j=i+1;j<regions.Length;j++)require(!regions[i].Intersects(regions[j]),"Ring ownership overlaps");
            var source=plan.Patches.Select(p=>Surface(p,topology)).ToArray();
            var exactTemplates=new TerrainGpuGrids();
            foreach(var data in source)
            {
                var page=TerrainGpuGridPage.Create(data.Arrays,data.Topology.Axis.Length);var points=data.Arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                require(page.Bytes.Length==points.Length*page.Bands*16&&
                    page.Bands==page.BaseBands+System.Numerics.BitOperations.PopCount((uint)page.ControlMask),
                    "GPU page size differs from its declared compact layout");
                for(int band=0;band<4;band++)
                {
                    var controls=data.Arrays[(int)Mesh.ArrayType.Custom0+band].AsFloat32Array();
                    int offset=TerrainGpuGridPage.ControlOffset(page.ControlMask,band,page.HasConstantColor);
                    for(int i=0;i<Math.Min(controls.Length,12);i++)
                        require((offset<0?0:BitConverter.ToSingle(page.Bytes,(offset*points.Length*4+i)*sizeof(float)))==controls[i],
                            "Direct GPU upload changed a terrain material control");
                }
                var template=exactTemplates.Template(data.Topology,data.Patch.Size);
                require(ReferenceEquals(template,exactTemplates.Template(data.Topology,data.Patch.Size)),"Same-span grid template was not retained");
                var xy=template.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                require(xy.Length==points.Length,"GPU template lost vertices");
                for(int i=0;i<points.Length;i++)
                {
                    var reconstructed=new Vector3(xy[i].X,BitConverter.ToSingle(page.Bytes,(i*4+3)*sizeof(float)),xy[i].Z);
                    require(reconstructed==points[i],"GPU page reconstruction changed emitted canonical or stitched vertices");
                }
            }
            exactTemplates.Clear();
            foreach(var data in source)
            {
                var vertices=data.Arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();var indices=data.Topology.Indices.Span;double triangleArea=0;
                for(int i=0;i<indices.Length;i+=3){var a=vertices[indices[i]];var b=vertices[indices[i+1]];var c=vertices[indices[i+2]];var center=(a+b+c)/3;require(data.Patch.Contains(data.Patch.OriginX+center.X,data.Patch.OriginZ+center.Z),"Triangle crosses finer terrain ownership");triangleArea+=Math.Abs((double)(b.X-a.X)*(c.Z-a.Z)-(double)(b.Z-a.Z)*(c.X-a.X))*.5;}
                require(Math.Abs(triangleArea-data.Patch.OwnedRegions().Sum(r=>(double)r.Size.X*r.Size.Y))<.01,"Masked topology area differs from ownership");
                var water=TerrainRingWater.Build(data,0,true,true);require(water.Count>0&&water[(int)Mesh.ArrayType.Index].AsInt32Array().SequenceEqual(indices.ToArray()),"Water escaped or lost its masked ownership");
            }
            var cut=TerrainRingTransitions.Stitch(plan,source);require(cut.Meshes.Length==source.Length&&cut.StitchedVertices>0,"Complete cut failed to stitch");
            var memo=new TerrainRingTransitions.Cache();var first=TerrainRingTransitions.Stitch(plan,source,cache:memo);var second=TerrainRingTransitions.Stitch(plan,source,cache:memo);
            require(memo.Hits==source.Length&&first.Meshes.Zip(second.Meshes).All(pair=>ReferenceEquals(pair.First,pair.Second)),"Unchanged cut copied or rebuilt its products");
            require(first.Meshes.Zip(cut.Meshes).All(pair=>pair.First.Arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().SequenceEqual(pair.Second.Arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array())),"Dependency cache changed stitched geometry");
            var changed=source.ToArray();changed[0]=changed[0] with{ProductRevision=TerrainRingMeshGeometry.Data.NewRevision(),WaterEnabled=!changed[0].WaterEnabled};var third=TerrainRingTransitions.Stitch(plan,changed,cache:memo);
            require(first.Meshes[0].GeometryFingerprint!=third.Meshes[0].GeometryFingerprint,"A non-position product revision failed to invalidate publication");
            foreach(var data in cut.Meshes)
            {
                int row=data.Topology.Axis.Length;var vertices=data.Arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                for(int i=0;i<row;i++){Edge(i,0,-.001);Edge((row-1)*row+i,0,.001);Edge(i*row,-.001,0);Edge(i*row+row-1,.001,0);}
                void Edge(int index,double dx,double dz)
                {
                    var v=vertices[index];double x=data.Patch.OriginX+v.X,z=data.Patch.OriginZ+v.Z;double px=dx==0?Math.Clamp(x,data.Patch.OriginX+.001,data.Patch.OriginX+data.Patch.Size-.001):x+dx,pz=dz==0?Math.Clamp(z,data.Patch.OriginZ+.001,data.Patch.OriginZ+data.Patch.Size-.001):z+dz;var owner=plan.Owner(px,pz);if(owner is null||owner.Value.Key.Z<data.Patch.Key.Z||owner.Value.Key.Z==data.Patch.Key.Z&&owner.Value.VisualResolution(16)>=data.Patch.VisualResolution(16))return;
                    var other=cut.Meshes.Single(m=>m.Patch.Key==owner.Value.Key);var grid=other.Topology;var points=other.Arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();double lx=x-other.Patch.OriginX,lz=z-other.Patch.OriginZ;double expected=double.NaN;var axis=grid.Axis.Span;
                    for(int iz=0;iz<axis.Length-1;iz++)for(int ix=0;ix<axis.Length-1;ix++)
                    {
                        double x0=other.Patch.Size*axis[ix]/grid.Denominator,x1=other.Patch.Size*axis[ix+1]/grid.Denominator,z0=other.Patch.Size*axis[iz]/grid.Denominator,z1=other.Patch.Size*axis[iz+1]/grid.Denominator;
                        if(lx<x0-1e-6||lx>x1+1e-6||lz<z0-1e-6||lz>z1+1e-6)continue;int a=iz*axis.Length+ix;double tx=(lx-x0)/(x1-x0),tz=(lz-z0)/(z1-z0);expected=points[a].Y*(1-tx)*(1-tz)+points[a+1].Y*tx*(1-tz)+points[a+axis.Length].Y*(1-tx)*tz+points[a+axis.Length+1].Y*tx*tz;
                    }
                    require(double.IsFinite(expected)&&Math.Abs(v.Y-expected)<.0001,"Stitched fine edge differs from emitted coarse edge");
                }
            }
        }
        using var settings=new TerrainRingSettings();foreach(int profile in Enumerable.Range(0,4)){settings.apply_profile(profile);require(settings.validation_errors().Count==0,"Invalid built-in terrain quality profile");require(settings.nearby_vertex_metres==(profile==0?2:profile==3?.5:1),"Profile spacing differs from its label");}
        var changes=new TerrainHeightChanges();changes.Configure(new[]{new Vector4(0,0,8,4)});require(changes.Offset(0,0)==4&&changes.Offset(8,0)==0&&changes.Offset(100,100)==0,"Canonical terrain changes have incorrect support");
    }
    private static TerrainRingMeshGeometry.Data Surface(TerrainRingLayout.Patch patch,TerrainRingTopology topology)
    {
        var grid=topology.Get(patch.VisualResolution(16),patch.Key.Z>0,patch.Hole);int row=grid.Axis.Length,count=grid.VertexCount;var vertices=new Vector3[count];var normals=new Vector3[count];var colors=new Color[count];var uv=new Vector2[count];var controls=new float[count*4];var axis=grid.Axis.Span;
        for(int z=0;z<row;z++)for(int x=0;x<row;x++){double lx=patch.Size*axis[x]/grid.Denominator,lz=patch.Size*axis[z]/grid.Denominator;int i=z*row+x;vertices[i]=new Vector3((float)lx,(float)(Math.Sin((patch.OriginX+lx)*.003)*3+Math.Cos((patch.OriginZ+lz)*.002)),(float)lz);normals[i]=Vector3.Up;colors[i]=new Color(0,0,0,1);uv[i]=new Vector2(1000,0);controls[i*4]=255*65536;}
        var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);arrays[(int)Mesh.ArrayType.Vertex]=vertices;arrays[(int)Mesh.ArrayType.Normal]=normals;arrays[(int)Mesh.ArrayType.Color]=colors;arrays[(int)Mesh.ArrayType.TexUV]=uv;for(int i=0;i<3;i++)arrays[(int)Mesh.ArrayType.Custom0+i]=new float[count*4];arrays[(int)Mesh.ArrayType.Custom3]=controls;arrays[(int)Mesh.ArrayType.Index]=grid.Indices.ToArray();return new(patch,grid,arrays,Array.Empty<byte>(),0,0,-1,Array.Empty<byte>(),0);
    }

    private static void CheckPreviewIndexCoverage(Action<bool,string> require,TerrainRingTopology topology)
    {
        foreach(int span in new[]{5,25})foreach(int resolution in new[]{5,16,20,32,40})
        {
            var grid=topology.Get(resolution,true,default);
            var mask=new bool[span*span];Array.Fill(mask,true);
            require(TerrainPreviewIndexCoverage.Clip(grid,span,mask) is null,
                "Fully owned preview changed its original index buffer.");
            Array.Clear(mask);
            require(TerrainPreviewIndexCoverage.Clip(grid,span,mask)?.Length==0,
                "Fully hidden preview submitted triangles.");
            for(int trial=0;trial<8;trial++)
            {
                for(int cell=0;cell<mask.Length;cell++)mask[cell]=(cell*17+trial*11)%29<5;
                var actual=TerrainPreviewIndexCoverage.Clip(grid,span,mask)??grid.Indices.ToArray();
                var expected=new List<int>();var axis=grid.Axis.ToArray();var indices=grid.Indices.ToArray();
                int row=axis.Length,d=grid.Denominator;
                for(int i=0;i<indices.Length;i+=3)
                {
                    int a=indices[i],b=indices[i+1],c=indices[i+2];
                    int minX=Math.Min(axis[a%row],Math.Min(axis[b%row],axis[c%row]))*span,
                        maxX=Math.Max(axis[a%row],Math.Max(axis[b%row],axis[c%row]))*span,
                        minZ=Math.Min(axis[a/row],Math.Min(axis[b/row],axis[c/row]))*span,
                        maxZ=Math.Max(axis[a/row],Math.Max(axis[b/row],axis[c/row]))*span;
                    bool retain=false;
                    for(int z=0;z<span&&!retain;z++)for(int x=0;x<span&&!retain;x++)
                        retain=mask[z*span+x]&&minX<=(x+1)*d&&maxX>=x*d&&minZ<=(z+1)*d&&maxZ>=z*d;
                    if(retain){expected.Add(a);expected.Add(b);expected.Add(c);}
                }
                require(actual.SequenceEqual(expected),"Preview clipping discarded a potentially owned triangle or retained a fully hidden envelope.");
            }
        }
        require(TerrainPreviewIndexCoverage.Aliases(-130,-10,5,-2,-10,5,128)&&
            !TerrainPreviewIndexCoverage.Aliases(-25,-25,25,-20,-20,5,128)&&
            !TerrainPreviewIndexCoverage.Aliases(-130,-10,5,-2,15,5,128),
            "Wrapped preview ownership confused distinct negative/world cells or genuine nested overlap.");
    }

    private static void CheckIndependentPublication(Action<bool,string> require,TerrainRingTopology topology)
    {
        TerrainRingLayout.Patch Fine(int x)=>new(new Vector3I(x,0,0),32,default);
        var existing=Fine(0);var blocked=Fine(1);var first=Fine(-25);var late=Fine(-24);var adjacent=Fine(2);
        var desired=new TerrainRingLayout.Plan(new[]{blocked,adjacent,first,late,existing},
            new Rect2(-800,0,896,32),Vector2.Zero,32,0);
        var active=desired with{Patches=new[]{existing}};var parked=desired with{Patches=new[]{existing,blocked}};
        var data=desired.Patches.Select(p=>Surface(p,topology)).ToDictionary(d=>d.Patch);
        var activeRaw=active.Patches.Select(p=>data[p]).ToArray();
        var parkedRaw=parked.Patches.Select(p=>data[p]).ToArray();
        var activeCache=new TerrainRingTransitions.Cache{Incremental=true};
        var activeCut=TerrainRingTransitions.Stitch(active,activeRaw,cache:activeCache);
        var parkedCache=activeCache.Fork();
        var parkedCut=TerrainRingTransitions.Stitch(parked,parkedRaw,cache:parkedCache);
        var protectedOwners=new HashSet<TerrainRingLayout.Patch>{blocked};
        // Simulate the parked cave parent waiting for native preparation while
        // numerical work arrives independently in two steps.
        var firstResult=TerrainIndependentPublication.Prepare(desired,desired.Patches,
            new[]{data[existing],data[blocked],data[first],data[adjacent]},
            active,activeRaw,activeCut,activeCache.Fork(),parked,parkedRaw,parkedCut,parkedCache.Fork(),
            Array.Empty<HashSet<TerrainRingLayout.Patch>>(),protectedOwners,false);
        require(firstResult is not null,"A parked native entrance dependency blocked unrelated ready terrain.");
        if(firstResult is null)return;
        require(firstResult.PublishedPlan.Patches.ToHashSet().SetEquals(new[]{existing,first})&&
            firstResult.MergedPlan.Patches.ToHashSet().SetEquals(new[]{existing,first,blocked}),
            "Independent publication admitted the delayed/adjacent owner or lost the parked cave owner.");
        require(firstResult.MergedCut.Meshes.Single(d=>d.Patch==blocked).GeometryFingerprint==
            parkedCut.Meshes.Single(d=>d.Patch==blocked).GeometryFingerprint,
            "Independent publication replaced the parked cave parent mesh identity.");
        var secondResult=TerrainIndependentPublication.Prepare(desired,desired.Patches,
            data.Values.ToArray(),firstResult.PublishedPlan,firstResult.PublishedSources,firstResult.PublishedCut,
            firstResult.PublishedCache.Fork(),firstResult.MergedPlan,firstResult.MergedSources,firstResult.MergedCut,
            firstResult.MergedCache.Fork(),Array.Empty<HashSet<TerrainRingLayout.Patch>>(),protectedOwners,false);
        require(secondResult is not null&&secondResult.PublishedPlan.Patches.ToHashSet().SetEquals(new[]{existing,first,late})&&
            secondResult.MergedCut.Meshes.Single(d=>d.Patch==blocked).GeometryFingerprint==
            parkedCut.Meshes.Single(d=>d.Patch==blocked).GeometryFingerprint,
            "A subsequent ready independent neighbor could not publish before the parked native ticket.");
        var unsafeOnly=TerrainIndependentPublication.Prepare(desired,desired.Patches,
            new[]{data[existing],data[blocked],data[adjacent]},active,activeRaw,activeCut,activeCache.Fork(),
            parked,parkedRaw,parkedCut,parkedCache.Fork(),Array.Empty<HashSet<TerrainRingLayout.Patch>>(),protectedOwners,false);
        require(unsafeOnly is null,"Independent publication accepted an unproven overlapping or adjacent parked dependency.");
    }

    private static void CheckAlignedCoarseGrids(Action<bool,string> require)
    {
        var topology=new TerrainRingTopology();
        var templates=new TerrainGpuGrids();
        foreach(int baseResolution in new[]{16,32,64})
        for(int level=0;level<4;level++)
        foreach(int divisor in level==3?new[]{1,2,4}:new[]{1})
        {
            var patch=new TerrainRingLayout.Patch(new Vector3I(-2,3,level),TerrainRingResidency.Size(level),TerrainRingLayout.Mask.None)
                {DetailDivisor=divisor};
            int nominal=baseResolution/divisor,actual=patch.VisualResolution(baseResolution);
            require(level==0?actual==baseResolution:actual%5==0,"Visual lattice lost the five-way alignment");
            if(level==0)continue;
            var old=topology.Get(nominal,true,TerrainRingLayout.Mask.None);
            var grid=topology.Get(actual,true,new TerrainRingLayout.Mask(1,1,4,4));
            require(grid.Axis.Length==actual+1&&grid.VertexCount<=old.VertexCount,"Aligned lattice grew the previous vertex budget");
            var shared=templates.Template(grid,patch.Size);
            var other=templates.Template(grid,patch.Size*5);
            require(!ReferenceEquals(shared,other),"Different physical spans aliased one GPU grid");
            var emitted=shared.SurfaceGetArrays(0)[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var knots=grid.Axis.Span;
            for(int i=0;i<emitted.Length;i++)require(emitted[i].X==(float)(patch.Size*knots[i%knots.Length]/grid.Denominator)&&emitted[i].Z==(float)(patch.Size*knots[i/knots.Length]/grid.Denominator),"Non-binary lattice was rounded twice on GPU");
            require(level!=1||patch.Size/actual<=9,"Low quality lost cave-parent support spacing");
            double area=0;
            var axis=grid.Axis.Span;var indices=grid.Indices.Span;int row=axis.Length;
            for(int i=0;i<indices.Length;i+=3)
            {
                int a=indices[i],b=indices[i+1],c=indices[i+2];
                area+=((axis[b%row]-axis[a%row])*(axis[c/row]-axis[a/row])-
                    (axis[b/row]-axis[a/row])*(axis[c%row]-axis[a%row]))*.5;
            }
            require(Math.Abs(area/(grid.Denominator*(double)grid.Denominator)-16.0/25)<1e-10,
                "Aligned grid changed masked ownership area");
        }
        templates.Clear();
    }

    private static void CheckMixedBackendSeams(Action<bool,string> require,TerrainRingTopology topology)
    {
        int totalMultipleCoarse=0;
        // (16,16) aligns the finest footprint with a coarse cell, so its corners
        // meet two different coarse owners. Offset layouts exercise masked cells.
        foreach(var focus in new[]{Vector2.Zero,new Vector2(16,16),new Vector2(15.99f,47.99f),new Vector2(-49,-145)})
        {
            var plan=new TerrainRingLayout(16,3,4000).Select(focus);
            var source=plan.Patches.Select(p=>Surface(p,topology)).ToArray();
            var originalArrays=new byte[source.Length][];var originalGround=new byte[source.Length][];
            for(int patchIndex=0;patchIndex<source.Length;patchIndex++)
            {
                var data=source[patchIndex];var arrays=data.Arrays;var vertices=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                float offset=(patchIndex%3-1)*.002f;
                for(int i=0;i<vertices.Length;i++)vertices[i].Y+=offset;
                var normals=Enumerable.Repeat(new Vector3(offset*.05f,1,offset*.03f).Normalized(),vertices.Length).ToArray();
                arrays[(int)Mesh.ArrayType.Vertex]=vertices;arrays[(int)Mesh.ArrayType.Normal]=normals;
                data=data with{AuthoritativeGround=arrays,Collision=new Godot.Collections.Dictionary{["ground_faces"]=vertices.Take(3).ToArray()}};
                if(patchIndex%2==0)
                {
                    var products=new TerrainVertexProducts(vertices,normals,arrays[(int)Mesh.ArrayType.Color].AsColorArray(),arrays[(int)Mesh.ArrayType.TexUV].AsVector2Array(),new Vector2[vertices.Length],
                        arrays[(int)Mesh.ArrayType.Custom0].AsFloat32Array(),arrays[(int)Mesh.ArrayType.Custom1].AsFloat32Array(),arrays[(int)Mesh.ArrayType.Custom2].AsFloat32Array(),arrays[(int)Mesh.ArrayType.Custom3].AsFloat32Array());
                    data=data with{Products=products,Arrays=null!};
                }
                source[patchIndex]=data;originalArrays[patchIndex]=GD.VarToBytes(data.Arrays);originalGround[patchIndex]=GD.VarToBytes(data.AuthoritativeGround);
            }
            var cache=new TerrainRingTransitions.Cache();
            var first=TerrainRingTransitions.Stitch(plan,source,cache:cache,gpuPages:true);
            require(cache.Boundaries.Count>0,"Mixed CPU/GPU fixture did not exercise differing same-level endpoints");
            var second=TerrainRingTransitions.Stitch(plan,source.Reverse(),cache:cache,gpuPages:true);
            require(cache.Hits==source.Length&&cache.BoundaryHits>0&&first.Meshes.Zip(second.Meshes).All(pair=>ReferenceEquals(pair.First,pair.Second)&&pair.First.ProductRevision==pair.Second.ProductRevision),
                "Repeated mixed-backend cut rebuilt normalized products or depended on worker completion order");
            var incremental=new TerrainRingTransitions.Cache{Incremental=true};
            var localFirst=TerrainRingTransitions.Stitch(plan,source,cache:incremental,gpuPages:true);
            var localRepeat=TerrainRingTransitions.Stitch(plan,source.Reverse(),cache:incremental,gpuPages:true);
            require(incremental.IncrementalBoundarySkips==source.Length&&incremental.IncrementalSeamSkips==source.Length&&
                localFirst.Meshes.Zip(localRepeat.Meshes).All(pair=>ReferenceEquals(pair.First,pair.Second)),
                "Incremental certificates did not reuse the unchanged publication exactly.");
            CompareLocal(first,localFirst);
            // Remove an outer corner owner, retain the others, then restore
            // it in reversed source order with one changed raw revision.
            var removed=source.Last(d=>d.Patch.Key.Z==plan.OuterRings);
            var reduced=source.Where(d=>d.Patch!=removed.Patch).ToArray();
            var reducedPlan=plan with{Patches=reduced.Select(d=>d.Patch).ToArray()};
            CompareLocal(TerrainRingTransitions.Stitch(reducedPlan,reduced,gpuPages:true),
                TerrainRingTransitions.Stitch(reducedPlan,reduced,cache:incremental,gpuPages:true));
            var changed=source.ToArray();
            changed[0]=changed[0] with{ProductRevision=TerrainRingMeshGeometry.Data.NewRevision(),WaterEnabled=!changed[0].WaterEnabled};
            CompareLocal(TerrainRingTransitions.Stitch(plan,changed,gpuPages:true),
                TerrainRingTransitions.Stitch(plan,changed.Reverse(),cache:incremental,gpuPages:true));
            incremental.Clear();
            require(incremental.Normalized.Count==0&&incremental.Seams.Count==0,
                "Incremental transition cache retained native products after release.");
            void CompareLocal(TerrainRingTransitions.Result expected,TerrainRingTransitions.Result actual)
            {
                require(expected.StitchedVertices==actual.StitchedVertices&&expected.MaximumHeightAdjustment==actual.MaximumHeightAdjustment&&
                    expected.Meshes.Length==actual.Meshes.Length,"Incremental seam certificate changed numerical seam results.");
                foreach(var (a,b) in expected.Meshes.Zip(actual.Meshes))
                    require(a.Patch==b.Patch&&GD.VarToBytes(a.Arrays).SequenceEqual(GD.VarToBytes(b.Arrays))&&
                        GD.VarToBytes(a.LocalWater).SequenceEqual(GD.VarToBytes(b.LocalWater))&&
                        ReferenceEquals(a.Collision,b.Collision)&&ReferenceEquals(a.AuthoritativeGround,b.AuthoritativeGround),
                        "Incremental seam work changed emitted geometry, material channels, water or collision.");
            }
            var reordered=TerrainRingTransitions.Stitch(plan with{Patches=plan.Patches.Reverse().ToArray()},source);
            var reorderedByKey=reordered.Meshes.ToDictionary(data=>data.Patch.Key);
            for(int i=0;i<source.Length;i++)
            {
                require(GD.VarToBytes(source[i].Arrays).SequenceEqual(originalArrays[i]),"Seam normalization mutated an original visual product");
                require(ReferenceEquals(first.Meshes[i].AuthoritativeGround,source[i].AuthoritativeGround)&&ReferenceEquals(first.Meshes[i].Collision,source[i].Collision)&&GD.VarToBytes(first.Meshes[i].AuthoritativeGround).SequenceEqual(originalGround[i]),
                    "Visual seam normalization changed canonical collision data");
                require(first.Meshes[i].Arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().SequenceEqual(reorderedByKey[source[i].Patch.Key].Arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array()),
                    "Same-level seam ownership depended on the plan enumeration order");
            }
            var byKey=first.Meshes.ToDictionary(data=>data.Patch.Key);
            var shared=new Dictionary<(int Level,double X,double Z),float>();int sameLevel=0,multipleCoarse=0;
            foreach(var data in first.Meshes)
            {
                int row=data.Topology.Axis.Length;var axis=data.Topology.Axis.Span;var vertices=data.Arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();var used=data.Topology.Indices.ToArray().ToHashSet();
                var coarseOwners=new Dictionary<int,HashSet<Vector3I>>();
                for(int i=0;i<row;i++){Edge(i,0,-.001);Edge((row-1)*row+i,0,.001);Edge(i*row,-.001,0);Edge(i*row+row-1,.001,0);}
                foreach(var pair in coarseOwners)if(pair.Value.Count>1)multipleCoarse++;
                var boundary=new HashSet<int>();for(int i=0;i<row;i++){boundary.Add(i);boundary.Add((row-1)*row+i);boundary.Add(i*row);boundary.Add(i*row+row-1);}
                foreach(int index in boundary)
                {
                    if(!used.Contains(index))continue;
                    var key=(data.Patch.Key.Z,data.Patch.OriginX+data.Patch.Size*axis[index%row]/data.Topology.Denominator,data.Patch.OriginZ+data.Patch.Size*axis[index/row]/data.Topology.Denominator);
                    if(shared.TryGetValue(key,out float prior)){sameLevel++;require(Math.Abs((double)prior-vertices[index].Y)<.000001,"Same-level emitted terrain edges retained a mixed-backend crack");}
                    else shared.Add(key,vertices[index].Y);
                }
                void Edge(int index,double dx,double dz)
                {
                    if(!used.Contains(index))return;
                    var point=vertices[index];double x=data.Patch.OriginX+point.X,z=data.Patch.OriginZ+point.Z;
                    double px=dx==0?Math.Clamp(x,data.Patch.OriginX+.001,data.Patch.OriginX+data.Patch.Size-.001):x+dx;
                    double pz=dz==0?Math.Clamp(z,data.Patch.OriginZ+.001,data.Patch.OriginZ+data.Patch.Size-.001):z+dz;
                    var owner=plan.Owner(px,pz);if(owner is null||owner.Value.Key.Z<data.Patch.Key.Z||owner.Value.Key.Z==data.Patch.Key.Z&&owner.Value.VisualResolution(16)>=data.Patch.VisualResolution(16))return;
                    if(!coarseOwners.TryGetValue(index,out var owners))coarseOwners[index]=owners=new HashSet<Vector3I>();owners.Add(owner.Value.Key);
                    var coarse=byKey[owner.Value.Key];var knots=coarse.Topology.Axis.Span;var points=coarse.Arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                    double ux=(x-coarse.Patch.OriginX)/coarse.Patch.Size*coarse.Topology.Denominator,uz=(z-coarse.Patch.OriginZ)/coarse.Patch.Size*coarse.Topology.Denominator;
                    int ix=0,iz=0;while(ix<knots.Length-2&&knots[ix+1]<=ux)ix++;while(iz<knots.Length-2&&knots[iz+1]<=uz)iz++;
                    double tx=Math.Clamp((ux-knots[ix])/(knots[ix+1]-knots[ix]),0,1),tz=Math.Clamp((uz-knots[iz])/(knots[iz+1]-knots[iz]),0,1);int a=iz*knots.Length+ix;
                    double h0=points[a].Y+((double)points[a+1].Y-points[a].Y)*tx,h1=points[a+knots.Length].Y+((double)points[a+knots.Length+1].Y-points[a+knots.Length].Y)*tx;
                    require(Math.Abs(point.Y-(h0+(h1-h0)*tz))<.000001,"Mixed-backend fine edge did not follow its finalized coarse owner");
                }
            }
            require(sameLevel>0,"Mixed-backend fixture did not cover shared same-level edges");totalMultipleCoarse+=multipleCoarse;
            cache.Clear();require(cache.Entries.Count==0&&cache.Boundaries.Count==0,"Transition release retained normalized source products");
        }
        require(totalMultipleCoarse>0,"Mixed-backend fixtures did not cover two-coarse-owner corners");
    }
}

// Frozen pre-optimization selector, for exact differential and allocation
// regression checks only. Production code never calls it.
internal static class LegacyLocalPublicationSelector
{
    private readonly record struct Rectangle(double X0,double Z0,double X1,double Z1)
    {
        public double Area=>(X1-X0)*(Z1-Z0);
        public bool Overlaps(Rectangle b)=>X0<b.X1&&X1>b.X0&&Z0<b.Z1&&Z1>b.Z0;
        public bool Touches(Rectangle b)=>((X1==b.X0||X0==b.X1)&&Math.Min(Z1,b.Z1)>Math.Max(Z0,b.Z0))||((Z1==b.Z0||Z0==b.Z1)&&Math.Min(X1,b.X1)>Math.Max(X0,b.X0));
        public double IntersectionArea(Rectangle b)=>Math.Max(0,Math.Min(X1,b.X1)-Math.Max(X0,b.X0))*Math.Max(0,Math.Min(Z1,b.Z1)-Math.Max(Z0,b.Z0));
    }
    internal static TerrainRingLayout.Patch[]? Select(TerrainRingLayout.Patch[] published,TerrainRingLayout.Patch[] requested,HashSet<TerrainRingLayout.Patch> ready,Func<bool>? cancelled=null, int additionBudget=int.MaxValue, HashSet<TerrainRingLayout.Patch>? entranceGroup=null,
        IReadOnlyList<HashSet<TerrainRingLayout.Patch>>? entranceGroups=null,
        bool retireObsolete=false,HashSet<TerrainRingLayout.Patch>? protectedOwners=null,
        HashSet<TerrainRingLayout.Patch>? forbiddenOwners=null)
    {
        var groups=entranceGroups??(entranceGroup is null?Array.Empty<HashSet<TerrainRingLayout.Patch>>():new[]{entranceGroup});
        var regions=new Dictionary<TerrainRingLayout.Patch,Rectangle[]>();
        Rectangle[] Regions(TerrainRingLayout.Patch p)
        {if(!regions.TryGetValue(p,out var result))regions[p]=result=p.OwnedRegions().Select(r=>new Rectangle(p.OriginX+r.Position.X,p.OriginZ+r.Position.Y,p.OriginX+r.End.X,p.OriginZ+r.End.Y)).ToArray();return result;}
        // Reject disjoint bounding envelopes before enumerating partial-hole
        // ownership rectangles. Cache exact pair answers for the duration of
        // this publication transaction; repeated dependency closures then
        // reuse the same proof without rebuilding LINQ enumerations.
        var overlapping=new Dictionary<(TerrainRingLayout.Patch,TerrainRingLayout.Patch),bool>();
        var touching=new Dictionary<(TerrainRingLayout.Patch,TerrainRingLayout.Patch),bool>();
        static bool EnvelopesMeet(TerrainRingLayout.Patch a,TerrainRingLayout.Patch b,bool strict)
        {
            if(strict)
                return a.OriginX<b.OriginX+b.Size&&a.OriginX+a.Size>b.OriginX&&
                    a.OriginZ<b.OriginZ+b.Size&&a.OriginZ+a.Size>b.OriginZ;
            return a.OriginX<=b.OriginX+b.Size&&a.OriginX+a.Size>=b.OriginX&&
                a.OriginZ<=b.OriginZ+b.Size&&a.OriginZ+a.Size>=b.OriginZ;
        }
        bool Overlap(TerrainRingLayout.Patch a,TerrainRingLayout.Patch b)
        {
            if(!EnvelopesMeet(a,b,true))return false;
            if(overlapping.TryGetValue((a,b),out bool cached))return cached;
            bool hit=Regions(a).Any(x=>Regions(b).Any(x.Overlaps));
            overlapping[(a,b)]=hit;return hit;
        }
        // A tile key identifies one mesh, even when two ownership variants do not overlap.
        bool Conflicts(TerrainRingLayout.Patch a,TerrainRingLayout.Patch b)=>a.Key==b.Key||Overlap(a,b);
        bool Touch(TerrainRingLayout.Patch a,TerrainRingLayout.Patch b)
        {
            if(!EnvelopesMeet(a,b,false))return false;
            if(touching.TryGetValue((a,b),out bool cached))return cached;
            bool hit=Regions(a).Any(x=>Regions(b).Any(x.Touches));
            touching[(a,b)]=hit;return hit;
        }
        bool CoversRetiredOwners(IEnumerable<TerrainRingLayout.Patch> retired, IEnumerable<TerrainRingLayout.Patch> incoming)
        {
            var replacements = incoming.ToHashSet();
            // Only the part inside the new view needs a successor. Requiring
            // coverage outside it holds a retiring edge tile until the final swap.
            foreach (var old in retired)
                foreach (var target in requested)
                    if (Overlap(old,target) && !replacements.Contains(target)) return false;
            return true;
        }
        var original=new HashSet<TerrainRingLayout.Patch>(published);var accepted=new HashSet<TerrainRingLayout.Patch>(published);
        // Retiring disjoint old ground is a separate bounded transaction, not
        // a hidden side effect of every addition. Until new local support is
        // visible the caller retains the conservative distant-flight fallback.
        bool Protected(TerrainRingLayout.Patch patch)=>protectedOwners?.Contains(patch)==true;
        bool? protectedTransaction=null;
        int maximumPublished = Math.Max(published.Length, requested.Length * 2);
        // Near owners get the first opportunity. Disjoint distant closures can also complete.
        int added = 0;
        foreach(var seed in requested)
        {
            if(cancelled?.Invoke()==true)throw new OperationCanceledException();
            if(accepted.Contains(seed))continue;
            if(!ready.Contains(seed))continue;
            var additions=new HashSet<TerrainRingLayout.Patch>{seed};var removals=new HashSet<TerrainRingLayout.Patch>();bool valid=true,changed=true;
            while(changed&&valid)
            {
                changed=false;
                foreach(var group in groups)
                {
                    if(!additions.Overlaps(group))continue;
                    foreach(var tile in group)
                    {
                        if(accepted.Contains(tile)||additions.Contains(tile))continue;
                        if(!ready.Contains(tile)){valid=false;break;}
                        additions.Add(tile);changed=true;
                    }
                    if(!valid)break;
                }
                if(!valid)break;
                foreach(var old in accepted)if(!removals.Contains(old)&&additions.Any(p=>Conflicts(old,p))){removals.Add(old);changed=true;}
                foreach(var next in requested)if(!additions.Contains(next)&&removals.Any(p=>Conflicts(p,next)))
                {if(!ready.Contains(next)&&!accepted.Contains(next)){valid=false;break;}additions.Add(next);changed=true;}
                if(!valid)break;
                var mixed=accepted.Where(p=>!removals.Contains(p)).Concat(additions).Distinct().ToArray();
                // Retained neighbors already passed the edge check in the visible cut.
                foreach(var incoming in additions)
                {
                    foreach(var neighbor in mixed)
                    {
                        if(Math.Abs(incoming.Key.Z-neighbor.Key.Z)<=1 || !Touch(incoming,neighbor))continue;
                        if(additions.Contains(neighbor)){valid=false;break;}
                        if(removals.Add(neighbor))changed=true;
                    }
                    if(!valid)break;
                }
                if(cancelled?.Invoke()==true)throw new OperationCanceledException();
            }
            if(!valid)continue;
            if(forbiddenOwners is not null&&(additions.Overlaps(forbiddenOwners)||removals.Overlaps(forbiddenOwners)))continue;
            bool affected=additions.Any(Protected)||removals.Any(Protected);
            // An entrance or its immediate seam support gets its own atomic
            // transaction, never mixed with an unrelated already-ready owner.
            if(protectedTransaction.HasValue&&(affected||protectedTransaction.Value))continue;
            if (removals.Count == 0)
            {
                // A long flight can put the nearby grid outside the old cut.
                // Publish independent ready owners while retaining old ground.
                if (accepted.Count + additions.Count > maximumPublished) continue;
            }
            else
            {
                if (!CoversRetiredOwners(removals, additions)) continue;
            }
            accepted.ExceptWith(removals);accepted.UnionWith(additions);
            protectedTransaction=affected;
            added += additions.Count;
            if(affected||added>=additionBudget)break;
        }
        if(added==0&&retireObsolete)
        {
            foreach(var old in published)
            {
                if(cancelled?.Invoke()==true)throw new OperationCanceledException();
                if(Protected(old)||forbiddenOwners?.Contains(old)==true||requested.Any(next=>Conflicts(old,next)))continue;
                accepted.Remove(old);
                if(++added>=additionBudget)break;
            }
        }
        if(accepted.SetEquals(original))return null;
        return accepted.OrderBy(p=>p.Key.Z).ThenBy(p=>p.Key.Y).ThenBy(p=>p.Key.X).ToArray();
    }
}

using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PredatorIsle.Terrain;

/// <summary>Fine visual edges follow the actual coarse polyline; gameplay ground remains canonical.</summary>
public static class TerrainRingTransitions
{
    public sealed record Result(TerrainRingMeshGeometry.Data[] Meshes,int StitchedVertices,double MaximumHeightAdjustment);
    /// <summary>Worker-owned memoization, retained for the last cut only. No mesh content hashing.</summary>
    public sealed class Cache
    {
        internal Dictionary<string,(TerrainRingMeshGeometry.Data Data,int Count,double Adjustment)> Entries=new();
        internal Dictionary<string,(TerrainRingMeshGeometry.Data Data,int Count,double Adjustment)> Boundaries=new();
        // Only the most recently completed phase is retained. Weak identities
        // do not pin a second graph of raw terrain products beside its output.
        internal Dictionary<Vector3I,ExactEntry> ExactEntries=new();
        internal Dictionary<Vector3I,ExactEntry> ExactBoundaries=new();
        private long exactEntryBytes,exactBoundaryBytes;
        public long ExactHits{get;internal set;}
        public long ExactBoundaryHits{get;internal set;}
        // Primitive witness payload only; dictionary/weak-reference overhead
        // is additional and bounded by the same current-cut entry counts.
        public long ExactWitnessBytes=>System.Threading.Interlocked.Read(ref exactEntryBytes)+
            System.Threading.Interlocked.Read(ref exactBoundaryBytes);
        internal void SetExactEntries(Dictionary<Vector3I,ExactEntry> entries,long bytes)
        {ExactEntries=entries;System.Threading.Interlocked.Exchange(ref exactEntryBytes,bytes);}
        internal void SetExactBoundaries(Dictionary<Vector3I,ExactEntry> entries,long bytes)
        {ExactBoundaries=entries;System.Threading.Interlocked.Exchange(ref exactBoundaryBytes,bytes);}
        private Dictionary<BoundaryKey,BoundaryOwner> boundaryOwners=new();
        private int boundaryCapacity;
        internal int BoundaryScratchCapacity=>boundaryCapacity;
        internal long BoundaryScratchBytes=>(long)boundaryCapacity*
            (System.Runtime.CompilerServices.Unsafe.SizeOf<BoundaryKey>()+System.Runtime.CompilerServices.Unsafe.SizeOf<BoundaryOwner>()+12);
        internal int BoundaryScratchCount=>boundaryOwners.Count;
        internal Dictionary<BoundaryKey,BoundaryOwner> BoundaryScratch(int required)
        {
            // This cache is owned by one publication worker. Keep only a
            // bounded scratch allocation for its current cut; no product,
            // native resource or owner survives in this map between calls.
            if(BoundaryScratchCapacity>Math.Max(256,(long)required*2))
                boundaryOwners=new Dictionary<BoundaryKey,BoundaryOwner>(required);
            boundaryCapacity=boundaryOwners.EnsureCapacity(required);
            boundaryOwners.Clear();
            return boundaryOwners;
        }
        public long Hits{get;internal set;}
        public long Misses{get;internal set;}
        public long BoundaryHits{get;internal set;}
        public void Clear(){Entries.Clear();Boundaries.Clear();boundaryOwners=new();boundaryCapacity=0;
            SetExactEntries(new(),0);SetExactBoundaries(new(),0);}
    }
    internal readonly record struct EdgeSample(int Index,float Height,Vector3 Normal,Color Weights,float MaterialUp);
    internal sealed class ExactEntry
    {
        private readonly WeakReference<TerrainRingMeshGeometry.Data> source;
        private readonly bool gpuPages;
        internal readonly EdgeSample[] Samples;
        internal readonly (TerrainRingMeshGeometry.Data Data,int Count,double Adjustment) Output;
        internal long Bytes=>(long)Samples.Length*System.Runtime.CompilerServices.Unsafe.SizeOf<EdgeSample>();
        internal ExactEntry(TerrainRingMeshGeometry.Data original,bool gpu,
            (TerrainRingMeshGeometry.Data Data,int Count,double Adjustment) output,EdgeSample[] samples)
        {source=new(original);gpuPages=gpu;Output=output;Samples=samples;}
        internal bool SameSource(TerrainRingMeshGeometry.Data original,bool gpu) =>
            gpuPages==gpu&&source.TryGetTarget(out var prior)&&ReferenceEquals(prior,original);
    }
    private static bool SameBits(float a,float b)=>BitConverter.SingleToInt32Bits(a)==BitConverter.SingleToInt32Bits(b);
    private static bool SameSample(EdgeSample a,float height,Vector3 normal,Color weights,float materialUp) =>
        SameBits(a.Height,height)&&SameBits(a.Normal.X,normal.X)&&SameBits(a.Normal.Y,normal.Y)&&
        SameBits(a.Normal.Z,normal.Z)&&SameBits(a.Weights.R,weights.R)&&SameBits(a.Weights.G,weights.G)&&
        SameBits(a.Weights.B,weights.B)&&SameBits(a.Weights.A,weights.A)&&SameBits(a.MaterialUp,materialUp);
    private static bool SameSamples(EdgeSample[] saved,List<EdgeSample> updates)
    {
        if(saved.Length!=updates.Count)return false;
        for(int i=0;i<saved.Length;i++)
        {
            var value=updates[i];
            if(saved[i].Index!=value.Index||!SameSample(saved[i],value.Height,value.Normal,value.Weights,value.MaterialUp))return false;
        }
        return true;
    }
    private static bool SameSamples(EdgeSample[] saved,
        Dictionary<int,(float Height,Vector3 Normal,Color Weights,float MaterialUp)> resolved)
    {
        if(saved.Length!=resolved.Count)return false;
        foreach(var sample in saved)
            if(!resolved.TryGetValue(sample.Index,out var value)||
                !SameSample(sample,value.Height,value.Normal,value.Weights,value.MaterialUp))return false;
        return true;
    }
    private sealed class Working
    {
        public TerrainRingMeshGeometry.Data Data;
        public readonly Vector3[] Vertices,Normals;
        public readonly Color[] Colors;
        public readonly Vector2[] Surface;
        public Working(TerrainRingMeshGeometry.Data data,bool mutable=true)
        {
            if(data.Products is TerrainVertexProducts products){Vertices=mutable?(Vector3[])products.Vertices.Clone():products.Vertices;Normals=mutable?(Vector3[])products.Normals.Clone():products.Normals;Colors=mutable?(Color[])products.Colors.Clone():products.Colors;Surface=mutable?(Vector2[])products.Surface.Clone():products.Surface;Data=mutable?data with{Products=products with{Vertices=Vertices,Normals=Normals,Colors=Colors,Surface=Surface},Arrays=null!}:data;}
            else{Data=mutable?data with{Arrays=data.Arrays.Duplicate()}:data;Vertices=data.Arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();Normals=data.Arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();Colors=data.Arrays[(int)Mesh.ArrayType.Color].AsColorArray();if(Colors.Length!=Vertices.Length)Colors=new Color[Vertices.Length];Surface=data.Arrays[(int)Mesh.ArrayType.TexUV2].VariantType==Variant.Type.Nil?Array.Empty<Vector2>():data.Arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array();}
        }
        public float MaterialUp(int index)=>Surface.Length==Vertices.Length&&Surface[index].Y<0?TerrainMaterialShape.Decode(Surface[index].Y).NormalY:Normals[index].Y;
        public bool SetMaterialUp(int index,float up)
        {
            if(Surface.Length!=Vertices.Length||Surface[index].Y>=0)return false;
            float next=TerrainMaterialShape.Encode(TerrainMaterialShape.Decode(Surface[index].Y).Drainage,up);
            if(next==Surface[index].Y)return false;
            Surface[index]=new Vector2(Surface[index].X,next);return true;
        }
        public void Publish(){if(Data.Products is not null)return;Data.Arrays[(int)Mesh.ArrayType.Vertex]=Vertices;Data.Arrays[(int)Mesh.ArrayType.Normal]=Normals;Data.Arrays[(int)Mesh.ArrayType.Color]=Colors;if(Surface.Length>0)Data.Arrays[(int)Mesh.ArrayType.TexUV2]=Surface;}
    }
    public static Result Stitch(TerrainRingLayout.Plan plan,IEnumerable<TerrainRingMeshGeometry.Data> source,Func<bool>? cancelled=null,Cache? cache=null,bool gpuPages=false)
    {
        using var diagnosticStitch=TerrainWorkCharacterization.MeasurePublication(TerrainWorkCharacterization.Phase.Stitch);
        var originals=source.ToDictionary(m=>m.Patch.Key);var final=new Dictionary<Vector3I,TerrainRingMeshGeometry.Data>();var meshes=new Dictionary<Vector3I,Working>();var next=new Dictionary<string,(TerrainRingMeshGeometry.Data Data,int Count,double Adjustment)>();
        var nextExact=new Dictionary<Vector3I,ExactEntry>();long nextExactBytes=0;
        foreach(var patch in plan.Patches)if(!originals.TryGetValue(patch.Key,out var value)||value.Patch!=patch)throw new InvalidOperationException("A complete, matching ring cut is required before stitching.");
        // Adjacent workers can use a GPU batch or its CPU fallback independently.
        // Reconcile their shared raw endpoints before coarser-edge interpolation;
        // otherwise a fine corner can see two valid but millimetres-apart owners.
        NormalizeBoundaries(plan,originals,cancelled,cache,out int stitched,out double maxAdjustment);
        double epsilon=plan.BaseSize*.0001;
        var byLevel=plan.Patches.GroupBy(p=>p.Key.Z).OrderBy(g=>g.Key)
            .Select(g=>(Level:g.Key,Size:g.First().Size,Uniform:g.All(p=>p.Size==g.First().Size),
                Tiles:g.ToDictionary(p=>p.Key))).ToArray();
        TerrainRingLayout.Patch? Owner(double x,double z)
        {
            foreach(var level in byLevel)
            {
                if(!level.Uniform)return plan.Owner(x,z);
                double cx=Math.Floor(x/level.Size),cz=Math.Floor(z/level.Size);
                if(cx<int.MinValue||cx>int.MaxValue||cz<int.MinValue||cz>int.MaxValue)return plan.Owner(x,z);
                if(level.Tiles.TryGetValue(new Vector3I((int)cx,(int)cz,level.Level),out var candidate)&&candidate.Contains(x,z))return candidate;
            }
            return null;
        }
        // Per-call scratch is consumed synchronously and never stored in a published product.
        var visits=new List<(int Index,TerrainRingLayout.Patch Owner)>();
        var resolved=new Dictionary<int,(float Height,Vector3 Normal,Color Weights,float MaterialUp)>();
        // Coarser rings are finalized first, so a corner shared by three levels has one height.
        foreach(var patch in plan.Patches.OrderByDescending(p=>p.Key.Z).ThenBy(p=>originals[p.Key].Topology.Denominator))
        {
            if(cancelled?.Invoke()==true)throw new OperationCanceledException();
            var original=originals[patch.Key];int row=original.Topology.Axis.Length;
            visits.Clear();resolved.Clear();
            for(int i=0;i<row;i++)
            {
                Find(i,0,-epsilon);Find((row-1)*row+i,0,epsilon);Find(i*row,-epsilon,0);Find(i*row+row-1,epsilon,0);
            }
            // Boundary identities include finalized coarse edges, so corner dependencies propagate.
            // The raw product identity also invalidates water, materials, sidecars and collision.
            string key=original.ProductRevision+":"+gpuPages+":"+string.Join(",",visits.Select(v=>v.Owner.Key).Distinct().OrderBy(k=>k.Z).ThenBy(k=>k.Y).ThenBy(k=>k.X).Select(k=>final[k].ProductRevision));
            if(cache is not null&&cache.Entries.TryGetValue(key,out var saved))
            {
                cache.Hits++;next[key]=saved;final[patch.Key]=saved.Data;stitched+=saved.Count;maxAdjustment=Math.Max(maxAdjustment,saved.Adjustment);
                if(cache.ExactEntries.TryGetValue(patch.Key,out var exact)&&exact.SameSource(original,gpuPages)&&
                    ReferenceEquals(exact.Output.Data,saved.Data))
                {nextExact[patch.Key]=exact;nextExactBytes+=exact.Bytes;}
                continue;
            }
            if(cache is not null)cache.Misses++;
            Working? mesh=null;double adjustment=0;
            if(visits.Count>0)
            {
                // Resolve from immutable managed vertices before cloning the
                // mutable channels. Legacy native-array inputs keep their
                // previous decode/clone path and are not exact-reuse candidates.
                mesh=original.Products is null?new Working(original):null;
                var vertices=original.Products?.Vertices??mesh!.Vertices;
                foreach(var visit in visits)
                {
                    var vertex=vertices[visit.Index];var owner=visit.Owner;
                    if(!meshes.TryGetValue(owner.Key,out var coarse))meshes[owner.Key]=coarse=new Working(final[owner.Key],false);
                    var value=SampleEdge(coarse,patch.OriginX+vertex.X,patch.OriginZ+vertex.Z);
                    if(resolved.TryGetValue(visit.Index,out var prior)&&Math.Abs((double)prior.Height-value.Height)>1e-4)throw new InvalidOperationException("Coarse ring corner heights disagree; the cut must remain hidden.");resolved.TryAdd(visit.Index,value);
                }
                // The full dependency key can change because a neighbor
                // changed its water or unused interior. Identical consumed
                // samples and the very same own product determine every output
                // channel, including local water and GPU payloads.
                if(cache is not null&&original.Products is not null&&
                    cache.ExactEntries.TryGetValue(patch.Key,out var exact)&&exact.SameSource(original,gpuPages)&&
                    SameSamples(exact.Samples,resolved))
                {
                    cache.ExactHits++;next[key]=exact.Output;final[patch.Key]=exact.Output.Data;
                    nextExact[patch.Key]=exact;nextExactBytes+=exact.Bytes;
                    stitched+=exact.Output.Count;maxAdjustment=Math.Max(maxAdjustment,exact.Output.Adjustment);continue;
                }
                mesh??=new Working(original);
                bool changed=false;
                foreach(var (i,value) in resolved)
                {
                    var position=mesh.Vertices[i];
                    bool materialChanged=mesh.SetMaterialUp(i,value.MaterialUp);
                    if(position.Y==value.Height&&mesh.Normals[i]==value.Normal&&mesh.Colors[i]==value.Weights&&!materialChanged)continue;
                    changed=true;
                    adjustment=Math.Max(adjustment,Math.Abs((double)position.Y-value.Height));
                    position.Y=value.Height;
                    mesh.Vertices[i]=position;
                    mesh.Normals[i]=value.Normal;
                    mesh.Colors[i]=value.Weights;
                }
                if(changed)mesh.Publish();else mesh=null;
            }
            var data=mesh is null?original:mesh.Data with{ProductRevision=TerrainRingMeshGeometry.Data.NewRevision()};
            data=data with{GeometryFingerprint=data.ProductRevision.ToString(System.Globalization.CultureInfo.InvariantCulture)};
            data=data with{LocalWater=TerrainRingWater.Build(data,data.WaterLevel,data.BeachesEnabled,data.WaterEnabled)};
            if(gpuPages)data=data with{GpuPage=data.Products is not null?TerrainGpuGridPage.Create(data.Products,row):TerrainGpuGridPage.Create(data.Arrays,row)};
            final[patch.Key]=data;next[key]=(data,resolved.Count,adjustment);stitched+=resolved.Count;maxAdjustment=Math.Max(maxAdjustment,adjustment);
            if(cache is not null&&original.Products is not null&&resolved.Count>0)
            {
                using var diagnosticCopy=TerrainWorkCharacterization.MeasurePublication(TerrainWorkCharacterization.Phase.WitnessEdgeCopy);
                var samples=resolved.Select(pair=>new EdgeSample(pair.Key,pair.Value.Height,pair.Value.Normal,
                    pair.Value.Weights,pair.Value.MaterialUp)).ToArray();
                var exact=new ExactEntry(original,gpuPages,(data,resolved.Count,adjustment),samples);
                nextExact[patch.Key]=exact;nextExactBytes+=exact.Bytes;
                TerrainWorkCharacterization.Witness(false,samples.Length,exact.Bytes);
            }
            void Find(int index,double dx,double dz)
            {
                var axis=original.Topology.Axis.Span;double x=patch.OriginX+patch.Size*axis[index%row]/original.Topology.Denominator,z=patch.OriginZ+patch.Size*axis[index/row]/original.Topology.Denominator;
                // At a masked boundary a vertex may touch an owned segment
                // on just one side. Probe the actual open edge on both sides
                // of each knot; never stitch unused vertices across a hole.
                TerrainRingLayout.Patch? previousOwner=null;
                for(int sign=-1;sign<=1;sign+=2)
                {
                    double px=dx==0?Math.Clamp(x+sign*epsilon,patch.OriginX+epsilon,patch.OriginX+patch.Size-epsilon):x+dx;
                    double pz=dz==0?Math.Clamp(z+sign*epsilon,patch.OriginZ+epsilon,patch.OriginZ+patch.Size-epsilon):z+dz;
                    if(!patch.Hole.Empty&&!patch.Contains(px-2*dx,pz-2*dz))continue;
                    var owner=Owner(px,pz);
                    if(owner is null||owner==previousOwner||owner.Value.Key.Z<patch.Key.Z)continue;
                    previousOwner=owner;
                    if(owner.Value.Key.Z==patch.Key.Z)
                    {
                        if(originals[owner.Value.Key].Topology.Denominator>=original.Topology.Denominator)continue;
                    }
                    else if(owner.Value.Key.Z!=patch.Key.Z+1)
                        throw new InvalidOperationException($"Adjacent terrain ring boundaries must differ by exactly one five-to-one level: {patch.Key} -> {owner.Value.Key}.");
                    visits.Add((index,owner.Value));
                }
            }
        }
        if(cache is not null){cache.Entries=next;cache.SetExactEntries(nextExact,nextExactBytes);}return new Result(plan.Patches.Select(p=>final[p.Key]).ToArray(),stitched,maxAdjustment);
    }
    internal readonly record struct BoundaryKey(int Level,double X,double Z);
    internal readonly record struct BoundaryOwner(Vector3I Patch,int Index);
    private static void NormalizeBoundaries(TerrainRingLayout.Plan plan,Dictionary<Vector3I,TerrainRingMeshGeometry.Data> originals,
        Func<bool>? cancelled,Cache? cache,out int count,out double adjustment)
    {
        using var diagnosticNormalize=TerrainWorkCharacterization.MeasurePublication(TerrainWorkCharacterization.Phase.NormalizeBoundaries);
        int maximumOwners=0;
        foreach(var patch in plan.Patches)
            maximumOwners=checked(maximumOwners+4*originals[patch.Key].Topology.Axis.Length-4);
        var owners=cache?.BoundaryScratch(maximumOwners)??new Dictionary<BoundaryKey,BoundaryOwner>(maximumOwners);
        try
        {
        var views=new Dictionary<Vector3I,Working>();
        // Sorted ownership makes the choice independent of worker completion and
        // input enumeration. A shared vertex always takes one original product.
        foreach(var patch in plan.Patches.OrderBy(p=>originals[p.Key].Topology.Denominator).ThenBy(p=>p.Key.X).ThenBy(p=>p.Key.Y))
        {
            if(cancelled?.Invoke()==true)throw new OperationCanceledException();
            var data=originals[patch.Key];views.Add(patch.Key,new Working(data,false));
            foreach(int index in BoundaryIndices(data.Topology.Axis.Length))
                owners.TryAdd(WorldKey(data,index),new BoundaryOwner(patch.Key,index));
        }
        var next=new Dictionary<string,(TerrainRingMeshGeometry.Data Data,int Count,double Adjustment)>();
        var nextExact=new Dictionary<Vector3I,ExactEntry>();long nextExactBytes=0;
        var updates=new List<EdgeSample>();
        var dependencies=new HashSet<long>();
        count=0;adjustment=0;
        foreach(var patch in plan.Patches)
        {
            if(cancelled?.Invoke()==true)throw new OperationCanceledException();
            var original=originals[patch.Key];var source=views[patch.Key];
            updates.Clear();dependencies.Clear();
            double maximum=0;
            foreach(int index in BoundaryIndices(original.Topology.Axis.Length))
            {
                var owner=owners[WorldKey(original,index)];if(owner.Patch==patch.Key)continue;
                var winner=views[owner.Patch];float height=winner.Vertices[owner.Index].Y;var normal=winner.Normals[owner.Index];
                var weights=winner.Colors[owner.Index];float materialUp=winner.MaterialUp(owner.Index);
                if(source.Vertices[index].Y==height&&source.Normals[index]==normal&&source.Colors[index]==weights&&source.MaterialUp(index)==materialUp)continue;
                updates.Add(new(index,height,normal,weights,materialUp));dependencies.Add(winner.Data.ProductRevision);
                maximum=Math.Max(maximum,Math.Abs((double)source.Vertices[index].Y-height));
            }
            if(updates.Count==0)continue;
            string key=original.ProductRevision+":"+string.Join(",",dependencies.OrderBy(revision=>revision));
            if(cache is not null&&cache.Boundaries.TryGetValue(key,out var saved))
            {
                cache.BoundaryHits++;next[key]=saved;originals[patch.Key]=saved.Data;count+=saved.Count;adjustment=Math.Max(adjustment,saved.Adjustment);
                if(cache.ExactBoundaries.TryGetValue(patch.Key,out var exact)&&exact.SameSource(original,false)&&
                    ReferenceEquals(exact.Output.Data,saved.Data))
                {nextExact[patch.Key]=exact;nextExactBytes+=exact.Bytes;}
                continue;
            }
            if(cache is not null&&original.Products is not null&&
                cache.ExactBoundaries.TryGetValue(patch.Key,out var prior)&&prior.SameSource(original,false)&&
                SameSamples(prior.Samples,updates))
            {
                cache.ExactBoundaryHits++;next[key]=prior.Output;originals[patch.Key]=prior.Output.Data;
                nextExact[patch.Key]=prior;nextExactBytes+=prior.Bytes;
                count+=prior.Output.Count;adjustment=Math.Max(adjustment,prior.Output.Adjustment);continue;
            }
            var changed=new Working(original);
            foreach(var update in updates)
            {
                var position=changed.Vertices[update.Index];position.Y=update.Height;changed.Vertices[update.Index]=position;changed.Normals[update.Index]=update.Normal;changed.Colors[update.Index]=update.Weights;changed.SetMaterialUp(update.Index,update.MaterialUp);
            }
            changed.Publish();var normalized=changed.Data with{ProductRevision=TerrainRingMeshGeometry.Data.NewRevision(),GpuPage=null};
            originals[patch.Key]=normalized;next[key]=(normalized,updates.Count,maximum);count+=updates.Count;adjustment=Math.Max(adjustment,maximum);
            if(cache is not null&&original.Products is not null)
            {
                using var diagnosticCopy=TerrainWorkCharacterization.MeasurePublication(TerrainWorkCharacterization.Phase.WitnessBoundaryCopy);
                var exact=new ExactEntry(original,false,(normalized,updates.Count,maximum),updates.ToArray());
                nextExact[patch.Key]=exact;nextExactBytes+=exact.Bytes;
                TerrainWorkCharacterization.Witness(true,updates.Count,exact.Bytes);
            }
        }
        if(cache is not null){cache.Boundaries=next;cache.SetExactBoundaries(nextExact,nextExactBytes);}
        }
        finally{owners.Clear();}
    }
    private static BoundaryKey WorldKey(TerrainRingMeshGeometry.Data data,int index)
    {
        var axis=data.Topology.Axis.Span;int row=axis.Length;
        return new BoundaryKey(data.Patch.Key.Z,data.Patch.OriginX+data.Patch.Size*axis[index%row]/data.Topology.Denominator,
            data.Patch.OriginZ+data.Patch.Size*axis[index/row]/data.Topology.Denominator);
    }
    private static IEnumerable<int> BoundaryIndices(int row)
    {
        for(int i=0;i<row;i++){yield return i;yield return (row-1)*row+i;}
        for(int i=1;i<row-1;i++){yield return i*row;yield return i*row+row-1;}
    }
    private static (float Height,Vector3 Normal,Color Weights,float MaterialUp) SampleEdge(Working mesh,double worldX,double worldZ)
    {
        var patch=mesh.Data.Patch;var grid=mesh.Data.Topology;double ux=(worldX-patch.OriginX)/patch.Size*grid.Denominator,uz=(worldZ-patch.OriginZ)/patch.Size*grid.Denominator;var axis=grid.Axis.Span;int x=Segment(axis,ux),z=Segment(axis,uz),row=axis.Length;double tx=Math.Clamp((ux-axis[x])/(axis[x+1]-axis[x]),0,1),tz=Math.Clamp((uz-axis[z])/(axis[z+1]-axis[z]),0,1);
        if(tx>1e-8&&tx<1-1e-8&&tz>1e-8&&tz<1-1e-8)throw new InvalidOperationException("A ring edge must lie on a coarse grid line.");int a=z*row+x,b=a+1,c=a+row,d=c+1;double h0=mesh.Vertices[a].Y+((double)mesh.Vertices[b].Y-mesh.Vertices[a].Y)*tx,h1=mesh.Vertices[c].Y+((double)mesh.Vertices[d].Y-mesh.Vertices[c].Y)*tx;var normal=mesh.Normals[a].Lerp(mesh.Normals[b],(float)tx).Lerp(mesh.Normals[c].Lerp(mesh.Normals[d],(float)tx),(float)tz).Normalized();var weights=mesh.Colors[a].Lerp(mesh.Colors[b],(float)tx).Lerp(mesh.Colors[c].Lerp(mesh.Colors[d],(float)tx),(float)tz);float materialUp=Mathf.Lerp(Mathf.Lerp(mesh.MaterialUp(a),mesh.MaterialUp(b),(float)tx),Mathf.Lerp(mesh.MaterialUp(c),mesh.MaterialUp(d),(float)tx),(float)tz);return ((float)(h0+(h1-h0)*tz),normal,weights,materialUp);
    }
    private static int Segment(ReadOnlySpan<int> axis,double coordinate)
    {
        if(coordinate<axis[0]-1e-6||coordinate>axis[^1]+1e-6)throw new ArgumentOutOfRangeException(nameof(coordinate),"A seam sample escaped its coarse owner.");int low=0,high=axis.Length-1;while(high-low>1){int mid=(low+high)/2;if(axis[mid]<=coordinate)low=mid;else high=mid;}return Math.Min(low,axis.Length-2);
    }
}

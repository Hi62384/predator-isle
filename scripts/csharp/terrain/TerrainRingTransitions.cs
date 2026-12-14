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
        // Production uses a local-neighborhood certificate. The established
        // exhaustive path remains available as an independent numerical oracle.
        internal bool Incremental{get;init;}
        internal Dictionary<Vector3I,NormalizedEntry> Normalized=new();
        internal Dictionary<Vector3I,SeamEntry> Seams=new();
        internal long IncrementalBoundarySkips{get;set;}
        internal long IncrementalSeamSkips{get;set;}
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
        // The tables are immutable once a stitch has completed. Forks share
        // those tables, never the mutable scratch map. Import builds private
        // tables before adding a disjoint publication's proven identities.
        internal Cache Fork()=>new()
        {
            Incremental=Incremental,Entries=Entries,Boundaries=Boundaries,
            Normalized=Normalized,Seams=Seams
        };
        internal void Import(Cache other,IReadOnlySet<Vector3I> keys)
        {
            Entries=new(Entries);Boundaries=new(Boundaries);Normalized=new(Normalized);Seams=new(Seams);
            foreach(var key in keys)
            {
                if(other.Normalized.TryGetValue(key,out var n))
                {
                    Normalized[key]=n;
                    if(n.LegacyKey is {} legacy)Boundaries[legacy]=(n.Data,n.Count,n.Adjustment);
                }
                if(other.Seams.TryGetValue(key,out var s))
                {
                    Seams[key]=s;Entries[s.LegacyKey]=(s.Data,s.Count,s.Adjustment);
                }
            }
        }
        internal void Adopt(Cache completed)
        {
            Entries=completed.Entries;Boundaries=completed.Boundaries;
            Normalized=completed.Normalized;Seams=completed.Seams;
            Hits+=completed.Hits;Misses+=completed.Misses;BoundaryHits+=completed.BoundaryHits;
            IncrementalBoundarySkips+=completed.IncrementalBoundarySkips;
            IncrementalSeamSkips+=completed.IncrementalSeamSkips;
        }
        public void Clear(){Entries=new();Boundaries=new();Normalized=new();Seams=new();boundaryOwners=new();boundaryCapacity=0;}
    }
    internal readonly record struct RawNeighborhood(long A,long B,long C,long D,long E,long F,long G,long H,long I);
    internal sealed record NormalizedEntry(RawNeighborhood Signature,TerrainRingMeshGeometry.Data Data,
        int Count,double Adjustment,string? LegacyKey);
    internal sealed record SeamEntry(string Signature,string LegacyKey,TerrainRingMeshGeometry.Data Data,
        int Count,double Adjustment);
    private static RawNeighborhood Neighborhood(Vector3I key,Dictionary<Vector3I,TerrainRingMeshGeometry.Data> raw)
    {
        long At(int x,int z)=>raw.TryGetValue(key+new Vector3I(x,z,0),out var data)?data.ProductRevision:0;
        return new(At(-1,-1),At(0,-1),At(1,-1),At(-1,0),At(0,0),At(1,0),At(-1,1),At(0,1),At(1,1));
    }
    private sealed class Working
    {
        public TerrainRingMeshGeometry.Data Data;
        public readonly Vector3[] Vertices,Normals;
        public readonly Color[] Colors;
        public readonly Vector2[] Uv,Surface;
        private readonly float[] Control0;
        public Working(TerrainRingMeshGeometry.Data data,bool mutable=true)
        {
            if(data.Products is TerrainVertexProducts products){Vertices=mutable?(Vector3[])products.Vertices.Clone():products.Vertices;Normals=mutable?(Vector3[])products.Normals.Clone():products.Normals;Colors=mutable?(Color[])products.Colors.Clone():products.Colors;Uv=mutable?(Vector2[])products.Uv.Clone():products.Uv;Surface=mutable?(Vector2[])products.Surface.Clone():products.Surface;Control0=products.C0;Data=mutable?data with{Products=products with{Vertices=Vertices,Normals=Normals,Colors=Colors,Uv=Uv,Surface=Surface},Arrays=null!}:data;}
            else{Data=mutable?data with{Arrays=data.Arrays.Duplicate()}:data;Vertices=data.Arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();Normals=data.Arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();Colors=data.Arrays[(int)Mesh.ArrayType.Color].AsColorArray();if(Colors.Length!=Vertices.Length)Colors=new Color[Vertices.Length];Surface=data.Arrays[(int)Mesh.ArrayType.TexUV2].VariantType==Variant.Type.Nil?Array.Empty<Vector2>():data.Arrays[(int)Mesh.ArrayType.TexUV2].AsVector2Array();using var uv=data.Arrays[(int)Mesh.ArrayType.TexUV];Uv=uv.VariantType==Variant.Type.Nil?Array.Empty<Vector2>():uv.AsVector2Array();using var control=data.Arrays[(int)Mesh.ArrayType.Custom0];Control0=control.VariantType==Variant.Type.Nil?Array.Empty<float>():control.AsFloat32Array();}
        }
        public float MaterialUp(int index)=>Surface.Length==Vertices.Length&&Surface[index].Y<0?TerrainMaterialShape.Decode(Surface[index].Y).NormalY:Normals[index].Y;
        public bool SetMaterialUp(int index,float up)
        {
            if(Surface.Length!=Vertices.Length||Surface[index].Y>=0)return false;
            float next=TerrainMaterialShape.Encode(TerrainMaterialShape.Decode(Surface[index].Y).Drainage,up);
            if(next==Surface[index].Y)return false;
            Surface[index]=new Vector2(Surface[index].X,next);return true;
        }
        // UV.y is curvature except for badlands, which keep the same logical
        // value in the high byte. Decode before edge interpolation and retain
        // the target water elevation and lower two badlands control bytes.
        private bool PackedCurvature(int index)=>Control0.Length==Vertices.Length*4&&Control0[index*4+3]<0;
        public bool HasMaterialCurvature=>Uv.Length==Vertices.Length;
        public float MaterialCurvature(int index)
        {
            float value=Uv[index].Y;
            return PackedCurvature(index)?(((int)value>>16)-127)/254f:value;
        }
        private float CurvatureValue(int index,float value)
        {
            if(!PackedCurvature(index))return value;
            int quantized=(int)Math.Round(Math.Clamp((double)value,-.5,.5)*254,MidpointRounding.AwayFromZero)+127;
            return (((int)Uv[index].Y)&65535)+(quantized<<16);
        }
        public bool MaterialCurvatureMatches(int index,float? value)=>
            !value.HasValue||Uv.Length!=Vertices.Length||Uv[index].Y==CurvatureValue(index,value.Value);
        public bool SetMaterialCurvature(int index,float? value)
        {
            if(!value.HasValue||Uv.Length!=Vertices.Length)return false;
            float next=CurvatureValue(index,value.Value);
            if(Uv[index].Y==next)return false;
            Uv[index]=new Vector2(Uv[index].X,next);
            return true;
        }
        public void Publish(){if(Data.Products is not null)return;Data.Arrays[(int)Mesh.ArrayType.Vertex]=Vertices;Data.Arrays[(int)Mesh.ArrayType.Normal]=Normals;Data.Arrays[(int)Mesh.ArrayType.Color]=Colors;if(Uv.Length>0)Data.Arrays[(int)Mesh.ArrayType.TexUV]=Uv;if(Surface.Length>0)Data.Arrays[(int)Mesh.ArrayType.TexUV2]=Surface;}
    }
    public static Result Stitch(TerrainRingLayout.Plan plan,IEnumerable<TerrainRingMeshGeometry.Data> source,Func<bool>? cancelled=null,Cache? cache=null,bool gpuPages=false)
    {
        var originals=source.ToDictionary(m=>m.Patch.Key);var final=new Dictionary<Vector3I,TerrainRingMeshGeometry.Data>();var meshes=new Dictionary<Vector3I,Working>();var next=new Dictionary<string,(TerrainRingMeshGeometry.Data Data,int Count,double Adjustment)>();
        foreach(var patch in plan.Patches)if(!originals.TryGetValue(patch.Key,out var value)||value.Patch!=patch)throw new InvalidOperationException("A complete, matching ring cut is required before stitching.");
        // Adjacent workers can use a GPU batch or its CPU fallback independently.
        // Reconcile their shared raw endpoints before coarser-edge interpolation;
        // otherwise a fine corner can see two valid but millimetres-apart owners.
        // A same-level shared boundary can only see the eight adjacent
        // world-aligned tiles. Mixed physical sizes fall back to the exhaustive
        // algorithm rather than making an invalid locality assumption.
        bool incremental=cache?.Incremental==true&&plan.Patches.GroupBy(p=>p.Key.Z)
            .All(group=>group.All(p=>p.Size==group.First().Size));
        NormalizeBoundaries(plan,originals,cancelled,cache,out int stitched,out double maxAdjustment,incremental);
        var nextSeams=incremental?new Dictionary<Vector3I,SeamEntry>(plan.Patches.Length):null;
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
        var resolved=new Dictionary<int,(float Height,Vector3 Normal,Color Weights,float MaterialUp,float? MaterialCurvature)>();
        // Coarser rings are finalized first, so a corner shared by three levels has one height.
        foreach(var patch in plan.Patches.OrderByDescending(p=>p.Key.Z).ThenBy(p=>originals[p.Key].Topology.Denominator))
        {
            if(cancelled?.Invoke()==true)throw new OperationCanceledException();
            var original=originals[patch.Key];int row=original.Topology.Axis.Length;
            string? localSignature=null;
            if(incremental)
            {
                // Only a finalized coarser owner (or lower-density peer) can
                // supply an interpolated edge. Enumerate the small envelope
                // neighborhood using the same world-grid ownership index.
                // Include the raw normalized identity and all possibly sampled
                // final neighbor identities, even if this particular edge does
                // not touch their owned cells. Extra invalidation is safe.
                var signature=new System.Text.StringBuilder(128);
                signature.Append(original.ProductRevision).Append(':').Append(gpuPages).Append(':')
                    .Append(BitConverter.DoubleToInt64Bits(plan.BaseSize));
                foreach(var level in byLevel)
                {
                    if(level.Level<patch.Key.Z)continue;
                    int minX=(int)Math.Floor((patch.OriginX-epsilon)/level.Size),
                        maxX=(int)Math.Floor((patch.OriginX+patch.Size+epsilon)/level.Size),
                        minZ=(int)Math.Floor((patch.OriginZ-epsilon)/level.Size),
                        maxZ=(int)Math.Floor((patch.OriginZ+patch.Size+epsilon)/level.Size);
                    for(int z=minZ;z<=maxZ;z++)for(int x=minX;x<=maxX;x++)
                    {
                        var candidate=new Vector3I(x,z,level.Level);
                        if(candidate==patch.Key||!level.Tiles.ContainsKey(candidate))continue;
                        if(level.Level==patch.Key.Z&&originals[candidate].Topology.Denominator>=original.Topology.Denominator)continue;
                        signature.Append(':').Append(final[candidate].ProductRevision);
                    }
                }
                localSignature=signature.ToString();
                if(cache!.Seams.TryGetValue(patch.Key,out var previous)&&previous.Signature==localSignature)
                {
                    cache.Hits++;cache.IncrementalSeamSkips++;
                    next[previous.LegacyKey]=(previous.Data,previous.Count,previous.Adjustment);
                    nextSeams![patch.Key]=previous;
                    final[patch.Key]=previous.Data;stitched+=previous.Count;
                    maxAdjustment=Math.Max(maxAdjustment,previous.Adjustment);continue;
                }
            }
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
                cache.Hits++;next[key]=saved;final[patch.Key]=saved.Data;stitched+=saved.Count;
                maxAdjustment=Math.Max(maxAdjustment,saved.Adjustment);
                if(incremental)nextSeams![patch.Key]=new(localSignature!,key,saved.Data,saved.Count,saved.Adjustment);
                continue;
            }
            if(cache is not null)cache.Misses++;
            Working? mesh=null;double adjustment=0;
            if(visits.Count>0)
            {
                mesh=new Working(original);
                foreach(var visit in visits)
                {
                    var vertex=mesh.Vertices[visit.Index];var owner=visit.Owner;
                    if(!meshes.TryGetValue(owner.Key,out var coarse))meshes[owner.Key]=coarse=new Working(final[owner.Key],false);
                    var value=SampleEdge(coarse,patch.OriginX+vertex.X,patch.OriginZ+vertex.Z);
                    if(resolved.TryGetValue(visit.Index,out var prior)&&Math.Abs((double)prior.Height-value.Height)>1e-4)throw new InvalidOperationException("Coarse ring corner heights disagree; the cut must remain hidden.");resolved.TryAdd(visit.Index,value);
                }
                bool changed=false;
                foreach(var (i,value) in resolved)
                {
                    var position=mesh.Vertices[i];
                    bool materialChanged=mesh.SetMaterialUp(i,value.MaterialUp);
                    bool curvatureChanged=mesh.SetMaterialCurvature(i,value.MaterialCurvature);
                    if(position.Y==value.Height&&mesh.Normals[i]==value.Normal&&mesh.Colors[i]==value.Weights&&!materialChanged&&!curvatureChanged)continue;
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
            final[patch.Key]=data;next[key]=(data,resolved.Count,adjustment);
            if(incremental)nextSeams![patch.Key]=new(localSignature!,key,data,resolved.Count,adjustment);
            stitched+=resolved.Count;maxAdjustment=Math.Max(maxAdjustment,adjustment);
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
        if(cache is not null)
        {
            cache.Entries=next;
            if(incremental)cache.Seams=nextSeams!;else cache.Seams=new();
        }
        return new Result(plan.Patches.Select(p=>final[p.Key]).ToArray(),stitched,maxAdjustment);
    }
    internal readonly record struct BoundaryKey(int Level,double X,double Z);
    internal readonly record struct BoundaryOwner(Vector3I Patch,int Index);
    private static void NormalizeBoundaries(TerrainRingLayout.Plan plan,Dictionary<Vector3I,TerrainRingMeshGeometry.Data> originals,
        Func<bool>? cancelled,Cache? cache,out int count,out double adjustment,bool incremental)
    {
        Dictionary<Vector3I,RawNeighborhood>? signatures=null;
        Dictionary<Vector3I,NormalizedEntry>? nextNormalized=null;
        HashSet<Vector3I>? participants=null;
        if(incremental)
        {
            signatures=new(plan.Patches.Length);nextNormalized=new(plan.Patches.Length);
            participants=new();
            foreach(var patch in plan.Patches)
            {
                if(cancelled?.Invoke()==true)throw new OperationCanceledException();
                var key=patch.Key;var signature=Neighborhood(key,originals);
                signatures.Add(key,signature);
                if(cache!.Normalized.TryGetValue(key,out var previous)&&previous.Signature==signature)
                    nextNormalized.Add(key,previous);
                else
                    for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)
                    {
                        var neighbor=key+new Vector3I(x,z,0);
                        if(originals.ContainsKey(neighbor))participants.Add(neighbor);
                    }
            }
        }
        int maximumOwners=0;
        foreach(var patch in plan.Patches)
            if(participants is null||participants.Contains(patch.Key))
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
            if(participants is not null&&!participants.Contains(patch.Key))continue;
            var data=originals[patch.Key];views.Add(patch.Key,new Working(data,false));
            foreach(int index in BoundaryIndices(data.Topology.Axis.Length))
                owners.TryAdd(WorldKey(data,index),new BoundaryOwner(patch.Key,index));
        }
        var next=new Dictionary<string,(TerrainRingMeshGeometry.Data Data,int Count,double Adjustment)>();
        var updates=new List<(int Index,float Height,Vector3 Normal,Color Weights,float MaterialUp,float? MaterialCurvature)>();
        var dependencies=new HashSet<long>();
        count=0;adjustment=0;
        foreach(var patch in plan.Patches)
        {
            if(cancelled?.Invoke()==true)throw new OperationCanceledException();
            var original=originals[patch.Key];
            if(nextNormalized is not null&&nextNormalized.TryGetValue(patch.Key,out var retained))
            {
                cache!.IncrementalBoundarySkips++;
                if(retained.LegacyKey is {} legacy)
                {
                    next[legacy]=(retained.Data,retained.Count,retained.Adjustment);
                    cache.BoundaryHits++;
                }
                originals[patch.Key]=retained.Data;count+=retained.Count;
                adjustment=Math.Max(adjustment,retained.Adjustment);continue;
            }
            var source=views[patch.Key];
            updates.Clear();dependencies.Clear();
            double maximum=0;
            foreach(int index in BoundaryIndices(original.Topology.Axis.Length))
            {
                var owner=owners[WorldKey(original,index)];if(owner.Patch==patch.Key)continue;
                var winner=views[owner.Patch];float height=winner.Vertices[owner.Index].Y;var normal=winner.Normals[owner.Index];
                var weights=winner.Colors[owner.Index];float materialUp=winner.MaterialUp(owner.Index);float? curvature=winner.HasMaterialCurvature?winner.MaterialCurvature(owner.Index):null;
                if(source.Vertices[index].Y==height&&source.Normals[index]==normal&&source.Colors[index]==weights&&source.MaterialUp(index)==materialUp&&source.MaterialCurvatureMatches(index,curvature))continue;
                updates.Add((index,height,normal,weights,materialUp,curvature));dependencies.Add(winner.Data.ProductRevision);
                maximum=Math.Max(maximum,Math.Abs((double)source.Vertices[index].Y-height));
            }
            if(updates.Count==0)
            {
                if(incremental)nextNormalized![patch.Key]=new(signatures![patch.Key],original,0,0,null);
                continue;
            }
            string key=original.ProductRevision+":"+string.Join(",",dependencies.OrderBy(revision=>revision));
            if(cache is not null&&cache.Boundaries.TryGetValue(key,out var saved))
            {
                cache.BoundaryHits++;next[key]=saved;originals[patch.Key]=saved.Data;count+=saved.Count;
                adjustment=Math.Max(adjustment,saved.Adjustment);
                if(incremental)nextNormalized![patch.Key]=new(signatures![patch.Key],saved.Data,saved.Count,saved.Adjustment,key);
                continue;
            }
            var changed=new Working(original);
            foreach(var update in updates)
            {
                var position=changed.Vertices[update.Index];position.Y=update.Height;changed.Vertices[update.Index]=position;changed.Normals[update.Index]=update.Normal;changed.Colors[update.Index]=update.Weights;changed.SetMaterialUp(update.Index,update.MaterialUp);changed.SetMaterialCurvature(update.Index,update.MaterialCurvature);
            }
            changed.Publish();var normalized=changed.Data with{ProductRevision=TerrainRingMeshGeometry.Data.NewRevision(),GpuPage=null};
            originals[patch.Key]=normalized;next[key]=(normalized,updates.Count,maximum);
            if(incremental)nextNormalized![patch.Key]=new(signatures![patch.Key],normalized,updates.Count,maximum,key);
            count+=updates.Count;adjustment=Math.Max(adjustment,maximum);
        }
        if(cache is not null)
        {
            cache.Boundaries=next;
            if(incremental)cache.Normalized=nextNormalized!;else cache.Normalized=new();
        }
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
    private static (float Height,Vector3 Normal,Color Weights,float MaterialUp,float? MaterialCurvature) SampleEdge(Working mesh,double worldX,double worldZ)
    {
        var patch=mesh.Data.Patch;var grid=mesh.Data.Topology;double ux=(worldX-patch.OriginX)/patch.Size*grid.Denominator,uz=(worldZ-patch.OriginZ)/patch.Size*grid.Denominator;var axis=grid.Axis.Span;int x=Segment(axis,ux),z=Segment(axis,uz),row=axis.Length;double tx=Math.Clamp((ux-axis[x])/(axis[x+1]-axis[x]),0,1),tz=Math.Clamp((uz-axis[z])/(axis[z+1]-axis[z]),0,1);
        if(tx>1e-8&&tx<1-1e-8&&tz>1e-8&&tz<1-1e-8)throw new InvalidOperationException("A ring edge must lie on a coarse grid line.");int a=z*row+x,b=a+1,c=a+row,d=c+1;double h0=mesh.Vertices[a].Y+((double)mesh.Vertices[b].Y-mesh.Vertices[a].Y)*tx,h1=mesh.Vertices[c].Y+((double)mesh.Vertices[d].Y-mesh.Vertices[c].Y)*tx;var normal=mesh.Normals[a].Lerp(mesh.Normals[b],(float)tx).Lerp(mesh.Normals[c].Lerp(mesh.Normals[d],(float)tx),(float)tz).Normalized();var weights=mesh.Colors[a].Lerp(mesh.Colors[b],(float)tx).Lerp(mesh.Colors[c].Lerp(mesh.Colors[d],(float)tx),(float)tz);float materialUp=Mathf.Lerp(Mathf.Lerp(mesh.MaterialUp(a),mesh.MaterialUp(b),(float)tx),Mathf.Lerp(mesh.MaterialUp(c),mesh.MaterialUp(d),(float)tx),(float)tz);float? curvature=null;
        if(mesh.HasMaterialCurvature)
            curvature=Mathf.Lerp(Mathf.Lerp(mesh.MaterialCurvature(a),mesh.MaterialCurvature(b),(float)tx),
                Mathf.Lerp(mesh.MaterialCurvature(c),mesh.MaterialCurvature(d),(float)tx),(float)tz);
        return ((float)(h0+(h1-h0)*tz),normal,weights,materialUp,curvature);
    }
    private static int Segment(ReadOnlySpan<int> axis,double coordinate)
    {
        if(coordinate<axis[0]-1e-6||coordinate>axis[^1]+1e-6)throw new ArgumentOutOfRangeException(nameof(coordinate),"A seam sample escaped its coarse owner.");int low=0,high=axis.Length-1;while(high-low>1){int mid=(low+high)/2;if(axis[mid]<=coordinate)low=mid;else high=mid;}return Math.Min(low,axis.Length-2);
    }
}

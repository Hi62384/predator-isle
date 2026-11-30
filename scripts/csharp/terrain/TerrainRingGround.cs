using Godot;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using A=Godot.Collections.Array;

namespace PredatorIsle.Terrain;

/// <summary>
/// Exact one-metre physical support follows the retained fine-ring anchor.
/// Other second-ring cells retain continuous, canonical-sampled collision,
/// but use four-metre interiors. All cell edges have one-metre samples:
/// adjacent cells can change detail independently without physical cracks.
/// The standalone/authority grid remains entirely one metre.
/// </summary>
internal static class TerrainRingGround
{
    internal const int SafetyHalo=2;
    internal const int FarStep=4;
    internal static TerrainRingLayout.Plan Apply(TerrainRingLayout.Plan plan,IReadOnlyCollection<Rect2> caveDetail)
    {
        if(plan.Residency is not {} state)return plan;
        var support=state.Fine with{Radius=state.Fine.Radius+SafetyHalo};
        var patches=plan.Patches.Select(patch=>
        {
            if(patch.Key.Z!=1)return patch;
            uint exact=0;double span=patch.Size/TerrainRingLayout.Nesting;
            for(int z=0;z<5;z++)for(int x=0;x<5;x++)
            {
                var cell=new TerrainRingResidency.Cell(patch.Key.X*5+x,patch.Key.Y*5+z);
                var bounds=new Rect2(new Vector2((float)(cell.X*span),(float)(cell.Z*span)),Vector2.One*(float)span);
                if(support.Contains(cell)||caveDetail.Any(region=>region.Grow((float)span).Intersects(bounds)))
                    exact|=1u<<(z*5+x);
            }
            return patch with{LocalGround=true,ExactGroundCells=exact&~patch.Hole.CoveredBits};
        }).ToArray();
        return plan with{Patches=patches};
    }

    internal static bool ExactAt(TerrainRingLayout.Patch patch,int x,int z)=>!patch.LocalGround||
        (patch.ExactGroundCells&(1u<<(z*5+x)))!=0;

    internal sealed record CellTopology(Vector2I[] Points,int[] Indices);
    private static readonly ConcurrentDictionary<(int Span,bool Exact),CellTopology> topologies=new();
    internal static CellTopology Topology(int span,bool exact)=>topologies.GetOrAdd((span,exact),key=>Create(key.Span,key.Exact));
    private static CellTopology Create(int span,bool exact)
    {
        if(span<1||span>64)throw new ArgumentOutOfRangeException(nameof(span));
        int step=exact||span%FarStep!=0?1:FarStep;
        var vertices=new List<Vector2I>();
        var lookup=new Dictionary<Vector2I,int>();
        var indices=new List<int>();
        int Add(Vector2I p)
        {
            if(lookup.TryGetValue(p,out int index))return index;
            index=vertices.Count;vertices.Add(p);lookup.Add(p,index);return index;
        }
        void Triangle(Vector2I a,Vector2I b,Vector2I c)
        {indices.Add(Add(a));indices.Add(Add(b));indices.Add(Add(c));}
        // Preserve the exact original row-major lattice for the high detail case.
        if(step==1)
        {
            for(int z=0;z<=span;z++)for(int x=0;x<=span;x++)Add(new Vector2I(x,z));
        }
        for(int z=0;z<span;z+=step)for(int x=0;x<span;x+=step)
        {
            var a=new Vector2I(x,z);var b=a+new Vector2I(step,0);
            var c=a+new Vector2I(0,step);var d=a+new Vector2I(step,step);
            Emit(a,b,c,a+Vector2I.One);
            Emit(b,d,c,d-Vector2I.One);
        }
        return new(vertices.ToArray(),indices.ToArray());

        void Emit(Vector2I a,Vector2I b,Vector2I c,Vector2I interior)
        {
            if(step==1){Triangle(a,b,c);return;}
            var polygon=new List<Vector2I>(step*3);
            Edge(a,b);Edge(b,c);Edge(c,a);
            if(polygon.Count==3){Triangle(a,b,c);return;}
            // A convex triangle with extra boundary knots can be triangulated
            // around an interior canonical sample. No zero-area triangles or
            // T-junctions along shared cell edges are emitted.
            for(int i=0;i<polygon.Count;i++)Triangle(polygon[i],polygon[(i+1)%polygon.Count],interior);
            void Edge(Vector2I from,Vector2I to)
            {
                polygon.Add(from);
                bool border=from.X==to.X&&(from.X==0||from.X==span)||
                    from.Y==to.Y&&(from.Y==0||from.Y==span);
                if(!border)return;
                var direction=new Vector2I(Math.Sign(to.X-from.X),Math.Sign(to.Y-from.Y));
                for(int n=1;n<step;n++)polygon.Add(from+direction*n);
            }
        }
    }

    // Samples are immutable and scoped to a stream source revision. A return
    // to a previously covered child does not need a new field evaluation.
    internal sealed class Cache
    {
        private sealed record Entry(float[] Heights,LinkedListNode<(Vector2I,int,bool)> Order);
        private readonly object gate=new();
        private readonly Dictionary<(Vector2I,int,bool),Entry> data=new();
        private readonly LinkedList<(Vector2I,int,bool)> lru=new();
        private long bytes,hits,misses;
        internal const long BudgetBytes=8L*1024*1024;
        internal long Hits{get{lock(gate)return hits;}}
        internal long Misses{get{lock(gate)return misses;}}
        internal long Bytes{get{lock(gate)return bytes;}}
        private static long Size(float[] v)=>v.LongLength*sizeof(float)+160;
        internal float[] Get(Vector2I cell,int span,bool exact,Func<double,double,float> sample,Func<bool>? cancelled)
        {
            var key=(cell,span,exact);var counterpart=(cell,span,!exact);
            float[]? known=null;
            lock(gate)
            {
                if(data.TryGetValue(key,out var prior)){Touch(prior);hits++;return prior.Heights;}
                if(data.TryGetValue(counterpart,out var alternative)){Touch(alternative);known=alternative.Heights;}
                misses++;
            }
            var topology=Topology(span,exact);var heights=new float[topology.Points.Length];
            Dictionary<Vector2I,float>? sparse=null;
            if(exact&&known is not null)
            {
                sparse=new();var other=Topology(span,false);
                for(int i=0;i<other.Points.Length;i++)sparse[other.Points[i]]=known[i];
            }
            for(int i=0;i<topology.Points.Length;i++)
            {
                if((i&127)==0&&cancelled?.Invoke()==true)throw new OperationCanceledException();
                var pt=topology.Points[i];
                if(known is not null&&!exact)heights[i]=known[pt.Y*(span+1)+pt.X];
                else if(sparse is not null&&sparse.TryGetValue(pt,out float value))heights[i]=value;
                else heights[i]=sample((double)cell.X*span+pt.X,(double)cell.Y*span+pt.Y);
            }
            lock(gate)
            {
                if(data.TryGetValue(key,out var prior)){Touch(prior);return prior.Heights;}
                long size=Size(heights);
                while(bytes+size>BudgetBytes&&lru.First is {} oldest)
                {lru.RemoveFirst();if(data.Remove(oldest.Value,out var removed))bytes-=Size(removed.Heights);}
                if(size<=BudgetBytes){data.Add(key,new(heights,lru.AddLast(key)));bytes+=size;}
            }
            return heights;
        }
        private void Touch(Entry entry){lru.Remove(entry.Order);lru.AddLast(entry.Order);}
    }

    internal static A Build(TerrainRingLayout.Patch patch,Cache cache,Func<double,double,float> sample,Func<bool>? cancelled)
    {
        if(!patch.LocalGround||patch.Key.Z!=1)throw new ArgumentException("Expected a local second-ring collision patch.");
        int span=checked((int)(patch.Size/5));
        if(span<1||span*5!=patch.Size)throw new ArgumentException("Collision child span must be an integer.");
        if(cancelled?.Invoke()==true)throw new OperationCanceledException();
        var coarse=Topology(span,false);var exactTopology=Topology(span,true);
        uint owned=TerrainRingResidency.AllCells&~patch.Hole.CoveredBits;
        int exactCount=System.Numerics.BitOperations.PopCount(owned&patch.ExactGroundCells);
        int coarseCount=System.Numerics.BitOperations.PopCount(owned)-exactCount;
        // The immutable topology already gives the exact output lengths.
        // Growing both lists and copying them again allocated several times
        // the final triangle data on every moving-ring ownership remask.
        var vertices=new Vector3[checked(exactCount*exactTopology.Points.Length+coarseCount*coarse.Points.Length)];
        var indices=new int[checked(exactCount*exactTopology.Indices.Length+coarseCount*coarse.Indices.Length)];
        int vertexIndex=0,indexIndex=0;
        for(int z=0;z<5;z++)for(int x=0;x<5;x++)
        {
            if(patch.Hole.Covers(x,z))continue;
            if(cancelled?.Invoke()==true)throw new OperationCanceledException();
            bool exact=ExactAt(patch,x,z);
            var cell=new Vector2I(checked(patch.Key.X*5+x),checked(patch.Key.Y*5+z));
            var heights=cache.Get(cell,span,exact,sample,cancelled);
            var topology=exact?exactTopology:coarse;int offset=vertexIndex;
            for(int i=0;i<heights.Length;i++)
            {var pt=topology.Points[i];vertices[vertexIndex++]=new Vector3(x*span+pt.X,heights[i],z*span+pt.Y);}
            foreach(int index in topology.Indices)indices[indexIndex++]=offset+index;
        }
        var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=vertices;arrays[(int)Mesh.ArrayType.Index]=indices;return arrays;
    }

    internal static void Visit(TerrainRingLayout.Patch patch,Action<double,double> visit,Func<bool>? cancelled)
    {
        int span=checked((int)(patch.Size/5));
        for(int z=0;z<5;z++)for(int x=0;x<5;x++)
        {
            if(patch.Hole.Covers(x,z))continue;
            if(cancelled?.Invoke()==true)throw new OperationCanceledException();
            foreach(var point in Topology(span,ExactAt(patch,x,z)).Points)
                visit(patch.OriginX+x*span+point.X,patch.OriginZ+z*span+point.Y);
        }
    }
}

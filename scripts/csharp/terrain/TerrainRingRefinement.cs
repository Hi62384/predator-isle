using Godot;
using System;
using System.Collections.Generic;
using System.Linq;


namespace PredatorIsle.Terrain;

/// <summary>Local five-to-one refinement changes only covered child cells.
/// Cave detail is independent of the persistent movement anchors.</summary>
public static class TerrainRingRefinement
{
    private const int N=TerrainRingLayout.Nesting;
    private readonly record struct Rect(double X,double Z,double Size)
    {
        public bool Intersects(Rect2 other)=>X<other.End.X&&X+Size>other.Position.X&&Z<other.End.Y&&Z+Size>other.Position.Y;
        public bool Adjacent(Rect other)=>((X+Size==other.X||other.X+other.Size==X)&&Math.Max(Z,other.Z)<Math.Min(Z+Size,other.Z+other.Size))||
            ((Z+Size==other.Z||other.Z+other.Size==Z)&&Math.Max(X,other.X)<Math.Min(X+Size,other.X+other.Size));
    }
    private static Rect Envelope(TerrainRingLayout.Patch p)=>new(p.OriginX,p.OriginZ,p.Size);
    private static Rect Child(TerrainRingLayout.Patch p,int x,int z)
    {
        double size=p.Size/N;
        return new Rect(p.OriginX+x*size,p.OriginZ+z*size,size);
    }
    private static Rect[] Owned(TerrainRingLayout.Patch patch)
    {
        if(patch.Hole.Empty)return new[]{Envelope(patch)};
        var result=new List<Rect>(25);
        for(int z=0;z<N;z++)for(int x=0;x<N;x++)
            if(!patch.Hole.Covers(x,z))result.Add(Child(patch,x,z));
        return result.ToArray();
    }

    public static TerrainRingLayout.Plan Apply(TerrainRingLayout.Plan plan,IReadOnlyCollection<Rect2> detailRegions,int maximumPatches=4096)
    {
        if(maximumPatches<plan.Patches.Length)throw new ArgumentOutOfRangeException(nameof(maximumPatches));
        foreach(var region in detailRegions)if(!region.Position.IsFinite()||!region.Size.IsFinite()||region.Size.X<=0||region.Size.Y<=0)
            throw new ArgumentException("Refinement regions must have finite, positive extents.");
        if(detailRegions.Count==0)return plan;
        var patches=plan.Patches.ToDictionary(p=>p.Key);
        // Refine only children actually intersecting the requested geometry,
        // retaining the remaining visible coarse mesh and immutable lattice.
        for(int level=plan.OuterRings;level>0;level--)
        {
            var candidates=patches.Values.Where(p=>p.Key.Z==level&&detailRegions.Any(r=>Envelope(p).Intersects(r))).ToArray();
            foreach(var parent in candidates)
            {
                uint bits=0;
                for(int z=0;z<N;z++)for(int x=0;x<N;x++)
                    if(!parent.Hole.Covers(x,z)&&detailRegions.Any(r=>Child(parent,x,z).Intersects(r)))
                        bits|=1u<<(z*N+x);
                if(bits!=0)Split(patches,parent,bits,maximumPatches);
            }
        }

        // Balance only the coarse child cells touching a visible finer edge.
        // A single cave mouth must not subdivide an entire 4 km parent.
        while(true)
        {
            var current=patches.Values.OrderBy(p=>p.Key.Z).ToArray();
            var rectangles=current.ToDictionary(p=>p.Key,Owned);
            var split=new Dictionary<Vector3I,uint>();
            for(int i=0;i<current.Length;i++)for(int j=i+1;j<current.Length;j++)
            {
                var fine=current[i];var coarse=current[j];
                if(coarse.Key.Z-fine.Key.Z<=1)continue;
                if(fine.OriginX>coarse.OriginX+coarse.Size||fine.OriginX+fine.Size<coarse.OriginX||
                    fine.OriginZ>coarse.OriginZ+coarse.Size||fine.OriginZ+fine.Size<coarse.OriginZ)continue;
                uint bits=split.GetValueOrDefault(coarse.Key);
                for(int z=0;z<N;z++)for(int x=0;x<N;x++)
                {
                    uint bit=1u<<(z*N+x);
                    if((bits&bit)!=0||coarse.Hole.Covers(x,z))continue;
                    var child=Child(coarse,x,z);
                    if(rectangles[fine.Key].Any(r=>r.Adjacent(child)))bits|=bit;
                }
                if(bits!=0)split[coarse.Key]=bits;
            }
            if(split.Count==0)break;
            foreach(var pair in split)Split(patches,patches[pair.Key],pair.Value,maximumPatches);
        }
        return plan with{Patches=patches.Values.OrderBy(p=>p.Key.Z).ThenBy(p=>p.Key.Y).ThenBy(p=>p.Key.X).ToArray()};
    }
    private static void Split(Dictionary<Vector3I,TerrainRingLayout.Patch> patches,TerrainRingLayout.Patch parent,uint bits,int maximumPatches)
    {
        bits&=TerrainRingResidency.AllCells&~parent.Hole.CoveredBits;
        if(bits==0)return;
        uint covered=parent.Hole.CoveredBits|bits;
        bool full=covered==TerrainRingResidency.AllCells;
        if(patches.Count+System.Numerics.BitOperations.PopCount(bits)-(full?1:0)>maximumPatches)
            throw new InvalidOperationException("Local terrain detail exceeds the patch budget; retain the existing committed cut.");
        var children=TerrainRingLayout.Children(parent.Key);
        for(int i=0;i<children.Length;i++)if((bits&(1u<<i))!=0)
        {
            var child=new TerrainRingLayout.Patch(children[i],parent.Size/N,TerrainRingLayout.Mask.None);
            if(!patches.TryAdd(child.Key,child))throw new InvalidOperationException("Local terrain refinement overlapped existing ownership.");
        }
        if(full)patches.Remove(parent.Key);
        else patches[parent.Key]=parent with{Hole=TerrainRingLayout.Mask.FromVisible(TerrainRingResidency.AllCells&~covered)};
    }
}

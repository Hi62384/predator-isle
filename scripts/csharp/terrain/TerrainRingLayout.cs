using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PredatorIsle.Terrain;

/// <summary>World-aligned five-to-one rings. Each retained footprint has its own anchor.</summary>
public sealed class TerrainRingLayout
{
    internal const int Nesting = TerrainRingResidency.ChildAxis;
    public readonly record struct Mask
    {
        public uint CoveredBits { get; }
        private Mask(uint bits) { CoveredBits=bits & TerrainRingResidency.AllCells; }
        public Mask(int minX,int minZ,int maxX,int maxZ)
        {
            if(minX<0||minZ<0||maxX>Nesting||maxZ>Nesting)
                throw new ArgumentOutOfRangeException(nameof(minX));
            uint bits=0;
            for(int z=minZ;z<maxZ;z++)for(int x=minX;x<maxX;x++)
                bits |= 1u << (z*Nesting+x);
            CoveredBits=bits;
        }
        public bool Empty=>CoveredBits==0;
        public bool Full=>CoveredBits==TerrainRingResidency.AllCells;
        public static Mask None=>default;
        public bool Covers(int x,int z)=>(CoveredBits & (1u << (z*Nesting+x)))!=0;
        internal static Mask FromVisible(uint visible)=>new(TerrainRingResidency.AllCells & ~visible);
    }
    public readonly record struct Patch(Vector3I Key,double Size,Mask Hole)
    {
        // Far quality changes only with the independent 4 km loading window.
        public int DetailDivisor{get;init;}=1;
        internal bool LocalGround{get;init;}
        internal uint ExactGroundCells{get;init;}=TerrainRingResidency.AllCells;
        public int VisualResolution(int resolution)
        {
            int nominal=Math.Max(1,resolution/Math.Max(1,DetailDivisor));
            if(Key.Z==0||nominal<4)return nominal;
            // A uniform lattice divisible by five already contains every
            // child-cell boundary. Avoid four extra rows/columns of fractional
            // knots while retaining approximately the same nominal spacing.
            int aligned=Math.Clamp(((nominal+Nesting/2)/Nesting)*Nesting,Nesting,255);
            // Keep the minimum fine-parent density accepted by cave projection
            // at the supported production visual profiles, including Low.
            if(Key.Z==1&&resolution>=16&&Size==160)aligned=Math.Max(20,aligned);
            return aligned;
        }
        public double OriginX=>Key.X*Size;
        public double OriginZ=>Key.Y*Size;
        public Rect2 Bounds=>new(new Vector2((float)OriginX,(float)OriginZ),Vector2.One*(float)Size);
        public Rect2[] OwnedRegions()
        {
            if(Hole.Empty)return new[]{new Rect2(Vector2.Zero,Vector2.One*(float)Size)};
            Span<Rect2> regions=stackalloc Rect2[Nesting*Nesting];
            return regions[..CopyOwnedRegions(regions)].ToArray();
        }
        // Callers that only inspect ownership can use a fixed 25-rectangle
        // stack buffer. Same greedy rectangle order and float coordinates as
        // OwnedRegions; no retained shared array or mutable cache.
        internal int CopyOwnedRegions(Span<Rect2> regions)
        {
            if(regions.Length<Nesting*Nesting)throw new ArgumentException("Ownership scratch must fit the 5x5 grid.",nameof(regions));
            if(Hole.Empty){regions[0]=new Rect2(Vector2.Zero,Vector2.One*(float)Size);return 1;}
            uint remaining=TerrainRingResidency.AllCells & ~Hole.CoveredBits;
            int count=0;float span=(float)(Size/Nesting);
            // Merge adjacent cells into rectangles for publication and seam overlap checks.
            while(remaining!=0)
            {
                int first=System.Numerics.BitOperations.TrailingZeroCount(remaining);
                int x=first%Nesting,z=first/Nesting,w=1,h=1;
                while(x+w<Nesting&&(remaining&(1u<<(first+w)))!=0)w++;
                uint row=((1u<<w)-1)<<first;
                while(z+h<Nesting&&(remaining&(row<<(h*Nesting)))==(row<<(h*Nesting)))h++;
                for(int i=0;i<h;i++)remaining&=~(row<<(i*Nesting));
                regions[count++]=new Rect2(new Vector2(x*span,z*span),new Vector2(w*span,h*span));
            }
            return count;
        }
        public bool Contains(double x,double z)
        {
            double u=(x-OriginX)/Size,v=(z-OriginZ)/Size;
            return u>=0&&u<1&&v>=0&&v<1&&(Hole.Empty||
                !Hole.Covers(Math.Min(Nesting-1,(int)(u*Nesting)),Math.Min(Nesting-1,(int)(v*Nesting))));
        }
    }
    public sealed record Plan(Patch[] Patches,Rect2 Bounds,Vector2 Camera,double BaseSize,int OuterRings)
    {
        public Vector2[] CollisionInterests{get;init;}=Array.Empty<Vector2>();
        internal TerrainRingResidency.Selection? Residency{get;init;}
        public Patch? Owner(double x,double z){foreach(var patch in Patches)if(patch.Contains(x,z))return patch;return null;}
    }
    public sealed record Delta(Patch[] Retained,Patch[] Required,Patch[] Replaced,Patch[] Retired);
    public double BaseSize{get;}
    public int OuterRings{get;}
    public double RenderDistance{get;}
    public TerrainRingLayout(double baseSize=32,int outerRings=3,double renderDistance=4000)
    {
        if(!double.IsFinite(baseSize)||baseSize<=0||outerRings<0||outerRings>8||
           !double.IsFinite(renderDistance)||renderDistance<=0)
            throw new ArgumentOutOfRangeException(nameof(baseSize));
        BaseSize=baseSize;
        // Older serialized quality settings may specify more rings. They no
        // longer imply larger physical chunks; the far window uses distance.
        OuterRings=Math.Min(outerRings,3);RenderDistance=renderDistance;
        _=TerrainRingResidency.FarRadius(renderDistance*32/baseSize);
    }
    public double Size(int level)
    {
        if(level<0||level>OuterRings)throw new ArgumentOutOfRangeException(nameof(level));
        return BaseSize*TerrainRingResidency.Size(level)/32;
    }
    public bool NeedsUpdate(Vector2 camera,Plan? previous)
    {
        if(previous?.Residency is not { } state)return true;
        double scale=32/BaseSize,x=camera.X*scale,z=camera.Y*scale;
        for(int level=0;level<=OuterRings;level++)
            if(TerrainRingResidency.Offset(TerrainRingResidency.At(x,z,level),state.At(level).Anchor)>=TerrainRingResidency.Radius)
                return true;
        return OuterRings==3&&state.Far.Radius!=TerrainRingResidency.FarRadius(RenderDistance*scale);
    }
    public Plan Select(Vector2 camera,Plan? previous=null)
    {
        if(!camera.IsFinite())throw new ArgumentException("Terrain ring focus must be finite.",nameof(camera));
        double scale=32/BaseSize;
        var residency=TerrainRingResidency.Select(previous?.Residency,camera.X*scale,camera.Y*scale,RenderDistance*scale);
        var patches=new List<Patch>();
        var priorFar=previous?.Patches.Where(p=>p.Key.Z==3).ToDictionary(p=>new TerrainRingResidency.Cell(p.Key.X,p.Key.Y),p=>p.DetailDivisor);
        for(int level=0;level<=OuterRings;level++)
        {
            double size=Size(level);
            var window=residency.At(level);
            foreach(var cell in window.Cells())
            {
                var hole=level==0?Mask.None:Mask.FromVisible(TerrainRingResidency.VisibleMask(cell,residency.At(level-1)));
                if(hole.Full)continue;
                int divisor=1;
                if(level==3)
                {
                    long distance=TerrainRingResidency.Offset(cell,window.Anchor);
                    // Preserve high quality around the middle footprint. Retain
                    // the current band in a one-tile deadband at either threshold.
                    int previousDivisor=priorFar?.GetValueOrDefault(cell,0)??0;
                    divisor=distance<=1?1:distance>=5?4:distance==2
                        ?(previousDivisor==1?1:2):distance==4
                        ?(previousDivisor==4?4:2):2;
                }
                patches.Add(new Patch(new Vector3I(cell.X,cell.Z,level),size,hole){DetailDivisor=divisor});
            }
        }
        double outerSize=Size(OuterRings);var outer=residency.At(OuterRings);
        var bounds=new Rect2(new Vector2((float)(outer.MinX*outerSize),(float)(outer.MinZ*outerSize)),
            Vector2.One*(float)(outerSize*(outer.Radius*2+1)));
        return new Plan(patches.ToArray(),bounds,camera,BaseSize,OuterRings){Residency=residency};
    }
    public static Vector3I Parent(Vector3I key)=>new(TerrainRingResidency.FloorParent(key.X),TerrainRingResidency.FloorParent(key.Y),checked(key.Z+1));
    public static Vector3I[] Children(Vector3I key)
    {
        if(key.Z<=0)throw new ArgumentException("Finest terrain patches have no child level.");
        var children=new Vector3I[Nesting*Nesting];int index=0;
        for(int z=0;z<Nesting;z++)for(int x=0;x<Nesting;x++)
            children[index++]=new Vector3I(checked(key.X*Nesting+x),checked(key.Y*Nesting+z),key.Z-1);
        return children;
    }
    public static Delta Compare(Plan? previous,Plan current)
    {
        if(previous is null)return new Delta(Array.Empty<Patch>(),current.Patches,Array.Empty<Patch>(),Array.Empty<Patch>());
        var old=previous.Patches.ToDictionary(p=>p.Key);var required=new List<Patch>();var retained=new List<Patch>();var replaced=new List<Patch>();
        foreach(var patch in current.Patches){if(old.Remove(patch.Key,out var prior)){if(prior==patch)retained.Add(patch);else{required.Add(patch);replaced.Add(prior);}}else required.Add(patch);}
        return new Delta(retained.ToArray(),required.ToArray(),replaced.ToArray(),old.Values.ToArray());
    }
}

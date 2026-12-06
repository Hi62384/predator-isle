using Godot;
using System;
using System.Buffers;
using System.Collections.Generic;

namespace PredatorIsle.Caves;

public partial class CaveMesher
{
    private readonly Dictionary<Vector3,byte> canonicalPortalBoundaryFaces=new();
    internal bool IsCanonicalPortalBoundaryPoint(Vector3 local,int face)
    {
        var point=local+origin;int axis=face/2;float plane=origin[axis]+(face%2)*64;
        return point[axis]==plane||canonicalPortalBoundaryFaces.TryGetValue(point,out byte faces)&&(faces&(1<<face))!=0;
    }
    internal bool IsCanonicalPortalBoundaryEdge(Vector3 a,Vector3 b)
    {
        for(int face=0;face<6;face++)
            if(IsCanonicalPortalBoundaryPoint(a,face)&&IsCanonicalPortalBoundaryPoint(b,face))return true;
        return false;
    }
    private bool IsCanonicalPortalWorldBoundaryEdge(Vector3 a,Vector3 b)
        =>IsCanonicalPortalBoundaryEdge(a-origin,b-origin);
    private void RememberCanonicalPortalBoundary(Vector3 a,Vector3 b,Vector3 point)
    {
        byte faces=0;
        for(int face=0;face<6;face++)
        {
            int axis=face/2;float plane=origin[axis]+(face%2)*64;
            if(point[axis]==plane||a[axis]==plane&&b[axis]==plane)faces|=(byte)(1<<face);
        }
        if(faces!=0)canonicalPortalBoundaryFaces[point]=(byte)(canonicalPortalBoundaryFaces.GetValueOrDefault(point)|faces);
    }
    // Reflect the ordinary tetrahedra in X. Their horizontal face diagonal
    // now matches the terrain triangles (west/south to east/north), rather
    // than crossing the terrain's two different planes inside a tetrahedron.
    private static readonly int[][] TerrainTets =
    {
        new[]{1,4,0,7},new[]{1,0,3,7},new[]{1,3,2,7},
        new[]{1,2,6,7},new[]{1,6,5,7},new[]{1,5,4,7}
    };
    private static readonly int[] TransitionTet={0,1,2,3};
    private static readonly Vector3I[] PortalSides=
    {
        Vector3I.Left,Vector3I.Right,Vector3I.Down,Vector3I.Up,Vector3I.Forward,Vector3I.Back
    };
    // Face vertices are selected from the same cube-corner convention as Tets.
    private static readonly int[][] CoarseFaces=
    {
        new[]{0,3,7,0,7,4},new[]{1,5,6,1,6,2},
        new[]{0,5,1,0,4,5},new[]{2,3,6,3,7,6},
        new[]{0,1,2,0,2,3},new[]{4,5,6,4,6,7}
    };
    private static readonly int[][] TerrainFaces=
    {
        new[]{0,4,7,0,7,3},new[]{1,2,6,1,6,5},
        new[]{1,4,0,1,5,4},new[]{3,2,7,2,6,7},
        new[]{1,0,3,1,3,2},new[]{5,4,7,5,7,6}
    };

    private static bool InCanonicalGroundBand(float low,float high,double bottom)
        =>bottom+2>=low-4&&bottom<=high+4;

    private static Vector3I FaceEdgeOffset(int face,int edge)=>edge switch
    {
        0=>face<4?Vector3I.Forward:Vector3I.Down,
        1=>face<2?Vector3I.Up:Vector3I.Right,
        2=>face<4?Vector3I.Back:Vector3I.Up,
        _=>face<2?Vector3I.Down:Vector3I.Left
    };
    private static readonly Lazy<Vector3I[][]> CanonicalFacePatterns=new(CreateCanonicalFacePatterns);
    private static Vector3I[][] CreateCanonicalFacePatterns()
    {
        var patterns=new Vector3I[6*17][];
        for(int face=0;face<6;face++)
        {
            Vector3I Point(int u,int v)=>face<2?new Vector3I((face%2)*2,u,v):
                face<4?new Vector3I(u,(face%2)*2,v):new Vector3I(u,v,(face%2)*2);
            patterns[face*17]=Array.ConvertAll(CoarseFaces[face],i=>CubeCorners[i]*2);
            for(int mask=1;mask<16;mask++)
            {
                var perimeter=new List<Vector3I>(8);
                var corners=new[]{Point(0,0),Point(2,0),Point(2,2),Point(0,2)};
                for(int edge=0;edge<4;edge++)
                {
                    perimeter.Add(corners[edge]);
                    if((mask&(1<<edge))!=0)perimeter.Add((corners[edge]+corners[(edge+1)%4])/2);
                }
                var triangles=new Vector3I[perimeter.Count*3];
                for(int i=0;i<perimeter.Count;i++)
                {triangles[i*3]=Point(1,1);triangles[i*3+1]=perimeter[i];triangles[i*3+2]=perimeter[(i+1)%perimeter.Count];}
                patterns[face*17+mask]=triangles;
            }
            var fine=new List<Vector3I>(24);
            for(int v=0;v<2;v++)for(int u=0;u<2;u++)
            {
                var sub=face<2?new Vector3I(face%2,u,v):
                    face<4?new Vector3I(u,face%2,v):new Vector3I(u,v,face%2);
                foreach(int i in TerrainFaces[face])fine.Add(sub+CubeCorners[i]);
            }
            patterns[face*17+16]=fine.ToArray();
        }
        return patterns;
    }

    // Frontier caps must use the very same boundary triangles as both cells.
    // A shared face is refined when either of its neighbouring cubes is
    // refined; two coarse/transition cubes retain the ordinary 2 m diagonal.
    internal static void VisitCanonicalPortalFace(PortalCaveField field,Vector3 origin,int face,
        Action<Vector3,Vector3,Vector3> visit)
    {
        var ranges=new Dictionary<Vector2I,Vector2>();
        bool Refined(Vector3 start)
        {
            var column=new Vector2I((int)start.X,(int)start.Z);
            if(!ranges.TryGetValue(column,out var range))
            {
                float low=float.PositiveInfinity,high=float.NegativeInfinity;
                for(int z=0;z<=2;z++)for(int x=0;x<=2;x++)
                {
                    float height=(float)field.SurfaceHeight(new Vector2(start.X+x,start.Z+z));
                    low=Math.Min(low,height);high=Math.Max(high,height);
                }
                ranges.Add(column,range=new Vector2(low,high));
            }
            return InCanonicalGroundBand(range.X,range.Y,start.Y);
        }
        for(int y=0;y<32;y++)
        {
            CaveJobCancellation.Checkpoint();
            for(int x=0;x<32;x++)
            {
                var cell=face<2?new Vector3I((face%2)*31,x,y):
                    face<4?new Vector3I(x,(face%2)*31,y):new Vector3I(x,y,(face%2)*31);
                var start=origin+(Vector3)cell*2;
                var across=(Vector3)PortalSides[face]*2;
                bool fine=Refined(start)||Refined(start+across);int mask=0;
                if(!fine)for(int edge=0;edge<4;edge++)
                {
                    var beside=(Vector3)FaceEdgeOffset(face,edge)*2;
                    if(Refined(start+beside)||Refined(start+across+beside))mask|=1<<edge;
                }
                var triangles=CanonicalFacePatterns.Value[face*17+(fine?16:mask)];
                for(int t=0;t<triangles.Length;t+=3)
                    visit(start+(Vector3)triangles[t],start+(Vector3)triangles[t+1],start+(Vector3)triangles[t+2]);
            }
        }
    }

    private Vector3 CanonicalPortalCrossing(Vector3 a,Vector3 b,Vector3 point,out bool canonicalGround)
    {
        canonicalGround=false;
        if(Field is not PortalCaveField {CanonicalBoundary:true,include_surface_air:true} portal)
            return Weld(point);
        // Keep the analytic ground plane. Independently quantizing X/Y/Z
        // put an otherwise exact steep-ground crossing below or above it.
        // The same ordered edge produces the same float intersection in both
        // neighbours. World X/Z rounding must always use the same terrain Y,
        // including horizontal voxel edges, or coincident X/Z coordinates
        // acquire different Y values and form vertical sliver triangles.
        double ground=portal.SurfaceHeight(new Vector2(point.X,point.Z));
        portal.SampleWithSurfaceHeight(point,ground,out int controller);
        if(controller==-4)
        {
            // The field truncates far rock distances. On a very steep
            // triangle that truncation can affect even a one-metre edge.
            // Intersect its known linear terrain plane analytically,
            // rather than stopping a generic root iteration at 2 mm.
            double ga=portal.SurfaceHeight(new Vector2(a.X,a.Z))-a.Y;
            double gb=portal.SurfaceHeight(new Vector2(b.X,b.Z))-b.Y;
            if((ga<0)!=(gb<0)||ga==0||gb==0)
            {
                double denominator=ga-gb;
                var candidate=denominator!=0?a.Lerp(b,(float)Math.Clamp(ga/denominator,0,1)):point;
                double candidateGround=portal.SurfaceHeight(new Vector2(candidate.X,candidate.Z));
                portal.SampleWithSurfaceHeight(candidate,candidateGround,out int candidateController);
                if(candidateController==-4)
                {
                    canonicalGround=true;
                    candidate.Y=(float)candidateGround;
                    // At a horizontal chunk face, world-coordinate rounding
                    // may move the contour a fraction of an ULP times slope.
                    // Keep its actual topological provenance; both neighbours
                    // still emit this identical point on canonical ground.
                    RememberCanonicalPortalBoundary(a,b,candidate);
                    return candidate;
                }
            }
        }
        return Weld(point);
    }

    // A distinct, exactly collinear terrain face carries a boundary split
    // even though it has no drawable area. Preserve it through the connected
    // topology repair instead of leaving an internal T-junction by dropping
    // it during extraction. Ordinary cave degenerates retain the cheap exit.
    private bool IsCanonicalTerrainPoint(Vector3 point)
    {
        if(Field is not PortalCaveField {CanonicalBoundary:true,include_surface_air:true} portal)return false;
        double height=portal.SurfaceHeight(new Vector2(point.X,point.Z));
        if((float)height!=point.Y)return false;
        portal.SampleWithSurfaceHeight(point,height,out int controller);
        return controller==-4;
    }

    /// <summary>
    /// Refine only the canonical ground band. A coarse neighbour of a refined
    /// cube is tetrahedralized from its centre to the actual shared face
    /// triangulation. This makes the 1 m / 2 m boundary conforming: it neither
    /// leaves T junctions nor changes ordinary deep cave lattice cells.
    /// </summary>
    private sealed class CanonicalPortalMeshing : IDisposable
    {
        private const int FineRow=65,FineCount=FineRow*FineRow*FineRow,HaloRow=34;
        private readonly CaveMesher owner;
        private readonly PortalCaveField field;
        private readonly float[] coarse;
        private readonly int[]? coarseControllers;
        private readonly Vector2[] surfaceRange=new Vector2[HaloRow*HaloRow];
        private readonly float[] values=ArrayPool<float>.Shared.Rent(FineCount);
        private readonly int[] controllers=ArrayPool<int>.Shared.Rent(FineCount);
        private readonly uint[] seen=ArrayPool<uint>.Shared.Rent((FineCount+31)/32);
        private bool disposed;

        internal CanonicalPortalMeshing(CaveMesher owner,PortalCaveField field,float[] coarse,int[]? controllers)
        {
            this.owner=owner;this.field=field;this.coarse=coarse;coarseControllers=controllers;
            Array.Clear(seen,0,(FineCount+31)/32);
            try
            {
                for(int z=-1;z<=32;z++)
                {
                    CaveJobCancellation.Checkpoint();
                    for(int x=-1;x<=32;x++)
                    {
                        float low=float.PositiveInfinity,high=float.NegativeInfinity;
                        for(int dz=0;dz<=2;dz++)for(int dx=0;dx<=2;dx++)
                        {
                            var point=new Vector2(owner.origin.X+x*2+dx,owner.origin.Z+z*2+dz);
                            float height=(float)field.SurfaceHeight(point);
                            low=Math.Min(low,height);high=Math.Max(high,height);
                        }
                        surfaceRange[x+1+(z+1)*HaloRow]=new(low,high);
                    }
                }
            }
            catch{Dispose();throw;}
        }

        private bool Refined(int x,int y,int z)
        {
            var range=surfaceRange[x+1+(z+1)*HaloRow];
            double bottom=(double)owner.origin.Y+y*2;
            return InCanonicalGroundBand(range.X,range.Y,bottom);
        }
        private void Read(Vector3I local,out Vector3 point,out float value,out int controller)
        {
            point=owner.origin+(Vector3)local;
            if(((local.X|local.Y|local.Z)&1)==0)
            {
                int coarseIndex=local.X/2+33*(local.Y/2+33*(local.Z/2));
                value=coarse[coarseIndex];controller=coarseControllers?[coarseIndex]??UnknownController;
                return;
            }
            int index=local.X+FineRow*(local.Y+FineRow*local.Z),word=index>>5;
            uint bit=1u<<(index&31);
            if((seen[word]&bit)==0)
            {
                // This path is worker-local; no native arrays or scene objects
                // are allocated per refined sample.
                double ground=field.SurfaceHeight(new Vector2(point.X,point.Z));
                values[index]=(float)field.SampleWithSurfaceHeight(point,ground,out controllers[index]);
                seen[word]|=bit;
            }
            value=values[index];controller=controllers[index];
        }
        internal bool EmitCube(int x,int y,int z)
        {
            bool refined=Refined(x,y,z);
            Span<bool> fineFaces=stackalloc bool[6];bool transition=false;
            if(!refined)for(int side=0;side<6;side++)
            {
                var offset=PortalSides[side];
                fineFaces[side]=Refined(x+offset.X,y+offset.Y,z+offset.Z);
                transition|=fineFaces[side];
            }
            // A refined cube can touch only an edge of this cube. Its edge
            // midpoint still belongs to all four incident cells, so the
            // diagonal neighbour must participate in the transition too.
            if(!refined&&!transition)
                for(int dz=-1;dz<=1&&!transition;dz++)
                for(int dy=-1;dy<=1&&!transition;dy++)
                for(int dx=-1;dx<=1&&!transition;dx++)
                    if(Math.Abs(dx)+Math.Abs(dy)+Math.Abs(dz)==2)
                        transition=Refined(x+dx,y+dy,z+dz);
            if(!refined&&!transition)return false;
            var start=new Vector3I(x*2,y*2,z*2);
            if(refined)
            {
                Span<Vector3> points=stackalloc Vector3[8];Span<float> scalar=stackalloc float[8];
                Span<int> control=stackalloc int[8];
                for(int dz=0;dz<2;dz++)for(int dy=0;dy<2;dy++)for(int dx=0;dx<2;dx++)
                {
                    var sub=start+new Vector3I(dx,dy,dz);bool air=false,rock=false;
                    for(int i=0;i<8;i++)
                    {
                        Read(sub+CubeCorners[i],out points[i],out scalar[i],out control[i]);
                        air|=scalar[i]<0;rock|=scalar[i]>=0;
                    }
                    if(!air||!rock)continue;
                    foreach(var tet in TerrainTets)owner.Tetra(points,scalar,control,tet);
                }
                return true;
            }
            Span<Vector3> tetraPoints=stackalloc Vector3[4];Span<float> tetraValues=stackalloc float[4];
            Span<int> tetraControllers=stackalloc int[4];
            Read(start+Vector3I.One,out tetraPoints[0],out tetraValues[0],out tetraControllers[0]);
            for(int face=0;face<6;face++)
            {
                int mask=0;
                if(!fineFaces[face])for(int edge=0;edge<4;edge++)
                {
                    var beside=FaceEdgeOffset(face,edge);var across=beside+PortalSides[face];
                    if(Refined(x+beside.X,y+beside.Y,z+beside.Z)||Refined(x+across.X,y+across.Y,z+across.Z))mask|=1<<edge;
                }
                var triangles=CanonicalFacePatterns.Value[face*17+(fineFaces[face]?16:mask)];
                for(int triangle=0;triangle<triangles.Length;triangle+=3)
                {
                    for(int i=0;i<3;i++)
                        Read(start+triangles[triangle+i],out tetraPoints[i+1],out tetraValues[i+1],out tetraControllers[i+1]);
                    owner.Tetra(tetraPoints,tetraValues,tetraControllers,TransitionTet);
                }
            }
            return true;
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;
            ArrayPool<float>.Shared.Return(values);ArrayPool<int>.Shared.Return(controllers);ArrayPool<uint>.Shared.Return(seen);
        }
    }
}

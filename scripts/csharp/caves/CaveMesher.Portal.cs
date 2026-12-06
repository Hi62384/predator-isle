using Godot;
using System;
using System.Buffers;

namespace PredatorIsle.Caves;

public partial class CaveMesher
{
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

    private Vector3 CanonicalPortalCrossing(Vector3 a,Vector3 b,Vector3 point)
    {
        if(Field is not PortalCaveField {CanonicalBoundary:true,include_surface_air:true} portal)
            return Weld(point);
        // Keep the analytic ground plane. Independently quantizing X/Y/Z
        // put an otherwise exact steep-ground crossing below or above it.
        // The same ordered edge produces the same float intersection in both
        // neighbours. Preserve an exact horizontal chunk plane when present.
        double ground=portal.SurfaceHeight(new Vector2(point.X,point.Z));
        if(Math.Abs(ground-point.Y)<.004&&portal.cave_sample(point)>PortalCaveField.EntranceFillet+.01)
        {
            if(a.Y!=b.Y)point.Y=(float)ground;
            return point;
        }
        return Weld(point);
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
            for(int z=-1;z<=32;z++)for(int x=-1;x<=32;x++)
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

        private bool Refined(int x,int y,int z)
        {
            var range=surfaceRange[x+1+(z+1)*HaloRow];
            double bottom=(double)owner.origin.Y+y*2;
            return bottom+2>=range.X-4&&bottom<=range.Y+4;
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
                int divisions=fineFaces[face]?2:1,spacing=2/divisions;
                var triangles=fineFaces[face]?TerrainFaces[face]:CoarseFaces[face];
                for(int v=0;v<divisions;v++)for(int u=0;u<divisions;u++)
                {
                    var sub=face<2?new Vector3I(face%2,u,v):
                        face<4?new Vector3I(u,face%2,v):new Vector3I(u,v,face%2);
                    // For a subdivided positive face, the neighbouring
                    // subcube starts at one metre; its far corners lie at two.
                    var offset=fineFaces[face]?sub:Vector3I.Zero;
                    for(int triangle=0;triangle<6;triangle+=3)
                    {
                        for(int i=0;i<3;i++)
                            Read(start+offset+CubeCorners[triangles[triangle+i]]*spacing,
                                out tetraPoints[i+1],out tetraValues[i+1],out tetraControllers[i+1]);
                        owner.Tetra(tetraPoints,tetraValues,tetraControllers,TransitionTet);
                    }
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

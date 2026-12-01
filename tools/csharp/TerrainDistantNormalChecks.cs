using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using PredatorIsle.Terrain;

namespace PredatorIsle.Checks;

internal static class TerrainDistantNormalChecks
{
    internal static void Run(Action<bool,string> require)
    {
        TerrainMaterialShapeChecks.Run(require);
        var grids=new TerrainRingTopology();
        foreach(int resolution in new[]{1,4,8,16,32,64})
        {
            var grid=grids.Get(resolution,true,TerrainRingLayout.Mask.None);
            double scale=800.0/grid.Denominator,footprint=800.0/resolution;
            var axis=grid.Axis.Span;int row=axis.Length;
            var points=new Vector3[row*row];
            var stencils=TerrainDistantNormals.Create(axis,scale);
            for(int z=0;z<row;z++)for(int x=0;x<row;x++)
            {
                double px=axis[x]*scale,pz=axis[z]*scale;
                points[z*row+x]=new Vector3((float)px,(float)(7+.125*px-.25*pz), (float)pz);
            }
            var expected=new Vector3(-.125f,1,.25f).Normalized();
            for(int z=0;z<row;z++)for(int x=0;x<row;x++)
            {
                var value=TerrainDistantNormals.At(points,stencils,x,z);
                require(value.Normal.DistanceTo(expected)<.00005&&Math.Abs(value.Curvature)<.0002,
                    "Distant nonuniform stencil changed a planar surface, including boundaries");
            }
            for(int z=0;z<row;z++)for(int x=0;x<row;x++)
            {
                double px=axis[x]*scale,pz=axis[z]*scale;
                points[z*row+x]=new Vector3((float)px,(float)(.0002*px*px+.0001*pz*pz+20),(float)pz);
            }
            for(int z=0;z<row;z++)for(int x=0;x<row;x++)
            {
                double px=axis[x]*scale,pz=axis[z]*scale;
                var value=TerrainDistantNormals.At(points,stencils,x,z);
                var wanted=new Vector3((float)(-.0004*px),1,(float)(-.0002*pz)).Normalized();
                require(value.Normal.DistanceTo(wanted)<.0001&&Math.Abs(value.Curvature-.0006)<.00005,
                    "Material curvature changed with LOD footprint on the same quadratic surface");
            }
            var patch=new TerrainRingLayout.Patch(new Vector3I(-1,3,2),800,TerrainRingLayout.Mask.None);
            var visited=new HashSet<(double,double)>();
            TerrainGpuSamplePlan.Visit(grids,patch,resolution,false,CancellationToken.None,false,(a,b)=>visited.Add((a,b)));
            require(visited.Count==grid.VertexCount,"GPU planning still requests obsolete distant normal probes");
        }
        var tiny=TerrainDistantNormals.Create(new[]{0,5},1);
        var flat=new[]{new Vector3(0,10,0),new Vector3(5,10,0),new Vector3(0,10,5),new Vector3(5,10,5)};
        require(TerrainDistantNormals.At(flat,tiny,0,0).Normal==Vector3.Up,"Two-knot fallback normal is invalid");
    }
}

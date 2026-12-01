using Godot;
using System;
using System.Linq;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;

namespace PredatorIsle.Checks;

internal static class TerrainMaterialShapeChecks
{
    internal static void Run(Action<bool,string> require)
    {
        const double error=.5/4095+1e-7;
        using var payload=new CaveSurfacePayload();
        using var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=new[]{Vector3.Zero};
        arrays[(int)Mesh.ArrayType.Normal]=new[]{Vector3.Up};
        arrays[(int)Mesh.ArrayType.Color]=new[]{Colors.White};
        arrays[(int)Mesh.ArrayType.TexUV]=new[]{new Vector2(4,.031f)};
        for(int bank=0;bank<4;bank++)arrays[(int)Mesh.ArrayType.Custom0+bank]=new float[4];
        foreach(double drainage in new[]{0,.0001,.125,.5,.7499,1})
        foreach(double up in new[]{0,.0001,.25,.5,.86,.94,.98,1})
        {
            float encoded=TerrainMaterialShape.Encode(drainage,up);
            var decoded=TerrainMaterialShape.Decode(encoded);
            require(encoded>=-16777216&&encoded<=-1&&encoded==MathF.Truncate(encoded),"Material control escaped exact float32 integer range");
            require(Math.Abs(decoded.Drainage-drainage)<=error&&Math.Abs(decoded.NormalY-up)<=error,
                "Material shape quantization exceeded half a 12-bit unit");
            require(TerrainMaterialShape.Encode(decoded.Drainage,decoded.NormalY)==encoded,"Material shape encoding changed on a round trip");
            arrays[(int)Mesh.ArrayType.TexUV2]=new[]{new Vector2(.37f,encoded)};
            var surface=payload.decode(arrays,0);
            require(surface.Length==CaveSurfacePayload.Stride&&surface[48]==.37f&&Math.Abs(surface[49]-drainage)<=error,
                "Cave parent interpolation received a packed scalar instead of decoded drainage");
            require(surface[61]==4&&surface[62]==.031f&&surface[67]==0,"Material shape changed the cave payload layout or entry depth");
        }
        foreach(float old in new[]{0f,.17f,.65f,1f})
        {
            var decoded=TerrainMaterialShape.Decode(old);
            require(decoded.Drainage==old&&decoded.NormalY==-1,"Legacy scalar drainage stopped decoding unchanged");
            arrays[(int)Mesh.ArrayType.TexUV2]=new[]{new Vector2(.37f,old)};
            require(payload.decode(arrays,0)[49]==old,"Legacy cave parent drainage changed");
        }
        require(TerrainMaterialShape.Encode(0,0)==-1&&TerrainMaterialShape.Encode(1,1)==-16777216,
            "Material shape tag endpoints are ambiguous");
        // The world field is an exact quadratic, so its material normal and
        // curvature are independent of ring spacing. Visual smoothing can be
        // arbitrary without entering the classification computation.
        foreach(int step in new[]{1,5,25,125})
        {
            int[] axis={0,1,2};var stencils=TerrainDistantNormals.Create(axis,step);
            var samples=new TerrainRingMeshGeometry.Sample[9];var visual=new Vector3[9];
            for(int z=0;z<3;z++)for(int x=0;x<3;x++)
            {
                double px=(x-1)*step,pz=(z-1)*step;
                samples[z*3+x]=default(TerrainRingMeshGeometry.Sample) with{Height=(float)(20+.3*px-.2*pz+.0002*px*px+.0001*pz*pz)};
                visual[z*3+x]=new Vector3(x*step,20,z*step);
            }
            var shape=TerrainMaterialShape.At(samples,stencils,1,1);
            require(Math.Abs(shape.NormalY-new Vector3(-.3f,1,.2f).Normalized().Y)<.00001&&Math.Abs(shape.Curvature-.0006)<.00001,
                "Canonical material slope/curvature changed with ring spacing");
            require(TerrainDistantNormals.At(visual,stencils,1,1).Normal==Vector3.Up&&shape.NormalY<.95,
                "Visual normal smoothing leaked into material classification");
        }
        CheckSeams(require);
    }

    private static void CheckSeams(Action<bool,string> require)
    {
        var topology=new TerrainRingTopology();
        foreach(bool crossRing in new[]{false,true})
        {
            var a=new TerrainRingLayout.Patch(new Vector3I(crossRing?4:0,0,0),32,TerrainRingLayout.Mask.None);
            var b=new TerrainRingLayout.Patch(new Vector3I(1,0,crossRing?1:0),crossRing?160:32,TerrainRingLayout.Mask.None);
            var first=Surface(a,.6f);var second=Surface(b,.85f);
            var original=(Vector2[])first.Products!.Surface.Clone();
            var plan=new TerrainRingLayout.Plan(new[]{a,b},new Rect2(0,0,320,160),Vector2.Zero,32,1);
            var cache=new TerrainRingTransitions.Cache();
            var stitched=TerrainRingTransitions.Stitch(plan,new[]{first,second},cache:cache);
            var left=stitched.Meshes.Single(m=>m.Patch==a);var right=stitched.Meshes.Single(m=>m.Patch==b);
            int row=left.Topology.Axis.Length;
            for(int z=0;z<row;z++)
            {
                // Same-level ownership chooses the lower-X tile; a finer
                // boundary follows the finalized coarser material control.
                float expected=crossRing?TerrainMaterialShape.Decode(second.Products!.Surface[0].Y).NormalY:
                    TerrainMaterialShape.Decode(first.Products!.Surface[0].Y).NormalY;
                require(Math.Abs(TerrainMaterialShape.Decode(left.Products!.Surface[z*row+row-1].Y).NormalY-expected)<.00025,
                    "Fine material slope did not share its finalized seam owner");
                if(!crossRing)require(TerrainMaterialShape.Decode(right.Products!.Surface[z*row].Y).NormalY==expected,
                    "Same-level material slope retained a shared-edge discontinuity");
            }
            require(first.Products.Surface.SequenceEqual(original),"Material seam stitching mutated cached canonical controls");
            var repeated=TerrainRingTransitions.Stitch(plan,new[]{second,first},cache:cache);
            require(stitched.Meshes.Zip(repeated.Meshes).All(pair=>ReferenceEquals(pair.First,pair.Second)),
                "Unchanged material seam controls bypassed the publication reuse cache");
        }

        TerrainRingMeshGeometry.Data Surface(TerrainRingLayout.Patch patch,float up)
        {
            var grid=topology.Get(5,patch.Key.Z>0,TerrainRingLayout.Mask.None);int row=grid.Axis.Length,count=row*row;
            var positions=new Vector3[count];var normals=new Vector3[count];var colors=new Color[count];var uv=new Vector2[count];var surface=new Vector2[count];
            for(int z=0;z<row;z++)for(int x=0;x<row;x++)
            {int i=z*row+x;positions[i]=new Vector3((float)(patch.Size*grid.Axis.Span[x]/grid.Denominator),4,(float)(patch.Size*grid.Axis.Span[z]/grid.Denominator));normals[i]=Vector3.Up;colors[i]=Colors.White;surface[i]=new Vector2(.2f,TerrainMaterialShape.Encode(.35,up));}
            return new TerrainRingMeshGeometry.Data(patch,grid,null!,Array.Empty<byte>(),0,0,-1,Array.Empty<byte>(),0)
            {Products=new TerrainVertexProducts(positions,normals,colors,uv,surface,new float[count*4],new float[count*4],new float[count*4],new float[count*4])};
        }
    }
}

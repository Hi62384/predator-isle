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
        CheckCurvatureSeams(require);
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

    // This is a seam-control regression, not a claim that independent coarse
    // lattices reproduce the fine material field at the reported hillside.
    private static void CheckCurvatureSeams(Action<bool,string> require)
    {
        CheckCanonicalCurvatureBoundary(require);
        var pairs=new[]{
            (CurvaturePacking.Plain,CurvaturePacking.Plain),
            (CurvaturePacking.Legacy,CurvaturePacking.Legacy),
            (CurvaturePacking.Mountain,CurvaturePacking.Mountain),
            (CurvaturePacking.Badlands,CurvaturePacking.Badlands),
            (CurvaturePacking.Badlands,CurvaturePacking.Plain),
            (CurvaturePacking.Plain,CurvaturePacking.Badlands)};
        foreach(bool crossRing in new[]{false,true})
        foreach(bool arrays in new[]{false,true})
        foreach(bool gpuPages in new[]{false,true})
        foreach(var (ownerPacking,targetPacking) in pairs)
        {
            using var owned=new CurvatureFixtureOwner();
            var topology=new TerrainRingTopology();
            var a=new TerrainRingLayout.Patch(new Vector3I(crossRing?4:0,0,0),32,TerrainRingLayout.Mask.None);
            var b=new TerrainRingLayout.Patch(new Vector3I(1,0,crossRing?1:0),crossRing?160:32,TerrainRingLayout.Mask.None);
            var first=CurvatureSurface(owned,topology,a,crossRing?targetPacking:ownerPacking,
                z=>crossRing ? .3f-.002f*z : -.2f+.004f*z,arrays);
            var second=CurvatureSurface(owned,topology,b,crossRing?ownerPacking:targetPacking,
                z=>crossRing ? -.2f+.004f*z : .3f-.002f*z,arrays);
            var firstBefore=CloneProducts(ReadProducts(first));
            var secondBefore=CloneProducts(ReadProducts(second));
            var plan=new TerrainRingLayout.Plan(new[]{a,b},new Rect2(0,0,320,160),Vector2.Zero,32,1);
            var cache=new TerrainRingTransitions.Cache();
            try
            {
                var result=owned.Track(TerrainRingTransitions.Stitch(plan,new[]{first,second},cache:cache,gpuPages:gpuPages));
                var source=crossRing?second:first;
                var target=crossRing?first:second;
                var sourceBefore=crossRing?secondBefore:firstBefore;
                var targetBefore=crossRing?firstBefore:secondBefore;
                var actual=result.Meshes.Single(value=>value.Patch==target.Patch);
                var expected=ExpectedCurvatureEdge(source,sourceBefore,target,targetBefore,crossRing);
                RequireProductsEqual(require,expected,ReadProducts(actual),"Curvature seam changed an unexpected vertex or material lane");
                require(result.StitchedVertices>0&&result.MaximumHeightAdjustment==0,
                    "A curvature-only seam did not publish without moving the mesh");
                require(Same(firstBefore.Uv,ReadProducts(first).Uv)&&Same(secondBefore.Uv,ReadProducts(second).Uv),
                    "Curvature seam stitching mutated cached source UV buffers");
                require(first.GroundRevision==result.Meshes.Single(value=>value.Patch==a).GroundRevision&&
                    second.GroundRevision==result.Meshes.Single(value=>value.Patch==b).GroundRevision,
                    "Material curvature changed canonical collision ownership");
                if(gpuPages)RequirePage(require,expected,actual);
                var repeated=owned.Track(TerrainRingTransitions.Stitch(plan,new[]{second,first},cache:cache,gpuPages:gpuPages));
                require(result.Meshes.Zip(repeated.Meshes).All(pair=>ReferenceEquals(pair.First,pair.Second)),
                    "Unchanged curvature seams bypassed the existing publication cache");

                var updatedUv=(Vector2[])sourceBefore.Uv.Clone();
                for(int i=0;i<updatedUv.Length;i++)
                    updatedUv[i]=new Vector2(updatedUv[i].X,EncodeCurvature(sourceBefore,i,DecodeCurvature(sourceBefore,i)+.03125f));
                var updatedProducts=sourceBefore with{Uv=updatedUv};
                var updatedSource=owned.Track(source with{
                    ProductRevision=TerrainRingMeshGeometry.Data.NewRevision(),GpuPage=null,
                    Products=arrays?null:updatedProducts,
                    Arrays=arrays?owned.Own(updatedProducts.ToArrays(source.Topology)):null!});
                var input=crossRing?new[]{first,updatedSource}:new[]{updatedSource,second};
                var changed=owned.Track(TerrainRingTransitions.Stitch(plan,input,cache:cache,gpuPages:gpuPages));
                var changedTarget=changed.Meshes.Single(value=>value.Patch==target.Patch);
                var changedExpected=ExpectedCurvatureEdge(updatedSource,updatedProducts,target,targetBefore,crossRing);
                RequireProductsEqual(require,changedExpected,ReadProducts(changedTarget),"Curvature-only dependency change retained a stale edge");
                require(!ReferenceEquals(actual,changedTarget),"Curvature-only dependency change reused the old publication");
                var fresh=owned.Track(TerrainRingTransitions.Stitch(plan,input,gpuPages:gpuPages));
                foreach(var mesh in changed.Meshes)
                    RequireProductsEqual(require,ReadProducts(fresh.Meshes.Single(value=>value.Patch==mesh.Patch)),
                        ReadProducts(mesh),"Curvature cache output differs from cache-free stitching");
                if(gpuPages)RequirePage(require,changedExpected,changedTarget);
                require(Same(sourceBefore.Uv,ReadProducts(source).Uv)&&Same(updatedUv,ReadProducts(updatedSource).Uv),
                    "Replaced curvature sources were modified through an alias");
            }
            finally{cache.Clear();}
        }
        CheckCurvaturePackingEndpoints(require);
        CheckAbsentCurvature(require);
    }

    private enum CurvaturePacking { Plain,Legacy,Mountain,Badlands }

    private static TerrainRingMeshGeometry.Data CurvatureSurface(CurvatureFixtureOwner owned,TerrainRingTopology topology,
        TerrainRingLayout.Patch patch,CurvaturePacking packing,Func<float,float> curvature,bool arrays)
    {
        var grid=topology.Get(5,patch.Key.Z>0,TerrainRingLayout.Mask.None);
        int row=grid.Axis.Length,count=grid.VertexCount;
        var vertices=new Vector3[count];var normals=new Vector3[count];var colors=new Color[count];
        var uv=new Vector2[count];var surface=new Vector2[count];var c0=new float[count*4];
        for(int z=0;z<row;z++)for(int x=0;x<row;x++)
        {
            int i=z*row+x;
            float px=(float)(patch.Size*grid.Axis.Span[x]/grid.Denominator);
            float pz=(float)(patch.Size*grid.Axis.Span[z]/grid.Denominator);
            vertices[i]=new Vector3(px,4,pz);normals[i]=Vector3.Up;colors[i]=Colors.White;
            // Distinct water controls and lower badlands bytes must survive.
            uv[i]=new Vector2(17.25f+patch.Key.X*11+pz*.125f,curvature(pz));
            surface[i]=packing switch{
                CurvaturePacking.Legacy=>new Vector2(.2f,.35f),
                CurvaturePacking.Mountain=>new Vector2(123456,654321),
                _=>new Vector2(.2f,TerrainMaterialShape.Encode(.35,1))};
            c0[i*4]=packing==CurvaturePacking.Mountain?-1:.1f;
            c0[i*4+1]=packing==CurvaturePacking.Mountain?65536:.2f;c0[i*4+2]=.3f;
            if(packing==CurvaturePacking.Badlands)
            {
                c0[i*4+3]=-1;
                int low=(17+i%200)+((31+i%190)<<8);
                int high=(int)Math.Round(Math.Clamp((double)uv[i].Y,-.5,.5)*254,MidpointRounding.AwayFromZero)+127;
                uv[i]=new Vector2(uv[i].X,low+(high<<16));
            }
        }
        var products=new TerrainVertexProducts(vertices,normals,colors,uv,surface,c0,
            new float[count*4],new float[count*4],new float[count*4]);
        var data=owned.Track(new TerrainRingMeshGeometry.Data(patch,grid,null!,Array.Empty<byte>(),0,0,-1,Array.Empty<byte>(),0)
            {Products=products,HasMountain=packing==CurvaturePacking.Mountain});
        return arrays?owned.Track(data with{Products=null,Arrays=owned.Own(products.ToArrays(grid))}):data;
    }

    private static TerrainVertexProducts ExpectedCurvatureEdge(TerrainRingMeshGeometry.Data source,TerrainVertexProducts sourceProducts,
        TerrainRingMeshGeometry.Data target,TerrainVertexProducts targetProducts,bool crossRing)
    {
        var expected=(Vector2[])targetProducts.Uv.Clone();
        int sourceRow=source.Topology.Axis.Length,targetRow=target.Topology.Axis.Length;
        int sourceX=crossRing?0:sourceRow-1,targetX=crossRing?targetRow-1:0;
        var axis=source.Topology.Axis.Span;
        for(int z=0;z<targetRow;z++)
        {
            int index=z*targetRow+targetX;
            float selected;
            if(!crossRing)selected=DecodeCurvature(sourceProducts,z*sourceRow+sourceX);
            else
            {
                // The edge follows the emitted float32 vertex, not an ideal
                // double coordinate that may lie a ULP away from that vertex.
                double worldZ=target.Patch.OriginZ+targetProducts.Vertices[index].Z;
                double coordinate=(worldZ-source.Patch.OriginZ)/source.Patch.Size*source.Topology.Denominator;
                int segment=0;while(segment<axis.Length-2&&axis[segment+1]<=coordinate)segment++;
                float fraction=(float)Math.Clamp((coordinate-axis[segment])/(axis[segment+1]-axis[segment]),0,1);
                float low=DecodeCurvature(sourceProducts,segment*sourceRow+sourceX);
                float high=DecodeCurvature(sourceProducts,(segment+1)*sourceRow+sourceX);
                selected=Mathf.Lerp(low,high,fraction);
            }
            expected[index]=new Vector2(expected[index].X,EncodeCurvature(targetProducts,index,selected));
        }
        return targetProducts with{Uv=expected};
    }

    private static float DecodeCurvature(TerrainVertexProducts products,int index)=>
        products.C0.Length==products.Vertices.Length*4&&products.C0[index*4+3]<0
            ?(((int)products.Uv[index].Y/65536)-127)/254f:products.Uv[index].Y;
    private static float EncodeCurvature(TerrainVertexProducts target,int index,float value)
    {
        if(target.C0.Length!=target.Vertices.Length*4||target.C0[index*4+3]>=0)return value;
        int low=(int)target.Uv[index].Y%65536;
        int high=(int)Math.Round(Math.Clamp((double)value,-.5,.5)*254,MidpointRounding.AwayFromZero)+127;
        return low+high*65536;
    }

    private static void CheckCanonicalCurvatureBoundary(Action<bool,string> require)
    {
        // Real Low level-2 spacing and the actual nonuniform stencil. This
        // analytic counterexample is not a sample of the reported hillside.
        using var owned=new CurvatureFixtureOwner();
        var topology=new TerrainRingTopology();
        var a=new TerrainRingLayout.Patch(new Vector3I(-1,0,2),800,TerrainRingLayout.Mask.None);
        var b=new TerrainRingLayout.Patch(new Vector3I(0,0,2),800,TerrainRingLayout.Mask.None);
        var first=Build(a);var second=Build(b);int row=first.Topology.Axis.Length;
        int left=row-1,right=0;
        var beforeLeft=first.Products!;var beforeRight=second.Products!;
        require(beforeLeft.Vertices[left].Y==beforeRight.Vertices[right].Y&&
            beforeLeft.Normals[left]==beforeRight.Normals[right]&&beforeLeft.Surface[left]==beforeRight.Surface[right],
            "Canonical counterexample failed to isolate curvature from stitched height, normal and slope");
        require(beforeLeft.Uv[left].Y<-.29f&&beforeRight.Uv[right].Y>.29f,
            "Canonical cubic did not expose opposite endpoint curvature");
        var plan=new TerrainRingLayout.Plan(new[]{a,b},new Rect2(-800,0,1600,800),Vector2.Zero,32,1);
        var result=owned.Track(TerrainRingTransitions.Stitch(plan,new[]{first,second}));
        var actualLeft=ReadProducts(result.Meshes.Single(value=>value.Patch==a));
        var actualRight=ReadProducts(result.Meshes.Single(value=>value.Patch==b));
        require(actualLeft.Uv[left].Y==actualRight.Uv[right].Y,
            "Equal canonical boundary height, normal and slope retained two material curvatures");
        require(beforeRight.Uv[right].Y>.29f,"Curvature normalization modified the original cubic controls");

        TerrainRingMeshGeometry.Data Build(TerrainRingLayout.Patch patch)
        {
            var grid=topology.Get(16,true,TerrainRingLayout.Mask.None);var axis=grid.Axis.Span;
            int n=axis.Length,count=grid.VertexCount;var samples=new TerrainRingMeshGeometry.Sample[count];
            var vertices=new Vector3[count];var normals=new Vector3[count];var colors=new Color[count];
            var uv=new Vector2[count];var surface=new Vector2[count];
            for(int z=0;z<n;z++)for(int x=0;x<n;x++)
            {
                int i=z*n+x;double localX=patch.Size*axis[x]/grid.Denominator;
                double worldX=patch.OriginX+localX;
                float height=(float)(3000+6*worldX+.001*worldX*worldX*worldX);
                samples[i]=default(TerrainRingMeshGeometry.Sample) with{Height=height};
                vertices[i]=new Vector3((float)localX,height,(float)(patch.Size*axis[z]/grid.Denominator));
            }
            var stencils=TerrainDistantNormals.Create(axis,patch.Size/grid.Denominator);
            for(int z=0;z<n;z++)for(int x=0;x<n;x++)
            {
                int i=z*n+x;var shape=TerrainMaterialShape.At(samples,stencils,x,z);
                normals[i]=TerrainDistantNormals.At(vertices,stencils,x,z).Normal;
                colors[i]=Colors.White;uv[i]=new Vector2(0,(float)shape.Curvature);
                surface[i]=new Vector2(.2f,TerrainMaterialShape.Encode(.35,shape.NormalY));
            }
            return owned.Track(new TerrainRingMeshGeometry.Data(patch,grid,null!,Array.Empty<byte>(),0,0,-1,Array.Empty<byte>(),0)
                {Products=new TerrainVertexProducts(vertices,normals,colors,uv,surface,new float[count*4],
                    new float[count*4],new float[count*4],new float[count*4])});
        }
    }

    private static void CheckCurvaturePackingEndpoints(Action<bool,string> require)
    {
        foreach(bool arrays in new[]{false,true})
        foreach(float curvature in new[]{-1f,-.5f,-.5f+.5f/254,0,.5f-.5f/254,.5f,1f})
        {
            using var owned=new CurvatureFixtureOwner();var topology=new TerrainRingTopology();
            var a=new TerrainRingLayout.Patch(new Vector3I(0,0,0),32,TerrainRingLayout.Mask.None);
            var b=new TerrainRingLayout.Patch(new Vector3I(1,0,0),32,TerrainRingLayout.Mask.None);
            var source=CurvatureSurface(owned,topology,a,CurvaturePacking.Plain,_=>curvature,arrays);
            var target=CurvatureSurface(owned,topology,b,CurvaturePacking.Badlands,_=>.25f,arrays);
            var before=CloneProducts(ReadProducts(target));
            var plan=new TerrainRingLayout.Plan(new[]{a,b},new Rect2(0,0,64,32),Vector2.Zero,32,1);
            var result=owned.Track(TerrainRingTransitions.Stitch(plan,new[]{source,target},gpuPages:true));
            var actual=result.Meshes.Single(value=>value.Patch==b);
            var expected=ExpectedCurvatureEdge(source,ReadProducts(source),target,before,false);
            RequireProductsEqual(require,expected,ReadProducts(actual),"Badlands endpoint quantization changed a lower control byte or other lane");
            RequirePage(require,expected,actual);
            int row=target.Topology.Axis.Length;var actualProducts=ReadProducts(actual);
            for(int z=0;z<row;z++)
            {
                int i=z*row;
                require(((int)actualProducts.Uv[i].Y&65535)==((int)before.Uv[i].Y&65535),
                    "Badlands curvature clamp replaced target ownership or regional identity");
            }
        }
        using(var owned=new CurvatureFixtureOwner())
        {
            var topology=new TerrainRingTopology();
            var a=new TerrainRingLayout.Patch(new Vector3I(0,0,0),32,TerrainRingLayout.Mask.None);
            var b=new TerrainRingLayout.Patch(new Vector3I(1,0,0),32,TerrainRingLayout.Mask.None);
            var source=CurvatureSurface(owned,topology,a,CurvaturePacking.Badlands,_=>.125f,false);
            var target=CurvatureSurface(owned,topology,b,CurvaturePacking.Badlands,_=>.125f,false);
            var plan=new TerrainRingLayout.Plan(new[]{a,b},new Rect2(0,0,64,32),Vector2.Zero,32,1);
            var result=owned.Track(TerrainRingTransitions.Stitch(plan,new[]{source,target}));
            var actual=result.Meshes.Single(value=>value.Patch==b);
            require(result.StitchedVertices==0&&ReferenceEquals(target.Products!.Uv,actual.Products!.Uv),
                "Equal decoded curvature unnecessarily copied a different packed lower-byte identity");
        }
    }

    private static void CheckAbsentCurvature(Action<bool,string> require)
    {
        foreach(bool arrays in new[]{false,true})
        foreach(bool sourceAbsent in new[]{false,true})
        {
            using var owned=new CurvatureFixtureOwner();var topology=new TerrainRingTopology();
            var a=new TerrainRingLayout.Patch(new Vector3I(0,0,0),32,TerrainRingLayout.Mask.None);
            var b=new TerrainRingLayout.Patch(new Vector3I(1,0,0),32,TerrainRingLayout.Mask.None);
            var first=CurvatureSurface(owned,topology,a,CurvaturePacking.Legacy,_=>-.2f,arrays);
            var second=CurvatureSurface(owned,topology,b,CurvaturePacking.Legacy,_=>.3f,arrays);
            var absent=sourceAbsent?first:second;
            var missingProducts=ReadProducts(absent) with{Uv=Array.Empty<Vector2>(),C0=Array.Empty<float>()};
            var replacement=owned.Track(absent with{Products=arrays?null:missingProducts,
                Arrays=arrays?owned.Own(missingProducts.ToArrays(absent.Topology)):null!});
            if(sourceAbsent)first=replacement;else second=replacement;
            var leftBefore=CloneProducts(ReadProducts(first));var rightBefore=CloneProducts(ReadProducts(second));
            var plan=new TerrainRingLayout.Plan(new[]{a,b},new Rect2(0,0,64,32),Vector2.Zero,32,1);
            var result=owned.Track(TerrainRingTransitions.Stitch(plan,new[]{first,second}));
            RequireProductsEqual(require,leftBefore,ReadProducts(result.Meshes.Single(value=>value.Patch==a)),
                "Legacy missing curvature invented or modified a channel");
            RequireProductsEqual(require,rightBefore,ReadProducts(result.Meshes.Single(value=>value.Patch==b)),
                "Legacy missing curvature changed its neighbour");
        }
    }

    private static void RequirePage(Action<bool,string> require,TerrainVertexProducts expected,TerrainRingMeshGeometry.Data actual)
    {
        var wanted=TerrainGpuGridPage.Create(expected,actual.Topology.Axis.Length);
        var page=actual.GpuPage;
        require(page is not null&&page.Rows==wanted.Rows&&page.ControlMask==wanted.ControlMask&&
            page.HasConstantColor==wanted.HasConstantColor&&page.ConstantColor==wanted.ConstantColor&&
            page.Bands==wanted.Bands&&page.Bounds==wanted.Bounds&&page.Bytes.SequenceEqual(wanted.Bytes),
            "GPU page does not contain the exact stitched curvature and preserved material lanes");
    }
    private static void RequireProductsEqual(Action<bool,string> require,TerrainVertexProducts expected,TerrainVertexProducts actual,string message)
    {
        require(Same(expected.Vertices,actual.Vertices)&&Same(expected.Normals,actual.Normals)&&
            Same(expected.Colors,actual.Colors)&&Same(expected.Uv,actual.Uv)&&Same(expected.Surface,actual.Surface)&&
            Same(expected.C0,actual.C0)&&Same(expected.C1,actual.C1)&&Same(expected.C2,actual.C2)&&Same(expected.C3,actual.C3),message);
    }
    private static bool Same<T>(T[] a,T[] b) where T:unmanaged=>
        System.Runtime.InteropServices.MemoryMarshal.AsBytes(a.AsSpan()).SequenceEqual(
            System.Runtime.InteropServices.MemoryMarshal.AsBytes(b.AsSpan()));
    private static TerrainVertexProducts CloneProducts(TerrainVertexProducts p)=>new(
        (Vector3[])p.Vertices.Clone(),(Vector3[])p.Normals.Clone(),(Color[])p.Colors.Clone(),
        (Vector2[])p.Uv.Clone(),(Vector2[])p.Surface.Clone(),(float[])p.C0.Clone(),
        (float[])p.C1.Clone(),(float[])p.C2.Clone(),(float[])p.C3.Clone());
    private static TerrainVertexProducts ReadProducts(TerrainRingMeshGeometry.Data data)
    {
        if(data.Products is not null)return data.Products;
        var arrays=data.Arrays;
        using var vertices=arrays[(int)Mesh.ArrayType.Vertex];using var normals=arrays[(int)Mesh.ArrayType.Normal];
        using var colors=arrays[(int)Mesh.ArrayType.Color];using var uv=arrays[(int)Mesh.ArrayType.TexUV];
        using var surface=arrays[(int)Mesh.ArrayType.TexUV2];using var c0=arrays[(int)Mesh.ArrayType.Custom0];
        using var c1=arrays[(int)Mesh.ArrayType.Custom1];using var c2=arrays[(int)Mesh.ArrayType.Custom2];
        using var c3=arrays[(int)Mesh.ArrayType.Custom3];
        return new TerrainVertexProducts(vertices.AsVector3Array(),normals.AsVector3Array(),colors.AsColorArray(),
            uv.VariantType==Variant.Type.Nil?Array.Empty<Vector2>():uv.AsVector2Array(),
            surface.VariantType==Variant.Type.Nil?Array.Empty<Vector2>():surface.AsVector2Array(),
            c0.VariantType==Variant.Type.Nil?Array.Empty<float>():c0.AsFloat32Array(),
            c1.AsFloat32Array(),c2.AsFloat32Array(),c3.AsFloat32Array());
    }
    private sealed class CurvatureFixtureOwner : IDisposable
    {
        private readonly System.Collections.Generic.HashSet<IDisposable> native=new(
            System.Collections.Generic.ReferenceEqualityComparer.Instance);
        internal A Own(A value){native.Add(value);return value;}
        internal TerrainRingMeshGeometry.Data Track(TerrainRingMeshGeometry.Data data)
        {
            if(data.CpuArraysMaterialized)native.Add(data.Arrays);
            native.Add(data.Structures);native.Add(data.Features);native.Add(data.StructureFlow);native.Add(data.Collision);
            native.Add(data.AuthoritativeGround);native.Add(data.LocalWater);
            return data;
        }
        internal TerrainRingTransitions.Result Track(TerrainRingTransitions.Result result)
        {foreach(var data in result.Meshes)Track(data);return result;}
        public void Dispose(){foreach(var value in native)value.Dispose();native.Clear();}
    }

}

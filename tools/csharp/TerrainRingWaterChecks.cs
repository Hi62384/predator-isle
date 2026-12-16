using Godot;
using System;
using System.Linq;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;

namespace PredatorIsle.Checks;

/// <summary>Water consumes the same compact extension atlas as the GPU.
/// Exercise every ownership mask, nonuniform values and inserted third knots.</summary>
internal static class TerrainRingWaterChecks
{
    internal static void Run(Action<bool,string> require)
    {
        const int atlasRows=3;
        var patch=new TerrainRingLayout.Patch(new Vector3I(-1,2,2),144,
            new TerrainRingLayout.Mask(1,1,2,2));
        var grid=new TerrainRingTopology().Get(2,true,patch.Hole);
        int count=grid.VertexCount,row=grid.Axis.Length;
        var vertices=new Vector3[count];var normals=new Vector3[count];
        var uv=new Vector2[count];
        for(int i=0;i<count;i++)
        {
            vertices[i]=new Vector3((float)(patch.Size*grid.Axis.Span[i%row]/grid.Denominator),-2,
                (float)(patch.Size*grid.Axis.Span[i/row]/grid.Denominator));
            normals[i]=Vector3.Up;uv[i]=new Vector2(2,0);
        }
        var products=new TerrainVertexProducts(vertices,normals,new Color[count],uv,
            new Vector2[count],new float[count*4],new float[count*4],
            new float[count*4],new float[count*4]);
        for(int mask=1;mask<=255;mask++)
        foreach(bool palette in new[]{false,true})
        {
            // This fixture builds its atlas independently of the production
            // layout helper, so a shared offset bug cannot make the check pass.
            int families=System.Numerics.BitOperations.PopCount((uint)mask);
            int strips=families+2+(palette?1:0),width=strips*atlasRows;
            var bytes=new byte[atlasRows*width*4];int slot=0;
            for(int family=0;family<8;family++)
            {
                if((mask&(1<<family))==0)continue;
                for(int z=0;z<atlasRows;z++)for(int x=0;x<atlasRows;x++)
                {
                    byte weight=Weight(family,x,z);
                    bytes[(z*width+slot*atlasRows+x)*4]=weight;
                    bytes[(z*width+(families+family/4)*atlasRows+x)*4+family%4]=weight;
                }
                slot++;
            }
            if(palette)
                for(int z=0;z<atlasRows;z++)for(int x=0;x<atlasRows;x++)
                    bytes[(z*width+(strips-1)*atlasRows+x)*4]=255;
            var data=new TerrainRingMeshGeometry.Data(patch,grid,null!,bytes,atlasRows,
                mask,palette?strips-1:-1,Array.Empty<byte>(),0){Products=products};
            var result=TerrainRingWater.Build(data,0,false,true);
            require(result.Count>0,"Compact atlas lost extension water for mask "+mask);
            require(result[(int)Mesh.ArrayType.Index].AsInt32Array().SequenceEqual(grid.Indices.ToArray()),
                "Extension water changed the masked triangle footprint for mask "+mask);
            var classes=result[(int)Mesh.ArrayType.TexUV2].AsVector2Array();
            for(int i=0;i<count;i++)
            {
                double x=vertices[i].X/patch.Size*2,z=vertices[i].Z/patch.Size*2;
                int ix=Math.Min((int)x,1),iz=Math.Min((int)z,1);
                double tx=x-ix,tz=z-iz,expected=0;
                for(int family=0;family<8;family++)
                {
                    if((mask&(1<<family))==0)continue;
                    double a=Weight(family,ix,iz)/255.0,b=Weight(family,ix+1,iz)/255.0,
                        c=Weight(family,ix,iz+1)/255.0,d=Weight(family,ix+1,iz+1)/255.0;
                    double top=a+(b-a)*tx,bottom=c+(d-c)*tx;
                    expected+=top+(bottom-top)*tz;
                }
                require(classes[i].Y==-(float)expected,
                    "Compact extension water sampled the wrong family or palette at mask "+mask);
            }
        }
        // One marine corner must not punch a triangular hole in a wet shoreline.
        var shore=products with{C3=new float[count*4],C1=new float[count*4]};
        for(int i=0;i<count;i++)shore.C3[i*4]=255*65536;
        int marineCorner=grid.Indices.Span[0];
        shore.C1[marineCorner*4+2]=-(255*256+1);
        var coastalTile=new TerrainRingMeshGeometry.Data(patch,grid,null!,Array.Empty<byte>(),0,0,-1,Array.Empty<byte>(),0){Products=shore};
        var shoreline=TerrainRingWater.Build(coastalTile,2,true,true);
        require(shoreline[(int)Mesh.ArrayType.Index].AsInt32Array().SequenceEqual(grid.Indices.ToArray()),
            "A marine corner removed the wet portion of an adjacent triangle");
        require(shoreline[(int)Mesh.ArrayType.Color].AsColorArray()[marineCorner].B==0,
            "Local swamp water still owns the marine corner");
        var mixed=shore with{Vertices=(Vector3[])vertices.Clone(),C1=new float[count*4],C3=new float[count*4]};
        foreach(int i in Enumerable.Range(0,count))mixed.Vertices[i].Y=uv[i].X+2;
        int dryOwner=grid.Indices.Span[1];
        mixed.C3[dryOwner*4]=255*65536;
        mixed.Vertices[marineCorner].Y=uv[marineCorner].X-6;
        var crossing=TerrainRingWater.Build(coastalTile with{Products=mixed},0,false,true);
        require(crossing.Count>0,"Water ownership and depth have an overlapping interior region.");
        var crossingIndices=crossing[(int)Mesh.ArrayType.Index].AsInt32Array();
        var crossingVertices=crossing[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        require(crossingIndices.Length>=3&&crossingIndices.Length%3==0,
            "Clipped shoreline did not emit complete triangles.");
        // Ownership and positive depth are on *different* source corners:
        // accepting the uncut source triangle is the original false-positive
        // wedge responsible for long angular shore artifacts.
        require(!crossingIndices.Take(3).SequenceEqual(grid.Indices.ToArray().Take(3)),
            "Mixed dry/owned shoreline incorrectly retained an entire source triangle.");
        double emittedArea=0,originalArea=0;
        for(int i=0;i<crossingIndices.Length;i+=3)
        {
            Vector3 a=crossingVertices[crossingIndices[i]],b=crossingVertices[crossingIndices[i+1]],
                c=crossingVertices[crossingIndices[i+2]];
            emittedArea+=Math.Abs((b.X-a.X)*(c.Z-a.Z)-(b.Z-a.Z)*(c.X-a.X))*.5;
        }
        for(int i=0;i<grid.Indices.Length;i+=3)
        {
            int a=grid.Indices.Span[i],b=grid.Indices.Span[i+1],c=grid.Indices.Span[i+2];
            Vector3 v0=vertices[a],v1=vertices[b],v2=vertices[c];
            originalArea+=Math.Abs((v1.X-v0.X)*(v2.Z-v0.Z)-(v1.Z-v0.Z)*(v2.X-v0.X))*.5;
        }
        require(emittedArea>0&&emittedArea<originalArea*.25,
            "Mixed shoreline retained an unrealistically large dry-water wedge.");
        // Badlands ownership is encoded independently of mountain ownership.
        // A pure badlands pond must not disappear merely because no mountain
        // vertices occur in the same patch.
        var badlands=products with{Uv=(Vector2[])uv.Clone(),C0=new float[count*4]};
        for(int i=0;i<count;i++){badlands.C0[i*4+3]=-1;badlands.Uv[i].Y=255+127*65536;}
        var pond=new TerrainRingMeshGeometry.Data(patch,grid,null!,Array.Empty<byte>(),0,0,
            -1,Array.Empty<byte>(),0){Products=badlands,HasMountain=false};
        var water=TerrainRingWater.Build(pond,0,false,true);
        require(water.Count>0&&water[(int)Mesh.ArrayType.TexUV2].AsVector2Array().All(v=>v.Y==-1),
            "Pure badlands lost its local water without a mountain material bank");
        require(TerrainRingWater.Build(pond,0,false,false).Count==0,
            "Disabled water still emitted extension or badlands triangles");
    }
    private static byte Weight(int family,int x,int z)=>(byte)((family+1)*3+x*2+z*3);
}

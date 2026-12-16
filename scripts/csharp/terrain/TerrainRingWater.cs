using Godot;
using System;
using System.Collections.Generic;
using A=Godot.Collections.Array;

namespace PredatorIsle.Terrain;

/// <summary>Retained local water follows the actual masked triangle layout; it never supplies walking collision.</summary>
public static class TerrainRingWater
{
    public static A Build(TerrainRingMeshGeometry.Data data,double waterLevel,bool beachesEnabled,bool waterEnabled)
    {
        var result=new A();if(!waterEnabled)return result;var products=data.Products;var arrays=products is null?data.Arrays:null;
        var terrain=products?.Vertices??arrays![(int)Mesh.ArrayType.Vertex].AsVector3Array();var source=data.Topology.Indices.Span;
        var uv=products?.Uv??arrays![(int)Mesh.ArrayType.TexUV].AsVector2Array();
        // Every water contribution requires ground below water height plus
        // at most one metre of encoded wetland weight. Reject entirely dry
        // chunks before allocating seven dense output arrays or decoding
        // terrain materials. This cannot discard a potentially wet triangle.
        bool potentiallyWet=false;
        for(int i=0;i<terrain.Length;i++)
            if((double)terrain[i].Y<(double)uv[i].X+1.0){potentiallyWet=true;break;}
        if(!potentiallyWet)return result;
        // Ring atlases store active families densely. A family ID is not a
        // physical strip index; using it can read a different family or run
        // past the texture for the high extension IDs.
        var extensionSlots=data.ExtensionMask!=0&&data.ExtensionData.Length>0?
            TerrainExtensionAtlasLayout.FromMask(data.ExtensionMask).FamilySlots:null;
        var controls=products?.C3??arrays![(int)Mesh.ArrayType.Custom3].AsFloat32Array();var mountain=products?.C0??arrays![(int)Mesh.ArrayType.Custom0].AsFloat32Array();var coast=products?.C1??arrays![(int)Mesh.ArrayType.Custom1].AsFloat32Array();var tropical=products?.C2??arrays![(int)Mesh.ArrayType.Custom2].AsFloat32Array();var terrainColors=products?.Colors??arrays![(int)Mesh.ArrayType.Color].AsColorArray();int count=terrain.Length;var vertices=new Vector3[count];var normals=new Vector3[count];var colors=new Color[count];var uvs=new Vector2[count];var classes=new Vector2[count];var waterFlags=new byte[count];var ownerSigned=new float[count];var wetSigned=new float[count];
        for(int i=0;i<count;i++)
        {
            int at=i*4;double weight=Math.Floor(controls[at]/65536.0)/255;if(controls[at]<0)weight=terrainColors[i].A;double tw=tropical[at]<0?(((long)(-(double)tropical[at]-1)>>16)&255)/255.0:0;double mw=mountain[at]<0?Math.Floor(mountain[at+1]/65536.0)/255:0,cw=coast[at+2]<0?(((long)(-(double)coast[at+2]-1)>>8)&255)/255.0:0;
            if(mountain[at+3]<0)tw+=((long)uv[i].Y&255)/255.0;if(extensionSlots is not null)tw+=ExtensionWeight(data,terrain[i],extensionSlots);double sediment=((long)controls[at+1]&255)/255.0,organic=((long)controls[at+3]>>8&255)/255.0,basin=((long)controls[at+1]>>16&255)/255.0;
            mw*=1-cw;tw*=1-cw;if(cw>.01&&uv[i].X<=waterLevel+.2){cw=mw=weight=tw=0;}if(mw>0){sediment=sediment+((((long)mountain[at+1]>>8)&255)/255.0-sediment)*mw;organic*=1-mw;}if(tw>0){sediment=sediment+(.45-sediment)*tw;organic*=1-tw;}if(cw>0){weight*=1-cw;sediment=sediment+((((long)coast[at+3]>>16)&255)/255.0-sediment)*cw;organic*=1-cw;}
            vertices[i]=new Vector3(terrain[i].X,uv[i].X,terrain[i].Z);normals[i]=Vector3.Up;colors[i]=new Color((float)sediment,(float)organic,(float)weight,(float)basin);uvs[i]=new Vector2(terrain[i].Y,uv[i].X);var classification=new Vector2((float)(((long)controls[at+1]>>8&255)/255.0),(float)(((long)controls[at+3]>>16&255)/255.0));if(mw+cw+tw>0)classification.Y=(float)-Math.Max(Math.Max(mw,cw),tw);if(cw>0)classification.X=(float)-cw;classes[i]=classification;
            // Depth and biome ownership interpolate independently across the face.
            ownerSigned[i]=(float)(weight+mw+cw+tw-.01);
            wetSigned[i]=(float)(uv[i].X+weight-terrain[i].Y);
            if(ownerSigned[i]>0)waterFlags[i]|=1;
            if(wetSigned[i]>0)waterFlags[i]|=2;
        }
        // The old bitwise OR admitted a *whole triangle* when different
        // corners separately supplied water ownership and positive depth.
        // That produced large angular wedges in otherwise dry ground.
        // Clip the polygon against both interpolated scalar fields. Keep the
        // original vertices for the vast majority of interior triangles,
        // while sharing intersection vertices between neighboring faces.
        var allVertices=new List<Vector3>(vertices);
        var allNormals=new List<Vector3>(normals);
        var allColors=new List<Color>(colors);
        var allUvs=new List<Vector2>(uvs);
        var allClasses=new List<Vector2>(classes);
        var owners=new List<float>(ownerSigned);
        var wet=new List<float>(wetSigned);
        var edgeIntersections=new Dictionary<(int Pass,int Low,int High),int>();
        int Intersection(int a,int b,int pass)
        {
            var key=(pass,Math.Min(a,b),Math.Max(a,b));
            if(edgeIntersections.TryGetValue(key,out int existing))return existing;
            float fa=pass==0?owners[a]:wet[a],fb=pass==0?owners[b]:wet[b];
            float t=Math.Clamp(fa/(fa-fb),0f,1f);
            if(t<=1e-6f)return a;
            if(t>=1-1e-6f)return b;
            int next=allVertices.Count;
            allVertices.Add(allVertices[a].Lerp(allVertices[b],t));
            allNormals.Add(allNormals[a].Lerp(allNormals[b],t).Normalized());
            allColors.Add(allColors[a].Lerp(allColors[b],t));
            allUvs.Add(allUvs[a].Lerp(allUvs[b],t));
            allClasses.Add(allClasses[a].Lerp(allClasses[b],t));
            owners.Add(Mathf.Lerp(owners[a],owners[b],t));
            wet.Add(Mathf.Lerp(wet[a],wet[b],t));
            edgeIntersections.Add(key,next);
            return next;
        }
        int Clip(int[] polygon,int length,int[] output,int pass)
        {
            if(length<3)return 0;
            int written=0;
            for(int i=0;i<length;i++)
            {
                int a=polygon[i],b=polygon[(i+1)%length];
                float fa=pass==0?owners[a]:wet[a],fb=pass==0?owners[b]:wet[b];
                bool inA=fa>=0,inB=fb>=0;
                if(inA)output[written++]=a;
                if(inA!=inB)output[written++]=Intersection(a,b,pass);
            }
            return written;
        }
        var indices=new List<int>(source.Length);
        var polygonA=new int[8];var polygonB=new int[8];
        for(int i=0;i<source.Length;i+=3)
        {
            int a=source[i],b=source[i+1],c=source[i+2];
            // Early acceptance/rejection of full triangles avoids allocations
            // and interpolation in the overwhelmingly wet or dry interior.
            byte joint=(byte)(waterFlags[a]&waterFlags[b]&waterFlags[c]);
            if(joint==3){indices.Add(a);indices.Add(b);indices.Add(c);continue;}
            byte union=(byte)(waterFlags[a]|waterFlags[b]|waterFlags[c]);
            if(union!=3)continue;
            polygonA[0]=a;polygonA[1]=b;polygonA[2]=c;
            int ownerCount=Clip(polygonA,3,polygonB,0);
            int wetCount=Clip(polygonB,ownerCount,polygonA,1);
            for(int j=1;j+1<wetCount;j++)
            {
                int v0=polygonA[0],v1=polygonA[j],v2=polygonA[j+1];
                if(v0==v1||v1==v2||v2==v0)continue;
                indices.Add(v0);indices.Add(v1);indices.Add(v2);
            }
        }
        if(indices.Count==0)return result;
        bool extended=allVertices.Count>count;
        result.Resize((int)Mesh.ArrayType.Max);
        result[(int)Mesh.ArrayType.Vertex]=extended?allVertices.ToArray():vertices;
        result[(int)Mesh.ArrayType.Normal]=extended?allNormals.ToArray():normals;
        result[(int)Mesh.ArrayType.Color]=extended?allColors.ToArray():colors;
        result[(int)Mesh.ArrayType.TexUV]=extended?allUvs.ToArray():uvs;
        result[(int)Mesh.ArrayType.TexUV2]=extended?allClasses.ToArray():classes;
        result[(int)Mesh.ArrayType.Index]=indices.ToArray();
        return result;
    }
    private static double ExtensionWeight(TerrainRingMeshGeometry.Data data,Vector3 vertex,int[] slots)
    {
        int row=data.ExtensionRows;if(row<2)return 0;int width=data.ExtensionData.Length/(row*4);double x=Math.Clamp(vertex.X/data.Patch.Size*(row-1),0,row-1),z=Math.Clamp(vertex.Z/data.Patch.Size*(row-1),0,row-1);int ix=Math.Min((int)x,row-2),iz=Math.Min((int)z,row-2);double tx=x-ix,tz=z-iz,total=0;
        for(int family=0;family<8;family++)if(slots[family]>=0){int strip=slots[family];double Value(int px,int pz)=>data.ExtensionData[(pz*width+strip*row+px)*4]/255.0;double a=Value(ix,iz)+(Value(ix+1,iz)-Value(ix,iz))*tx,b=Value(ix,iz+1)+(Value(ix+1,iz+1)-Value(ix,iz+1))*tx;total+=a+(b-a)*tz;}return total;
    }
}

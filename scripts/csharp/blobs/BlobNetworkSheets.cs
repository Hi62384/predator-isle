using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

public partial class BlobOrganismPipeline
{
    private readonly record struct NetworkSheetPoint(Vector3 Position,Vector3 Normal,Color Color,float Thickness,float Along,float Rim=0);

    private float NetworkGrowthTrait(string name)
    {
        if(!dna.TryGetValue("growth_traits",out var value))return .5f;
        using var traits=value.AsGodotDictionary();
        return traits.TryGetValue(name,out var trait)?Math.Clamp(trait.AsSingle(),0,1):.5f;
    }

    private D? BuildSurfaceVeil(Vector3[] positions,NetworkSeat[] seats,float[] thickness,D feature,bool materials,float size)
    {
        var surface=new List<NetworkSheetPoint>(positions.Length+32);
        for(int i=0;i<positions.Length;i++)
        {
            var color=seats[i].Color.Lerp(TissueColor("membrane"),.43f);
            surface.Add(new NetworkSheetPoint(positions[i],seats[i].Normal,color,
                Math.Clamp(thickness[i],.18f,.94f),(float)(i/(NetworkSheetColumns+1))/NetworkSheetRows));
        }
        // Dense lace alternates with fewer, larger and more rounded windows.
        // Both use the same fixed piece budget; specimens do not repeat one
        // punched sheet over every region of their body.
        uint seed=unchecked((uint)feature["id"].AsInt32()*747796405U+(uint)dna["seed"].AsInt64());
        bool lace=NetworkSheetNoise(seed,411)<.34f+.48f*NetworkGrowthTrait("webbed");
        return BuildPerforatedNetworkSheet(surface,feature,materials,size,lace?4:3);
    }

    private D? BuildNetworkWeb(Vector3[] a,Vector3[] b,D feature,bool materials,float size,float ground)
    {
        if(a.Length<3||a.Length!=b.Length)return null;
        Vector3 Rail(Vector3[] rail,float t)
        {
            float along=Math.Clamp(t,0,1)*(rail.Length-1);
            int i=Math.Min(rail.Length-2,(int)along);
            return rail[i].Lerp(rail[i+1],along-i);
        }
        uint seed=unchecked((uint)feature["id"].AsInt32()*747796405U+(uint)dna["seed"].AsInt64());
        float phase=NetworkSheetNoise(seed,0)*MathF.Tau;
        bool sling=B(feature,"network_canopy_web");
        var surface=new List<NetworkSheetPoint>();var reference=Vector3.Zero;
        for(int row=0;row<=NetworkSheetRows;row++)
        {
            float t=(float)row/NetworkSheetRows;
            t+=.035f*MathF.Sin(t*MathF.PI)*MathF.Sin(t*8+phase);
            var left=Rail(a,t);var right=Rail(b,t);var width=right-left;
            var tangent=(Rail(a,Math.Min(1,t+.04f))+Rail(b,Math.Min(1,t+.04f))-
                Rail(a,Math.Max(0,t-.04f))-Rail(b,Math.Max(0,t-.04f)))*.5f;
            var normal=width.Cross(tangent).Normalized();
            if(width.Length()<size*.025f||width.Length()>size*(sling?1.12f:.92f)||normal.LengthSquared()<.5f)
            return null;
            if(row==0)reference=normal;
            if(normal.Dot(reference)<.20f)return null;
            if(sling)reference=normal;
            for(int col=0;col<=NetworkSheetColumns;col++)
            {
                float u=(float)col/NetworkSheetColumns;
                u+=.045f*MathF.Sin(u*MathF.PI)*MathF.Sin(t*7.2f+u*8+phase);
                float span=4*u*(1-u),tension=MathF.Sin(t*MathF.PI);
                var p=left.Lerp(right,u)+normal*(size*.020f*span*tension*(1+.35f*MathF.Sin(t*9+u*7+phase)));
                p+=Vector3.Down*(width.Length()*(sling?.15f:.055f)*span*tension);
                p.Y=Math.Max(p.Y,ground+size*.025f);
                float optical=(sling?.42f:.32f)+(sling?.38f:.48f)*(1-span)+.12f*MathF.Sin(t*8+u*9+phase);
                surface.Add(new NetworkSheetPoint(p,normal,TissueColor("membrane"),Math.Clamp(optical,.18f,.94f),t));
            }
        }
        if(sling)
        {
            // A draped curtain may turn around a shoulder by more than 90
            // degrees overall. Adjacent frames and both triangles in every
            // local cell must still agree; crossed or folded rails are refused.
            const int stride=NetworkSheetColumns+1;
            for(int row=0;row<NetworkSheetRows;row++)for(int col=0;col<NetworkSheetColumns;col++)
            {
                int index=row*stride+col;var pa=surface[index];var pb=surface[index+1];
                var pc=surface[index+stride];var pd=surface[index+stride+1];
                var normal=(pa.Normal+pb.Normal+pc.Normal+pd.Normal).Normalized();
                if((pb.Position-pa.Position).Cross(pc.Position-pa.Position).Dot(normal)<=size*size*1e-7f||
                    (pd.Position-pb.Position).Cross(pc.Position-pb.Position).Dot(normal)<=size*size*1e-7f)
                return null;
            }
        }
        return BuildPerforatedNetworkSheet(surface,feature,materials,size,sling&&NetworkSheetNoise(seed,412)<.58f?4:3);
    }

    /// <summary>
    /// Adds irregular rounded aperture rings inside a warped tension lattice.
    /// Every boundary receives a side wall between two thin layers. This is
    /// closed geometry, including the holes, rather than alpha-cut squares.
    /// Four eight-sided apertures cost 220 triangles; three twelve-sided
    /// apertures cost 232. The fixed allocation
    /// is independent of creature size, extraction quality and render rate.
    /// </summary>
    private D? BuildPerforatedNetworkSheet(List<NetworkSheetPoint> surface,D feature,bool materials,float size,int holeCount)
    {
        const int rows=NetworkSheetRows,cols=NetworkSheetColumns,stride=cols+1;
        if(surface.Count!=(rows+1)*stride)return null;
        int apertureSides=holeCount==3?12:8,sideSteps=apertureSides/4;
        uint seed=unchecked((uint)feature["id"].AsInt32()*747796405U+(uint)dna["seed"].AsInt64()*2891336453U);
        // A range of staggered positions distributes apertures without a
        // repeated rectangular hole pattern, while retaining intact rails.
        var candidates=new[]{1,stride,stride+2,2*stride+1,3*stride,3*stride+2};
        var required=B(feature,"network_canopy_web")?new[]{stride+1,2*stride+1}:Array.Empty<int>();
        var holes=required.Concat(candidates.Select((cell,index)=>(Cell:cell,Rank:NetworkSheetNoise(seed,index+1)))
            .OrderBy(x=>x.Rank).Select(x=>x.Cell).Where(cell=>!required.Contains(cell))).Take(holeCount).ToHashSet();
        var faces=new List<(int A,int B,int C)>(100);
        var apertureCenters=new List<Vector3>();var apertureRadii=new List<float>();
        var apertureRings=new A();
        // Clockwise UV faces match the winding used by the body extraction;
        // orient() below then resolves the actual bent surface consistently.
        void Face(int a,int b,int c)=>faces.Add((a,c,b));
        for(int row=0;row<rows;row++)for(int col=0;col<cols;col++)
        {
            int a=row*stride+col,b=a+1,c=a+stride,d=c+1;
            if(!holes.Contains(a)){Face(a,b,c);Face(b,d,c);continue;}
            int hole=apertureCenters.Count;float u0=.44f+.12f*NetworkSheetNoise(seed,30+hole*7);
            float v0=.43f+.14f*NetworkSheetNoise(seed,31+hole*7);
            bool small=hole>0&&NetworkSheetNoise(seed,36+hole*7)<.27f;
            float radiusU=(small?.29f:.40f)+.075f*NetworkSheetNoise(seed,32+hole*7);
            float radiusV=(small?.27f:.39f)+.080f*NetworkSheetNoise(seed,33+hole*7);
            float rotation=(NetworkSheetNoise(seed,34+hole*7)-.5f)*.34f;
            int first=surface.Count;
            var pa=surface[a];var pb=surface[b];var pc=surface[c];var pd=surface[d];
            Vector3 SamplePosition(float u,float v)
            {
                // Bend the aperture along the surrounding tension surface.
                // Bilinear-only rings gave every opening four planar wedges.
                // Bounded cubic interpolation preserves the supporting grid
                // and cannot overshoot into an unrelated adjacent mass.
                static Vector3 Curve(Vector3 p0,Vector3 p1,Vector3 p2,Vector3 p3,float t)
                    =>(p1*2+(p2-p0)*t+(p0*2-p1*5+p2*4-p3)*t*t+(-p0+p1*3-p2*3+p3)*t*t*t)*.5f;
                Vector3 Grid(int x,int y)=>surface[Math.Clamp(y,0,rows)*stride+Math.Clamp(x,0,cols)].Position;
                var q0=Curve(Grid(col-1,row-1),Grid(col,row-1),Grid(col+1,row-1),Grid(col+2,row-1),u);
                var q1=Curve(Grid(col-1,row),Grid(col,row),Grid(col+1,row),Grid(col+2,row),u);
                var q2=Curve(Grid(col-1,row+1),Grid(col,row+1),Grid(col+1,row+1),Grid(col+2,row+1),u);
                var q3=Curve(Grid(col-1,row+2),Grid(col,row+2),Grid(col+1,row+2),Grid(col+2,row+2),u);
                var curved=Curve(q0,q1,q2,q3,v);
                var ruled=pa.Position.Lerp(pb.Position,u).Lerp(pc.Position.Lerp(pd.Position,u),v);
                var offset=curved-ruled;
                float limit=size*.026f;
                return ruled+(offset.Length()>limit?offset.Normalized()*limit:offset);
            }
            NetworkSheetPoint At(float u,float v)
            {
                float wa=(1-u)*(1-v),wb=u*(1-v),wc=(1-u)*v,wd=u*v;
                var normal=(pa.Normal*wa+pb.Normal*wb+pc.Normal*wc+pd.Normal*wd).Normalized();
                return new NetworkSheetPoint(SamplePosition(u,v),
                    normal,pa.Color*wa+pb.Color*wb+pc.Color*wc+pd.Color*wd,
                    pa.Thickness*wa+pb.Thickness*wb+pc.Thickness*wc+pd.Thickness*wd,
                    pa.Along*wa+pb.Along*wb+pc.Along*wc+pd.Along*wd);
            }
            var center=At(u0,v0).Position;var ring=new Vector3[apertureSides];
            float rim=Math.Clamp(Math.Min(pa.Position.DistanceTo(pb.Position),pa.Position.DistanceTo(pc.Position))*.058f/size,.0022f,.0105f);
            for(int k=0;k<apertureSides;k++)
            {
                float angle=-MathF.PI*.75f+k*MathF.Tau/apertureSides+rotation;
                float lobe=.91f+.11f*NetworkSheetNoise(seed,70+hole*17+k);
                float u=Math.Clamp(u0+MathF.Cos(angle)*radiusU*lobe,.055f,.945f);
                float v=Math.Clamp(v0+MathF.Sin(angle)*radiusV*lobe,.055f,.945f);
                var point=At(u,v);
                // A thicker physical and optical rim makes the opening read
                // as stretched tissue without an opaque punched-black disc.
                point=point with {Position=point.Position+point.Normal*size*.0015f,
                    Thickness=Math.Clamp(point.Thickness+.27f,.58f,.96f),
                    Rim=rim*(.78f+.22f*MathF.Sin(angle*2+hole)*MathF.Sin(angle*2+hole))};
                surface.Add(point);ring[k]=point.Position;
            }
            int[] corners={a,b,d,c};
            for(int side=0;side<4;side++)
            {
                int outer=corners[side],next=corners[(side+1)%4];
                int start=side*sideSteps,join=start+sideSteps/2;
                Face(outer,next,first+join);
                for(int k=start;k<join;k++)Face(outer,first+k+1,first+k);
                for(int k=join;k<start+sideSteps;k++)Face(next,first+(k+1)%apertureSides,first+k);
            }
            apertureCenters.Add(center);apertureRadii.Add(ring.Max(p=>p.DistanceTo(center)));
            apertureRings.Add(ring);
        }
        var mesh=new MeshBuffer();int layerSize=surface.Count;
        for(int layer=0;layer<2;layer++)foreach(var point in surface)
        {
            // The membrane remains thin between swollen rim ligaments. The
            // border rails retain their original thickness and containment
            // inside their actual support tubes.
            float halfThickness=size*(.0017f+.0020f*point.Thickness+point.Rim);
            var p=point.Position+point.Normal*(halfThickness*(layer==0?1:-1));
            AppendVertex(mesh,p,point.Normal*(layer==0?1:-1),feature,point.Along,materials);
            mesh.Colors[^1]=materials?point.Color:new Color(.36f,.32f,.26f);
            mesh.Uvs[^1]=new Vector2(5,point.Thickness);mesh.Uvs2[^1]=new Vector2(5,0);
        }
        var edges=new Dictionary<long,(int A,int B,int Count)>();
        void Edge(int a,int b)
        {
            long key=((long)Math.Min(a,b)<<32)|(uint)Math.Max(a,b);
            if(edges.TryGetValue(key,out var edge))edges[key]=(edge.A,edge.B,edge.Count+1);
            else edges[key]=(a,b,1);
        }
        foreach(var face in faces)
        {
            mesh.Tri(face.A,face.B,face.C,face.A+layerSize,face.C+layerSize,face.B+layerSize);
            Edge(face.A,face.B);Edge(face.B,face.C);Edge(face.C,face.A);
        }
        foreach(var edge in edges.Values)
            if(edge.Count==1)mesh.Tri(edge.B,edge.A,edge.A+layerSize,edge.B,edge.A+layerSize,edge.B+layerSize);
        var data=mesh.Finish();Integrity.orient(data);Integrity.recompute_normals(data);
        var indices=data["indices"].AsInt32Array();
        if(indices.Length/3>240||!BlobLocalRefinement.ValidateClosed(data["vertices"].AsVector3Array(),indices,data["normals"].AsVector3Array()))
        {data.Dispose();return null;}
        if(feature.TryGetValue("network_canopy_plane",out var measuredPlane))
        {
            var plane=measuredPlane.AsVector4();var direction=new Vector3(plane.X,plane.Y,plane.Z);
            var vertices=data["vertices"].AsVector3Array();bool exposed=false;
            for(int aperture=0;aperture<holeCount&&!exposed;aperture++)
            {
                int first=(rows+1)*stride+aperture*apertureSides;bool open=true;
                for(int k=0;k<apertureSides;k++)
                {
                    float distance=(Math.Min(vertices[first+k].Dot(direction),vertices[first+k+layerSize].Dot(direction))-plane.W)/size;
                    if(distance<=.030f)open=false;
                }
                exposed=open;
            }
            if(!exposed){data.Dispose();return null;}
        }
        feature["network_topology"]="rounded_openwork_v3";
        feature["network_sheet_rows"]=rows;feature["network_sheet_columns"]=cols;
        feature["network_aperture_count"]=holeCount;feature["network_aperture_sides"]=apertureSides;
        feature["network_aperture_centers"]=apertureCenters.ToArray();feature["network_aperture_radii"]=apertureRadii.ToArray();
        feature["network_aperture_rings"]=apertureRings;
        feature[S(feature,"feature_type")=="surface_veil"?"veil_openings":"network_web_openings"]=holeCount;
        return data;
    }

    private static float NetworkSheetNoise(uint seed,int index)
    {
        uint bits=unchecked(seed+(uint)index*0x9e3779b9U);
        bits^=bits>>16;bits=unchecked(bits*0x7feb352dU);bits^=bits>>15;bits=unchecked(bits*0x846ca68bU);bits^=bits>>16;
        return (bits&0x00ffffffU)/16777215f;
    }
}

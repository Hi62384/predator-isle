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
        return BuildPerforatedNetworkSheet(surface,feature,materials,size);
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
                // Both side rails keep their exact supported positions. The
                // free cross-edges retract between them into a tension notch
                // instead of leaving a rectangular membrane end cap.
                float edgeT=Math.Clamp(t+span*(.13f*MathF.Pow(1-t,4)-.20f*MathF.Pow(t,4)),0,1);
                var p=Rail(a,edgeT).Lerp(Rail(b,edgeT),u)+normal*(size*.020f*span*tension*(1+.35f*MathF.Sin(t*9+u*7+phase)));
                p+=Vector3.Down*(width.Length()*(sling?.15f:.10f)*span*tension*(.82f+.18f*MathF.Sin(t*4.1f+phase)));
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
        return BuildPerforatedNetworkSheet(surface,feature,materials,size);
    }

    /// <summary>
    /// A seeded mixture of long pores and smaller windows breaks the repeated
    /// four-pane frame. The outer samples remain on their actual supports;
    /// only internal junctions drift across the tension surface. Closed,
    /// paired layers cost at most 248 triangles for five pores or 344
    /// for six. A few reserved free-edge samples remove straight cut hems;
    /// the per-organism network budget is unchanged.
    /// </summary>
    private D? BuildPerforatedNetworkSheet(List<NetworkSheetPoint> surface,D feature,bool materials,float size)
    {
        const int rows=NetworkSheetRows,cols=NetworkSheetColumns,stride=cols+1;
        if(surface.Count!=(rows+1)*stride)return null;
        float area=0;
        for(int row=0;row<rows;row++)for(int col=0;col<cols;col++)
        {
            int i=row*stride+col;
            var a=surface[i].Position;var b=surface[i+1].Position;
            var c=surface[i+stride].Position;var d=surface[i+stride+1].Position;
            area+=((b-a).Cross(c-a).Length()+(d-b).Cross(c-b).Length())*.5f;
        }
        bool broad=area>size*size*.20f;
        int apertureSides=broad?10:8;
        int bulgeCount=broad?2:1,pieceLimit=broad?NetworkBroadSheetLimit:NetworkSmallSheetLimit;
        uint seed=unchecked((uint)feature["id"].AsInt32()*747796405U+(uint)dna["seed"].AsInt64()*2891336453U);
        var source=surface.ToArray();var parameters=new List<Vector2>();
        static Vector3 Curve(Vector3 p0,Vector3 p1,Vector3 p2,Vector3 p3,float t)
            =>(p1*2+(p2-p0)*t+(p0*2-p1*5+p2*4-p3)*t*t+(-p0+p1*3-p2*3+p3)*t*t*t)*.5f;
        NetworkSheetPoint Sample(Vector2 uv)
        {
            float x=Math.Clamp(uv.X,0,1)*cols,y=Math.Clamp(uv.Y,0,1)*rows;
            int col=Math.Min(cols-1,(int)x),row=Math.Min(rows-1,(int)y);
            float u=x-col,v=y-row;
            Vector3 Grid(int gx,int gy)=>source[Math.Clamp(gy,0,rows)*stride+Math.Clamp(gx,0,cols)].Position;
            var q0=Curve(Grid(col-1,row-1),Grid(col,row-1),Grid(col+1,row-1),Grid(col+2,row-1),u);
            var q1=Curve(Grid(col-1,row),Grid(col,row),Grid(col+1,row),Grid(col+2,row),u);
            var q2=Curve(Grid(col-1,row+1),Grid(col,row+1),Grid(col+1,row+1),Grid(col+2,row+1),u);
            var q3=Curve(Grid(col-1,row+2),Grid(col,row+2),Grid(col+1,row+2),Grid(col+2,row+2),u);
            var a=source[row*stride+col];var b=source[row*stride+col+1];
            var c=source[(row+1)*stride+col];var d=source[(row+1)*stride+col+1];
            float wa=(1-u)*(1-v),wb=u*(1-v),wc=(1-u)*v,wd=u*v;
            var ruled=a.Position*wa+b.Position*wb+c.Position*wc+d.Position*wd;
            var offset=Curve(q0,q1,q2,q3,v)-ruled;
            if(offset.Length()>size*.026f)offset=offset.Normalized()*size*.026f;
            return new NetworkSheetPoint(ruled+offset,
                (a.Normal*wa+b.Normal*wb+c.Normal*wc+d.Normal*wd).Normalized(),
                a.Color*wa+b.Color*wb+c.Color*wc+d.Color*wd,
                a.Thickness*wa+b.Thickness*wb+c.Thickness*wc+d.Thickness*wd,
                a.Along*wa+b.Along*wb+c.Along*wc+d.Along*wd);
        }
        float phase=NetworkSheetNoise(seed,501)*MathF.Tau;
        for(int row=0;row<=rows;row++)for(int col=0;col<=cols;col++)
        {
            float u=(float)col/cols,t=(float)row/rows;
            if(col==1)
            {
                // A continuous bend, with unequal cell widths, avoids a
                // rigid middle crossbar without disturbing either side rail.
                u+=.12f*MathF.Sin(t*MathF.PI+phase)+.045f*(t-.5f);
                t+=.012f*MathF.Sin(t*MathF.PI)*MathF.Sin(phase+t*2.7f);
                surface[row*stride+col]=Sample(new Vector2(u,t));
            }
            parameters.Add(new Vector2(u,t));
        }
        // Merge one horizontal pair and one vertical pair. A small sheet
        // merges one additional pair, so both resolutions have unequal pore
        // areas and interrupted tension lanes instead of a rectangular grid.
        var regions=new List<int[]>();var occupied=new bool[rows*cols];
        void Merge(int a,int b){regions.Add(new[]{a,b});occupied[a]=occupied[b]=true;}
        int horizontal=NetworkSheetNoise(seed,502)<.5f?1:2;
        Merge(horizontal*cols,horizontal*cols+1);
        int vertical=horizontal==1?2:0,lane=NetworkSheetNoise(seed,503)<.5f?0:1;
        Merge(vertical*cols+lane,(vertical+1)*cols+lane);
        if(!broad)
        {
            var pairs=new List<(int A,int B)>();
            for(int cell=0;cell<occupied.Length;cell++)if(!occupied[cell])
            {
                if(cell%cols==0&&!occupied[cell+1])pairs.Add((cell,cell+1));
                if(cell+cols<occupied.Length&&!occupied[cell+cols])pairs.Add((cell,cell+cols));
            }
            var pair=pairs[Math.Min(pairs.Count-1,(int)(NetworkSheetNoise(seed,504)*pairs.Count))];
            Merge(pair.A,pair.B);
        }
        for(int cell=0;cell<occupied.Length;cell++)if(!occupied[cell])regions.Add(new[]{cell});
        regions.Sort((a,b)=>a[0].CompareTo(b[0]));
        int holeCount=regions.Count;
        var smallRegions=Enumerable.Range(0,holeCount).Where(i=>regions[i].Length==1).ToArray();
        int tiny=smallRegions[Math.Min(smallRegions.Length-1,(int)(NetworkSheetNoise(seed,505)*smallRegions.Length))];
        var faces=new List<(int A,int B,int C)>(100);
        var apertureCenters=new List<Vector3>();var apertureRadii=new List<float>();var apertureRings=new A();
        for(int hole=0;hole<holeCount;hole++)
        {
            var boundary=new Dictionary<long,(int A,int B)>();
            foreach(int cell in regions[hole])
            {
                int row=cell/cols,col=cell%cols,a=row*stride+col;
                int[] corners={a,a+1,a+stride+1,a+stride};
                for(int edge=0;edge<4;edge++)
                {
                    int from=corners[edge],to=corners[(edge+1)%4];
                    long key=((long)Math.Min(from,to)<<32)|(uint)Math.Max(from,to);
                    if(!boundary.Remove(key))boundary[key]=(from,to);
                }
            }
            var next=boundary.Values.ToDictionary(edge=>edge.A,edge=>edge.B);
            int firstCorner=next.Keys.Min(),corner=firstCorner;var polygon=new List<int>();
            do{polygon.Add(corner);corner=next[corner];}while(corner!=firstCorner);
            var center2=Vector2.Zero;var minimum=Vector2.One*2;var maximum=-Vector2.One;
            foreach(int vertex in polygon)
            {center2+=parameters[vertex];minimum=minimum.Min(parameters[vertex]);maximum=maximum.Max(parameters[vertex]);}
            center2/=polygon.Count;var extent=(maximum-minimum)*.5f;
            center2+=extent*new Vector2((NetworkSheetNoise(seed,30+hole*7)-.5f)*.10f,(NetworkSheetNoise(seed,31+hole*7)-.5f)*.10f);
            var firstDelta=(parameters[firstCorner]-center2)/extent;
            float angle0=MathF.Atan2(firstDelta.Y,firstDelta.X);
            float poreScale=hole==tiny?.60f+.15f*NetworkSheetNoise(seed,32+hole*7):regions[hole].Length==2?
                .91f+.06f*NetworkSheetNoise(seed,32+hole*7):.86f+.10f*NetworkSheetNoise(seed,32+hole*7);
            // Elliptical, irregular tension rims rather than superellipse
            // rectangles. Merged chambers retain their elongated axes.
            float exponent=1.70f+.35f*NetworkSheetNoise(seed,33+hole*7);
            float porePhase=NetworkSheetNoise(seed,34+hole*7)*MathF.Tau;
            int first=surface.Count;var ring=new Vector3[apertureSides];
            float edgeLength=float.PositiveInfinity;
            for(int edge=0;edge<polygon.Count;edge++)
                edgeLength=Math.Min(edgeLength,surface[polygon[edge]].Position.DistanceTo(surface[polygon[(edge+1)%polygon.Count]].Position));
            float rim=Math.Clamp(edgeLength*.035f/size,.0010f,.0035f);
            List<(int A,int B,int C)>? poreFaces=null;
            // Retry a conservative convex opening if an extreme irregular
            // cell does not admit a valid annulus. Never publish cut faces.
            for(int attempt=0;attempt<2&&poreFaces is null;attempt++)
            {
                if(attempt>0){surface.RemoveRange(first,surface.Count-first);parameters.RemoveRange(first,parameters.Count-first);}
                float shapeExponent=attempt==0?exponent:3.0f;
                for(int k=0;k<apertureSides;k++)
                {
                float angle=angle0+k*MathF.Tau/apertureSides,ca=MathF.Cos(angle),sa=MathF.Sin(angle);
                var direction=new Vector2(ca*extent.X,sa*extent.Y);float hit=float.PositiveInfinity;
                for(int edge=0;edge<polygon.Count;edge++)
                {
                    var a=parameters[polygon[edge]];var e=parameters[polygon[(edge+1)%polygon.Count]]-a;
                    float denominator=direction.Cross(e);if(Math.Abs(denominator)<1e-9f)continue;
                    var delta=a-center2;float distance=delta.Cross(e)/denominator,along=delta.Cross(direction)/denominator;
                    if(distance>0&&along>=-.0001f&&along<=1.0001f)hit=Math.Min(hit,distance);
                }
                    float rounded=MathF.Pow(MathF.Pow(Math.Abs(ca),shapeExponent)+MathF.Pow(Math.Abs(sa),shapeExponent),-1/shapeExponent);
                    if(!float.IsFinite(hit))return null;
                    float uneven=attempt==0?.96f+.035f*MathF.Sin(angle*3+porePhase)+.025f*MathF.Cos(angle*2-porePhase):.90f;
                    float fraction=Math.Clamp(poreScale*uneven,.45f,.975f);
                    // Blend into the cell boundary before it clips the ellipse.
                    // A hard minimum leaves straight runs where several points
                    // land against the same cell edge.
                    const float transition=.18f;
                    float blend=Math.Max(0,transition-Math.Abs(hit-rounded))/transition;
                    float radius=Math.Min(hit,rounded)-transition*.25f*blend*blend;
                    var uv=center2+direction*(radius*fraction);var point=Sample(uv);
                    point=point with {Position=point.Position+point.Normal*size*.001f,
                        Thickness=Math.Clamp(point.Thickness*.42f+.46f+.065f*MathF.Sin(angle*2+porePhase),.65f,.94f),
                        Rim=rim*(.82f+.18f*MathF.Cos(angle*3+porePhase))};
                    parameters.Add(uv);surface.Add(point);ring[k]=point.Position;
                }
                poreFaces=TriangulateNetworkPore(parameters,polygon.ToArray(),first,apertureSides,center2,extent,angle0);
            }
            if(poreFaces is null)return null;
            foreach(var face in poreFaces)faces.Add((face.A,face.C,face.B));
            var center=Sample(center2).Position;
            apertureCenters.Add(center);apertureRadii.Add(ring.Max(p=>p.DistanceTo(center)));apertureRings.Add(ring);
        }
        // Thickness follows the actual remaining tissue width. This rounds a
        // narrow ligament without inflating it into a repeated heavy tube.
        for(int row=0;row<=rows;row++)
        {
            int index=row*stride+1;var point=surface[index];float distance=float.PositiveInfinity;
            for(int hole=0;hole<holeCount;hole++)for(int k=0;k<apertureSides;k++)
            {
                int first=(rows+1)*stride+hole*apertureSides;
                var a=surface[first+k].Position;var b=surface[first+(k+1)%apertureSides].Position;var edge=b-a;
                float t=Math.Clamp((point.Position-a).Dot(edge)/Math.Max(edge.LengthSquared(),1e-10f),0,1);
                distance=Math.Min(distance,point.Position.DistanceTo(a+edge*t));
            }
            surface[index]=point with {Thickness=.76f+.15f*NetworkSheetNoise(seed,521+row),Rim=Math.Clamp(distance*.60f/size,.004f,.024f)};
        }
        // Round the broadest junctions on both sides of the sheet. These
        // samples are kept off all published support rails and pore borders.
        var junctions=faces.Select((face,index)=>
        {
            var a=surface[face.A].Position;var b=surface[face.B].Position;var c=surface[face.C].Position;
            return (Index:index,Area:(b-a).Cross(c-a).Length());
        }).OrderByDescending(value=>value.Area).Take(bulgeCount).Select(value=>value.Index).ToHashSet();
        var roundedFaces=new List<(int A,int B,int C)>(faces.Count+bulgeCount*2);
        for(int i=0;i<faces.Count;i++)
        {
            var face=faces[i];if(!junctions.Contains(i)){roundedFaces.Add(face);continue;}
            var a=surface[face.A];var b=surface[face.B];var c=surface[face.C];
            float perimeter=a.Position.DistanceTo(b.Position)+b.Position.DistanceTo(c.Position)+c.Position.DistanceTo(a.Position);
            float inradius=(b.Position-a.Position).Cross(c.Position-a.Position).Length()/Math.Max(perimeter,size*.001f);
            int middle=surface.Count;
            surface.Add(new NetworkSheetPoint((a.Position+b.Position+c.Position)/3,
                (a.Normal+b.Normal+c.Normal).Normalized(),(a.Color+b.Color+c.Color)/3,
                .80f+.12f*NetworkSheetNoise(seed,600+i),(a.Along+b.Along+c.Along)/3,
                Math.Min(.036f,(a.Rim+b.Rim+c.Rim)/3+Math.Clamp(inradius*.76f/size,.0025f,.017f))));
            roundedFaces.Add((face.A,face.B,middle));roundedFaces.Add((face.B,face.C,middle));roundedFaces.Add((face.C,face.A,middle));
        }
        faces=roundedFaces;
        // The two free cross-edges previously used just two chords each.
        // Split selected boundary faces, NOT the supported side rails or the
        // actual pore rings. The extra samples follow the curved surface
        // while the original endpoints and their deformation remain intact.
        var edgeSplits=new List<int>(broad?12:6);
        void RefineFreeEdge(int a,int b)
        {
            int faceIndex=-1,from=0,to=0,opposite=0;
            for(int i=0;i<faces.Count&&faceIndex<0;i++)
            {
                var face=faces[i];
                bool Matches(int x,int y)=>(x==a&&y==b)||(x==b&&y==a);
                if(Matches(face.A,face.B))(from,to,opposite)=face;
                else if(Matches(face.B,face.C))(from,to,opposite)=(face.B,face.C,face.A);
                else if(Matches(face.C,face.A))(from,to,opposite)=(face.C,face.A,face.B);
                else continue;
                faceIndex=i;
            }
            if(faceIndex<0)return;
            var p=surface[from];var q=surface[to];var r=surface[opposite].Position;
            var chord=(p.Position+q.Position)*.5f;
            var sample=Sample((parameters[from]+parameters[to])*.5f);
            var originalNormal=(q.Position-p.Position).Cross(r-p.Position);
            bool Valid(Vector3 m)
            {
                var firstNormal=(m-p.Position).Cross(r-p.Position);
                var secondNormal=(q.Position-m).Cross(r-m);
                float minimum=originalNormal.LengthSquared()*.12f;
                return firstNormal.LengthSquared()>1e-16f&&secondNormal.LengthSquared()>1e-16f&&
                    firstNormal.Dot(originalNormal)>minimum&&secondNormal.Dot(originalNormal)>minimum;
            }
            float radius=Math.Min(size*.020f,p.Position.DistanceTo(q.Position)*.18f);
            var naturalCurve=chord+(sample.Position-chord).LimitLength(radius);
            // Retract the unsupported hem under tension while leaving the
            // seated endpoints and the physical aperture rings in place.
            float contraction=.12f+.08f*NetworkSheetNoise(seed,700+a);
            var curved=chord+(naturalCurve.Lerp(r,contraction)-chord).LimitLength(radius);
            if(!Valid(curved))curved=naturalCurve;
            if(!Valid(curved))curved=chord;
            if(!Valid(curved))return;
            int middle=surface.Count;
            surface.Add(sample with {Position=curved,Normal=(p.Normal+q.Normal).Normalized(),
                Thickness=(p.Thickness+q.Thickness)*.5f,Along=(p.Along+q.Along)*.5f,Rim=(p.Rim+q.Rim)*.5f});
            faces[faceIndex]=(from,middle,opposite);faces.Add((middle,to,opposite));
            edgeSplits.Add(from);edgeSplits.Add(to);edgeSplits.Add(middle);
        }
        foreach(int row in new[]{0,rows})
        {
            int first=row*stride;
            if(broad){RefineFreeEdge(first,first+1);RefineFreeEdge(first+1,first+2);}
            else if(surface[first].Position.DistanceSquaredTo(surface[first+1].Position)>=
                surface[first+1].Position.DistanceSquaredTo(surface[first+2].Position))RefineFreeEdge(first,first+1);
            else RefineFreeEdge(first+1,first+2);
        }

        // Extrude the curved midsurface rather than blindly using the normals
        // of the host tissue. On a draped pore those directions can disagree.
        // A narrow ligament also cannot sustain the same thickness as a wide
        // junction: taper it against its shortest actual midsurface edge.
        int layerSize=surface.Count,grid=(rows+1)*stride,tapered=0;
        var axes=new Vector3[layerSize];var shortest=new float[layerSize];Array.Fill(shortest,float.PositiveInfinity);
        foreach(var face in faces)
        {
            var a=surface[face.A].Position;var b=surface[face.B].Position;var c=surface[face.C].Position;
            var n=-(b-a).Cross(c-a);
            axes[face.A]+=n;axes[face.B]+=n;axes[face.C]+=n;
            void Measure(int i,int j)
            {
                float length=surface[i].Position.DistanceTo(surface[j].Position);
                shortest[i]=Math.Min(shortest[i],length);shortest[j]=Math.Min(shortest[j],length);
            }
            Measure(face.A,face.B);Measure(face.B,face.C);Measure(face.C,face.A);
        }
        var halfThicknesses=new float[layerSize];
        for(int i=0;i<layerSize;i++)
        {
            var point=surface[i];var axis=point.Normal;
            float halfThickness=size*(.0017f+.0020f*point.Thickness+point.Rim);
            // The original grid owns the seated side rails; leave its
            // attachment thickness and normal untouched.
            if(i>=grid)
            {
                var geometric=axes[i].Normalized();
                if(geometric.Dot(axis)<0)geometric=-geometric;
                if(geometric.IsFinite()&&geometric.Dot(axis)>.42f)axis=axis.Lerp(geometric,.55f).Normalized();
                float limit=Math.Max(size*.0006f,shortest[i]*.27f);
                if(halfThickness>limit){halfThickness=limit;tapered++;}
            }
            axes[i]=axis;halfThicknesses[i]=halfThickness;
        }
        var mesh=new MeshBuffer();
        for(int layer=0;layer<2;layer++)for(int i=0;i<layerSize;i++)
        {
            var point=surface[i];var axis=axes[i];
            var p=point.Position+axis*(halfThicknesses[i]*(layer==0?1:-1));
            AppendVertex(mesh,p,axis*(layer==0?1:-1),feature,point.Along,materials);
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
        if(indices.Length/3>pieceLimit||!BlobLocalRefinement.ValidateClosed(data["vertices"].AsVector3Array(),indices,data["normals"].AsVector3Array()))
        {data.Dispose();return null;}
        if(feature.TryGetValue("network_canopy_plane",out var measuredPlane))
        {
            var plane=measuredPlane.AsVector4();var direction=new Vector3(plane.X,plane.Y,plane.Z);
            var vertices=data["vertices"].AsVector3Array();bool exposed=false;
            for(int aperture=0;aperture<holeCount&&!exposed;aperture++)
            {
                int first=(rows+1)*stride+aperture*apertureSides;bool open=true;
                for(int k=0;k<apertureSides;k++)
                    if((Math.Min(vertices[first+k].Dot(direction),vertices[first+k+layerSize].Dot(direction))-plane.W)/size<=.030f)open=false;
                exposed=open;
            }
            if(!exposed){data.Dispose();return null;}
        }
        feature["network_topology"]="rounded_openwork_v6";
        feature["network_edge_splits"]=edgeSplits.ToArray();
        feature["network_tapered_vertices"]=tapered;
        feature["network_broad_sheet"]=broad;feature["network_triangle_limit"]=pieceLimit;
        feature["network_ligament_bulges"]=bulgeCount;
        feature["network_sheet_rows"]=rows;feature["network_sheet_columns"]=cols;
        feature["network_aperture_count"]=holeCount;feature["network_aperture_sides"]=apertureSides;
        feature["network_aperture_centers"]=apertureCenters.ToArray();feature["network_aperture_radii"]=apertureRadii.ToArray();
        feature["network_aperture_rings"]=apertureRings;
        feature[S(feature,"feature_type")=="surface_veil"?"veil_openings":"network_web_openings"]=holeCount;
        SmoothNetworkRimNormals(data,holeCount,apertureSides);
        return data;
    }

    private static void SmoothNetworkRimNormals(D mesh,int holes,int sides)
    {
        var normals=mesh["normals"].AsVector3Array();var original=(Vector3[])normals.Clone();
        int half=normals.Length/2,grid=(NetworkSheetRows+1)*(NetworkSheetColumns+1);
        for(int layer=0;layer<2;layer++)for(int hole=0;hole<holes;hole++)for(int k=0;k<sides;k++)
        {
            int first=layer*half+grid+hole*sides,index=first+k;
            var smooth=(original[index]*.62f+original[first+(k+sides-1)%sides]*.19f+original[first+(k+1)%sides]*.19f).Normalized();
            if(smooth.IsFinite()&&smooth.Dot(original[index])>.65f)normals[index]=smooth;
        }
        mesh["normals"]=normals;
    }

    /// <summary>
    /// Triangulate a small annulus without a diagonal crossing a pore or the
    /// irregular outer contour. Dynamic programming selects well-shaped
    /// triangles from at most 7 by 9 states; the work is bounded per pore.
    /// </summary>
    private static List<(int A,int B,int C)>? TriangulateNetworkPore(List<Vector2> points,int[] outer,int first,int sides,Vector2 center,Vector2 extent,float angle0)
    {
        int count=outer.Length;var border=outer.Select(i=>points[i]).ToArray();
        var ring=Enumerable.Range(first,sides).Select(i=>points[i]).ToArray();var angles=new float[count];
        for(int i=0;i<count;i++)
        {
            var q=(border[i]-center)/extent;float angle=MathF.Atan2(q.Y,q.X);
            if(i>0)while(angle<angles[i-1])angle+=MathF.Tau;
            angles[i]=angle;
        }
        if(angles[^1]>=angle0+MathF.Tau)return null;
        static bool Inside(Vector2 p,Vector2[] polygon)
        {
            bool inside=false;
            for(int i=0;i<polygon.Length;i++)
            {
                var a=polygon[i];var b=polygon[(i+1)%polygon.Length];
                if((a.Y>p.Y)!=(b.Y>p.Y)&&p.X<(b.X-a.X)*(p.Y-a.Y)/(b.Y-a.Y)+a.X)inside=!inside;
            }
            return inside;
        }
        bool Bridge(Vector2 a,Vector2 b)
        {
            var middle=(a+b)*.5f;if(!Inside(middle,border)||Inside(middle,ring))return false;
            var delta=b-a;
            for(int which=0;which<2;which++)
            {
                var polygon=which==0?border:ring;
                for(int i=0;i<polygon.Length;i++)
                {
                    var c=polygon[i];var edge=polygon[(i+1)%polygon.Length]-c;float denominator=delta.Cross(edge);
                    if(Math.Abs(denominator)<1e-9f)continue;
                    var q=c-a;float t=q.Cross(edge)/denominator,u=q.Cross(delta)/denominator;
                    if(t>1e-6f&&t<1-1e-6f&&u>=-1e-7f&&u<=1+1e-7f)return false;
                }
            }
            return true;
        }
        var visible=new bool[count,sides];
        for(int i=0;i<count;i++)for(int j=0;j<sides;j++)visible[i,j]=Bridge(border[i],ring[j]);
        bool Allowed(int i,int j)=>visible[i%count,j%sides]&&
            Math.Abs((i<count?angles[i]:angle0+MathF.Tau)-(angle0+j*MathF.Tau/sides))<MathF.PI;
        float Score(int a,int b,int c)
        {
            var x=points[b]-points[a];var y=points[c]-points[a];float area=x.Cross(y);
            return area<=1e-9f?float.PositiveInfinity:(x.LengthSquared()+y.LengthSquared()+(x-y).LengthSquared())/area;
        }
        var cost=new float[count+1,sides+1];var previous=new byte[count+1,sides+1];
        for(int i=0;i<=count;i++)for(int j=0;j<=sides;j++)cost[i,j]=float.PositiveInfinity;
        cost[0,0]=0;
        for(int i=0;i<=count;i++)for(int j=0;j<=sides;j++)
        {
            if(!Allowed(i,j)||!float.IsFinite(cost[i,j]))continue;
            int a=outer[i%count],b=first+j%sides;
            if(i<count&&Allowed(i+1,j))
            {
                float value=cost[i,j]+Score(a,outer[(i+1)%count],b);
                if(value<cost[i+1,j]){cost[i+1,j]=value;previous[i+1,j]=1;}
            }
            if(j<sides&&Allowed(i,j+1))
            {
                float value=cost[i,j]+Score(a,first+(j+1)%sides,b);
                if(value<cost[i,j+1]){cost[i,j+1]=value;previous[i,j+1]=2;}
            }
        }
        if(!float.IsFinite(cost[count,sides]))return null;
        var faces=new List<(int A,int B,int C)>(count+sides);int oi=count,ii=sides;
        while(oi>0||ii>0)
        {
            if(previous[oi,ii]==1){oi--;faces.Add((outer[oi%count],outer[(oi+1)%count],first+ii%sides));}
            else if(previous[oi,ii]==2){ii--;faces.Add((outer[oi%count],first+(ii+1)%sides,first+ii%sides));}
            else return null;
        }
        faces.Reverse();return faces;
    }

    private static float NetworkSheetNoise(uint seed,int index)
    {
        uint bits=unchecked(seed+(uint)index*0x9e3779b9U);
        bits^=bits>>16;bits=unchecked(bits*0x7feb352dU);bits^=bits>>15;bits=unchecked(bits*0x846ca68bU);bits^=bits>>16;
        return (bits&0x00ffffffU)/16777215f;
    }
}

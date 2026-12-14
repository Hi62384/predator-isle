using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Player;

/// <summary>Bounded UV-mapped resource models shared per resource kind.
/// Reuse PBR maps from the embedded authoring libraries. One mesh represents
/// a whole stack; mesh complexity never grows with quantity.</summary>
internal static class ResourcePileMeshes
{
    private const string ItemMaps="res://studio_sources/PredatorIsleItemGenerator/assets/materials/";
    private const string NatureMaps="res://studio_sources/PredatorIsleEnvironmentGenerator/assets/material_surfaces/";
    internal const int MaximumTriangles=4800;
    private readonly record struct Vertex(Vector3 P,Vector3 N,Vector2 Uv,Color Color);

    private static StandardMaterial3D Material(string path,string family,Color tint,float roughness,float metallic=0,
        bool triplanar=false,string roughExtension=".png")
    {
        Texture2D Load(string file)=>GD.Load<Texture2D>(path+family+file)
            ??throw new InvalidOperationException("Missing resource material: "+path+family+file);
        return new StandardMaterial3D
        {
            AlbedoColor=tint,AlbedoTexture=Load("_albedo.png"),
            NormalEnabled=true,NormalTexture=Load("_normal.png"),NormalScale=.86f,
            Roughness=roughness,RoughnessTexture=Load("_roughness"+roughExtension),
            RoughnessTextureChannel=BaseMaterial3D.TextureChannel.Red,Metallic=metallic,
            VertexColorUseAsAlbedo=true,TextureFilter=BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
            Uv1Triplanar=triplanar,Uv1Scale=triplanar?Vector3.One*2.1f:Vector3.One,
            CullMode=BaseMaterial3D.CullModeEnum.Disabled
        };
    }

    internal static ArrayMesh Build(ResourceKind kind)
    {
        if(!InventoryResources.IsValid(kind))throw new ArgumentOutOfRangeException(nameof(kind));
        var mesh=new ArrayMesh();
        void Surface(StandardMaterial3D material,Action<SurfaceTool> build)
        {
            using(material)
            using(var s=new SurfaceTool())
            {
                s.Begin(Mesh.PrimitiveType.Triangles);s.SetMaterial(material);
                build(s);s.GenerateTangents();s.Index();s.Commit(mesh);
            }
        }
        switch(kind)
        {
            case ResourceKind.Wood:
            {
                void Logs(SurfaceTool s,bool ends)
                {
                    for(int i=0;i<3;i++)
                    {
                        var a=new Vector3(-.33f+i*.027f,.113f+(i==2?.15f:0),(i-1)*.17f);
                        var b=a+new Vector3(.65f-i*.037f,.013f,(i-1)*-.07f);
                        Log(s,a,b,.099f+i*.003f,35+i*13,ends);
                    }
                }
                Surface(Material(NatureMaps,"bark",new Color("94785b"),.91f),s=>Logs(s,false));
                Surface(Material(NatureMaps,"rings",new Color("d2b185"),.85f),s=>Logs(s,true));
                break;
            }
            case ResourceKind.Stone:
                Surface(Material(ItemMaps,"stone",new Color("c8c5bd"),.94f,0,true,".jpg"),s=>
                {
                    Rock(s,new Vector3(-.095f,0,.02f),new Vector3(.28f,.31f,.25f),9);
                    Rock(s,new Vector3(.23f,0,-.12f),new Vector3(.13f,.14f,.12f),17);
                });break;
            case ResourceKind.IronOre:
                Surface(Material(NatureMaps,"ore",new Color("a2917d"),.88f,.13f,true),s=>
                {
                    Rock(s,new Vector3(-.07f,0,.035f),new Vector3(.29f,.33f,.25f),31);
                    Rock(s,new Vector3(.21f,0,-.12f),new Vector3(.14f,.15f,.12f),41);
                });break;
            case ResourceKind.Iron:
                Surface(Material(ItemMaps,"steel",new Color("b6bcc0"),.54f,.76f),s=>
                {
                    Ingot(s,new Vector3(-.075f,.008f,-.09f),.54f,.24f,.12f,-.14f);
                    Ingot(s,new Vector3(.07f,.129f,.05f),.52f,.23f,.12f,.23f);
                });break;
            case ResourceKind.Fiber:
                Surface(Material(NatureMaps,"fiber",new Color("b4aa74"),.94f),s=>
                {
                    for(int i=0;i<24;i++)
                    {
                        float a=i*2.399963f,spread=.105f+.05f*Mathf.Sin(i*1.73f);
                        var points=new Vector3[7];
                        for(int j=0;j<points.Length;j++)
                        {
                            float t=j/6f,pinch=1-.58f*Mathf.Exp(-Mathf.Pow((t-.47f)*7,2));
                            points[j]=new Vector3(Mathf.Lerp(-.29f,.30f,t)+.031f*Mathf.Sin(a+j*.32f),
                                .035f+.095f*Mathf.Sin(Mathf.Pi*t)+.026f*Mathf.Cos(a+t*2),
                                Mathf.Sin(a+t*1.1f)*spread*pinch);
                        }
                        Tube(s,points,.0085f+(i%4)*.0018f,6,false,true);
                    }
                });
                Surface(Material(ItemMaps,"rope",new Color("ad9873"),.92f),s=>
                {
                    var tie=new Vector3[37];
                    for(int i=0;i<tie.Length;i++)
                    {
                        float t=i/36f,a=t*Mathf.Tau*2.1f;
                        tie[i]=new Vector3(-.039f+t*.048f,.087f+Mathf.Cos(a)*.064f,Mathf.Sin(a)*.068f);
                    }
                    Tube(s,tie,.009f,7,false,false);
                });break;
            case ResourceKind.Rope:
                Surface(Material(ItemMaps,"rope",new Color("d2b387"),.88f),s=>
                {
                    var points=new List<Vector3>();
                    for(int i=0;i<=136;i++)
                    {
                        float t=i/136f,a=t*Mathf.Tau*3f,r=.258f-.145f*t+.008f*Mathf.Sin(a*.47f);
                        points.Add(new Vector3(Mathf.Cos(a)*r,.046f+.083f*t+.006f*Mathf.Sin(a),Mathf.Sin(a)*r));
                    }
                    var last=points[^1];var direction=(last-points[^2]).Normalized();
                    for(int i=1;i<=8;i++)
                    {
                        float t=i/8f;
                        points.Add(last+direction*(t*.14f)+new Vector3(.03f*t*t,-.065f*t*t,-.07f*t*t));
                    }
                    Tube(s,points,.034f,14,true,false);
                });break;
            case ResourceKind.Leather:
                Surface(Material(ItemMaps,"leather",new Color("c4a084"),.86f),Hide);break;
        }
        return mesh;
    }

    private static Color Shade(float v)=>new(v,v,v,1);
    private static void Add(SurfaceTool s,Vertex v)
    {s.SetNormal(v.N.Normalized());s.SetUV(v.Uv);s.SetColor(v.Color);s.AddVertex(v.P);}
    private static void Tri(SurfaceTool s,Vertex a,Vertex b,Vertex c)
    {
        var cross=(b.P-a.P).Cross(c.P-a.P);
        if(cross.LengthSquared()<1e-13f)return;
        // Godot uses clockwise front faces.
        if(cross.Dot(a.N+b.N+c.N)>0)(b,c)=(c,b);
        Add(s,a);Add(s,b);Add(s,c);
    }
    private static void Quad(SurfaceTool s,Vertex a,Vertex b,Vertex c,Vertex d)
    {Tri(s,a,b,c);Tri(s,a,c,d);}
    private static void Frame(Vector3 tangent,out Vector3 u,out Vector3 v)
    {
        tangent=tangent.Normalized();
        u=tangent.Cross(Mathf.Abs(tangent.Y)>.95f?Vector3.Right:Vector3.Up).Normalized();
        v=tangent.Cross(u).Normalized();
    }

    private static void Log(SurfaceTool s,Vector3 a,Vector3 b,float radius,int seed,bool ends)
    {
        const int sides=24,sections=8;
        var axis=(b-a).Normalized();Frame(axis,out var u,out var v);
        Vertex Rim(int row,int i,bool cap)
        {
            float t=row/(float)sections,angle=(i%sides)*Mathf.Tau/sides;
            var radial=u*Mathf.Cos(angle)+v*Mathf.Sin(angle);
            float lobes=1+.062f*Mathf.Sin(angle*5+seed*.41f)+.035f*Mathf.Sin(angle*9+t*1.8f);
            var p=a.Lerp(b,t)+radial*(radius*lobes*Mathf.Lerp(1.04f,.91f,t))
                +axis*(Mathf.Sin(angle*4+seed)*.004f*(row==0||row==sections?1:0));
            var normal=cap?(row==0?-axis:axis):radial;
            var uv=cap?new Vector2(.5f+Mathf.Cos(angle)*.48f,.5f+Mathf.Sin(angle)*.48f):
                new Vector2(i/(float)sides,t*1.65f);
            return new Vertex(p,normal,uv,Shade(.89f+.11f*(.5f+.5f*Mathf.Sin(angle*4+seed+t*1.2f))));
        }
        if(ends)
        {
            for(int end=0;end<=sections;end+=sections)
            {
                var center=new Vertex(end==0?a:b,end==0?-axis:axis,new Vector2(.5f,.5f),Colors.White);
                for(int i=0;i<sides;i++)Tri(s,center,Rim(end,i,true),Rim(end,i+1,true));
            }
        }
        else for(int row=0;row<sections;row++)for(int i=0;i<sides;i++)
            Quad(s,Rim(row,i,false),Rim(row,i+1,false),Rim(row+1,i+1,false),Rim(row+1,i,false));
    }

    // Parallel transport keeps the tube frame continuous at steep bends.
    private static void Tube(SurfaceTool s,IReadOnlyList<Vector3> points,float radius,int sides,bool braid,bool taper)
    {
        var rings=new Vertex[points.Count,sides+1];
        Vector3 previousU=Vector3.Zero;float arc=0;
        for(int k=0;k<points.Count;k++)
        {
            if(k>0)arc+=points[k].DistanceTo(points[k-1]);
            Vector3 tangent=(points[Math.Min(k+1,points.Count-1)]-points[Math.Max(0,k-1)]).Normalized();
            Frame(tangent,out var u,out var v);
            if(k>0)
            {
                var projected=previousU-tangent*previousU.Dot(tangent);
                if(projected.LengthSquared()>.00001f){u=projected.Normalized();v=tangent.Cross(u);}
            }
            previousU=u;
            float t=k/(float)(points.Count-1);
            float endScale=taper?Mathf.Lerp(.38f,1f,Mathf.Sin(Mathf.Pi*t)):1;
            for(int i=0;i<=sides;i++)
            {
                float angle=(i%sides)*Mathf.Tau/sides;
                var normal=u*Mathf.Cos(angle)+v*Mathf.Sin(angle);
                // Three helical lobes form cordage rather than a smooth pipe.
                float corrugation=braid?1+.16f*Mathf.Cos(3*angle-arc*55f):1;
                var uv=new Vector2(i/(float)sides,arc/(braid?.115f:.24f));
                rings[k,i]=new Vertex(points[k]+normal*(radius*endScale*corrugation),normal,uv,
                    Shade(.93f+.07f*Mathf.Sin(angle*3+arc*27)));
            }
        }
        for(int k=0;k<points.Count-1;k++)for(int i=0;i<sides;i++)
            Quad(s,rings[k,i],rings[k,i+1],rings[k+1,i+1],rings[k+1,i]);
        for(int end=0;end<points.Count;end+=points.Count-1)
        {
            var n=(end==0?points[0]-points[1]:points[^1]-points[^2]).Normalized();
            Frame(n,out var u,out var v);
            Vertex Cap(int i)
            {
                var p=rings[end,i].P;var q=(p-points[end])/radius;
                return new Vertex(p,n,new Vector2(.5f+.4f*q.Dot(u),.5f+.4f*q.Dot(v)),Colors.White);
            }
            var center=new Vertex(points[end],n,new Vector2(.5f,.5f),Colors.White);
            for(int i=0;i<sides;i++)Tri(s,center,Cap(i),Cap(i+1));
        }
    }

    private static void Rock(SurfaceTool s,Vector3 position,Vector3 size,int seed)
    {
        const int rings=10,sides=22;
        Vertex Point(int row,int column)
        {
            float t=row/(float)rings,phi=t*Mathf.Pi,angle=(column%sides)*Mathf.Tau/sides;
            float horizontal=row==0||row==rings?0:Mathf.Sin(phi);
            var dir=new Vector3(horizontal*Mathf.Cos(angle),-Mathf.Cos(phi),horizontal*Mathf.Sin(angle));
            float r=1+horizontal*(.10f*Mathf.Sin(4*angle+phi*4+seed)+.055f*Mathf.Sin(7*angle-phi*3+seed*.2f));
            var p=position+new Vector3(dir.X*size.X*r,(dir.Y+1)*size.Y*.5f,dir.Z*size.Z*r);
            p.Y=Math.Max(position.Y+.002f,p.Y+horizontal*.028f*Mathf.Sin(angle*3+phi*4+seed));
            var n=new Vector3(dir.X/size.X,dir.Y/(size.Y*.5f),dir.Z/size.Z).Normalized();
            return new Vertex(p,n,new Vector2(column/(float)sides,t),Shade(.88f+.12f*(.5f+.5f*Mathf.Sin(angle*5+phi*3+seed))));
        }
        for(int k=0;k<rings;k++)for(int i=0;i<sides;i++)
            Quad(s,Point(k,i),Point(k,i+1),Point(k+1,i+1),Point(k+1,i));
    }

    private static void Ingot(SurfaceTool s,Vector3 center,float width,float depth,float height,float angle)
    {
        var outline=new[]{new Vector2(-.5f,-.39f),new Vector2(-.44f,-.5f),new Vector2(.44f,-.5f),
            new Vector2(.5f,-.39f),new Vector2(.5f,.39f),new Vector2(.44f,.5f),new Vector2(-.44f,.5f),new Vector2(-.5f,.39f)};
        float[] levels={0,.09f,.78f,1};float[] scales={.94f,1,.88f,.79f};
        Vector3 P(int row,int i)
        {
            var q=outline[i%8]*scales[row];
            return center+new Vector3(q.X*width,levels[row]*height,q.Y*depth).Rotated(Vector3.Up,angle);
        }
        for(int row=0;row<3;row++)for(int i=0;i<8;i++)
        {
            var a=P(row,i);var b=P(row,i+1);var c=P(row+1,i+1);var d=P(row+1,i);
            var outward=((a+b)*.5f-center);outward.Y=0;outward=outward.Normalized();
            var n=(c-a).Cross(b-a).Normalized();
            if(n.Dot(outward)<0)n=-n;
            float gray=.81f+row*.068f;
            Quad(s,new(a,n,new(0,levels[row]),Shade(gray)),new(b,n,new(1,levels[row]),Shade(gray)),
                new(c,n,new(1,levels[row+1]),Shade(gray)),new(d,n,new(0,levels[row+1]),Shade(gray)));
        }
        for(int row=0;row<=3;row+=3)
        {
            var n=row==0?Vector3.Down:Vector3.Up;
            Vertex V(int i)=>new(P(row,i),n,outline[i%8]+new Vector2(.5f,.5f),Shade(row==0?.8f:1));
            var mid=new Vertex(center+Vector3.Up*(levels[row]*height),n,new Vector2(.5f,.5f),Colors.White);
            for(int i=0;i<8;i++)Tri(s,mid,V(i),V(i+1));
        }
    }

    private static void Hide(SurfaceTool s)
    {
        const int sides=36,rings=7;
        Vector3 P(int ring,int column)
        {
            float a=(column%sides)*Mathf.Tau/sides,t=ring/(float)rings;
            float lobes=.84f+.10f*Mathf.Cos(4*a)+.053f*Mathf.Sin(7*a+.4f)+.027f*Mathf.Sin(11*a);
            float x=Mathf.Cos(a)*.37f*t*lobes,z=Mathf.Sin(a)*.29f*t*lobes;
            float wrinkle=.024f*Mathf.Sin(x*19+z*8)+.016f*Mathf.Sin(z*28-x*5);
            return new Vector3(x,Math.Max(.011f,.058f+wrinkle*(.35f+.65f*t)+.027f*Mathf.Pow(t,3)*Mathf.Sin(a*3+1)),z);
        }
        Vertex V(int k,int i,bool underside=false)
        {
            var p=P(k,i);
            float dx=.456f*Mathf.Cos(p.X*19+p.Z*8)-.08f*Mathf.Cos(p.Z*28-p.X*5);
            float dz=.192f*Mathf.Cos(p.X*19+p.Z*8)+.448f*Mathf.Cos(p.Z*28-p.X*5);
            var n=new Vector3(-dx,1,-dz).Normalized();
            if(underside){p.Y-=.009f;n=-n;}
            return new Vertex(p,n,new Vector2(p.X/.76f+.5f,p.Z/.60f+.5f),Shade(underside?.63f:.96f));
        }
        for(int k=0;k<rings;k++)for(int i=0;i<sides;i++)
        {
            Quad(s,V(k,i),V(k,i+1),V(k+1,i+1),V(k+1,i));
            Quad(s,V(k,i,true),V(k+1,i,true),V(k+1,i+1,true),V(k,i+1,true));
        }
        for(int i=0;i<sides;i++)
        {
            Vertex Edge(int column,bool bottom)
            {
                var p=P(rings,column);var n=new Vector3(p.X,0,p.Z).Normalized();
                if(bottom)p.Y-=.009f;
                return new Vertex(p,n,new Vector2(column/(float)sides,bottom?0:1),Shade(.72f));
            }
            Quad(s,Edge(i,false),Edge(i,true),Edge(i+1,true),Edge(i+1,false));
        }
    }
}

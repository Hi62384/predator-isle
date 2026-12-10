using Godot;
using System;

namespace PredatorIsle.Blobs;

/// <summary>Original seamless texture synthesis. Six independently authored
/// tissue patterns share a mipmapped array. RG stores bounded signed height
/// slopes, B pigment variation, A the anatomical pattern. No per-seed GPU
/// textures, copyrighted assets, or screen-space differentiation of noise.</summary>
internal static class BlobTissueLibrary
{
    internal const int Resolution=256,Layers=6;
    private static Texture2DArray? texture;
    private static int leases;
    private static byte[][]? pixels;
    internal static Texture2DArray? Acquire()
    {
        if(DisplayServer.GetName()=="headless")return null;
        if(texture is null)
        {
            pixels??=Build();
            var images=new Godot.Collections.Array<Image>();
            var candidate=new Texture2DArray();
            try
            {
                foreach(var data in pixels)
                {
                    var image=Image.CreateFromData(Resolution,Resolution,false,Image.Format.Rgba8,data);
                    if(image.GenerateMipmaps()!=Error.Ok){image.Dispose();throw new InvalidOperationException("Blob tissue mipmaps failed");}
                    images.Add(image);
                }
                if(candidate.CreateFromImages(images)!=Error.Ok)throw new InvalidOperationException("Blob tissue array upload failed");
                texture=candidate;
            }
            catch{candidate.Dispose();throw;}
            finally{foreach(var image in images)image.Dispose();images.Dispose();}
        }
        leases++;return texture;
    }
    internal static void Release()
    {
        if(leases==0)return;
        if(--leases==0){texture?.Dispose();texture=null;}
    }
    private static float Sat(float v)=>Math.Clamp(v,0,1);
    private static float S(float a,float b,float v){float t=Sat((v-a)/(b-a));return t*t*(3-2*t);}
    private static float L(float a,float b,float t)=>a+(b-a)*t;
    private static int Wrap(int n,int p)=>((n%p)+p)%p;
    private static float Hash(int x,int y,int seed)
    {
        uint h=unchecked((uint)x*0x8da6b343u^(uint)y*0xd8163841u^(uint)seed*0xcb1ab31fu);
        h^=h>>16;h*=0x7feb352du;h^=h>>15;h*=0x846ca68bu;h^=h>>16;
        return (h&0xffffff)/16777215f;
    }
    private static float Noise(float u,float v,int nx,int ny,int seed)
    {
        float x=u*nx,y=v*ny;int i=(int)MathF.Floor(x),j=(int)MathF.Floor(y);
        float a=x-i,b=y-j;a=a*a*(3-2*a);b=b*b*(3-2*b);
        return L(L(Hash(Wrap(i,nx),Wrap(j,ny),seed),Hash(Wrap(i+1,nx),Wrap(j,ny),seed),a),
                 L(Hash(Wrap(i,nx),Wrap(j+1,ny),seed),Hash(Wrap(i+1,nx),Wrap(j+1,ny),seed),a),b);
    }
    private static (float Near,float Edge,float Type) Cells(float u,float v,int nx,int ny,int seed)
    {
        float x=u*nx,y=v*ny;int ix=(int)MathF.Floor(x),iy=(int)MathF.Floor(y);
        float nearest=9,second=9,kind=0;
        for(int j=-1;j<=1;j++)for(int i=-1;i<=1;i++)
        {
            int a=ix+i,b=iy+j,w=Wrap(a,nx),h=Wrap(b,ny);
            float dx=a+.16f+.68f*Hash(w,h,seed)-x,dy=b+.16f+.68f*Hash(w,h,seed+7)-y;
            float d=dx*dx+dy*dy;
            if(d<nearest){second=nearest;nearest=d;kind=Hash(w,h,seed+29);}
            else if(d<second)second=d;
        }
        return (MathF.Sqrt(nearest),MathF.Sqrt(second)-MathF.Sqrt(nearest),kind);
    }
    // Branching vascular network: wavy primary trunks, forked diagonals,
    // small capillaries. Frequencies are integer periodic in both axes.
    private static float Vessels(float u,float v,int seed)
    {
        float warp=(Noise(u,v,4,5,seed)-.5f)*.24f;
        float a=MathF.Abs(MathF.Sin(MathF.Tau*(u*3+warp+.13f*MathF.Sin(MathF.Tau*v*2))));
        float b=MathF.Abs(MathF.Sin(MathF.Tau*(u*5+v*3+warp*.7f)));
        float c=MathF.Abs(MathF.Sin(MathF.Tau*(u*11-v*5+warp*1.8f)));
        float branch=S(.22f,.65f,Noise(u,v,7,6,seed+13));
        return Sat((1-S(.04f,.17f,a))*.9f+(1-S(.025f,.095f,b))*branch*.65f+(1-S(.012f,.064f,c))*branch*.34f);
    }
    internal static byte[][] Build()
    {
        var output=new byte[Layers][];
        for(int layer=0;layer<Layers;layer++)
        {
            int n=Resolution,seed=73+layer*97;
            var heights=new float[n*n];var shades=new float[n*n];var masks=new float[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float u=(x+.5f)/n,v=(y+.5f)/n;
                float broad=Noise(u,v,5,5,seed),medium=Noise(u,v,13,11,seed+3),fine=Noise(u,v,43,47,seed+6);
                float dx=(medium-.5f)*.035f,dy=(broad-.5f)*.045f;
                float h=0,shade=.5f,mask=0;
                if(layer==0) // folded leathery skin
                {
                    var cells=Cells(u+dx,v+dy,19,21,seed);
                    float creases=1-S(.018f,.145f,cells.Edge);
                    float fold=MathF.Pow(.5f+.5f*MathF.Sin(MathF.Tau*(v*8+medium*.63f+u*2)),4);
                    h=.42f*broad+.17f*medium+.11f*fine-.20f*creases+.18f*fold;
                    shade=.42f+broad*.32f+medium*.17f-creases*.24f;mask=creases;
                }
                else if(layer==1) // longitudinal bundled muscles and tendons
                {
                    float cord=MathF.Pow(.5f+.5f*MathF.Sin(MathF.Tau*(u*14+(Noise(u,v,5,3,seed)-.5f)*1.1f)),2.6f);
                    float fibers=.5f+.5f*MathF.Sin(MathF.Tau*(u*49+medium*.38f));
                    float cross=.5f+.5f*MathF.Sin(MathF.Tau*(v*7+u*2+medium*.4f));
                    h=.34f*cord+.07f*fibers+.12f*cross+.25f*broad+.03f*fine;
                    shade=.34f+cord*.31f+broad*.22f;mask=cord;
                }
                else if(layer==2) // thin sac membrane and vessels
                {
                    float veins=Vessels(u,v,seed);
                    h=.30f*broad+.12f*medium+.075f*veins+.018f*fine;
                    shade=.45f+broad*.32f-veins*.28f;mask=veins;
                }
                else if(layer==3) // raised pustule islands with collars
                {
                    var cells=Cells(u+dx,v+dy,13,15,seed);
                    float radius=.19f+.17f*cells.Type;
                    float dome=1-S(radius*.22f,radius,cells.Near);
                    float collar=S(radius*.78f,radius,cells.Near)*(1-S(radius,radius*1.65f,cells.Near));
                    float cluster=S(.27f,.65f,broad);
                    h=.22f*broad+.13f*medium+.47f*dome*cluster-.07f*collar;
                    shade=.43f+.25f*broad+.27f*dome-.22f*collar;mask=dome*cluster;
                }
                else if(layer==4) // pitted tissue; holes below geometry scale
                {
                    var cells=Cells(u+dx,v+dy,15,17,seed);
                    float radius=.16f+.19f*cells.Type;
                    float pit=1-S(radius*.64f,radius,cells.Near);
                    float rim=S(radius*.76f,radius,cells.Near)*(1-S(radius,radius*1.55f,cells.Near));
                    h=.26f*broad+.10f*medium-.35f*pit+.15f*rim+.025f*fine;
                    shade=.42f+.26f*broad-.44f*pit+.15f*rim;mask=pit;
                }
                else // directional cartilage ridges, scar tissue
                {
                    float ribs=MathF.Pow(.5f+.5f*MathF.Sin(MathF.Tau*(v*11+medium*.76f+u*2)),3);
                    var cells=Cells(u+dx,v+dy,12,18,seed);
                    float creases=1-S(.02f,.17f,cells.Edge);
                    h=.32f*broad+.25f*ribs-.12f*creases+.045f*fine;
                    shade=.37f+.30f*ribs+.18f*broad-.15f*creases;mask=ribs;
                }
                int k=y*n+x;heights[k]=h;shades[k]=Sat(shade);masks[k]=Sat(mask);
            }
            var bytes=new byte[n*n*4];
            byte B(float value)=>(byte)Math.Clamp((int)MathF.Round(Sat(value)*255),0,255);
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                int i=y*n+x;
                float sx=(heights[y*n+Wrap(x+1,n)]-heights[y*n+Wrap(x-1,n)])*2.7f;
                float sy=(heights[Wrap(y+1,n)*n+x]-heights[Wrap(y-1,n)*n+x])*2.7f;
                bytes[i*4]=B(.5f+Math.Clamp(sx,-.42f,.42f));bytes[i*4+1]=B(.5f+Math.Clamp(sy,-.42f,.42f));
                bytes[i*4+2]=B(shades[i]);bytes[i*4+3]=B(masks[i]);
            }
            output[layer]=bytes;
        }
        return output;
    }
}

using Godot;
using System;

namespace PredatorIsle.Blobs;

/// <summary>Original seamless texture synthesis. Eleven independently authored
/// tissue families, each with two variants, share one mipmapped array. RG stores bounded signed height
/// slopes, B pigment variation, A the anatomical pattern. No per-seed GPU
/// textures, copyrighted assets, or screen-space differentiation of noise.</summary>
internal static class BlobTissueLibrary
{
    internal const int Resolution=256,Families=11,Layers=22;
    private static Texture2DArray? texture;
    private static int leases;
    private static byte[][]? pixels;
    internal const int MicroResolution=512,MicroLayers=2;
    private static Texture2DArray? microTexture;
    private static int microLeases;
    private static byte[][]? microPixels;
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
            finally{foreach(var image in images)image.Dispose();images.Clear();}
        }
        leases++;return texture;
    }
    internal static void Release()
    {
        if(leases==0)return;
        if(--leases==0){texture?.Dispose();texture=null;}
    }
    internal static Texture2DArray? AcquireMicro()
    {
        if(DisplayServer.GetName()=="headless")return null;
        if(microTexture is null)
        {
            microPixels??=BuildMicro();
            var images=new Godot.Collections.Array<Image>();
            var candidate=new Texture2DArray();
            try
            {
                foreach(var data in microPixels)
                {
                    var image=Image.CreateFromData(MicroResolution,MicroResolution,false,Image.Format.Rgba8,data);
                    if(image.GenerateMipmaps()!=Error.Ok){image.Dispose();throw new InvalidOperationException("Blob micro-tissue mipmaps failed");}
                    images.Add(image);
                }
                if(candidate.CreateFromImages(images)!=Error.Ok)throw new InvalidOperationException("Blob micro-tissue upload failed");
                microTexture=candidate;
            }
            catch{candidate.Dispose();throw;}
            finally{foreach(var image in images)image.Dispose();images.Clear();}
        }
        microLeases++;return microTexture;
    }
    internal static void ReleaseMicro()
    {
        if(microLeases==0)return;
        if(--microLeases==0){microTexture?.Dispose();microTexture=null;}
    }
    // Two shared high-resolution microstructure tiles, not upscaled copies
    // of the macro atlas. All fields wrap before finite-difference slopes.
    internal static byte[][] BuildMicro()
    {
        int n=MicroResolution;var result=new byte[MicroLayers][];
        for(int layer=0;layer<MicroLayers;layer++)
        {
            int seed=1931+layer*313;var h=new float[n*n];var b=new float[n*n];var a=new float[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float u=(x+.5f)/n,v=(y+.5f)/n;
                float slow=Noise(u,v,8,9,seed),warp=(Noise(u,v,11,5,seed+7)-.5f)*.038f;
                float strands=Noise(u+warp,v,layer==0?51:63,11,seed+19);
                float ridge=Fold(strands,.17f+.08f*slow);
                float crevice=(1-S(.025f,.115f,MathF.Abs(strands-.27f)))*S(.15f,.72f,slow);
                var pores=Cells(u+warp*.45f,v,layer==0?48:61,layer==0?59:45,seed+31);
                float radius=.10f+.16f*pores.Type;
                float opening=(1-S(radius*.40f,radius,pores.Near))*S(.25f,.69f,slow);
                float collar=S(radius*.7f,radius,pores.Near)*(1-S(radius,radius*1.65f,pores.Near));
                float grain=Noise(u,v,113,103,seed+41);
                float knots=Noise(u+warp,v,29,23,seed+53);
                int i=y*n+x;
                h[i]=.13f*slow+.13f*knots+.31f*ridge*(.32f+.68f*slow)-.19f*crevice-.27f*opening+.10f*collar+.11f*grain;
                b[i]=Sat(.30f+.28f*slow+.18f*knots+.18f*ridge+.13f*grain-.25f*opening-.22f*crevice);
                a[i]=Sat(Math.Max(opening*.93f,crevice*.76f));
            }
            var data=new byte[n*n*4];
            byte B(float value)=>(byte)Math.Clamp((int)MathF.Round(Sat(value)*255),0,255);
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                int i=y*n+x;
                float sx=(h[y*n+Wrap(x+1,n)]-h[y*n+Wrap(x-1,n)])*2.4f;
                float sy=(h[Wrap(y+1,n)*n+x]-h[Wrap(y-1,n)*n+x])*2.4f;
                data[i*4]=B(.5f+Math.Clamp(sx,-.41f,.41f));
                data[i*4+1]=B(.5f+Math.Clamp(sy,-.41f,.41f));
                data[i*4+2]=B(b[i]);data[i*4+3]=B(a[i]);
            }
            result[layer]=data;
        }
        return result;
    }
    private static float Sat(float v)=>Math.Clamp(v,0,1);
    private static float S(float a,float b,float v){float t=Sat((v-a)/(b-a));return t*t*(3-2*t);}
    private static float Fold(float field,float width)=>1-S(.025f,width,MathF.Abs(field-.5f));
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
    // A seeded branching vascular graph, rasterized into a periodic tile.
    // Widths decrease at each bifurcation; fine capillaries share actual
    // junctions with primary vessels instead of independent sine stripes.
    private static float[] VesselNetwork(int n,int seed)
    {
        var result=new float[n*n];var random=new Random(seed*733+17);
        float R(float a,float b)=>a+(float)random.NextDouble()*(b-a);
        void Stamp(Vector2 a,Vector2 b,float w0,float w1,float strength)
        {
            var d=b-a;float length=Math.Max(d.LengthSquared(),.001f),pad=Math.Max(w0,w1)+2;
            int loX=(int)MathF.Floor(Math.Min(a.X,b.X)-pad),hiX=(int)MathF.Ceiling(Math.Max(a.X,b.X)+pad);
            int loY=(int)MathF.Floor(Math.Min(a.Y,b.Y)-pad),hiY=(int)MathF.Ceiling(Math.Max(a.Y,b.Y)+pad);
            for(int y=loY;y<=hiY;y++)for(int x=loX;x<=hiX;x++)
            {
                var p=new Vector2(x+.5f,y+.5f);float t=Math.Clamp((p-a).Dot(d)/length,0,1);
                float distance=p.DistanceTo(a+d*t),width=L(w0,w1,t);
                float value=(1-S(Math.Max(.05f,width*.40f),width+1.15f,distance))*strength;
                int i=Wrap(y,n)*n+Wrap(x,n);result[i]=Math.Max(result[i],value);
            }
        }
        void Branch(Vector2 origin,float angle,float length,float width,int depth)
        {
            int steps=depth==0?9:depth==1?6:4;var point=origin;
            float strength=depth==0?.98f:depth==1?.75f:depth==2?.49f:.28f;
            for(int i=0;i<steps;i++)
            {
                float t=(float)i/steps;angle+=R(-.38f,.38f)*(1+depth*.2f);
                var next=point+new Vector2(MathF.Cos(angle),MathF.Sin(angle))*length/steps;
                Stamp(point,next,width*(1-t*.48f),width*(1-(t+1f/steps)*.48f),strength);
                if(depth<3&&(i==steps/3||i==steps*2/3))
                    Branch(next,angle+(i%2==0?1:-1)*R(.52f,1.24f),length*R(.36f,.62f),width*R(.43f,.62f),depth+1);
                point=next;
            }
        }
        for(int i=0;i<6;i++)Branch(new Vector2(R(0,n),R(0,n)),R(0,MathF.Tau),n*R(.48f,.91f),R(1.4f,3.2f),0);
        return result;
    }
    internal static byte[][] Build()
    {
        var output=new byte[Layers][];
        for(int layer=0;layer<Layers;layer++)
        {
            int n=Resolution,seed=73+layer*97,family=layer%Families,variant=layer/Families;
            var heights=new float[n*n];var shades=new float[n*n];var masks=new float[n*n];var vascular=family==2?VesselNetwork(n,seed):Array.Empty<float>();
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float u=(x+.5f)/n,v=(y+.5f)/n;
                float broad=Noise(u,v,5,5,seed),medium=Noise(u,v,13,11,seed+3),fine=Noise(u,v,43,47,seed+6);
                float dx=(medium-.5f)*.035f,dy=(broad-.5f)*.045f;
                float h=0,shade=.5f,mask=0;
                if(family==0) // folded leathery skin
                {
                    var cells=Cells(u+dx*2.4f,v+dy*2.0f,variant==0?9:14,variant==0?15:10,seed);
                    float region=S(.26f,.70f,Noise(u,v,5,3,seed+31));
                    float creases=(1-S(.02f,.16f,cells.Edge))*(.20f+.65f*region);
                    // Long bundles taper through a slow longitudinal field;
                    // domain warping lets them bend and join. Cell borders
                    // only interrupt a few junctions, rather than making a
                    // large polygonal crack network resemble broken stone.
                    float bundle=Noise(u+dy*2.1f,v+dx*.75f,variant==0?10:14,3,seed+43);
                    float fold=Fold(bundle,.17f+.13f*region);
                    float furrow=(1-S(.02f,.08f,MathF.Abs(bundle-.26f)))*(.40f+.60f*region);
                    h=.22f*broad+.08f*medium+.024f*fine+.32f*fold*(.30f+.70f*region)-.12f*furrow-.038f*creases;
                    shade=.34f+.24f*broad+.23f*fold*(.50f+.50f*region)+.07f*medium-.18f*furrow-.045f*creases;
                    mask=Sat(furrow*.86f+creases*.14f);
                }
                else if(family==1) // longitudinal bundled muscles and tendons
                {
                    // Variable-width fiber bundles, not evenly spaced ribbed hoses.
                    float warp=(Noise(u,v,5,3,seed)-.5f)*.20f;
                    float bundle=Noise(u+warp,v,variant==0?12:18,3,seed+41);
                    float cord=S(.25f,.76f,bundle);
                    float fibers=Noise(u+warp*.7f,v,43,7,seed+59);
                    float cross=Noise(u,v,6,13,seed+13);
                    float striations=Fold(fibers,.22f)*(.35f+.65f*cord);
                    h=.32f*cord+.11f*striations+.10f*cross+.22f*broad+.018f*fine;
                    shade=.24f+cord*.37f+broad*.24f+striations*.13f;mask=Sat(cord*.77f+striations*.30f);
                }
                else if(family==2) // thin sac membrane and vessels
                {
                    float veins=vascular[y*n+x];
                    float puckers=Fold(Noise(u+dx,v+dy,6,19,seed+37),.19f)*(1-S(.45f,.77f,broad));
                    float cloud=Noise(u+dx*.6f,v+dy*.8f,3,4,seed+71);
                    // The vessel mask remains a connected branching graph.
                    // Keep its pigment mostly out of the cloudy fluid channel:
                    // darkening it twice made vessels resemble surface ink.
                    h=.17f*broad+.048f*medium+.030f*veins+.032f*puckers+.005f*fine;
                    shade=.35f+broad*.27f+cloud*.17f-veins*.045f+puckers*.030f;mask=veins;
                }
                else if(family==3) // raised pustule islands with collars
                {
                    var cells=Cells(u+dx*1.4f,v+dy*1.4f,variant==0?10:17,variant==0?13:14,seed);
                    float radius=.20f+.26f*cells.Type;
                    float dome=1-S(radius*.16f,radius,cells.Near);
                    float collar=S(radius*.68f,radius,cells.Near)*(1-S(radius,radius*1.55f,cells.Near));
                    float cluster=S(.31f,.58f,broad)*S(.10f,.33f,cells.Type);
                    h=.22f*broad+.10f*medium+.62f*dome*cluster-.085f*collar*cluster;
                    shade=.32f+.25f*broad+.38f*dome*cluster-.25f*collar*cluster;mask=dome*cluster;
                }
                else if(family==4) // pitted tissue; holes below geometry scale
                {
                    // A sparse, irregular larger pore family. Distinct fine
                    // micropores are authored separately below.
                    var cells=Cells(u+dx*3.1f,v+dy*2.6f,variant==0?6:9,variant==0?8:11,seed);
                    float radius=.20f+.25f*cells.Type;
                    float cluster=S(.16f,.58f,broad)*S(.08f,.31f,cells.Type);
                    float pit=(1-S(radius*.55f,radius,cells.Near))*cluster;
                    float rim=S(radius*.71f,radius,cells.Near)*(1-S(radius,radius*1.45f,cells.Near))*cluster;
                    h=.24f*broad+.10f*medium-.48f*pit+.26f*rim+.018f*fine;
                    shade=.40f+.34f*broad-.60f*pit+.21f*rim;mask=pit;
                }
                else if(family==5) // directional cartilage ridges, scar tissue
                {
                    float ribs=Fold(Noise(u+dx*1.9f,v+dy*1.6f,variant==0?4:6,19,seed+41),.23f);
                    var cells=Cells(u+dx,v+dy,12,18,seed);
                    float creases=1-S(.02f,.17f,cells.Edge);
                    h=.27f*broad+.31f*ribs-.16f*creases+.035f*fine;
                    shade=.31f+.30f*ribs+.25f*broad-.18f*creases;mask=ribs;
                }
                else if(family==6) // wet interior tissue: broad mucosal folds, no outer-skin pores
                {
                    float folds=Fold(Noise(u+dx*2.4f,v+dy*1.6f,5,variant==0?11:16,seed+29),.25f);
                    float channels=Noise(u,v,8,12,seed+17);
                    h=.24f*broad+.37f*folds+.065f*channels;
                    shade=.21f+.34f*broad+.31f*folds;mask=folds;
                }
                else if(family==7) // puckered, interwoven fibrotic skin and fusion scars
                {
                    var cells=Cells(u+dx*2.5f,v+dy*2.2f,8,11,seed);
                    float crease=1-S(.024f,.16f,cells.Edge);
                    float longitudinal=Fold(Noise(u+dx*2,v+dy,16,4,seed+13),.20f);
                    float cross=Fold(Noise(u+dx,v+dy*2,5,21,seed+19),.18f);
                    float islands=S(.19f,.72f,broad);
                    h=.28f*broad+.10f*medium+(.24f*longitudinal+.095f*cross)*islands-.12f*crease+.022f*fine;
                    shade=.33f+.29f*broad+.18f*longitudinal+.07f*cross-.16f*crease;mask=crease;
                }
                else if(family==8) // fine spongy pores, concentrated in patches
                {
                    var cells=Cells(u+dx*1.1f,v+dy*.9f,variant==0?28:39,variant==0?32:35,seed);
                    float radius=.13f+.19f*cells.Type;
                    float island=S(.29f,.58f,Noise(u,v,5,7,seed+11));
                    float pit=(1-S(radius*.53f,radius,cells.Near))*island;
                    h=.21f*broad+.09f*medium-.27f*pit+.019f*fine;
                    shade=.36f+.42f*broad-.52f*pit;mask=pit;
                }
                else if(family==9) // pooled mucus and descending liquid rivulets
                {
                    float bend=(Noise(u,v,5,5,seed+7)-.5f)*.11f;
                    float channel=Noise(u+bend,v,variant==0?21:13,4,seed+41);
                    float trails=Fold(channel,.10f+.06f*broad)*S(.28f,.68f,Noise(u,v,6,8,seed+73));
                    float pools=S(.49f,.77f,broad)*S(.20f,.64f,medium);
                    float film=Sat(Math.Max(trails*.96f,pools*.92f));
                    // Thin liquid follows the substrate; it should not
                    // contribute another inflated bump layer of its own.
                    // Broken rivulets join irregular pools, leaving exposed
                    // tissue between them rather than a uniform lacquer.
                    h=.022f*medium+.045f*film+.003f*fine;
                    shade=.22f+.27f*broad+.39f*film;mask=film;
                }
                else // large irregular bruises and cloudy subdermal pigmentation
                {
                    float islands=Noise(u+dx*2,v+dy*2,variant==0?5:8,variant==0?7:5,seed+17);
                    float cloud=Noise(u+dx*3.4f,v+dy*2.3f,3,4,seed+23);
                    float clusters=S(.39f,.73f,cloud);
                    var granules=Cells(u+dx*1.7f,v+dy*1.5f,variant==0?13:17,variant==0?19:15,seed+43);
                    float mottle=(1-S(.14f,.52f,granules.Near))*(.30f+.70f*medium)*clusters;
                    float bruise=S(.45f,.78f,islands)*(.38f+.62f*clusters);
                    // Diffuse clustered inclusions belong below the surface.
                    // They change pigment, never the surface height, so the
                    // mottling remains soft beneath smooth wet highlights.
                    h=.08f*broad+.025f*medium;
                    shade=.27f+.47f*islands+.15f*cloud+.13f*mottle-.08f*bruise;
                    mask=Sat(bruise+mottle*.20f);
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

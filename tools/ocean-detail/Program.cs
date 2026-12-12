using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

// Original periodic ocean data. Run from the repository root:
// dotnet run --project tools/ocean-detail -- materials/ocean_detail.png
// Runtime samples the committed texture; there is no per-frame generation.
const int size=512;
const double tau=Math.PI*2;
string output=args.Length==1?Path.GetFullPath(args[0]):
    throw new ArgumentException("Supply the output PNG path.");
var random=new Random(73921);
var modes=new List<(int X,int Y,double A,double Phase)>();
var occupied=new HashSet<(int,int)>();
while(modes.Count<72)
{
    double k=Math.Exp(Math.Log(3)+random.NextDouble()*Math.Log(35d/3));
    // A dominant wind direction with an independently distributed crossing
    // component. Integer frequencies make both the value and slope periodic.
    double angle=.59+(random.NextDouble()-.5)*1.25;
    if(modes.Count%5==0)angle+=1.1;
    int x=(int)Math.Round(Math.Cos(angle)*k),y=(int)Math.Round(Math.Sin(angle)*k);
    if(!occupied.Add((x,y)))continue;
    k=Math.Sqrt(x*x+y*y);
    double band=Math.Exp(-.5*Math.Pow(Math.Log(k/10)/.67,2));
    modes.Add((x,y,band*(.65+.7*random.NextDouble())/k,random.NextDouble()*tau));
}

static uint Hash(int x,int y,uint salt)
{
    uint v=unchecked((uint)x*0x9e3779b9u+(uint)y*0x85ebca6bu+salt);
    v^=v>>16;v*=0x7feb352du;v^=v>>15;v*=0x846ca68bu;return v^(v>>16);
}
static double Smooth(double a,double b,double x)
{
    double t=Math.Clamp((x-a)/(b-a),0,1);return t*t*(3-2*t);
}
static double Noise(double u,double v,int cells,uint seed)
{
    double x=u*cells,y=v*cells;
    int ix=(int)Math.Floor(x),iy=(int)Math.Floor(y);
    double fx=x-ix,fy=y-iy;
    // Quintic interpolation prevents visible grid derivatives in foam.
    fx=fx*fx*fx*(fx*(fx*6-15)+10);fy=fy*fy*fy*(fy*(fy*6-15)+10);
    double At(int a,int b)=>Hash((a%cells+cells)%cells,(b%cells+cells)%cells,seed)/(double)uint.MaxValue;
    double lower=At(ix,iy)*(1-fx)+At(ix+1,iy)*fx;
    double upper=At(ix,iy+1)*(1-fx)+At(ix+1,iy+1)*fx;
    return lower*(1-fy)+upper*fy;
}
(double X,double Y,double Foam,double Group) Sample(double u,double v)
{
    double sx=0,sy=0;
    foreach(var mode in modes)
    {
        double c=Math.Cos(tau*(mode.X*u+mode.Y*v)+mode.Phase)*mode.A;
        sx+=mode.X*c;sy+=mode.Y*c;
    }
    // Foam is a smooth patch field with irregular holes. It does not use
    // Voronoi edges, ridged noise, or the old full-surface cellular network.
    double warpU=u+.065*(Noise(u,v,4,91)-.5);
    double warpV=v+.055*(Noise(u,v,5,218)-.5);
    double cover=.52*Noise(warpU,warpV,7,412)+.29*Noise(warpU,warpV,15,772)
        +.14*Noise(warpU,warpV,31,491)+.05*Noise(warpU,warpV,57,376);
    double foam=.08+.84*Smooth(.29,.70,cover);
    double group=.12+.76*Smooth(.23,.78,.63*Noise(u,v,3,821)+.37*Noise(u,v,6,142));
    return(sx,sy,foam,group);
}

var samples=new (double X,double Y,double Foam,double Group)[size*size];
double sumX=0,sumY=0,squareX=0,squareY=0;
for(int y=0;y<size;y++)for(int x=0;x<size;x++)
{
    var s=Sample((x+.5)/size,(y+.5)/size);samples[y*size+x]=s;
    sumX+=s.X;sumY+=s.Y;squareX+=s.X*s.X;squareY+=s.Y*s.Y;
}
double meanX=sumX/samples.Length,meanY=sumY/samples.Length;
double slopeScale=.16/Math.Sqrt(Math.Max(squareX/samples.Length-meanX*meanX,
    squareY/samples.Length-meanY*meanY));
byte Pack(double v)=>(byte)Math.Clamp((int)Math.Round(v*255),0,255);
var pixels=new byte[size*size*4];
for(int i=0;i<samples.Length;i++)
{
    var s=samples[i];
    pixels[i*4]=Pack(.5+(s.X-meanX)*slopeScale);pixels[i*4+1]=Pack(.5+(s.Y-meanY)*slopeScale);
    pixels[i*4+2]=Pack(s.Foam);pixels[i*4+3]=Pack(s.Group);
}

// Reject a seam, broken/constant channel, clipped normal field or excessive
// texel-scale variation before the committed asset can be replaced.
double maxSeam=0;
for(int i=0;i<43;i++)
{
    double p=i/43d;
    var a=Sample(0,p);var b=Sample(1,p);var c=Sample(p,0);var d=Sample(p,1);
    foreach(double delta in new[]{a.X-b.X,a.Y-b.Y,a.Foam-b.Foam,a.Group-b.Group,
        c.X-d.X,c.Y-d.Y,c.Foam-d.Foam,c.Group-d.Group})maxSeam=Math.Max(maxSeam,Math.Abs(delta));
}
if(maxSeam>1e-9)throw new InvalidOperationException($"Periodic seam: {maxSeam}");
for(int channel=0;channel<4;channel++)
{
    double sum=0,squared=0,gradient=0;int clipped=0;
    for(int y=0;y<size;y++)for(int x=0;x<size;x++)
    {
        double v=pixels[(y*size+x)*4+channel]/255d;
        double right=pixels[(y*size+(x+1)%size)*4+channel]/255d;
        double below=pixels[(((y+1)%size)*size+x)*4+channel]/255d;
        sum+=v;squared+=v*v;gradient+=(right-v)*(right-v)+(below-v)*(below-v);
        if(v<=0||v>=1)clipped++;
    }
    double mean=sum/samples.Length,variance=squared/samples.Length-mean*mean;
    double rmsGradient=Math.Sqrt(gradient/(samples.Length*2));
    if(variance<.005||rmsGradient>.06||clipped>samples.Length/100)
        throw new InvalidOperationException($"Channel {channel} invalid: variance={variance},gradient={rmsGradient},clipped={clipped}");
    Console.WriteLine($"channel {channel}: mean={mean:F5},variance={variance:F5},adjacent_rms={rmsGradient:F5},clipped={clipped}");
}

using var bytes=new MemoryStream();
bytes.Write(new byte[]{137,80,78,71,13,10,26,10});
static void WriteChunk(Stream target,string tag,byte[] data)
{
    byte[] type=Encoding.ASCII.GetBytes(tag);Span<byte> word=stackalloc byte[4];
    BinaryPrimitives.WriteInt32BigEndian(word,data.Length);target.Write(word);target.Write(type);target.Write(data);
    uint crc=0xffffffff;
    foreach(byte b in type.Concat(data))
    {
        crc^=b;for(int i=0;i<8;i++)crc=(crc&1)!=0?0xedb88320u^(crc>>1):crc>>1;
    }
    BinaryPrimitives.WriteUInt32BigEndian(word,crc^0xffffffff);target.Write(word);
}
byte[] header=new byte[13];
BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(0),size);BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4),size);
header[8]=8;header[9]=6;
WriteChunk(bytes,"IHDR",header);
using(var compressed=new MemoryStream())
{
    using(var z=new ZLibStream(compressed,CompressionLevel.SmallestSize,true))
        for(int y=0;y<size;y++)
        {z.WriteByte(0);z.Write(pixels,y*size*4,size*4);}
    WriteChunk(bytes,"IDAT",compressed.ToArray());
}
WriteChunk(bytes,"IEND",Array.Empty<byte>());
Directory.CreateDirectory(Path.GetDirectoryName(output)!);
File.WriteAllBytes(output,bytes.ToArray());
Console.WriteLine($"Wrote {size}x{size} RGBA, {bytes.Length} bytes, seam error {maxSeam:E2}");
Console.WriteLine(Convert.ToHexString(SHA256.HashData(bytes.ToArray())).ToLowerInvariant());

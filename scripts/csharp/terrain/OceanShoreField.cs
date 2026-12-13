using Godot;
using System;

namespace PredatorIsle.Terrain;

/// <summary>
/// A bounded, world-aligned coast field made only from already published ground.
/// R is mean water depth, G is signed shore distance (negative connected sea, positive connected beach; 64 is blocked), B is retained
/// wetness, A is valid coverage. No terrain generation or physics query is used.
/// </summary>
internal sealed class OceanShoreField
{
    internal const int Side=81;
    internal const float Step=2f;
    internal const float Span=(Side-1)*Step;
    internal const float MaximumRunupHeight=.85f;
    internal const float MaximumRunupDistance=6f;
    internal const float DryingSeconds=18f;
    private const int Count=Side*Side;
    private readonly float[] values=new float[Count*4];
    private readonly float[] previousWetness=new float[Count];
    private readonly int[] queue=new int[Count];
    private readonly float[] shoreDistances=new float[Count];
    private readonly byte[] shoreClasses=new byte[Count];
    private readonly byte[] bytes=new byte[Count*4*sizeof(float)];
    internal Vector2 Origin{get;private set;}=Vector2.Inf;
    internal int Samples{get;private set;}
    internal int ConnectedLand{get;private set;}
    internal bool FilmActive{get;private set;}
    internal ReadOnlySpan<float> Values=>values;
    internal byte[] Bytes=>bytes;

    // Chunk materials may be duplicated for portal/material payloads. Keeping
    // the moving origin and admission state in the shared image means these
    // copies follow a recentered field without walking every rendered chunk.
    internal void SetEnabled(bool enabled)
    {
        FilmActive=false;
        values[0]=Origin.X;values[1]=Origin.Y;values[2]=0;values[3]=enabled?1:0;
        Buffer.BlockCopy(values,0,bytes,0,bytes.Length);
    }

    // The spare header channel advertises the actual moving-water draw to
    // copied beach materials. No per-chunk material traversal is needed.
    internal bool SetFilmActive(bool active)
    {
        active=active&&values[3]>.5f;
        if(FilmActive==active)return false;
        FilmActive=active;values[2]=active?1f:0f;
        Buffer.BlockCopy(values,0,bytes,0,4*sizeof(float));return true;
    }
    internal bool HasRunupNear(Vector2 focus,float radius)
    {
        if(!Origin.IsFinite()||ConnectedLand==0)return false;
        Vector2 grid=(focus-Origin)/Step;
        int x0=Math.Max(0,(int)MathF.Floor(grid.X-radius/Step)),x1=Math.Min(Side-1,(int)MathF.Ceiling(grid.X+radius/Step));
        int z0=Math.Max(0,(int)MathF.Floor(grid.Y-radius/Step)),z1=Math.Min(Side-1,(int)MathF.Ceiling(grid.Y+radius/Step));
        for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
        {
            if(x==0&&z==0)continue;
            int i=(x+z*Side)*4;
            if(values[i+3]>.99f&&values[i]<=.025f&&values[i]>=-MaximumRunupHeight&&
                values[i+1]>=0&&values[i+1]<MaximumRunupDistance&&
                (Origin+new Vector2(x,z)*Step).DistanceSquaredTo(focus)<=radius*radius)return true;
        }
        return false;
    }

    // GPU parity: the spatial phase derivative is strictly smaller than
    // the shoreward .10 cycles/m term (max norm of the eight sign-corner
    // gradients is .06691 cycles/m, so the analytic approach is <42 degrees).
    // Wave fronts cannot travel sideways
    // or backwards, and the angle is bounded to 45 degrees.
    private static readonly Vector2 PhaseA=new(.043f,.031f),PhaseB=new(-.028f,.047f),PhaseC=new(.072f,-.052f);
    internal static float PhaseOffset(Vector2 p)=>.90f*MathF.Sin(p.Dot(PhaseA))+
        .58f*MathF.Sin(p.Dot(PhaseB))+.16f*MathF.Sin(p.Dot(PhaseC));
    internal static Vector2 PhaseGradient(Vector2 p)=>.90f*MathF.Cos(p.Dot(PhaseA))*PhaseA+
        .58f*MathF.Cos(p.Dot(PhaseB))*PhaseB+.16f*MathF.Cos(p.Dot(PhaseC))*PhaseC;
    internal static Vector2 Approach(Vector2 p,Vector2 shoreward)
    {
        Vector2 normal=shoreward.Normalized();
        Vector2 direction=normal*.10f-PhaseGradient(p);
        Vector2 tangent=new(normal.Y,-normal.X);
        float forward=Math.Max(direction.Dot(normal),.001f);
        return (normal*forward+tangent*Math.Clamp(direction.Dot(tangent),-forward,forward)).Normalized();
    }
    internal static float RunupReach(Vector2 point,float time)
    {
        float phase=time*.155f+PhaseOffset(point);
        phase-=MathF.Floor(phase);
        float front=phase<.34f?Smooth(0,.34f,phase):1-Smooth(.34f,1,phase);
        float group=.5f+.29f*MathF.Sin(point.Dot(new Vector2(.031f,.019f))-time*.061f)
            +.21f*MathF.Sin(point.Dot(new Vector2(-.047f,.028f))+time*.043f);
        return front*(1.6f+3.2f*group);
    }
    internal static float WaveFade(float depth)=>Smooth(.08f,2.8f,depth);
    private static float Smooth(float from,float to,float v)
    {float t=Math.Clamp((v-from)/(to-from),0,1);return t*t*(3-2*t);}

    internal void Rebuild(Vector2 focus,float sea,float time,float elapsed,
        Func<Vector2,float?> heightAt,Func<Vector2,bool> blocked)
    {
        Samples=ConnectedLand=0;
        if(!focus.IsFinite()||!float.IsFinite(sea)||!float.IsFinite(time))return;
        Vector2 next=(focus/Step).Floor()*Step-Vector2.One*(Span*.5f);
        int shiftX=Origin.IsFinite()?(int)MathF.Round((next.X-Origin.X)/Step):Side;
        int shiftZ=Origin.IsFinite()?(int)MathF.Round((next.Y-Origin.Y)/Step):Side;
        float decay=MathF.Exp(-Math.Clamp(float.IsFinite(elapsed)?elapsed:0,0,3600)/DryingSeconds);
        for(int z=0;z<Side;z++)for(int x=0;x<Side;x++)
        {
            int oldX=x+shiftX,oldZ=z+shiftZ;
            previousWetness[x+z*Side]=oldX>=0&&oldX<Side&&oldZ>=0&&oldZ<Side&&(oldX!=0||oldZ!=0)
                ?values[(oldX+oldZ*Side)*4+2]*decay:0;
        }
        Origin=next;
        int tail=0;
        for(int z=0;z<Side;z++)for(int x=0;x<Side;x++)
        {
            int cell=x+z*Side,index=cell*4;
            Vector2 point=Origin+new Vector2(x,z)*Step;
            float? height=null;
            if(!blocked(point)){Samples++;height=heightAt(point);}
            bool valid=height is {} h&&float.IsFinite(h);
            float depth=valid?Math.Clamp(sea-height!.Value,-128,128):80;
            values[index]=depth;values[index+1]=64;values[index+2]=0;values[index+3]=valid?1:0;
        }
        // Only underwater cells connected to the edge of available ground
        // are sea. Seeding every negative-elevation sample would resurrect
        // the exact isolated water pockets this field is intended to remove.
        for(int z=0;z<Side;z++)for(int x=0;x<Side;x++)
        {
            int cell=x+z*Side,index=cell*4;
            if(values[index+3]<.5f||values[index]<=.025f)continue;
            bool edge=x==0||z==0||x==Side-1||z==Side-1||
                values[(cell-1)*4+3]<.5f||values[(cell+1)*4+3]<.5f||
                values[(cell-Side)*4+3]<.5f||values[(cell+Side)*4+3]<.5f;
            if(edge){values[index+1]=0;queue[tail++]=cell;}
        }
        for(int head=0;head<tail;head++)
        {
            int cell=queue[head],x=cell%Side,z=cell/Side;
            void VisitSea(int other)
            {
                int i=other*4;
                if(values[i+3]<.5f||values[i]<=.025f||values[i+1]<64)return;
                values[i+1]=0;queue[tail++]=other;
            }
            if(x>0)VisitSea(cell-1);if(x+1<Side)VisitSea(cell+1);
            if(z>0)VisitSea(cell-Side);if(z+1<Side)VisitSea(cell+Side);
        }
        // Flood only through gently rising low beach. A depression behind a
        // berm, missing tile or cave exclusion cannot be painted as runup.
        for(int head=0;head<tail;head++)
        {
            int cell=queue[head],x=cell%Side,z=cell/Side;
            float distance=values[cell*4+1];
            if(distance>=MaximumRunupDistance)continue;
            void Visit(int other)
            {
                int i=other*4;
                if(values[i+3]<.5f||values[i+1]<64||values[i]<-MaximumRunupHeight)return;
                // Rise bound also prevents foam from climbing the vertical
                // sides of coastal rocks that happen to be below .85m.
                if(values[cell*4]-values[i]>Step*.42f)return;
                values[i+1]=distance+Step;queue[tail++]=other;ConnectedLand++;
            }
            if(x>0)Visit(cell-1);if(x+1<Side)Visit(cell+1);
            if(z>0)Visit(cell-Side);if(z+1<Side)Visit(cell+Side);
        }
        ResolveSignedShoreDistance();
        for(int z=0;z<Side;z++)for(int x=0;x<Side;x++)
        {
            int cell=x+z*Side,index=cell*4;
            if(values[index+3]<.5f||values[index+1]>MaximumRunupDistance)continue;
            float front=RunupReach(Origin+new Vector2(x,z)*Step,time);
            float wet=1-Smooth(front-.25f,front+.65f,values[index+1]);
            values[index+2]=Math.Max(wet,previousWetness[cell]);
        }
        SetEnabled(true);
    }

    // Two bounded chamfer sweeps after the original flood. Seed the
    // coastline at the interpolated zero-depth crossing, not grid centers.
    // This removes Manhattan-shaped swash stripes without changing which
    // depressions or dry land are connected or doing additional height reads.
    private void ResolveSignedShoreDistance()
    {
        for(int cell=0;cell<Count;cell++)
        {
            int i=cell*4;
            shoreClasses[cell]=values[i+3]<.5f||values[i+1]>MaximumRunupDistance?(byte)0:
                values[i+1]==0?(byte)1:(byte)2;
            shoreDistances[cell]=64f;
        }
        for(int z=0;z<Side;z++)for(int x=0;x<Side;x++)
        {
            int cell=x+z*Side;
            byte kind=shoreClasses[cell];if(kind==0)continue;
            float depth=values[cell*4];
            void Seed(int other)
            {
                if(shoreClasses[other]==0||shoreClasses[other]==kind)return;
                float d=values[other*4];
                float fraction=Math.Clamp(Math.Abs(depth)/Math.Max(Math.Abs(depth-d),.0001f),0,1);
                shoreDistances[cell]=Math.Min(shoreDistances[cell],Step*fraction);
            }
            if(x>0)Seed(cell-1);if(x+1<Side)Seed(cell+1);
            if(z>0)Seed(cell-Side);if(z+1<Side)Seed(cell+Side);
        }
        for(int pass=0;pass<2;pass++)
        {
            int sign=pass==0?1:-1;
            for(int zi=0;zi<Side;zi++)for(int xi=0;xi<Side;xi++)
            {
                int z=pass==0?zi:Side-1-zi,x=pass==0?xi:Side-1-xi;
                int cell=x+z*Side;byte kind=shoreClasses[cell];if(kind==0)continue;
                void Relax(int ox,int oz,float cost)
                {
                    if(ox<0||ox>=Side||oz<0||oz>=Side)return;
                    int other=ox+oz*Side;if(shoreClasses[other]!=kind)return;
                    // A diagonal cannot cut across an invalid/cave corner.
                    if(ox!=x&&oz!=z&&(shoreClasses[ox+z*Side]!=kind||shoreClasses[x+oz*Side]!=kind))return;
                    shoreDistances[cell]=Math.Min(shoreDistances[cell],shoreDistances[other]+cost);
                }
                Relax(x-sign,z,Step);Relax(x,z-sign,Step);
                Relax(x-sign,z-sign,Step*1.41421356f);Relax(x+sign,z-sign,Step*1.41421356f);
            }
        }
        for(int cell=0;cell<Count;cell++)
        {
            int i=cell*4;
            if(shoreClasses[cell]==1)values[i+1]=-shoreDistances[cell];
            else if(shoreClasses[cell]==2)values[i+1]=Math.Min(values[i+1],shoreDistances[cell]);
        }
    }
}

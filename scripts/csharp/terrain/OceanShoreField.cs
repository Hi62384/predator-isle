using Godot;
using System;

namespace PredatorIsle.Terrain;

/// <summary>
/// A bounded, world-aligned coast field made only from already published ground.
/// R is mean water depth, G is distance over low connected beach, B is retained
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
    private readonly byte[] bytes=new byte[Count*4*sizeof(float)];
    internal Vector2 Origin{get;private set;}=Vector2.Inf;
    internal int Samples{get;private set;}
    internal int ConnectedLand{get;private set;}
    internal ReadOnlySpan<float> Values=>values;
    internal byte[] Bytes=>bytes;

    // Chunk materials may be duplicated for portal/material payloads. Keeping
    // the moving origin and admission state in the shared image means these
    // copies follow a recentered field without walking every rendered chunk.
    internal void SetEnabled(bool enabled)
    {
        values[0]=Origin.X;values[1]=Origin.Y;values[2]=0;values[3]=enabled?1:0;
        Buffer.BlockCopy(values,0,bytes,0,bytes.Length);
    }

    internal static float RunupReach(Vector2 point,float time)
    {
        // Same continuous wave-group function as ocean_shore_field.gdshaderinc.
        // Advance is shorter than the retreat. Nearby sections travel together,
        // but a complete beach never receives one uniform sine contour.
        float phase=time*.155f+point.Dot(new Vector2(.0141f,.0093f))+
            .14f*MathF.Sin(point.Dot(new Vector2(.023f,-.031f)));
        phase-=MathF.Floor(phase);
        float front=phase<.34f?Smooth(0,.34f,phase):1-Smooth(.34f,1,phase);
        float group=.5f+.5f*MathF.Sin(point.Dot(new Vector2(.031f,.019f))-time*.061f);
        return front*(1.6f+2.6f*group);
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
            previousWetness[x+z*Side]=oldX>=0&&oldX<Side&&oldZ>=0&&oldZ<Side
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
}

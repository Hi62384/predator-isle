using Godot;
using System;

namespace PredatorIsle.Blobs;

/// <summary>Interpolate actual tissue mixtures, not numerical category IDs.
/// Two dominant families fit the existing vertex contract. All interpolation
/// weights are computed before selection, so opposite edges agree.</summary>
internal static class BlobMaterialMix
{
    internal readonly record struct Sample(Vector2 Primary,Vector2 Secondary);
    private static void Add(Span<float> weights,Vector2 primary,Vector2 secondary,float weight)
    {
        int a=Math.Clamp((int)primary.X,0,12),b=Math.Clamp((int)secondary.X,0,12);
        float blend=Math.Clamp(secondary.Y,0,1),w=Math.Max(0,weight);
        weights[a]+=w*(1-blend);weights[b]+=w*blend;
    }
    private static Sample Finish(Span<float> weights,float hydration)
    {
        int first=0,second=1;
        if(weights[second]>weights[first])(first,second)=(second,first);
        for(int i=2;i<weights.Length;i++)
        {
            if(weights[i]>weights[first]){second=first;first=i;}
            else if(weights[i]>weights[second])second=i;
        }
        float sum=weights[first]+weights[second];
        return new Sample(new Vector2(first,Math.Clamp(hydration,0,1)),
            new Vector2(weights[second]>.00001f?second:first,sum>.00001f?weights[second]/sum:0));
    }
    internal static Sample Triangle(Vector2 a,Vector2 a2,Vector2 b,Vector2 b2,Vector2 c,Vector2 c2,Vector3 w)
    {
        Span<float> weights=stackalloc float[13];weights.Clear();
        Add(weights,a,a2,w.X);Add(weights,b,b2,w.Y);Add(weights,c,c2,w.Z);
        return Finish(weights,a.Y*w.X+b.Y*w.Y+c.Y*w.Z);
    }
    internal static Sample Blend(Vector2 local,Vector2 local2,Vector2 host,Vector2 host2,float amount)
    {
        amount=Math.Clamp(amount,0,1);
        Span<float> weights=stackalloc float[13];weights.Clear();
        Add(weights,local,local2,1-amount);Add(weights,host,host2,amount);
        return Finish(weights,Mathf.Lerp(local.Y,host.Y,amount));
    }
}

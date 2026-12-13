using Godot;
using System;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>Broad, non-overlapping anatomical territories. The existing
/// morphology still chooses the feature families; this places the features
/// in related clusters instead of a random whole-body scatter.</summary>
internal readonly struct BlobRegionalComposition
{
    private readonly float azimuth,tilt;
    private readonly bool active;
    internal BlobRegionalComposition(D dna)
    {
        var c=dna["controls"].AsGodotDictionary();
        string profile=dna["profile"].AsString();
        active=profile!="smooth_mimic"&&!dna["explicit_roll"].AsBool()&&
            c["combinations"].AsDouble()>.15&&c["diversity"].AsDouble()>.10;
        using var rng=new RandomNumberGenerator{Seed=unchecked((ulong)dna["seed"].AsInt64()*2654435761UL+73129UL)};
        azimuth=rng.RandfRange(0,MathF.Tau);tilt=rng.RandfRange(-.27f,.31f);
    }
    internal bool Active=>active;
    internal Vector3 Direction(Vector3 original,int family,int index,int count)
    {
        if(!active)return original;
        // A sac-dominated sector, a separate porous sector, and varied
        // transitional folds. The azimuth is not tied to the camera.
        float angle=azimuth+(family==0?0:family==1?2.43f:4.47f);
        float height=family==0?.08f+tilt:family==1?.40f+tilt*.55f:.02f-tilt;
        if(family==0&&count>=5&&index>=count/2){angle+=.79f;height-=.35f;}
        if(family==1&&index>0){angle+=index*.64f;height-=index*.18f;}
        float t=index*2.399963f;
        var normal=new Vector3(MathF.Cos(angle),height,MathF.Sin(angle)).Normalized();
        var side=Vector3.Up.Cross(normal).Normalized();var up=normal.Cross(side).Normalized();
        float spread=index==0?.13f:family==0?.47f:family==1?.24f:.39f;
        var offset=(side*MathF.Cos(t)+up*MathF.Sin(t))*spread;
        return (normal+offset+original*.19f).Normalized();
    }
}

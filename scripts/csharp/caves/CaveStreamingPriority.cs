using Godot;
using System;

namespace PredatorIsle.Caves;

/// <summary>One three-dimensional ordering shared by generation, readback and publication.</summary>
internal static class CaveStreamingPriority
{
    internal readonly record struct Rank(int Tier, double Distance, Vector3I Cell) : IComparable<Rank>
    {
        public int CompareTo(Rank other)
        {
            int order=Tier.CompareTo(other.Tier);
            if(order==0)order=Distance.CompareTo(other.Distance);
            if(order==0)order=Cell.X.CompareTo(other.Cell.X);
            if(order==0)order=Cell.Y.CompareTo(other.Cell.Y);
            return order==0?Cell.Z.CompareTo(other.Cell.Z):order;
        }
    }

    internal static Vector3I CellAt(Vector3 point)=>new(
        Mathf.FloorToInt(point.X/64),Mathf.FloorToInt(point.Y/64),Mathf.FloorToInt(point.Z/64));

    internal static double DistanceSquared(Vector3I key,Vector3 point)
    {
        if(!point.IsFinite())return double.PositiveInfinity;
        var low=(Vector3)key*64;
        return point.DistanceSquaredTo(point.Clamp(low,low+Vector3.One*64));
    }

    internal static Rank For(Vector3I key,Vector3 focus,Vector3 protectedPoint,Vector3 velocity,bool connected=true)
    {
        double distance=DistanceSquared(key,focus);
        double protectedDistance=DistanceSquared(key,protectedPoint);
        if(key==CellAt(focus)||protectedPoint.IsFinite()&&key==CellAt(protectedPoint))return new(0,distance,key);
        // These neighbours can be touched by the capsule before another plan
        // interval. They outrank every distant entrance or predicted cell.
        if(Math.Min(distance,protectedDistance)<=8*8)return new(1,distance,key);
        float speed=velocity.IsFinite()?velocity.Length():0;
        if(speed>1)
        {
            var lead=velocity.Normalized()*Math.Clamp(speed*1.5f,32,384);
            var center=(Vector3)key*64+Vector3.One*32;
            float along=Math.Clamp((center-focus).Dot(lead)/lead.LengthSquared(),0,1);
            double corridor=DistanceSquared(key,focus+lead*along);
            if(connected&&along>0&&corridor<=40*40)
                return new(2,distance*.35+corridor+along*32,key);
        }
        return new(connected?3:4,distance,key);
    }
}

/// <summary>Predicts vertical as well as horizontal travel, without carrying an old heading through a teleport or reversal.</summary>
internal sealed class CaveMotionPrediction
{
    private Vector3 previous=Vector3.Inf;
    private ulong previousUsec;
    internal Vector3 Velocity {get;private set;}
    internal bool Teleported {get;private set;}
    internal void Update(Vector3 point,ulong now)
    {
        Teleported=false;
        if(!point.IsFinite()){Reset();return;}
        if(previous.IsFinite()&&now>previousUsec)
        {
            double seconds=(now-previousUsec)/1_000_000.0;
            var travel=point-previous;
            if(seconds>.5||travel.Length()>Math.Max(128,Velocity.Length()*(float)seconds*3+32))
            {Velocity=Vector3.Zero;Teleported=true;}
            else
            {
                var measured=travel/(float)Math.Max(seconds,.0001);
                // Reversals should prefetch the new branch on this frame,
                // rather than slowly unwinding the previous direction.
                if(measured.Dot(Velocity)<0)Velocity=measured.LimitLength(512);
                else Velocity=Velocity.Lerp(measured.LimitLength(512),1-Mathf.Exp(-(float)seconds*8));
            }
        }
        previous=point;previousUsec=now;
    }
    internal void Reset(){previous=Vector3.Inf;previousUsec=0;Velocity=Vector3.Zero;Teleported=false;}
}

using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Caves;

/// <summary>
/// Plan curved, level reaches around grade-limited ramps. Overlapping finite
/// support strips on a bend at a changing grade caused the former solver to
/// reject almost all nonstraight paths. Put slope changes in aligned runs,
/// instead of weakening the exact support admission or collision assertions.
/// </summary>
internal static class CaveNaturalRouting
{
    internal sealed record Plan(Vector2[] Stations,double FlatStart,double FlatEnd);

    internal static Vector2 PassageSize(Vector3 a,Vector3 b,long seed,double width,double height)
    {
        var p=(a+b)*.5f;
        double H(long salt)=>CaveGeology.Hash((long)Math.Floor(p.X),(long)Math.Floor(p.Y),(long)Math.Floor(p.Z),unchecked(seed+salt));
        double form=H(92041),variation=H(92042);
        // This is the guaranteed core, not the final width or ceiling.
        // A 2m production extraction must still resolve the solid floor and
        // an air interval at arbitrary grid phases. True 1.5–3m passages
        // require a conforming finer lattice, not simply smaller radii.
        double w=form<.20?2.9+variation*.25:form<.75?3.0+variation*.65:
            form<.91?4.0+variation*1.4:3.0+variation*.6;
        double h=form<.20?3.8+variation*.20:form<.91?3.8+variation*.55:5.0+variation*1.0;
        return new Vector2((float)Math.Min(width,w),(float)Math.Min(height,h));
    }

    internal static Plan? Create(Vector2 start,Vector2 end,double startY,double endY,double width,
        double grade,double flatRadius,long seed)
    {
        double length=start.DistanceTo(end);
        if(!double.IsFinite(length)||length<85||grade<=0)return null;
        double dy=Math.Abs(endY-startY);
        var axis=(end-start).Normalized();var side=axis.Orthogonal();
        var stations=new List<Vector2>{start};
        double H(int salt)=>CaveGeology.Hash((long)Math.Floor(start.X),(long)Math.Floor(startY),
            (long)Math.Floor(start.Y),unchecked(seed+salt*104729L));
        double Along(double t)=>t*t*(3-2*t);
        void Band(double x0,double x1,double amplitude,double peak)
        {
            double run=x1-x0;
            // The extra samples bound the physical chord length even in a
            // lateral bend. Compute from a local origin in double precision.
            int count=Math.Max(2,(int)Math.Ceiling((run+2*Math.Abs(amplitude))/5.5));
            for(int i=1;i<=count;i++)
            {
                double t=(double)i/count;
                double bump=t<=peak?Along(t/peak):Along((1-t)/(1-peak));
                double x=x0+run*t,lateral=amplitude*bump;
                stations.Add(new Vector2((float)(start.X+axis.X*x+side.X*lateral),
                    (float)(start.Y+axis.Y*x+side.Y*lateral)));
            }
        }
        double Amp(double run,int salt,double direction)=>direction*Math.Min(24,run*(.19+.10*H(salt)));
        double sign=H(1)<.5?-1:1;
        if(dy<.015)
        {
            // Level routes can meander for their whole length. Unequal,
            // asymmetric lobes are generated rather than a periodic sine.
            int bands=length>=185?3:2;
            double x=0;
            for(int i=0;i<bands;i++)
            {
                double next=i==bands-1?length:length*(i+1.0+(H(20+i)-.5)*.35)/bands;
                Band(x,next,Amp(next-x,30+i,(i%2==0?sign:-sign)),.30+.40*H(40+i));x=next;
            }
            stations[^1]=end;
            return new Plan(stations.ToArray(),flatRadius,flatRadius);
        }
        // Allow both bends to be fully level, with a flat transition halo
        // before the central straight ramp starts to descend/ascend.
        double halo=Math.Max(2*width+6,8);
        double required=dy/grade*1.10+2*halo+10;
        double bend=Math.Min(length*.25,(length-required)*.5);
        if(bend<20)return null;
        Band(0,bend,Amp(bend,50,sign),.32+.36*H(51));
        int beginRamp=stations.Count-1;
        Band(bend,length-bend,0,.5);
        int endRamp=stations.Count-1;
        Band(length-bend,length,Amp(bend,60,H(61)<.65?-sign:sign),.29+.42*H(62));
        stations[^1]=end;
        double Distance(int from,int to)
        {
            double total=0;
            for(int i=from+1;i<=to;i++)total+=stations[i-1].DistanceTo(stations[i]);
            return total;
        }
        double flatStart=Math.Max(flatRadius,Distance(0,beginRamp)+halo);
        double flatEnd=Math.Max(flatRadius,Distance(endRamp,stations.Count-1)+halo);
        double total=Distance(0,stations.Count-1);
        if(total-flatStart-flatEnd<dy/grade+2)return null;
        return new Plan(stations.ToArray(),flatStart,flatEnd);
    }

    internal static double LateralDeparture(Vector3[] points)
    {
        if(points.Length<3)return 0;
        var start=new Vector2(points[0].X,points[0].Z);
        var end=new Vector2(points[^1].X,points[^1].Z);
        var axis=(end-start).Normalized().Orthogonal();
        double deviation=0;
        foreach(var p in points)
            deviation=Math.Max(deviation,Math.Abs((new Vector2(p.X,p.Z)-start).Dot(axis)));
        return deviation;
    }
}

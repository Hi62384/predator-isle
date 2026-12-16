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
        // Tight passages are preferentially level. Graded reaches retain
        // more conservative widths and floor clearance until the same
        // fine-grid collision proof can be extended to the steepest grades.
        // Low through-passages should dominate. Steeper walking grades keep
        // the existing clearance allowance, while the occasional gallery
        // remains wider. Sizes vary continuously rather than switching every
        // route into one of two identical tall corridor templates.
        bool tight=form<.58&&Math.Abs(a.Y-b.Y)<.015;
        double w=tight?1.35+variation*.40:form<.88?2.15+variation*.65:
            form<.97?3.35+variation*.95:2.75+variation*.85;
        double h=tight?2.35+variation*.48:form<.88?2.85+variation*.50:
            form<.97?3.60+variation*.65:4.25+variation*.75;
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
        double Amp(double run,int salt,double direction)=>direction*Math.Min(22,run*(.18+.13*H(salt)));
        double sign=H(1)<.5?-1:1;
        if(dy<.015)
        {
            // Level routes can meander for their whole length. Unequal,
            // asymmetric lobes are generated rather than a periodic sine.
            int bands=Math.Clamp((int)Math.Ceiling(length/(52+H(19)*32)),2,22);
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

    // A series of differently oriented fault reaches, each with its own
    // level landing and independently solved ramp. This replaces the very
    // long single central ramp where rock cover permits multiple bends.
    // The caller still checks every support intersection and cross-link.
    internal static Godot.Collections.Dictionary? FaultChain(RouteSolver solver,Vector2 start,Vector2 end,
        double startY,double endY,Vector2 size,double roof,double depth,double grade,double flatRadius,
        long seed,Callable surface,Func<Vector2,bool>? admitted=null)
    {
        double length=start.DistanceTo(end),dy=Math.Abs(endY-startY);
        if(length<130||dy<.015||grade<=0)return null;
        var axis=(end-start).Normalized();var side=axis.Orthogonal();
        double collar=Math.Max(2*size.X+5,9);
        int count=Math.Clamp((int)Math.Ceiling(length/86),2,14);
        while(count>1&&length-2*flatRadius-2*collar*(count-1)<dy/grade*1.58+12)count--;
        if(count<2)return null;
        var anchors=new Vector2[count+1];anchors[0]=start;anchors[^1]=end;
        double R(int salt)=>CaveGeology.Hash((long)Math.Floor(start.X),(long)Math.Floor(startY),
            (long)Math.Floor(start.Y),unchecked(seed+salt*104729L));
        double sign=R(820)<.5?-1:1;
        for(int i=1;i<count;i++)
        {
            double station=(i+(R(821+i)-.5)*.35)*length/count;
            float offset=(float)(sign*(i%2==0?-1:1)*Math.Min(31,length/count*(.18+.19*R(850+i))));
            anchors[i]=start+axis*(float)station+side*offset;
        }
        var runs=new double[count];double useful=0;
        for(int i=0;i<count;i++)
        {
            double first=i==0?flatRadius:collar,last=i==count-1?flatRadius:collar;
            runs[i]=anchors[i].DistanceTo(anchors[i+1])-first-last;
            if(runs[i]<12)return null;
            useful+=runs[i];
        }
        if(useful<dy/grade*1.50+4)return null;
        var points=new List<Vector3>();double progressed=0,minimumRoof=double.PositiveInfinity,maximumDepth=0,maximumGrade=0;
        for(int i=0;i<count;i++)
        {
            var a=anchors[i];var b=anchors[i+1];
            int segments=Math.Max(2,(int)Math.Ceiling(a.DistanceTo(b)/5.5));
            var stations=new Vector2[segments+1];
            for(int j=0;j<=segments;j++)
            {
                stations[j]=a.Lerp(b,j/(float)segments);
                if(admitted is not null&&!admitted(stations[j]))return null;
            }
            double low=startY+(endY-startY)*progressed/useful;
            progressed+=runs[i];
            double high=i==count-1?endY:startY+(endY-startY)*progressed/useful;
            // Share precisely represented endpoint heights between legs.
            low=(float)low;high=(float)high;
            var solved=solver.SolveWalking(stations,surface,size.X,size.Y,roof,depth,grade,
                low,high,Array.Empty<float>(),i==0?flatRadius:collar,i==count-1?flatRadius:collar);
            if(!solved["valid"].AsBool())return null;
            var trace=solved["points"].AsVector3Array();
            for(int j=i==0?0:1;j<trace.Length;j++)points.Add(trace[j]);
            minimumRoof=Math.Min(minimumRoof,solved["minimum_measured_roof_m"].AsDouble());
            maximumDepth=Math.Max(maximumDepth,solved["maximum_measured_depth_m"].AsDouble());
            maximumGrade=Math.Max(maximumGrade,solved["maximum_grade"].AsDouble());
        }
        var result=points.ToArray();
        return new Godot.Collections.Dictionary{["valid"]=true,["points"]=result,
            ["minimum_measured_roof_m"]=minimumRoof,["maximum_measured_depth_m"]=maximumDepth,
            ["maximum_grade"]=maximumGrade,["fault_reaches"]=count};
    }

    // Local straightness cannot be hidden by a single large detour across
    // an otherwise ruler-straight kilometre. Measure equal-distance windows
    // and their actual lateral departure from each chord.
    internal static (double Straight,double Measured) LocalStraightness(Vector3[] points)
    {
        if(points.Length<3)return (0,0);
        var sampled=new List<Vector3>{points[0]};
        double distance=0,next=5;
        for(int i=1;i<points.Length;i++)
        {
            var a=points[i-1];var b=points[i];
            double run=new Vector2(b.X-a.X,b.Z-a.Z).Length();
            if(run<.001)continue;
            while(next<=distance+run)
            {sampled.Add(a.Lerp(b,(float)((next-distance)/run)));next+=5;}
            distance+=run;
        }
        double straight=0,measured=0;
        for(int i=0;i+10<sampled.Count;i+=5)
        {
            var a=sampled[i];var b=sampled[i+10];
            var chord=new Vector2(b.X-a.X,b.Z-a.Z);
            if(chord.LengthSquared()<.01)continue;
            var side=chord.Normalized().Orthogonal();double departure=0;
            for(int j=i+1;j<i+10;j++)
                departure=Math.Max(departure,Math.Abs(new Vector2(sampled[j].X-a.X,sampled[j].Z-a.Z).Dot(side)));
            measured+=25;if(departure<1.5)straight+=25;
        }
        return (straight,measured);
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

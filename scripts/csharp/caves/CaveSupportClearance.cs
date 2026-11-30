using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Caves;

/// <summary>Admission for finite walking supports before they enter the cave
/// field. A graded polyline can still create a step when its own strips overlap
/// at different heights. Check the support envelope at capsule boundaries,
/// where its active set changes; continuous overlaps remain permitted.</summary>
internal static class CaveSupportClearance
{
    private readonly record struct Segment(double X,double Z,double Y,double Dx,double Dz,double Dy,double Length,
        double BeforeGrade,double AfterGrade)
    {
        internal double Along(double x,double z)=>((x-X)*Dx+(z-Z)*Dz)/(Length*Length);
        internal double Floor(double x,double z)
        {
            double t=Along(x,z);
            if(t<0&&double.IsFinite(BeforeGrade))return Y+t*Length*BeforeGrade;
            if(t>1&&double.IsFinite(AfterGrade))return Y+Dy+(t-1)*Length*AfterGrade;
            return Y+t*Dy;
        }
        internal double DistanceSquared(double x,double z)
        {
            double t=Math.Clamp(Along(x,z),0,1),px=x-X-Dx*t,pz=z-Z-Dz*t;
            return px*px+pz*pz;
        }
    }

    internal static bool Compatible(Vector3[] points,float width,float room,double grade)
    {
        if(points.Length<2||points.Length>1024||!float.IsFinite(width)||width<=0||!float.IsFinite(room)||room<2||
            !double.IsFinite(grade)||grade<=0)return false;
        var segments=new Segment[points.Length-1];var grades=new double[segments.Length];
        for(int i=0;i<segments.Length;i++)
        {
            var a=points[i];var b=points[i+1];if(!a.IsFinite()||!b.IsFinite())return false;
            double dx=(double)b.X-a.X,dz=(double)b.Z-a.Z,dy=(double)b.Y-a.Y,run=Math.Sqrt(dx*dx+dz*dz);
            if(run<.001||Math.Abs(dy)>run*(grade+.001))return false;
            grades[i]=dy/run;segments[i]=new(a.X,a.Z,a.Y,dx,dz,dy,run,double.NaN,double.NaN);
        }
        for(int i=0;i<segments.Length;i++)segments[i]=segments[i] with
        {BeforeGrade=i>0?grades[i-1]:double.NaN,AfterGrade=i+1<grades.Length?grades[i+1]:double.NaN};
        double radiusSquared=(double)width*width,laneWidth=Math.Min(.55,width*.25);
        var critical=new List<double>(24);
        foreach(var trace in segments)
        foreach(double lane in new[]{-1d,-.5,0,.5,1})
        {
            double startX=trace.X-trace.Dz/trace.Length*laneWidth*lane;
            double startZ=trace.Z+trace.Dx/trace.Length*laneWidth*lane;
            double Envelope(double t)
            {
                double x=startX+trace.Dx*t,z=startZ+trace.Dz*t,nominal=trace.Y+trace.Dy*t,top=nominal;
                foreach(var support in segments)
                {
                    if(support.DistanceSquared(x,z)>radiusSquared+1e-9)continue;
                    double floor=support.Floor(x,z);
                    // A separate high level with full headroom is not a floor
                    // conflict. A low overhead strip remains an obstruction.
                    if(floor>=nominal+room+CaveField.SupportThickness)continue;
                    top=Math.Max(top,floor);
                }
                return top;
            }
            bool HeightFits(double t,double height)=>height-(trace.Y+trace.Dy*t)<=.25;
            critical.Clear();critical.Add(0);critical.Add(1);
            foreach(var support in segments)
            {
                if(Math.Max(startX,startX+trace.Dx)<Math.Min(support.X,support.X+support.Dx)-width||
                   Math.Min(startX,startX+trace.Dx)>Math.Max(support.X,support.X+support.Dx)+width||
                   Math.Max(startZ,startZ+trace.Dz)<Math.Min(support.Z,support.Z+support.Dz)-width||
                   Math.Min(startZ,startZ+trace.Dz)>Math.Max(support.Z,support.Z+support.Dz)+width)continue;
                AddCapsuleIntersections(startX,startZ,trace.Dx,trace.Dz,support,width,critical);
            }
            critical.Sort();
            double previousT=0,previous=Envelope(0);
            if(!HeightFits(0,previous))return false;
            foreach(double t in critical)
            {
                double delta=Math.Min(.005/trace.Length,Math.Min(t,1-t));
                double beforeT=t-delta,afterT=t+delta;
                double before=Envelope(beforeT),at=Envelope(t),after=Envelope(afterT);
                if(!HeightFits(t,at)||!HeightFits(beforeT,before)||!HeightFits(afterT,after))return false;
                // Between capsule boundaries the envelope is a maximum of
                // continuous grade-bounded planes. At a boundary, prohibit a
                // discontinuous riser instead of hiding it in long samples.
                double Allowed(double run)=>run*(grade+.005)+.003;
                if(Math.Abs(at-before)>Allowed((t-beforeT)*trace.Length)||
                   Math.Abs(after-at)>Allowed((afterT-t)*trace.Length)||
                   beforeT>previousT&&Math.Abs(before-previous)>Allowed((beforeT-previousT)*trace.Length))return false;
                double middle=(previousT+beforeT)*.5;
                if(middle>previousT&&!HeightFits(middle,Envelope(middle)))return false;
                previousT=afterT;previous=after;
            }
        }
        return true;
    }

    private static void AddCapsuleIntersections(double x,double z,double dx,double dz,Segment support,double radius,List<double> cuts)
    {
        void Add(double t,int part)
        {
            if(t<=0||t>=1||!double.IsFinite(t))return;
            double along=support.Along(x+dx*t,z+dz*t);
            if(part==0?along>=0&&along<=1:part<0?along<=0:along>=1)cuts.Add(t);
        }
        double cross=((x-support.X)*support.Dz-(z-support.Z)*support.Dx)/support.Length;
        double change=(dx*support.Dz-dz*support.Dx)/support.Length;
        if(Math.Abs(change)>1e-12){Add((radius-cross)/change,0);Add((-radius-cross)/change,0);}
        void Circle(double cx,double cz,int part)
        {
            double qx=x-cx,qz=z-cz,a=dx*dx+dz*dz,b=2*(qx*dx+qz*dz),c=qx*qx+qz*qz-radius*radius;
            double discriminant=b*b-4*a*c;if(discriminant<0)return;
            double root=Math.Sqrt(discriminant);Add((-b-root)/(2*a),part);Add((-b+root)/(2*a),part);
        }
        Circle(support.X,support.Z,-1);Circle(support.X+support.Dx,support.Z+support.Dz,1);
    }
}

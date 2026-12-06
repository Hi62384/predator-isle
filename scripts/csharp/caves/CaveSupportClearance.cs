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
    internal readonly record struct Segment(double X,double Z,double Y,double Dx,double Dz,double Dy,double Length,
        double BeforeGrade,double AfterGrade,double Width,double Room)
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

    // A regional planner admits a route once, then tests only the portions
    // whose envelope can change when another admitted route is added. This
    // immutable numerical product avoids repeatedly rebuilding Variants and
    // rechecking the unchanged self-overlap of every retained route.
    internal sealed class AdmittedRoute
    {
        internal readonly Segment[] Supports;
        internal readonly double Grade,Step;
        internal readonly bool Exhaustive;
        internal readonly double MinX,MaxX,MinZ,MaxZ,MinY,MaxY,Width,Room;
        internal AdmittedRoute(Segment[] supports,double grade,double step,bool exhaustive)
        {
            Supports=supports;Grade=grade;Step=step;Exhaustive=exhaustive;
            double minX=double.PositiveInfinity,minZ=minX,minY=minX,maxX=double.NegativeInfinity,maxZ=maxX,maxY=maxX,width=0,room=0;
            foreach(var s in supports)
            {
                minX=Math.Min(minX,Math.Min(s.X,s.X+s.Dx));maxX=Math.Max(maxX,Math.Max(s.X,s.X+s.Dx));
                minZ=Math.Min(minZ,Math.Min(s.Z,s.Z+s.Dz));maxZ=Math.Max(maxZ,Math.Max(s.Z,s.Z+s.Dz));
                minY=Math.Min(minY,Math.Min(s.Y,s.Y+s.Dy));maxY=Math.Max(maxY,Math.Max(s.Y,s.Y+s.Dy));
                width=Math.Max(width,s.Width);room=Math.Max(room,s.Room);
            }
            MinX=minX;MaxX=maxX;MinZ=minZ;MaxZ=maxZ;MinY=minY;MaxY=maxY;Width=width;Room=room;
        }
    }

    internal static AdmittedRoute? Admit(Vector3[] points,float width,float room,double grade,double maximumStep=0,bool exhaustive=false)
    {
        if(!double.IsFinite(maximumStep)||maximumStep<0||maximumStep>PredatorIsle.Player.PlayerTraversalProfile.MaximumStep)return null;
        var supports=Segments(points,width,room,grade);
        return supports is not null&&Check(supports,supports,grade,maximumStep,exhaustive:exhaustive)?new AdmittedRoute(supports,grade,maximumStep,exhaustive):null;
    }

    internal static bool CompatibleAdmittedJoin(AdmittedRoute first,AdmittedRoute second)
    {
        if(first.Grade!=second.Grade||first.Step!=second.Step)return false;
        double clearance=first.Width+second.Width+4;
        if(first.MaxX+clearance<second.MinX||first.MinX-clearance>second.MaxX||
            first.MaxZ+clearance<second.MinZ||first.MinZ-clearance>second.MaxZ)return true;
        double height=Math.Max(first.Room,second.Room)+CaveField.SupportThickness+
            (first.Width+second.Width)*first.Grade+4;
        if(first.MinY>second.MaxY+height||first.MaxY<second.MinY-height)return true;
        var combined=new Segment[first.Supports.Length+second.Supports.Length];
        first.Supports.CopyTo(combined,0);second.Supports.CopyTo(combined,first.Supports.Length);
        bool exhaustive=first.Exhaustive||second.Exhaustive;
        return Check(first.Supports,combined,first.Grade,first.Step,second.Supports,exhaustive)&&
            Check(second.Supports,combined,first.Grade,first.Step,first.Supports,exhaustive);
    }

    internal static bool Compatible(Vector3[] points,float width,float room,double grade,double maximumStep=0,bool exhaustive=false)
    {
        var segments=Segments(points,width,room,grade);
        return double.IsFinite(maximumStep)&&maximumStep>=0&&maximumStep<=PredatorIsle.Player.PlayerTraversalProfile.MaximumStep&&
            segments is not null && Check(segments,segments,grade,maximumStep,exhaustive:exhaustive);
    }

    // A new route must not introduce a step on either the new or an already
    // protected route. The old centreline join tolerance permitted 0.35m
    // differences even where the upper capsule ended inside the walking floor.
    internal static bool CompatibleJoin(Vector3[] first,float firstWidth,float firstRoom,
        Vector3[] second,float secondWidth,float secondRoom,double grade,double maximumStep=0,bool exhaustive=false)
    {
        var a=Segments(first,firstWidth,firstRoom,grade);
        var b=Segments(second,secondWidth,secondRoom,grade);
        if(a is null||b is null)return false;
        var combined=new Segment[a.Length+b.Length];
        a.CopyTo(combined,0);b.CopyTo(combined,a.Length);
        return double.IsFinite(maximumStep)&&maximumStep>=0&&maximumStep<=PredatorIsle.Player.PlayerTraversalProfile.MaximumStep&&
            Check(a,combined,grade,maximumStep,exhaustive:exhaustive)&&Check(b,combined,grade,maximumStep,exhaustive:exhaustive);
    }

    private static Segment[]? Segments(Vector3[] points,float width,float room,double grade)
    {
        if(points.Length<2||points.Length>1024||!float.IsFinite(width)||width<=0||!float.IsFinite(room)||room<2||
            !double.IsFinite(grade)||grade<=0)return null;
        var segments=new Segment[points.Length-1];var grades=new double[segments.Length];
        for(int i=0;i<segments.Length;i++)
        {
            var a=points[i];var b=points[i+1];if(!a.IsFinite()||!b.IsFinite())return null;
            double dx=(double)b.X-a.X,dz=(double)b.Z-a.Z,dy=(double)b.Y-a.Y,run=Math.Sqrt(dx*dx+dz*dz);
            if(run<.001||Math.Abs(dy)>run*(grade+.001))return null;
            grades[i]=dy/run;segments[i]=new(a.X,a.Z,a.Y,dx,dz,dy,run,double.NaN,double.NaN,width,room);
        }
        for(int i=0;i<segments.Length;i++)segments[i]=segments[i] with
        {BeforeGrade=i>0?grades[i-1]:double.NaN,AfterGrade=i+1<grades.Length?grades[i+1]:double.NaN};
        return segments;
    }

    private static bool Nearby(Segment trace,Segment support,double halo)
    {
        double radius=halo+support.Width;
        return !(Math.Max(trace.X,trace.X+trace.Dx)+radius<Math.Min(support.X,support.X+support.Dx)||
            Math.Min(trace.X,trace.X+trace.Dx)-radius>Math.Max(support.X,support.X+support.Dx)||
            Math.Max(trace.Z,trace.Z+trace.Dz)+radius<Math.Min(support.Z,support.Z+support.Dz)||
            Math.Min(trace.Z,trace.Z+trace.Dz)-radius>Math.Max(support.Z,support.Z+support.Dz));
    }

    private static bool Check(Segment[] traces,Segment[] supports,double grade,double maximumStep,Segment[]? changed=null,bool exhaustive=false)
    {
        var critical=new List<double>(32);var nearby=new List<Segment>(24);
        for(int traceIndex=0;traceIndex<traces.Length;traceIndex++)
        {
            var trace=traces[traceIndex];
            double laneWidth=Math.Min(.55,trace.Width*.25);
            // A 2m tetrahedral floor triangle can borrow a vertex from
            // another support up to a horizontal cell diagonal away. Probe
            // that halo as well as the actual player lanes. These are bounded
            // geometric guards, not a substitute for extracted collision tests.
            double halo=Math.Min(trace.Width*.98,laneWidth+2*Math.Sqrt(2));
            // End caps are part of the same floor. A higher passage just
            // beyond a terminal node can supply a tetrahedral vertex even
            // though no centerline or transverse lane reaches that support.
            double firstT=maximumStep>0&&traceIndex==0?-halo/trace.Length:0;
            double lastT=maximumStep>0&&traceIndex==traces.Length-1?1+halo/trace.Length:1;
            double influence=firstT<0||lastT>1?halo*Math.Sqrt(2):halo;
            if(changed is not null)
            {
                bool affected=false;
                foreach(var support in changed)if(Nearby(trace,support,influence)){affected=true;break;}
                if(!affected)continue;
            }
            nearby.Clear();
            foreach(var support in supports)
            {
                if(!Nearby(trace,support,influence))continue;
                nearby.Add(support);
            }
            if(!exhaustive&&maximumStep>0&&UniformEnvelope(trace,nearby,halo,firstT,lastT,maximumStep))continue;
            foreach(double lane in new[]{-halo,-(halo+laneWidth)*.5,-laneWidth,-laneWidth*.5,0,
                laneWidth*.5,laneWidth,(halo+laneWidth)*.5,halo})
            {
                double startX=trace.X-trace.Dz/trace.Length*lane;
                double startZ=trace.Z+trace.Dx/trace.Length*lane;
                double Envelope(double t)
                {
                    double x=startX+trace.Dx*t,z=startZ+trace.Dz*t,nominal=trace.Floor(x,z),top=nominal;
                    foreach(var support in nearby)
                    {
                        if(support.DistanceSquared(x,z)>support.Width*support.Width+1e-9)continue;
                        double floor=support.Floor(x,z);
                        if(floor>=nominal+trace.Room+CaveField.SupportThickness)continue;
                        top=Math.Max(top,floor);
                    }
                    return top;
                }
                bool HeightFits(double t,double height)
                {
                    double excursion=height-trace.Floor(startX+trace.Dx*t,startZ+trace.Dz*t);
                    if(Math.Abs(lane)<=laneWidth+1e-9&&t>=0&&t<=1)return excursion<=.25;
                    // A raised parallel support can miss the player lane yet
                    // supply a vertex to its 2m collision triangle. Along-lane
                    // continuity alone cannot reject that transverse ridge.
                    return maximumStep<=0||excursion<=maximumStep;
                }
                double Allowed(double run)=>run*(grade+.005)+.003+maximumStep;
                critical.Clear();critical.Add(firstT);critical.Add(lastT);
                if(firstT<0)critical.Add(0);if(lastT>1)critical.Add(1);
                foreach(var support in nearby)
                {
                    AddCapsuleIntersections(startX,startZ,trace.Dx,trace.Dz,support,support.Width,critical,firstT,lastT);
                    // The support's endpoint extension can change slope at
                    // its projection boundaries, including inside a capsule.
                    double u=support.Along(startX,startZ);
                    double du=support.Along(startX+trace.Dx,startZ+trace.Dz)-u;
                    if(Math.Abs(du)>1e-12)
                        foreach(double boundary in new[]{0d,1d})
                        {
                            double t=(boundary-u)/du;
                            if(t>firstT&&t<lastT)critical.Add(t);
                        }
                }
                critical.Sort();
                // Collapse duplicates before selecting one-sided probes. At
                // endpoints, use the available side independently: a radius
                // crossing exactly at t=0 or 1 must not evade the step test.
                int count=1;
                for(int i=1;i<critical.Count;i++)
                    if(critical[i]-critical[count-1]>1e-10)critical[count++]=critical[i];
                double previousT=firstT,previous=Envelope(firstT);
                if(!HeightFits(firstT,previous))return false;
                for(int i=0;i<count;i++)
                {
                    double t=critical[i],delta=.005/trace.Length;
                    double beforeT=i==0?t:t-Math.Min(delta,(t-critical[i-1])*.25);
                    double afterT=i==count-1?t:t+Math.Min(delta,(critical[i+1]-t)*.25);
                    double before=Envelope(beforeT),at=Envelope(t),after=Envelope(afterT);
                    if(!HeightFits(t,at)||!HeightFits(beforeT,before)||!HeightFits(afterT,after))return false;
                    if(Math.Abs(at-before)>Allowed((t-beforeT)*trace.Length)||
                       Math.Abs(after-at)>Allowed((afterT-t)*trace.Length)||
                       beforeT>previousT&&Math.Abs(before-previous)>Allowed((beforeT-previousT)*trace.Length))return false;
                    double middle=(previousT+beforeT)*.5;
                    if(middle>previousT&&!HeightFits(middle,Envelope(middle)))return false;
                    previousT=afterT;previous=after;
                }
            }
        }
        return true;
    }

    // If every possible support plane stays within one allowed step of the
    // nominal floor over this entire rectangle, their upper envelope does too.
    // Any two samples then differ by at most the nominal grade plus one step,
    // exactly the bound checked by the exhaustive boundary sweep below.
    // Affine differences reach extrema at rectangle corners. Testing all
    // endpoint-extension planes conservatively covers each piecewise floor;
    // an inconclusive proof always retains the original nine-lane sweep.
    private static bool UniformEnvelope(Segment trace,List<Segment> nearby,double halo,double first,double last,double step)
    {
        foreach(var support in nearby)
        {
            bool below=true,above=true;
            for(int corner=0;corner<4;corner++)
            {
                double t=(corner&1)==0?first:last,lane=(corner&2)==0?-halo:halo;
                double x=trace.X+trace.Dx*t-trace.Dz/trace.Length*lane;
                double z=trace.Z+trace.Dz*t+trace.Dx/trace.Length*lane;
                double nominal=trace.Y+trace.Dy*t,u=support.Along(x,z);
                void Test(double value)
                {
                    double offset=value-nominal;
                    if(offset>step-1e-7)below=false;
                    if(offset<trace.Room+CaveField.SupportThickness+1e-7)above=false;
                }
                Test(support.Y+u*support.Dy);
                if(double.IsFinite(support.BeforeGrade))Test(support.Y+u*support.Length*support.BeforeGrade);
                if(double.IsFinite(support.AfterGrade))Test(support.Y+support.Dy+(u-1)*support.Length*support.AfterGrade);
                if(!below&&!above)return false;
            }
            if(!below&&!above)return false;
        }
        return true;
    }

    private static void AddCapsuleIntersections(double x,double z,double dx,double dz,Segment support,double radius,List<double> cuts,double first=0,double last=1)
    {
        void Add(double t,int part)
        {
            if(t<=first||t>=last||!double.IsFinite(t))return;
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

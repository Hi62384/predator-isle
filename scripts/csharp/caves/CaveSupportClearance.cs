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

    internal static bool Compatible(Vector3[] points,float width,float room,double grade)
    {
        var segments=Segments(points,width,room,grade);
        // A completely level finite support can never raise another
        // station on the same plane. Keep input/grade validation in Segments
        // and avoid solving identical quadratic intersections for meanders.
        return segments is not null && (Level(segments)||Check(segments,segments,grade));
    }

    // A new route must not introduce a step on either the new or an already
    // protected route. The old centreline join tolerance permitted 0.35m
    // differences even where the upper capsule ended inside the walking floor.
    internal static bool CompatibleJoin(Vector3[] first,float firstWidth,float firstRoom,
        Vector3[] second,float secondWidth,float secondRoom,double grade)
    {
        var a=Segments(first,firstWidth,firstRoom,grade);
        var b=Segments(second,secondWidth,secondRoom,grade);
        if(a is null||b is null)return false;
        if(Level(a)&&Level(b))
        {
            double separation=b[0].Y-a[0].Y;
            if(separation==0||separation>=a[0].Room+CaveField.SupportThickness||
                -separation>=b[0].Room+CaveField.SupportThickness)return true;
        }
        var combined=new Segment[a.Length+b.Length];
        a.CopyTo(combined,0);b.CopyTo(combined,a.Length);
        return Check(a,combined,grade)&&Check(b,combined,grade);
    }

    private static bool Level(Segment[] segments)
    {
        double height=segments[0].Y;
        foreach(var segment in segments)if(segment.Y!=height||segment.Dy!=0)return false;
        return true;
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

    // Index long route supports once. This is only a conservative candidate
    // broad phase; the exact ordered capsule-intersection tests below are
    // unchanged. Tiny or unusually large-coordinate fixtures use the old scan.
    private static Dictionary<(int X,int Z),List<int>>? SupportIndex(Segment[] traces,Segment[] supports)
    {
        if(supports.Length<48)return null;
        double halo=0;
        foreach(var trace in traces)
            halo=Math.Max(halo,Math.Min(trace.Width*.98,Math.Min(.55,trace.Width*.25)+2*Math.Sqrt(2)));
        var result=new Dictionary<(int X,int Z),List<int>>();
        int references=0;
        for(int i=0;i<supports.Length;i++)
        {
            var s=supports[i];double pad=s.Width+halo+.0001;
            if(Math.Max(Math.Abs(s.X),Math.Abs(s.Z))+Math.Max(Math.Abs(s.Dx),Math.Abs(s.Dz))+pad>1e9)return null;
            int x0=(int)Math.Floor((Math.Min(s.X,s.X+s.Dx)-pad)/32),
                x1=(int)Math.Floor((Math.Max(s.X,s.X+s.Dx)+pad)/32);
            int z0=(int)Math.Floor((Math.Min(s.Z,s.Z+s.Dz)-pad)/32),
                z1=(int)Math.Floor((Math.Max(s.Z,s.Z+s.Dz)+pad)/32);
            if((long)(x1-x0+1)*(z1-z0+1)>4096)return null;
            for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
            {
                if(++references>65536)return null;
                if(!result.TryGetValue((x,z),out var list))result[(x,z)]=list=new();
                list.Add(i);
            }
        }
        return result;
    }

    private static bool Check(Segment[] traces,Segment[] supports,double grade)
    {
        var critical=new List<double>(32);var nearby=new List<Segment>(24);
        var index=SupportIndex(traces,supports);
        var candidates=new List<int>(48);var marks=new int[supports.Length];int stamp=0;
        foreach(var trace in traces)
        {
            double laneWidth=Math.Min(.55,trace.Width*.25);
            // A 2m tetrahedral floor triangle can borrow a vertex from
            // another support up to a horizontal cell diagonal away. Probe
            // that halo as well as the actual player lanes. These are bounded
            // geometric guards, not a substitute for extracted collision tests.
            double halo=Math.Min(trace.Width*.98,laneWidth+2*Math.Sqrt(2));
            nearby.Clear();candidates.Clear();
            bool indexed=index is not null&&Math.Max(Math.Abs(trace.X),Math.Abs(trace.Z))+
                Math.Max(Math.Abs(trace.Dx),Math.Abs(trace.Dz))<=1e9;
            if(indexed)
            {
                int x0=(int)Math.Floor(Math.Min(trace.X,trace.X+trace.Dx)/32),
                    x1=(int)Math.Floor(Math.Max(trace.X,trace.X+trace.Dx)/32);
                int z0=(int)Math.Floor(Math.Min(trace.Z,trace.Z+trace.Dz)/32),
                    z1=(int)Math.Floor(Math.Max(trace.Z,trace.Z+trace.Dz)/32);
                if((long)(x1-x0+1)*(z1-z0+1)>4096)indexed=false;
                else
                {
                    stamp++;
                    for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
                        if(index!.TryGetValue((x,z),out var list))
                            foreach(int i in list)if(marks[i]!=stamp){marks[i]=stamp;candidates.Add(i);}
                    candidates.Sort();
                }
            }
            int countCandidates=indexed?candidates.Count:supports.Length;
            for(int candidate=0;candidate<countCandidates;candidate++)
            {
                var support=supports[indexed?candidates[candidate]:candidate];
                double radius=halo+support.Width;
                if(Math.Max(trace.X,trace.X+trace.Dx)+radius<Math.Min(support.X,support.X+support.Dx)||
                   Math.Min(trace.X,trace.X+trace.Dx)-radius>Math.Max(support.X,support.X+support.Dx)||
                   Math.Max(trace.Z,trace.Z+trace.Dz)+radius<Math.Min(support.Z,support.Z+support.Dz)||
                   Math.Min(trace.Z,trace.Z+trace.Dz)-radius>Math.Max(support.Z,support.Z+support.Dz))continue;
                nearby.Add(support);
            }
            // A level trace cannot be raised by level supports at or below
            // its floor. Endpoint extensions must also be level; ramps and
            // every potentially raising support keep the full lane solver.
            bool flatEnvelope=trace.Dy==0;
            if(flatEnvelope)
                foreach(var support in nearby)
                    if(support.Y>trace.Y||support.Dy!=0||
                        (double.IsFinite(support.BeforeGrade)&&support.BeforeGrade!=0)||
                        (double.IsFinite(support.AfterGrade)&&support.AfterGrade!=0))
                    {flatEnvelope=false;break;}
            if(flatEnvelope)continue;
            foreach(double lane in new[]{-halo,-(halo+laneWidth)*.5,-laneWidth,-laneWidth*.5,0,
                laneWidth*.5,laneWidth,(halo+laneWidth)*.5,halo})
            {
                double startX=trace.X-trace.Dz/trace.Length*lane;
                double startZ=trace.Z+trace.Dx/trace.Length*lane;
                double Envelope(double t)
                {
                    double x=startX+trace.Dx*t,z=startZ+trace.Dz*t,nominal=trace.Y+trace.Dy*t,top=nominal;
                    foreach(var support in nearby)
                    {
                        if(support.DistanceSquared(x,z)>support.Width*support.Width+1e-9)continue;
                        double floor=support.Floor(x,z);
                        if(floor>=nominal+trace.Room+CaveField.SupportThickness)continue;
                        top=Math.Max(top,floor);
                    }
                    return top;
                }
                bool HeightFits(double t,double height)=>Math.Abs(lane)>laneWidth+1e-9||
                    height-(trace.Y+trace.Dy*t)<=.25;
                double Allowed(double run)=>run*(grade+.005)+.003;
                critical.Clear();critical.Add(0);critical.Add(1);
                foreach(var support in nearby)
                {
                    AddCapsuleIntersections(startX,startZ,trace.Dx,trace.Dz,support,support.Width,critical);
                    // The support's endpoint extension can change slope at
                    // its projection boundaries, including inside a capsule.
                    double u=support.Along(startX,startZ);
                    double du=support.Along(startX+trace.Dx,startZ+trace.Dz)-u;
                    if(Math.Abs(du)>1e-12)
                        foreach(double boundary in new[]{0d,1d})
                        {
                            double t=(boundary-u)/du;
                            if(t>0&&t<1)critical.Add(t);
                        }
                }
                critical.Sort();
                // Collapse duplicates before selecting one-sided probes. At
                // endpoints, use the available side independently: a radius
                // crossing exactly at t=0 or 1 must not evade the step test.
                int count=1;
                for(int i=1;i<critical.Count;i++)
                    if(critical[i]-critical[count-1]>1e-10)critical[count++]=critical[i];
                double previousT=0,previous=Envelope(0);
                if(!HeightFits(0,previous))return false;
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

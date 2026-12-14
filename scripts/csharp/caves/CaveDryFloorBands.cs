using System;
using System.Collections.Generic;

namespace PredatorIsle.Caves;

/// <summary>Backward reachable floor intervals for a dry entrance. A coastal
/// station may admit two disjoint bands: a fully buried tunnel or a floor
/// above local water. Do not collapse the gap into one unsafe interval.</summary>
internal static class CaveDryFloorBands
{
    private readonly record struct Band(double Low,double High);
    private static void Add(List<Band> bands,double low,double high)
    {
        if(low>high)return;
        if(bands.Count>0&&low<=bands[^1].High)
        {
            var last=bands[^1];bands[^1]=new Band(last.Low,Math.Max(last.High,high));
        }
        else bands.Add(new Band(low,high));
    }
    private static List<Band> Intersect(List<Band> left,List<Band> right)
    {
        var result=new List<Band>();int a=0,b=0;
        while(a<left.Count&&b<right.Count)
        {
            var x=left[a];var y=right[b];
            Add(result,Math.Max(x.Low,y.Low),Math.Min(x.High,y.High));
            if(x.High<=y.High)a++;else b++;
        }
        return result;
    }

    private static List<Band> Expand(List<Band> bands,double rise)
    {
        var result=new List<Band>();
        foreach(var band in bands)Add(result,band.Low-rise,band.High+rise);
        return result;
    }

    private static List<Band> Allowed(double low,double high,(double Ground,double Water)[] samples,double room)
    {
        var allowed=new List<Band>();Add(allowed,low,high);
        foreach(var (ground,water) in samples)
        {
            if(!double.IsFinite(ground)||!double.IsFinite(water))return new();
            // Same daylight exclusion as the final route admission, with
            // positive margin for float coordinates and interpolation.
            double closed=ground-room-2.125,dry=water+2.125;
            bool dryGround=ground>water+4.125;
            if(dryGround&&closed>=dry)continue;
            var clipped=new List<Band>();
            foreach(var band in allowed)
            {
                Add(clipped,band.Low,Math.Min(band.High,closed));
                if(dryGround)Add(clipped,Math.Max(band.Low,dry),band.High);
            }
            allowed=clipped;
            if(allowed.Count==0)break;
        }
        return allowed;
    }

    private static List<Band> Union(List<Band> first,List<Band> second)
    {
        var result=new List<Band>();int a=0,b=0;
        while(a<first.Count||b<second.Count)
        {
            var band=b==second.Count||(a<first.Count&&first[a].Low<=second[b].Low)?first[a++]:second[b++];
            Add(result,band.Low,band.High);
        }
        return result;
    }

    private static bool Nearest(List<Band> bands,double desired,double low,double high,out double selected)
    {
        selected=0;double error=double.PositiveInfinity;
        foreach(var band in bands)
        {
            double lo=Math.Max(low,band.Low),hi=Math.Min(high,band.High);
            if(lo>hi+1e-9)continue;
            double candidate=lo<=hi?Math.Clamp(desired,lo,hi):Math.Clamp(desired,band.Low,band.High);
            if(candidate<low-1e-9||candidate>high+1e-9)continue;
            double distance=Math.Abs(candidate-desired);
            if(distance<error){error=distance;selected=candidate;}
        }
        return double.IsFinite(error);
    }

    // An entrance has two ordered states: dry daylight access, then a
    // continuously buried tunnel. Select where real terrain first permits
    // that transition instead of imposing an arbitrary normalized roof ramp.
    // Both states retain the original floor, water and slope constraints.
    // The closed state reserves two extra metres (the entry compiler's
    // existing natural-entry threshold) and cannot reopen later.
    internal static bool TryNaturalClosure(double[] lower,double[] surface,double[] distances,double[] cumulative,
        (double Ground,double Water)[][] samples,double room,double roof,double grade,double start,double desired,
        double flatEnd,double roomLow,double roomHigh,double maximumOpen,out double[] floors,out int closedFrom)
    {
        floors=Array.Empty<double>();double floor=0;closedFrom=-1;int count=lower.Length;
        if(count<2||surface.Length!=count||distances.Length!=count||cumulative.Length!=count||
            samples.Length!=count||!double.IsFinite(room)||room<=0||!double.IsFinite(roof)||roof<0||
            !double.IsFinite(grade)||grade<=0||!double.IsFinite(start)||!double.IsFinite(desired)||
            !double.IsFinite(roomLow)||!double.IsFinite(roomHigh)||roomLow>roomHigh||
            !double.IsFinite(flatEnd)||flatEnd<0||!double.IsFinite(maximumOpen)||maximumOpen<=0||
            cumulative[^1]<=flatEnd)return false;
        double landingStart=cumulative[^1]-flatEnd;
        double closureLimit=Math.Min(maximumOpen,landingStart);
        var opened=new List<Band>[count];var closed=new List<Band>[count];
        opened[0]=Intersect(Allowed(lower[0],surface[0],samples[0],room),new List<Band>{new(start,start)});
        closed[0]=new();
        if(opened[0].Count==0)return false;
        for(int i=1;i<count;i++)
        {
            bool landing=cumulative[i]>=landingStart;
            double rise=landing&&cumulative[i-1]>=landingStart?0:distances[i]*grade;
            var fromOpen=Expand(opened[i-1],rise);
            var fromClosed=Expand(closed[i-1],rise);
            var openAllowed=Allowed(lower[i],surface[i],samples[i],room);
            opened[i]=landing||cumulative[i]>=closureLimit?new():Intersect(fromOpen,openAllowed);
            var closedAllowed=Intersect(openAllowed,new List<Band>{new(lower[i],surface[i]-roof-room-2)});
            if(landing)closedAllowed=Intersect(closedAllowed,new List<Band>{new(roomLow,roomHigh)});
            closed[i]=Intersect(Union(fromClosed,fromOpen),closedAllowed);
            if(opened[i].Count==0&&closed[i].Count==0)return false;
        }
        // Prefer the requested room elevation, rounded inward to a
        // representable Godot float. Preserve disconnected floor bands.
        double best=double.PositiveInfinity;
        foreach(var band in closed[^1])
        {
            float value=(float)Math.Clamp(desired,band.Low,band.High);
            if(value<band.Low)value=MathF.BitIncrement(value);
            if(value>band.High)value=MathF.BitDecrement(value);
            if(!float.IsFinite(value)||value<band.Low||value>band.High)continue;
            double error=Math.Abs(value-desired);
            if(error<best){floor=value;best=error;}
        }
        if(!double.IsFinite(best))return false;
        // Retain the actual backtracked witness. Solving the same fixed
        // endpoint a second time can lose valid touching intervals to
        // independent roundoff. Prefer a smooth floor where reachable,
        // then retry with the simpler nearest-predecessor witness.
        bool Backtrack(bool smooth,out double[] witness,out int firstClosed)
        {
            witness=new double[count];witness[^1]=floor;firstClosed=-1;
            double next=floor;bool buried=true;
            for(int i=count-2;i>=0;i--)
            {
                double rise=cumulative[i]>=landingStart?0:distances[i+1]*grade;
                double low=next-rise,high=next+rise;
                double t=Math.Clamp(cumulative[i]/landingStart,0,1);
                double target=smooth?start+(floor-start)*t*t*(3-2*t):next;
                if(buried&&Nearest(closed[i],target,low,high,out double previous))
                {witness[i]=next=previous;continue;}
                if(!Nearest(opened[i],target,low,high,out previous))return false;
                if(buried){firstClosed=i+1;buried=false;}
                witness[i]=next=previous;
            }
            return !buried&&firstClosed>0&&cumulative[firstClosed]<=closureLimit+distances[firstClosed]&&
                Math.Abs(next-start)<=1e-9;
        }
        if(!Backtrack(true,out var result,out int closure)&&!Backtrack(false,out result,out closure))return false;
        floors=result;closedFrom=closure;return true;
    }

    // Determine the reachable room-floor intervals before choosing a fixed
    // endpoint. All stations in the terminal landing share the SAME floor;
    // expanding between those stations would incorrectly admit a sloped room.
    // Used only by the last coastal recovery cohort, not established routes.
    internal static bool TrySelectLanding(double[] lower,double[] upper,double[] distances,double[] cumulative,
        (double Ground,double Water)[][] samples,double room,double grade,double start,double desired,
        double flatStart,double flatEnd,double roomLow,double roomHigh,out double floor)
    {
        floor=0;int count=lower.Length;
        if(count<2||upper.Length!=count||distances.Length!=count||cumulative.Length!=count||
            samples.Length!=count||!double.IsFinite(room)||room<=0||!double.IsFinite(grade)||grade<=0||
            !double.IsFinite(start)||!double.IsFinite(desired)||!double.IsFinite(roomLow)||
            !double.IsFinite(roomHigh)||roomLow>roomHigh||cumulative[^1]<=flatStart+flatEnd)return false;
        var reachable=new List<Band>{new(start,start)};
        double landingStart=cumulative[^1]-flatEnd;
        for(int i=0;i<count;i++)
        {
            var allowed=Allowed(lower[i],upper[i],samples[i],room);
            if(cumulative[i]<=flatStart)
                allowed=Intersect(allowed,new List<Band>{new(start,start)});
            bool onLanding=cumulative[i]>=landingStart;
            if(onLanding)
                allowed=Intersect(allowed,new List<Band>{new(roomLow,roomHigh)});
            // A flat landing is a single shared value, not independent
            // height choices. The first landing station can be approached
            // at normal grade; later stations may not change that value.
            if(i>0&&!(onLanding&&cumulative[i-1]>=landingStart))
                reachable=Expand(reachable,distances[i]*grade);
            reachable=Intersect(reachable,allowed);
            if(reachable.Count==0)return false;
        }
        double error=double.PositiveInfinity;
        foreach(var band in reachable)
        {
            // Godot stores route coordinates as floats. Select a representable
            // endpoint inside the closed feasible interval, not outside it
            // through conversion rounding.
            float value=(float)Math.Clamp(desired,band.Low,band.High);
            if(value<band.Low)value=MathF.BitIncrement(value);
            if(value>band.High)value=MathF.BitDecrement(value);
            if(!float.IsFinite(value)||value<band.Low||value>band.High)continue;
            double distance=Math.Abs(value-desired);
            if(distance<error){floor=value;error=distance;}
        }
        return double.IsFinite(error);
    }

    internal static bool TryResolve(double[] lower,double[] upper,double[] distances,double[] cumulative,
        (double Ground,double Water)[][] samples,double room,double grade,double start,double end,
        double flatStart,double flatEnd,out double[] floors)
    {
        int count=lower.Length;
        floors=Array.Empty<double>();
        if(count<2||upper.Length!=count||distances.Length!=count||cumulative.Length!=count||
            samples.Length!=count||!double.IsFinite(room)||room<=0||!double.IsFinite(grade)||grade<=0||
            cumulative[^1]<=flatStart+flatEnd)return false;
        var reachable=new List<Band>[count];
        for(int i=count-1;i>=0;i--)
        {
            var allowed=Allowed(lower[i],upper[i],samples[i],room);
            if(i<count-1)
                allowed=Intersect(allowed,Expand(reachable[i+1],distances[i+1]*grade));
            if(allowed.Count==0)return false;
            reachable[i]=allowed;
        }
        var result=new double[count];
        double previous=start,length=cumulative[^1];
        for(int i=0;i<count;i++)
        {
            double t=Math.Clamp((cumulative[i]-flatStart)/(length-flatStart-flatEnd),0,1);
            double desired=start+(end-start)*(t*t*(3-2*t));
            double rise=i==0?0:distances[i]*grade;
            double nearest=double.PositiveInfinity,best=0;
            foreach(var band in reachable[i])
            {
                double lo=Math.Max(band.Low,previous-rise),hi=Math.Min(band.High,previous+rise);
                double candidate;
                if(lo<=hi)candidate=Math.Clamp(desired,lo,hi);
                else
                {
                    // Forward and backward additions can differ by a few
                    // double ULPs at a touching slope bound. Keep the exact
                    // permitted dry/roof band; recover only a sub-nanometre
                    // arithmetic discrepancy in the reachability interval.
                    if(lo-hi>1e-9)continue;
                    candidate=Math.Clamp(previous,band.Low,band.High);
                    if(Math.Abs(candidate-previous)>rise+1e-9)continue;
                }
                double error=Math.Abs(candidate-desired);
                if(error<nearest){best=candidate;nearest=error;}
            }
            if(!double.IsFinite(nearest))return false;
            result[i]=previous=best;
        }
        floors=result;return true;
    }
}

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
            var allowed=new List<Band>();Add(allowed,lower[i],upper[i]);
            foreach(var (ground,water) in samples[i])
            {
                if(!double.IsFinite(ground)||!double.IsFinite(water))return false;
                // Same daylight exclusion as the final route admission,
                // with a small positive margin for float coordinates and
                // midpoint interpolation. The roof/depth bounds are separate.
                double closed=ground-room-2.125,dry=water+2.125;
                bool dryGround=ground>water+4.125;
                if(dryGround&&closed>=dry)continue;
                var clipped=new List<Band>();
                foreach(var b in allowed)
                {
                    Add(clipped,b.Low,Math.Min(b.High,closed));
                    if(dryGround)Add(clipped,Math.Max(b.Low,dry),b.High);
                }
                allowed=clipped;
                if(allowed.Count==0)return false;
            }
            if(i<count-1)
            {
                double rise=distances[i+1]*grade;
                var expanded=new List<Band>();
                foreach(var nextBand in reachable[i+1])Add(expanded,nextBand.Low-rise,nextBand.High+rise);
                var intersection=new List<Band>();int a=0,b=0;
                while(a<allowed.Count&&b<expanded.Count)
                {
                    var x=allowed[a];var y=expanded[b];
                    Add(intersection,Math.Max(x.Low,y.Low),Math.Min(x.High,y.High));
                    if(x.High<=y.High)a++;else b++;
                }
                allowed=intersection;
                if(allowed.Count==0)return false;
            }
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
                if(lo>hi)continue;
                double candidate=Math.Clamp(desired,lo,hi),error=Math.Abs(candidate-desired);
                if(error<nearest){best=candidate;nearest=error;}
            }
            if(!double.IsFinite(nearest))return false;
            result[i]=previous=best;
        }
        floors=result;return true;
    }
}

using System;
using System.Collections.Generic;

namespace PredatorIsle.Terrain;

/// <summary>Deterministic, footprint-sized low-pass sampling of the same canonical terrain field.</summary>
public sealed class TerrainRingHeightFilter
{
    private readonly record struct Key(double X,double Z,double Footprint);
    private readonly Dictionary<Key,double> values=new();
    private readonly Queue<Key> order=new();
    private readonly Func<double,double,double> sampleHeight;
    // The nine-tap kernel shares half-grid coordinates between neighboring vertices.
    private readonly Dictionary<(double X,double Z),double> taps=new();
    private double Tap(double x,double z)
    {
        if(taps.TryGetValue((x,z),out double value))return value;
        if(taps.Count>=Capacity*2)taps.Clear();
        value=sampleHeight(x,z);
        taps[(x,z)]=value;
        return value;
    }
    private bool hasWaterContext;
    private double cachedWaterLevel;
    public int Capacity{get;}
    public TerrainRingHeightFilter(TerrainHeightField field,int capacity=8192)
        : this(field.normal_height,capacity) { }
    internal TerrainRingHeightFilter(Func<double,double,double> sample,int capacity=8192)
    {
        if(capacity<1)throw new ArgumentOutOfRangeException(nameof(capacity));
        sampleHeight=sample??throw new ArgumentNullException(nameof(sample));Capacity=capacity;
    }
    private static double Smooth(double a,double b,double x){double t=Math.Clamp((x-a)/(b-a),0,1);return t*t*(3-2*t);}
    public double Sample(double x,double z,double footprint,double waterLevel,double? canonicalCenter=null)
    {
        if(!double.IsFinite(footprint)||footprint<=0)throw new ArgumentOutOfRangeException(nameof(footprint));
        // Each builder uses one water context. Invalidate on a context change
        // instead of storing the same water value in every bounded cache key.
        if(!hasWaterContext||!cachedWaterLevel.Equals(waterLevel))
        {
            values.Clear();order.Clear();taps.Clear();cachedWaterLevel=waterLevel;hasWaterContext=true;
        }
        var key=new Key(x,z,footprint);if(values.TryGetValue(key,out var saved))return saved;
        double center=canonicalCenter??Tap(x,z),result=center;
        if(canonicalCenter.HasValue){if(taps.Count>=Capacity*2)taps.Clear();taps[(x,z)]=center;}
        // This retention band already selects the unchanged canonical height.
        // Do not perform eight expensive geographic queries whose contribution is zero.
        if(Math.Abs(center-waterLevel)<=footprint*.75)return Store(key,center);
        // Continuous retention bands protect shores, crests and escarpments without introducing a new height step.
            double offset=footprint*.5,sum=center*4,low=center,high=center,otherLow=double.PositiveInfinity,otherHigh=double.NegativeInfinity;
            for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)
            {
                if(dx==0&&dz==0)continue;
                double height=Tap(x+dx*offset,z+dz*offset);
                sum+=height*(dx==0||dz==0?2:1);
                low=Math.Min(low,height);high=Math.Max(high,height);
                otherLow=Math.Min(otherLow,height);otherHigh=Math.Max(otherHigh,height);
            }
            double retention=1-Smooth(footprint*.75,footprint*1.5,Math.Abs(center-waterLevel));retention=Math.Max(retention,Smooth(footprint*1.5,footprint*2.5,high-low));retention=Math.Max(retention,Smooth(footprint*.05,footprint*.15,center-otherHigh));retention=Math.Max(retention,Smooth(footprint*.05,footprint*.15,otherLow-center));retention=Math.Max(retention,Smooth(0,footprint*.1,Math.Max(0,Math.Min(waterLevel-low,high-waterLevel))));retention*=1-Smooth(9,54,footprint)*Smooth(footprint*.75,footprint*1.5,low-waterLevel);double filtered=sum/16;result=filtered+(center-filtered)*retention;
        return Store(key,result);
    }
    private double Store(Key key,double value){while(values.Count>=Capacity&&order.TryDequeue(out var oldest))values.Remove(oldest);values[key]=value;order.Enqueue(key);return value;}
}

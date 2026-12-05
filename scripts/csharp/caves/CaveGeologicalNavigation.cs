using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Caves;

/// <summary>Extracts walking surfaces from already compiled geological CSG.
/// It may smooth a narrow, supported strip by at most 1.7 m; it cannot invent
/// a connection through solid rock, across a chasm, or between distant rooms.</summary>
internal static class CaveGeologicalNavigation
{
    internal static bool Floor(CaveField field,Vector2 xz,float lower,float upper,float room,
        float preferred,out Vector3 point,bool surfaceAir=false,bool extendLower=true)
    {
        point=default;
        if(!xz.IsFinite() || !float.IsFinite(lower) || !float.IsFinite(upper) || !float.IsFinite(preferred) ||
            !float.IsFinite(room) || room<2 || upper<=lower || upper-lower>12000 ||
            Math.Abs(lower)>100000 || Math.Abs(upper)>100000)return false;
        // Every probe in this survey has the same X/Z. Resolve terrain once
        // even when height memoization is disabled on the worker.
        double surface=surfaceAir?field.ground_height(new Vector3(xz.X,0,xz.Y)):0;
        double Sample(Vector3 p)=>surfaceAir?Math.Min(field.sample(p),surface-p.Y):field.sample(p);
        const float step=1.5f;
        // A source primitive can lie inside a merged void. Extend its search
        // to rock, but visit the nearest heights first: route samples normally
        // need only one or two brackets instead of rescanning the whole cavern.
        if(extendLower && Sample(new Vector3(xz.X,lower,xz.Y))<0)
        {
            double ground=surfaceAir?surface:field.ground_height(new Vector3(xz.X,lower,xz.Y));
            double limit=CaveDepthLimit.LowerFloor(ground,field.maximum_depth)-2;
            for(int expand=0;expand<64 && lower>limit && Sample(new Vector3(xz.X,lower,xz.Y))<0;expand++)
                lower=Math.Max((float)limit,lower-32);
        }
        float center=Math.Clamp(preferred,lower,upper),down=center,up=center,best=float.PositiveInfinity;
        double downValue=Sample(new Vector3(xz.X,center,xz.Y)),upValue=downValue;
        Vector3 selected=default;
        void Bracket(float low,float high,double atLow,double atHigh)
        {
            if(atLow<0 || atHigh>=0)return;
            for(int i=0;i<12;i++)
            {
                float mid=(low+high)*.5f;
                if(Sample(new Vector3(xz.X,mid,xz.Y))<0)high=mid;else low=mid;
            }
            float score=Math.Abs(high-preferred);
            if(score>best || score==best && high>=selected.Y)return;
            var candidate=new Vector3(xz.X,high,xz.Y);
            for(int i=1;i<=4;i++)
                if(Sample(candidate+Vector3.Up*(room*i/4))>=-.06)return;
            selected=candidate;best=score;
        }
        while(down>lower || up<upper)
        {
            bool visitDown=down>lower && Math.Abs(down-preferred)<=best+step;
            bool visitUp=up<upper && Math.Abs(up-preferred)<=best+step;
            if(!visitDown && !visitUp)break;
            if(visitDown)
            {
                float next=Math.Max(lower,down-step);
                double value=Sample(new Vector3(xz.X,next,xz.Y));
                Bracket(next,down,value,downValue);down=next;downValue=value;
            }
            if(visitUp)
            {
                float next=Math.Min(upper,up+step);
                double value=Sample(new Vector3(xz.X,next,xz.Y));
                Bracket(up,next,upValue,value);up=next;upValue=value;
            }
        }
        point=selected;
        return float.IsFinite(best);
    }

    /// <summary>Enumerates actual floor crossings in one bounded column.
    /// Every floor has natural headroom; no route or floor filling is applied.
    /// The material field can provide several levels inside one growth volume.</summary>
    internal static Vector3[] Floors(CaveField field,Vector2 xz,float lower,float upper,float room,
        int maximum=32,bool surfaceAir=false)
    {
        if(!xz.IsFinite() || !float.IsFinite(lower) || !float.IsFinite(upper) ||
            !float.IsFinite(room) || room<2 || upper<=lower || upper-lower>12000 || maximum<=0 ||
            Math.Abs(lower)>100000 || Math.Abs(upper)>100000)
            return Array.Empty<Vector3>();
        maximum=Math.Min(maximum,64);
        double surface=field.ground_height(new Vector3(xz.X,lower,xz.Y));
        double Sample(Vector3 p)=>surfaceAir?Math.Min(field.sample(p),surface-p.Y):field.sample(p);
        double limit=CaveDepthLimit.LowerFloor(surface,field.maximum_depth)-2;
        for(int expand=0;expand<64 && lower>limit && Sample(new Vector3(xz.X,lower,xz.Y))<0;expand++)
            lower=Math.Max((float)limit,lower-32);
        var floors=new List<Vector3>();
        const float step=1.5f;
        float previousY=lower;double previous=Sample(new Vector3(xz.X,lower,xz.Y));
        while(previousY<upper && floors.Count<maximum)
        {
            float y=Math.Min(upper,previousY+step);double current=Sample(new Vector3(xz.X,y,xz.Y));
            if(previous>=0 && current<0)
            {
                float low=previousY,high=y;
                for(int i=0;i<12;i++)
                {
                    float middle=(low+high)*.5f;
                    if(Sample(new Vector3(xz.X,middle,xz.Y))<0)high=middle;else low=middle;
                }
                var floor=new Vector3(xz.X,high,xz.Y);bool clear=true;
                int probes=Math.Max(4,(int)Math.Ceiling(room/2));
                for(int i=1;i<=probes && clear;i++)
                    clear=Sample(floor+Vector3.Up*(room*i/probes))<-.06;
                if(clear)floors.Add(floor);
            }
            previousY=y;previous=current;
        }
        return floors.ToArray();
    }

    internal static bool Anchor(CaveField field,CaveErosionPlan.Volume volume,float width,float room,out Vector3 point)
    {
        var candidates=Anchors(field,volume,width,room,1);
        point=candidates.Length>0?candidates[0]:default;
        return candidates.Length>0;
    }

    /// <summary>Finds supported landings on distinct natural levels. Column
    /// and floor order is deterministic; a successful lower floor does not
    /// hide a higher bed, and another offset on the same level is not a new
    /// landmark. The caller controls the bounded number of retained anchors.</summary>
    internal static Vector3[] Anchors(CaveField field,CaveErosionPlan.Volume volume,float width,float room,int maximum=4)
    {
        if(!float.IsFinite(width)||width<=0||!float.IsFinite(room)||room<2||maximum<=0)
            return Array.Empty<Vector3>();
        maximum=Math.Min(maximum,4);
        var result=new List<Vector3>(maximum);
        var center=volume.Center;var bounds=volume.Bounds.Grow(CaveGeologicalSurface.AxisBound+2);
        float shift=Math.Min(volume.Radius*.34f,25);
        foreach(var offset in new[]{Vector2.Zero,Vector2.Right*shift,Vector2.Left*shift,Vector2.Up*shift,Vector2.Down*shift})
        {
            var xz=new Vector2(center.X,center.Z)+offset;
            var candidates=Floors(field,xz,bounds.Position.Y,bounds.End.Y,room);
            Array.Sort(candidates,(a,b)=>
            {
                int distance=Math.Abs(a.Y-center.Y).CompareTo(Math.Abs(b.Y-center.Y));
                return distance!=0?distance:a.Y.CompareTo(b.Y);
            });
            foreach(var candidate in candidates)
            {
                // Across these bounded offset columns a gentle bed moves less
                // than one headroom. Nearby heights remain one level instead
                // of multiplying nodes simply because their X/Z differ.
                bool existing=false;
                foreach(var old in result)
                    if(Math.Abs(old.Y-candidate.Y)<room){existing=true;break;}
                if(existing)continue;
                var floor=candidate;
                float low=floor.Y,high=floor.Y+1.7f;bool clear=true;
                foreach(var side in new[]{Vector2.Right,Vector2.Left,Vector2.Up,Vector2.Down})
                {
                    if(!Floor(field,xz+side*width,floor.Y-3,floor.Y+room+3,room,floor.Y,out var edge,
                        extendLower:false))
                    {clear=false;break;}
                    low=Math.Max(low,edge.Y);high=Math.Min(high,edge.Y+1.7f);
                }
                if(!clear || low+.08f>high)continue;
                floor.Y=low+.08f;
                if(!Clear(field,floor,Vector2.Right,width,room) || !Clear(field,floor,Vector2.Down,width,room))continue;
                result.Add(floor);
                if(result.Count>=maximum)return result.ToArray();
            }
        }
        return result.ToArray();
    }

    private static bool Clear(CaveField field,Vector3 floor,Vector2 side,float width,float room,
        bool surfaceAir=false,float benchCut=0)
    {
        if(surfaceAir || benchCut>0)
            return CaveGeologicalEntrance.SupportedBody(field,floor,side,width,room,benchCut);
        var lateralAxis=new Vector3(side.X,0,side.Y);
        for(int lateral=-2;lateral<=2;lateral++)
        {
            var p=floor+lateralAxis*(width*lateral*.5f);
            // The protected strip must rest on existing rock, and all of the
            // player's body must already fit in the natural cavity.
            if(field.sample(p-Vector3.Up*1.85f)<0)return false;
            // This is on the hot route-survey path. Avoid allocating an
            // array for every lateral body probe while retaining the exact
            // sample order and thresholds used for admission.
            if(field.sample(p+Vector3.Up*.12f)>-.015 ||
                field.sample(p+Vector3.Up*(room*.5f))>-.015 ||
                field.sample(p+Vector3.Up*(room-.08f))>-.015)return false;
        }
        return true;
    }

    internal static Vector3[] Path(CaveField field,Vector3 first,Vector3 last,float width,float room,double grade,
        bool surfaceAir=false,float benchCut=0)
    {
        if(!first.IsFinite()||!last.IsFinite()||!float.IsFinite(width)||width<=0||
            !float.IsFinite(room)||room<2||!double.IsFinite(grade)||grade<=0||!float.IsFinite(benchCut)||
            benchCut<0||benchCut>CaveGeologicalEntrance.MaximumBenchCutMetres)return Array.Empty<Vector3>();
        var delta=new Vector2(last.X-first.X,last.Z-first.Z);float length=delta.Length();
        if(length<4 || length>240)return Array.Empty<Vector3>();
        var side=delta.Orthogonal().Normalized();
        // Search alternate crossings of the existing empty space. These are
        // route candidates only: failure never grows a replacement tunnel.
        foreach(float bend in new[]{0f,width*2.5f,-width*2.5f,width*5,-width*5})
        {
            var middle=(first+last)*.5f+new Vector3(side.X,0,side.Y)*bend;
            var stations=new List<Vector3>{first};
            foreach(var pair in new[]{(first,middle),(middle,last)})
            {
                int count=Math.Max(1,(int)Math.Ceiling(new Vector2(pair.Item2.X-pair.Item1.X,pair.Item2.Z-pair.Item1.Z).Length()/4));
                for(int i=1;i<=count;i++)stations.Add(pair.Item1.Lerp(pair.Item2,(float)i/count));
            }
            int n=stations.Count;var distance=new float[n];
            for(int i=1;i<n;i++)distance[i]=distance[i-1]+
                new Vector2(stations[i].X-stations[i-1].X,stations[i].Z-stations[i-1].Z).Length();
            float total=distance[^1];
            if(Math.Abs(last.Y-first.Y)>total*grade*.98)continue;
            var low=new float[n];var high=new float[n];var target=new float[n];bool valid=true;
            for(int i=0;i<n && valid;i++)
            {
                var p=stations[i];var direction=stations[Math.Min(i+1,n-1)]-stations[Math.Max(i-1,0)];
                var lateral=new Vector2(-direction.Z,direction.X).Normalized();
                // Reachable elevation follows required grade from BOTH ends,
                // rather than an arbitrary +/-14m around a straight height
                // interpolation. A natural bed may crest and descend between
                // two landings on the same level. Prefer the preceding floor
                // so the search follows that continuous bed across stations.
                float before=(float)(distance[i]*grade*.98),after=(float)((total-distance[i])*grade*.98);
                low[i]=Math.Max(first.Y-before,last.Y-after);
                high[i]=Math.Min(first.Y+before,last.Y+after);
                float preferred=i==0?first.Y:target[i-1];
                if(!Floor(field,new Vector2(p.X,p.Z),low[i]-1.7f,high[i]+benchCut+.01f,room,preferred,
                    out var centerFloor,surfaceAir:surfaceAir||benchCut>0,extendLower:false)){valid=false;break;}
                for(int j=-2;j<=2;j++)
                {
                    var ground=centerFloor;
                    if(j!=0)
                    {
                        var xz=new Vector2(p.X,p.Z)+lateral*(width*j*.5f);
                        if(!Floor(field,xz,low[i]-1.7f,high[i]+benchCut+.01f,room,centerFloor.Y,
                            out ground,surfaceAir:surfaceAir||benchCut>0,extendLower:false)){valid=false;break;}
                    }
                    low[i]=Math.Max(low[i],ground.Y+.06f-benchCut);high[i]=Math.Min(high[i],ground.Y+1.7f);
                }
                // An explicitly permitted bench is a maximum local cut, not
                // a request to excavate that depth along the whole route.
                // Prefer the natural floor whenever endpoint grade and the
                // supported width allow it. Interior routing is unchanged.
                target[i]=(surfaceAir||benchCut>0)&&low[i]<=high[i]?
                    Math.Clamp(centerFloor.Y+.08f,low[i],high[i]):low[i];
                if(low[i]>high[i])valid=false;
            }
            if(!valid || first.Y<low[0]-.1f || first.Y>high[0]+.1f || last.Y<low[n-1]-.1f || last.Y>high[n-1]+.1f)continue;
            low[0]=high[0]=first.Y;low[^1]=high[^1]=last.Y;
            for(int i=1;i<n && valid;i++)
            {
                float run=new Vector2(stations[i].X-stations[i-1].X,stations[i].Z-stations[i-1].Z).Length();
                float rise=(float)(run*grade*.98);
                low[i]=Math.Max(low[i],low[i-1]-rise);high[i]=Math.Min(high[i],high[i-1]+rise);
                valid=low[i]<=high[i]+.00001f;
            }
            if(!valid)continue;
            var result=stations.ToArray();result[^1]=last;
            for(int i=n-2;i>=0;i--)
            {
                float run=new Vector2(result[i+1].X-result[i].X,result[i+1].Z-result[i].Z).Length();
                float rise=(float)(run*grade*.98),lo=Math.Max(low[i],result[i+1].Y-rise),hi=Math.Min(high[i],result[i+1].Y+rise);
                if(lo>hi+.00001f){valid=false;break;}
                result[i].Y=Math.Clamp(target[i],lo,Math.Max(lo,hi));
            }
            if(!valid)continue;
            result[0]=first;
            if(benchCut>0)result=CoalesceBench(result,low,high,width);
            // Individual segment grades are insufficient: a hairpin can lay
            // one of its finite support strips over another at a different
            // height. Try another existing-space route when that would create
            // a step; geological formation is never changed by this rejection.
            if(!CaveSupportClearance.Compatible(result,width,room,grade))continue;
            // Check intermediate body samples as well as the route stations;
            // small retained ribs cannot hide between the grid samples.
            for(int i=1;i<result.Length && valid;i++)
            {
                var d=result[i]-result[i-1];var lateral=new Vector2(-d.Z,d.X).Normalized();
                int probes=benchCut>0?Math.Max(4,(int)Math.Ceiling(new Vector2(d.X,d.Z).Length())):4;
                for(int j=0;j<=probes && valid;j++)valid=Clear(field,result[i-1].Lerp(result[i],j/(float)probes),lateral,width,room,surfaceAir,benchCut);
            }
            if(valid)return result;
        }
        return Array.Empty<Vector3>();
    }

    /// <summary>Fit the permitted bench to its surveyed height intervals.
    /// Adjacent short strips can overlap a third strip at a grade change and
    /// leave a physical riser. Coalesce collinear horizontal spans so each
    /// intermediate span is at least a support diameter. The least-deviation
    /// fit keeps the natural-floor preference, with every original sampled
    /// height interval enforced. Actual support/body and the complete finite
    /// strip envelope are checked after fitting; no check is relaxed here.</summary>
    private static Vector3[] CoalesceBench(Vector3[] points,float[] low,float[] high,float width)
    {
        int count=points.Length;
        if(count<3||count>1024)return points;
        var cost=new double[count];var previous=new int[count];
        Array.Fill(cost,double.PositiveInfinity);Array.Fill(previous,-1);cost[0]=0;
        for(int last=1;last<count;last++)
        for(int first=0;first<last;first++)
        {
            if(!double.IsFinite(cost[first]))continue;
            var a=points[first];var b=points[last];var delta=new Vector2(b.X-a.X,b.Z-a.Z);
            double lengthSquared=delta.LengthSquared();
            if(lengthSquared<(2*width+.01)*(2*width+.01)&&!(first==0&&last==count-1))continue;
            double error=.000001;bool valid=true;
            for(int sample=first+1;sample<last;sample++)
            {
                var p=points[sample];var offset=new Vector2(p.X-a.X,p.Z-a.Z);
                double fraction=offset.Dot(delta)/lengthSquared;
                // Preserve horizontal bends: this is a height fit, never a
                // shortcut through unexamined geological material.
                if(fraction<=0||fraction>=1||(offset-delta*(float)fraction).LengthSquared()>.0001f)
                {valid=false;break;}
                double y=a.Y+((double)b.Y-a.Y)*fraction;
                if(y<low[sample]-.00001||y>high[sample]+.00001){valid=false;break;}
                double difference=y-p.Y;error+=difference*difference;
            }
            double candidate=cost[first]+error;
            if(valid&&candidate<cost[last]){cost[last]=candidate;previous[last]=first;}
        }
        if(previous[^1]<0)return points;
        var result=new List<Vector3>();
        for(int i=count-1;i>=0;i=previous[i])
        {result.Add(points[i]);if(i==0)break;}
        result.Reverse();return result.ToArray();
    }
}

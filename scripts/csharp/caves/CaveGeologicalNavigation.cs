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
        float preferred,out Vector3 point)
    {
        point=default;
        if(!xz.IsFinite() || !float.IsFinite(lower) || !float.IsFinite(upper) || upper<=lower)return false;
        const float step=1.5f;
        // A source primitive can lie inside a merged void. Extend its search
        // to rock, but visit the nearest heights first: route samples normally
        // need only one or two brackets instead of rescanning the whole cavern.
        if(field.sample(new Vector3(xz.X,lower,xz.Y))<0)
        {
            double limit=CaveDepthLimit.LowerFloor(field.ground_height(new Vector3(xz.X,lower,xz.Y)),field.maximum_depth)-2;
            for(int expand=0;expand<64 && lower>limit && field.sample(new Vector3(xz.X,lower,xz.Y))<0;expand++)
                lower=Math.Max((float)limit,lower-32);
        }
        float center=Math.Clamp(preferred,lower,upper),down=center,up=center,best=float.PositiveInfinity;
        double downValue=field.sample(new Vector3(xz.X,center,xz.Y)),upValue=downValue;
        Vector3 selected=default;
        void Bracket(float low,float high,double atLow,double atHigh)
        {
            if(atLow<0 || atHigh>=0)return;
            for(int i=0;i<12;i++)
            {
                float mid=(low+high)*.5f;
                if(field.sample(new Vector3(xz.X,mid,xz.Y))<0)high=mid;else low=mid;
            }
            float score=Math.Abs(high-preferred);
            if(score>best || score==best && high>=selected.Y)return;
            var candidate=new Vector3(xz.X,high,xz.Y);
            for(int i=1;i<=4;i++)
                if(field.sample(candidate+Vector3.Up*(room*i/4))>=-.06)return;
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
                double value=field.sample(new Vector3(xz.X,next,xz.Y));
                Bracket(next,down,value,downValue);down=next;downValue=value;
            }
            if(visitUp)
            {
                float next=Math.Min(upper,up+step);
                double value=field.sample(new Vector3(xz.X,next,xz.Y));
                Bracket(up,next,upValue,value);up=next;upValue=value;
            }
        }
        point=selected;
        return float.IsFinite(best);
    }

    internal static bool Anchor(CaveField field,CaveErosionPlan.Volume volume,float width,float room,out Vector3 point)
    {
        point=default;
        var center=volume.Center;var bounds=volume.Bounds.Grow(12);
        float shift=Math.Min(volume.Radius*.34f,25);
        foreach(var offset in new[]{Vector2.Zero,Vector2.Right*shift,Vector2.Left*shift,Vector2.Up*shift,Vector2.Down*shift})
        {
            var xz=new Vector2(center.X,center.Z)+offset;
            if(!Floor(field,xz,bounds.Position.Y,bounds.End.Y,room,center.Y-volume.Height,out var floor))continue;
            float low=floor.Y,high=floor.Y+1.7f;
            bool clear=true;
            foreach(var side in new[]{Vector2.Right,Vector2.Left,Vector2.Up,Vector2.Down})
            {
                if(!Floor(field,xz+side*width,floor.Y-3,floor.Y+room+3,room,floor.Y,out var edge))
                {clear=false;break;}
                low=Math.Max(low,edge.Y);high=Math.Min(high,edge.Y+1.7f);
            }
            if(!clear || low+.08f>high)continue;
            floor.Y=low+.08f;
            if(!Clear(field,floor,Vector2.Right,width,room) || !Clear(field,floor,Vector2.Down,width,room))continue;
            point=floor;return true;
        }
        return false;
    }

    private static bool Clear(CaveField field,Vector3 floor,Vector2 side,float width,float room)
    {
        for(int lateral=-2;lateral<=2;lateral++)
        {
            var p=floor+new Vector3(side.X,0,side.Y)*(width*lateral*.5f);
            // The protected strip must rest on existing rock, and all of the
            // player's body must already fit in the natural cavity.
            if(field.sample(p-Vector3.Up*1.85f)<0)return false;
            foreach(float y in new[]{.12f,room*.5f,room-.08f})
                if(field.sample(p+Vector3.Up*y)>-.015)return false;
        }
        return true;
    }

    internal static Vector3[] Path(CaveField field,Vector3 first,Vector3 last,float width,float room,double grade)
    {
        var delta=new Vector2(last.X-first.X,last.Z-first.Z);float length=delta.Length();
        if(length<4 || length>240 || Math.Abs(last.Y-first.Y)>length*grade)return Array.Empty<Vector3>();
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
            int n=stations.Count;var low=new float[n];var high=new float[n];var target=new float[n];bool valid=true;
            for(int i=0;i<n && valid;i++)
            {
                var p=stations[i];var direction=stations[Math.Min(i+1,n-1)]-stations[Math.Max(i-1,0)];
                var lateral=new Vector2(-direction.Z,direction.X).Normalized();
                low[i]=float.NegativeInfinity;high[i]=float.PositiveInfinity;
                for(int j=-2;j<=2;j++)
                {
                    var xz=new Vector2(p.X,p.Z)+lateral*(width*j*.5f);
                    if(!Floor(field,xz,p.Y-14,p.Y+room+14,room,p.Y,out var ground)){valid=false;break;}
                    low[i]=Math.Max(low[i],ground.Y+.06f);high[i]=Math.Min(high[i],ground.Y+1.7f);
                }
                target[i]=low[i];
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
            // Individual segment grades are insufficient: a hairpin can lay
            // one of its finite support strips over another at a different
            // height. Try another existing-space route when that would create
            // a step; geological formation is never changed by this rejection.
            if(!CaveSupportClearance.Compatible(result,width,room,grade))continue;
            // Check intermediate body samples as well as the route stations;
            // small retained ribs cannot hide between the grid samples.
            for(int i=1;i<n && valid;i++)
            {
                var d=result[i]-result[i-1];var lateral=new Vector2(-d.Z,d.X).Normalized();
                for(int j=0;j<=4 && valid;j++)valid=Clear(field,result[i-1].Lerp(result[i],j*.25f),lateral,width,room);
            }
            if(valid)return result;
        }
        return Array.Empty<Vector3>();
    }
}

using Godot;
using System;

namespace PredatorIsle.Caves;

/// <summary>Admits a short surface breach into an already formed cavity.
/// The remainder must have natural body clearance and nearby rock support;
/// a distant landmark never authorizes drilling a connecting tunnel.</summary>
internal static class CaveGeologicalEntrance
{
    internal const float MaximumBreachMetres=32;
    internal const float MaximumBenchCutMetres=3.5f;
    private static readonly Vector2[] Sides={Vector2.Right,Vector2.Left,Vector2.Up,Vector2.Down};

    internal static bool FloorAnchor(CaveField field,Vector2 column,float lower,float upper,
        float width,float room,out Vector3 point,out float sampledFloor,float benchCut=0)
    {
        point=default;sampledFloor=float.NaN;
        if(!float.IsFinite(benchCut)||benchCut<0||benchCut>MaximumBenchCutMetres)return false;
        if(!CaveGeologicalNavigation.Floor(field,column,lower,upper,room,upper-room,out var floor,true))return false;
        sampledFloor=floor.Y;
        float low=floor.Y-benchCut,high=floor.Y+1.7f;
        foreach(var side in Sides)
        {
            if(!CaveGeologicalNavigation.Floor(field,column+side*width,floor.Y-3,floor.Y+room+3,room,floor.Y,out var edge,true))return false;
            low=Math.Max(low,edge.Y-benchCut);high=Math.Min(high,edge.Y+1.7f);
        }
        if(low+.08f>high)return false;
        floor.Y=Math.Clamp(floor.Y+.08f,low+.08f,high);
        if(!SupportedBody(field,floor,Vector2.Right,width,room,benchCut)||!SupportedBody(field,floor,Vector2.Down,width,room,benchCut))return false;
        point=floor;return true;
    }

    internal static bool SupportedBody(CaveField field,Vector3 floor,Vector2 lateral,float width,float room,float benchCut=0)
    {
        for(int lane=-2;lane<=2;lane++)
        {
            var point=floor+new Vector3(lateral.X,0,lateral.Y)*(width*lane*.5f);
            // Body probes in this lane share one terrain column.
            double ground=field.ground_height(point);
            double Sample(Vector3 probe)=>Math.Min(field.sample(probe),ground-probe.Y);
            if(Sample(point-Vector3.Up*1.85f)<0)return false;
            // A weathered rim may receive a bounded narrow bench cut. The
            // upper body already has to be natural/composite air; this cannot
            // authorize tunnelling through a wall or excavating a new room.
            float first=Math.Min(benchCut+.12f,room-.08f);
            for(float y=first;y<room-.08f;y+=.75f)
                if(Sample(point+Vector3.Up*y)>-.015)return false;
            if(Sample(point+Vector3.Up*(room-.08f))>-.015)return false;
        }
        return true;
    }

    private static double SurfaceSample(CaveField field,Vector3 point)=>
        Math.Min(field.sample(point),field.ground_height(point)-point.Y);

    /// <summary>Follows the existing terrain/cave floor into a weathered rim.
    /// A genuinely buried opening may instead need a short straight breach;
    /// even that is bounded, supported and surveyed against the original field.
    /// This never invokes the legacy terrain-roof route envelope.</summary>
    internal static Vector3[] Path(CaveField field,Vector3 first,Vector3 last,
        float width,float room,double grade,float benchCut=0)
    {
        if(!first.IsFinite()||!last.IsFinite()||!float.IsFinite(width)||width<=0||
            !float.IsFinite(room)||room<2||!double.IsFinite(grade)||grade<=0||grade>.5||
            !float.IsFinite(benchCut)||benchCut<0||benchCut>MaximumBenchCutMetres)return Array.Empty<Vector3>();
        var natural=CaveGeologicalNavigation.Path(field,first,last,width,room,grade,
            surfaceAir:true,benchCut:benchCut);
        if(natural.Length>1)return natural;
        var delta=last-first;float length=new Vector2(delta.X,delta.Z).Length();
        if(length<2||length>MaximumBreachMetres||Math.Abs(delta.Y)>length*grade*.98)return Array.Empty<Vector3>();
        int count=Math.Max(1,(int)Math.Ceiling(length/2));
        var path=new Vector3[count+1];var lateral=new Vector3(-delta.Z,0,delta.X).Normalized();
        for(int i=0;i<=count;i++)
        {
            var p=first.Lerp(last,(float)i/count);path[i]=p;
            // Excavating a short hillside lip is permitted; spanning an
            // unsupported gap is not. The finite protected slab must bear
            // on actual pre-existing rock throughout the breach footprint.
            for(int lane=-2;lane<=2;lane++)
                if(SurfaceSample(field,p+lateral*(width*lane*.5f)-Vector3.Up*1.85f)<0)
                    return Array.Empty<Vector3>();
        }
        return CaveSupportClearance.Compatible(path,width,room,grade)&&
            Survey(field,path,width,room,out _,out _,benchCut)?path:Array.Empty<Vector3>();
    }

    internal static bool Survey(CaveField field,Vector3[] path,float width,float room,
        out int naturalStation,out float excavatedRun,float benchCut=0)
    {
        naturalStation=-1;excavatedRun=0;
        if(!float.IsFinite(benchCut)||benchCut<0||benchCut>MaximumBenchCutMetres||path.Length<2||!float.IsFinite(width)||!float.IsFinite(room)||width<=0||room<=0)return false;
        foreach(var point in path)if(!point.IsFinite())return false;
        float distance=0;int lastUnnaturalSegment=-1;
        for(int i=1;i<path.Length;i++)
        {
            var delta=path[i]-path[i-1];var horizontal=new Vector2(delta.X,delta.Z);
            float run=horizontal.Length();if(run<.001f)return false;
            var lateral=horizontal.Orthogonal()/run;
            int count=Math.Max(1,(int)Math.Ceiling(run));
            for(int j=0;j<=count;j++)
            {
                float fraction=(float)j/count,station=distance+run*fraction;
                if(SupportedBody(field,path[i-1].Lerp(path[i],fraction),lateral,width,room,benchCut))continue;
                // Check the actual newly excavated run, rather than classifying
                // a route by its metadata or counting graph nodes.
                if(station>MaximumBreachMetres)return false;
                excavatedRun=station;lastUnnaturalSegment=i-1;
            }
            distance+=run;
        }
        var finalDirection=path[^1]-path[^2];
        if(!SupportedBody(field,path[^1],new Vector2(-finalDirection.Z,finalDirection.X).Normalized(),width,room,benchCut))return false;
        naturalStation=lastUnnaturalSegment+1;
        // Include the last partially drilled segment in the conservative
        // bound. Its endpoint must itself be within the short breach budget.
        float cut=0;for(int i=1;i<=naturalStation;i++)cut+=new Vector2(path[i].X-path[i-1].X,path[i].Z-path[i-1].Z).Length();
        if(cut>MaximumBreachMetres+.0001f)return false;
        excavatedRun=cut;return true;
    }
}

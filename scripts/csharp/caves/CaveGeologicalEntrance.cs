using Godot;
using System;

namespace PredatorIsle.Caves;

/// <summary>Admits a short surface breach into an already formed cavity.
/// The remainder must have natural body clearance and nearby rock support;
/// a distant landmark never authorizes drilling a connecting tunnel.</summary>
internal static class CaveGeologicalEntrance
{
    internal const float MaximumBreachMetres=32;
    private static readonly Vector2[] Sides={Vector2.Right,Vector2.Left,Vector2.Up,Vector2.Down};

    internal static bool FloorAnchor(CaveField field,Vector2 column,float lower,float upper,
        float width,float room,out Vector3 point,out float sampledFloor)
    {
        point=default;sampledFloor=float.NaN;
        if(!CaveGeologicalNavigation.Floor(field,column,lower,upper,room,upper-room,out var floor))return false;
        sampledFloor=floor.Y;
        float low=floor.Y,high=floor.Y+1.7f;
        foreach(var side in Sides)
        {
            if(!CaveGeologicalNavigation.Floor(field,column+side*width,floor.Y-3,floor.Y+room+3,room,floor.Y,out var edge))return false;
            low=Math.Max(low,edge.Y);high=Math.Min(high,edge.Y+1.7f);
        }
        if(low+.08f>high)return false;
        floor.Y=low+.08f;
        if(!SupportedBody(field,floor,Vector2.Right,width,room)||!SupportedBody(field,floor,Vector2.Down,width,room))return false;
        point=floor;return true;
    }

    internal static bool SupportedBody(CaveField field,Vector3 floor,Vector2 lateral,float width,float room)
    {
        for(int lane=-2;lane<=2;lane++)
        {
            var point=floor+new Vector3(lateral.X,0,lateral.Y)*(width*lane*.5f);
            if(field.sample(point-Vector3.Up*1.85f)<0)return false;
            if(field.sample(point+Vector3.Up*.12f)>-.015||field.sample(point+Vector3.Up*(room*.5f))>-.015||
               field.sample(point+Vector3.Up*(room-.08f))>-.015)return false;
        }
        return true;
    }

    internal static bool Survey(CaveField field,Vector3[] path,float width,float room,
        out int naturalStation,out float excavatedRun)
    {
        naturalStation=-1;excavatedRun=0;
        if(path.Length<2||!float.IsFinite(width)||!float.IsFinite(room)||width<=0||room<=0)return false;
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
                if(SupportedBody(field,path[i-1].Lerp(path[i],fraction),lateral,width,room))continue;
                // Check the actual newly excavated run, rather than classifying
                // a route by its metadata or counting graph nodes.
                if(station>MaximumBreachMetres)return false;
                excavatedRun=station;lastUnnaturalSegment=i-1;
            }
            distance+=run;
        }
        var finalDirection=path[^1]-path[^2];
        if(!SupportedBody(field,path[^1],new Vector2(-finalDirection.Z,finalDirection.X).Normalized(),width,room))return false;
        naturalStation=lastUnnaturalSegment+1;
        // Include the last partially drilled segment in the conservative
        // bound. Its endpoint must itself be within the short breach budget.
        float cut=0;for(int i=1;i<=naturalStation;i++)cut+=new Vector2(path[i].X-path[i-1].X,path[i].Z-path[i-1].Z).Length();
        if(cut>MaximumBreachMetres+.0001f)return false;
        excavatedRun=cut;return true;
    }
}

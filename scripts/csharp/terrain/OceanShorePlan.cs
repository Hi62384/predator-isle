using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Terrain;

/// <summary>Bounded visual-only contour planner. Samples published fine
/// terrain products, not the procedural terrain generator or physics server.</summary>
internal sealed class OceanShorePlan
{
    internal const int MaximumSegments=16;
    internal const int GridSide=19;
    internal const float Step=4f;
    internal const float Radius=36f;
    internal readonly record struct Anchor(Vector2 Position,Vector2 Shoreward,float Width,float Strength,float Phase,float Speed=1.55f);
    private readonly record struct Candidate(Anchor Anchor,float DistanceSquared);
    private readonly float[] heights=new float[GridSide*GridSide];
    private readonly List<Candidate> candidates=new(GridSide*GridSide);
    private readonly Anchor[] anchors=new Anchor[MaximumSegments];
    internal int Count{get;private set;}
    internal int Samples{get;private set;}
    internal Vector2 Origin{get;private set;}
    internal ReadOnlySpan<Anchor> Anchors=>anchors.AsSpan(0,Count);

    internal void Rebuild(Vector2 focus,float sea,Func<Vector2,float?> heightAt,Func<Vector2,bool> blocked)
    {
        Count=0;Samples=0;candidates.Clear();
        if(!focus.IsFinite()||!float.IsFinite(sea))return;
        Origin=(focus/Step).Floor()*Step;
        const int half=GridSide/2;
        Vector2 lower=Origin-Vector2.One*(half*Step);
        float target=sea-1.25f;
        float Sample(Vector2 p)
        {
            if(blocked(p))return float.NaN;
            Samples++;
            float? value=heightAt(p);
            return value is { } h&&float.IsFinite(h)?h:float.NaN;
        }
        for(int z=0;z<GridSide;z++)for(int x=0;x<GridSide;x++)
            heights[x+z*GridSide]=Sample(lower+new Vector2(x,z)*Step);

        // Marching-square crossings of the nearshore depth contour. A
        // saddle, missing fine data, or cliff is not a safe visual anchor.
        for(int z=0;z<GridSide-1;z++)for(int x=0;x<GridSide-1;x++)
        {
            int i=x+z*GridSide;
            float a=heights[i],b=heights[i+1],c=heights[i+GridSide],d=heights[i+GridSide+1];
            if(!float.IsFinite(a)||!float.IsFinite(b)||!float.IsFinite(c)||!float.IsFinite(d))continue;
            if(Math.Min(Math.Min(a,b),Math.Min(c,d))>target||
                Math.Max(Math.Max(a,b),Math.Max(c,d))<target)continue;
            Vector2 gradient=new(((b-a)+(d-c))/(2*Step),((c-a)+(d-b))/(2*Step));
            float slope=gradient.Length();
            if(slope<.025f||slope>.85f)continue;
            Vector2 p=lower+new Vector2(x,z)*Step;
            Vector2 sum=Vector2.Zero;int crossings=0;
            void Cross(Vector2 from,Vector2 to,float h0,float h1)
            {
                if((h0<target)==(h1<target)||Math.Abs(h1-h0)<.00001f)return;
                sum+=from.Lerp(to,Math.Clamp((target-h0)/(h1-h0),0,1));crossings++;
            }
            Cross(p,p+new Vector2(Step,0),a,b);
            Cross(p+new Vector2(Step,0),p+Vector2.One*Step,b,d);
            Cross(p+Vector2.One*Step,p+new Vector2(0,Step),d,c);
            Cross(p+new Vector2(0,Step),p,c,a);
            if(crossings!=2)continue;
            Vector2 center=sum/2;
            float distance=center.DistanceSquaredTo(focus);
            if(distance>Radius*Radius)continue;
            Vector2 normal=gradient/slope;
            Vector2 approach=OceanShoreField.Approach(center,normal);
            Vector2 tangent=new(approach.Y,-approach.X);
            float group=.5f+.5f*MathF.Sin(center.Dot(new Vector2(.063f,.027f)));
            float width=Mathf.Lerp(9f+3.5f*group,6.5f,Mathf.SmoothStep(.18f,.65f,slope));
            // Check the whole bounded sheet/spray footprint. No effect is
            // allowed in excluded cave columns or unsupported terrain.
            bool valid=true;
            for(int along=-1;along<=1;along++)
            {
                Vector2 line=center+tangent*(along*width*.5f);
                float offshore=Sample(line-approach*6f),shore=Sample(line+approach*5f);
                float middle=Sample(line);
                if(!float.IsFinite(offshore)||!float.IsFinite(shore)||!float.IsFinite(middle)||
                    offshore>target+.45f||shore<offshore+.10f||middle>sea+.1f)
                {valid=false;break;}
            }
            if(!valid)continue;
            float strength=Math.Clamp((slope-.025f)/.28f,0,1);
            float phase=OceanShoreField.PhaseOffset(center)+.10f*1.25f/Math.Max(slope,.07f);
            phase-=MathF.Floor(phase);
            float speed=Math.Clamp(.155f/Math.Max(.03f,(normal*.10f-OceanShoreField.PhaseGradient(center)).Length()),1f,2.4f);
            candidates.Add(new(new(center,approach,width,strength*(.7f+.3f*group),phase,speed),distance));
        }
        candidates.Sort(static (a,b)=>
        {
            int order=a.DistanceSquared.CompareTo(b.DistanceSquared);
            if(order!=0)return order;
            order=a.Anchor.Position.X.CompareTo(b.Anchor.Position.X);
            return order!=0?order:a.Anchor.Position.Y.CompareTo(b.Anchor.Position.Y);
        });
        foreach(var candidate in candidates)
        {
            bool separated=true;
            for(int i=0;i<Count;i++)
                if(anchors[i].Position.DistanceTo(candidate.Anchor.Position)<.72f*(anchors[i].Width+candidate.Anchor.Width)*.5f)
                {separated=false;break;}
            if(!separated)continue;
            anchors[Count++]=candidate.Anchor;
            if(Count==MaximumSegments)break;
        }
    }

    // Sample exactly the triangles used by the published fine ring grid.
    // No conversion of Godot packed arrays, no additional canonical query.
    internal static bool TryHeight(TerrainRingMeshGeometry.Data data,Vector2 point,out float height,bool allowCoarse=false)
    {
        height=0;
        if((!allowCoarse&&data.Patch.Key.Z!=0)||data.Products is not {} products||
            !data.Patch.Contains(point.X,point.Y))return false;
        var axis=data.Topology.Axis.Span;
        int row=axis.Length;
        if(row<2||products.Vertices.Length!=row*row)return false;
        double x=(point.X-data.Patch.OriginX)/data.Patch.Size*data.Topology.Denominator;
        double z=(point.Y-data.Patch.OriginZ)/data.Patch.Size*data.Topology.Denominator;
        static int Cell(ReadOnlySpan<int> knots,double v)
        {
            int low=0,high=knots.Length-1;
            while(high-low>1){int mid=(low+high)/2;if(knots[mid]<=v)low=mid;else high=mid;}
            return low;
        }
        int ix=Cell(axis,x),iz=Cell(axis,z);
        float u=(float)Math.Clamp((x-axis[ix])/(axis[ix+1]-axis[ix]),0,1);
        float v=(float)Math.Clamp((z-axis[iz])/(axis[iz+1]-axis[iz]),0,1);
        int i=ix+iz*row;
        float a=products.Vertices[i].Y,b=products.Vertices[i+1].Y;
        float c=products.Vertices[i+row].Y,d=products.Vertices[i+row+1].Y;
        height=u+v<=1?a+(b-a)*u+(c-a)*v:d+(c-d)*(1-u)+(b-d)*(1-v);
        return float.IsFinite(height);
    }
}

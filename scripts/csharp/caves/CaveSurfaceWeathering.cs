using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PredatorIsle.Caves;

/// <summary>
/// Local roof failure and surface weathering of an already invaded formation.
/// Overburden, unsupported span, mineral resistance, jointing and recharge
/// decide whether rock is removed. No landmark, route, walking grade or player
/// clearance is an input. Navigation and surface streaming consume the result.
/// </summary>
internal static class CaveSurfaceWeathering
{
    internal readonly record struct Opening(int ParentVolume, Vector3 Surface,
        CaveErosionPlan.Volume[] Volumes, Aabb Bounds, double Overburden,
        double UnsupportedSpan, double FailureRatio);

    internal static IReadOnlyList<Opening> Build(CaveErosionPlan.Plan formation, CaveField field,
        Vector2 origin, float regionSize, long seed, Func<Vector2,double> surface,
        Func<Vector2,double> water, Func<CaveErosionPlan.Volume,bool> admission)
    {
        IReadOnlyList<Opening> result=Array.Empty<Opening>();
        foreach(string stage in BuildSteps(formation,field,origin,regionSize,seed,surface,water,admission,value=>result=value))
            CaveJobCancellation.Checkpoint();
        return result;
    }
    internal static IEnumerable<string> BuildSteps(CaveErosionPlan.Plan formation,CaveField field,
        Vector2 origin,float regionSize,long seed,Func<Vector2,double> surface,
        Func<Vector2,double> water,Func<CaveErosionPlan.Volume,bool> admission,
        Action<IReadOnlyList<Opening>> complete)
    {
        var result=new List<Opening>();
        var examined=new HashSet<Vector2I>();
        // A bounded survey of the shallow formation is sufficient: deeply
        // buried aquifers do not demand an opening. Stable ties are independent
        // of discovery, job scheduling and neighbouring region availability.
        var candidates=Enumerable.Range(0,formation.Volumes.Count)
            .OrderBy(i=>surface(Xz(formation.Volumes[i].Center))-formation.Volumes[i].Bounds.End.Y)
            .ThenBy(i=>i).Take(32);
        foreach(int parent in candidates)
        {
            var host=formation.Volumes[parent];
            foreach(var point in new[]{host.A,host.Center,host.B})
            {
                yield return "surface-weathering";
                var xz=Xz(point);var key=(Vector2I)(xz*.125f).Floor();
                if(!examined.Add(key)||xz.X<origin.X+24||xz.Y<origin.Y+24||
                    xz.X>origin.X+regionSize-24||xz.Y>origin.Y+regionSize-24)continue;
                double ground=surface(xz),sea=water(xz);
                if(!double.IsFinite(ground)||!double.IsFinite(sea)||ground<=sea+6)continue;
                if(!Ceiling(field,xz,(float)ground,out float roof))continue;
                double cover=ground-roof;
                var rock=CaveGeology.At(new Vector3(xz.X,(float)((ground+roof)*.5),xz.Y),seed);
                var inside=new Vector3(xz.X,roof-4,xz.Y);
                if(field.sample(inside)>-.5)continue;
                double span=UnsupportedSpan(field,inside);
                double rain=CaveGeology.Sample(new Vector3(xz.X,0,xz.Y),seed+2107,380);
                double exposure=12+(30*rock.Solubility*rock.Discharge+42*rock.Fracture*rock.Weakness)*(.5+rain)+
                    span*rock.Collapse*.35;
                double failure=span*(.25+rock.Weakness+rock.Collapse)/
                    ((cover+4)*(.45+.55*rock.Hardness));
                if(cover>exposure||failure<1)continue;
                float radius=Math.Clamp((float)(span*(.45+.55*rock.Weakness)+cover*.3),10,76);
                if(result.Any(p=>Xz(p.Surface).DistanceTo(xz)<radius+Math.Max(p.Bounds.Size.X,p.Bounds.Size.Z)*.35f+24))continue;
                float height=(float)(6+14*rock.Collapse);
                var fracture=rock.FractureNormal.Cross(Vector3.Up).Normalized();
                if(fracture.LengthSquared()<.1f)fracture=Vector3.Right;
                var offset=fracture*(float)(cover*(rock.Fracture-.5)*.32);
                var lower=inside;var upper=new Vector3(xz.X,(float)ground+height*.7f,xz.Y)+offset;
                var middle=lower.Lerp(upper,.52f)+rock.Grain*(float)(cover*.12*rock.Anisotropy);
                var cell=new Vector3I(key.X,Mathf.FloorToInt(roof/8),key.Y);
                var volumes=new[]{
                    new CaveErosionPlan.Volume(lower,middle,radius*.78f,height,cell,failure),
                    new CaveErosionPlan.Volume(middle,upper,radius,height*1.2f,cell,failure)};
                bool dry=true;
                float extent=radius+CaveGeologicalSurface.AxisBound+4;
                foreach(var delta in new[]{Vector2.Zero,Vector2.Right,Vector2.Left,Vector2.Up,Vector2.Down,
                    new Vector2(.707107f,.707107f),new Vector2(-.707107f,.707107f),
                    new Vector2(.707107f,-.707107f),new Vector2(-.707107f,-.707107f)})
                {
                    var column=xz+delta*extent;
                    double top=surface(column),level=water(column);
                    if(!double.IsFinite(top)||!double.IsFinite(level)||top<=level+4){dry=false;break;}
                }
                if(!dry||volumes.Any(v=>!CaveField.FitsSpatialIndex(v.A,v.B,new Vector2(v.Radius,v.Height),7,8)||!admission(v)))continue;
                var lip=new Vector3(xz.X,(float)ground,xz.Y);
                var warpedLip=CaveGeologicalSurface.Warp(lip,CaveGeologicalSurface.FoldSeed(seed),field.StratigraphyEnabled);
                if(volumes.Min(v=>v.Distance(warpedLip))>=-1)continue;
                var bounds=volumes[0].Bounds.Merge(volumes[1].Bounds).Grow(CaveGeologicalSurface.AxisBound+4);
                result.Add(new Opening(parent,lip,volumes,bounds,cover,span,failure));
                if(result.Count>=6){complete(result);yield break;}
            }
        }
        complete(result);
    }

    private static bool Ceiling(CaveField field,Vector2 column,float ground,out float roof)
    {
        roof=0;float previous=ground+1;
        for(float y=ground-2;y>=ground-78;y-=3)
        {
            if(field.sample(new Vector3(column.X,y,column.Y))>=-.25){previous=y;continue;}
            float low=y,high=previous;
            for(int i=0;i<12;i++)
            {
                float middle=(low+high)*.5f;
                if(field.sample(new Vector3(column.X,middle,column.Y))<0)low=middle;else high=middle;
            }
            roof=low;return true;
        }
        return false;
    }

    private static double UnsupportedSpan(CaveField field,Vector3 inside)
    {
        double total=0;
        for(int direction=0;direction<8;direction++)
        {
            float angle=direction*MathF.Tau/8;
            var axis=new Vector3(MathF.Cos(angle),0,MathF.Sin(angle));
            float distance=4;
            while(distance<96&&field.sample(inside+axis*distance)<-.5)distance+=4;
            total+=distance;
        }
        return total/8;
    }
    private static Vector2 Xz(Vector3 point)=>new(point.X,point.Z);
}

using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Caves;

/// <summary>
/// Bounded world-space fracture and dissolution growth. It produces the
/// underground void spines before any traversal nodes are selected. The
/// caller supplies admission against actual terrain and protected geometry.
/// </summary>
internal static class CaveErosionPlan
{
    internal readonly record struct Sweep(Vector3 A,Vector3 B,float Width,float Height,int Parent);
    private readonly record struct Tip(Vector3 Point,Vector2 Heading,int Parent,int Generation);

    internal static List<Sweep> Grow(Vector3 origin,long seed,int budget,
        Func<Vector3,Vector3,float,float,bool> admit)
    {
        var output=new List<Sweep>();
        if(!origin.IsFinite()||budget<=0)return output;
        budget=Math.Min(budget,128);
        var start=CaveGeology.At(origin,seed);
        var initial=new Vector2(start.Grain.X,start.Grain.Z).Normalized();
        if(initial.LengthSquared()<.5f)initial=Vector2.Right;
        var tips=new List<Tip>{new(origin,initial,-1,0)};
        int proposal=0;
        while(tips.Count>0&&output.Count<budget&&proposal<budget*10)
        {
            int selected=(int)(CaveGeology.Hash(proposal,19,31,seed)*tips.Count);
            var tip=tips[selected];tips.RemoveAt(selected);
            var rock=CaveGeology.At(tip.Point,seed);
            var grain=new Vector2(rock.Grain.X,rock.Grain.Z).Normalized();
            if(grain.Dot(tip.Heading)<0)grain=-grain;
            for(int attempt=0;attempt<4;attempt++)
            {
                long key=proposal++;
                double Random(long salt)=>CaveGeology.Hash(key,salt,tip.Generation,seed);
                double turn=(Random(43)-.5)*(1.1-rock.Fracture*.55);
                var direction=tip.Heading.Lerp(grain,(float)(.18+rock.Fracture*.47)).Rotated((float)turn).Normalized();
                float length=(float)(24+rock.Discharge*29+Random(61)*18);
                // A bounded pitch permits later derivation of a walking path;
                // independently branching sweeps may still form larger 3-D voids.
                float pitch=(float)Math.Clamp(rock.Grain.Y*.18+(Random(79)-.5)*.10,-.16,.16);
                var end=tip.Point+new Vector3(direction.X*length,pitch*length,direction.Y*length);
                var endRock=CaveGeology.At(end,seed);
                float width=(float)(5+Math.Pow((rock.Dissolution+endRock.Dissolution)*.5,1.3)*55);
                float height=(float)(7+endRock.Fracture*11+endRock.Bedding*endRock.Bedding*35);
                if(!admit(tip.Point,end,width,height))continue;
                int index=output.Count;
                output.Add(new Sweep(tip.Point,end,width,height,tip.Parent));
                tips.Add(new Tip(end,direction,index,tip.Generation+1));
                // A second front follows a different fracture through the
                // same connected void; no fixed branch interval or template.
                if(output.Count+tips.Count<budget&&Random(97)<rock.Fracture*.38)
                    tips.Add(new Tip(end,direction.Rotated((float)((Random(113)-.5)*2.4)),index,tip.Generation+1));
                break;
            }
        }
        return output;
    }
}

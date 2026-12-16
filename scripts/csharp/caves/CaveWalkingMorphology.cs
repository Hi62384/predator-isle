using Godot;
using System;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;
using static PredatorIsle.Caves.CaveField;

namespace PredatorIsle.Caves;

/// <summary>
/// Excavation around a protected walking skeleton. A route is only a clearance
/// and floor guarantee; it is not the silhouette of the cave. A few large,
/// independently oriented rock-removal primitives per reach produce genuinely
/// different cross sections without adding a second dense path to the index.
/// All excavation stays on or above its local floor and below the closed roof.
/// </summary>
internal static class CaveWalkingMorphology
{
    internal const int MaximumVolumesPerEdge=48;
    internal const float MaximumRadius=24,MaximumRoofHeight=36;

    internal static A Build(D edge,Func<double,double,double> height,long seed,double roof)
    {
        var result=new A();
        if(!Flag(edge,"tunnel_first"))return result;
        var points=edge["points"].AsVector3Array();
        if(points.Length<5)return result;
        float width=(float)Num(edge,"half_width"),room=(float)Num(edge,"headroom");
        // Do not enlarge the open trench, the transition, or its immediate
        // seam halo. The exact previously admitted surface remains intact.
        int first=Flag(edge,"entrance")?Math.Clamp(Int(edge,"natural_entry_station",points.Length)+5,0,points.Length-1):0;
        for(int i=first;i+4<points.Length&&result.Count<MaximumVolumesPerEdge;)
        {
            var start=points[i];
            double R(int salt)=>CaveGeology.Hash((long)MathF.Floor(start.X),(long)MathF.Floor(start.Y),
                (long)MathF.Floor(start.Z),unchecked(seed+salt*104729L));
            // Change the spacing as well as the cross section. Short narrow
            // reaches remain between excavated volumes; there is no repeating
            // sinusoidal widening of the entire tunnel.
            // Give ordinary low connectors actual space between caverns.
            // Previous macro volumes were 24–48m apart, often overlapping
            // continuously; it erased almost every narrow passage.
            int end=Math.Min(points.Length-1,i+5+(int)(R(1)*5));
            int mid=(i+end)/2;
            var p=points[mid];var tangent=points[end]-start;tangent.Y=0;
            if(tangent.LengthSquared()<1){i=end;continue;}
            tangent=tangent.Normalized();
            var side=new Vector3(-tangent.Z,0,tangent.X)*(R(2)<.5?1:-1);
            // The excavation follows local fracture/bedding orientation
            // independently of the protected walking direction.
            float turn=(float)((R(10)-.5)*1.7);
            var grain=(tangent*MathF.Cos(turn)+side*MathF.Sin(turn)).Normalized();
            // Choose morphology independently rather than cycle through the
            // same repeating fissure/gallery/vault sequence on every reach.
            // Distinct but deliberately non-uniform frequencies: most
            // intervals are low lateral dissolutions, fewer are galleries,
            // and occasional large vaults preserve the existing grandeur.
            double morphologyRoll=R(9);
            int form=morphologyRoll<.58?0:morphologyRoll<.88?1:2;
            // Skip occasional bands entirely; they are the narrow connections
            // between larger voids, not another decorative displacement.
            int next=Math.Min(points.Length-1,end+5+(int)(R(8)*10));
            if(R(3)<.38){i=next;continue;}
            float span=Math.Min(34,new Vector2(points[end].X-start.X,points[end].Z-start.Z).Length());
            float radius=form==0?Math.Max(width+1,6+(float)R(4)*3):
                form==1?Math.Max(width+4,12+(float)R(4)*8):Math.Max(width+5,15+(float)R(4)*9);
            radius=Math.Min(MaximumRadius,radius);
            // Previously every narrow fissure was excavated up to 32m
            // tall; it turned the majority of connectors into towering
            // shafts even when the protected walking envelope was 3m.
            float requested=form==0?Math.Max(room+1,7.5f+(float)R(5)*5):
                form==1?Math.Max(room+1,8+(float)R(5)*5):22+(float)R(5)*14;
            // A gallery crosses the path at an oblique angle and spreads into
            // one side. A fissure rises along a slanted joint. A vault has a
            // shorter, much broader independent dissolution axis.
            Vector3 a=p-grain*(span*(float)(.12+R(11)*.16)),b=p;
            if(form==0)b+=grain*(span*.66f)+side*(radius*.40f);
            else if(form==1)b+=grain*(span*.75f)+side*(radius*.62f);
            else b+=grain*(span*.52f)+side*(radius*.54f);
            // Measure the whole proposed envelope, not just the route's
            // centre. The scalar's existing closed-roof cap is an additional
            // exact constraint between these conservative terrain probes.
            float minX=Math.Min(a.X,b.X)-radius,maxX=Math.Max(a.X,b.X)+radius;
            float minZ=Math.Min(a.Z,b.Z)-radius,maxZ=Math.Max(a.Z,b.Z)+radius;
            double available=double.PositiveInfinity;
            for(int z=0;z<=2;z++)for(int x=0;x<=2;x++)
            {
                double ground=height(minX+(maxX-minX)*x*.5,minZ+(maxZ-minZ)*z*.5);
                if(!double.IsFinite(ground))available=double.NegativeInfinity;
                else available=Math.Min(available,ground-p.Y-roof-1);
            }
            float rise=form==0?Math.Min(5,radius*.5f):form==2?Math.Min(3,radius*.2f):.6f;
            float ceiling=(float)Math.Min(requested,available-rise-.4);
            if(ceiling<Math.Max(room+1,7)){i=next;continue;}
            int primitive=form==1?0:4;
            float vertical=primitive==4?ceiling*.5f:ceiling;
            a.Y=p.Y+.2f+(primitive==4?vertical:0);
            b.Y=a.Y+rise;
            int style=CavePassageProfile.RockStyle; // locally weathered, blended rock volume
            if(!CaveField.FitsSpatialIndex(a,b,new Vector2(radius,vertical),primitive,style)){i=next;continue;}
            result.Add(new D{
                ["shape"]=form==0?"fissure":form==1?"gallery":"vault",
                ["a"]=a,["b"]=b,["radius"]=radius,["height"]=vertical,["primitive"]=primitive,["style"]=style,
                ["anchor"]=p,["direction"]=tangent,["start_station"]=i,["end_station"]=end,
                ["clearance_roof_m"]=available-ceiling-rise,["ceiling_m"]=ceiling+rise});
            i=next;
        }
        return result;
    }
}

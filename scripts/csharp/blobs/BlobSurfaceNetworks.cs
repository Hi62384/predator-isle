using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>Bounded local connective anatomy. Each strand grows from an
/// actual visible triangle on the extracted shell or a seated feature
/// module. Bridges have two buried ends; drapes and cords share the
/// existing continuous deformation with low-cost independent tip motion.
/// None of these details enlarge the global extraction grid.</summary>
public partial class BlobOrganismPipeline
{
    internal const int NetworkLimit=144,NetworkTriangleLimit=21000,VeilLimit=10;
    internal const int StructuralTriangleLimit=16500,EnrichmentLimit=32,EnrichmentSacLimit=6;
    private const int NetworkSheetRows=4,NetworkSheetColumns=3;
    private readonly record struct NetworkSeat(Vector3 Point,Vector3 Normal,Color Color,int Tissue,int Triangle,int Owner);
    // Compact organs have a different aspect ratio from hanging vines.
    // Preserve the strict strand validator for strands; validate a swollen
    // sweep using its actual varying radius and forward tangent instead.
    internal static bool ValidCompactGrowthPath(Vector3[] points,float[] widths,Vector3 axis,float size)
    {
        if(points.Length<4||points.Length!=widths.Length||!float.IsFinite(size)||size<=0||
            !axis.IsFinite()||axis.LengthSquared()<.5f)return false;
        axis=axis.Normalized();
        float widest=0,length=0,previousLength=0;
        Vector3 previous=Vector3.Zero;
        for(int i=0;i<points.Length;i++)
        {
            if(!points[i].IsFinite()||!float.IsFinite(widths[i])||widths[i]<=0)return false;
            widest=Math.Max(widest,widths[i]);
            if(i==0)continue;
            var delta=points[i]-points[i-1];float distance=delta.Length();
            if(distance<Math.Max(.0015f,Math.Min(widths[i],widths[i-1])*.10f)||distance>size*.30f)return false;
            var tangent=delta/distance;
            if(tangent.Dot(axis)<.12f)return false;
            if(i>1)
            {
                if(tangent.Dot(previous)<.55f)return false;
                float curvature=(tangent-previous).Length()/Math.Max(.001f,(distance+previousLength)*.5f);
                if(curvature*Math.Max(widths[i-1],Math.Max(widths[i-2],widths[i]))>.82f)return false;
            }
            length+=distance;previous=tangent;previousLength=distance;
        }
        return widest<=size*.10f&&widths[0]<=widest*.55f&&widths[^1]<=widest*.45f&&
            length>widest*2.05f&&(points[^1]-points[0]).Dot(axis)>widest*1.75f;
    }

    private void BuildSurfaceNetworks(D body,A output,bool materials)
    {
        if(B(dna,"soft_roller")||B(dna,"explicit_roll")||S(dna,"profile")=="smooth_mimic"||
            N(Controls,"fibers")<.15||N(Controls,"detail")<.15||N(Controls,"combinations")<.15)return;
        float size=(float)Size;int quality=dna["quality"].AsInt32();
        int target=Math.Clamp((int)Math.Round((quality==0?66:92)*Math.Min(1,N(Controls,"fibers"))*
            Math.Min(1,N(Controls,"detail"))*Math.Min(1,N(Controls,"combinations"))),0,NetworkLimit);
        if(target<4)return;
        // Reserve the exact maximum cost of a 12-ring, six-sided closed
        // fringe tube (144 triangles) before large supports use the budget.
        // Lower detail/fiber controls retain proportionately fewer strands.
        int reservedFringe=materials&&N(dna,"wetness")>.18&&N(Controls,"detail")>.15
            ?Math.Min(quality==0?8:12,target/5):0;
        int activeTriangleLimit=StructuralTriangleLimit-reservedFringe*144;
        using var random=new RandomNumberGenerator{Seed=unchecked((ulong)dna["seed"].AsInt64()*982451653UL+10909UL)};
        float R(float a,float b)=>random.RandfRange(a,b);
        var shell=new BlobModuleProjection.Source(body);
        float ground=shell.Vertices.Min(p=>p.Y)+size*.018f;
        var modules=new Dictionary<int,BlobModuleProjection.Source>();
        foreach(var value in output)
        {
            var item=value.AsGodotDictionary();var host=item["feature"].AsGodotDictionary();
            if(host.TryGetValue("module_kind",out var module)&&module.AsString() is "face" or "nest" or "cavity")
                modules[host["id"].AsInt32()]=new BlobModuleProjection.Source(item["mesh"].AsGodotDictionary());
        }
        var hosts=new List<(D Feature,float Score)>();
        foreach(var value in features)
        {
            var host=value.AsGodotDictionary();string kind=S(host,"feature_type");
            if(B(host,"omitted")||B(host,"subtract")||host.ContainsKey("points")||
                !Is(kind,"porous_mantle","inflated_sac","embedded_face","hanging_lobe","primary_mass"))continue;
            if(V(host,"radii").Length()<size*.28f)continue;
            float rank=kind=="porous_mantle"?2.9f:kind=="inflated_sac"?2.4f:kind=="embedded_face"?2.2f:kind=="hanging_lobe"?1.6f:1;
            hosts.Add((host,rank+R(0,1.4f)));
        }
        hosts.Sort((a,b)=>b.Score.CompareTo(a.Score));
        var usedHosts=new List<Vector3>();var allRoots=new List<Vector3>();
        int total=0,triangles=0,groups=0;
        // Reserve coverage for broad veils and draped strands BEFORE the
        // individual host loop consumes its budget. A sparse body receives
        // detail even when it has few nominated anatomical hosts.
        if(N(Controls,"membranes")>.15||N(Controls,"fibers")>.35)
        {
            var covered=new BlobModuleProjection.Source(new[]{shell}.Concat(modules.Values));
            GrowCanopies(covered);
            GrowCoverage(covered);
        }
        foreach(var candidate in hosts)
        {
            if(Cancelled()||total>=target||triangles>=activeTriangleLimit||groups>=10)break;
            var host=candidate.Feature;int owner=host["id"].AsInt32();var center=V(host,"center");var radii=V(host,"radii");
            if(usedHosts.Any(p=>p.DistanceSquaredTo(center)<size*size*.052f))continue;
            var normal=V(host,"direction").Normalized();
            if(S(host,"feature_type")=="primary_mass"||Math.Abs(normal.Y)>.94f)normal=(center+Vector3.Up*size*.12f).Normalized();
            if(normal.LengthSquared()<.2f)normal=Vector3.Forward;
            var frame=host.TryGetValue("inverse_basis",out var basis)?basis.AsBasis().Transposed():Frame(normal);
            var shellProjection=new BlobModuleProjection(shell,center,radii,frame);
            var moduleProjection=modules.TryGetValue(owner,out var moduleSource)?new BlobModuleProjection(moduleSource,center,radii,frame):null;
            var projection=moduleProjection??shellProjection;
            var roots=new List<NetworkSeat>();
            // Select the exterior surface, not a buried cap, eyeball,
            // socket floor or interior of a mouth.
            bool Seat(Vector2 q,out NetworkSeat root)
            {
                root=default;
                bool haveShell=shellProjection.Sample(q,out var shellSeat);
                BlobModuleProjection.Seat seat;
                if(moduleProjection is not null&&moduleProjection.Sample(q,out seat))
                {
                    if(haveShell&&seat.Z<shellSeat.Z-.025f)seat=shellSeat;
                }
                else if(haveShell)seat=shellSeat;
                else return false;
                if(seat.Normal.Dot(frame.Z)<.13f||seat.Tissue is 8 or 11 or 12||seat.Z<-.45f||seat.Z>2.2f)return false;
                var point=projection.World(new Vector3(q.X,q.Y,seat.Z));
                if(point.Y<ground+size*.16f||point.DistanceSquaredTo(center)>radii.LengthSquared()*2.1f)return false;
                root=new NetworkSeat(point,seat.Normal,seat.Color,seat.Tissue,seat.Triangle,seat.Owner);return true;
            }
            int wanted=Math.Min(target-total,random.RandiRange(5,8));
            for(int attempt=0;attempt<wanted*5&&roots.Count<wanted;attempt++)
            {
                float x=R(-.81f,.81f),y=R(-.43f,.72f);
                if(x*x+y*y>.85f*.85f)continue;
                if(!Seat(new Vector2(x,y),out var site))continue;
                if(allRoots.Any(p=>p.DistanceSquaredTo(site.Point)<size*size*.0018f))continue;
                allRoots.Add(site.Point);roots.Add(site);
            }
            if(roots.Count<2)continue;
            usedHosts.Add(center);groups++;
            var sideways=Vector3.Up.Cross(frame.Z).Normalized();if(sideways.LengthSquared()<.1f)sideways=frame.X;
            for(int i=0;i<roots.Count&&total<target&&triangles<activeTriangleLimit;i++)
            {
                if(Cancelled())return;var root=roots[i];
                bool drape=i%5==0;bool crown=!drape&&i%6==2&&N(Controls,"branches")>.15&&N(Controls,"tentacles")>.15;
                float radius=size*(drape?R(.025f,.046f):crown?R(.017f,.029f):R(.0065f,.020f));
                float height=root.Point.Y-ground-radius*2.8f;
                if(height<size*.10f)continue;
                float drop=Math.Min(height,R(size*.40f,size*1.16f));
                if(drape)drop=Math.Min(height,drop*1.16f);
                float lean=R(-.44f,.44f)*drop,phase=R(0,MathF.Tau);
                int rows=drape?14:19;
                var points=new Vector3[rows+1];var widths=new float[rows+1];
                Vector3 outward=(root.Normal+frame.Z*.55f).Normalized();
                for(int j=0;j<=rows;j++)
                {
                    float t=(float)j/rows;
                    float r=radius*(.96f+.23f*MathF.Sin(t*MathF.PI))*(1-.87f*MathF.Pow(t,1.25f));
                    if(j==0){points[j]=root.Point-root.Normal*radius*.88f;widths[j]=radius;continue;}
                    // Some portions hug the actual shell and the lower
                    // portions peel away into gravity-draped cords.
                    var p=root.Point+Vector3.Down*(drop*t)+sideways*(lean*t+.16f*drop*MathF.Sin(t*5.8f+phase)*MathF.Sin(t*MathF.PI))+
                        outward*(radius*1.25f+drop*(.12f*t+.20f*MathF.Sin(t*MathF.PI)));
                    if(crown)
                    {
                        // Curved outgrowths turn back down like wet branching
                        // roots, never a repeated row of straight antennae.
                        float reach=size*(.29f+.12f*MathF.Sin(phase));
                        p=root.Point+outward*(reach*t+radius)+Vector3.Up*(reach*(.52f*MathF.Sin(t*MathF.PI)-.48f*t))+
                            sideways*(lean*t+reach*.22f*MathF.Sin(t*4.6f+phase)*t);
                    }
                    var local=shellProjection.Local(p);var xy=new Vector2(local.X,local.Y);
                    if(shellProjection.Sample(xy,out var support))
                    {
                        float push=support.Z+r/radii.Z*.55f-local.Z;
                        if(push>0&&push<1.0f) p+=frame.Z*(push*radii.Z);
                    }
                    if(moduleProjection is not null&&moduleProjection.Sample(xy,out var moduleSeat))
                    {
                        var q=moduleProjection.Local(p);
                        float push=moduleSeat.Z+r/radii.Z*.35f-q.Z;
                        if(push>0&&push<.65f)p+=frame.Z*(push*radii.Z);
                    }
                    p.Y=Math.Max(p.Y,ground+radius*2.65f);
                    points[j]=p;widths[j]=Math.Max(size*(drape?.0030f:crown?.0020f:.0015f),r);
                }
                if(!ValidPath(points,radius))continue;
                string kind=drape?"network_drape":crown?"network_crown":i%4==3&&N(dna,"wetness")>.25?"mucus_tether":"slime_cord";
                string tissue=drape&&i%10==0?"membrane":crown&&i%3==0?"cartilage":"root";
                var trunk=AddNetwork(host,root,null,points,widths,kind,tissue,true);
                if(trunk is null||N(Controls,"branches")<.15||N(Controls,"tentacles")<.15||total>=target-1)continue;
                // Some long hanging cords and protruding crowns fork into
                // two or three smaller branches at different heights.
                if(!crown&&i%3!=2)continue;
                var trunkFeature=trunk["feature"].AsGodotDictionary();var trunkMesh=trunk["mesh"].AsGodotDictionary();
                var positions=trunkMesh["vertices"].AsVector3Array();var normals=trunkMesh["normals"].AsVector3Array();
                var colors=trunkMesh["colors"].AsColorArray();var uv=trunkMesh["uvs"].AsVector2Array();
                int sides=trunkMesh["sides"].AsInt32(),branchCount=crown?2:1;
                for(int branch=0;branch<branchCount&&total<target;branch++)
                {
                    int ring=Math.Clamp((int)((.34f+branch*.23f+R(-.045f,.045f))*rows),2,rows-3);
                    var tangent=(points[ring+1]-points[ring-1]).Normalized();
                    float sign=branch%2==0?-1:1;
                    var direction=(sideways*sign*.74f+outward*.45f+tangent*.26f).Normalized();
                    int vertex=ring*sides;
                    for(int j=1;j<sides;j++)if(normals[ring*sides+j].Dot(direction)>normals[vertex].Dot(direction))vertex=ring*sides+j;
                    var site=new NetworkSeat(positions[vertex],normals[vertex],colors[vertex],(int)uv[vertex].X,-1,trunkFeature["id"].AsInt32());
                    float branchRadius=Math.Max(size*.005f,widths[ring]*R(.42f,.66f));
                    float span=Math.Min(size*R(.19f,.46f),Math.Max(size*.10f,site.Point.Y-ground)*1.22f);
                    var fork=new Vector3[17];var profile=new float[17];
                    fork[0]=site.Point-site.Normal*branchRadius*.88f;
                    for(int j=0;j<fork.Length;j++)
                    {
                        float t=(float)j/(fork.Length-1);
                        if(j>0)
                        {
                            var p=site.Point+direction*(span*t+branchRadius*.48f)+tangent*(span*.24f*t)+
                                Vector3.Down*(span*(crown?.34f:.68f)*t*t)+outward*(span*.10f*MathF.Sin(t*MathF.PI));
                            p.Y=Math.Max(p.Y,ground+branchRadius*2.0f);fork[j]=p;
                        }
                        profile[j]=Math.Max(size*.0013f,branchRadius*(1-.90f*MathF.Pow(t,.95f)));
                    }
                    if(!ValidPath(fork,branchRadius))continue;
                    var child=AddNetwork(trunkFeature,site,null,fork,profile,"network_fork","root",true,trunkFeature);
                    if(child is null)continue;
                    var childFeature=child["feature"].AsGodotDictionary();
                    if(crown&&branch==0&&N(Controls,"membranes")>.2&&total<target)
                    {
                        // The local web spans the actual parent and fork
                        // centerlines. Both rails inherit the same motion field.
                        var railA=new Vector3[8];var railB=new Vector3[8];
                        for(int j=0;j<8;j++)
                        {
                            float t=.18f+.76f*j/7f;
                            railA[j]=SampleRail(fork,t);railB[j]=SampleRail(points,Mathf.Lerp((float)ring/rows,Math.Min(.97f,(float)ring/rows+.48f),t));
                        }
                        AddNetwork(trunkFeature,site,null,railA,profile,"network_web","membrane",true,trunkFeature,railB,childFeature["id"].AsInt32());
                    }
                    if(branch!=0||total>=target)continue;
                    // Crosslinks join actual points on two tubes belonging to
                    // the same moving family. They make a connected scaffold,
                    // rather than a collection of isolated protruding sticks.
                    var childMesh=child["mesh"].AsGodotDictionary();
                    int forkRing=10,trunkRing=Math.Min(rows-2,ring+(rows-ring)*2/3);
                    var across=points[trunkRing]-fork[forkRing];
                    if(across.Length()<size*.07f||across.Length()>size*.82f)continue;
                    var from=TubeSeat(childMesh,childFeature,forkRing,across.Normalized());
                    var to=TubeSeat(trunkMesh,trunkFeature,trunkRing,-across.Normalized());
                    float linkRadius=size*R(.0045f,.008f),linkSpan=from.Point.DistanceTo(to.Point);
                    var link=new Vector3[18];var linkWidths=new float[18];
                    for(int j=0;j<link.Length;j++)
                    {
                        float t=(float)j/(link.Length-1),arch=MathF.Sin(t*MathF.PI);
                        link[j]=from.Point.Lerp(to.Point,t)+outward*(size*.055f*arch)+Vector3.Down*(linkSpan*.16f*arch);
                        if(j>0&&j<link.Length-1)
                        {
                            var q=shellProjection.Local(link[j]);
                            if(shellProjection.Sample(new Vector2(q.X,q.Y),out var support)&&support.Z>q.Z)
                                link[j]+=frame.Z*Math.Min((support.Z-q.Z)*radii.Z+linkRadius,size*.22f);
                        }
                        link[j].Y=Math.Max(link[j].Y,ground+size*.025f);
                        linkWidths[j]=linkRadius*(.48f+.52f*MathF.Abs(2*t-1));
                    }
                    if(!ValidPath(link,linkRadius))continue;
                    var crosslink=AddNetwork(trunkFeature,from,to,link,linkWidths,"tissue_bridge","root",false,trunkFeature);
                    if(crosslink is not null)crosslink["feature"].AsGodotDictionary()["network_crosslink"]=true;
                }
            }
            // Nearby exposed structures share both tendons and thin,
            // persistent mucus bridges. Both ends use the continuous body
            // field: a wet bridge must never flutter off either support.
            for(int i=0;i+1<roots.Count&&total<target&&triangles<activeTriangleLimit;i+=2)
            {
                var a=roots[i];int best=-1;float distance=float.PositiveInfinity;
                for(int j=i+1;j<roots.Count;j++)
                {
                    float d=a.Point.DistanceTo(roots[j].Point);
                    if(d>size*.14f&&d<size*.61f&&d<distance){distance=d;best=j;}
                }
                if(best<0)continue;
                var b=roots[best];bool mucus=N(dna,"wetness")>.25&&i%4==0;
                float radius=size*(mucus?R(.0034f,.0065f):R(.0085f,.0145f));
                var points=new Vector3[18];var widths=new float[points.Length];
                var outward=(a.Normal+b.Normal+frame.Z).Normalized();
                for(int j=0;j<points.Length;j++)
                {
                    float t=(float)j/(points.Length-1),arch=MathF.Sin(t*MathF.PI);
                    points[j]=a.Point.Lerp(b.Point,t)+outward*(distance*(mucus?.12f:.16f)*arch)-Vector3.Up*(distance*(mucus?.31f:.19f)*arch);
                    var q=shellProjection.Local(points[j]);var xy=new Vector2(q.X,q.Y);
                    if(j>0&&j<points.Length-1&&shellProjection.Sample(xy,out var support)&&support.Z>q.Z)
                        points[j]+=frame.Z*Math.Min((support.Z-q.Z)*radii.Z+radius*.8f,size*.30f);
                    points[j].Y=Math.Max(points[j].Y,ground+Math.Max(radius*2,size*.025f));
                    widths[j]=radius*((mucus?.42f:.70f)+(mucus?.58f:.30f)*MathF.Abs(2*t-1));
                }
                points[0]=a.Point-a.Normal*radius*.85f;points[^1]=b.Point-b.Normal*radius*.85f;
                if(ValidPath(points,radius))AddNetwork(host,a,b,points,widths,mucus?"mucus_tether":"tissue_bridge","root",false);
            }
        }
        // A separate, small close-detail allocation adds permanent strings of
        // viscous material to the already generated tissue. It does not alter
        // the seeded body plan or displace the main network's geometry.
        int bonusFringe=B(dna,"reference_growth")?Math.Min(4,reservedFringe):0;
        activeTriangleLimit=StructuralTriangleLimit+bonusFringe*144;
        if(reservedFringe>0)
        {
            int extra=Math.Min(reservedFringe+bonusFringe,NetworkLimit-total);
            target=Math.Min(NetworkLimit,Math.Max(target,total+extra));
            GrowLiquidFringe(extra);
        }
        // A separate allocation leaves the approved macro anatomy alone.
        // Compact rootlets, branching nodules and wet blisters add biological
        // detail on top of the already published tissue, with one shared
        // motion field and the existing closed-mesh gate.
        if(B(dna,"reference_growth")&&N(Controls,"combinations")>.35&&N(Controls,"detail")>.35)
        {
            activeTriangleLimit=NetworkTriangleLimit;
            int extras=Math.Min(EnrichmentLimit,(int)Math.Round((quality==0?24:32)*Math.Min(1,N(Controls,"detail"))*Math.Min(1,N(Controls,"fibers"))));
            target=Math.Min(NetworkLimit,total+extras);
            GrowSecondaryGrowths(extras);
        }
        void GrowSecondaryGrowths(int extra)
        {
            if(extra<3)return;
            var candidates=new List<(D Host,NetworkSeat Seat,D? Motion,float Score,int Sector)>();
            var bounds=new Aabb(shell.Vertices[0],Vector3.Zero);foreach(var v in shell.Vertices)bounds=bounds.Expand(v);
            var center=bounds.GetCenter();var extent=bounds.Size*.5f;
            int sectors=12;
            // Shell and already-published network candidates use real mesh
            // seats. Every angular sector can receive detail, preventing
            // all of the added clutter from collecting on the front.
            var source=new BlobModuleProjection.Source(new[]{shell}.Concat(modules.Values));
            float phase=R(0,MathF.Tau);
            var projections=new BlobModuleProjection[sectors];
            int Sector(Vector3 point)
            {
                var q=point-center;float angle=MathF.Atan2(q.Z,q.X)-phase;
                angle-=MathF.Floor(angle/MathF.Tau)*MathF.Tau;
                return Math.Clamp((int)MathF.Round(angle/MathF.Tau*sectors)%sectors,0,sectors-1);
            }
            for(int sector=0;sector<sectors;sector++)
            {
                if(Cancelled())return;
                float angle=phase+sector*MathF.Tau/sectors;
                var outward=new Vector3(MathF.Cos(angle),0,MathF.Sin(angle));
                var frame=Frame(outward);
                var radii=new Vector3(Math.Max(size*.25f,extent.Dot(frame.X.Abs())),Math.Max(size*.25f,extent.Dot(frame.Y.Abs())),Math.Max(size*.25f,extent.Dot(frame.Z.Abs())));
                var projection=projections[sector]=new BlobModuleProjection(source,center,radii,frame);
                for(int attempt=0;attempt<8;attempt++)
                {
                    var q=new Vector2(R(-.63f,.63f),R(-.56f,.73f));
                    if(!projection.Sample(q,out var seat)||seat.Tissue is 8 or 11 or 12||seat.Normal.Dot(outward)<.23f)continue;
                    var point=projection.World(new Vector3(q.X,q.Y,seat.Z));
                    if(point.Y<ground+size*.14f)continue;
                    var host=features[Math.Clamp(seat.Owner,0,features.Count-1)].AsGodotDictionary();
                    candidates.Add((host,new NetworkSeat(point,seat.Normal,seat.Color,seat.Tissue,seat.Triangle,seat.Owner),null,R(.1f,.75f),sector));
                }
            }
            foreach(var raw in output)
            {
                var part=raw.AsGodotDictionary();var host=part["feature"].AsGodotDictionary();
                if(!B(host,"surface_network")||!Is(S(host,"feature_type"),"network_drape","network_crown","network_fork","tissue_bridge"))continue;
                var mesh=part["mesh"].AsGodotDictionary();var v=mesh["vertices"].AsVector3Array();var normals=mesh["normals"].AsVector3Array();
                var colors=mesh["colors"].AsColorArray();var uv=mesh["uvs"].AsVector2Array();var mech=mesh["mechanics"].AsFloat32Array();
                int selected=-1;float best=float.NegativeInfinity;
                for(int i=0;i<v.Length;i++)
                {
                    if(mech[i*4+3]<.24f||mech[i*4+3]>.82f||v[i].Y<ground+size*.20f)continue;
                    var direction=new Vector3(v[i].X-center.X,0,v[i].Z-center.Z).Normalized();
                    float exterior=normals[i].Dot(direction);if(exterior<.30f)continue;
                    float rank=exterior*.7f+R(0,.35f);
                    if(rank>best){best=rank;selected=i;}
                }
                if(selected>=0)candidates.Add((host,new NetworkSeat(v[selected],normals[selected],colors[selected],(int)uv[selected].X,-1,host["id"].AsInt32()),host,.65f+best*.22f,Sector(v[selected])));
            }
            candidates.Sort((a,b)=>b.Score.CompareTo(a.Score));
            var used=new List<Vector3>();var sectorCounts=new int[sectors];var sacSeats=new List<Vector3>();
            int built=0,sacs=0,knots=0,attempts=0,compactRejected=0,strandRejected=0,clearanceRejected=0,meshRejected=0;float translucentArea=0;
            // A sac-first pass uses exposed shell triangles before the
            // higher-ranked network-tip candidates can fill the entire
            // draft allocation. Ordinary dry or sac-disabled specimens
            // still preserve their authored controls.
            int preferredSacs=N(Controls,"sacs")>.15?Math.Min(quality==0?2:3,extra/5):0;
            foreach(int quota in new[]{1,2,4})
            foreach(var candidate in candidates)
            {
                if(Cancelled())return;
                if(built>=extra||total>=target||triangles>=activeTriangleLimit)break;
                bool compactPass=quota==1;
                if(compactPass)
                {
                    if(sacs>=preferredSacs)break;
                    if(candidate.Motion is not null)continue;
                    if(!sacSeats.All(q=>q.DistanceSquaredTo(candidate.Seat.Point)>size*size*.12f))continue;
                }
                if(sectorCounts[candidate.Sector]>=quota)continue;
                var seat=candidate.Seat;if(used.Any(q=>q.DistanceSquaredTo(seat.Point)<size*size*.009f))continue;
                var projection=projections[candidate.Sector];
                var outward=(seat.Normal*.75f+projection.Frame.Z*.45f).Normalized();
                if(outward.LengthSquared()<.5f)continue;
                var tangent=Vector3.Up.Cross(outward).Normalized();if(tangent.LengthSquared()<.1f)tangent=projection.Frame.X;
                // Failed attempts must never lock the schedule onto one
                // organ family. Prefer the shell for broad bladders;
                // narrow network hosts receive smaller branching strands.
                int ordinal=attempts++;
                bool sac=N(Controls,"sacs")>.15&&candidate.Motion is null&&sacs<EnrichmentSacLimit&&
                    (compactPass||(sacs==0?ordinal%2==0:ordinal%5==1))&&sacSeats.All(q=>q.DistanceSquaredTo(seat.Point)>size*size*.12f);
                bool knot=!sac&&N(Controls,"sacs")>.15&&knots<6&&
                    (knots==0?ordinal%3==1:ordinal%4==2);
                string kind=sac?"network_sac":knot?"network_tissue_knot":"network_rootlet";
                bool transparent=sac&&N(Controls,"translucency")>.15;
                float radius=size*(sac?(compactPass?R(.037f,.064f):R(.042f,.083f)):knot?R(.025f,.044f):R(.007f,.018f));
                float length=sac?radius*3.6f:knot?radius*2.4f:size*R(.19f,.55f);
                if(!sac&&!knot)length=Math.Min(length,Math.Max(size*.10f,(seat.Point.Y-ground)*1.4f));
                int rings=sac?10:knot?8:9;var points=new Vector3[rings];var widths=new float[rings];
                float bend=R(-.50f,.50f),curl=R(-1.7f,1.7f);
                bool valid=true;
                for(int j=0;j<rings;j++)
                {
                    float t=(float)j/(rings-1),wave=MathF.Sin(t*MathF.PI);
                    if(sac||knot)
                    {
                        points[j]=seat.Point+outward*(length*t-radius*.25f)+tangent*(length*.13f*bend*t*t)-Vector3.Up*(length*.20f*t*t);
                        float swelling=MathF.Pow(Math.Max(.0f,MathF.Sin(t*MathF.PI)),.75f);
                        widths[j]=radius*Math.Max(.13f,.21f*(1-t)+swelling*.84f);
                    }
                    else
                    {
                        points[j]=seat.Point+outward*(radius+length*(.22f*t+.20f*wave))+tangent*(length*(bend*t+.21f*MathF.Sin(t*3.6f+curl)*wave))-Vector3.Up*(length*.84f*t);
                        widths[j]=Math.Max(size*.0018f,radius*(1-.90f*t)*(.90f+.19f*MathF.Sin(t*9+curl)));
                    }
                    if(j>0)
                    {
                        var local=projection.Local(points[j]);
                        if(projection.Sample(new Vector2(local.X,local.Y),out var surface)&&surface.Z>local.Z)
                        {
                            float lift=(surface.Z-local.Z)*projection.Radii.Z+widths[j]*.4f;
                            if(lift>size*.13f){valid=false;break;}
                            points[j]+=projection.Frame.Z*lift;
                        }
                    }
                    points[j].Y=Math.Max(points[j].Y,ground+widths[j]*1.4f+size*.022f);
                }
                points[0]=seat.Point-seat.Normal*widths[0]*.88f;
                if(!valid){clearanceRejected++;continue;}
                if(sac||knot)
                {
                    if(!ValidCompactGrowthPath(points,widths,outward,size)){compactRejected++;continue;}
                }
                else if(!ValidPath(points,radius)){strandRejected++;continue;}
                var entry=AddNetwork(candidate.Host,seat,null,points,widths,kind,sac||knot?"sac":"root",false,candidate.Motion);
                if(entry is null){meshRejected++;continue;}
                var feature=entry["feature"].AsGodotDictionary();feature["organic_enrichment"]=true;feature["network_near_only"]=true;
                if(transparent)
                {
                    var mesh=entry["mesh"].AsGodotDictionary();var vv=mesh["vertices"].AsVector3Array();var ii=mesh["indices"].AsInt32Array();
                    float area=0;for(int at=0;at<ii.Length;at+=3)area+=(vv[ii[at+1]]-vv[ii[at]]).Cross(vv[ii[at+2]]-vv[ii[at]]).Length()*.5f;
                    // Surface area is a conservative overdraw proxy, not GPU time.
                    // Excess blisters remain visible using opaque tissue.
                    if(translucentArea+area<=size*size*.86f)
                    {
                        feature["transparent_veil"]=true;feature["translucent_sac"]=true;
                        feature["translucent_area"]=area;translucentArea+=area;
                    }
                }
                if(sac)sacSeats.Add(seat.Point);if(sac)sacs++;if(knot)knots++;
                used.Add(seat.Point);sectorCounts[candidate.Sector]++;built++;
                // A small secondary twig actually grows from the existing
                // rootlet rather than starting on a nominal ellipsoid.
                if(sac||knot||N(Controls,"branches")<.15||built%3!=0||built>=extra||total>=target)continue;
                var parentMesh=entry["mesh"].AsGodotDictionary();
                int ringIndex=4;var root=TubeSeat(parentMesh,feature,ringIndex,(tangent+outward*.6f).Normalized());
                float twigRadius=Math.Max(size*.003f,radius*.40f),twigLength=size*R(.10f,.24f);
                var branchPoints=new Vector3[8];var branchRadii=new float[8];
                for(int j=0;j<8;j++)
                {
                    float t=j/7f;
                    branchPoints[j]=root.Point+tangent*(twigLength*t)+outward*(twigRadius+twigLength*.25f*t)-Vector3.Up*(twigLength*.5f*t*t);
                    branchPoints[j].Y=Math.Max(branchPoints[j].Y,ground+size*.023f);
                    branchRadii[j]=Math.Max(size*.0015f,twigRadius*(1-.86f*t));
                }
                branchPoints[0]=root.Point-root.Normal*branchRadii[0]*.88f;
                if(!ValidPath(branchPoints,twigRadius))continue;
                var twig=AddNetwork(feature,root,null,branchPoints,branchRadii,"network_rootlet","root",false,feature);
                if(twig is not null){twig["feature"].AsGodotDictionary()["organic_enrichment"]=true;built++;}
            }
            dna["enrichment_diagnostics"]=new D{["attempts"]=attempts,["published"]=built,["preferred_sacs"]=preferredSacs,["sacs"]=sacs,["knots"]=knots,
                ["compact_rejected"]=compactRejected,["strand_rejected"]=strandRejected,["clearance_rejected"]=clearanceRejected,
                ["mesh_rejected"]=meshRejected,["covered_sectors"]=sectorCounts.Count(n=>n>0),["translucent_area"]=translucentArea};
        }
        void GrowLiquidFringe(int extra)
        {
            if(extra<=0||triangles>=activeTriangleLimit)return;
            var candidates=new List<(D Feature,NetworkSeat Seat,float Score)>();
            foreach(var raw in output)
            {
                var item=raw.AsGodotDictionary();var feature=item["feature"].AsGodotDictionary();
                if(!B(feature,"surface_network")||!Is(S(feature,"feature_type"),"network_web","surface_veil","network_drape","network_crown","tissue_bridge"))continue;
                var mesh=item["mesh"].AsGodotDictionary();var v=mesh["vertices"].AsVector3Array();
                var n=mesh["normals"].AsVector3Array();var c=mesh["colors"].AsColorArray();
                var uv=mesh["uvs"].AsVector2Array();var mech=mesh["mechanics"].AsFloat32Array();
                int owner=feature["id"].AsInt32();
                var roots=new List<Vector3>();
                for(int k=0;k<2;k++)
                {
                    int best=-1;float rank=float.NegativeInfinity;
                    for(int i=0;i<v.Length;i++)
                    {
                        float t=mech[i*4+3],height=v[i].Y-ground;
                        if(t<.45f||height<size*.20f||n[i].Y>.42f||roots.Any(q=>q.DistanceSquaredTo(v[i])<size*size*.018f))continue;
                        var outward=new Vector3(v[i].X,0,v[i].Z).Normalized();
                        float exterior=n[i].Dot(outward);
                        if(exterior<-.12f)continue;
                        float score=height/size*.48f-n[i].Y*.22f+exterior*.30f+t*.13f;
                        if(score>rank){rank=score;best=i;}
                    }
                    if(best<0)break;
                    roots.Add(v[best]);
                    candidates.Add((feature,new NetworkSeat(v[best],n[best],c[best],(int)uv[best].X,-1,owner),rank));
                }
            }
            candidates.Sort((a,b)=>{int order=b.Score.CompareTo(a.Score);return order!=0?order:a.Seat.Owner.CompareTo(b.Seat.Owner);});
            var used=new List<Vector3>();int built=0;
            var bounds=new Aabb(shell.Vertices[0],Vector3.Zero);foreach(var v in shell.Vertices)bounds=bounds.Expand(v);
            foreach(var candidate in candidates)
            {
                if(Cancelled()||built>=extra||total>=target||triangles>=activeTriangleLimit)break;
                var seat=candidate.Seat;
                if(used.Any(q=>q.DistanceSquaredTo(seat.Point)<size*size*.012f))continue;
                var outward=new Vector3(seat.Normal.X,0,seat.Normal.Z).Normalized();
                if(outward.LengthSquared()<.1f)outward=new Vector3(seat.Point.X,0,seat.Point.Z).Normalized();
                if(outward.LengthSquared()<.1f)continue;
                var frame=Frame(outward);var extent=bounds.Size*.5f;
                var radii=new Vector3(Math.Max(size*.25f,extent.Dot(frame.X.Abs())),Math.Max(size*.25f,extent.Dot(frame.Y.Abs())),Math.Max(size*.25f,extent.Dot(frame.Z.Abs())));
                var projection=new BlobModuleProjection(shell,bounds.GetCenter(),radii,frame);
                float radius=size*R(.0058f,.0098f);
                float length=Math.Min(seat.Point.Y-ground-size*.045f,size*R(.35f,.82f));
                if(length<size*.14f)continue;
                var points=new Vector3[12];var widths=new float[12];bool valid=true;
                float drift=R(-.055f,.055f)*size;
                for(int i=0;i<points.Length;i++)
                {
                    float t=(float)i/(points.Length-1);
                    var point=seat.Point+Vector3.Down*(length*t)+outward*(size*.065f*MathF.Sin(t*MathF.PI*.5f))+frame.X*(drift*t*t);
                    if(i>0)
                    {
                        var local=projection.Local(point);
                        if(projection.Sample(new Vector2(local.X,local.Y),out var support)&&support.Z>local.Z)
                        {
                            float push=(support.Z-local.Z)*radii.Z+radius;
                            if(push>size*.15f){valid=false;break;}
                            point+=outward*push;
                        }
                    }
                    point.Y=Math.Max(point.Y,ground+size*.024f);
                    points[i]=point;
                    // A swollen meniscus near the thin terminal end, instead
                    // of a separate floating sphere or uniform plastic cord.
                    float bulb=MathF.Exp(-MathF.Pow((t-.88f)/.12f,2));
                    widths[i]=Math.Max(size*.0018f,radius*((1-.75f*t)+bulb*.86f)*(i==points.Length-1?.42f:1));
                }
                points[0]=seat.Point-seat.Normal*widths[0]*.88f;
                if(!valid||!ValidPath(points,radius))continue;
                var piece=AddNetwork(candidate.Feature,seat,null,points,widths,"mucus_tether","root",true,candidate.Feature);
                if(piece is null)continue;
                piece["feature"].AsGodotDictionary()["surface_liquid_fringe"]=true;
                used.Add(seat.Point);built++;
            }
        }
        void GrowCanopies(BlobModuleProjection.Source source)
        {
            if(!B(dna,"reference_growth")||N(Controls,"membranes")<=.15||N(Controls,"branches")<=.15||N(Controls,"tentacles")<=.15)return;
            uint seed=unchecked((uint)dna["seed"].AsInt64());bool raised=B(dna,"canopy_raised");
            float population=NetworkSheetNoise(seed,307);
            int families=raised?(population<.14f?0:population<.78f?1:2):population<.40f?1:0;
            families=Math.Min(families,Math.Max(0,(target-total)/4));if(families==0)return;
            bool overhead=raised&&NetworkSheetNoise(seed,311)<.22f;
            var bounds=new Aabb(source.Vertices[0],Vector3.Zero);foreach(var p in source.Vertices)bounds=bounds.Expand(p);
            var center=bounds.GetCenter();var extent=bounds.Size*.5f;
            var axis=dna.TryGetValue("canopy_axis",out var direction)?direction.AsVector3():Vector3.Right;
            axis.Y=0;if(axis.LengthSquared()<.1f)axis=Vector3.Right;axis=axis.Normalized();
            var across=axis.Cross(Vector3.Up).Normalized();
            for(int family=0;family<families&&total+3<=target;family++)
            {
                if(Cancelled())return;
                bool high=overhead&&family==0;
                var normal=across.Rotated(Vector3.Up,(family==0?0:MathF.PI)+R(-.65f,.65f));
                var frame=Frame(normal);
                var radii=new Vector3(Math.Max(size*.25f,extent.Dot(frame.X.Abs())),Math.Max(size*.25f,extent.Dot(frame.Y.Abs())),Math.Max(size*.25f,extent.Dot(frame.Z.Abs())));
                var projection=new BlobModuleProjection(source,center,radii,frame);
                bool SeatAt(Vector2 q,out NetworkSeat seat)
                {
                    seat=default;
                    if(!projection.Sample(q,out var sampled)||sampled.Normal.Dot(frame.Z)<.055f||sampled.Tissue is 8 or 11 or 12)return false;
                    var p=projection.World(new Vector3(q.X,q.Y,sampled.Z));if(p.Y<ground+size*.22f)return false;
                    seat=new NetworkSeat(p,sampled.Normal,sampled.Color,sampled.Tissue,sampled.Triangle,sampled.Owner);return true;
                }
                bool Upper(float x,out NetworkSeat seat)
                {
                    seat=default;float best=float.NegativeInfinity;
                    for(int step=0;step<24;step++)
                    {
                        if(!SeatAt(new Vector2(x,1.17f-step*.055f),out var candidate)||
                            candidate.Point.Y<=bounds.End.Y-size*.73f||candidate.Normal.Dot(normal)<.18f)continue;
                        // A grazing peak can be far behind the visible body
                        // envelope. Prefer the exposed shoulder within this
                        // upper band so the sling grows directly off tissue.
                        float score=candidate.Point.Dot(normal)+candidate.Point.Y*.12f;
                        if(score>best){seat=candidate;best=score;}
                    }
                    return float.IsFinite(best);
                }
                bool Lower(NetworkSeat upper,out NetworkSeat seat)
                {
                    seat=default;var q=projection.Local(upper.Point);
                    for(int step=0;step<10;step++)
                    {
                        float drop=size*((high?.23f:.43f)+step*.032f);
                        var xy=new Vector2(q.X*(1-.025f*(step%3)),q.Y-drop/radii.Y);
                        if(!SeatAt(xy,out seat))continue;
                        float vertical=upper.Point.Y-seat.Point.Y;
                        if(vertical>size*(high?.18f:.31f)&&vertical<size*.80f&&upper.Point.DistanceTo(seat.Point)<size*.98f)return true;
                    }
                    return false;
                }
                NetworkSeat topLeft=default,topRight=default,lowerLeft=default,lowerRight=default;bool found=false;
                for(int attempt=0;attempt<10;attempt++)
                {
                    if(!Upper(-R(.36f,.78f),out topLeft)||!Upper(R(.36f,.82f),out topRight))continue;
                    float width=topLeft.Point.DistanceTo(topRight.Point);
                    if(width<size*.78f||width>size*2.65f||Math.Abs(topLeft.Point.Y-topRight.Point.Y)>size*.64f)continue;
                    if(!Lower(topLeft,out lowerLeft)||!Lower(topRight,out lowerRight))continue;
                    found=true;break;
                }
                if(!found)continue;
                // Most open membranes hang out from four substantial shell
                // seats. Their paired borders never share the same two roots
                // or form a repeated narrow handle above the body.
                var exposure=high?Vector3.Up:normal;
                float shellLimit=source.Vertices.Max(p=>p.Dot(exposure));
                float upperMid=(topLeft.Point.Dot(exposure)+topRight.Point.Dot(exposure))*.5f;
                float lowerMid=(lowerLeft.Point.Dot(exposure)+lowerRight.Point.Dot(exposure))*.5f;
                float upperLift=shellLimit+size*(high?R(.46f,.54f):R(.31f,.39f))-upperMid;
                float lowerLift=shellLimit+size*(high?R(.25f,.30f):R(.36f,.45f))-lowerMid;
                if(upperLift>size*1.34f||lowerLift>size*1.48f||upperLift<size*.10f||lowerLift<size*.10f)
                continue;
                float upperRadius=size*R(.041f,.061f),lowerRadius=upperRadius*R(.72f,.94f),phase=R(0,MathF.Tau);
                float slingPhase=NetworkSheetNoise(seed,341+family*7)*MathF.Tau;
                float sagCenter=.27f+.46f*NetworkSheetNoise(seed,342+family*7);
                float sagDepth=size*(.18f+.12f*NetworkSheetNoise(seed,343+family*7));
                var upper=new Vector3[20];var lower=new Vector3[20];var upperWidths=new float[20];var lowerWidths=new float[20];
                for(int i=0;i<upper.Length;i++)
                {
                    float t=i/19f,sine=Math.Max(0,MathF.Sin(t*MathF.PI)),flat=MathF.Pow(sine,.72f);
                    // A broad soft shoulder, unequal roots and off-center
                    // sag replace the sharp synchronized sinusoidal crests.
                    float drift=size*.055f*MathF.Sin(t*4.4f+phase)*sine;
                    float sag=size*(high?.027f:.15f)*sine*sine*(.80f+.20f*MathF.Sin(t*4.2f+phase));
                    upper[i]=topLeft.Point.Lerp(topRight.Point,t)+exposure*(upperLift*flat)+frame.X*drift-Vector3.Up*sag;
                    lower[i]=lowerLeft.Point.Lerp(lowerRight.Point,t)+exposure*(lowerLift*flat)+frame.X*(drift*.72f)-Vector3.Up*(sag*1.37f);
                    if(high)
                    {
                        upper[i]+=normal*(size*.16f*sine);
                        lower[i]+=normal*(size*.23f*sine);
                    }
                    else
                    {
                        // The lower border has its own hanging pocket and
                        // peel instead of tracing a parallel second rail.
                        float offset=(t-sagCenter)/.19f,peelOffset=(t-(1-sagCenter))/.26f;
                        float pocket=MathF.Exp(-offset*offset)*sine;
                        float desiredSag=size*.045f*sine*sine+sagDepth*pocket;
                        var lowerBase=lowerLeft.Point.Lerp(lowerRight.Point,t)+exposure*(lowerLift*flat)+frame.X*(drift*.72f);
                        float clearance=Math.Max(0,lowerBase.Y-ground-size*.07f);
                        // Smoothly spend only available clearance; clipping a
                        // deeper sag at the floor would create a flat bar.
                        float hanging=desiredSag*clearance/(clearance+desiredSag+size*.0001f);
                        lower[i]=lowerBase-Vector3.Up*hanging+normal*(size*.085f*sine*MathF.Exp(-peelOffset*peelOffset));
                    }
                    upper[i].Y=Math.Max(upper[i].Y,ground+size*.045f);lower[i].Y=Math.Max(lower[i].Y,ground+size*.045f);
                    float collar=.43f+.57f*MathF.Pow(MathF.Abs(2*t-1),.72f);
                    upperWidths[i]=upperRadius*collar;lowerWidths[i]=lowerRadius*(collar+.05f*sine);
                    if(!high)
                    {
                        upperWidths[i]*=1+.22f*sine*MathF.Sin(t*5.8f+slingPhase);
                        float waist=(1-.36f*sine)*(1+.26f*sine*MathF.Sin(t*6.4f+slingPhase+1.7f));
                        // Keep a physical collar around both membrane layers
                        // while making the secondary ligament visibly finer.
                        float minimum=size*.009f;
                        lowerWidths[i]=minimum+(lowerWidths[i]-minimum)*waist;
                    }
                }
                if(!ValidPath(upper,upperRadius)||!ValidPath(lower,lowerRadius))
                continue;
                var host=features[Math.Clamp(topLeft.Owner,0,features.Count-1)].AsGodotDictionary();
                var upperPart=AddNetwork(host,topLeft,topRight,upper,upperWidths,"network_crown","root",false);
                if(upperPart is null)continue;
                var upperFeature=upperPart["feature"].AsGodotDictionary();var upperMesh=upperPart["mesh"].AsGodotDictionary();
                var lowerPart=AddNetwork(host,lowerLeft,lowerRight,lower,lowerWidths,"network_crown","root",false);
                void RejectSupport(D part)
                {
                    // Supports are reserved as a family. An unsuitable sheet
                    // must not leave a pair of bare handles on the organism.
                    var rejected=part["feature"].AsGodotDictionary();
                    triangles-=rejected["network_triangles"].AsInt32();total--;
                    output.RemoveAt(output.Count-1);rejected["omitted"]=true;
                    rejected["omission_reason"]="Unsupported open membrane family";
                }
                if(lowerPart is null){RejectSupport(upperPart);continue;}
                var lowerFeature=lowerPart["feature"].AsGodotDictionary();var lowerMesh=lowerPart["mesh"].AsGodotDictionary();
                var openingPlane=new Vector4(exposure.X,exposure.Y,exposure.Z,shellLimit);
                string style=high?"overhead":"side_sling";
                foreach(var support in new[]{upperFeature,lowerFeature})
                {
                    support["network_canopy_arch"]=true;support["network_canopy_plane"]=openingPlane;
                    support["network_canopy_style"]=style;support["network_canopy_family"]=family;
                }
                // Keep almost the complete support span: the broad sheet is
                // an attached sling, not a small band perched at two crests.
                var railA=upper.Skip(1).Take(18).ToArray();var railB=lower.Skip(1).Take(18).ToArray();
                var bandWidths=upperWidths.Skip(1).Take(18).ToArray();
                var seat=TubeSeat(upperMesh,upperFeature,1,(lower[1]-upper[1]).Normalized());
                var web=AddNetwork(upperFeature,seat,null,railA,bandWidths,"network_web","membrane",false,null,railB,lowerFeature["id"].AsInt32(),openingPlane);
                if(web is null){RejectSupport(lowerPart);RejectSupport(upperPart);continue;}
                var webFeature=web["feature"].AsGodotDictionary();webFeature["network_canopy_style"]=style;webFeature["network_canopy_family"]=family;
                allRoots.AddRange(new[]{topLeft.Point,topRight.Point,lowerLeft.Point,lowerRight.Point});
                // Long supported drops continue from the sling's lower edge;
                // no opaque span is inserted into an underbody corridor.
                for(int drop=0;drop<2&&total<target;drop++)
                {
                    int ring=drop==0?5:14;float sign=drop==0?-1:1;
                    var from=TubeSeat(lowerMesh,lowerFeature,ring,(normal+Vector3.Down*.45f).Normalized());
                    NetworkSeat terminal=default;bool supported=false;
                    for(int attempt=0;attempt<8;attempt++)
                    {
                        var q=new Vector2(sign*(.43f+attempt*.028f),-.08f-attempt*.052f);
                        if(!SeatAt(q,out terminal)||terminal.Point.Y>from.Point.Y-size*.25f)continue;
                        supported=true;break;
                    }
                    if(!supported)continue;
                    float radius=size*R(.0065f,.0115f),span=from.Point.DistanceTo(terminal.Point);
                    var points=new Vector3[20];var widths=new float[20];
                    for(int i=0;i<points.Length;i++)
                    {
                        float t=i/19f,arch=MathF.Sin(t*MathF.PI);
                        var p=from.Point.Lerp(terminal.Point,t)+normal*(size*.21f*arch)+Vector3.Down*(span*.20f*arch);
                        if(i>0&&i<points.Length-1)
                        {
                            var q=projection.Local(p);
                            if(projection.Sample(new Vector2(q.X,q.Y),out var surface)&&surface.Z>q.Z)
                                p+=frame.Z*((surface.Z-q.Z)*radii.Z+radius);
                        }
                        p.Y=Math.Max(p.Y,ground+size*.025f);points[i]=p;
                        widths[i]=radius*(.52f+.48f*MathF.Abs(2*t-1));
                    }
                    if(!ValidPath(points,radius))continue;
                    var strand=AddNetwork(lowerFeature,from,terminal,points,widths,"tissue_bridge","root",false);
                    if(strand is not null)strand["feature"].AsGodotDictionary()["network_canopy_drop"]=true;
                }
            }
        }
        void GrowCoverage(BlobModuleProjection.Source source)
        {
            // Eight deterministic sectors surround the actual visible
            // geometry. Additional high points sample the crown of the
            // mass; no camera-dependent or seed-specific placement.
            var bounds=new Aabb(shell.Vertices[0],Vector3.Zero);foreach(var p in shell.Vertices)bounds=bounds.Expand(p);
            var center=bounds.GetCenter();var extents=bounds.Size*.5f;
            float angle0=R(0,MathF.Tau);
            int count=Math.Clamp((int)Math.Round((quality==0?6:9)*Math.Min(1,N(Controls,"membranes"))),0,VeilLimit);
            int sectors=10,veils=0,coverLimit=Math.Min(target*3/4,72);
            for(int sector=0;sector<sectors&&total<coverLimit&&triangles<activeTriangleLimit;sector++)
            {
                if(Cancelled())return;
                float angle=angle0+sector*2.399963f;
                var normal=new Vector3(MathF.Cos(angle),sector%4==0?.70f:R(.06f,.32f),MathF.Sin(angle)).Normalized();
                var frame=Frame(normal);
                var radii=new Vector3(Math.Max(size*.25f,extents.Dot(frame.X.Abs())),Math.Max(size*.25f,extents.Dot(frame.Y.Abs())),Math.Max(size*.25f,extents.Dot(frame.Z.Abs())));
                var projection=new BlobModuleProjection(source,center,radii,frame);
                bool SeatAt(Vector2 q,out NetworkSeat result)
                {
                    result=default;
                    if(!projection.Sample(q,out var s)||s.Normal.Dot(frame.Z)<.08f||s.Tissue is 11 or 12)return false;
                    var p=projection.World(new Vector3(q.X,q.Y,s.Z));
                    if(p.Y<ground+size*.08f)return false;
                    result=new NetworkSeat(p,s.Normal,s.Color,s.Tissue,s.Triangle,s.Owner);return true;
                }
                // Surface-following membrane patches with attached top
                // edges and long scalloped, perforated, peeling lower edges.
                if(veils<count)
                {
                    for(int attempt=0;attempt<6&&veils<count;attempt++)
                    {
                        float x=R(-.25f,.25f),y=R(.23f,.62f),span=R(.73f,1.18f)*(1-attempt*.075f),length=R(.78f,1.30f)*(1-attempt*.075f);
                        // If a wide sheet cannot be seated on a concave or
                        // very small mass, retain a supported smaller flap.
                        if(attempt>=4){x=attempt==4?0:.10f;y=attempt==4?.32f:.23f;span=attempt==4?.54f:.43f;length=attempt==4?.64f:.50f;}
                        const int rows=NetworkSheetRows,cols=NetworkSheetColumns,stride=cols+1;
                        var seats=new NetworkSeat[(rows+1)*stride];var positions=new Vector3[seats.Length];var thickness=new float[seats.Length];
                        bool valid=true;
                        for(int row=0;row<=rows&&valid;row++)
                        {
                            float t=(float)row/rows,wave=MathF.Sin(t*MathF.PI);
                            float width=span*(.69f+.27f*MathF.Sin(t*2.1f)+.13f*MathF.Sin(t*7+angle));
                            Vector2 Location(float u)
                            {
                                float lane=u+.055f*MathF.Sin(u*MathF.PI)*MathF.Sin(t*5.4f+angle+u*8);
                                float along=t+.035f*wave*MathF.Sin(u*7.2f+angle+t*4);
                                return new Vector2(x+(lane-.5f)*width+.08f*MathF.Sin(t*3.5f+angle)*t,
                                    y-length*along+.12f*t*t*MathF.Cos(u*MathF.Tau+angle*.25f));
                            }
                            // Only the attachment rails require body hits.
                            // Interior points may bridge real gaps between
                            // masses, instead of rejecting every open span.
                            if(!SeatAt(Location(0),out var left)||!SeatAt(Location(1),out var right)||
                                row==0&&(left.Tissue==8||right.Tissue==8)){valid=false;break;}
                            for(int col=0;col<=cols;col++)
                            {
                                float u=(float)col/cols;var q=Location(u);var ruled=left.Point.Lerp(right.Point,u);
                                bool sampled=SeatAt(q,out var sampledSeat);
                                var seat=col==0?left:col==cols?right:sampled?sampledSeat:
                                    new NetworkSeat(ruled,left.Normal.Lerp(right.Normal,u).Normalized(),left.Color.Lerp(right.Color,u),left.Tissue,-1,left.Owner);
                                int index=row*stride+col;seats[index]=seat;
                                float sideFade=MathF.Sin(u*MathF.PI);
                                float peel=sideFade*(.15f*wave+.26f*t*t)*size;
                                float lift=peel+sideFade*wave*size*.034f*MathF.Sin(u*17+t*5.2f+angle);
                                if(col==0||col==cols)positions[index]=seat.Point-seat.Normal*size*.008f;
                                else
                                {
                                    // The outer ruled envelope clears depressions;
                                    // a consistently outward peel clears convex
                                    // skin between the coarse membrane vertices.
                                    float depth=Math.Max(projection.Local(ruled).Z,projection.Local(seat.Point).Z);
                                    positions[index]=projection.World(new Vector3(q.X,q.Y,depth))+frame.Z*(lift-size*.004f);
                                    var sheetNormal=(frame.Z*.78f+seat.Normal*.22f).Normalized();
                                    seats[index]=seat with {Normal=sheetNormal};
                                }
                                positions[index].Y=Math.Max(positions[index].Y,ground+size*.025f);
                                thickness[index]=.32f+.52f*(1-sideFade)+.12f*MathF.Sin(u*9+t*8+angle);
                            }
                        }
                        if(valid)
                        {
                            // Refuse a sheet that jumps discontinuously to an
                            // unrelated protrusion or across the whole body.
                            for(int row=0;row<=rows&&valid;row++)for(int col=0;col<=cols;col++)
                            {
                                int index=row*stride+col;
                                if(col>0&&positions[index].DistanceTo(positions[index-1])>size*.72f||row>0&&positions[index].DistanceTo(positions[index-stride])>size*.64f){valid=false;break;}
                            }
                        }
                        if(!valid)continue;
                        var start=seats[0];var end=seats[rows*stride+cols];
                        float radius=size*.012f;
                        var host=features[Math.Clamp(start.Owner,0,features.Count-1)].AsGodotDictionary();
                        var root=start.Point-start.Normal*radius*.88f;
                        int id=Growth.Path("surface_veil",host["id"].AsInt32(),new A{root,positions[rows/2*stride+cols/2],end.Point-end.Normal*radius*.85f},radius,"membrane","coupled",6);
                        var feature=features[id].AsGodotDictionary();
                        feature["surface_network"]=true;feature["module_root"]=true;feature["module_seated"]=true;feature["transparent_veil"]=true;
                        feature["network_near_only"]=true;feature["network_bridge"]=true;feature["flexibility"]=0.0;feature["coverage_sector"]=sector;
                        feature["network_supports"]=new A{start.Owner,end.Owner};
                        feature["network_mass_span"]=true;
                        feature["network_projection_normal"]=frame.Z;
                        feature["root_color"]=start.Color;feature["root_tissue"]=start.Tissue;feature["direction"]=start.Normal;
                        feature["surface_attachment"]=new D{["point"]=start.Point,["normal"]=start.Normal,["owner"]=start.Owner,["triangle"]=start.Triangle,["burial"]=radius*.88f};
                        feature["end_attachment"]=new D{["point"]=end.Point,["normal"]=end.Normal,["owner"]=end.Owner,["triangle"]=end.Triangle,["burial"]=radius*.85f};
                        var mesh=BuildSurfaceVeil(positions,seats,thickness,feature,materials,size);
                        if(mesh is null){feature["omitted"]=true;feature["omission_reason"]="Invalid surface veil";continue;}
                        var ids=mesh["indices"].AsInt32Array();var vertices=mesh["vertices"].AsVector3Array();
                        if(triangles+ids.Length/3>activeTriangleLimit){mesh.Dispose();feature["omitted"]=true;break;}
                        var box=new Aabb(vertices[0],Vector3.Zero);foreach(var p in vertices)box=box.Expand(p);
                        feature["bounds"]=box;feature["network_triangles"]=ids.Length/3;
                        output.Add(new D{["feature"]=feature,["mesh"]=mesh});triangles+=ids.Length/3;total++;veils++;
                        // Raise an actual narrow cord along the sheet's
                        // tension lanes. It seats on the final membrane mesh,
                        // and inherits exactly the same body deformation.
                        var veilNormals=mesh["normals"].AsVector3Array();var veilColors=mesh["colors"].AsColorArray();
                        for(int lane=0;lane<2&&total<coverLimit;lane++)
                        {
                            int ribColumn=1+lane;float ribRadius=size*R(.009f,.016f);
                            var controlPoints=new Vector3[rows+1];
                            for(int row=0;row<=rows;row++)
                            {
                                int index=row*stride+ribColumn;
                                controlPoints[row]=vertices[index]+veilNormals[index]*ribRadius*.50f;
                            }
                            var rib=new Vector3[18];var ribWidths=new float[rib.Length];
                            for(int row=0;row<rib.Length;row++)
                            {
                                float t=(float)row/(rib.Length-1);
                                rib[row]=SmoothRail(controlPoints,t);rib[row].Y=Math.Max(rib[row].Y,ground+size*.025f);
                                ribWidths[row]=ribRadius*(.75f+.25f*MathF.Sin(t*MathF.PI));
                            }
                            int firstRib=ribColumn,lastRib=rows*stride+ribColumn;
                            var ribStart=new NetworkSeat(vertices[firstRib],veilNormals[firstRib],veilColors[firstRib],5,-1,id);
                            var ribEnd=new NetworkSeat(vertices[lastRib],veilNormals[lastRib],veilColors[lastRib],5,-1,id);
                            rib[0]=ribStart.Point-ribStart.Normal*ribWidths[0]*.88f;
                            rib[^1]=ribEnd.Point-ribEnd.Normal*ribWidths[^1]*.85f;
                            if(ValidPath(rib,ribRadius))
                            {
                                var tendon=AddNetwork(feature,ribStart,ribEnd,rib,ribWidths,"tissue_bridge","root",false);
                                if(tendon is not null)tendon["feature"].AsGodotDictionary()["network_membrane_rib"]=true;
                            }
                        }
                        // Fine strands grow from the final exposed sheet
                        // edge, rather than beginning on hidden body seats.
                        for(int strand=0;strand<2&&total<coverLimit;strand++)
                        {
                            int col=1+strand;var anchor=seats[rows*stride+col];
                            int index=rows*stride+col;var p=vertices[index];
                            anchor=new NetworkSeat(p,veilNormals[index],veilColors[index],5,-1,id);
                            float r=size*R(.0035f,.0085f),drop=Math.Min(p.Y-ground-size*.028f,size*R(.29f,.82f));
                            if(drop<size*.07f)continue;
                            var cord=new Vector3[18];var profile=new float[18];
                            cord[0]=anchor.Point-anchor.Normal*r*.88f;
                            for(int j=0;j<cord.Length;j++)
                            {
                                float t=(float)j/(cord.Length-1);
                                if(j>0)
                                {
                                    var q=p+Vector3.Down*drop*t+normal*(r*1.2f+size*.026f*t)+
                                        frame.X*(size*.035f*MathF.Sin(t*4.1f+angle)*MathF.Sin(t*MathF.PI));
                                    q.Y=Math.Max(q.Y,ground+Math.Max(r*2,size*.025f));cord[j]=q;
                                }
                                profile[j]=Math.Max(size*.0018f,r*(1-.82f*t));
                            }
                            // A short cord has no room for a motion-free
                            // collar, so keep the complete strand coupled.
                            if(ValidPath(cord,r))AddNetwork(feature,anchor,null,cord,profile,strand%2==0?"mucus_tether":"slime_cord","root",drop>=r*14);
                        }
                        break;
                    }
                }
                // A separate surface-hugging vascular/tendon path crosses
                // each sector. It joins real sampled endpoints and moves
                // with the shell rather than sliding over the body.
                if(total>=coverLimit)continue;
                for(int attempt=0;attempt<3;attempt++)
                {
                    float x=R(-.38f,.38f),y=R(.12f,.58f),length=R(.47f,.90f);
                    var path=new Vector3[18];var profile=new float[path.Length];var locations=new Vector2[path.Length];
                    var a=default(NetworkSeat);var b=default(NetworkSeat);
                    float r=size*R(.012f,.023f);bool valid=true;
                    for(int j=0;j<path.Length;j++)
                    {
                        float t=(float)j/(path.Length-1);var q=new Vector2(x+.14f*MathF.Sin(t*4.2f+angle)*MathF.Sin(t*MathF.PI),y-length*t);
                        locations[j]=q;
                        if(!SeatAt(q,out var site)||site.Tissue==8){valid=false;break;}
                        if(j==0)a=site;if(j==path.Length-1)b=site;
                        float bury=j==0||j==path.Length-1?-.88f:.65f+.40f*MathF.Sin(t*8+angle);
                        path[j]=site.Point+site.Normal*r*bury;
                        profile[j]=r*(.70f+.30f*MathF.Sin(t*MathF.PI));
                    }
                    if(!valid||!ValidPath(path,r))continue;
                    // Match root/end burial to authored endpoint radii.
                    path[0]=a.Point-a.Normal*profile[0]*.88f;path[^1]=b.Point-b.Normal*profile[^1]*.85f;
                    var host=features[Math.Clamp(a.Owner,0,features.Count-1)].AsGodotDictionary();
                    var trunk=AddNetwork(host,a,b,path,profile,"tissue_bridge",sector%3==0&&N(Controls,"veins")>.15?"vein":"root",false);
                    if(trunk is not null&&N(Controls,"branches")>.15&&total<coverLimit)
                    {
                        var trunkFeature=trunk["feature"].AsGodotDictionary();var trunkMesh=trunk["mesh"].AsGodotDictionary();
                        var v=trunkMesh["vertices"].AsVector3Array();var n=trunkMesh["normals"].AsVector3Array();
                        var c=trunkMesh["colors"].AsColorArray();var uv=trunkMesh["uvs"].AsVector2Array();
                        int sides=trunkMesh["sides"].AsInt32(),ring=sector%2==0?5:9;
                        float sign=sector%2==0?-1:1;
                        var direction=(frame.X*sign+frame.Z*.35f).Normalized();int vertex=ring*sides;
                        for(int side=1;side<sides;side++)if(n[ring*sides+side].Dot(direction)>n[vertex].Dot(direction))vertex=ring*sides+side;
                        var startSeat=new NetworkSeat(v[vertex],n[vertex],c[vertex],(int)uv[vertex].X,-1,trunkFeature["id"].AsInt32());
                        var branch=new Vector3[15];var branchWidths=new float[15];var endSeat=default(NetworkSeat);
                        float branchRadius=r*R(.43f,.64f),reach=R(.16f,.32f);bool branchValid=true;
                        for(int j=0;j<branch.Length;j++)
                        {
                            float t=(float)j/(branch.Length-1);var q=locations[ring]+new Vector2(sign*reach*t,.04f*MathF.Sin(t*MathF.PI)-length*.28f*t);
                            if(!SeatAt(q,out var seat)||seat.Tissue==8){branchValid=false;break;}
                            branchWidths[j]=branchRadius*(1-.49f*t);
                            branch[j]=seat.Point+seat.Normal*branchWidths[j]*(.45f+.20f*MathF.Sin(t*8+angle));
                            if(j==branch.Length-1)endSeat=seat;
                        }
                        branch[0]=startSeat.Point-startSeat.Normal*branchWidths[0]*.88f;
                        branch[^1]=endSeat.Point-endSeat.Normal*branchWidths[^1]*.85f;
                        if(branchValid&&ValidPath(branch,branchRadius))
                        {
                            var child=AddNetwork(trunkFeature,startSeat,endSeat,branch,branchWidths,"network_fork","root",false);
                            if(child is not null)child["feature"].AsGodotDictionary()["network_surface_branch"]=true;
                        }
                    }
                    break;
                }
            }
        }
        bool ValidPath(Vector3[] points,float radius)
        {
            if(points.Length<2||!points[0].IsFinite())return false;
            float length=0;
            for(int i=1;i<points.Length;i++)
            {
                float d=points[i].DistanceTo(points[i-1]);
                if(!points[i].IsFinite()||d<Math.Max(.003f,radius*.17f)||d>size*.48f)return false;
                length+=d;
                if(i>1&&(points[i]-points[i-1]).Normalized().Dot((points[i-1]-points[i-2]).Normalized())<-.48f)return false;
            }
            return length>radius*5;
        }
        Vector3 SampleRail(Vector3[] path,float t)
        {
            float along=Math.Clamp(t,0,1)*(path.Length-1);int i=Math.Min(path.Length-2,(int)along);
            return path[i].Lerp(path[i+1],along-i);
        }
        NetworkSeat TubeSeat(D mesh,D feature,int ring,Vector3 direction)
        {
            var v=mesh["vertices"].AsVector3Array();var n=mesh["normals"].AsVector3Array();
            var color=mesh["colors"].AsColorArray();var uv=mesh["uvs"].AsVector2Array();
            int sides=mesh["sides"].AsInt32(),vertex=ring*sides;
            for(int side=1;side<sides;side++)if(n[ring*sides+side].Dot(direction)>n[vertex].Dot(direction))vertex=ring*sides+side;
            return new NetworkSeat(v[vertex],n[vertex],color[vertex],(int)uv[vertex].X,-1,feature["id"].AsInt32());
        }
        Vector3 SmoothRail(Vector3[] path,float t)
        {
            float along=Math.Clamp(t,0,1)*(path.Length-1);int i=Math.Min(path.Length-2,(int)along);float u=along-i;
            var a=path[Math.Max(0,i-1)];var b=path[i];var c=path[i+1];var d=path[Math.Min(path.Length-1,i+2)];
            var p=(b*2+(c-a)*u+(a*2-b*5+c*4-d)*u*u+(-a+b*3-c*3+d)*u*u*u)*.5f;
            // Preserve the supported lane while removing visible polyline
            // corners; a sharp substrate step cannot create a spline loop.
            return p.Max(b.Min(c)-Vector3.One*size*.025f).Min(b.Max(c)+Vector3.One*size*.025f);
        }
        D? AddNetwork(D host,NetworkSeat start,NetworkSeat? end,Vector3[] points,float[] widths,string kind,string tissue,bool flexible,D? motionParent=null,Vector3[]? otherRail=null,int otherSupport=-1,Vector4? openingPlane=null)
        {
            if(total>=target||total>=NetworkLimit||triangles>=activeTriangleLimit)return null;
            float startBurial=widths[0]*.88f,endBurial=widths[^1]*.85f;
            if(otherRail is null)
            {
                if(points.Length<2||widths.Length!=points.Length)return null;
                // One authority seats the actual tube centerline and records
                // its attachment. Callers must not disagree by using another
                // burial fraction or the untapered radius at an endpoint.
                points=(Vector3[])points.Clone();
                points[0]=start.Point-start.Normal*startBurial;
                if(end is NetworkSeat finish)points[^1]=finish.Point-finish.Normal*endBurial;
            }
            // The normal growth feature schema remains the source of truth,
            // but the cheap, final-surface tube is constructed directly.
            var controls=new A();if(otherRail is not null)controls.Add(start.Point-start.Normal*startBurial);
            for(int i=0;i<points.Length;i+=3)controls.Add(points[i]);
            if(controls[^1].AsVector3()!=points[^1])controls.Add(points[^1]);
            int id=Growth.Path(kind,host["id"].AsInt32(),controls,widths[0],tissue,flexible?"drag":"coupled",6);
            var feature=features[id].AsGodotDictionary();
            feature["surface_network"]=true;feature["module_root"]=true;feature["module_seated"]=true;
            if(openingPlane is Vector4 plane){feature["network_canopy_web"]=true;feature["network_canopy_plane"]=plane;}
            feature["network_near_only"]=otherRail is not null||kind is "slime_cord" or "tissue_bridge" or "network_fork" or "mucus_tether" or "network_sac" or "network_tissue_knot" or "network_rootlet";feature["network_bridge"]=end.HasValue;
            if(kind=="mucus_tether")feature["transparent_veil"]=true;
            if(end is NetworkSeat support)
            {
                feature["network_supports"]=new A{start.Owner,support.Owner};
                if(kind=="mucus_tether")feature["persistent_tether"]=true;
            }
            if(motionParent is not null)feature["network_motion_owner"]=motionParent.TryGetValue("network_motion_owner",out var inherited)?inherited:motionParent["id"];
            if(otherRail is not null){feature["network_web"]=true;feature["network_supports"]=new A{host["id"],otherSupport};feature["transparent_veil"]=true;}
            feature["direction"]=start.Normal;feature["root_color"]=start.Color;feature["root_tissue"]=start.Tissue;
            feature["fringe_style"]=random.RandiRange(0,2);
            feature["flexibility"]=flexible?R(.28f,.68f):0.0;
            feature["surface_attachment"]=new D{["point"]=start.Point,["normal"]=start.Normal,["triangle"]=start.Triangle,["owner"]=start.Owner,["burial"]=startBurial};
            if(end is NetworkSeat other)feature["end_attachment"]=new D{["point"]=other.Point,["normal"]=other.Normal,["triangle"]=other.Triangle,["owner"]=other.Owner,["burial"]=endBurial};
            using var curve=new D{["points"]=points,["radii"]=widths};
            var mesh=otherRail is null?Tube(curve,feature,materials):BuildNetworkWeb(points,otherRail,feature,materials,size,ground);
            if(mesh is null){feature["omitted"]=true;feature["omission_reason"]="Unsuitable web rails";return null;}
            Integrity.orient(mesh);Integrity.recompute_normals(mesh);
            var v=mesh["vertices"].AsVector3Array();var n=mesh["normals"].AsVector3Array();var ids=mesh["indices"].AsInt32Array();
            if(!BlobLocalRefinement.ValidateClosed(v,ids,n)||ids.Length/3>240||triangles+ids.Length/3>activeTriangleLimit)
            {feature["omitted"]=true;feature["omission_reason"]="Invalid or over-budget surface network";mesh.Dispose();return null;}
            // Smooth normals at the buried transition, and match material
            // at both ends of the connecting tendons.
            n=mesh["normals"].AsVector3Array();
            var mechanic=mesh["mechanics"].AsFloat32Array();var colors=mesh["colors"].AsColorArray();var uv2=mesh["uvs2"].AsVector2Array();
            for(int i=0;i<v.Length;i++)
            {
                float t=mechanic[i*4+3],weight=(float)(1-Smooth(.01,.20,t));
                if(weight>0)n[i]=n[i].Lerp(start.Normal,weight*.48f).Normalized();
                if(end is NetworkSeat finish)
                {
                    float fade=(float)Smooth(.78,.995,t);
                    if(fade>0)
                    {
                        n[i]=n[i].Lerp(finish.Normal,fade*.48f).Normalized();
                        if(materials){colors[i]=colors[i].Lerp(finish.Color,fade);uv2[i]=new Vector2(finish.Tissue,fade);}
                    }
                }
            }
            if(kind=="mucus_tether")
            {
                var uv=mesh["uvs"].AsVector2Array();
                for(int i=0;i<v.Length;i++)
                {
                    float t=mechanic[i*4+3];uv[i]=new Vector2(3,end.HasValue?.52f+.32f*MathF.Abs(2*t-1):.86f-.30f*t);
                    if(materials)colors[i]=colors[i].Lerp(new Color(.043f,.039f,.046f),.62f*(float)Smooth(0,.3,t));
                }
                mesh["uvs"]=uv;
            }
            mesh["normals"]=n;mesh["colors"]=colors;mesh["uvs2"]=uv2;
            var bounds=new Aabb(v[0],Vector3.Zero);foreach(var p in v)bounds=bounds.Expand(p);
            feature["bounds"]=bounds;feature["network_triangles"]=ids.Length/3;
            var result=new D{["feature"]=feature,["mesh"]=mesh};output.Add(result);total++;triangles+=ids.Length/3;return result;
        }
    }
}

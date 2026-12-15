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
    internal const int NetworkLimit=104,NetworkTriangleLimit=16500,VeilLimit=10,NetworkBroadSheetLimit=344,NetworkSmallSheetLimit=248;
    internal const int DraftFringeLimit=16,DetailedFringeLimit=20,DraftLaceLimit=5,DetailedLaceLimit=8;
    private const int FineTubeRings=9,FineTubeTriangles=FineTubeRings*12;
    private const int NetworkSheetRows=4,NetworkSheetColumns=2;
    private readonly record struct NetworkSeat(Vector3 Point,Vector3 Normal,Color Color,int Tissue,int Triangle,int Owner);
    private void BuildSurfaceNetworks(D body,A output,bool materials)
    {
        if(B(dna,"soft_roller")||B(dna,"explicit_roll")||S(dna,"profile")=="smooth_mimic"||
            N(Controls,"fibers")<.15||N(Controls,"detail")<.15||N(Controls,"combinations")<.15)return;
        float size=(float)Size;int quality=dna["quality"].AsInt32();
        float webbed=NetworkGrowthTrait("webbed"),fibrous=NetworkGrowthTrait("fibrous"),collapse=NetworkGrowthTrait("collapse");
        int target=Math.Clamp((int)Math.Round((quality==0?66:92)*Math.Min(1,N(Controls,"fibers"))*
            Math.Min(1,N(Controls,"detail"))*Math.Min(1,N(Controls,"combinations"))),0,NetworkLimit);
        if(target<4)return;
        // Nine-ring fine tubes cost 108 triangles including both caps.
        // Spend fewer triangles per small strand and reserve real connecting
        // lace before large supports consume all available pieces.
        int reservedFringe=materials&&N(dna,"wetness")>.18&&N(Controls,"detail")>.15
            ?Math.Min(quality==0?DraftFringeLimit:DetailedFringeLimit,target/4):0;
        int reservedLace=N(Controls,"membranes")>.15&&N(Controls,"branches")>.15
            ?Math.Min(quality==0?DraftLaceLimit:DetailedLaceLimit,target/11):0;
        target-=reservedLace;
        int activeTriangleLimit=NetworkTriangleLimit-(reservedFringe+reservedLace)*FineTubeTriangles;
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
                bool drape=i%5==0||webbed>.72f&&i%5==3;
                bool crown=!drape&&i%6==2&&fibrous>.28f&&N(Controls,"branches")>.15&&N(Controls,"tentacles")>.15;
                float radius=size*(drape?R(.025f,.046f):crown?R(.017f,.029f):R(.0065f,.020f));
                float height=root.Point.Y-ground-radius*2.8f;
                if(height<size*.10f)continue;
                float drop=Math.Min(height,R(size*.40f,size*1.16f));
                if(drape)drop=Math.Min(height,drop*1.16f);
                float lean=R(-.44f,.44f)*drop,phase=R(0,MathF.Tau);
                // Fine strands need fewer longitudinal rings than a broad
                // load-bearing curtain. Spend the released budget on actual
                // connected branches and webs, not invisible tessellation.
                int rows=drape?14:crown?17:13;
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
                        float reach=size*(.24f+.11f*MathF.Sin(phase))*(.80f+.35f*fibrous);
                        p=root.Point+outward*(reach*t+radius)+Vector3.Up*(reach*(.40f*MathF.Sin(t*MathF.PI)-(.53f+.20f*collapse)*t))+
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
                if(!crown&&i%3!=2&&!(drape&&webbed>.58f))continue;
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
                    var fork=new Vector3[13];var profile=new float[13];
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
                    if((crown||i%6==5||drape&&webbed>.58f)&&branch==0&&N(Controls,"membranes")>.2&&total<target)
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
                    int forkRing=(fork.Length-1)*3/5,trunkRing=Math.Min(rows-2,ring+(rows-ring)*2/3);
                    var across=points[trunkRing]-fork[forkRing];
                    if(across.Length()<size*.07f||across.Length()>size*.82f)continue;
                    var from=TubeSeat(childMesh,childFeature,forkRing,across.Normalized());
                    var to=TubeSeat(trunkMesh,trunkFeature,trunkRing,-across.Normalized());
                    float linkRadius=size*R(.0045f,.008f),linkSpan=from.Point.DistanceTo(to.Point);
                    var link=new Vector3[12];var linkWidths=new float[12];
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
                var points=new Vector3[14];var widths=new float[points.Length];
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
        // Connect the already published tissues before allocating the final
        // free-hanging fluid strands. Both use the same overall network cap.
        activeTriangleLimit=NetworkTriangleLimit-reservedFringe*FineTubeTriangles;
        if(reservedLace>0)
        {
            target=Math.Min(NetworkLimit,Math.Max(target,total+reservedLace));
            GrowMicroLace(reservedLace);
        }
        activeTriangleLimit=NetworkTriangleLimit;
        if(reservedFringe>0)
        {
            int extra=Math.Min(reservedFringe,NetworkLimit-total);
            target=Math.Min(NetworkLimit,Math.Max(target,total+extra));
            GrowLiquidFringe(extra);
        }
        void GrowMicroLace(int extra)
        {
            if(extra<=0||triangles>=activeTriangleLimit||Cancelled())return;
            // Collect a small, spatially separated sample of real exposed
            // rim/cord vertices, never nominal control points in empty space.
            var samples=new List<(D Feature,NetworkSeat Seat,int Motion,bool Flexible,float Width)>();
            var bounds=new Aabb(shell.Vertices[0],Vector3.Zero);
            foreach(var point in shell.Vertices)bounds=bounds.Expand(point);
            var center=bounds.GetCenter();
            foreach(var raw in output)
            {
                if(Cancelled())return;
                var item=raw.AsGodotDictionary();var feature=item["feature"].AsGodotDictionary();
                if(!B(feature,"surface_network")||!Is(S(feature,"feature_type"),"network_web","surface_veil","network_drape","network_crown","tissue_bridge","network_fork","slime_cord"))continue;
                var mesh=item["mesh"].AsGodotDictionary();var vertices=mesh["vertices"].AsVector3Array();
                var normals=mesh["normals"].AsVector3Array();var colors=mesh["colors"].AsColorArray();var uv=mesh["uvs"].AsVector2Array();
                int owner=feature["id"].AsInt32(),motion=feature.TryGetValue("network_motion_owner",out var inherited)?inherited.AsInt32():owner;
                bool flexible=features[motion].AsGodotDictionary()["flexibility"].AsSingle()>.01f;
                bool sheet=feature.ContainsKey("network_aperture_rings");
                var line=mesh.TryGetValue("centerline",out var curve)?curve.AsVector3Array():Array.Empty<Vector3>();
                int sides=mesh.TryGetValue("sides",out var sideCount)?sideCount.AsInt32():0;
                if(!sheet&&(line.Length<3||sides<=0))continue;
                int half=vertices.Length/2,grid=sheet?(NetworkSheetRows+1)*(NetworkSheetColumns+1):0;
                int rimEnd=sheet?grid+feature["network_aperture_count"].AsInt32()*feature["network_aperture_sides"].AsInt32():0;
                var selected=new List<Vector3>();
                for(int slot=0;slot<6;slot++)
                {
                    int best=-1;float bestScore=float.NegativeInfinity,bestWidth=0;
                    for(int i=0;i<vertices.Length;i++)
                    {
                        var point=vertices[i];var normal=normals[i];float width;
                        if(!point.IsFinite()||!normal.IsFinite()||point.Y<ground+size*.15f)continue;
                        if(sheet)
                        {
                            int local=i%half;
                            if(local<grid||local>=rimEnd)continue;
                            width=vertices[local].DistanceTo(vertices[local+half])*.5f;
                        }
                        else
                        {
                            int ring=i/sides;
                            if(ring<1||ring>=line.Length-1)continue;
                            width=point.DistanceTo(line[ring]);
                        }
                        if(width<size*.0026f)continue;
                        var outward=new Vector3(point.X-center.X,0,point.Z-center.Z).Normalized();
                        if(outward.LengthSquared()<.1f||normal.Dot(outward)<-.18f)continue;
                        float separation=size*size*.22f;
                        foreach(var used in selected)separation=Math.Min(separation,used.DistanceSquaredTo(point));
                        if(separation<size*size*.010f)continue;
                        float score=normal.Dot(outward)*.25f-normal.Y*.20f+separation/(size*size);
                        if(score>bestScore){best=i;bestScore=score;bestWidth=width;}
                    }
                    if(best<0)break;
                    selected.Add(vertices[best]);
                    samples.Add((feature,new NetworkSeat(vertices[best],normals[best],colors[best],(int)uv[best].X,-1,owner),
                        motion,flexible,Math.Min(bestWidth*.47f,size*.0075f)));
                }
            }
            var pairs=new List<(int A,int B,float Score)>();
            for(int i=0;i<samples.Count;i++)
            {
                if(Cancelled())return;
                for(int j=i+1;j<samples.Count;j++)
                {
                    var a=samples[i];var b=samples[j];
                    // Independent flexible strands cannot share a single
                    // attachment motion. Same-family or two static supports
                    // are exact under the existing deformation contract.
                    if(a.Seat.Owner==b.Seat.Owner||a.Motion!=b.Motion&&(a.Flexible||b.Flexible))continue;
                    var delta=b.Seat.Point-a.Seat.Point;float span=delta.Length()/size;
                    if(span<.12f||span>.56f||Math.Abs(delta.Y)>size*.40f)continue;
                    var direction=delta.Normalized();
                    if(a.Seat.Normal.Dot(direction)<-.48f||b.Seat.Normal.Dot(-direction)<-.48f)continue;
                    float score=1-Math.Abs(span-.30f)*1.9f+(a.Seat.Normal.Dot(direction)+b.Seat.Normal.Dot(-direction))*.12f;
                    pairs.Add((i,j,score));
                }
            }
            pairs.Sort((a,b)=>{int score=b.Score.CompareTo(a.Score);if(score!=0)return score;int first=a.A.CompareTo(b.A);return first!=0?first:a.B.CompareTo(b.B);});
            var usedPairs=new HashSet<(int,int)>();var usedSeats=new HashSet<int>();var useCount=new Dictionary<int,int>();
            var source=new BlobModuleProjection.Source(new[]{shell}.Concat(modules.Values));
            var projections=new Dictionary<int,BlobModuleProjection>();var extent=bounds.Size*.5f;
            int built=0,attempts=0;
            foreach(var pair in pairs)
            {
                if(Cancelled()||built>=extra||total>=target||triangles>=activeTriangleLimit||attempts>=96)break;
                var a=samples[pair.A];var b=samples[pair.B];int ownerA=a.Seat.Owner,ownerB=b.Seat.Owner;
                var key=(Math.Min(ownerA,ownerB),Math.Max(ownerA,ownerB));
                if(usedPairs.Contains(key)||usedSeats.Contains(pair.A)||usedSeats.Contains(pair.B)||
                    useCount.GetValueOrDefault(ownerA)>=2||useCount.GetValueOrDefault(ownerB)>=2)continue;
                attempts++;
                var midpoint=(a.Seat.Point+b.Seat.Point)*.5f-center;
                var outward=new Vector3(midpoint.X,0,midpoint.Z).Normalized();
                if(outward.LengthSquared()<.1f)continue;
                int sector=((int)MathF.Round(MathF.Atan2(outward.Z,outward.X)*8/MathF.Tau)+8)%8;
                if(!projections.TryGetValue(sector,out var projection))
                {
                    float angle=sector*MathF.Tau/8;var frame=Frame(new Vector3(MathF.Cos(angle),0,MathF.Sin(angle)));
                    var radii=new Vector3(Math.Max(size*.25f,extent.Dot(frame.X.Abs())),Math.Max(size*.25f,extent.Dot(frame.Y.Abs())),Math.Max(size*.25f,extent.Dot(frame.Z.Abs())));
                    projection=new BlobModuleProjection(source,center,radii,frame);projections.Add(sector,projection);
                }
                float span=a.Seat.Point.DistanceTo(b.Seat.Point),radius=Math.Min(a.Width,b.Width)*R(.72f,.96f);
                if(radius<size*.0012f)continue;
                float sag=span*R(.13f,.30f),lift=size*R(.024f,.052f);var points=new Vector3[FineTubeRings];var widths=new float[points.Length];
                for(int i=0;i<points.Length;i++)
                {
                    float t=(float)i/(points.Length-1),arch=MathF.Sin(t*MathF.PI);
                    points[i]=a.Seat.Point.Lerp(b.Seat.Point,t)+outward*(lift*arch)+Vector3.Down*(sag*arch);
                    widths[i]=radius*(.43f+.57f*MathF.Pow(MathF.Abs(2*t-1),.72f));
                }
                points[0]=a.Seat.Point-a.Seat.Normal*widths[0]*.88f;points[^1]=b.Seat.Point-b.Seat.Normal*widths[^1]*.85f;
                bool clear=true;
                // Reject buried or floor-clipping spans instead of bending
                // them through a wall. Test midsegments as well as vertices.
                for(int i=1;i<16;i++)
                {
                    var point=SampleRail(points,i/16f);var local=projection.Local(point);
                    if(point.Y<ground+size*.024f||projection.Sample(new Vector2(local.X,local.Y),out var seat)&&
                        seat.Z>local.Z+size*.004f/projection.Radii.Z){clear=false;break;}
                }
                if(!clear||!ValidPath(points,radius))continue;
                bool mucus=N(dna,"wetness")>.25&&built%3!=0;
                var link=AddNetwork(a.Feature,a.Seat,b.Seat,points,widths,mucus?"mucus_tether":"tissue_bridge","root",false,a.Feature);
                if(link is null)continue;
                var feature=link["feature"].AsGodotDictionary();feature["network_crosslink"]=true;feature["network_micro_lace"]=true;
                usedPairs.Add(key);usedSeats.Add(pair.A);usedSeats.Add(pair.B);
                useCount[ownerA]=useCount.GetValueOrDefault(ownerA)+1;useCount[ownerB]=useCount.GetValueOrDefault(ownerB)+1;built++;
            }
        }
        void GrowLiquidFringe(int extra)
        {
            if(extra<=0||triangles>=activeTriangleLimit)return;
            var candidates=new List<(D Feature,NetworkSeat Seat,float Score,int Rank,float Width)>();
            foreach(var raw in output)
            {
                var item=raw.AsGodotDictionary();var feature=item["feature"].AsGodotDictionary();
                if(!B(feature,"surface_network")||!Is(S(feature,"feature_type"),"network_web","surface_veil","network_drape","network_crown","tissue_bridge","network_fork","slime_cord"))continue;
                var mesh=item["mesh"].AsGodotDictionary();var v=mesh["vertices"].AsVector3Array();
                var n=mesh["normals"].AsVector3Array();var c=mesh["colors"].AsColorArray();
                var uv=mesh["uvs"].AsVector2Array();var mech=mesh["mechanics"].AsFloat32Array();
                int owner=feature["id"].AsInt32();
                var line=mesh.TryGetValue("centerline",out var curve)?curve.AsVector3Array():Array.Empty<Vector3>();
                int sides=mesh.TryGetValue("sides",out var sideCount)?sideCount.AsInt32():0;
                bool sheet=feature.ContainsKey("network_aperture_rings");
                var roots=new List<Vector3>();
                bool broad=Is(S(feature,"feature_type"),"network_web","surface_veil","network_crown","network_drape");
                for(int k=0;k<(broad?3:2);k++)
                {
                    int best=-1;float rank=float.NegativeInfinity,bestWidth=0;
                    for(int i=0;i<v.Length;i++)
                    {
                        float t=mech[i*4+3],height=v[i].Y-ground;
                        if((!broad&&t<.35f)||height<size*.20f||n[i].Y>.42f||roots.Any(q=>q.DistanceSquaredTo(v[i])<size*size*.009f))continue;
                        float width;
                        if(sheet){int half=v.Length/2,local=i%half;width=v[local].DistanceTo(v[local+half])*.5f;}
                        else if(sides>0&&i/sides<line.Length)width=v[i].DistanceTo(line[i/sides]);
                        else continue;
                        if(width<size*.0028f)continue;
                        var outward=new Vector3(v[i].X,0,v[i].Z).Normalized();
                        float exterior=n[i].Dot(outward);
                        if(exterior<-.12f)continue;
                        float score=height/size*.30f-n[i].Y*.36f+exterior*.28f+(broad?0:t*.13f);
                        if(score>rank){rank=score;best=i;bestWidth=width;}
                    }
                    if(best<0)break;
                    roots.Add(v[best]);
                    candidates.Add((feature,new NetworkSeat(v[best],n[best],c[best],(int)uv[best].X,-1,owner),rank,k,bestWidth));
                }
            }
            // Cover different supports before adding a second string to the
            // same lip, rather than clustering every drip on the high crown.
            candidates.Sort((a,b)=>{int rank=a.Rank.CompareTo(b.Rank);if(rank!=0)return rank;int order=b.Score.CompareTo(a.Score);return order!=0?order:a.Seat.Owner.CompareTo(b.Seat.Owner);});
            var used=new List<Vector3>();int built=0;
            var bounds=new Aabb(shell.Vertices[0],Vector3.Zero);foreach(var v in shell.Vertices)bounds=bounds.Expand(v);
            foreach(var candidate in candidates)
            {
                if(Cancelled()||built>=extra||total>=target||triangles>=activeTriangleLimit)break;
                var seat=candidate.Seat;
                if(used.Any(q=>q.DistanceSquaredTo(seat.Point)<size*size*.0075f))continue;
                var outward=new Vector3(seat.Normal.X,0,seat.Normal.Z).Normalized();
                if(outward.LengthSquared()<.1f)outward=new Vector3(seat.Point.X,0,seat.Point.Z).Normalized();
                if(outward.LengthSquared()<.1f)continue;
                var frame=Frame(outward);var extent=bounds.Size*.5f;
                var radii=new Vector3(Math.Max(size*.25f,extent.Dot(frame.X.Abs())),Math.Max(size*.25f,extent.Dot(frame.Y.Abs())),Math.Max(size*.25f,extent.Dot(frame.Z.Abs())));
                var projection=new BlobModuleProjection(shell,bounds.GetCenter(),radii,frame);
                float radius=Math.Min(size*R(.0028f,.0078f),candidate.Width*.56f);
                if(radius<size*.0015f)continue;
                float length=Math.Min(seat.Point.Y-ground-size*.045f,size*R(.22f,1.09f));
                if(length<size*.14f)continue;
                var points=new Vector3[FineTubeRings];var widths=new float[FineTubeRings];bool valid=true;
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
                var liquidFeature=piece["feature"].AsGodotDictionary();
                liquidFeature["surface_liquid_fringe"]=true;
                used.Add(seat.Point);built++;
                if(built>=extra||built%3!=1||N(Controls,"branches")<=.15||length<size*.29f)continue;
                // A few pendant strings divide into a much finer secondary
                // drip. Both inherit their actual parent's complete motion,
                // so this hierarchy remains connected as the creature moves.
                var liquidMesh=piece["mesh"].AsGodotDictionary();
                int ring=4;var branchDirection=(outward*.60f+frame.X*(drift<0?-.70f:.70f)+Vector3.Down*.55f).Normalized();
                var branchSeat=TubeSeat(liquidMesh,liquidFeature,ring,branchDirection);
                float branchRadius=Math.Min(radius*R(.40f,.58f),widths[ring]*.46f),branchDrop=Math.Min(branchSeat.Point.Y-ground-size*.04f,length*R(.35f,.67f));
                if(branchDrop<size*.11f)continue;
                var fork=new Vector3[FineTubeRings];var forkWidths=new float[fork.Length];
                for(int i=0;i<fork.Length;i++)
                {
                    float t=(float)i/(fork.Length-1),sine=MathF.Sin(t*MathF.PI*.5f);
                    fork[i]=branchSeat.Point+branchDirection*(branchDrop*.34f*sine)+Vector3.Down*(branchDrop*t);
                    fork[i].Y=Math.Max(fork[i].Y,ground+size*.025f);
                    float tip=MathF.Exp(-MathF.Pow((t-.85f)/.13f,2));
                    forkWidths[i]=Math.Max(size*.0010f,branchRadius*(1-.78f*t+.45f*tip));
                    if(i>0)
                    {
                        var local=projection.Local(fork[i]);
                        if(projection.Sample(new Vector2(local.X,local.Y),out var support)&&support.Z>local.Z+size*.008f/radii.Z)
                        {valid=false;break;}
                    }
                }
                fork[0]=branchSeat.Point-branchSeat.Normal*forkWidths[0]*.88f;
                if(!valid||!ValidPath(fork,branchRadius))continue;
                var dependent=AddNetwork(liquidFeature,branchSeat,null,fork,forkWidths,"mucus_tether","root",true,liquidFeature);
                if(dependent is null)continue;
                dependent["feature"].AsGodotDictionary()["surface_liquid_fringe"]=true;
                built++;
            }
        }
        void GrowCanopies(BlobModuleProjection.Source source)
        {
            if(!B(dna,"reference_growth")||N(Controls,"membranes")<=.15||N(Controls,"branches")<=.15||N(Controls,"tentacles")<=.15)return;
            uint seed=unchecked((uint)dna["seed"].AsInt64());bool raised=B(dna,"canopy_raised");
            float population=NetworkSheetNoise(seed,307);
            int families=raised?(population<.14f?0:population<.78f?1:2):population<.40f?1:0;
            families=Math.Min(families,Math.Max(0,(target-total)/4));if(families==0)return;
            bool overhead=raised&&webbed>.58f&&NetworkSheetNoise(seed,311)<.12f;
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
                float upperLift=shellLimit+size*(high?R(.40f,.49f):R(.28f,.37f))-upperMid;
                float lowerLift=shellLimit+size*(high?R(.23f,.28f):R(.34f,.43f))-lowerMid;
                if(upperLift>size*1.34f||lowerLift>size*1.48f||upperLift<size*.10f||lowerLift<size*.10f)
                continue;
                float upperRadius=size*R(.041f,.061f),lowerRadius=upperRadius*R(.72f,.94f),phase=R(0,MathF.Tau);
                float slingPhase=NetworkSheetNoise(seed,341+family*7)*MathF.Tau;
                float sagCenter=.27f+.46f*NetworkSheetNoise(seed,342+family*7);
                float sagDepth=size*(.18f+.12f*NetworkSheetNoise(seed,343+family*7));
                var upper=new Vector3[20];var lower=new Vector3[20];var upperWidths=new float[20];var lowerWidths=new float[20];
                for(int i=0;i<upper.Length;i++)
                {
                    float t=i/19f,sine=Math.Max(0,MathF.Sin(t*MathF.PI)),flat=sine*(.84f+.16f*sine);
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
            // Ten deterministic sectors surround the actual visible
            // geometry. Additional high points sample the crown of the
            // mass; no camera-dependent or seed-specific placement.
            var bounds=new Aabb(shell.Vertices[0],Vector3.Zero);foreach(var p in shell.Vertices)bounds=bounds.Expand(p);
            var center=bounds.GetCenter();var extents=bounds.Size*.5f;
            float angle0=R(0,MathF.Tau);
            int count=Math.Clamp((int)Math.Round((quality==0?6:10)*Math.Min(1,N(Controls,"membranes"))),0,VeilLimit);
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
                        bool fine=sector%3!=0;
                        float scale=fine?.52f+.12f*webbed:1;
                        float x=R(-.25f,.25f),y=R(.23f,.62f),span=R(.73f,1.18f)*scale*(1-attempt*.075f),length=R(.78f,1.30f)*(fine?.64f+.12f*collapse:1)*(1-attempt*.075f);
                        // If a wide sheet cannot be seated on a concave or
                        // very small mass, retain a supported smaller flap.
                        if(attempt>=4){x=attempt==4?0:.10f;y=attempt==4?.32f:.23f;span=attempt==4?.54f:.43f;length=attempt==4?.64f:.50f;}
                        const int rows=NetworkSheetRows,cols=NetworkSheetColumns,stride=cols+1;
                        var seats=new NetworkSeat[(rows+1)*stride];var positions=new Vector3[seats.Length];var thickness=new float[seats.Length];
                        bool valid=true;
                        for(int row=0;row<=rows&&valid;row++)
                        {
                            float t=(float)row/rows,wave=MathF.Sin(t*MathF.PI);
                            float width=span*(.70f+.24f*MathF.Sin(t*2.1f)+.10f*MathF.Sin(t*7+angle));
                            Vector2 Location(float u)
                            {
                                float lane=u+.055f*MathF.Sin(u*MathF.PI)*MathF.Sin(t*5.4f+angle+u*8);
                                // Unequal hanging lobes meet a raised tension
                                // notch; the free lower contour cannot become
                                // a straight rectangular hem across the mass.
                                float notch=(.16f+.10f*MathF.Sin(angle*.71f))*MathF.Sin(u*MathF.PI);
                                float along=t+.035f*wave*MathF.Sin(u*7.2f+angle+t*4)-notch*t*t;
                                return new Vector2(x+(lane-.5f)*width+.08f*MathF.Sin(t*3.5f+angle)*t,
                                    y-length*along+.055f*t*t*MathF.Cos(u*MathF.Tau+angle*.25f));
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
                                float peel=sideFade*(.15f*wave+(.16f+.14f*collapse)*t*t)*size;
                                float lift=peel+sideFade*wave*size*.019f*MathF.Sin(u*8+t*4.2f+angle);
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
                                thickness[index]=.26f+.59f*(1-sideFade)+.13f*MathF.Sin(u*7+t*5+angle);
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
                        // A few broad patches reinforce one buried border.
                        // Continuous middle cords would cross the merged
                        // pores and restore the old two-column wire frame.
                        var veilNormals=mesh["normals"].AsVector3Array();var veilColors=mesh["colors"].AsColorArray();
                        int ribCount=!fine&&sector%2==0?1:0;
                        for(int lane=0;lane<ribCount&&total<coverLimit;lane++)
                        {
                            int ribColumn=sector%4==0?0:cols;float ribRadius=size*R(.010f,.020f);
                            var controlPoints=new Vector3[rows+1];
                            for(int row=0;row<=rows;row++)
                            {
                                int index=row*stride+ribColumn;
                                controlPoints[row]=vertices[index]+veilNormals[index]*ribRadius*.20f;
                            }
                            var rib=new Vector3[14];var ribWidths=new float[rib.Length];
                            for(int row=0;row<rib.Length;row++)
                            {
                                float t=(float)row/(rib.Length-1);
                                rib[row]=SmoothRail(controlPoints,t);rib[row].Y=Math.Max(rib[row].Y,ground+size*.025f);
                                ribWidths[row]=ribRadius*(.47f+.53f*MathF.Pow(MathF.Abs(2*t-1),.85f))*
                                    (1+.25f*MathF.Sin(t*MathF.PI)*MathF.Sin(t*8+angle));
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
                            var cord=new Vector3[12];var profile=new float[12];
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
                    float r=size*R(.014f,.027f);bool valid=true;
                    for(int j=0;j<path.Length;j++)
                    {
                        float t=(float)j/(path.Length-1);var q=new Vector2(x+.14f*MathF.Sin(t*4.2f+angle)*MathF.Sin(t*MathF.PI),y-length*t);
                        locations[j]=q;
                        if(!SeatAt(q,out var site)||site.Tissue==8){valid=false;break;}
                        if(j==0)a=site;if(j==path.Length-1)b=site;
                        float wave=MathF.Sin(t*8+angle);
                        float bury=j==0||j==path.Length-1?-.88f:.05f+.28f*wave*wave;
                        path[j]=site.Point+site.Normal*r*bury;
                        profile[j]=r*(.58f+.42f*MathF.Abs(2*t-1))*(1+.28f*MathF.Sin(t*MathF.PI)*wave);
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
                            float wave=MathF.Sin(t*8+angle);
                            branch[j]=seat.Point+seat.Normal*branchWidths[j]*(.08f+.20f*wave*wave);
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
            feature["network_near_only"]=otherRail is not null||kind is "slime_cord" or "tissue_bridge" or "network_fork" or "mucus_tether";feature["network_bridge"]=end.HasValue;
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
            if(feature.TryGetValue("network_topology",out var topology)&&topology.AsString() is "rounded_openwork_v4" or "rounded_openwork_v5" or "rounded_openwork_v6")
                SmoothNetworkRimNormals(mesh,feature["network_aperture_count"].AsInt32(),feature["network_aperture_sides"].AsInt32());
            var v=mesh["vertices"].AsVector3Array();var n=mesh["normals"].AsVector3Array();var ids=mesh["indices"].AsInt32Array();
            int pieceLimit=B(feature,"network_broad_sheet")?NetworkBroadSheetLimit:feature.ContainsKey("network_topology")?NetworkSmallSheetLimit:240;
            if(!BlobLocalRefinement.ValidateClosed(v,ids,n)||ids.Length/3>pieceLimit||triangles+ids.Length/3>activeTriangleLimit)
            {feature["omitted"]=true;feature["omission_reason"]="Invalid or over-budget surface network";mesh.Dispose();return null;}
            // Smooth normals at the buried transition, and match material
            // at both ends of the connecting tendons.
            n=mesh["normals"].AsVector3Array();
            var mechanic=mesh["mechanics"].AsFloat32Array();var colors=mesh["colors"].AsColorArray();var uv2=mesh["uvs2"].AsVector2Array();
            for(int i=0;i<v.Length;i++)
            {
                float t=mechanic[i*4+3],weight=(float)(1-Smooth(.01,.20,t));
                // A closed thin sheet has two opposing optical surfaces.
                // Blending both layers toward a single root normal produces
                // inverted highlights and visible false folds.
                if(weight>0&&otherRail is null)n[i]=n[i].Lerp(start.Normal,weight*.48f).Normalized();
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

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
    internal const int NetworkLimit=104,NetworkTriangleLimit=16500,VeilLimit=10;
    private readonly record struct NetworkSeat(Vector3 Point,Vector3 Normal,Color Color,int Tissue,int Triangle,int Owner);
    private void BuildSurfaceNetworks(D body,A output,bool materials)
    {
        if(B(dna,"soft_roller")||B(dna,"explicit_roll")||S(dna,"profile")=="smooth_mimic"||
            N(Controls,"fibers")<.15||N(Controls,"detail")<.15||N(Controls,"combinations")<.15)return;
        float size=(float)Size;int quality=dna["quality"].AsInt32();
        int target=Math.Clamp((int)Math.Round((quality==0?66:92)*Math.Min(1,N(Controls,"fibers"))*
            Math.Min(1,N(Controls,"detail"))*Math.Min(1,N(Controls,"combinations"))),0,NetworkLimit);
        if(target<4)return;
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
            GrowCoverage(covered);
        }
        foreach(var candidate in hosts)
        {
            if(Cancelled()||total>=target||triangles>=NetworkTriangleLimit||groups>=10)break;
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
            int wanted=Math.Min(target-total,random.RandiRange(6,10));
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
            for(int i=0;i<roots.Count&&total<target&&triangles<NetworkTriangleLimit;i++)
            {
                if(Cancelled())return;var root=roots[i];
                bool drape=i%5==0;bool crown=!drape&&i%4==1&&N(Controls,"branches")>.15&&N(Controls,"tentacles")>.15;
                float radius=size*(drape?R(.029f,.054f):crown?R(.015f,.031f):R(.0065f,.024f));
                float height=root.Point.Y-ground-radius*2.8f;
                if(height<size*.10f)continue;
                float drop=Math.Min(height,R(size*.40f,size*1.16f));
                if(drape)drop=Math.Min(height,drop*1.16f);
                float lean=R(-.44f,.44f)*drop,phase=R(0,MathF.Tau);
                int rows=drape?13:crown?12:10;
                var points=new Vector3[rows+1];var widths=new float[rows+1];
                Vector3 outward=(root.Normal+frame.Z*.55f).Normalized();
                for(int j=0;j<=rows;j++)
                {
                    float t=(float)j/rows;
                    float r=radius*(.96f+.23f*MathF.Sin(t*MathF.PI))*(1-.77f*MathF.Pow(t,1.35f));
                    if(j==0){points[j]=root.Point-root.Normal*radius*.88f;widths[j]=radius;continue;}
                    // Some portions hug the actual shell and the lower
                    // portions peel away into gravity-draped cords.
                    var p=root.Point+Vector3.Down*(drop*t)+sideways*(lean*t+.16f*drop*MathF.Sin(t*5.8f+phase)*MathF.Sin(t*MathF.PI))+
                        outward*(radius*1.25f+drop*(.12f*t+.20f*MathF.Sin(t*MathF.PI)));
                    if(crown)
                    {
                        // Curved outgrowths turn back down like wet branching
                        // roots, never a repeated row of straight antennae.
                        float reach=size*(.34f+.16f*MathF.Sin(phase));
                        p=root.Point+outward*(reach*t+radius)+Vector3.Up*(reach*(.70f*MathF.Sin(t*MathF.PI)-.26f*t))+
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
                    points[j]=p;widths[j]=Math.Max(size*.0042f,r);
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
                    var fork=new Vector3[9];var profile=new float[9];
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
                        profile[j]=Math.Max(size*.0031f,branchRadius*(1-.84f*t));
                    }
                    if(!ValidPath(fork,branchRadius))continue;
                    var child=AddNetwork(trunkFeature,site,null,fork,profile,"network_fork","root",true,trunkFeature);
                    if(child is null||!crown||branch!=0||groups%2!=1||N(Controls,"membranes")<.2||total>=target)continue;
                    // The local web spans the actual parent and fork
                    // centerlines. Both rails inherit the same motion field.
                    var childFeature=child["feature"].AsGodotDictionary();
                    var railA=new Vector3[8];var railB=new Vector3[8];
                    for(int j=0;j<8;j++)
                    {
                        float t=.24f+.70f*j/7f;
                        railA[j]=SampleRail(fork,t);railB[j]=SampleRail(points,Mathf.Lerp((float)ring/rows,Math.Min(.95f,(float)ring/rows+.42f),t));
                    }
                    AddNetwork(trunkFeature,site,null,railA,profile,"network_web","membrane",true,trunkFeature,railB,childFeature["id"].AsInt32());
                }
            }
            // Sparse connecting tendons between nearby seats. These do
            // not have unbound tip motion: both ends stay with the shell.
            for(int i=0;i+1<roots.Count&&total<target&&triangles<NetworkTriangleLimit;i+=3)
            {
                var a=roots[i];int best=-1;float distance=float.PositiveInfinity;
                for(int j=i+1;j<roots.Count;j++)
                {
                    float d=a.Point.DistanceTo(roots[j].Point);
                    if(d>size*.14f&&d<size*.61f&&d<distance){distance=d;best=j;}
                }
                if(best<0)continue;
                var b=roots[best];float radius=size*R(.0085f,.0155f);
                var points=new Vector3[10];var widths=new float[points.Length];
                var outward=(a.Normal+b.Normal+frame.Z).Normalized();
                for(int j=0;j<points.Length;j++)
                {
                    float t=(float)j/(points.Length-1),arch=MathF.Sin(t*MathF.PI);
                    points[j]=a.Point.Lerp(b.Point,t)+outward*(distance*.16f*arch)-Vector3.Up*(distance*.23f*arch);
                    var q=shellProjection.Local(points[j]);var xy=new Vector2(q.X,q.Y);
                    if(j>0&&j<points.Length-1&&shellProjection.Sample(xy,out var support)&&support.Z>q.Z)
                        points[j]+=frame.Z*Math.Min((support.Z-q.Z)*radii.Z+radius*.8f,size*.30f);
                    points[j].Y=Math.Max(points[j].Y,ground+radius*2);widths[j]=radius*(.70f+.30f*MathF.Abs(2*t-1));
                }
                points[0]=a.Point-a.Normal*radius*.85f;points[^1]=b.Point-b.Normal*radius*.85f;
                if(ValidPath(points,radius))AddNetwork(host,a,b,points,widths,"tissue_bridge","root",false);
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
            int sectors=10,veils=0,coverLimit=Math.Min(target/2,44);
            for(int sector=0;sector<sectors&&total<coverLimit&&triangles<NetworkTriangleLimit;sector++)
            {
                if(Cancelled())return;
                float angle=angle0+sector*2.399963f;
                var normal=new Vector3(MathF.Cos(angle),sector>=8?.68f:R(.04f,.24f),MathF.Sin(angle)).Normalized();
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
                        float x=R(-.38f,.38f),y=R(.15f,.58f),span=R(.40f,.73f)*(1-attempt*.095f),length=R(.60f,1.07f)*(1-attempt*.10f);
                        // If a wide sheet cannot be seated on a concave or
                        // very small mass, retain a supported smaller flap.
                        if(attempt>=4){x=attempt==4?0:.13f;y=attempt==4?.28f:.16f;span=attempt==4?.33f:.26f;length=attempt==4?.42f:.32f;}
                        const int rows=7,cols=5,stride=cols+1;
                        var seats=new NetworkSeat[(rows+1)*stride];var positions=new Vector3[seats.Length];var thickness=new float[seats.Length];
                        bool valid=true;
                        for(int row=0;row<=rows&&valid;row++)for(int col=0;col<=cols;col++)
                        {
                            float t=(float)row/rows,u=(float)col/cols,wave=MathF.Sin(t*MathF.PI);
                            float width=span*(.74f+.25f*MathF.Sin(t*2.1f)+.11f*MathF.Sin(t*7+angle));
                            var q=new Vector2(x+(u-.5f)*width+.08f*MathF.Sin(t*3.5f+angle)*t,y-length*t+.14f*t*t*MathF.Cos(u*MathF.Tau));
                            if(!SeatAt(q,out var seat)||row==0&&seat.Tissue==8){valid=false;break;}
                            int index=row*stride+col;seats[index]=seat;
                            float sideFade=MathF.Sin(u*MathF.PI);
                            float peel=sideFade*(.045f*wave+.12f*t*t)*size;
                            // The top and side rails are buried. Between them
                            // the sheet bridges surface depressions and carries
                            // irregular tension folds and an exposed lower lip.
                            float lift=peel+sideFade*wave*size*.028f*MathF.Sin(u*18+t*6+angle);
                            float burial=size*.008f;
                            positions[index]=seat.Point+seat.Normal*(lift-burial);
                            thickness[index]=.21f+.65f*(1-sideFade)+.12f*MathF.Sin(u*9+t*8+angle);
                        }
                        if(valid)
                        {
                            // Refuse a sheet that jumps discontinuously to an
                            // unrelated protrusion or across the whole body.
                            for(int row=0;row<=rows&&valid;row++)for(int col=0;col<=cols;col++)
                            {
                                int index=row*stride+col;
                                if(col>0&&positions[index].DistanceTo(positions[index-1])>size*.58f||row>0&&positions[index].DistanceTo(positions[index-stride])>size*.58f){valid=false;break;}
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
                        feature["root_color"]=start.Color;feature["root_tissue"]=start.Tissue;feature["direction"]=start.Normal;
                        feature["surface_attachment"]=new D{["point"]=start.Point,["normal"]=start.Normal,["owner"]=start.Owner,["triangle"]=start.Triangle,["burial"]=radius*.88f};
                        feature["end_attachment"]=new D{["point"]=end.Point,["normal"]=end.Normal,["owner"]=end.Owner,["triangle"]=end.Triangle,["burial"]=radius*.85f};
                        var mesh=BuildSurfaceVeil(positions,seats,thickness,feature,materials,size);
                        if(mesh is null){feature["omitted"]=true;feature["omission_reason"]="Invalid surface veil";continue;}
                        var ids=mesh["indices"].AsInt32Array();var vertices=mesh["vertices"].AsVector3Array();
                        if(triangles+ids.Length/3>NetworkTriangleLimit){mesh.Dispose();feature["omitted"]=true;break;}
                        var box=new Aabb(vertices[0],Vector3.Zero);foreach(var p in vertices)box=box.Expand(p);
                        feature["bounds"]=box;feature["network_triangles"]=ids.Length/3;
                        output.Add(new D{["feature"]=feature,["mesh"]=mesh});triangles+=ids.Length/3;total++;veils++;
                        // A veil's exposed lower lip feeds short threads
                        // and longer drips that reach close to the ground.
                        for(int strand=0;strand<3&&total<coverLimit;strand++)
                        {
                            int col=1+strand*2;var anchor=seats[rows*stride+col];
                            var p=positions[rows*stride+col];
                            // Use a real surface root rather than a free-
                            // floating strand on the unsupported sheet tip.
                            float r=size*R(.005f,.012f),drop=Math.Min(p.Y-ground-r*2,size*R(.24f,.64f));
                            if(drop<size*.07f)continue;
                            var cord=new Vector3[9];var profile=new float[9];
                            cord[0]=anchor.Point-anchor.Normal*r*.88f;
                            for(int j=0;j<cord.Length;j++)
                            {
                                float t=j/8f;
                                if(j>0)
                                {
                                    var q=anchor.Point.Lerp(p,Math.Min(1,t*4))+Vector3.Down*drop*t+normal*(r*1.2f+size*.04f*t);
                                    q.Y=Math.Max(q.Y,ground+r*2);cord[j]=q;
                                }
                                profile[j]=Math.Max(size*.0027f,r*(1-.79f*t));
                            }
                            if(ValidPath(cord,r))AddNetwork(host,anchor,null,cord,profile,strand%2==0?"mucus_tether":"slime_cord","root",true);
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
                    var path=new Vector3[11];var profile=new float[path.Length];var a=default(NetworkSeat);var b=default(NetworkSeat);
                    float r=size*R(.010f,.026f);bool valid=true;
                    for(int j=0;j<path.Length;j++)
                    {
                        float t=j/10f;var q=new Vector2(x+.14f*MathF.Sin(t*4.2f+angle)*MathF.Sin(t*MathF.PI),y-length*t);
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
                    AddNetwork(host,a,b,path,profile,"tissue_bridge",sector%3==0&&N(Controls,"veins")>.15?"vein":"root",false);
                    break;
                }
            }
        }
        bool ValidPath(Vector3[] points,float radius)
        {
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
        D? AddNetwork(D host,NetworkSeat start,NetworkSeat? end,Vector3[] points,float[] widths,string kind,string tissue,bool flexible,D? motionParent=null,Vector3[]? otherRail=null,int otherSupport=-1)
        {
            if(total>=target||total>=NetworkLimit||triangles>=NetworkTriangleLimit)return null;
            // The normal growth feature schema remains the source of truth,
            // but the cheap, final-surface tube is constructed directly.
            var controls=new A();if(otherRail is not null)controls.Add(start.Point-start.Normal*widths[0]*.88f);
            for(int i=0;i<points.Length;i+=3)controls.Add(points[i]);
            if(controls[^1].AsVector3()!=points[^1])controls.Add(points[^1]);
            int id=Growth.Path(kind,host["id"].AsInt32(),controls,widths[0],tissue,flexible?"drag":"coupled",6);
            var feature=features[id].AsGodotDictionary();
            feature["surface_network"]=true;feature["module_root"]=true;feature["module_seated"]=true;
            feature["network_near_only"]=kind is "slime_cord" or "tissue_bridge" or "network_fork" or "mucus_tether";feature["network_bridge"]=end.HasValue;
            if(kind=="mucus_tether")feature["transparent_veil"]=true;
            if(motionParent is not null)feature["network_motion_owner"]=motionParent.TryGetValue("network_motion_owner",out var inherited)?inherited:motionParent["id"];
            if(otherRail is not null){feature["network_web"]=true;feature["network_supports"]=new A{host["id"],otherSupport};feature["transparent_veil"]=true;}
            feature["direction"]=start.Normal;feature["root_color"]=start.Color;feature["root_tissue"]=start.Tissue;
            feature["fringe_style"]=random.RandiRange(0,2);
            feature["flexibility"]=flexible?R(.28f,.68f):0.0;
            feature["surface_attachment"]=new D{["point"]=start.Point,["normal"]=start.Normal,["triangle"]=start.Triangle,["owner"]=start.Owner,["burial"]=widths[0]*.88f};
            if(end is NetworkSeat other)feature["end_attachment"]=new D{["point"]=other.Point,["normal"]=other.Normal,["triangle"]=other.Triangle,["owner"]=other.Owner,["burial"]=widths[^1]*.85f};
            using var curve=new D{["points"]=points,["radii"]=widths};
            var mesh=otherRail is null?Tube(curve,feature,materials):BuildNetworkWeb(points,otherRail,feature,materials,size);
            if(mesh is null){feature["omitted"]=true;feature["omission_reason"]="Unsuitable web rails";return null;}
            Integrity.orient(mesh);Integrity.recompute_normals(mesh);
            var v=mesh["vertices"].AsVector3Array();var n=mesh["normals"].AsVector3Array();var ids=mesh["indices"].AsInt32Array();
            if(!BlobLocalRefinement.ValidateClosed(v,ids,n)||triangles+ids.Length/3>NetworkTriangleLimit)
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
                    float t=mechanic[i*4+3];uv[i]=new Vector2(3,.88f-.30f*t);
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
    private D? BuildSurfaceVeil(Vector3[] positions,NetworkSeat[] seats,float[] thickness,D feature,bool materials,float size)
    {
        const int rows=7,cols=5,stride=cols+1,layerSize=(rows+1)*stride;
        var mesh=new MeshBuffer();
        for(int layer=0;layer<2;layer++)for(int row=0;row<=rows;row++)for(int col=0;col<=cols;col++)
        {
            int i=row*stride+col;var seat=seats[i];
            var normal=seat.Normal;
            float t=(float)row/rows;
            // Back/front remain distinct but the thin edge is almost
            // invisible. The opaque tissue beneath is never erased.
            var p=positions[i]+normal*(size*.0028f*(layer==0?1:-1));
            AppendVertex(mesh,p,normal*(layer==0?1:-1),feature,t,materials);
            mesh.Colors[^1]=materials?seat.Color.Lerp(TissueColor("membrane"),.52f):new Color(.36f,.32f,.26f);
            mesh.Uvs[^1]=new Vector2(5,Math.Clamp(thickness[i],.12f,1));
            mesh.Uvs2[^1]=new Vector2(5,0);
        }
        var edges=new Dictionary<long,(int A,int B,int Count)>();
        void Edge(int a,int b){long key=((long)Math.Min(a,b)<<32)|(uint)Math.Max(a,b);if(edges.TryGetValue(key,out var e))edges[key]=(e.A,e.B,e.Count+1);else edges[key]=(a,b,1);}
        void Tri(int a,int b,int c){mesh.Tri(a,b,c,a+layerSize,c+layerSize,b+layerSize);Edge(a,b);Edge(b,c);Edge(c,a);}
        int holes=0,variant=feature["id"].AsInt32()%3;
        for(int row=0;row<rows;row++)for(int col=0;col<cols;col++)
        {
            bool hole=(row==2&&col==1)||(row==4&&col==3)||(row==6&&col==1+variant);
            if(hole){holes++;continue;}
            int a=row*stride+col,b=a+1,c=a+stride,d=c+1;Tri(a,c,b);Tri(b,c,d);
        }
        foreach(var e in edges.Values)if(e.Count==1)mesh.Tri(e.B,e.A,e.A+layerSize,e.B,e.A+layerSize,e.B+layerSize);
        var data=mesh.Finish();Integrity.orient(data);Integrity.recompute_normals(data);
        if(!BlobLocalRefinement.ValidateClosed(data["vertices"].AsVector3Array(),data["indices"].AsInt32Array(),data["normals"].AsVector3Array())){data.Dispose();return null;}
        feature["veil_openings"]=holes;
        return data;
    }
    private D? BuildNetworkWeb(Vector3[] a,Vector3[] b,D feature,bool materials,float size)
    {
        const int rows=7,cols=5,stride=cols+1,layerSize=(rows+1)*stride;
        if(a.Length!=rows+1||b.Length!=rows+1)return null;
        var mesh=new MeshBuffer();var normals=new Vector3[rows+1];var reference=Vector3.Zero;
        for(int row=0;row<=rows;row++)
        {
            var width=b[row]-a[row];var tangent=(a[Math.Min(rows,row+1)]+b[Math.Min(rows,row+1)]-a[Math.Max(0,row-1)]-b[Math.Max(0,row-1)])*.5f;
            var normal=width.Cross(tangent).Normalized();
            if(width.Length()<size*.035f||width.Length()>size*.72f||normal.LengthSquared()<.5f)return null;
            if(row==0)reference=normal;
            if(normal.Dot(reference)<.27f)return null;
            normals[row]=normal;
        }
        for(int layer=0;layer<2;layer++)for(int row=0;row<=rows;row++)for(int col=0;col<=cols;col++)
        {
            float t=(float)row/rows,u=(float)col/cols,span=4*u*(1-u);
            var p=a[row].Lerp(b[row],u)+normals[row]*(size*.0032f*(layer==0?1:-1));
            p+=normals[row]*(size*.024f*span*MathF.Sin(MathF.PI*t)*(1+.24f*MathF.Sin(t*9+u*6)));
            AppendVertex(mesh,p,normals[row]*(layer==0?1:-1),feature,t,materials);
            mesh.Uvs[^1]=new Vector2(5,.92f);
        }
        var edges=new Dictionary<long,(int A,int B,int Count)>();
        void Edge(int x,int y){long key=((long)Math.Min(x,y)<<32)|(uint)Math.Max(x,y);if(edges.TryGetValue(key,out var e))edges[key]=(e.A,e.B,e.Count+1);else edges[key]=(x,y,1);}
        void Face(int x,int y,int z){mesh.Tri(x,y,z,x+layerSize,z+layerSize,y+layerSize);Edge(x,y);Edge(y,z);Edge(z,x);}
        int holes=0;int variant=feature["id"].AsInt32()%3;
        for(int row=0;row<rows;row++)for(int col=0;col<cols;col++)
        {
            bool hole=(row==3&&col==2)||(variant==0&&row==4&&col==2)||(row==rows-1&&col==2);
            if(hole){holes++;continue;}
            int x=row*stride+col,y=x+1,z=x+stride,q=z+1;Face(x,z,y);Face(y,z,q);
        }
        foreach(var edge in edges.Values)if(edge.Count==1)mesh.Tri(edge.B,edge.A,edge.A+layerSize,edge.B,edge.A+layerSize,edge.B+layerSize);
        feature["network_web_openings"]=holes;
        return mesh.Finish();
    }
}

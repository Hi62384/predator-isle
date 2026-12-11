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
    internal const int NetworkLimit=48,NetworkTriangleLimit=7600;
    private readonly record struct NetworkSeat(Vector3 Point,Vector3 Normal,Color Color,int Tissue,int Triangle,int Owner);
    private void BuildSurfaceNetworks(D body,A output,bool materials)
    {
        if(B(dna,"soft_roller")||B(dna,"explicit_roll")||S(dna,"profile")=="smooth_mimic"||
            N(Controls,"fibers")<.15||N(Controls,"detail")<.15||N(Controls,"combinations")<.15)return;
        float size=(float)Size;int quality=dna["quality"].AsInt32();
        int target=Math.Clamp((int)Math.Round((quality==0?27:40)*Math.Min(1,N(Controls,"fibers"))*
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
        foreach(var candidate in hosts)
        {
            if(Cancelled()||total>=target||triangles>=NetworkTriangleLimit||groups>=8)break;
            var host=candidate.Feature;int owner=host["id"].AsInt32();var center=V(host,"center");var radii=V(host,"radii");
            if(usedHosts.Any(p=>p.DistanceSquaredTo(center)<size*size*.075f))continue;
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
                if(allRoots.Any(p=>p.DistanceSquaredTo(site.Point)<size*size*.0034f))continue;
                allRoots.Add(site.Point);roots.Add(site);
            }
            if(roots.Count<2)continue;
            usedHosts.Add(center);groups++;
            var sideways=Vector3.Up.Cross(frame.Z).Normalized();if(sideways.LengthSquared()<.1f)sideways=frame.X;
            for(int i=0;i<roots.Count&&total<target&&triangles<NetworkTriangleLimit;i++)
            {
                if(Cancelled())return;var root=roots[i];
                bool drape=i%4==0;float radius=size*(drape?R(.024f,.042f):R(.009f,.023f));
                float height=root.Point.Y-ground-radius*2.8f;
                if(height<size*.10f)continue;
                float drop=Math.Min(height,R(size*.30f,size*.94f));
                if(drape)drop=Math.Min(height,drop*1.16f);
                float lean=R(-.22f,.22f)*drop,phase=R(0,MathF.Tau);
                int rows=drape?13:10;
                var points=new Vector3[rows+1];var widths=new float[rows+1];
                Vector3 outward=(root.Normal+frame.Z*.55f).Normalized();
                for(int j=0;j<=rows;j++)
                {
                    float t=(float)j/rows;
                    float r=radius*(.96f+.23f*MathF.Sin(t*MathF.PI))*(1-.77f*MathF.Pow(t,1.35f));
                    if(j==0){points[j]=root.Point-root.Normal*radius*.88f;widths[j]=radius;continue;}
                    // Some portions hug the actual shell and the lower
                    // portions peel away into gravity-draped cords.
                    var p=root.Point+Vector3.Down*(drop*t)+sideways*(lean*t+.10f*drop*MathF.Sin(t*4.8f+phase)*MathF.Sin(t*MathF.PI))+
                        outward*(radius*1.25f+drop*(.12f*t+.16f*MathF.Sin(t*MathF.PI)));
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
                string kind=drape?"network_drape":"slime_cord";
                string tissue=drape&&i%8==0?"membrane":"root";
                AddNetwork(host,root,null,points,widths,kind,tissue,true);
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
        void AddNetwork(D host,NetworkSeat start,NetworkSeat? end,Vector3[] points,float[] widths,string kind,string tissue,bool flexible)
        {
            if(total>=NetworkLimit||triangles>=NetworkTriangleLimit)return;
            // The normal growth feature schema remains the source of truth,
            // but the cheap, final-surface tube is constructed directly.
            var controls=new A();for(int i=0;i<points.Length;i+=3)controls.Add(points[i]);
            if(controls[^1].AsVector3()!=points[^1])controls.Add(points[^1]);
            int id=Growth.Path(kind,host["id"].AsInt32(),controls,widths[0],tissue,flexible?"drag":"coupled",6);
            var feature=features[id].AsGodotDictionary();
            feature["surface_network"]=true;feature["module_root"]=true;feature["module_seated"]=true;
            feature["network_near_only"]=kind!="network_drape";feature["network_bridge"]=end.HasValue;
            feature["direction"]=start.Normal;feature["root_color"]=start.Color;feature["root_tissue"]=start.Tissue;
            feature["fringe_style"]=random.RandiRange(0,2);
            feature["flexibility"]=flexible?R(.28f,.68f):0.0;
            feature["surface_attachment"]=new D{["point"]=start.Point,["normal"]=start.Normal,["triangle"]=start.Triangle,["owner"]=start.Owner,["burial"]=widths[0]*.88f};
            if(end is NetworkSeat other)feature["end_attachment"]=new D{["point"]=other.Point,["normal"]=other.Normal,["triangle"]=other.Triangle,["owner"]=other.Owner,["burial"]=widths[^1]*.85f};
            using var curve=new D{["points"]=points,["radii"]=widths};
            var mesh=Tube(curve,feature,materials);Integrity.orient(mesh);
            var v=mesh["vertices"].AsVector3Array();var n=mesh["normals"].AsVector3Array();var ids=mesh["indices"].AsInt32Array();
            if(!BlobLocalRefinement.ValidateClosed(v,ids,n)||triangles+ids.Length/3>NetworkTriangleLimit)
            {feature["omitted"]=true;feature["omission_reason"]="Invalid or over-budget surface network";mesh.Dispose();return;}
            // Smooth normals at the buried transition, and match material
            // at both ends of the connecting tendons.
            Integrity.recompute_normals(mesh);n=mesh["normals"].AsVector3Array();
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
            mesh["normals"]=n;mesh["colors"]=colors;mesh["uvs2"]=uv2;
            var bounds=new Aabb(v[0],Vector3.Zero);foreach(var p in v)bounds=bounds.Expand(p);
            feature["bounds"]=bounds;feature["network_triangles"]=ids.Length/3;
            output.Add(new D{["feature"]=feature,["mesh"]=mesh});total++;triangles+=ids.Length/3;
        }
    }
}

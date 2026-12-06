using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

public partial class CaveNetwork
{
    /// <summary>Builds an accessible drainage network first. Rock properties
    /// steer the channels and their section; they never remove the continuous
    /// floor or the body clearance of the primary network. Every branch grows
    /// from an admitted route, so an entrance cannot end in an isolated void.</summary>
    private sealed class RegionGrowth
    {
        private readonly CaveNetwork g;
        private readonly Vector2I cell;
        private readonly Vector2 origin;
        private readonly A nodes,edges,entrances;
        private readonly Dictionary<Vector2,double> heights=new();
        private readonly Dictionary<string,int> rejected=new(StringComparer.Ordinal);
        private readonly List<D> trunk=new();
        private readonly List<(D Node,Vector2 Heading)> tips=new();
        private readonly List<CaveSupportClearance.AdmittedRoute> admittedSupports=new();
        private CaveSupportClearance.AdmittedRoute? pendingSupport;
        private double walkingLength;
        internal string Failure {get;private set;}="no_dry_walk_in_entrance";
        internal double Deepest {get;private set;}=double.PositiveInfinity;
        internal double TargetFloor {get;private set;}
        internal int Rejections {get;private set;}
        internal A Shafts {get;}=new();
        internal A Volumes {get;}=new();
        internal A Remnants {get;}=new();
        internal A SurfaceOpenings {get;}=new();
        internal int Components=>nodes.Count>0?1:0;
        internal int MaterialSamples {get;private set;}
        internal bool BudgetReached {get;private set;}
        internal string ReturnAnchor {get;private set;}="";
        internal int Loops {get;private set;}
        internal RegionGrowth(CaveNetwork graph,Vector2I region,Vector2 center,A n,A e,A entry)
        {g=graph;cell=region;origin=(Vector2)region*(float)graph.REGION_METRES;nodes=n;edges=e;entrances=entry;}
        private double R(int salt)=>g.random(cell,0x4b2100+salt);
        private double H(Vector2 p)
        {
            if(heights.TryGetValue(p,out double value))return value;
            value=g.Height(p.X,p.Y);if(heights.Count<32768)heights[p]=value;return value;
        }
        private double Low(double surface)=>CaveDepthLimit.LowerFloor(surface,g.max_depth,
            6+Number(g._active_context,"planning_depth_reserve"));
        private bool Inside(Vector2 p,float margin=52)=>p.X>=origin.X+margin&&p.Y>=origin.Y+margin&&
            p.X<=origin.X+(float)g.REGION_METRES-margin&&p.Y<=origin.Y+(float)g.REGION_METRES-margin;
        private static Vector2 Turn(Vector2 heading,double angle)=>new(
            (float)(heading.X*Math.Cos(angle)-heading.Y*Math.Sin(angle)),
            (float)(heading.X*Math.Sin(angle)+heading.Y*Math.Cos(angle)));
        private void Reject(string reason){Rejections++;rejected[reason]=rejected.GetValueOrDefault(reason)+1;}
        private D Node(Vector3 point,int ordinal,bool chamber=false)
        {
            double surface=H(Xz(point));
            double width=g.half_width,room=g.headroom;
            chamber=chamber||R(28000+ordinal)<.24;
            return new D{["id"]=FormattableString.Invariant($"{cell.X}:{cell.Y}:channel:{ordinal}"),
                ["point"]=point,["level"]=Math.Max(0,(int)Math.Floor(Math.Max(0,surface-point.Y)/100)),
                ["half_width"]=width,["headroom"]=room,["chamber_radius"]=chamber?width*2.5:width,
                ["chamber_height"]=chamber?room*1.6:room,["local_depth_m"]=surface-point.Y,
                ["geological_anchor"]=true,["walking_anchor"]=true,["mandatory"]=true,
                ["geological_component"]=0,["traversal_foundation"]=true,["planned_chamber"]=chamber,
                ["junction_flat_radius"]=chamber?g.half_width*6+8:12};
        }
        private bool Access(D edge)
        {
            if(g.access_admission.Target is CaveInsectEntryGuard guard&&g.access_admission.Method==nameof(CaveInsectEntryGuard.clear_access))return guard.clear_access(edge);
            return !Valid(g.access_admission)||g.access_admission.Call(edge).AsBool();
        }
        private D Solve(D from,D to,Vector2 heading,Vector2 endHeading,int salt,bool entry=false,bool branch=false)
        {
            var a=from["point"].AsVector3();var b=to["point"].AsVector3();var p=Xz(a);var q=Xz(b);
            float distance=p.DistanceTo(q);if(distance<24)return new();
            var controls=new[]{p,p+heading*distance*.29f,q-endHeading*distance*.29f,q};
            var path=g.curve(controls);if(path.Length<2||path.Any(v=>!Inside(v,24)))return new();
            double total=0;var stations=new double[path.Length];
            for(int i=1;i<path.Length;i++){total+=path[i].DistanceTo(path[i-1]);stations[i]=total;}
            // The full excavation envelope is admitted before any geological
            // expansion. The smaller protected body never substitutes for it.
            double admissionWidth=g.half_width*(branch?1.65:2.05)+3;
            double admissionRoom=g.headroom*(branch?1.45:1.85)+3;
            float[] cover=Array.Empty<float>();
            if(entry)
            {
                cover=new float[path.Length];
                for(int i=0;i<cover.Length;i++)cover[i]=(float)Smooth(0,.85,stations[i]/total);
            }
            using var solver=new RouteSolver();
            var solved=solver.solve(path,g.height,admissionWidth,admissionRoom,g.minimum_roof,
                CaveDepthLimit.Reserve(g.max_depth,Number(g._active_context,"planning_depth_reserve")),
                g.maximum_grade*.82,a.Y,b.Y,cover,entry?0:Math.Min(Number(from,"junction_flat_radius",12),total*.22),
                Math.Min(Number(to,"junction_flat_radius",12),total*.22));
            if(!solved["valid"].AsBool()){Reject("slope_roof_"+solved["reason"].AsString());return new();}
            var points=solved["points"].AsVector3Array();
            var edge=new D{["from"]=from["id"],["to"]=to["id"],["points"]=points,
                ["half_width"]=g.half_width,["headroom"]=g.headroom,["entrance"]=entry,
                ["geological_path"]=true,["hybrid_path"]=true,["traversal"]="walkable",
                ["maximum_grade"]=solved["maximum_grade"],["minimum_measured_roof_m"]=solved["minimum_measured_roof_m"],
                ["maximum_measured_depth_m"]=solved["maximum_measured_depth_m"],
                ["admission_half_width"]=admissionWidth,["admission_headroom"]=admissionRoom,
                ["profile_phase"]=R(salt)*Math.Tau,["procedural_profile"]=true,
                ["retain_cross_section_style"]=true,["cross_section_style"]=8+(int)(R(7000+salt)*6),
                ["primary_route"]=!branch,["horizontal_length_m"]=total};
            var support=CaveSupportClearance.Admit(points,(float)g.half_width,(float)g.headroom,g.maximum_grade,PredatorIsle.Player.PlayerTraversalProfile.GeneratedStep,g.ExhaustiveSupportAdmission);
            if(support is null)
            {Reject("self_support_overlap");return new();}
            // Shared junctions have level landings. All other crossings need
            // enough rock between their complete excavation envelopes.
            foreach(var retained in admittedSupports)
                if(!CaveSupportClearance.CompatibleAdmittedJoin(support,retained))
                {Reject("route_envelope_overlap_hybrid_support_envelope");return new();}
            if(entry&&!Access(edge)){Reject("surface_biome_access");return new();}
            pendingSupport=support;
            return edge;
        }
        private void Append(D node,D edge,Vector2 heading,bool primary)
        {
            nodes.Add(node);edges.Add(edge);
            admittedSupports.Add(pendingSupport??throw new InvalidOperationException("Unadmitted cave route"));pendingSupport=null;
            var point=node["point"].AsVector3();Deepest=Math.Min(Deepest,point.Y);
            walkingLength+=Number(edge,"horizontal_length_m");
            if(primary){trunk.Add(node);tips.Add((node,heading));}
        }
        private IEnumerable<string> Entrance()
        {
            var candidates=new List<(Vector2 Point,Vector2 Direction,double Score)>();
            for(int index=0;index<24;index++)
            {
                yield return "local-entrance-candidates";
                var p=origin+new Vector2((float)(.16+.68*R(index*11)),(float)(.16+.68*R(index*11+1)))*(float)g.REGION_METRES;
                double h=H(p),water=g.Water(p.X,p.Y);
                if(!double.IsFinite(h)||!double.IsFinite(water)||h<=Math.Max(water,g.OceanLevel)+5)continue;
                var gradient=new Vector2((float)(H(p+Vector2.Right*16)-H(p-Vector2.Right*16)),
                    (float)(H(p+Vector2.Down*16)-H(p-Vector2.Down*16)))/32;
                var direction=gradient.LengthSquared()>.002f?gradient.Normalized():
                    new Vector2((float)Math.Cos(R(index+301)*Math.Tau),(float)Math.Sin(R(index+301)*Math.Tau));
                // Hillside openings establish overhead cover promptly. Flat
                // landscapes still get a gentle descending walk-in approach.
                candidates.Add((p,direction,Math.Clamp(gradient.Length(),0,.55)*3+R(index+501)*.18));
            }
            foreach(var candidate in candidates.OrderByDescending(v=>v.Score))
            {
                foreach(double turn in new[]{0d,.38,-.38,.8,-.8,1.5,-1.5,Math.PI})
                {
                    yield return "local-walk-in-route";
                    var direction=Turn(candidate.Direction,turn);
                    float span=(float)(260+R(810+entrances.Count)*80);
                    var p=candidate.Point;var q=p+direction*span;
                    if(!Inside(q,90))continue;
                    double h=H(p),endHeight=H(q),lip=h;
                    var lateral=direction.Orthogonal();
                    foreach(float fraction in new[]{-1f,-.5f,.5f,1f})
                        lip=Math.Min(lip,H(p+lateral*(float)(g.half_width*2.05+5)*fraction));
                    lip-=.05;
                    // The centre of a curved hillside can be centimetres above
                    // the cross-slope minimum even when heading uphill. Admit
                    // the actual lip, with a tighter bound than the real step.
                    if(h-lip>PredatorIsle.Player.PlayerTraversalProfile.MaximumStep)continue;
                    double floor=Math.Min(lip-34,endHeight-g.minimum_roof-g.headroom*1.85-8);
                    if(!double.IsFinite(floor)||floor<Low(endHeight)||lip-floor>span*g.maximum_grade*.65)continue;
                    var mouth=Node(new Vector3(p.X,(float)lip,p.Y),0);
                    mouth["id"]=FormattableString.Invariant($"{cell.X}:{cell.Y}:entrance:0");mouth["level"]=-1;
                    mouth.Remove("chamber_radius");mouth.Remove("chamber_height");mouth.Remove("planned_chamber");
                    mouth["surface_height"]=h;mouth["inward_direction"]=direction;
                    var landing=Node(new Vector3(q.X,(float)floor,q.Y),1);
                    var edge=Solve(mouth,landing,direction,Turn(direction,(R(897)-.5)*.26),912,true);
                    if(edge.Count==0)continue;
                    nodes.Add(mouth);entrances.Add(mouth["id"]);ReturnAnchor=mouth["id"].AsString();
                    Append(landing,edge,direction,true);yield break;
                }
            }
        }
        private IEnumerable<string> Channels()
        {
            var first=trunk[0]["point"].AsVector3();
            double available=first.Y-Low(H(Xz(first)));
            double depthDraw=R(1900),fraction=depthDraw<.23?.96:depthDraw<.6?.35+.4*R(1901):.12+.23*R(1902);
            TargetFloor=Math.Max(Low(H(Xz(first))),first.Y-Math.Max(80,available*fraction));
            int desired=Math.Clamp((int)Math.Ceiling((first.Y-TargetFloor)/18)+5,10,82);
            Vector2 heading=tips[0].Heading;
            var exhausted=new HashSet<string>(StringComparer.Ordinal);int active=0;
            for(int ordinal=0;ordinal<desired+12&&trunk.Count<=desired;ordinal++)
            {
                yield return "connected-primary-channels";
                var parent=trunk[active];var current=parent["point"].AsVector3();
                var rock=CaveGeology.At(current,g.seed_id);MaterialSamples++;
                var grain=Xz(rock.Grain);if(grain.LengthSquared()<.01f)grain=heading;else grain=grain.Normalized();
                if(grain.Dot(heading)<0)grain=-grain;
                var centre=origin+Vector2.One*(float)g.REGION_METRES*.5f;
                var inward=(centre-Xz(current)).Normalized();
                double wallDistance=Math.Min(Math.Min(current.X-origin.X,origin.X+g.REGION_METRES-current.X),
                    Math.Min(current.Z-origin.Y,origin.Y+g.REGION_METRES-current.Z));
                var preferred=(heading*.62f+grain*.23f+inward*(float)(wallDistance<450?1.6:.08)).Normalized();
                var gradient=new Vector2((float)(H(Xz(current)+Vector2.Right*16)-H(Xz(current)-Vector2.Right*16)),
                    (float)(H(Xz(current)+Vector2.Down*16)-H(Xz(current)-Vector2.Down*16)));
                var uphill=gradient.LengthSquared()>.002f?gradient.Normalized():inward;
                bool found=false;
                for(int attempt=0;attempt<28&&!found;attempt++)
                {
                    CaveJobCancellation.Checkpoint();
                    double angle=(R(2100+ordinal*97+attempt*3)-.5)*1.18;
                    if(attempt>5)angle+=(attempt%2==0?1:-1)*(attempt-5)*.12;
                    if(attempt>=18)angle=(attempt-18-4.5)*.29;
                    var direction=Turn(attempt>=18?uphill:attempt>=12?inward:preferred,angle).Normalized();
                    float span=(float)(150+100*R(2101+ordinal*97+attempt*3)+Math.Clamp((first.Y-TargetFloor)/1500,0,1)*220);
                    if(attempt>=18)span*=.58f;
                    var q=Xz(current)+direction*span;
                    if(!Inside(q,80))
                    {
                        if(attempt<12)continue;
                        span*=.65f;q=Xz(current)+direction*span;if(!Inside(q,80))continue;
                    }
                    double h=H(q);if(!double.IsFinite(h))continue;
                    double drop=span*g.maximum_grade*(.32+.13*rock.Discharge);
                    if(current.Y<TargetFloor+14)drop=(R(4100+ordinal)-.5)*12;
                    double floor=Math.Max(Low(h)+4,Math.Max(TargetFloor,current.Y-drop));
                    floor=Math.Min(floor,h-g.minimum_roof-g.headroom*1.85-9);
                    if(floor<Low(h)||Math.Abs(floor-current.Y)>span*g.maximum_grade*.6)continue;
                    var node=Node(new Vector3(q.X,(float)floor,q.Y),nodes.Count);
                    var edge=Solve(parent,node,attempt>=12?direction:heading,direction,5100+ordinal*97+attempt);
                    if(edge.Count==0)continue;
                    Append(node,edge,direction,true);heading=direction;active=trunk.Count-1;found=true;
                }
                if(!found)
                {
                    // A pinched fracture ends locally. Continue from another
                    // admitted junction instead of abandoning the entrance's
                    // entire connected system or carving through its roof.
                    Reject("primary_channel_exhausted");exhausted.Add(parent["id"].AsString());
                    active=trunk.FindLastIndex(n=>!exhausted.Contains(n["id"].AsString()));
                    if(active<0)break;
                    heading=tips[active].Heading;
                }
            }
        }
        private IEnumerable<string> Branches()
        {
            int count=g.BranchDensity<=0?0:Math.Min(34,Math.Max(3,(int)(trunk.Count*g.BranchDensity*.5)));
            for(int ordinal=0;ordinal<count&&nodes.Count<116;ordinal++)
            {
                yield return "connected-secondary-channels";
                int index=1+(int)(R(13000+ordinal)*Math.Max(1,trunk.Count-2));
                index=Math.Min(index,trunk.Count-1);
                var parent=trunk[index];var point=parent["point"].AsVector3();
                var forward=tips[index].Heading;
                for(int attempt=0;attempt<8;attempt++)
                {
                    var direction=Turn(forward,(R(14000+ordinal*43+attempt)>.5?1:-1)*(1.1+.8*R(15000+ordinal)));
                    float span=(float)(100+140*R(16000+ordinal*17+attempt));
                    var q=Xz(point)+direction*span;if(!Inside(q,70))continue;
                    double h=H(q),floor=point.Y+(R(17000+ordinal)-.5)*span*g.maximum_grade*.5;
                    double minimum=Low(h)+4,maximum=h-g.minimum_roof-g.headroom*1.85-9;
                    if(!double.IsFinite(h)||minimum>maximum)continue;
                    floor=Math.Clamp(floor,minimum,maximum);
                    if(Math.Abs(floor-point.Y)>span*g.maximum_grade*.55)continue;
                    var node=Node(new Vector3(q.X,(float)floor,q.Y),nodes.Count);
                    var edge=Solve(parent,node,direction,Turn(direction,(R(18000+ordinal)-.5)*.7),19000+ordinal,false,true);
                    if(edge.Count==0)continue;
                    Append(node,edge,direction,false);
                    // Alternate routes reconnect where a genuinely admissible
                    // winding descent exists. The same solver guards both ways.
                    foreach(var target in trunk.Where(n=>n!=parent&&Math.Abs(n["point"].AsVector3().Y-floor)<35)
                        .OrderBy(n=>n["point"].AsVector3().DistanceSquaredTo(node["point"].AsVector3())).Take(5))
                    {
                        var delta=Xz(target["point"].AsVector3()-node["point"].AsVector3());
                        if(delta.Length()<70||delta.Length()>360)continue;
                        var join=Solve(node,target,direction,delta.Normalized(),21000+ordinal,false,true);
                        if(join.Count==0)continue;
                        join["loop"]=true;edges.Add(join);
                        admittedSupports.Add(pendingSupport??throw new InvalidOperationException("Unadmitted cave loop"));pendingSupport=null;
                        walkingLength+=Number(join,"horizontal_length_m");Loops++;break;
                    }
                    break;
                }
            }
        }
        private IEnumerable<string> Geology()
        {
            // Expansion stays above its route's continuous natural rock bed.
            // An arbitrary spherical void below that floor is never the host
            // cave. This removes the old giant-chasm-plus-floating-strip case.
            for(int index=1;index<trunk.Count;index++)
            {
                yield return "bounded-geological-shaping";
                var node=trunk[index];var floor=node["point"].AsVector3();
                if(!Get(node,"planned_chamber",false).AsBool())continue;
                var rock=CaveGeology.At(floor,g.seed_id);MaterialSamples++;
                double radius=g.half_width*(2.8+3.5*rock.Dissolution);
                double room=g.headroom*(1.5+2.0*rock.Expansion);
                double h=H(Xz(floor));
                if(h-floor.Y<g.minimum_roof+room+6)continue;
                var enlarged=node.Duplicate();enlarged["chamber_radius"]=radius;enlarged["chamber_height"]=room;
                using var profiles=new CaveChamberProfiles();
                var region=new D{["nodes"]=nodes,["edges"]=edges};
                // Existing native admission tests every other connected floor;
                // the parent itself is permitted at exactly the same height.
                if(!profiles.compatible(floor,radius,room,region,new A()))continue;
                node["chamber_radius"]=radius;node["chamber_height"]=room;
                node["biome_excavation"]=true;node["geological_seed"]=R(26000+index);
                node["geological_bearing"]=Math.Atan2(rock.Grain.Z,rock.Grain.X);
                node["geological_aspect"]=.4+.5*rock.Anisotropy;
                node["cross_section_style"]=8+(int)(R(27000+index)*6);
            }
            // Occasional side collapses open off a level chamber shoulder.
            // Their entire vertical volume stays outside every protected
            // walking route, so the principal return path remains intact.
            for(int index=1;index<trunk.Count&&Shafts.Count<2;index++)
            {
                var node=trunk[index];if(!Get(node,"biome_excavation",false).AsBool()||R(31000+index)>.16)continue;
                yield return "optional-side-collapse";
                var floor=node["point"].AsVector3();float chamber=(float)Number(node,"chamber_radius");
                float radius=(float)(2.2+1.4*R(32000+index)),depth=(float)(16+28*R(33000+index));
                for(int attempt=0;attempt<6;attempt++)
                {
                    double bearing=Number(node,"geological_bearing")+(R(34000+index*7+attempt)-.5)*Math.Tau;
                    var direction=new Vector3((float)Math.Cos(bearing),0,(float)Math.Sin(bearing));
                    var center=floor+direction*(chamber*.82f);
                    if(!Inside(Xz(center),24)||center.Y-depth-radius<Low(H(Xz(center)))+2||
                        !ClearOptionalVertical(center,center.Y-depth-radius,center.Y+radius*2,radius))continue;
                    var rim=center-direction*(radius+1);bool clear=true;
                    using var profiles=new CaveChamberProfiles();
                    var region=new D{["nodes"]=nodes,["edges"]=edges};
                    for(int station=0;station<=6;station++)
                        if(!profiles.compatible(floor.Lerp(rim,station/6f),2.4,g.headroom,region,new A())){clear=false;break;}
                    if(!clear)continue;
                    Volumes.Add(new D{["parent"]=node["id"],["a"]=floor,["b"]=rim,["radius"]=2.4,
                        ["height"]=g.headroom,["kind"]=0,["optional"]=true});
                    Shafts.Add(new D{["parent"]=node["id"],["start"]=center+Vector3.Up*radius,
                        ["end"]=center-Vector3.Up*depth,["radius"]=radius,["optional"]=true,
                        ["role"]="side_collapse"});
                    break;
                }
            }
        }
        private IEnumerable<string> BoundaryPorts()
        {
            int sideIndex=0;
            foreach(var outward in new[]{Vector2I.Left,Vector2I.Right,Vector2I.Up,Vector2I.Down})
            {
                int side=sideIndex++;
                var other=cell+outward;var first=cell;var second=other;
                if(first.X>second.X||first.X==second.X&&first.Y>second.Y)(first,second)=(second,first);
                double PairRandom(int salt)=>g.random(first,920000+second.X*2741L+second.Y*1297L+salt);
                if(PairRandom(0)>.72)continue;
                yield return "connected-boundary-port";
                bool xBoundary=first.X!=second.X;
                double boundary=(xBoundary?second.X:second.Y)*g.REGION_METRES;
                double along=(xBoundary?first.Y:first.X)*g.REGION_METRES+(.25+.5*PairRandom(1))*g.REGION_METRES;
                var seam=xBoundary?new Vector2((float)boundary,(float)along):new Vector2((float)along,(float)boundary);
                var direction=(Vector2)outward;var point=seam-direction*32;
                double ground=Math.Min(H(seam),Math.Min(H(seam+direction*32),H(seam-direction*32)));
                double floor=Math.Max(CaveDepthLimit.LowerFloor(ground,g.max_depth,8),ground-96-64*PairRandom(2));
                if(!double.IsFinite(floor)||floor+g.minimum_roof+g.headroom*1.45+3>H(point))
                {Reject("boundary_port_roof_or_depth");continue;}
                string pair=FormattableString.Invariant($"{first.X}:{first.Y}>{second.X}:{second.Y}");
                var target=Node(new Vector3(point.X,(float)floor,point.Y),nodes.Count);
                target["planned_chamber"]=false;target["chamber_radius"]=g.half_width;target["chamber_height"]=g.headroom;
                target["junction_flat_radius"]=12;target["boundary_pair"]=pair;target["boundary_other"]=other;
                var sources=nodes.Select(v=>v.AsGodotDictionary()).Where(n=>Get(n,"level",-1).AsInt32()>=0&&!n.ContainsKey("boundary_pair"))
                    .Where(n=>{var p=n["point"].AsVector3();double run=Xz(p).DistanceTo(point);return run>80&&Math.Abs(p.Y-floor)<run*g.maximum_grade*.6;})
                    .OrderBy(n=>Xz(n["point"].AsVector3()).DistanceTo(point)+Math.Abs(n["point"].AsVector3().Y-floor)*3).Take(12).ToArray();
                bool admitted=false;
                foreach(var source in sources)
                {
                    var direct=(point-Xz(source["point"].AsVector3())).Normalized();var incoming=direct;
                    foreach(var raw in edges)
                    {
                        var e=raw.AsGodotDictionary();if(e["to"].AsString()!=source["id"].AsString())continue;
                        var p=e["points"].AsVector3Array();incoming=Xz(p[^1]-p[^2]).Normalized();break;
                    }
                    foreach(var heading in new[]{incoming,direct,Turn(direct,.7),Turn(direct,-.7)})
                    {
                        CaveJobCancellation.Checkpoint();
                        var edge=Solve(source,target,heading,direction,99000+side*71,false,true);
                        if(edge.Count==0)continue;
                        edge["boundary_pair"]=pair;edge["primary_route"]=true;
                        Append(target,edge,direction,false);admitted=true;break;
                    }
                    if(admitted)break;
                }
                if(!admitted)Reject("boundary_port_no_graded_connection");
            }
        }
        private bool ClearOptionalVertical(Vector3 point,double low,double high,float radius)
        {
            foreach(var raw in edges)
            {
                var edge=raw.AsGodotDictionary();var points=edge["points"].AsVector3Array();
                double clearance=radius+Number(edge,"half_width")+4;
                for(int i=1;i<points.Length;i++)
                {
                    var a=points[i-1];var b=points[i];var direction=Xz(b-a);
                    float t=Math.Clamp(Xz(point-a).Dot(direction)/Math.Max(direction.LengthSquared(),.00001f),0,1);
                    var nearest=a.Lerp(b,t);if(Xz(nearest-point).Length()>=clearance)continue;
                    if(high>=nearest.Y-CaveField.SupportThickness-1&&low<=nearest.Y+Number(edge,"headroom")+2)return false;
                }
            }
            return true;
        }
        internal IEnumerable<string> BuildSteps()
        {
            var timer=Stopwatch.StartNew();g.LastGenerationProfile=new D();
            foreach(string stage in Entrance())yield return stage;
            g.LastGenerationProfile["entrances_ms"]=timer.Elapsed.TotalMilliseconds;
            if(entrances.Count==0)
            {
                var failedEntrance=new D();foreach(var pair in rejected)failedEntrance[pair.Key]=pair.Value;
                g.LastGenerationProfile["rejected_traversal_reasons"]=failedEntrance;yield break;
            }
            timer.Restart();foreach(string stage in Channels())yield return stage;
            g.LastGenerationProfile["primary_plan_ms"]=timer.Elapsed.TotalMilliseconds;
            var primaryRejected=new D();foreach(var pair in rejected)primaryRejected[pair.Key]=pair.Value;
            g.LastGenerationProfile["rejected_traversal_reasons"]=primaryRejected;
            g.LastGenerationProfile["primary_links"]=trunk.Count;
            g.LastGenerationProfile["walkable_length_m"]=walkingLength;
            if(trunk.Count<4||walkingLength<600){Failure="entrance_has_no_meaningful_connected_network";yield break;}
            timer.Restart();foreach(string stage in Branches())yield return stage;
            g.LastGenerationProfile["branch_plan_ms"]=timer.Elapsed.TotalMilliseconds;
            timer.Restart();foreach(string stage in BoundaryPorts())yield return stage;
            g.LastGenerationProfile["boundary_port_plan_ms"]=timer.Elapsed.TotalMilliseconds;
            g.LastGenerationProfile["boundary_ports"]=nodes.Count(n=>n.AsGodotDictionary().ContainsKey("boundary_pair"));
            timer.Restart();foreach(string stage in Geology())yield return stage;
            g.LastGenerationProfile["geological_shaping_ms"]=timer.Elapsed.TotalMilliseconds;
            g.LastGenerationProfile["formation_ms"]=0d;
            g.LastGenerationProfile["navigation_field_ms"]=0d;
            g.LastGenerationProfile["landmarks_ms"]=0d;
            g.LastGenerationProfile["paths_ms"]=0d;
            g.LastGenerationProfile["volumes"]=Volumes.Count;g.LastGenerationProfile["remnants"]=Remnants.Count;
            g.LastGenerationProfile["optional_side_collapses"]=Shafts.Count;
            g.LastGenerationProfile["landmarks"]=nodes.Count;g.LastGenerationProfile["paths"]=edges.Count;
            g.LastGenerationProfile["geological_chambers"]=nodes.Count(n=>Get(n.AsGodotDictionary(),"biome_excavation",false).AsBool());
            g.LastGenerationProfile["walkable_length_m"]=walkingLength;
            g.LastGenerationProfile["primary_links"]=trunk.Count;g.LastGenerationProfile["loops"]=Loops;
            var reasons=new D();foreach(var pair in rejected)reasons[pair.Key]=pair.Value;
            g.LastGenerationProfile["rejected_traversal_reasons"]=reasons;
            BudgetReached=nodes.Count>=116;Failure="";
        }
    }

    private A GeologicalConnections(Vector2I first,Vector2I second,D a,D b)
    {
        var result=new A();
        using var field=new CaveField{maximum_depth=max_depth,minimum_roof=minimum_roof};
        if(!field.compile(new A{a,b},height))return result;
        var left=Items(a,"nodes").Select(n=>n.AsGodotDictionary()).Where(n=>Get(n,"walking_anchor",false).AsBool());
        var right=Items(b,"nodes").Select(n=>n.AsGodotDictionary()).Where(n=>Get(n,"walking_anchor",false).AsBool());
        var pairs=from x in left from y in right let distance=x["point"].AsVector3().DistanceTo(y["point"].AsVector3())
            where distance<190 orderby distance,x["id"].AsString(),y["id"].AsString() select (x,y);
        var retained=Items(a,"edges").Duplicate();retained.AddRange(Items(b,"edges"));
        foreach(var (x,y) in pairs.Take(16))
        {
            var points=CaveGeologicalNavigation.Path(field,x["point"].AsVector3(),y["point"].AsVector3(),(float)half_width,(float)headroom,maximum_grade);
            if(points.Length<2)continue;
            double grade=0;for(int i=1;i<points.Length;i++)grade=Math.Max(grade,Math.Abs(points[i].Y-points[i-1].Y)/Math.Max(.001,Xz(points[i]-points[i-1]).Length()));
            var edge=new D{["from"]=x["id"],["to"]=y["id"],["points"]=points,["half_width"]=half_width,["headroom"]=headroom,
                ["entrance"]=false,["geological_path"]=true,["maximum_grade"]=grade,["connection"]=FormattableString.Invariant($"{first.X}:{first.Y}>{second.X}:{second.Y}")};
            if(!supported_join(edge,retained))continue;
            result.Add(edge);retained.Add(edge);if(result.Count>=3)break;
        }
        return result;
    }
}

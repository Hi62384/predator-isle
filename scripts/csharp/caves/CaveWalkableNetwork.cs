using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

public partial class CaveNetwork
{
    // Generate useful geometry, not just navigation metadata. Every admitted
    // ordinary cavity begins with a dry ramp, then grows a connected backbone.
    // All routes share the same protected floor CSG used by the geological
    // navigation system. Randomness chooses topology, never whether a floor exists.
    private const double CollapseChance=.14;
    private IEnumerable<string> BuildWalkableRegion(Vector2I cell,Vector2 center,Action<D> complete)
    {
        var nodes=new A();var edges=new A();var entrances=new A();var volumes=new A();var openings=new A();
        var origin=(Vector2)cell*(float)REGION_METRES;
        double R(long salt)=>random(cell,salt);
        Vector2 Dir(double angle)=>new((float)Math.Cos(angle),(float)Math.Sin(angle));
        string Id(string kind,int index)=>FormattableString.Invariant($"{cell.X}:{cell.Y}:{kind}:{index}");
        bool Inside(Vector2 p,float margin=48)=>p.X>=origin.X+margin&&p.Y>=origin.Y+margin&&
            p.X<=origin.X+REGION_METRES-margin&&p.Y<=origin.Y+REGION_METRES-margin;
        // Repeated cover and entrance probes share this regional height cache.
        // Never retain it across world snapshots or beyond a bounded region.
        var heightSamples=new Dictionary<Vector2,double>();
        var heightOrder=new Queue<Vector2>();
        var waterSamples=new Dictionary<Vector2,double>();
        var waterOrder=new Queue<Vector2>();
        double Cached(Vector2 p,Dictionary<Vector2,double> samples,Queue<Vector2> order,bool waterSample)
        {
            if(samples.TryGetValue(p,out var value))return value;
            value=waterSample?Water(p.X,p.Y):Height(p.X,p.Y);
            if(samples.Count>=32768)samples.Remove(order.Dequeue());
            samples.Add(p,value);order.Enqueue(p);return value;
        }
        double H(Vector2 p)=>Cached(p,heightSamples,heightOrder,false);
        double W(Vector2 p)=>Cached(p,waterSamples,waterOrder,true);
        var cachedHeight=Callable.From<double,double,double>((x,z)=>H(new Vector2((float)x,(float)z)));
        bool Dry(Vector2 p,double clearance)
        {
            double ground=H(p),waterHeight=W(p);
            return double.IsFinite(ground)&&double.IsFinite(waterHeight)&&ground>Math.Max(waterHeight,OceanLevel)+clearance;
        }
        bool Access(D edge)
        {
            if(access_admission.Target is CaveInsectEntryGuard guard && access_admission.Method==nameof(CaveInsectEntryGuard.clear_access))
                return guard.clear_access(edge);
            return !Valid(access_admission)||access_admission.Call(edge).AsBool();
        }
        // Region-scale structure varies independently of its safe access.
        // Compact branching caves, long fracture passages and chamber chains
        // use different reach lengths, vertical changes and turn envelopes.
        int layout=(int)(R(80997)*3);
        double deepDraw=R(84400);
        bool deepNetwork=deepDraw<.30;
        D Room(Vector2 p,double desiredFloor,int index)
        {
            if(!Inside(p)||!double.IsFinite(desiredFloor))return new();
            double ground=H(p);if(!double.IsFinite(ground))return new();
            var room=node_floor(p,ground-desiredFloor);if(room.Count==0)return room;
            var point=room["point"].AsVector3();
            room["id"]=Id("tunnel",index);room["level"]=Math.Max(0,(int)((ground-point.Y)/100));
            room["local_depth_m"]=ground-point.Y;room["walking_anchor"]=true;room["mandatory"]=true;
            // Vary chambers without carving under the route floor. The node
            // solver reserves 18m of ceiling at its entire 24m footprint.
            room["chamber_radius"]=Math.Max(half_width+2,7+R(82000+index*3)*9);
            room["chamber_height"]=Math.Max(headroom,Math.Min(18,headroom+2+R(82001+index*3)*6));
            if(chamber_variety&&geological_morphology)
            {
                // The room solver has already reserved an 18m roof and a
                // 24m footprint. Use that envelope for irregular connected
                // erosion sweeps, rather than a handful of identical lobes.
                // Keep every mandatory anchor and its floor unchanged.
                if(R(82300+index*3)<.30)
                {
                    room["chamber_radius"]=Math.Max(Number(room,"chamber_radius"),17+R(82301+index*3)*4);
                    room["chamber_height"]=Math.Max(Number(room,"chamber_height"),15+R(82302+index*3)*3);
                }
                room["geological_seed"]=R(82100+index*3);
                room["natural_chamber"]=true;
                var material=CaveGeology.At(point,seed_id);
                var grain=new Vector2(material.Grain.X,material.Grain.Z);
                room["geological_bearing"]=grain.LengthSquared()>.01f?
                    Math.Atan2(grain.Y,grain.X)+(R(82101+index*3)-.5)*.9:
                    R(82101+index*3)*Math.Tau;
                room["geological_aspect"]=.35+R(82102+index*3)*.60;
                if(index>1)
                {
                    // Some deep junctions are true halls, not just round
                    // bulbs at the ends of identical corridors. A large
                    // chamber must fit the sampled terrain and stay above
                    // the same protected floor and closed-rock cap.
                    double lottery=R(82380+index*7);
                    // Some junctions are only modest widened passages, not
                    // another chamber. Preserve the larger, rarer spaces.
                    double radius=lottery<.27?25+R(82381+index*7)*11:
                        lottery<.55?17+R(82381+index*7)*9:Number(room,"chamber_radius");
                    double ceiling=lottery<.27?24+R(82382+index*7)*12:
                        lottery<.55?18+R(82382+index*7)*10:Number(room,"chamber_height");
                    if(lottery>=.68)
                    {
                        radius=Math.Max(half_width+1,5+R(82383+index*7)*2.5);
                        ceiling=5.5+R(82384+index*7)*2.0;
                        room["chamber_radius"]=radius;
                        room["chamber_height"]=ceiling;
                        room["headroom"]=Math.Min(headroom,ceiling);
                    }
                    double cap=double.PositiveInfinity;
                    if(Inside(p,(float)radius+12))
                    {
                        for(int z=-2;z<=2;z++)for(int x=-2;x<=2;x++)
                        {
                            double groundAt=H(p+new Vector2(x,z)*(float)(radius*.5));
                            cap=Math.Min(cap,double.IsFinite(groundAt)?groundAt-point.Y-minimum_roof-2:double.NegativeInfinity);
                        }
                        if(cap>=headroom+2)
                        {
                            room["chamber_radius"]=Math.Max(Number(room,"chamber_radius"),radius);
                            room["chamber_height"]=Math.Max(Number(room,"chamber_height"),Math.Min(ceiling,cap));
                        }
                    }
                }
            }
            return room;
        }
        // SmoothStep has a maximum average rise of 1.125 times its
        // endpoint rise / length. Leave margin for the terrain samples and
        // the route solver's flat landing instead of demanding an impossible
        // initial grade on level ground.
        double grade=maximum_grade*.70;
        double roofTransition=(minimum_roof+headroom)*1.35/grade;
        float AccessRun(double depth,double variation)=>(float)(Math.Max(230,
            Math.Max(roofTransition+flat_radius+12,(depth+3)/(grade*.88)+flat_radius))+variation);
        // Match the canonical portal terrain grid, not only the height at
        // the mouth centre. A rough or tilted lip can produce a collision
        // facet steeper than the nominal tunnel grade at the surface join.
        using var entranceGround=new CaveSurfaceContext();
        entranceGround.ConfigureCanonicalGrid(height);
        bool MouthLip(Vector2 p,Vector2 axis,out double ground,out double lip)
        {
            var side=axis.Orthogonal();
            ground=H(p);lip=ground;double high=ground;
            if(!double.IsFinite(ground))return false;
            foreach(float lane in new[]{-1f,-.5f,.5f,1f})
            {
                double h=H(p+side*(float)(half_width+2)*lane);
                if(!double.IsFinite(h))return false;
                lip=Math.Min(lip,h);high=Math.Max(high,h);
            }
            if(high-lip>2||ground-lip>.35||!Dry(p-axis*8,6))return false;
            // Sample the real two-metre terrain interpolation across the
            // player's approach and the tetrahedral floor's lateral halo.
            float halo=Math.Min((float)half_width-0.25f,3.4f);
            if(halo<=0)return false;
            for(int lane=-1;lane<=1;lane++)
            {
                double previous=double.NaN;
                for(int station=-4;station<=3;station++)
                {
                    var q=p+axis*(station*2)+side*(lane*halo);
                    double h=entranceGround.grid_height(q.X,q.Y);
                    if(!double.IsFinite(h))return false;
                    if(double.IsFinite(previous)&&Math.Abs(h-previous)>2*maximum_grade*.76)return false;
                    if(station==0&&Math.Abs(h-lip)>.45)return false;
                    previous=h;
                }
            }
            return true;
        }
        var accessRejections=new Dictionary<string,int>(StringComparer.Ordinal);
        D RejectAccess(bool entrance,string reason)
        {
            if(entrance){accessRejections.TryGetValue(reason,out int count);accessRejections[reason]=count+1;}
            return new D();
        }
        D Solve(D from,D to,Vector2[] control,bool entrance,bool wander=false,bool dryRecovery=false,bool flexibleLanding=false,bool naturalClosure=false)
        {
            var a=from["point"].AsVector3();var b=to["point"].AsVector3();
            bool natural=!entrance&&geological_morphology;
            var size=natural?CaveNaturalRouting.PassageSize(a,b,seed_id,half_width,headroom):
                new Vector2((float)half_width,(float)headroom);
            double routeWidth=natural?size.X:half_width,routeRoom=natural?size.Y:headroom;
            double startFlat=entrance?0:flat_radius,endFlat=flat_radius;
            Vector2[] path;
            D? fault=null;
            if(wander&&!entrance)
            {
                if(Solver is RouteSolver routeSolver)
                {
                    fault=CaveNaturalRouting.FaultChain(routeSolver,control[0],control[^1],a.Y,b.Y,size,
                        minimum_roof,CaveDepthLimit.Reserve(max_depth,Number(_active_context,"planning_depth_reserve")),
                        grade,flat_radius,seed_id,cachedHeight,p=>Inside(p,24));
                    if(fault is not null&&!CaveSupportClearance.Compatible(fault["points"].AsVector3Array(),size.X,size.Y,maximum_grade))fault=null;
                }
                if(fault is not null)path=Array.Empty<Vector2>();
                else
                {
                    var plan=CaveNaturalRouting.Create(control[0],control[^1],a.Y,b.Y,routeWidth,grade,flat_radius,seed_id);
                    if(plan is null)return new();
                    path=plan.Stations;startFlat=plan.FlatStart;endFlat=plan.FlatEnd;
                }
            }
            else if(entrance&&control.Length==2)
            {
                var start=control[0];var finish=control[1];
                int stations=Math.Max(2,(int)Math.Ceiling(start.DistanceTo(finish)/(dryRecovery?3.0:6.0)));
                path=new Vector2[stations+1];
                // Straight access corridors use a single horizontal axis and
                // evenly spaced stations. Do not accumulate rounded cubic
                // interpolation errors at large world coordinates.
                for(int i=0;i<=stations;i++)
                {
                    double t=(double)i/stations;
                    path[i]=new Vector2((float)(start.X+((double)finish.X-start.X)*t),
                        (float)(start.Y+((double)finish.Y-start.Y)*t));
                }
            }
            else path=curve(control);
            if(path.Any(p=>!Inside(p,24)))return RejectAccess(entrance,"region_boundary");
            var cover=Array.Empty<float>();
            if(entrance)
            {
                cover=new float[path.Length];double total=0;
                for(int i=1;i<path.Length;i++)total+=path[i-1].DistanceTo(path[i]);
                double distance=0;
                double closedBy=Math.Min(total,Math.Max(roofTransition,total*.48));
                double openUntil=0;
                if(dryRecovery)
                {
                    // Delay artificial cover until a dry hillside can supply it.
                    // The entire terminal landing remains fully roofed, and
                    // final daylight/support/mesh checks still own admission.
                    closedBy=Math.Min(total-endFlat,Math.Max(roofTransition*1.4,total*.65));
                    if(closedBy<=0)return RejectAccess(entrance,"insufficient_landing_run");
                    openUntil=closedBy*.30;
                }
                for(int i=1;i<path.Length;i++)
                {
                    distance+=path[i-1].DistanceTo(path[i]);
                    // Reserve roof as the access descends. Flat terrain needs a
                    // shallow trench; an uphill hillside closes over it sooner.
                    cover[i]=(float)Smooth(openUntil,closedBy,distance);
                }
            }
            double reserve=Number(_active_context,"planning_depth_reserve");
            double roomLow=0,roomHigh=0;
            if(flexibleLanding&&(!entrance||!dryRecovery||Solver is not RouteSolver||
                !TryNodeFloorBounds(Xz(b),out roomLow,out roomHigh)))
                return RejectAccess(entrance,"invalid_flexible_landing");
            double maximumOpen=roofTransition*1.75;
            var solved=fault??(Solver is RouteSolver native?
                (naturalClosure?native.SolveNaturalDryWalkingToLanding(path,cachedHeight,p=>Math.Max(W(p),OceanLevel),routeWidth,routeRoom,minimum_roof,
                    CaveDepthLimit.Reserve(max_depth,reserve),grade,a.Y,b.Y,endFlat,roomLow,roomHigh,maximumOpen):
                flexibleLanding?native.SolveDryWalkingToLanding(path,cachedHeight,p=>Math.Max(W(p),OceanLevel),routeWidth,routeRoom,minimum_roof,
                    CaveDepthLimit.Reserve(max_depth,reserve),grade,a.Y,b.Y,cover,startFlat,endFlat,roomLow,roomHigh):
                entrance&&dryRecovery?native.SolveDryWalking(path,cachedHeight,p=>Math.Max(W(p),OceanLevel),routeWidth,routeRoom,minimum_roof,
                    CaveDepthLimit.Reserve(max_depth,reserve),grade,a.Y,b.Y,cover,startFlat,endFlat):
                    native.SolveWalking(path,cachedHeight,routeWidth,routeRoom,minimum_roof,
                    CaveDepthLimit.Reserve(max_depth,reserve),grade,a.Y,b.Y,cover,startFlat,endFlat)):
                Solver.Call("solve",path,height,routeWidth,routeRoom,minimum_roof,CaveDepthLimit.Reserve(max_depth,reserve),
                    grade,a.Y,b.Y,cover,startFlat,endFlat).AsGodotDictionary());
            if(!Get(solved,"valid",false).AsBool())return RejectAccess(entrance,"solver:"+Get(solved,"reason","unknown").AsString());
            var points=solved["points"].AsVector3Array();
            D? revisedLanding=null;
            if(flexibleLanding)
            {
                // Rebuild the actual room at the selected float endpoint:
                // room geometry, metadata and protected floor must agree.
                revisedLanding=Room(Xz(points[^1]),points[^1].Y,1);
                if(revisedLanding.Count==0||revisedLanding["point"].AsVector3()!=points[^1])
                    return RejectAccess(entrance,"flexible_landing_room_mismatch");
            }
            if(!CaveSupportClearance.Compatible(points,size.X,size.Y,maximum_grade))return RejectAccess(entrance,"finite_support");
            var edge=new D{["from"]=from["id"],["to"]=to["id"],["points"]=points,["half_width"]=routeWidth,
                ["headroom"]=routeRoom,["entrance"]=entrance,["geological_path"]=true,["tunnel_first"]=true,["traversal"]="walkable",
                ["maximum_grade"]=solved["maximum_grade"],["minimum_measured_roof_m"]=solved["minimum_measured_roof_m"],
                ["maximum_measured_depth_m"]=solved["maximum_measured_depth_m"]};
            // The entrance keeps the separately proven surface lip profile.
            // Ordinary buried routes instead use the low, independent
            // world-space passage scalar, not a noisy square arch.
            edge["walkable_relief"]=natural;
            edge["natural_passage"]=natural;
            if(fault is not null)edge["fault_reaches"]=fault["fault_reaches"];
            if(!entrance)edge["winding_reach"]=CaveNaturalRouting.LateralDeparture(points)>=4;
            if(!supported_join(edge,edges))return RejectAccess(entrance,"support_join");
            if(entrance)
            {
                // Only the exposed access segments bypass the rock-cover cap.
                // Deeper tunnel segments become normal closed walking geometry.
                int last=-1;float width=(float)half_width+2;
                for(int i=0;i<points.Length-1;i++)
                {
                    var delta=points[i+1]-points[i];var side=Xz(delta).Normalized().Orthogonal();
                    for(int station=0;station<=2;station++)
                    {
                        var p=points[i].Lerp(points[i+1],station*.5f);
                        for(int lane=-1;lane<=1;lane++)
                        {
                            var q=Xz(p)+side*width*lane;
                            if(H(q)-p.Y<headroom+minimum_roof+2)last=i;
                        }
                    }
                }
                if(naturalClosure)
                {
                    double exposedRun=0,totalRun=0;
                    for(int i=0;i<points.Length-1;i++)
                    {
                        double run=Xz(points[i]).DistanceTo(Xz(points[i+1]));
                        totalRun+=run;if(i<=last)exposedRun+=run;
                    }
                    // Station interpolation and the actual compiler's
                    // daylight classification, not the planning label,
                    // decide whether the entrance really closes in time.
                    if(exposedRun>maximumOpen+3.001||exposedRun>totalRun-endFlat+3.001)
                        return RejectAccess(entrance,"natural_closure_exceeds_access_run");
                }
                edge["natural_entry_station"]=last+1;
                if(!Access(edge))return RejectAccess(entrance,"external_access_admission");
                // Every daylight segment stays on dry land; submerged deep
                // rock is allowed but an entrance must not begin in a lake.
                for(int i=0;i<=Math.Min(last+1,points.Length-1);i++)
                {
                    var a0=points[i];var b0=points[Math.Min(i+1,points.Length-1)];
                    var lateral=Xz(b0-points[Math.Max(0,i-1)]).Normalized().Orthogonal();
                    for(int lane=-1;lane<=1;lane++)
                    for(int sample=0;sample<=2;sample++)
                    {
                        var point=a0.Lerp(b0,sample*.5f);
                        var column=Xz(point)+lateral*(float)half_width*lane;
                        double ground=H(column),waterHeight=W(column);
                        if(!double.IsFinite(ground)||!double.IsFinite(waterHeight))return RejectAccess(entrance,"invalid_water_sample");
                        if(ground-point.Y<headroom+2 &&
                            (ground<=Math.Max(waterHeight,OceanLevel)+4||point.Y<=Math.Max(waterHeight,OceanLevel)+2))return RejectAccess(entrance,"wet_daylight");
                    }
                }
            }
            if(revisedLanding is not null)
            {
                to.Clear();
                foreach(var key in revisedLanding.Keys)to[key]=revisedLanding[key];
            }
            return edge;
        }
        void Add(D node,D edge){nodes.Add(node);edges.Add(edge);}
        double heading=R(81001)*Math.Tau;
        D landing=new();
        // Search a bounded deterministic cohort. Prefer facing rising ground
        // so entries appear as hillside portals rather than long surface pits.
        // The original annulus can miss a dry island, valley or side of a
        // mountain. The second bounded cohort covers the remainder of the
        // region deterministically, without admitting a flooded entrance.
        for(int attempt=0;attempt<84&&landing.Count==0;attempt++)
        {
            yield return "walkable-entrance";
            int grid=attempt-48;
            var p=attempt<48
                ?center+Dir(heading+attempt*2.399963229728653)*(float)(170+R(81100+attempt)*380)
                :origin+new Vector2(120+(grid%6+(float)R(81700+grid)*.6f+.2f)*216,
                    120+(grid/6+(float)R(81800+grid)*.6f+.2f)*216);
            if(!Inside(p,100)||!Dry(p,10))continue;
            double inward=Math.Atan2(center.Y-p.Y,center.X-p.X);
            var directions=Enumerable.Range(0,7).Select(i=>inward+(i-3)*.38)
                .OrderByDescending(angle=>H(p+Dir(angle)*40)-H(p-Dir(angle)*8)).ToArray();
            foreach(double angle in directions)
            {
                var axis=Dir(angle);
                if(!MouthLip(p,axis,out double ground,out double lip))continue;
                var entry=new D{["id"]=Id("entrance",0),["point"]=new Vector3(p.X,(float)(lip-.05),p.Y),
                    ["level"]=-1,["surface_height"]=ground,["inward_direction"]=axis,["mandatory"]=true,
                    ["entrance_type"]="walkable_tunnel"};
                double depth=Math.Max(minimum_roof+18,25+R(81300+attempt)*8);
                float run=AccessRun(depth,R(81200+attempt)*64);
                var q=p+axis*run;
                // Keep the same desired underground cover, but allow a
                // rising hillside to host a dry near-level walking entrance.
                // The room solver and every route station still enforce the
                // hard roof, slope and absolute bed constraints.
                double desiredFloor=Math.Min(lip-2,Math.Max(lip-depth,H(q)-depth));
                var target=Room(q,desiredFloor,1);
                if(target.Count==0)continue;
                var access=Solve(entry,target,new[]{p,q},true);
                if(access.Count==0)continue;
                access["entrance_type"]="walkable_tunnel";
                nodes.Add(entry);Add(target,access);entrances.Add(entry["id"]);
                landing=target;heading=angle;break;
            }
        }
        int recoverySamples=0,recoveryDry=0,recoveryLips=0,recoveryRooms=0,recoveryAccess=0,recoveryInterior=0;
        int flexibleLandingAttempts=0,flexibleLandingAccess=0;
        double maximumDryClearance=double.NegativeInfinity;
        D Empty()
        {
            var rejected=new D();foreach(var pair in accessRejections)rejected[pair.Key]=pair.Value;
            LastGenerationProfile=new D{["region"]=cell,["tunnel_first"]=true,["access_rejections"]=rejected,
                ["recovery_samples"]=recoverySamples,["recovery_dry_sites"]=recoveryDry,
                ["recovery_lips"]=recoveryLips,["recovery_rooms"]=recoveryRooms,
                ["recovery_access_routes"]=recoveryAccess,["recovery_interior_routes"]=recoveryInterior,
                ["flexible_landing_attempts"]=flexibleLandingAttempts,["flexible_landing_access"]=flexibleLandingAccess,
                ["maximum_sampled_dry_clearance_m"]=double.IsFinite(maximumDryClearance)?maximumDryClearance:0};
            return new(){["id"]=cell,["nodes"]=new A(),["edges"]=new A(),["entrances"]=new A(),
                ["valid"]=false,["reason"]="no_admitted_dry_return_route",["tunnel_first"]=true};
        }
        D Extend(D parent,double direction,int index,double descent,bool branch,bool deep=false)
        {
            var a=parent["point"].AsVector3();var p=Xz(a);
            // Try a winding reach first, then a straight reach if its curved
            // support/roof envelope cannot be admitted. Never publish half a route.
            for(int attempt=0;attempt<14;attempt++)
            {
                double turn=attempt==0?0:((attempt+1)/2)*(attempt%2==0?-1:1)*.43;
                var axis=Dir(direction+turn);
                // Alternating level corridors and grade-limited connections
                // allow winding support strips to remain at the same height.
                // Deep backbones retain their full intended descent.
                bool pursueDepth=!branch&&deepNetwork&&Number(parent,"local_depth_m")<230;
                double drop=deep&&attempt>=8?descent*.68:
                    !deep&&attempt>=10?Math.Min(descent,pursueDepth?16:6):
                    !deep&&!pursueDepth&&attempt<8&&R(82470+index*13)<.48?0:descent;
                // Distinct regional topology: short forked reaches, long
                // fault reaches or a chain of medium passages. Retain the
                // conservative original fallback for difficult terrain.
                double baseRun=deep?(attempt>=8?215:320):attempt>=10?96:branch?100:layout==0?115:layout==1?220:145;
                double spread=deep?(attempt>=8?65:140):attempt>=10?35:layout==1?150:layout==0?100:125;
                float length=(float)(Math.Max(baseRun,Math.Abs(drop)/(grade*.8)+flat_radius*2+12)
                    +R(82500+index*17+attempt)*spread);
                var q=p+axis*length;if(!Inside(q,60))continue;
                var target=Room(q,a.Y-drop, index);if(target.Count==0)continue;
                var targetPoint=target["point"].AsVector3();
                if(nodes.Any(raw=>{var n=raw.AsGodotDictionary();var v=n["point"].AsVector3();
                    double separation=Math.Max(70,Number(n,"chamber_radius")+Number(target,"chamber_radius")+8);
                    return Xz(v).DistanceTo(q)<separation&&Math.Abs(v.Y-targetPoint.Y)<Math.Max(30,headroom+20);}))continue;
                if(deep&&a.Y-targetPoint.Y<8)continue;
                var mid=(p+q)*.5f+axis.Orthogonal()*(float)((R(83000+index*19+attempt)-.5)*length*.32);
                // Prefer alternating lateral bends and oblique fault
                // passages, not a straight line with a tiny midpoint bow.
                // Every attempt still passes the full route/support solver.
                D edge=attempt<8?Solve(parent,target,new[]{p,q},false,true):new();
                if(edge.Count==0)edge=Solve(parent,target,new[]{p,mid,q},false);
                if(edge.Count==0)edge=Solve(parent,target,new[]{p,q},false);
                if(edge.Count==0)continue;
                edge["tunnel_role"]=branch?"branch":"backbone";Add(target,edge);return target;
            }
            return new D();
        }

        // Recovery is deliberately last: established successful graphs retain
        // their original entrances. Search additional dry, gentle sites and
        // independent headings when the original inward annulus/grid cannot
        // admit a connected return route. Every candidate still uses the
        // original lip, roof, grade, support and daylight-water checks.
        D recoveredNext=new();
        IEnumerable<string> RecoverLanding()
        {
            nodes.Clear();edges.Clear();entrances.Clear();landing=new();recoveredNext=new();
            // Keep the original recovery cohort first so previously valid
            // regions do not move. If that entire cohort fails, sample the
            // intervening ridges and boundary strip at twice the resolution.
            // A mouth may be closer to a regional edge only if the original
            // canonical approach, cover, grade and dry-route tests pass.
            // Only after the established cohorts fail, search high dry ridges
            // with compact uphill landings instead of ranking low flat coastal
            // ground first. Keep this final cohort bounded and deterministic.
            // A fourth cohort searches reachable room-floor intervals and
            // a terrain-driven, irreversible dry-to-buried transition rather
            // than imposing a normalized roof ramp on coastal land.
            // Existing successful cohorts keep their exact geometry.
            for(int pass=0;pass<4;pass++)
            {
            var sites=new List<(Vector2 Point,double Relief,double Clearance,int Index)>();
            int gridSize=pass==0?12:24;
            float margin=pass==0?100:64;
            double span=pass==0?REGION_METRES:REGION_METRES-2*margin;
            float inset=pass==0?0:margin;
            for(int z=0;z<gridSize;z++)for(int x=0;x<gridSize;x++)
            {
                yield return "walkable-recovery-site";
                var p=origin+new Vector2(inset+(float)((x+.5)*span/gridSize),
                    inset+(float)((z+.5)*span/gridSize));
                if(!Inside(p,margin))continue;
                double h=H(p),w=W(p);
                recoverySamples++;
                if(!double.IsFinite(h)||!double.IsFinite(w))continue;
                double clearance=h-Math.Max(w,OceanLevel);
                maximumDryClearance=Math.Max(maximumDryClearance,clearance);
                // This is only a candidate prefilter. MouthLip and Solve
                // retain all canonical dry-land and collision constraints.
                if(clearance<=(pass==0?10:8))continue;
                recoveryDry++;
                double relief=0;
                foreach(var offset in new[]{new Vector2(4,0),new Vector2(-4,0),new Vector2(0,4),new Vector2(0,-4)})
                    relief=Math.Max(relief,Math.Abs(H(p+offset)-h));
                if(double.IsFinite(relief))sites.Add((p,relief,clearance,pass*1000+z*gridSize+x));
            }
            var ranked=pass<2?sites.OrderBy(s=>s.Relief).ThenBy(s=>s.Index):
                sites.OrderByDescending(s=>s.Clearance-s.Relief*4).ThenBy(s=>s.Index);
            foreach(var site in ranked.Take(pass<2?40:pass==2?20:16))
            {
                var p=site.Point;
                double inward=Math.Atan2(center.Y-p.Y,center.X-p.X);
                int headingCount=pass==3?16:12;
                var directions=Enumerable.Range(0,headingCount).Select(i=>inward+i*Math.Tau/headingCount)
                    .OrderByDescending(angle=>H(p+Dir(angle)*40)-H(p-Dir(angle)*8)).ToArray();
                foreach(double angle in directions)
                {
                    yield return "walkable-recovery-direction";
                    var axis=Dir(angle);
                    if(!MouthLip(p,axis,out double ground,out double lip))continue;
                    recoveryLips++;
                    double depth=Math.Max(minimum_roof+18,25+R(85300+site.Index)*8);
                    var runs=pass==3?new[]{100f,140f,180f,220f,300f,400f,500f}:
                        pass<2?new[]{AccessRun(depth,0),(float)Math.Max(140,roofTransition+flat_radius+12),
                        AccessRun(depth,96)}:new[]{(float)Math.Max(90,flat_radius+65),
                        (float)Math.Max(125,flat_radius+100),(float)Math.Max(165,flat_radius+140),AccessRun(depth,0),AccessRun(depth,96)};
                    foreach(float run in runs.Distinct())
                    {
                        yield return "walkable-recovery-route";
                        var q=p+axis*run;
                        if(!Inside(q,60))continue;
                        // A hillside can provide cover by rising over a near-
                        // level entrance. Room still clamps the landing to the
                        // full roof/depth envelope and Solve certifies the path.
                        double desiredFloor=pass<2?Math.Min(lip-2,Math.Max(lip-depth,H(q)-depth)):lip-.05;
                        var target=Room(q,desiredFloor,1);
                        if(target.Count==0)continue;
                        recoveryRooms++;
                        var entry=new D{["id"]=Id("entrance",0),["point"]=new Vector3(p.X,(float)(lip-.05),p.Y),
                            ["level"]=-1,["surface_height"]=ground,["inward_direction"]=axis,["mandatory"]=true,
                            ["entrance_type"]="walkable_tunnel"};
                        if(pass==3)flexibleLandingAttempts++;
                        var access=Solve(entry,target,new[]{p,q},true,dryRecovery:pass>=2,flexibleLanding:pass==3,naturalClosure:pass==3);
                        if(access.Count==0)continue;
                        if(pass==3)flexibleLandingAccess++;
                        recoveryAccess++;
                        access["entrance_type"]="walkable_tunnel";
                        nodes.Add(entry);Add(target,access);entrances.Add(entry["id"]);
                        // Do not stop at an isolated landing. Admit the first
                        // returnable interior reach before accepting this site.
                        var next=Extend(target,angle,nodes.Count,8,false);
                        if(next.Count==0)next=Extend(target,angle+Math.PI*.5,nodes.Count,8,false);
                        if(next.Count==0)
                        {
                            nodes.Clear();edges.Clear();entrances.Clear();
                            continue;
                        }
                        recoveryInterior++;
                        landing=target;recoveredNext=next;
                        var delta=next["point"].AsVector3()-target["point"].AsVector3();
                        heading=Math.Atan2(delta.Z,delta.X);
                        yield break;
                    }
                }
            }
            }
            // A low coastal plain can offer many easy lips while the only
            // covering hillside occupies a narrow edge of the region. Start
            // this final bounded search at buried landing opportunities and
            // look outward for a nearby dry approach, instead of spending the
            // entrance's open-run budget crossing the entire coastal plain.
            // Earlier admitted layouts retain their exact candidate order.
            var hillsides=new List<(Vector2 Point,double FloorCap,int Index)>();
            const int hillsideGrid=24;
            const float hillsideMargin=60;
            for(int z=0;z<hillsideGrid;z++)for(int x=0;x<hillsideGrid;x++)
            {
                yield return "walkable-hillside-landing";
                var q=origin+new Vector2(hillsideMargin+(float)(x*(REGION_METRES-2*hillsideMargin)/(hillsideGrid-1)),
                    hillsideMargin+(float)(z*(REGION_METRES-2*hillsideMargin)/(hillsideGrid-1)));
                if(!Dry(q,minimum_roof+headroom+4)||!TryNodeFloorBounds(q,out _,out double cap))continue;
                hillsides.Add((q,cap,z*hillsideGrid+x));
            }
            foreach(var site in hillsides.OrderByDescending(s=>s.FloorCap).ThenBy(s=>s.Index).Take(16))
            {
                var q=site.Point;
                var directions=Enumerable.Range(0,16).Select(i=>i*Math.Tau/16)
                    .OrderBy(angle=>H(q-Dir(angle)*96)).ToArray();
                foreach(double angle in directions)
                foreach(float run in new[]{96f,128f,160f,200f,250f,300f})
                {
                    yield return "walkable-hillside-approach";
                    var axis=Dir(angle);var p=q-axis*run;
                    if(!Inside(p,64)||!Dry(p,8)||!MouthLip(p,axis,out double ground,out double lip))continue;
                    recoveryLips++;
                    double depth=Math.Max(minimum_roof+18,25+R(86300+site.Index)*8);
                    var target=Room(q,lip-depth,1);if(target.Count==0)continue;
                    recoveryRooms++;flexibleLandingAttempts++;
                    var entry=new D{["id"]=Id("entrance",0),["point"]=new Vector3(p.X,(float)(lip-.05),p.Y),
                        ["level"]=-1,["surface_height"]=ground,["inward_direction"]=axis,["mandatory"]=true,
                        ["entrance_type"]="walkable_tunnel"};
                    var access=Solve(entry,target,new[]{p,q},true,dryRecovery:true,flexibleLanding:true,naturalClosure:true);
                    if(access.Count==0)continue;
                    flexibleLandingAccess++;recoveryAccess++;
                    access["entrance_type"]="walkable_tunnel";
                    nodes.Add(entry);Add(target,access);entrances.Add(entry["id"]);
                    var next=Extend(target,angle,nodes.Count,8,false);
                    if(next.Count==0)next=Extend(target,angle+Math.PI*.5,nodes.Count,8,false);
                    if(next.Count==0){nodes.Clear();edges.Clear();entrances.Clear();continue;}
                    recoveryInterior++;landing=target;recoveredNext=next;
                    var delta=next["point"].AsVector3()-target["point"].AsVector3();
                    heading=Math.Atan2(delta.Z,delta.X);
                    yield break;
                }
            }
        }
        if(landing.Count==0)
            foreach(var stage in RecoverLanding())yield return stage;
        if(landing.Count==0){complete(Empty());yield break;}
        var spine=new List<D>{landing};var previous=landing;
        if(recoveredNext.Count>0){spine.Add(recoveredNext);previous=recoveredNext;}
        int count=(layout==1?4:5)+(int)(R(84000)*4+Math.Clamp(BranchDensity,0,2)*2);
        for(int i=spine.Count-1;i<count;i++)
        {
            yield return "walkable-backbone";
            var at=Xz(previous["point"].AsVector3());var toward=center-at;
            if(!Inside(at+Dir(heading)*240,90)&&toward.LengthSquared()>1)
                heading=Math.Atan2(toward.Y,toward.X);
            double turn=(R(84100+i)-.5)*(layout==0?2.6:layout==1?1.2:2.0);
            double descent=layout==2?((i%3==1)?-4-R(84200+i)*8:14+R(84200+i)*18):
                5+R(84200+i)*23;
            if(deepNetwork&&Number(previous,"local_depth_m")<230)
                descent=Math.Max(descent,19+R(84250+i)*11);
            var next=Extend(previous,heading+turn,nodes.Count,descent,false);
            if(next.Count==0)break;
            var delta=next["point"].AsVector3()-previous["point"].AsVector3();heading=Math.Atan2(delta.Z,delta.X);
            previous=next;spine.Add(next);
        }
        // A lone access ramp isn't a cave. Try sideward growth rather than
        // publishing a shallow tunnel that immediately ends in a wall.
        if(spine.Count==1)
        {
            yield return "walkable-backbone-retry";
            var next=Extend(landing,heading+Math.PI*.5,nodes.Count,8,false);
            if(next.Count==0)
            {
                foreach(var stage in RecoverLanding())yield return stage;
                if(landing.Count==0||recoveredNext.Count==0){complete(Empty());yield break;}
                spine.Clear();spine.Add(landing);next=recoveredNext;
            }
            spine.Add(next);previous=next;
        }
        // The winding planner deliberately admits some level reaches.
        // Budget an independent descending branch so that level passage
        // diversity cannot quietly erase deep explorable systems. Choose by
        // geology and existing overburden, never by a CI fixture coordinate.
        var deepest=spine.OrderByDescending(n=>Number(n,"local_depth_m")).First();
        bool depthOpportunity=Number(deepest,"local_depth_m")>=95&&deepDraw<.88;
        if(deepNetwork||depthOpportunity)
        {
            previous=deepest;
            int deeper=deepDraw<.10?12+(int)(R(84401)*16):8;
            double targetCover=deepDraw<.10?double.PositiveInfinity:260+R(84402)*70;
            for(int i=0;i<deeper&&Number(previous,"local_depth_m")<targetCover;i++)
            {
                yield return "walkable-deep-backbone";
                var at=Xz(previous["point"].AsVector3());var toward=center-at;
                if(!Inside(at+Dir(heading)*400,90)&&toward.LengthSquared()>1)
                    heading=Math.Atan2(toward.Y,toward.X);
                double drop=32+R(84600+i)*13;
                var next=Extend(previous,heading+(R(84500+i)-.5)*1.1,nodes.Count,drop,false,true);
                if(next.Count==0)
                {
                    // A blocked full-length ramp is not a reason to abandon
                    // depth. Retry a smaller descent from a nearby alternate
                    // connected anchor, still through the exact same solver.
                    foreach(var alternative in spine.Where(n=>n["id"].AsString()!=previous["id"].AsString())
                        .OrderBy(n=>n["point"].AsVector3().Y).Take(2))
                    {
                        var p=Xz(alternative["point"].AsVector3());var inward=center-p;
                        double angle=inward.LengthSquared()>1?Math.Atan2(inward.Y,inward.X):heading;
                        var candidate=Extend(alternative,angle,nodes.Count,drop*.70,false,true);
                        if(candidate.Count==0)continue;
                        previous=alternative;next=candidate;break;
                    }
                }
                if(next.Count==0)break;
                var delta=next["point"].AsVector3()-previous["point"].AsVector3();heading=Math.Atan2(delta.Z,delta.X);
                previous=next;spine.Add(next);
            }
        }
        // Make smaller side networks the common case, but cap additional
        // support-solved routes to protect streaming and collision budgets.
        int branches=Math.Min(Math.Min(spine.Count,6),(layout==0?3:2)+(int)Math.Round(BranchDensity*2));
        var sideRooms=new List<D>();
        for(int i=0;i<branches;i++)
        {
            yield return "walkable-branch";
            var parent=spine[i*spine.Count/branches];
            double direction=R(85000+i)*Math.Tau;
            var child=Extend(parent,direction,nodes.Count,(R(85100+i)-.35)*18,true);
            if(child.Count>0)
            {
                sideRooms.Add(child);
                // A branched region sometimes grows another reach off a
                // side gallery rather than always ending in a single room.
                if((layout==0&&i<2&&R(85200+i)<.70) ||
                    (layout!=0&&i==0&&R(85200+i)<.36))
                {
                    yield return "walkable-secondary-branch";
                    var fork=Extend(child,direction+(R(85300+i)<.5?-1:1)*1.15,
                        nodes.Count,6+R(85400+i)*14,true);
                    if(fork.Count>0)sideRooms.Add(fork);
                }
            }
        }
        // Bounded extra links form loops where the actual terrain/support
        // envelope allows them; a failed loop never disconnects the tree.
        for(int i=0;i<sideRooms.Count;i++)
        {
            yield return "walkable-loop";
            var a=sideRooms[i];var p=Xz(a["point"].AsVector3());
            foreach(var b in spine.OrderBy(n=>Xz(n["point"].AsVector3()).DistanceSquaredTo(p)).Take(4))
            {
                bool joined=edges.Any(raw=>{var e=raw.AsGodotDictionary();return
                    e["from"].AsString()==b["id"].AsString()&&e["to"].AsString()==a["id"].AsString();});
                var q=Xz(b["point"].AsVector3());
                if(joined||p.DistanceTo(q)<90||p.DistanceTo(q)>320)continue;
                var link=Solve(a,b,new[]{p,q},false,true);
                if(link.Count==0)link=Solve(a,b,new[]{p,q},false);
                if(link.Count==0)continue;
                link["tunnel_role"]="loop";edges.Add(link);break;
            }
        }

        // Adjacent side galleries may also intersect each other directly,
        // forming smaller underground meshes instead of every loop returning
        // through a large spine chamber. Every connection uses exactly the
        // existing slope/roof/floor/support admission path. Failed links are
        // discarded; no traversal geometry is published speculatively.
        for(int i=0;i<sideRooms.Count;i++)
        {
            yield return "walkable-cross-link";
            var a=sideRooms[i];var p=Xz(a["point"].AsVector3());
            foreach(var b in sideRooms.Skip(i+1)
                .OrderBy(n=>Xz(n["point"].AsVector3()).DistanceSquaredTo(p)).Take(2))
            {
                var q=Xz(b["point"].AsVector3());
                double distance=p.DistanceTo(q);
                if(distance<85||distance>285)continue;
                bool existing=edges.Any(raw=>
                {
                    var e=raw.AsGodotDictionary();
                    return (e["from"].AsString()==a["id"].AsString()&&
                            e["to"].AsString()==b["id"].AsString())||
                           (e["to"].AsString()==a["id"].AsString()&&
                            e["from"].AsString()==b["id"].AsString());
                });
                if(existing)continue;
                var link=Solve(a,b,new[]{p,q},false,true);
                if(link.Count==0)link=Solve(a,b,new[]{p,q},false);
                if(link.Count==0)continue;
                link["tunnel_role"]="cross_link";
                edges.Add(link);break;
            }
        }

        // Additional mouths are a bounded opportunity, not a requirement to
        // punch holes through the terrain. Prefer joining a shallow existing
        // chamber and keep each approach separated from the original mouth.
        bool wantsCollapse=R(86000)<CollapseChance&&EntrancesPerRegion>1;
        int ordinaryCap=Math.Min(3,EntrancesPerRegion)-(wantsCollapse?1:0);
        for(int extra=1;extra<ordinaryCap;extra++)
        {
            if(R(85500+extra)>.65)continue;
            yield return "walkable-extra-entrance";
            bool added=false;
            foreach(var target in spine.Concat(sideRooms).OrderBy(n=>Number(n,"local_depth_m")).Take(4))
            {
                var destination=target["point"].AsVector3();var q=Xz(destination);
                for(int attempt=0;attempt<8;attempt++)
                {
                    var axis=Dir(R(85520+extra)*Math.Tau+attempt*Math.Tau/8);
                    var p=q-axis*AccessRun(Math.Max(minimum_roof+18,Number(target,"local_depth_m")),
                        24+R(85540+extra*8+attempt)*80);
                    if(!Inside(p,100)||!Dry(p,10)||nodes.Any(raw=>{
                        var n=raw.AsGodotDictionary();return Get(n,"level",0).AsInt32()<0&&
                            Xz(n["point"].AsVector3()).DistanceTo(p)<150;}))continue;
                    if(!MouthLip(p,axis,out double ground,out double lip))continue;
                    var entry=new D{["id"]=Id("entrance",extra),["point"]=new Vector3(p.X,(float)(lip-.05),p.Y),
                        ["level"]=-1,["surface_height"]=ground,["inward_direction"]=axis,["mandatory"]=true,
                        ["entrance_type"]="walkable_tunnel"};
                    var access=Solve(entry,target,new[]{p,q},true);
                    if(access.Count==0)continue;
                    access["entrance_type"]="walkable_tunnel";
                    Add(entry,access);entrances.Add(entry["id"]);added=true;break;
                }
                if(added)break;
            }
        }

        // Optional secondary collapse: not the entrance used by the walking
        // graph. Only connect a pit to a side chamber already reached by a
        // graded tunnel. A player at its base can leave by the normal route.
        if(wantsCollapse&&entrances.Count<EntrancesPerRegion)
        {
            yield return "walkable-collapse";
            foreach(var room in sideRooms.Concat(spine.Skip(1)))
            {
                var floor=room["point"].AsVector3();var p=Xz(floor);double ground=H(p);
                if(!double.IsFinite(ground)||ground-floor.Y<22||ground-floor.Y>72||!Inside(p,100))continue;
                bool ravine=R(86001)<.4;float radius=(float)(9+R(86002)*6),vertical=9;
                var shift=ravine?Dir(R(86003)*Math.Tau)*18:Vector2.Zero;
                var top=p+shift;double topHeight=H(top);
                if(!double.IsFinite(topHeight))continue;
                bool dry=true;
                for(int k=0;k<12;k++)if(!Dry(top+Dir(k*Math.Tau/12)*(radius+8),8)||!Dry(p+Dir(k*Math.Tau/12)*(radius+8),8)){dry=false;break;}
                if(!dry||!Dry(top,8)||!Dry(p,8))continue;
                // Geological deformation can move a small shaft by several
                // metres. Map its intended axis into field space and verify
                // the entire shaft in the real scalar before admitting it.
                var lower=floor+Vector3.Up*5;
                var upper=new Vector3(top.X,(float)topHeight+4,top.Y);
                var middle=lower.Lerp(upper,.55f);
                uint geologySeed=CaveGeologicalSurface.FoldSeed(seed_id);
                Vector3 Warp(Vector3 point)=>CaveGeologicalSurface.Warp(point,geologySeed,true);
                var first=new CaveErosionPlan.Volume(Warp(lower),Warp(middle),radius*.85f,vertical,default,1);
                var second=new CaveErosionPlan.Volume(first.B,Warp(upper),radius,vertical,default,1);
                if(!CaveField.FitsSpatialIndex(first.A,first.B,new(radius*.85f,vertical),7,8)||
                   !CaveField.FitsSpatialIndex(second.A,second.B,new(radius,vertical),7,8))continue;
                var bounds=first.Bounds.Merge(second.Bounds).Grow(CaveGeologicalSurface.AxisBound+4);
                var lip=new Vector3(top.X,(float)topHeight,top.Y);
                // The existing guard expects a walkable direction at the
                // surface; supply the horizontal footprint of the opening.
                var axis=Dir(R(86004)*Math.Tau);
                if(!Access(new D{["points"]=new[]{lip,lip+new Vector3(axis.X,0,axis.Y)*radius},
                    ["half_width"]=radius,["headroom"]=vertical*2,["entrance"]=true}))continue;
                // Reject a collapse if its footprint reaches the original
                // dry access or any other chamber at an incompatible level.
                if(nodes.Any(raw=>{var n=raw.AsGodotDictionary();var v=n["point"].AsVector3();
                    return n["id"].AsString()!=room["id"].AsString()&&
                    Xz(v).DistanceTo(top)<radius+30&&v.Y>=floor.Y-4&&v.Y<=upper.Y+8;}))continue;
                using var shaft=new CaveField{height=height,maximum_depth=max_depth,minimum_roof=minimum_roof,
                    opening_rock_cover=0,GeologicalSeed=geologySeed,StratigraphyEnabled=true};
                if(!shaft.append_feature(first.A,first.B,new(radius*.85f,vertical),7,8)||
                    !shaft.append_feature(second.A,second.B,new(radius,vertical),7,8))continue;
                bool connected=shaft.sample(floor+Vector3.Up*2)<-1&&shaft.sample(lip-Vector3.Up*2)<-1;
                int probes=Math.Max(2,(int)Math.Ceiling(lower.DistanceTo(upper)/2));
                for(int probe=0;connected&&probe<=probes;probe++)
                    connected=shaft.sample(lower.Lerp(upper,(float)probe/probes))<-.5;
                if(!connected)continue;
                foreach(var v in new[]{first,second})volumes.Add(new D{["a"]=v.A,["b"]=v.B,["radius"]=v.Radius,
                    ["height"]=v.Height,["kind"]=7,["parent"]=room["id"],["material_cell"]=default(Vector3I),
                    ["erosion"]=1.0,["hydraulic_exchange"]=false});
                openings.Add(new D{["point"]=lip,["bounds"]=bounds,["minimum_exposed_floor"]=bounds.Position.Y,
                    ["natural_surface_opening"]=true,["entrance_type"]=ravine?"ravine":"sinkhole",
                    ["return_anchor"]=room["id"],["overburden_metres"]=ground-floor.Y,
                    ["unsupported_span_metres"]=radius*2,["roof_failure_ratio"]=1.0});
                break;
            }
        }
        // Plan macro-scale excavation only for admitted routes. Avoid
        // spending terrain probes on rejected candidate graphs.
        if(geological_morphology)
            foreach(var raw in edges)
            {
                yield return "walking-morphology";
                var edge=raw.AsGodotDictionary();
                edge["walking_morphology"]=CaveWalkingMorphology.Build(edge,(x,z)=>H(new Vector2((float)x,(float)z)),seed_id,minimum_roof);
            }
        int geology=Math.Min(5,(int)(R(102)*6));
        var result=new D{["id"]=cell,["center"]=center,["nodes"]=nodes,["edges"]=edges,["entrances"]=entrances,
            ["valid"]=true,["reason"]="",["default_biome_id"]=0,["geology"]=geology,
            ["procedural_growth"]=true,["tunnel_first"]=true,["geology_first"]=false,["walking_layout"]=layout,
            ["geological_seed"]=seed_id,["geological_stratigraphy"]=true,
            ["geological_volumes"]=volumes,["geological_remnants"]=new A(),["geological_shafts"]=new A(),
            ["natural_surface_openings"]=openings,["return_anchor"]=entrances[0],["geological_components"]=1,
            ["deepest_world_y"]=edges.SelectMany(v=>v.AsGodotDictionary()["points"].AsVector3Array()).Min(p=>p.Y),
            ["depth_extent_kind"]="walkable_floor_bounds",["pockets"]=new A(),["pocket_passages"]=new A()};
        if(geological_morphology)result["cross_section_style"]=geology;
        LastGenerationProfile=new D{["region"]=cell,["walkable_nodes"]=nodes.Count,["walkable_edges"]=edges.Count,
            ["surface_weathering_openings"]=openings.Count,["tunnel_first"]=true,
            ["flexible_landing_attempts"]=flexibleLandingAttempts,["flexible_landing_access"]=flexibleLandingAccess};
        complete(result);
    }
}

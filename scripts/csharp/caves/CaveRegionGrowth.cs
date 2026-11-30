using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

public partial class CaveNetwork
{
    /// <summary>Seeded growth in world-space rock. The main route is a connected
    /// descending tree; successful deep anchors seed independently growing branches
    /// and reconnections. A failed proposal never terminates the whole frontier.</summary>
    private sealed class RegionGrowth
    {
        private readonly CaveNetwork g;
        private readonly Vector2I cell;
        private readonly A nodes,edges,entrances;
        private readonly List<D> buried=new();
        private readonly Dictionary<Vector2,double> heightCache=new();
        private long salt=90000;
        private Vector2 lower,upper;
        private readonly double geology;
        private D? mouth;
        internal string Failure {get;private set;}="no_admitted_dry_return_route";
        internal double Deepest {get;private set;}=double.PositiveInfinity;
        internal double TargetFloor {get;private set;}
        internal int Rejections {get;private set;}
        internal A Shafts {get;}=new();
        internal RegionGrowth(CaveNetwork graph,Vector2I region,Vector2 origin,A n,A e,A entry)
        {
            g=graph;cell=region;nodes=n;edges=e;entrances=entry;
            lower=(Vector2)cell*(float)g.REGION_METRES+Vector2.One*72;
            upper=(Vector2)(cell+Vector2I.One)*(float)g.REGION_METRES-Vector2.One*72;
            geology=CaveGeology.Sample(new Vector3(origin.X,0,origin.Y),g.seed_id,620);
        }
        private double R()=>g.random(cell,salt++);
        private double H(Vector2 p)
        {
            if(heightCache.TryGetValue(p,out var h))return h;
            h=g.Height(p.X,p.Y);
            if(heightCache.Count<32768)heightCache[p]=h;
            return h;
        }
        private bool Inside(Vector2 p)=>p.X>=lower.X&&p.X<=upper.X&&p.Y>=lower.Y&&p.Y<=upper.Y;
        private Vector2 Direction(double a)=>new((float)Math.Cos(a),(float)Math.Sin(a));
        private string Id(int ordinal)=>FormattableString.Invariant($"{cell.X}:{cell.Y}:room:{ordinal}");
        private double MinFloor(double surface)=>CaveDepthLimit.LowerFloor(surface,g.max_depth,8+Number(g._active_context,"planning_depth_reserve"));
        private D? Room(Vector2 p,double desired,bool root=false)
        {
            if(!Inside(p))return null;
            double terrain=H(p);
            if(!double.IsFinite(terrain))return null;
            double localDepth=terrain-desired;
            double richness=Math.Clamp(localDepth/650,0,1);
            double radius=root?12+R()*7:9+R()*12+richness*(5+R()*17);
            double height=root?10+R()*6:10+R()*10+richness*(3+R()*16);
            double low=double.NegativeInfinity,high=double.PositiveInfinity;
            for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)
            {
                double h=H(p+new Vector2(x,z)*(float)(radius+5));
                if(!double.IsFinite(h))return null;
                low=Math.Max(low,MinFloor(h));high=Math.Min(high,h-g.minimum_roof-height-5);
            }
            if(low>high || !root&&(desired<low-12||desired>high+8))return null;
            double floor=Math.Clamp(desired,low,high);
            var point=new Vector3(p.X,(float)floor,p.Y);
            // Reserve clearance from nearby existing chambers in 3-D; do not
            // force all branches into a common planar ring or station sequence.
            foreach(var other in buried)
            {
                var q=other["point"].AsVector3();
                if(Xz(q).DistanceTo(p)<radius+Number(other,"chamber_radius")+5 &&
                    Math.Abs(q.Y-floor)<Math.Max(height,Number(other,"chamber_height"))+8)return null;
            }
            return new D{["id"]=Id(buried.Count),["point"]=point,["level"]=root?0:Math.Max(1,(int)Math.Floor(Math.Max(0,terrain-floor)/100)),
                ["half_width"]=g.half_width,["headroom"]=g.headroom,["chamber_radius"]=radius,["chamber_height"]=height,
                ["local_depth_m"]=terrain-floor,["geological_seed"]=R(),["geological_bearing"]=R()*Math.Tau,
                ["geological_aspect"]=.38+R()*.62};
        }
        private void Add(D room,D? edge=null)
        {
            buried.Add(room);nodes.Add(room);
            if(edge!=null)edges.Add(edge);
            Deepest=Math.Min(Deepest,room["point"].AsVector3().Y);
        }
        private bool AdmittedAccess(D edge)
        {
            if(g.access_admission.Target is CaveInsectEntryGuard guard && g.access_admission.Method==nameof(CaveInsectEntryGuard.clear_access))
                return guard.clear_access(edge);
            return !Valid(g.access_admission)||g.access_admission.Call(edge).AsBool();
        }
        private bool FindMouth()
        {
            // Stratified surface exploration, with a deterministic local slope
            // direction rather than a flat-footprint-only admission rule.
            for(int attempt=0;attempt<44;attempt++)
            {
                int sector=attempt*7%25;
                var p=lower+(upper-lower)*new Vector2((float)((sector%5+.14+.72*R())/5),
                    (float)((sector/5+.14+.72*R())/5));
                double h=H(p),wet=g.Water(p.X,p.Y);
                if(!double.IsFinite(h)||!double.IsFinite(wet)||h<=Math.Max(wet,g.OceanLevel)+5)continue;
                float sx=(float)(H(p+Vector2.Right*8)-H(p-Vector2.Right*8));
                float sz=(float)(H(p+Vector2.Down*8)-H(p-Vector2.Down*8));
                var uphill=new Vector2(sx,sz);
                if(!uphill.IsFinite())continue;
                double heading=uphill.LengthSquared()>1?Math.Atan2(uphill.Y,uphill.X):R()*Math.Tau;
                for(int turn=0;turn<4;turn++)
                {
                    double angle=heading+(turn==0?0:(turn%2==0?-1:1)*(.32+turn*.18));
                    var inward=Direction(angle);var side=inward.Orthogonal();
                    double lip=h;
                    foreach(float f in new[]{-1f,-.5f,.5f,1f})lip=Math.Min(lip,H(p+side*(float)(g.half_width+2)*f));
                    if(!double.IsFinite(lip)||lip<=Math.Max(wet,g.OceanLevel)+2)continue;
                    // At a steep face the cross-slope direction is nearly
                    // tangent to the contour. Admission uses the real mouth
                    // envelope and retains a dry, walkable approach.
                    if(h-lip>g.headroom*.75)continue;
                    double span=200+R()*180;
                    var q=p+inward*(float)span;
                    double destinationTerrain=H(q);
                    var root=Room(q,Math.Min(lip-28-R()*14,destinationTerrain-g.minimum_roof-g.headroom-12),true);
                    if(root==null)continue;
                    var entry=new D{["id"]=FormattableString.Invariant($"{cell.X}:{cell.Y}:entrance"),["point"]=new Vector3(p.X,(float)(lip-Math.Min(g.headroom*.25,1.5)),p.Y),["level"]=-1,
                        ["inward_direction"]=inward,["surface_height"]=h};
                    var route=g.route(entry,root,new[]{p,p+inward*(float)(span*.35),q},true);
                    if(route.Count==0||!AdmittedAccess(route)){Rejections++;continue;}
                    Add(root);mouth=entry;edges.Add(route);return true;
                }
            }
            return false;
        }

        // Build a genuine world-space control path. The two internal points
        // carry their own elevations; the exact sampled polyline is admitted
        // against rock cover, the floor, and traversable grades before publish.
        // Keep level junctions at both ends so later branches cannot cut a
        // partially supported floor across the main walking path.
        private D PlannedRoute(D a,D b,double bend)
        {
            var start=a["point"].AsVector3();var finish=b["point"].AsVector3();
            var delta=Xz(finish-start);double distance=delta.Length();
            if(distance<g.flat_radius*2+12)return new();
            var side=delta.Orthogonal().Normalized();
            var along=delta.Normalized();
            var startFlat=Xz(start)+along*(float)g.flat_radius;
            var endFlat=Xz(finish)-along*(float)g.flat_radius;
            double usable=startFlat.DistanceTo(endFlat);
            if(usable<12)return new();
            // Sample the same world-space fracture fields throughout the route,
            // rather than giving every connection two identical bend stations.
            // Pin the ends to the admitted junctions and smoothly fade lateral
            // displacement into them; independently varying scales give the
            // passage bends and recesses without a repeating wave.
            int spans=Math.Clamp((int)Math.Ceiling(usable/65),2,12);
            var planar=new List<Vector2>{Xz(start),startFlat};
            double offsetScale=Math.Min(usable*.22,70);
            for(int i=1;i<spans;i++)
            {
                float t=(float)i/spans;
                var basePoint=startFlat.Lerp(endFlat,t);
                var world=new Vector3(basePoint.X,Mathf.Lerp(start.Y,finish.Y,t),basePoint.Y);
                double broad=CaveGeology.Sample(world,g.seed_id+2341,145)*2-1;
                double fracture=CaveGeology.Sample(world,g.seed_id+2399,52)*2-1;
                double fade=Math.Sin(Math.PI*t);
                double displacement=(broad*.72+fracture*.28+bend*.5)*offsetScale*fade;
                var point=basePoint+side*(float)displacement;
                if(!Inside(point))return new();
                planar.Add(point);
            }
            planar.Add(endFlat);planar.Add(Xz(finish));
            double walk=0;
            for(int i=2;i<planar.Count-1;i++)walk+=planar[i-1].DistanceTo(planar[i]);
            if(walk<=0||Math.Abs(finish.Y-start.Y)>walk*g.maximum_grade*.94)return new();
            double slope=(finish.Y-start.Y)/walk;
            // Keep the mandatory route within its grade envelope while allowing
            // coherent bedding to change its elevation between junctions.
            var control=new Vector3[planar.Count];
            control[0]=start;control[^1]=finish;
            double travelled=0;
            for(int i=1;i<planar.Count-1;i++)
            {
                if(i>1)travelled+=planar[i-1].DistanceTo(planar[i]);
                double elevation=start.Y+travelled*slope;
                if(i>1&&i<planar.Count-2)
                {
                    double available=Math.Min(planar[i-1].DistanceTo(planar[i]),planar[i].DistanceTo(planar[i+1]));
                    double bedding=CaveGeology.Sample(new Vector3(planar[i].X,(float)elevation,planar[i].Y),g.seed_id+2459,95)*2-1;
                    elevation+=bedding*available*(g.maximum_grade-Math.Abs(slope))*.2;
                }
                control[i]=new Vector3(planar[i].X,(float)elevation,planar[i].Y);
            }
            // Junctions remain level with their rooms; the ascent/descent is
            // distributed over the intervening segments and checked below.
            control[1].Y=start.Y;control[^2].Y=finish.Y;
            var samples=new List<Vector3>{start};double maxGrade=0,minRoof=double.PositiveInfinity,maxDepth=0;
            for(int segment=1;segment<control.Length;segment++)
            {
                var from=control[segment-1];var to=control[segment];
                var horizontal=Xz(to-from);double run=horizontal.Length();
                if(run<.01)return new();
                maxGrade=Math.Max(maxGrade,Math.Abs(to.Y-from.Y)/run);
                if(maxGrade>g.maximum_grade+.00001)return new();
                var lateral=horizontal.Normalized().Orthogonal();
                int probes=Math.Max(1,(int)Math.Ceiling(run/6));
                for(int i=0;i<=probes;i++)
                {
                    var station=from.Lerp(to,(float)i/probes);var xz=Xz(station);double y=station.Y;
                    if(!Inside(xz))return new();
                    for(int f=-2;f<=2;f++)
                    {
                        double terrain=H(xz+lateral*(float)((g.half_width*1.8+2)*f*.5));
                        if(!double.IsFinite(terrain)||y<MinFloor(terrain)||terrain-y<g.minimum_roof+g.headroom)return new();
                        minRoof=Math.Min(minRoof,terrain-y-g.headroom);maxDepth=Math.Max(maxDepth,terrain-y);
                    }
                }
                // A straight, fully admitted control span needs fewer scalar
                // primitives than its conservative terrain probes.
                int geometryStations=Math.Max(1,(int)Math.Ceiling(run/12));
                for(int i=1;i<=geometryStations;i++)samples.Add(from.Lerp(to,(float)i/geometryStations));
            }
            if(maxGrade>g.maximum_grade+.00001)return new();
            return new D{["from"]=a["id"],["to"]=b["id"],["points"]=samples.ToArray(),["half_width"]=g.half_width,["headroom"]=g.headroom,
                ["entrance"]=false,["maximum_grade"]=maxGrade,["minimum_measured_roof_m"]=minRoof,["maximum_measured_depth_m"]=maxDepth,
                ["traversal"]="walkable",["growth_profile"]=R(),["procedural_profile"]=true,
                ["admission_half_width"]=g.half_width*1.8,["admission_headroom"]=g.headroom*(1+.6*Math.Clamp((minRoof-g.minimum_roof)/18,0,1))};
        }
        private bool GrowFrom(D parent,bool descend)
        {
            var start=parent["point"].AsVector3();
            for(int attempt=0;attempt<10;attempt++)
            {
                double angle=R()*Math.Tau;
                // Regional fracture anisotropy influences headings without
                // forcing a fixed orientation or sequence of turns.
                if(attempt<3&&R()<.58)angle=(geology*.4+CaveGeology.Sample(start,g.seed_id,260)*.6)*Math.Tau+(R()-.5)*2.3+(R()<.5?0:Math.PI);
                double span=descend?300+R()*330:110+R()*290;
                var q=Xz(start)+Direction(angle)*(float)span;
                if(!Inside(q)){Rejections++;continue;}
                double capacity=Math.Max(8,(span-2*g.flat_radius)*g.maximum_grade*.78);
                double desired=descend?Math.Max(TargetFloor,start.Y-capacity*(.78+.22*R())):
                    Math.Max(TargetFloor-6,start.Y+capacity*(R()-.64)*1.4);
                var room=Room(q,desired);
                if(room==null || descend&&room["point"].AsVector3().Y>=start.Y-3){Rejections++;continue;}
                var route=PlannedRoute(parent,room,(R()-.5)*.34);
                if(route.Count==0||!g.supported_join(route,edges)){Rejections++;continue;}
                Add(room,route);return true;
            }
            return false;
        }
        private void Branches()
        {
            int count=(int)Math.Round((8+R()*11+Math.Min(10,buried.Count/4))*g.BranchDensity);
            for(int i=0;i<count&&buried.Count<88;i++)
            {
                // Larger, deeper graphs get more branch opportunities; avoid
                // spending the geometric budget immediately below the surface.
                var ordered=buried.OrderBy(v=>v["point"].AsVector3().Y).ToArray();
                int index=Math.Min(ordered.Length-1,(int)(Math.Pow(R(),2.5)*ordered.Length));
                GrowFrom(ordered[index],false);
            }
            int loops=(int)Math.Round((2+R()*6)*g.BranchDensity);
            for(int attempt=0;attempt<loops*4&&loops>0;attempt++)
            {
                var a=buried[Math.Min(buried.Count-1,(int)(R()*buried.Count))];
                var start=a["point"].AsVector3();
                var choices=buried.Where(b=>b!=a && Xz(b["point"].AsVector3()).DistanceTo(Xz(start)) is >100 and <440
                    && Math.Abs(b["point"].AsVector3().Y-start.Y)<44
                    && !edges.Any(v=>{var e=v.AsGodotDictionary();return (e["from"].Equals(a["id"])&&e["to"].Equals(b["id"]))||(e["to"].Equals(a["id"])&&e["from"].Equals(b["id"]));})).ToArray();
                if(choices.Length==0)continue;
                var b=choices[Math.Min(choices.Length-1,(int)(R()*choices.Length))];
                var route=PlannedRoute(a,b,(R()-.5)*.22);
                if(route.Count==0||!g.supported_join(route,edges))continue;
                route["loop"]=true;edges.Add(route);loops--;
            }
        }
        // A neighbouring inactive tile can contain a deep connected system
        // without adding another mouth. Exactly one active neighbour owns
        // each extension; this decision depends only on seed and coordinates.
        private void GrowEntranceFreeExtension()
        {
            if(g.BranchDensity<=0||R()>.62)return;
            var directions=new[]{Vector2I.Left,Vector2I.Right,Vector2I.Up,Vector2I.Down};
            foreach(var delta in directions.OrderBy(d=>CaveGeology.Hash(g.seed_id,cell.X+d.X,cell.Y+d.Y,612)))
            {
                var neighbour=cell+delta;
                if(g.random(neighbour,17)<=g.activity)continue;
                var owners=directions.Select(d=>neighbour+d).Where(c=>g.random(c,17)<=g.activity)
                    .OrderBy(c=>CaveGeology.Hash(g.seed_id,c.X,c.Y,318)).ThenBy(c=>c.X).ThenBy(c=>c.Y).ToArray();
                if(owners.Length==0||owners[0]!=cell)continue;
                var oldLower=lower;var oldUpper=upper;
                var nLower=(Vector2)neighbour*(float)g.REGION_METRES+Vector2.One*72;
                var nUpper=(Vector2)(neighbour+Vector2I.One)*(float)g.REGION_METRES-Vector2.One*72;
                lower=lower.Min(nLower);upper=upper.Max(nUpper);
                try
                {
                    var dir=(Vector2)delta;var boundary=((Vector2)cell+Vector2.One*.5f+dir*.5f)*(float)g.REGION_METRES;
                    var anchors=buried.Where(v=>Number(v,"local_depth_m")>300)
                        .OrderBy(v=>Math.Abs((Xz(v["point"].AsVector3())-boundary).Dot(dir))+Math.Max(0,v["point"].AsVector3().Y-TargetFloor)*.2).Take(6).ToArray();
                    foreach(var anchor in anchors)
                    {
                        var p=anchor["point"].AsVector3();
                        var origin=Xz(p);
                        double distanceToBoundary=(boundary-origin).Dot(dir);
                        if(distanceToBoundary>650)continue;
                        var target=origin+dir*(float)(distanceToBoundary+110+R()*260)+dir.Orthogonal()*(float)((R()-.5)*180);
                        if(target.X<nLower.X||target.X>nUpper.X||target.Y<nLower.Y||target.Y>nUpper.Y)continue;
                        var child=Room(target,p.Y+(R()-.5)*24);
                        if(child==null)continue;
                        var route=PlannedRoute(anchor,child,(R()-.5)*.16);
                        if(route.Count==0||!g.supported_join(route,edges))continue;
                        child["entrance_free_extension"]=neighbour;
                        route["entrance_free_extension"]=neighbour;
                        Add(child,route);
                        // One connected annex is sufficient; its parent graph
                        // remains the single source of geometry and access.
                        return;
                    }
                }
                finally{lower=oldLower;upper=oldUpper;}
            }
        }
        // Optional geological chimneys. These have no role in graph reachability:
        // the entire walkable backbone remains traversable without climbing.
        private void GrowShafts()
        {
            int count=Math.Min(6,buried.Count/5+1);
            var candidates=buried.Where(v=>Number(v,"local_depth_m")>140).ToArray();
            var used=new HashSet<string>();
            for(int attempt=0;attempt<count*5&&Shafts.Count<count&&candidates.Length>0;attempt++)
            {
                var room=candidates[Math.Min(candidates.Length-1,(int)(R()*candidates.Length))];
                string id=room["id"].AsString();if(used.Contains(id))continue;
                var floor=room["point"].AsVector3();
                float radius=(float)(4+R()*4);
                var dir=Direction(R()*Math.Tau);
                // A chimney may begin above the protected walking surface,
                // never excavate a trap in the chamber's mandatory dry floor.
                float lift=(float)Math.Max(radius+2,Math.Min(Number(room,"chamber_height")*.45,10));
                var start=floor+Vector3.Up*lift;
                var end=start+Vector3.Up*(float)(24+R()*65)+new Vector3(dir.X,0,dir.Y)*(float)(R()*32);
                bool clear=true;
                int stations=Math.Max(1,(int)Math.Ceiling(start.DistanceTo(end)/8));
                for(int i=0;i<=stations&&clear;i++)
                {
                    var p=start.Lerp(end,(float)i/stations);var q=Xz(p);
                    if(!Inside(q)){clear=false;break;}
                    for(int z=-1;z<=1&&clear;z++)for(int x=-1;x<=1;x++)
                    {
                        double h=H(q+new Vector2(x,z)*(radius+2));
                        if(!double.IsFinite(h)||p.Y-radius<MinFloor(h)||p.Y+radius>h-g.minimum_roof-3){clear=false;break;}
                    }
                }
                if(!clear)continue;
                // Avoid ending inside a neighbouring chamber or cutting into
                // a higher walking floor. The parent is the only intended join.
                foreach(var other in buried)
                {
                    if(other==room)continue;
                    var p=other["point"].AsVector3();
                    var axis=end-start;float t=Math.Clamp((p-start).Dot(axis)/axis.LengthSquared(),0,1);
                    var nearest=start+axis*t;
                    if(Xz(nearest-p).Length()<Number(other,"chamber_radius")+radius+4&&
                        nearest.Y>=p.Y-radius-4&&nearest.Y<=p.Y+Number(other,"chamber_height")+radius+4){clear=false;break;}
                }
                if(!clear)continue;
                foreach(var raw in edges)
                {
                    var edge=raw.AsGodotDictionary();var points=edge["points"].AsVector3Array();
                    var axis=end-start;
                    for(int i=0;i<points.Length&&clear;i++)
                    {
                        var p=points[i];float t=Math.Clamp((p-start).Dot(axis)/axis.LengthSquared(),0,1);
                        var nearest=start+axis*t;
                        if(nearest.Y<=start.Y+radius &&
                            (edge["from"].AsString()==id||edge["to"].AsString()==id))continue;
                        if(Xz(nearest-p).Length()<Number(edge,"half_width")+radius+5&&
                            nearest.Y>=p.Y-radius-5&&nearest.Y<=p.Y+Number(edge,"headroom")+radius+5)clear=false;
                    }
                    if(!clear)break;
                }
                if(!clear)continue;
                used.Add(id);Shafts.Add(new D{["parent"]=id,["start"]=start,["end"]=end,["radius"]=radius,["traversal"]="optional_chimney"});
            }
        }
        private void ExtraMouths()
        {
            int cap=Math.Clamp(g.EntrancesPerRegion,1,24);
            int target=1+Math.Min(cap-1,(int)(Math.Pow(R(),2.7)*cap));
            nodes.Add(mouth!);entrances.Add(mouth!["id"]);
            if(target<=1)return;
            var shallow=buried.Where(v=>Number(v,"local_depth_m")<90).ToArray();
            for(int attempt=0;attempt<target*10&&entrances.Count<target;attempt++)
            {
                if(shallow.Length==0)break;
                var dest=shallow[Math.Min(shallow.Length-1,(int)(R()*shallow.Length))];var q=Xz(dest["point"].AsVector3());
                var p=q+Direction(R()*Math.Tau)*(float)(240+R()*210);
                if(!Inside(p)||nodes.Any(v=>{var d=v.AsGodotDictionary();return Get(d,"level",0).AsInt32()<0&&Xz(d["point"].AsVector3()).DistanceTo(p)<160;}))continue;
                double h=H(p),wet=g.Water(p.X,p.Y);if(!double.IsFinite(h)||!double.IsFinite(wet))continue;
                var side=(q-p).Normalized().Orthogonal();double lip=h;
                foreach(float f in new[]{-1f,-.5f,.5f,1f})lip=Math.Min(lip,H(p+side*(float)(g.half_width+2)*f));
                if(!double.IsFinite(lip)||lip<=Math.Max(wet,g.OceanLevel)+2||h-lip>g.headroom*.75)continue;
                var entry=new D{["id"]=FormattableString.Invariant($"{cell.X}:{cell.Y}:entrance:{entrances.Count}"),["point"]=new Vector3(p.X,(float)(lip-Math.Min(g.headroom*.25,1.5)),p.Y),["level"]=-1};
                var route=g.route(entry,dest,new[]{p,(p+q)*.5f,q},true);
                if(route.Count==0||!AdmittedAccess(route)||!g.supported_join(route,edges))continue;
                nodes.Add(entry);edges.Add(route);entrances.Add(entry["id"]);
            }
        }
        internal bool Build()
        {
            if(!FindMouth())return false;
            var root=buried[0]["point"].AsVector3();
            double available=Math.Max(0,root.Y-MinFloor(H(Xz(root)))-20);
            bool major=R()<.78;
            TargetFloor=major?MinFloor(H(Xz(root)))+12+R()*10:root.Y-available*(.37+.42*R());
            TargetFloor=Math.Min(root.Y-10,TargetFloor);
            // Continuous, bounded downhill growth. Retry from several deepest
            // connected anchors after failures; never discard valid branches
            // because a secondary proposal failed.
            int consecutiveFailures=0;
            for(int step=0;step<68&&Deepest>TargetFloor+12&&consecutiveFailures<8;step++)
            {
                var deepest=buried.OrderBy(v=>v["point"].AsVector3().Y).Take(5).ToArray();
                int index=Math.Min(deepest.Length-1,consecutiveFailures%deepest.Length);
                if(GrowFrom(deepest[index],true))consecutiveFailures=0;else consecutiveFailures++;
            }
            if(buried.Count<2 || major&&Deepest>TargetFloor+45)
            {Failure="deep_progression_unreachable";return false;}
            Branches();
            ExtraMouths();
            GrowEntranceFreeExtension();
            GrowShafts();
            Failure="";
            return true;
        }
    }
}

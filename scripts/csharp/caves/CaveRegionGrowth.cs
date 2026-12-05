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
    /// <summary>Geological formation is completed before landmarks, entrances,
    /// or walking routes exist. Those derived products cannot feed back into
    /// source selection, dissolution, collapse, or retained rock.</summary>
    private sealed class RegionGrowth
    {
        private readonly CaveNetwork g;
        private readonly Vector2I cell;
        private readonly A nodes,edges,entrances;
        private readonly Dictionary<Vector2,double> heights=new();
        private readonly Dictionary<int,D> landmarks=new();
        private CaveErosionPlan.Plan plan=null!;
        internal string Failure {get;private set;}="no_erodible_rock";
        internal double Deepest {get;private set;}=double.PositiveInfinity;
        internal double TargetFloor {get;private set;}
        internal int Rejections {get;private set;}
        internal A Shafts {get;}=new();
        internal A Volumes {get;}=new();
        internal A Remnants {get;}=new();
        internal A SurfaceOpenings {get;}=new();
        private IReadOnlyList<CaveSurfaceWeathering.Opening> weathering=Array.Empty<CaveSurfaceWeathering.Opening>();
        internal int Components=>plan.ComponentCount;
        internal int MaterialSamples=>plan.MaterialSamples;
        internal bool BudgetReached=>plan.BudgetReached;
        internal string ReturnAnchor {get;private set;}="";
        internal RegionGrowth(CaveNetwork graph,Vector2I region,Vector2 origin,A n,A e,A entry)
        {g=graph;cell=region;nodes=n;edges=e;entrances=entry;}
        private double H(Vector2 p)
        {
            if(heights.TryGetValue(p,out double value))return value;
            value=g.Height(p.X,p.Y);if(heights.Count<32768)heights[p]=value;return value;
        }
        private double Low(double surface)=>CaveDepthLimit.LowerFloor(surface,g.max_depth,
            2+Number(g._active_context,"planning_depth_reserve"));
        private bool Admit(Vector3 a,Vector3 b,float radius,float height)
        {
            if(!CaveField.FitsSpatialIndex(a,b,new Vector2(radius,height),4,8))return false;
            const float pad=CaveGeologicalSurface.AxisBound+.5f;
            // The canonical roof scalar retains the full required rock cover,
            // including deformation. Rejecting an entire ellipsoid whenever
            // its conservative envelope approached a hillside buried shallow
            // aquifers unnecessarily. Keep hydraulic axes in rock and let the
            // actual field, rather than the loose envelope, meet the caprock.
            for(int i=0;i<3;i++)
            {
                var p=a.Lerp(b,i*.5f);double surface=H(Xz(p));
                if(!double.IsFinite(surface)||
                    (g.max_depth<0?p.Y<Low(surface):p.Y-height-pad<Low(surface))||
                    p.Y+Math.Min(height,3.5f)>surface-g.minimum_roof)return false;
            }
            return true;
        }
        private D Node(int index,Vector3 point,bool walking)
        {
            var v=plan.Volumes[index];double surface=H(Xz(point));
            return new D{["id"]=FormattableString.Invariant($"{cell.X}:{cell.Y}:rock:{v.Cell.X}:{v.Cell.Y}:{v.Cell.Z}"),
                ["point"]=point,["level"]=Math.Max(0,(int)Math.Floor(Math.Max(0,surface-point.Y)/100)),
                ["half_width"]=g.half_width,["headroom"]=g.headroom,
                ["chamber_radius"]=Math.Min(30,v.Radius*.55),["chamber_height"]=Math.Min(40,v.Height),
                ["local_depth_m"]=surface-point.Y,["geological_anchor"]=true,["walking_anchor"]=walking,
                ["mandatory"]=false,["geological_component"]=plan.ComponentOf(index)};
        }
        private IEnumerable<string> Landmarks(CaveField field)
        {
            // At most84 surveyed volumes and two real floor levels per volume
            // provide bounded biome/access metadata. Full geological geometry
            // remains intact even when a level has no safe walking anchor.
            // Secondary hydraulic exchange volumes are real geometry but
            // share their inlet's material-cell identity. Survey primary
            // cells only so an exchange cannot emit duplicate landmark IDs.
            int primaryCount=plan.Volumes.Count-plan.Transport.ExchangeVolumes;
            int count=Math.Min(84,primaryCount);
            for(int ordinal=0;ordinal<count;ordinal++)
            {
                yield return "landmarks";
                int index=ordinal*primaryCount/count;
                var v=plan.Volumes[index];
                var levels=CaveGeologicalNavigation.Anchors(field,v,(float)g.half_width,(float)g.headroom,2);
                int retained=Math.Max(1,levels.Length);
                for(int level=0;level<retained;level++)
                {
                    bool walking=levels.Length>0;
                    var node=Node(index,walking?levels[level]:v.Center,walking);
                    node["id"]=node["id"].AsString()+":level:"+level;
                    node["geological_level_ordinal"]=level;
                    landmarks.Add(index*2+level,node);nodes.Add(node);
                }
            }
        }
        private D WalkingEdge(D a,D b,Vector3[] points)
        {
            double grade=0,roof=double.PositiveInfinity,depth=0;
            for(int i=0;i<points.Length;i++)
            {
                double h=H(Xz(points[i]));roof=Math.Min(roof,h-points[i].Y-g.headroom);depth=Math.Max(depth,h-points[i].Y);
                if(i>0)grade=Math.Max(grade,Math.Abs(points[i].Y-points[i-1].Y)/Math.Max(.0001,Xz(points[i]-points[i-1]).Length()));
            }
            return new D{["from"]=a["id"],["to"]=b["id"],["points"]=points,["half_width"]=g.half_width,
                ["headroom"]=g.headroom,["entrance"]=false,["geological_path"]=true,["traversal"]="walkable",
                ["maximum_grade"]=grade,["minimum_measured_roof_m"]=roof,["maximum_measured_depth_m"]=depth};
        }
        private IEnumerable<string> Paths(CaveField field)
        {
            bool trace=OS.GetCmdlineUserArgs().Contains("trace-cave-paths");
            var pairs=new List<(int A,int B,float Distance)>();var ids=landmarks.Keys.ToArray();
            for(int i=0;i<ids.Length;i++)for(int j=i+1;j<ids.Length;j++)
            {
                var a=landmarks[ids[i]];var b=landmarks[ids[j]];
                if(!Get(a,"walking_anchor",false).AsBool()||!Get(b,"walking_anchor",false).AsBool()||
                    Get(a,"geological_component",-1).AsInt32()!=Get(b,"geological_component",-1).AsInt32())continue;
                float distance=a["point"].AsVector3().DistanceTo(b["point"].AsVector3());
                if(distance<190)pairs.Add((ids[i],ids[j],distance));
            }
            foreach(var pair in pairs.OrderBy(p=>p.Distance).ThenBy(p=>p.A).ThenBy(p=>p.B).Take(180))
            {
                yield return "paths";
                var a=landmarks[pair.A];var b=landmarks[pair.B];
                long began=trace?Stopwatch.GetTimestamp():0;
                var path=CaveGeologicalNavigation.Path(field,a["point"].AsVector3(),b["point"].AsVector3(),
                    (float)g.half_width,(float)g.headroom,g.maximum_grade);
                if(trace)
                {
                    double elapsed=Stopwatch.GetElapsedTime(began).TotalMilliseconds;
                    if(elapsed>=10)GD.Print($"CAVE_PATH_PROFILE region={cell} first={pair.A} last={pair.B} distance={pair.Distance:F1} points={path.Length} elapsed_ms={elapsed:F2}");
                }
                if(path.Length<2)continue;
                var edge=WalkingEdge(a,b,path);
                if(!g.supported_join(edge,edges))continue;
                edges.Add(edge);
            }
        }
        private bool Access(D edge)
        {
            if(g.access_admission.Target is CaveInsectEntryGuard guard && g.access_admission.Method==nameof(CaveInsectEntryGuard.clear_access))return guard.clear_access(edge);
            return !Valid(g.access_admission)||g.access_admission.Call(edge).AsBool();
        }
        private IEnumerable<string> Mouths(CaveField field)
        {
            int cap=Math.Clamp(g.EntrancesPerRegion,1,24);
            int wanted=1+Math.Min(cap-1,(int)(Math.Pow(g.random(cell,391),2.6)*cap));
            var floors=new List<(int Volume,Vector3 Point,double Depth,bool Exposed)>();
            var columns=new HashSet<Vector2I>();
            int rawFloors=0,anchors=0,solved=0,breachRejected=0;
            double nearestFloor=double.PositiveInfinity;
            // The upper envelope only shortlists bounded survey columns. The
            // actual highest supported canonical floor decides whether a mouth
            // exists; a landmark at a cavern's deep centre cannot demand one.
            var nearSurface=Enumerable.Range(0,plan.Volumes.Count)
                .OrderBy(i=>H(Xz(plan.Volumes[i].Center))-plan.Volumes[i].Bounds.End.Y).ThenBy(i=>i).Take(24);
            void SurveyFloor(int index,CaveErosionPlan.Volume volume,Vector2 column,bool exposed)
            {
                var key=(Vector2I)(column*.25f).Floor();if(!columns.Add(key))return;
                double surface=H(column);if(!double.IsFinite(surface))return;
                var bounds=volume.Bounds.Grow(CaveGeologicalSurface.AxisBound);
                float upper=Math.Min((float)(surface-(exposed?.2:g.minimum_roof)),bounds.End.Y);
                float lower=Math.Max((float)surface-90,bounds.Position.Y);
                if(upper-lower<g.headroom)return;
                bool supported=CaveGeologicalEntrance.FloorAnchor(field,column,lower,upper,
                    (float)g.half_width,(float)g.headroom,out var floor,out float sampledFloor,
                    exposed?CaveGeologicalEntrance.MaximumBenchCutMetres:0);
                if(float.IsFinite(sampledFloor)){rawFloors++;nearestFloor=Math.Min(nearestFloor,surface-sampledFloor);}
                if(!supported)return;anchors++;
                double depth=surface-floor.Y;if(depth>90||depth<.2)return;
                floors.Add((index,floor,depth,exposed));
            }
            foreach(var opening in weathering)
            {
                var volume=opening.Volumes[^1];
                foreach(float fraction in new[]{.65f,.9f,1.1f})
                for(int direction=0;direction<8;direction++)
                {
                    yield return "entrance-survey";
                    float angle=direction*MathF.Tau/8;
                    var column=Xz(volume.B)+new Vector2(MathF.Cos(angle),MathF.Sin(angle))*(volume.Radius*fraction);
                    SurveyFloor(opening.ParentVolume,volume,column,true);
                }
            }
            foreach(int index in nearSurface)
            {
                yield return "entrance-survey";
                var volume=plan.Volumes[index];
                var axis=Xz(volume.B-volume.A).Normalized();if(axis.LengthSquared()<.01f)axis=Vector2.Right;
                var side=axis.Orthogonal();float extent=volume.Radius*.65f;
                foreach(var column in new[]{Xz(volume.A),Xz(volume.Center),Xz(volume.B),
                    Xz(volume.Center)+side*extent,Xz(volume.Center)-side*extent,
                    Xz(volume.A)+side*extent,Xz(volume.B)-side*extent})SurveyFloor(index,volume,column,false);
            }
            g.LastGenerationProfile["entrance_survey_columns"]=columns.Count;
            g.LastGenerationProfile["entrance_survey_floors"]=rawFloors;
            g.LastGenerationProfile["entrance_supported_anchors"]=anchors;
            g.LastGenerationProfile["entrance_shallow_anchors"]=floors.Count;
            g.LastGenerationProfile["entrance_nearest_supported_depth"]=floors.Count>0?floors.Min(p=>p.Depth):-1;
            g.LastGenerationProfile["entrance_nearest_floor_depth"]=double.IsFinite(nearestFloor)?nearestFloor:-1;
            int attempts=0;
            foreach(var candidate in floors.OrderBy(p=>p.Depth).ThenBy(p=>p.Volume).ThenBy(p=>p.Point.X).ThenBy(p=>p.Point.Z))
            {
                var q=candidate.Point;var grain=CaveGeology.At(q,g.seed_id).Grain;
                double bearing=Math.Atan2(grain.Z,grain.X);
                bool found=false;
                foreach(float span in new[]{16f,24f,32f,48f,64f,96f,144f})
                {
                    for(int turn=0;turn<8;turn++)
                    {
                        yield return "entrance-paths";
                        double angle=bearing+turn*Math.Tau/8;
                        var direction=new Vector2((float)Math.Cos(angle),(float)Math.Sin(angle));
                        var p=Xz(q)+direction*span;
                        // A source owns its surface opening; neighbouring maps
                        // discover that same owner even when approached below.
                        if(p.X<cell.X*g.REGION_METRES+24||p.X>(cell.X+1)*g.REGION_METRES-24||
                           p.Y<cell.Y*g.REGION_METRES+24||p.Y>(cell.Y+1)*g.REGION_METRES-24)continue;
                        if(nodes.Any(raw=>{var n=raw.AsGodotDictionary();return Get(n,"level",0).AsInt32()<0&&Xz(n["point"].AsVector3()).DistanceTo(p)<220;}))continue;
                        double surface=H(p),water=g.Water(p.X,p.Y),lip=surface;var side=direction.Orthogonal();
                        foreach(float f in new[]{-1f,-.5f,.5f,1f})lip=Math.Min(lip,H(p+side*(float)(g.half_width+2)*f));
                        double floor=lip-Math.Min(g.headroom*.2,1.3);
                        if(!double.IsFinite(surface)||!double.IsFinite(water)||lip<=Math.Max(water,g.OceanLevel)+3||
                           surface-lip>g.headroom*.75||Math.Abs(floor-q.Y)>span*g.maximum_grade*.96)continue;
                        if(++attempts>192)yield break;
                        g.LastGenerationProfile["entrance_route_attempts"]=attempts;
                        var target=Node(candidate.Volume,q,true);
                        target["id"]=FormattableString.Invariant($"{cell.X}:{cell.Y}:landing:{entrances.Count}");
                        target["surface_landing"]=true;
                        var mouth=new D{["id"]=FormattableString.Invariant($"{cell.X}:{cell.Y}:entrance:{entrances.Count}"),
                            ["point"]=new Vector3(p.X,(float)floor,p.Y),["level"]=-1,["surface_height"]=surface,
                            ["inward_direction"]=-direction,["mandatory"]=true};
                        float benchCut=candidate.Exposed?CaveGeologicalEntrance.MaximumBenchCutMetres:0;
                        var path=CaveGeologicalEntrance.Path(field,mouth["point"].AsVector3(),q,
                            (float)g.half_width,(float)g.headroom,g.maximum_grade,benchCut);
                        if(path.Length<2){Rejections++;continue;}
                        var edge=WalkingEdge(mouth,target,path);edge["entrance"]=true;
                        g.LastGenerationProfile["entrance_solved_routes"]=++solved;
                        if(!CaveGeologicalEntrance.Survey(field,edge["points"].AsVector3Array(),
                            (float)g.half_width,(float)g.headroom,out int naturalStation,out float breach,
                            benchCut))
                        {g.LastGenerationProfile["entrance_long_or_unsupported_rejections"]=++breachRejected;Rejections++;continue;}
                        if(!Access(edge)||!g.supported_join(edge,edges)){Rejections++;continue;}
                        edge["geological_path"]=true;edge["natural_entry_station"]=naturalStation;
                        edge["excavated_breach_metres"]=breach;
                        edge["maximum_bench_cut_metres"]=benchCut;
                        nodes.Add(target);nodes.Add(mouth);edges.Add(edge);entrances.Add(mouth["id"]);
                        // Onward walking routes adapt to the existing cavity.
                        // Failure never extends the surface excavation.
                        foreach(var neighbour in landmarks.Values.Where(n=>Get(n,"walking_anchor",false).AsBool()&&
                            Get(n,"geological_component",-1).AsInt32()==plan.ComponentOf(candidate.Volume))
                            .OrderBy(n=>n["point"].AsVector3().DistanceSquaredTo(q)).ThenBy(n=>n["id"].AsString(),StringComparer.Ordinal).Take(3))
                        {
                            var continuation=CaveGeologicalNavigation.Path(field,q,neighbour["point"].AsVector3(),
                                (float)g.half_width,(float)g.headroom,g.maximum_grade);
                            if(continuation.Length<2)continue;
                            var onward=WalkingEdge(target,neighbour,continuation);
                            if(g.supported_join(onward,edges))edges.Add(onward);
                        }
                        found=true;break;
                    }
                    if(found)break;
                }
                if(entrances.Count>=wanted)break;
            }
        }
        private void MandatoryComponents()
        {
            var adjacency=new Dictionary<string,List<string>>(StringComparer.Ordinal);
            foreach(var raw in nodes)adjacency[raw.AsGodotDictionary()["id"].AsString()]=new();
            foreach(var raw in edges)
            {
                var e=raw.AsGodotDictionary();string a=e["from"].AsString(),b=e["to"].AsString();
                adjacency[a].Add(b);adjacency[b].Add(a);
            }
            HashSet<string> Reach(string start)
            {
                var found=new HashSet<string>(StringComparer.Ordinal){start};var pending=new Queue<string>();pending.Enqueue(start);
                while(pending.TryDequeue(out string? id))foreach(string next in adjacency[id])if(found.Add(next))pending.Enqueue(next);
                return found;
            }
            var mandatory=new HashSet<string>(StringComparer.Ordinal);
            foreach(var entry in entrances)mandatory.UnionWith(Reach(entry.AsString()));
            if(mandatory.Count==0)
            {
                foreach(var raw in nodes)
                {
                    var n=raw.AsGodotDictionary();if(!Get(n,"walking_anchor",false).AsBool())continue;
                    var reached=Reach(n["id"].AsString());
                    if(reached.Count>mandatory.Count){mandatory=reached;ReturnAnchor=n["id"].AsString();}
                }
            }
            else ReturnAnchor=entrances[0].AsString();
            foreach(var raw in nodes){var n=raw.AsGodotDictionary();n["mandatory"]=mandatory.Contains(n["id"].AsString());}
        }
        private void Serialize()
        {
            // Read native Variant metadata once. Sorting all native dictionaries
            // for every volume made biome assignment more costly than erosion.
            var parents=nodes.Select(n=>n.AsGodotDictionary()).Where(n=>Get(n,"level",-1).AsInt32()>=0)
                .Select(n=>(Id:n["id"].AsString(),Point:n["point"].AsVector3())).OrderBy(n=>n.Id,StringComparer.Ordinal).ToArray();
            D Record(CaveErosionPlan.Volume v,int kind)
            {
                string parent=parents[0].Id;float nearest=float.PositiveInfinity;
                foreach(var candidate in parents)
                {
                    float distance=candidate.Point.DistanceSquaredTo(v.Center);
                    if(distance<nearest){nearest=distance;parent=candidate.Id;}
                }
                var record=new D{["a"]=v.A,["b"]=v.B,["radius"]=v.Radius,["height"]=v.Height,["kind"]=kind,
                    ["parent"]=parent,["material_cell"]=v.Cell,["erosion"]=v.Erosion,["hydraulic_exchange"]=v.Exchange};
                if(v.Shape.Enabled||v.Shape.Aperture!=Vector2.Zero)
                {
                    record["section_bed"]=v.Shape.BedNormal;record["section_fault"]=v.Shape.FaultNormal;
                    record["section_limits"]=v.Shape.Limits;record["section_aperture"]=v.Shape.Aperture;
                }
                return record;
            }
            foreach(var v in plan.Volumes)Volumes.Add(Record(v,4));
            foreach(var v in plan.Remnants)Remnants.Add(Record(v,5));
            foreach(var opening in weathering)
            {
                foreach(var v in opening.Volumes)Volumes.Add(Record(v,7));
                SurfaceOpenings.Add(new D{["point"]=opening.Surface,["bounds"]=opening.Bounds,
                    ["minimum_exposed_floor"]=opening.Bounds.Position.Y,["natural_surface_opening"]=true,
                    ["overburden_metres"]=opening.Overburden,["unsupported_span_metres"]=opening.UnsupportedSpan,
                    ["roof_failure_ratio"]=opening.FailureRatio});
            }
        }
        internal IEnumerable<string> BuildSteps()
        {
            double min=double.PositiveInfinity,max=double.NegativeInfinity;
            var origin=(Vector2)cell*(float)g.REGION_METRES;
            for(int z=0;z<=4;z++)for(int x=0;x<=4;x++)
            {double h=H(origin+new Vector2(x,z)*(float)(g.REGION_METRES/4));if(!double.IsFinite(h))continue;min=Math.Min(min,h);max=Math.Max(max,h);}
            if(!double.IsFinite(min)||!double.IsFinite(max))yield break;
            float floor=(float)Low(min),top=(float)(max-g.minimum_roof-6);
            if(top-floor<20)yield break;
            var box=new Aabb(new Vector3(origin.X,floor,origin.Y),new Vector3((float)g.REGION_METRES,top-floor,(float)g.REGION_METRES));
            var timer=Stopwatch.StartNew();g.LastGenerationProfile=new D();
            using(var construction=new CaveErosionPlan.Construction(box,g.seed_id,
                Math.Clamp((int)(256+128*g.BranchDensity),192,512),Admit,H))
            {
                while(!construction.Advance()){timer.Stop();yield return "formation";timer.Start();}
                plan=construction.Result!;
            }
            g.LastGenerationProfile["formation_ms"]=timer.Elapsed.TotalMilliseconds;timer.Restart();
            Rejections=plan.RejectedVolumes;if(plan.Volumes.Count==0)yield break;
            // Metadata is a conservative geometric bound, not a measured air
            // or mesh percentile. Natural envelopes can intersect bedrock;
            // never report their clipped-away part as reachable world depth.
            Deepest=plan.Volumes.Min(v=>(double)v.Bounds.Position.Y)-CaveGeologicalSurface.AxisBound;
            if(g.max_depth<0)Deepest=Math.Max(g.max_depth,Deepest);
            TargetFloor=Deepest;
            using var field=new CaveField{maximum_depth=g.max_depth,minimum_roof=g.minimum_roof,height=g.height,
                GeologicalSeed=CaveGeologicalSurface.FoldSeed(g.seed_id),StratigraphyEnabled=true};
            foreach(var v in plan.Volumes)
            {
                if(!field.append_feature(v.A,v.B,new Vector2(v.Radius,v.Height),4,8) ||
                    !field.SetGeologicalSection(field.Begins.Count-1,v.Shape))yield break;
            }
            foreach(var v in plan.Remnants)if(!field.append_feature(v.A,v.B,new Vector2(v.Radius,v.Height),5,8))yield break;
            g.LastGenerationProfile["navigation_field_ms"]=timer.Elapsed.TotalMilliseconds;timer.Restart();
            foreach(string stage in CaveSurfaceWeathering.BuildSteps(plan,field,origin,(float)g.REGION_METRES,g.seed_id,H,
                p=>g.Water(p.X,p.Y),v=>Access(new D{["points"]=new[]{v.A,v.B},["half_width"]=v.Radius,
                    ["headroom"]=v.Height*2,["entrance"]=true}),value=>weathering=value)){timer.Stop();yield return stage;timer.Start();}
            foreach(var opening in weathering)foreach(var v in opening.Volumes)
                if(!field.append_feature(v.A,v.B,new Vector2(v.Radius,v.Height),7,8))yield break;
            g.LastGenerationProfile["surface_weathering_ms"]=timer.Elapsed.TotalMilliseconds;
            g.LastGenerationProfile["surface_weathering_openings"]=weathering.Count;timer.Restart();
            foreach(string stage in Landmarks(field)){timer.Stop();yield return stage;timer.Start();}g.LastGenerationProfile["landmarks_ms"]=timer.Elapsed.TotalMilliseconds;timer.Restart();
            foreach(string stage in Paths(field)){timer.Stop();yield return stage;timer.Start();}g.LastGenerationProfile["paths_ms"]=timer.Elapsed.TotalMilliseconds;timer.Restart();
            foreach(string stage in Mouths(field)){timer.Stop();yield return stage;timer.Start();}g.LastGenerationProfile["entrances_ms"]=timer.Elapsed.TotalMilliseconds;timer.Restart();
            MandatoryComponents();Serialize();g.LastGenerationProfile["metadata_ms"]=timer.Elapsed.TotalMilliseconds;
            g.LastGenerationProfile["volumes"]=plan.Volumes.Count;g.LastGenerationProfile["remnants"]=plan.Remnants.Count;
            g.LastGenerationProfile["hydraulic_exchange_volumes"]=plan.Transport.ExchangeVolumes;
            g.LastGenerationProfile["hydraulic_exchange_work"]=plan.Transport.ExchangeWork;
            g.LastGenerationProfile["landmarks"]=nodes.Count;g.LastGenerationProfile["paths"]=edges.Count;
            Failure="";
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

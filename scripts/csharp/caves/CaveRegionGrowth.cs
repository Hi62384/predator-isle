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
            // Caprock admission covers the full warped extent. The absolute
            // lower bed is an actual field/collision boundary, not another
            // caprock envelope: allow erosion to meet it while keeping its
            // hydraulic axis above the reserved floor. Reserving the full
            // deformation twice here prevented any cave reaching world Y=-1000.
            for(int i=0;i<3;i++)
            {
                var p=a.Lerp(b,i*.5f);var xz=Xz(p);
                foreach(var offset in new[]{Vector2.Zero,Vector2.Right,Vector2.Left,Vector2.Up,Vector2.Down,
                    new Vector2(.707107f,.707107f),new Vector2(-.707107f,.707107f),
                    new Vector2(.707107f,-.707107f),new Vector2(-.707107f,-.707107f)})
                {
                    double surface=H(xz+offset*(radius+pad));
                    if(!double.IsFinite(surface) ||
                       (g.max_depth<0?p.Y<Low(surface):p.Y-height-pad<Low(surface)) ||
                       p.Y+height+pad>surface-g.minimum_roof)return false;
                }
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
        private void Landmarks(CaveField field)
        {
            // A bounded sample of existing voids is enough for biome/access
            // metadata. The complete geological geometry is always retained.
            int count=Math.Min(84,plan.Volumes.Count);
            for(int ordinal=0;ordinal<count;ordinal++)
            {
                int index=ordinal*plan.Volumes.Count/count;
                var v=plan.Volumes[index];
                bool walking=CaveGeologicalNavigation.Anchor(field,v,(float)g.half_width,(float)g.headroom,out var floor);
                var node=Node(index,walking?floor:v.Center,false);
                node["walking_anchor"]=walking;landmarks.Add(index,node);nodes.Add(node);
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
        private void Paths(CaveField field)
        {
            var pairs=new List<(int A,int B,float Distance)>();var ids=landmarks.Keys.ToArray();
            for(int i=0;i<ids.Length;i++)for(int j=i+1;j<ids.Length;j++)
            {
                var a=landmarks[ids[i]];var b=landmarks[ids[j]];
                if(!Get(a,"walking_anchor",false).AsBool()||!Get(b,"walking_anchor",false).AsBool()||
                    plan.ComponentOf(ids[i])!=plan.ComponentOf(ids[j]))continue;
                float distance=a["point"].AsVector3().DistanceTo(b["point"].AsVector3());
                if(distance<190)pairs.Add((ids[i],ids[j],distance));
            }
            foreach(var pair in pairs.OrderBy(p=>p.Distance).ThenBy(p=>p.A).ThenBy(p=>p.B).Take(180))
            {
                var a=landmarks[pair.A];var b=landmarks[pair.B];
                var path=CaveGeologicalNavigation.Path(field,a["point"].AsVector3(),b["point"].AsVector3(),
                    (float)g.half_width,(float)g.headroom,g.maximum_grade);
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
        private void Mouths()
        {
            int cap=Math.Clamp(g.EntrancesPerRegion,1,24);
            int wanted=1+Math.Min(cap-1,(int)(Math.Pow(g.random(cell,391),2.6)*cap));
            var shallow=landmarks.Values.Where(n=>Get(n,"walking_anchor",false).AsBool()&&Number(n,"local_depth_m")<150)
                .OrderBy(n=>Number(n,"local_depth_m")).ThenBy(n=>n["id"].AsString(),StringComparer.Ordinal).Take(14).ToArray();
            foreach(var target in shallow)
            {
                var q=target["point"].AsVector3();var grain=CaveGeology.At(q,g.seed_id).Grain;
                double bearing=Math.Atan2(grain.Z,grain.X);
                bool found=false;
                foreach(float span in new[]{64f,112f,180f,280f,420f,600f})
                {
                    for(int turn=0;turn<8;turn++)
                    {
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
                           surface-lip>g.headroom*.75||floor<=q.Y+3||floor-q.Y>(span-g.flat_radius)*g.maximum_grade*.96)continue;
                        var mouth=new D{["id"]=FormattableString.Invariant($"{cell.X}:{cell.Y}:entrance:{entrances.Count}"),
                            ["point"]=new Vector3(p.X,(float)floor,p.Y),["level"]=-1,["surface_height"]=surface,
                            ["inward_direction"]=-direction,["mandatory"]=true};
                        var edge=g.route(mouth,target,new[]{p,p-direction*(span*.38f),Xz(q)},true);
                        if(edge.Count==0||!Access(edge)||!g.supported_join(edge,edges)){Rejections++;continue;}
                        edge["geological_path"]=true;nodes.Add(mouth);edges.Add(edge);entrances.Add(mouth["id"]);found=true;break;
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
                    ["parent"]=parent,["material_cell"]=v.Cell,["erosion"]=v.Erosion};
                if(v.Shape.Enabled)
                {
                    record["section_bed"]=v.Shape.BedNormal;record["section_fault"]=v.Shape.FaultNormal;
                    record["section_limits"]=v.Shape.Limits;record["section_aperture"]=v.Shape.Aperture;
                }
                return record;
            }
            foreach(var v in plan.Volumes)Volumes.Add(Record(v,4));
            foreach(var v in plan.Remnants)Remnants.Add(Record(v,5));
        }
        internal bool Build()
        {
            double min=double.PositiveInfinity,max=double.NegativeInfinity;
            var origin=(Vector2)cell*(float)g.REGION_METRES;
            for(int z=0;z<=4;z++)for(int x=0;x<=4;x++)
            {double h=H(origin+new Vector2(x,z)*(float)(g.REGION_METRES/4));if(!double.IsFinite(h))continue;min=Math.Min(min,h);max=Math.Max(max,h);}
            if(!double.IsFinite(min)||!double.IsFinite(max))return false;
            float floor=(float)Low(min),top=(float)(max-g.minimum_roof-6);
            if(top-floor<20)return false;
            var box=new Aabb(new Vector3(origin.X,floor,origin.Y),new Vector3((float)g.REGION_METRES,top-floor,(float)g.REGION_METRES));
            var timer=Stopwatch.StartNew();g.LastGenerationProfile=new D();
            plan=CaveErosionPlan.Build(box,g.seed_id,Math.Clamp((int)(256+128*g.BranchDensity),192,512),Admit);
            g.LastGenerationProfile["formation_ms"]=timer.Elapsed.TotalMilliseconds;timer.Restart();
            Rejections=plan.RejectedVolumes;if(plan.Volumes.Count==0)return false;
            // Metadata is a conservative geometric bound, not a measured air
            // or mesh percentile. Natural envelopes can intersect bedrock;
            // never report their clipped-away part as reachable world depth.
            Deepest=plan.Volumes.Min(v=>(double)v.Bounds.Position.Y)-CaveGeologicalSurface.AxisBound;
            if(g.max_depth<0)Deepest=Math.Max(g.max_depth,Deepest);
            TargetFloor=Deepest;
            using var field=new CaveField{maximum_depth=g.max_depth,minimum_roof=g.minimum_roof,height=g.height,
                GeologicalSeed=CaveGeologicalSurface.FoldSeed(g.seed_id)};
            foreach(var v in plan.Volumes)
            {
                if(!field.append_feature(v.A,v.B,new Vector2(v.Radius,v.Height),4,8) ||
                    !field.SetGeologicalSection(field.Begins.Count-1,v.Shape))return false;
            }
            foreach(var v in plan.Remnants)if(!field.append_feature(v.A,v.B,new Vector2(v.Radius,v.Height),5,8))return false;
            g.LastGenerationProfile["navigation_field_ms"]=timer.Elapsed.TotalMilliseconds;timer.Restart();
            Landmarks(field);g.LastGenerationProfile["landmarks_ms"]=timer.Elapsed.TotalMilliseconds;timer.Restart();
            Paths(field);g.LastGenerationProfile["paths_ms"]=timer.Elapsed.TotalMilliseconds;timer.Restart();
            Mouths();g.LastGenerationProfile["entrances_ms"]=timer.Elapsed.TotalMilliseconds;timer.Restart();
            MandatoryComponents();Serialize();g.LastGenerationProfile["metadata_ms"]=timer.Elapsed.TotalMilliseconds;
            g.LastGenerationProfile["volumes"]=plan.Volumes.Count;g.LastGenerationProfile["remnants"]=plan.Remnants.Count;
            g.LastGenerationProfile["landmarks"]=nodes.Count;g.LastGenerationProfile["paths"]=edges.Count;
            Failure="";return true;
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

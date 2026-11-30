using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

public partial class CaveNetwork
{
    // World-space erosion growth is optional geometry above an already
    // connected walking graph. No required traversal route is replaced.
    private readonly record struct ErosionBounds(Vector3 Low,Vector3 High,string Owner,bool Route,float Floor);
    private A GrowCavernComplexes(Vector2I cell,D region)
    {
        var result=new A();
        var rooms=Items(region,"nodes").Where(v=>Get(v.AsGodotDictionary(),"level",-1).AsInt32()>=0)
            .Select(v=>v.AsGodotDictionary()).ToArray();
        var edges=Items(region,"edges").Concat(Items(region,"pocket_passages")).Concat(Items(region,"fracture_passages"))
            .Select(v=>v.AsGodotDictionary()).ToArray();
        var obstacles=new List<ErosionBounds>();
        void AddRoom(D node)
        {
            var p=node["point"].AsVector3();float r=(float)Number(node,"chamber_radius")+3;
            float h=(float)Number(node,"chamber_height")+3;
            obstacles.Add(new ErosionBounds(p-new Vector3(r,2,r),p+new Vector3(r,h,r),node["id"].AsString(),false,p.Y));
        }
        foreach(var node in rooms)AddRoom(node);
        foreach(var item in Items(region,"pockets"))AddRoom(item.AsGodotDictionary());
        foreach(var item in Items(region,"pools"))
        {
            var pool=item.AsGodotDictionary();var p=pool["center"].AsVector3();float r=(float)Number(pool,"radius")+8;
            obstacles.Add(new ErosionBounds(p-new Vector3(r,10,r),p+new Vector3(r,18,r),"pool",false,p.Y));
        }
        foreach(var edge in edges)
        {
            var points=edge["points"].AsVector3Array();
            float width=(float)Number(edge,"admission_half_width",Number(edge,"half_width"))+3;
            float height=(float)Number(edge,"admission_headroom",Number(edge,"headroom"))+3;
            for(int i=1;i<points.Length;i++)
            {
                var p=points[i-1];var q=points[i];
                obstacles.Add(new ErosionBounds(p.Min(q)-new Vector3(width,2,width),
                    p.Max(q)+new Vector3(width,height,width),"",true,Math.Max(p.Y,q.Y)));
            }
        }
        foreach(var raw in Items(region,"geological_shafts"))
        {
            var sh=raw.AsGodotDictionary();var a=sh["start"].AsVector3();var b=sh["end"].AsVector3();float r=(float)Number(sh,"radius")+3;
            obstacles.Add(new ErosionBounds(a.Min(b)-Vector3.One*r,a.Max(b)+Vector3.One*r,sh["parent"].AsString(),false,a.Y-r));
        }
        var low=(Vector2)cell*(float)REGION_METRES+Vector2.One*80;
        var high=(Vector2)(cell+Vector2I.One)*(float)REGION_METRES-Vector2.One*80;
        var candidates=rooms.Where(n=>Number(n,"local_depth_m")>minimum_roof+headroom+3&&Number(n,"chamber_radius")>=16).ToList();
        // Geological erosion need not start at a graph room. Sample the actual
        // traversable route in world space and let favorable rock develop
        // broad connected voids along it. This breaks up long connections and
        // gives adjacent erosion fronts opportunities to merge. The graph is
        // still retained for mandatory traversal and biome ownership.
        var roomsById=rooms.ToDictionary(n=>n["id"].AsString());
        foreach(var edge in edges)
        {
            if(Get(edge,"entrance",false).AsBool())continue;
            string from=Get(edge,"from","").AsString(),to=Get(edge,"to","").AsString();
            if(!roomsById.TryGetValue(from,out var first)||!roomsById.TryGetValue(to,out var last))continue;
            var points=edge["points"].AsVector3Array();
            if(points.Length<8)continue;
            var parent=first["point"].AsVector3().Y<=last["point"].AsVector3().Y?first:last;
            Vector3 best=default;double bestScore=double.NegativeInfinity;
            // Avoid endpoint rooms; source positions are sampled from the
            // existing polyline, independent of mesh or chunk boundaries.
            for(int i=points.Length/4;i<points.Length*3/4;i+=Math.Max(1,points.Length/12))
            {
                var p=points[i];var rock=CaveGeology.At(p,seed_id);
                double score=rock.Dissolution*.7+rock.Fracture*.3;
                if(score>bestScore){bestScore=score;best=p;}
            }
            if(bestScore<.38)continue;
            // Lift the growth floor slightly into the route's existing air;
            // candidate validation still rejects cuts below other floors.
            best.Y+=1.5f;
            double terrain=Height(best.X,best.Z);
            if(!double.IsFinite(terrain)||terrain-best.Y<=minimum_roof+headroom+3)continue;
            candidates.Add(new D{["id"]=parent["id"],["point"]=best,["local_depth_m"]=terrain-best.Y,
                ["geological_seed"]=CaveGeology.Sample(best,seed_id+1913,73),["route_growth_source"]=true});
        }
        var eligible=candidates.OrderByDescending(n=>Number(n,"local_depth_m")*.0001+
            CaveGeology.Sample(n["point"].AsVector3(),seed_id+921,170)).ToArray();
        var regionalRock=CaveGeology.At(new Vector3((low.X+high.X)*.5f,-450,(low.Y+high.Y)*.5f),seed_id);
        int volumeBudget=24+(int)(regionalRock.Dissolution*72);
        for(int roomIndex=0;roomIndex<eligible.Length&&result.Count<volumeBudget;roomIndex++)
        {
            var room=eligible[roomIndex];var origin=room["point"].AsVector3();string id=room["id"].AsString();
            long salt=(long)(Number(room,"geological_seed")*2147483000);
            int draw=0;
            double Next()=>CaveGeology.Hash(cell.X*1536L+cell.Y, salt,++draw,seed_id);
            var frontier=new List<Vector3>{origin};
            int additions=0;
            var sourceRock=CaveGeology.At(origin,seed_id);
            int limit=5+(int)(sourceRock.Dissolution*18);
            float reach=(float)(74+sourceRock.Dissolution*260);
            bool Fits(Vector3 a,Vector3 b,float width,float height,int kind)
            {
                if(!CaveField.FitsSpatialIndex(a,b,new Vector2(width,height),kind,kind==0?8:0))return false;
                float margin=kind==0?CaveField.IndexPadding(new Vector2(width,height),kind,8):0;
                var lo=a.Min(b)-new Vector3(width+margin,kind==4?height:0,width+margin);
                var hi=a.Max(b)+new Vector3(width+margin,height+margin,width+margin);
                if(lo.Y<origin.Y-.01f||lo.X<low.X||hi.X>high.X||lo.Z<low.Y||hi.Z>high.Y)return false;
                foreach(var obstacle in obstacles)
                {
                    if(obstacle.Owner==id&&!obstacle.Route)continue;
                    if(lo.X>obstacle.High.X||hi.X<obstacle.Low.X||lo.Y>obstacle.High.Y||hi.Y<obstacle.Low.Y||lo.Z>obstacle.High.Z||hi.Z<obstacle.Low.Z)continue;
                    // Joining an existing level floor or hollowing its roof
                    // is safe; cutting under an unrelated walking floor is not.
                    if(obstacle.Route&&lo.Y>=obstacle.Floor-.1f)continue;
                    return false;
                }
                // Conservative footprint samples in both height frames.
                // The scalar field independently clips any remaining roof
                // or world-floor violation at extraction precision.
                for(int z=0;z<=2;z++)for(int x=0;x<=2;x++)
                {
                    double h=Height(Lerp(lo.X,hi.X,x*.5),Lerp(lo.Z,hi.Z,z*.5));
                    if(!double.IsFinite(h)||lo.Y<CaveDepthLimit.LowerFloor(h,max_depth,4)||hi.Y>h-minimum_roof-3)return false;
                }
                return true;
            }
            bool Add(Vector3 a,Vector3 b,float width,float height,int kind)
            {
                if(!Fits(a,b,width,height,kind))return false;
                result.Add(new D{["parent"]=id,["a"]=a,["b"]=b,["radius"]=width,["height"]=height,["kind"]=kind,["route_growth_source"]=Get(room,"route_growth_source",false),["growth_origin"]=origin});
                float margin=kind==0?CaveField.IndexPadding(new Vector2(width,height),kind,8):0;
                var lo=a.Min(b)-new Vector3(width+margin,kind==4?height:0,width+margin);
                var hi=a.Max(b)+new Vector3(width+margin,height+margin,width+margin);
                obstacles.Add(new ErosionBounds(lo,hi,id,false,lo.Y));
                return true;
            }
            // The frontier walks through a coherent erosion field. It can
            // split, reconnect, wrap around a resistant rock mass, or grow
            // outward as a broad chamber. No fixed angular station pattern.
            for(int attempt=0;attempt<limit*5&&additions<limit;attempt++)
            {
                var a=frontier[Math.Min(frontier.Count-1,(int)(Math.Pow(Next(),.62)*frontier.Count))];
                if(result.Count>=volumeBudget)break;
                var rock=CaveGeology.At(a,seed_id);
                double angle=Math.Atan2(rock.Grain.Z,rock.Grain.X)+(Next()<.5?0:Math.PI);
                angle+=(Next()-.5)*Math.Tau*(1-rock.Fracture*.8);
                float span=(float)(15+rock.Discharge*42+Next()*10);
                var b=a+new Vector3((float)Math.Cos(angle)*span,
                    (float)(rock.Grain.Y*span*.36),(float)Math.Sin(angle)*span);
                // The protected parent floor remains intact while a lobe can
                // follow descending bedding back toward that level.
                b.Y=Math.Max(origin.Y,b.Y);
                if(Xz(b-origin).Length()>reach||frontier.Any(p=>p.DistanceTo(b)<12))continue;
                var nextRock=CaveGeology.At(b,seed_id);
                if(nextRock.Dissolution<.12&&additions>1)continue;
                float width=(float)(7+Math.Pow((rock.Dissolution+nextRock.Dissolution)*.5,1.25)*87);
                float height=(float)(10+nextRock.Fracture*13+Math.Pow(nextRock.Bedding,2)*66);
                if(!Add(a,b,width,height,0))continue;
                frontier.Add(b);additions++;
                // A second 3-D growth direction can form raised shelves,
                // chasms and tall irregular ceilings while retaining rock
                // between independently eroded lobes.
                if(result.Count<volumeBudget&&Next()<rock.Fracture)
                {
                    float vertical=(float)(6+Next()*8);
                    var start=a.Lerp(b,.55f)+Vector3.Up*(height*.42f+vertical*.25f);
                    var end=b+new Vector3((float)Math.Cos(angle+.8)*10,(float)(9+Next()*22),(float)Math.Sin(angle+.8)*10);
                    end.Y+=start.Y-b.Y;
                    Add(start,end,Math.Min(13,width*.77f),vertical,4);
                }
            }
        }
        return result;
    }
}

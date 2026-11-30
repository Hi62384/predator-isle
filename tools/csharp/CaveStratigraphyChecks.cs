using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PredatorIsle.Caves;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CaveStratigraphyChecks
{
    internal static D Run(Action<bool,string> require)
    {
        int solid=0,soluble=0,breakthrough=0,retainedBeds=0,samples=0;
        var points=new List<(Vector3 Point,uint Seed,float Distance)>();
        var bedGrades=new List<float>();
        foreach(long sourceSeed in new long[]{17,73921,178650,283379,388108,132837763,209475,0x123456789abL})
        {
            uint seed=CaveStratigraphy.FoldSeed(sourceSeed);
            for(int i=0;i<512;i++)
            {
                var p=new Vector3((float)(CaveGeology.Hash(i,1,2,sourceSeed)-.5)*12288,
                    (float)CaveGeology.Hash(i,3,5,sourceSeed)*3500-1250,
                    (float)(CaveGeology.Hash(i,7,11,sourceSeed)-.5)*12288);
                var material=CaveStratigraphy.At(p,seed);float d=CaveStratigraphy.RetainedDistance(p,seed);
                require(float.IsFinite(d)&&d>=-32&&d<=18,"World material violated its finite scalar bounds");
                require(d==material.RetainedDistance,"Formation composition and retained geometry use different material scalars");
                require(material.Normal.Y>0&&Math.Abs(material.Normal.LengthSquared()-1)<.00001&&
                    material.Cementation is >=0 and <=1&&material.Fracture is >=0 and <=1,
                    "Invalid world bedding normal or material mixture");
                var dx=Vector3.Right*.5f;var dz=Vector3.Back*.5f;
                float gx=CaveStratigraphy.At(p+dx,seed).Coordinate-CaveStratigraphy.At(p-dx,seed).Coordinate;
                float gz=CaveStratigraphy.At(p+dz,seed).Coordinate-CaveStratigraphy.At(p-dz,seed).Coordinate;
                var numerical=new Vector3(gx,1,gz).Normalized();
                require(numerical.Dot(material.Normal)>.99999f,
                    "Bedding normal does not follow the actual world stratigraphic coordinate");
                foreach(var delta in new[]{new Vector3(.17f,-.23f,.11f),new Vector3(3.17f,-2.31f,1.89f)})
                    require(Math.Abs(CaveStratigraphy.RetainedDistance(p+delta,seed)-d)<=delta.Length()+.002,
                        "World retained material violates the conservative distance gradient bound");
                if(d>1)solid++;if(d<-1)soluble++;
                if(material.BedDistance>1&&d<-1)breakthrough++;
                if(material.BedDistance>1&&d>1)retainedBeds++;
                bedGrades.Add(new Vector2(material.Normal.X,material.Normal.Z).Length()/material.Normal.Y);
                points.Add((p,seed,d));samples++;
            }
        }
        Parallel.For(0,points.Count,i=>
        {
            var p=points[points.Count-i-1];
            if(CaveStratigraphy.RetainedDistance(p.Point,p.Seed)!=p.Distance)
                throw new InvalidOperationException("World stratigraphy changes with sample order or worker scheduling");
        });
        require(solid>100&&soluble>100&&retainedBeds>100&&breakthrough>20,
            "World materials omit either resistant beds, soluble host rock or independent fracture breakthroughs");

        int floors=0,gentleFloors=0;var intervals=new List<float>();
        foreach(long sourceSeed in new long[]{17,73921,283379,388108})
        for(int column=0;column<4;column++)
        {
            uint seed=CaveStratigraphy.FoldSeed(sourceSeed);
            var xz=new Vector2((float)(CaveGeology.Hash(column,17,2,sourceSeed)-.5)*12288,
                (float)(CaveGeology.Hash(column,19,7,sourceSeed)-.5)*12288);
            float old=CaveStratigraphy.RetainedDistance(new Vector3(xz.X,-1250,xz.Y),seed),previousFloor=float.NaN;
            for(float y=-1248;y<=2250;y+=2)
            {
                float value=CaveStratigraphy.RetainedDistance(new Vector3(xz.X,y,xz.Y),seed);
                if(old>=0&&value<0)
                {
                    float low=y-2,high=y;
                    for(int refine=0;refine<14;refine++)
                    {float mid=(low+high)*.5f;if(CaveStratigraphy.RetainedDistance(new Vector3(xz.X,mid,xz.Y),seed)>=0)low=mid;else high=mid;}
                    var floor=new Vector3(xz.X,high,xz.Y);
                    float x=(CaveStratigraphy.RetainedDistance(floor+Vector3.Right*.5f,seed)-
                        CaveStratigraphy.RetainedDistance(floor-Vector3.Right*.5f,seed));
                    float z=(CaveStratigraphy.RetainedDistance(floor+Vector3.Back*.5f,seed)-
                        CaveStratigraphy.RetainedDistance(floor-Vector3.Back*.5f,seed));
                    float vertical=CaveStratigraphy.RetainedDistance(floor+Vector3.Up*.5f,seed)-
                        CaveStratigraphy.RetainedDistance(floor-Vector3.Up*.5f,seed);
                    if(vertical<-.01f&&new Vector2(x,z).Length()/-vertical<.2f)gentleFloors++;
                    if(float.IsFinite(previousFloor))intervals.Add(high-previousFloor);
                    previousFloor=high;floors++;
                }
                old=value;
            }
        }
        require(floors>40&&gentleFloors>floors*.55,
            "World strata do not provide spatially coherent gentle material surfaces");
        require(intervals.Count>20&&intervals.Max()-intervals.Min()>16&&
            intervals.Count(v=>Math.Abs(v-64)>8)>intervals.Count*.4,
            "Seeded stratigraphic intervals repeat a uniform vertical layer spacing");
        bedGrades.Sort();intervals.Sort();
        return new D{["samples"]=samples,["retained_rock_samples"]=solid,["soluble_samples"]=soluble,
            ["fracture_breakthrough_samples"]=breakthrough,["retained_bed_samples"]=retainedBeds,
            ["material_floors"]=floors,["gentle_material_floors"]=gentleFloors,
            ["bed_normal_grade_median"]=bedGrades[bedGrades.Count/2],
            ["stratum_spacing_minimum"]=intervals[0],["stratum_spacing_median"]=intervals[intervals.Count/2],
            ["stratum_spacing_maximum"]=intervals[^1]};
    }
}

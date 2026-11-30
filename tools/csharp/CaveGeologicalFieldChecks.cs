using Godot;
using System;
using System.Linq;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CaveGeologicalFieldChecks
{
    internal static void Run(Action<bool,string> require)
    {
        var surface=Callable.From<double,double,double>((x,z)=>120);
        var region=new D{["valid"]=true,["id"]=Vector2I.Zero,["geology_first"]=true,["geological_seed"]=-73921L,
            ["nodes"]=new A(),["edges"]=new A(),["geological_volumes"]=new A{
                new D{["a"]=new Vector3(-24,-100,-20),["b"]=new Vector3(48,-88,32),["radius"]=38f,["height"]=27f,["kind"]=4,
                    ["section_bed"]=new Vector3(.1f,1,.2f).Normalized(),["section_fault"]=new Vector3(1,.1f,-.2f).Normalized(),
                    ["section_limits"]=new Vector4(1.05f,.55f,.7f,1.2f),["section_aperture"]=new Vector2(.46f,1)}},
            ["geological_remnants"]=new A{
                new D{["a"]=new Vector3(7,-116,5),["b"]=new Vector3(14,-76,9),["radius"]=8f,["height"]=10f,["kind"]=5}}};
        using var field=new CaveField{maximum_depth=-1000,minimum_roof=10};
        require(field.compile(new A{region},surface),"Geological CSG fixture did not compile");
        var all=Enumerable.Range(0,field.Begins.Count).ToArray();int rock=0,air=0;
        for(int z=-76;z<=84;z+=4)for(int y=-150;y<=-50;y+=4)for(int x=-84;x<=104;x+=4)
        {
            var p=new Vector3(x,y,z);double indexed=field.sample(p),full=field.evaluate(p,all);
            require(double.IsFinite(indexed)&&Math.Abs(indexed-full)<.000001,"Geological spatial pruning changed field at "+p+": "+indexed+" / "+full);
            require(field.SampleWithController(p,out _)==indexed,"Controller telemetry changed geological scalar geometry");
            bool? certified=CaveFieldEvaluation.CertifySign(field,p,120);
            require(!certified.HasValue || certified.Value==(indexed<0),"Geological interval sign disagreed with canonical CSG at "+p);
            var warp=CaveGeologicalSurface.Warp(p,field.GeologicalSeed)-p;
            var mature=CaveGeologicalSurface.Warp(p,field.GeologicalSeed,true)-p;
            require(Math.Abs(mature.X)<=CaveGeologicalSurface.AxisBound && Math.Abs(mature.Y)<=CaveGeologicalSurface.AxisBound &&
                Math.Abs(mature.Z)<=CaveGeologicalSurface.AxisBound && mature.Length()<=CaveGeologicalSurface.DistanceBound,
                "Stratified erosion relief exceeded the existing spatial/GPU proof");
            require(Math.Abs(warp.X)<=CaveGeologicalSurface.AxisBound && Math.Abs(warp.Y)<=CaveGeologicalSurface.AxisBound &&
                Math.Abs(warp.Z)<=CaveGeologicalSurface.AxisBound,"Geological deformation exceeded conservative bounds");
            if(indexed<0)air++;
            if(field.evaluate(p,new[]{0})<-.1 && indexed>.1)rock++;
            if(Math.Abs(indexed)<1)require(field.normal(p).IsFinite(),"Geological normal was non-finite");
        }
        require(rock>20&&air>100,"Subtractive lithology did not retain measurable rock in the actual void");
        using var shared=new CaveField{maximum_depth=-1000,minimum_roof=10};
        shared.AdoptGeometry(field.ShareGeometry(),surface);
        require(shared.GeologicalSeed==field.GeologicalSeed,"Compiled cache lost its deformation seed");
        require(shared.GeologicalSections.SequenceEqual(field.GeologicalSections)&&shared.GeologicalSections[0].Enabled,
            "Compiled cache lost asymmetric material-section constraints");
        require(!shared.SetGeologicalSection(0,new CaveErosionPlan.CrossSection(Vector3.Inf,Vector3.Right,Vector4.One)),
            "Non-finite material-section normal accepted");
        foreach(var aperture in new[]{new Vector2(.1f,1),new Vector2(1,1.1f),new Vector2(.6f,.9f),Vector2.Inf})
            require(!shared.SetGeologicalSection(0,new CaveErosionPlan.CrossSection(Vector3.Up,Vector3.Right,Vector4.One,aperture)),
                "Invalid or unnormalized hydraulic aperture accepted");
        require(shared.GeologicalSections[0].Aperture==new Vector2(.46f,1),"Compiler/cache lost hydraulic endpoint apertures");
        for(int i=0;i<300;i++)
        {
            var p=new Vector3(i*.37f-40,-140+i%80,i*.23f-30);
            require(shared.sample(p)==field.sample(p),"Shared compiled geological field changed geometry");
        }
        var withoutRock=region.Duplicate(true);withoutRock["geological_remnants"]=new A();
        require(shared.compile(new A{withoutRock},surface),"Detached CSG field did not compile");
        require(field.Kinds.Contains(5)&&!shared.Kinds.Contains(5),"Copy-on-write mutation changed cached geological geometry");
        var otherSeed=region.Duplicate(true);otherSeed["geological_seed"]=73921L;
        require(!shared.compile(new A{region,otherSeed},surface)&&shared.Begins.Count==0,"Mixed world seeds produced discovery-order-dependent geometry");

        var excavated=region.Duplicate(true);
        var anchor=new D{["id"]="colony-anchor",["point"]=new Vector3(200,-100,0),["level"]=1,
            ["geological_anchor"]=true,["chamber_radius"]=20d,["chamber_height"]=18d};
        excavated["nodes"]=new A{anchor};
        require(shared.compile(new A{excavated},surface)&&shared.sample(new Vector3(200,-95,0))>0,
            "Metadata landmark unexpectedly carved a room");
        anchor["biome_excavation"]=true;
        require(shared.compile(new A{excavated},surface)&&shared.sample(new Vector3(200,-95,0))<0,
            "Explicit insect/hive excavation was discarded with navigation metadata");

        using var supported=new CaveField{maximum_depth=-1000,minimum_roof=10,height=surface};
        supported.GeologicalSeed=field.GeologicalSeed;
        require(supported.append_feature(new Vector3(0,-110,0),new Vector3(80,-110,0),new Vector2(30,25),4,8),"Support void fixture rejected");
        require(supported.append_feature(new Vector3(10,-128,0),new Vector3(70,-128,0),new Vector2(4,8),6,0),"Protected path fixture rejected");
        for(int x=14;x<68;x+=3)for(int z=-3;z<=3;z++)
        {
            var p=new Vector3(x,-128,z);
            require(supported.sample(p+Vector3.Up*.3f)<0,"Narrow protected path lost walking clearance");
            require(supported.sample(p-Vector3.Up*.3f)>0,"Geological union undercut protected floor");
        }
        require(supported.sample(new Vector3(40,-128,14))<0,"Protected floor flattened the surrounding cavern");
        require(!supported.append_feature(Vector3.Zero,Vector3.Zero,Vector2.One,255),"Unknown CSG primitive kind accepted");
        CheckFilletInvariance(require);
        CheckImpermeableBed(require);
        CheckMixedSignProofs(require);
    }

    private static void CheckMixedSignProofs(Action<bool,string> require)
    {
        int sampled=0,certified=0,air=0,solid=0;
        foreach(float elevation in new[]{-985f,-100f,95f})
        for(int style=0;style<16;style++)
        {
            var origin=new Vector3(0,elevation,0);
            using var field=new PortalCaveField{maximum_depth=-1000,minimum_roof=10,opening_rock_cover=6,
                height=Callable.From<double,double,double>((x,z)=>120),
                top_height=Callable.From<double,double,double>((x,z)=>120),
                include_surface_air=style%2==1,RoundEntrance=true};
            field.GeologicalSeed=CaveGeologicalSurface.FoldSeed(104746+style*997);
            require(field.append_feature(origin+new Vector3(-24,-5,-20),origin+new Vector3(24,8,20),new Vector2(30,24),4,8),"Mixed sign void rejected");
            require(field.SetGeologicalSection(0,new CaveErosionPlan.CrossSection(new Vector3(.1f,1,.2f).Normalized(),
                new Vector3(1,.2f,-.1f).Normalized(),new Vector4(.8f,.55f,.6f,1.1f),new Vector2(.48f,1))),"Mixed sign material faces rejected");
            require(field.append_feature(origin+new Vector3(-4,-20,2),origin+new Vector3(5,24,-3),new Vector2(5,7),5,8),"Mixed sign remnant rejected");
            require(field.append_feature(origin+new Vector3(-27,-12,5),origin+new Vector3(28,-7,5),new Vector2(4,8),6,0),"Mixed sign support rejected");
            require(field.append_feature(origin+Vector3.Down*10,origin+Vector3.Down*10,new Vector2(22,20),2,style),"Mixed sign chamber rejected");
            require(field.append_feature(origin+new Vector3(-30,-12,-15),origin+new Vector3(30,-9,15),new Vector2(8,14),1,style),"Mixed sign opening rejected");
            if(style==5)field.floor_relief["fixture"]=1d;
            for(int z=-40;z<=40;z+=5)for(int y=-40;y<=40;y+=5)for(int x=-40;x<=40;x+=5)
            {
                var point=origin+new Vector3(x,y,z);double actual=field.sample(point);sampled++;
                bool? sign=CaveFieldEvaluation.CertifySign(field,point,120,field.include_surface_air?120:null);
                require(!sign.HasValue||sign.Value==(actual<0),$"Mixed geometric sign proof changed topology at {point}, style {style}, scalar {actual}");
                if(!sign.HasValue)continue;certified++;if(sign.Value)air++;else solid++;
            }
        }
        require(certified>sampled/8&&air>100&&solid>100,"Mixed CSG proof cannot save useful GPU/CPU field work");
        GD.Print($"Mixed geological sign proofs: {certified}/{sampled} certified, {air} air and {solid} rock; every proof matched the canonical field");
    }

    private static void CheckImpermeableBed(Action<bool,string> require)
    {
        int residual=0,windows=0;float minimum=float.PositiveInfinity,maximum=0;
        foreach(long seed in new[]{17L,73921L,104746L,209475L})
        {
            uint folded=CaveGeologicalSurface.FoldSeed(seed);
            for(int z=-1536;z<=1536;z+=48)for(int x=-1536;x<=1536;x+=48)
            {
                var p=new Vector3(x,-1000,z);
                float thickness=CaveGeologicalSurface.BasalThickness(p,-1000,folded);
                require(float.IsFinite(thickness)&&thickness>=0&&thickness<=CaveGeologicalSurface.MaximumBasalThickness,
                    "Impermeable bed exceeded its conservative thickness bound");
                require(thickness==CaveGeologicalSurface.BasalThickness(p+Vector3.Up*47,-1000,folded),
                    "Basal material changed when evaluated at a different height in the same column");
                minimum=Math.Min(minimum,thickness);maximum=Math.Max(maximum,thickness);
                if(thickness==0)windows++;if(thickness>2)residual++;
            }
        }
        require(windows>100&&residual>100&&minimum==0&&maximum>6,
            "Basal geology did not retain uneven rock and naturally eroded absolute-floor windows");
        using var field=new CaveField{maximum_depth=-1000,minimum_roof=10,
            height=Callable.From<double,double,double>((x,z)=>500)};
        field.GeologicalSeed=CaveGeologicalSurface.FoldSeed(209475);
        require(field.append_feature(new Vector3(-100,-990,0),new Vector3(100,-990,0),new Vector2(100,60),4,8),
            "Deep basal field fixture rejected");
        var all=new[]{0};int floorAir=0,bedRock=0;
        for(int z=-60;z<=60;z+=6)for(int x=-80;x<=80;x+=4)
        {
            var basePoint=new Vector3(x,-1000,z);
            float bed=CaveGeologicalSurface.BasalThickness(basePoint,-1000,field.GeologicalSeed);
            foreach(float offset in new[]{-.2f,0f,.2f,1f,4f,9f,18f,22f})
            {
                var point=basePoint+Vector3.Up*offset;double actual=field.sample(point);
                require(actual==field.evaluate(point,all),"Spatial pruning omitted basal rock");
                bool? sign=CaveFieldEvaluation.CertifySign(field,point,500);
                require(!sign.HasValue||sign.Value==(actual<0),"Basal sign proof disagreed with actual terrain");
                if(offset<0)require(actual>=0,"Basal window breached absolute Y=-1000");
                if(offset==0&&bed>.15f)require(actual>0,"Basal rock acquired a spurious zero inside retained material");
                if(offset>0&&offset<bed-.15f){require(actual>0,"Impermeable bed did not retain collision rock");bedRock++;}
                if(offset>bed+.15f&&offset<18&&actual<0)floorAir++;
            }
        }
        require(bedRock>100&&floorAir>100,"Deep field did not expose real rock/air across the uneven basal surface");
    }

    private static void CheckFilletInvariance(Action<bool,string> require)
    {
        using var field=CaveMeshIntegrityChecks.Fixture();
        using var reversed=new CaveField{maximum_depth=-1000,minimum_roof=10,
            height=Callable.From<double,double,double>((x,z)=>1000)};
        reversed.GeologicalSeed=field.GeologicalSeed;
        for(int i=field.Begins.Count-1;i>=0;i--)
        {
            require(reversed.append_feature(field.Begins[i],field.Ends[i],field.Dimensions[i],field.Kinds[i],field.Styles[i]),
                "Reversed geological blend fixture exceeded bounded index");
            require(reversed.SetGeologicalSection(reversed.Begins.Count-1,field.GeologicalSections[i]),
                "Reversed geological blend fixture lost material section");
        }
        var all=Enumerable.Range(0,field.Begins.Count).ToArray();
        var backwards=all.Reverse().ToArray();
        for(int i=0;i<24000;i++)
        {
            float Unit(int salt)=>(float)((CaveGeometryMetrics.Rank(i,salt,17,1937)>>11)*(1.0/(1UL<<53)));
            var p=new Vector3(-10770+Unit(1)*280,-710+Unit(2)*260,8860+Unit(3)*290);
            // Include both sides of exact spatial-bin boundaries; a fillet's
            // second contributor must not disappear when a bin changes.
            if(i>=12000){int axis=i%3;p[axis]=MathF.Round(p[axis]/16)*16+(i%2==0?.001f:-.001f);}
            double indexed=field.sample(p),full=field.evaluate(p,all);
            require(double.IsFinite(indexed)&&indexed>=-CaveField.Far&&indexed<=CaveField.Far,
                "Natural CSG exceeded its finite signed-distance band at "+p);
            require(indexed==full,"Fillet spatial index omitted a contributing volume/remnant at "+p+": "+indexed+" / "+full);
            require(full==field.evaluate(p,backwards)&&full==reversed.sample(p),
                "Nearest-two geological fillet depends on compilation/evaluation order at "+p);
            require(indexed==field.SampleWithController(p,out _),"Fillet controller changed canonical scalar");
            bool? sign=CaveFieldEvaluation.CertifySign(field,p,1000);
            require(!sign.HasValue||sign.Value==(indexed<0),"Fillet sign interval skipped a real surface at "+p);
        }
    }
}

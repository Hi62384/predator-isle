using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using PredatorIsle.Blobs;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Bounded planning and field checks; no mesh extraction or rendered fixtures.</summary>
internal static class BlobAnatomyChecks
{
    internal static void Run(Action<bool,string> require)
    {
        using var blueprint=new BlobBlueprint();
        using var defaults=new D();
        var architectures=new HashSet<int>();
        for(int seed=0;seed<64;seed++)
        {
            using var dna=blueprint.plan(seed,"auto",defaults);
            using var repeat=blueprint.plan(seed,"auto",defaults);
            int architecture=dna["growth_architecture"].AsInt32();
            double exposure=dna["anatomy_exposure"].AsDouble();
            architectures.Add(architecture);
            require(dna["amorphous_body"].AsBool()&&architecture is >=0 and <4,
                "Automatic body planning did not select a bounded amorphous architecture");
            require(exposure is >=0 and <=1&&architecture==repeat["growth_architecture"].AsInt32()&&
                    exposure==repeat["anatomy_exposure"].AsDouble(),
                "Anatomical exposure or architecture is not deterministic");
        }
        require(architectures.Count==4,"The default population lost a growth architecture");
        var consecutive=new int[96];
        for(int seed=0;seed<consecutive.Length;seed++)
        {
            using var dna=blueprint.plan(seed,"auto",defaults);consecutive[seed]=dna["growth_architecture"].AsInt32();
        }
        for(int first=0;first<=consecutive.Length-16;first+=8)
        {
            var local=new HashSet<int>();for(int seed=first;seed<first+16;seed++)local.Add(consecutive[seed]);
            require(local.Count>=3,"Adjacent seeds collapse to one or two body architectures");
        }
        var reviewArchitectures=new HashSet<int>();for(int seed=23;seed<=32;seed++)reviewArchitectures.Add(consecutive[seed]);
        require(reviewArchitectures.Count>=3,"The reviewed seed23–32 population lost structural diversity");
        foreach(var value in blueprint.PROFILES)
        {
            using var options=new D{["profile"]=value};
            using var dna=blueprint.plan(31,"auto",options);
            require(!dna["reference_growth"].AsBool()&&!dna["amorphous_body"].AsBool()&&
                    dna["profile"].AsString()==value.AsString()&&dna["anatomy_exposure"].AsDouble()==1,
                "An explicit biological profile was replaced by automatic composition");
        }
        foreach(var value in blueprint.PLANS)
        {
            using var options=new D{["body_plan"]=value};
            using var dna=blueprint.plan(31,"auto",options);
            require(!dna["amorphous_body"].AsBool()&&dna["body_plan"].AsString()==value.AsString(),
                "An explicit body plan was replaced by automatic composition");
        }
        using(var roll=blueprint.plan(31,"roll",defaults))
            require(!roll["amorphous_body"].AsBool()&&roll["locomotion"].AsString()=="roll",
                "Explicit rolling morphology was changed");
        using(var basePlan=blueprint.plan(31,"auto",defaults))
        using(var scaled=blueprint.plan(31,"auto",new D{["width"]=2.0,["height"]=2.0,["length"]=2.0}))
            require((scaled["core_radii"].AsVector3()-basePlan["core_radii"].AsVector3()*2).Length()<.0001f,
                "Automatic body composition overrides the user's dimensions");

        foreach(string mode in new[]{"vine","multicontact","limb","creep"})
        {
            using var controls=new D{["tentacles"]=0.0,["limbs"]=0.0};
            using var dna=blueprint.plan(31,mode,controls);
            var weights=dna["weights"].AsGodotDictionary();
            require(weights["tendril"].AsDouble()==0&&weights["limb"].AsDouble()==0,
                "A locomotion floor silently re-enabled a disabled anatomical family");
            using var pipeline=Grow(31,mode,controls);
            require(Count(pipeline,"major_vine","muscular_limb","jointed_limb","vestigial_limb","gripping_palm","gripping_digit")==0,
                "Zero limb/tentacle controls still generated primary extremities");
        }
        int palms=0,arms=0,faces=0,multipleFaces=0;
        for(int seed=1;seed<=12;seed++)
        {
            using var pipeline=Grow(seed,"auto",defaults);
            int count=Count(pipeline,"gripping_palm");if(count>0)palms++;
            arms+=Count(pipeline,"vestigial_limb");
            int facial=Count(pipeline,"embedded_face");if(facial>0)faces++;if(facial>1)multipleFaces++;
            require(Count(pipeline,"porous_mantle") is >=3 and <=4,
                "Automatic growth lost its distributed porous tissue regions");
            foreach(var value in pipeline.features)
            {
                var feature=value.AsGodotDictionary();if(feature["feature_type"].AsString()!="embedded_face")continue;
                var radius=feature["radii"].AsVector3();
                require(radius.Z<pipeline.dna["size"].AsDouble()*.23&&radius.X<pipeline.dna["size"].AsDouble()*.53,
                    "An automatic face again dominates the body silhouette");
            }
            if(pipeline.dna["locomotion"].AsString()=="limb")
                require(Count(pipeline,"muscular_limb","jointed_limb")>=2,
                    "Automatic limb locomotion lost its active support chains");
        }
        require(palms<=6&&arms<=6,"Recognizable hands and accessory arms dominate the default population");
        require(faces<=6&&multipleFaces<=2,"Large facial compositions dominate the default population");
        var mawStyles=new HashSet<int>();
        using(var controls=new D{["faces"]=2.0})for(int seed=22;seed<=29;seed++)
        {
            using var pipeline=Grow(seed,"auto",controls);
            require(Count(pipeline,"embedded_face")>=3,"A high face control cannot request recognizable facial anatomy");
            foreach(var value in pipeline.features)
            {
                var feature=value.AsGodotDictionary();if(feature["feature_type"].AsString()=="embedded_face")mawStyles.Add(feature["face_style"].AsInt32());
            }
        }
        require(mawStyles.Contains(4)&&mawStyles.Contains(5),"High-face controlled anatomy lost a nonhuman mouth variant");
        using(var controls=new D{["profile"]="smooth_mimic",["faces"]=1.0})
        using(var pipeline=Grow(22,"contractile",controls))
        {
            require(Count(pipeline,"embedded_face")>=2,"Explicit face-profile capability was suppressed");
            foreach(var value in pipeline.features)
            {
                var feature=value.AsGodotDictionary();if(feature["feature_type"].AsString()=="embedded_face")
                    require(!feature["assimilated_face"].AsBool(),"An explicit face profile inherited automatic face suppression");
            }
        }
        using(var pipeline=Grow(31,"limb",defaults))
            require(Count(pipeline,"muscular_limb","jointed_limb")>=2,
                "Explicit limb locomotion lost its active support chains");
        CheckCanopyClearance(require);
        CheckFoldField(blueprint,require);
    }

    private static BlobOrganismPipeline Grow(long seed,string mode,D options)
    {
        var pipeline=new BlobOrganismPipeline();
        using var blueprint=new BlobBlueprint();
        pipeline.dna=blueprint.plan(seed,mode,options);
        pipeline.rng.Seed=("blob_anatomy_v2:"+seed.ToString(CultureInfo.InvariantCulture)).Hash();
        var growth=new BlobAnatomicalGrowth(pipeline);
        growth.Blockout();growth.Development();growth.Primary();
        return pipeline;
    }

    private static int Count(BlobOrganismPipeline pipeline,params string[] kinds)
    {
        int count=0;
        foreach(var value in pipeline.features)
            if(Array.IndexOf(kinds,value.AsGodotDictionary()["feature_type"].AsString())>=0)count++;
        return count;
    }

    private static void CheckCanopyClearance(Action<bool,string> require)
    {
        string[] tissues={"flesh","sac","sponge","root","face","membrane","belly","leg","cavity","cartilage","vein","eye","mouth"};
        int fenestrations=0;
        foreach(int seed in new[]{23,26,28})
        {
            using var pipeline=Grow(seed,"auto",new D());
            var growth=new BlobAnatomicalGrowth(pipeline);
            growth.Integrate();growth.Detail();growth.Additional();growth.PrepareIntegrated();
            var dna=pipeline.dna;float unit=dna["size"].AsSingle();
            require(dna["canopy_raised"].AsBool(),"The raised architecture fixture became a solid heap");
            var field=new BlobVisualField(pipeline.features,dna,tissues,unit*.075f,true);
            var core=pipeline.features[0].AsGodotDictionary()["center"].AsVector3();
            float coreDistance=field.Evaluate(core);
            require(coreDistance<-.025f*unit,coreDistance<-.025f*unit?"":
                $"Seed {seed} canopy clearances removed the supporting overhead mass: normalized field={coreDistance/unit:F6}, fenestrations={Count(pipeline,"canopy_fenestration")}; {DescribeCutters(pipeline,field,core,unit)}");
            foreach(var pore in field.All)if(pore.Kind=="lattice_opening")
                require(pore.Distance(core)>=unit*.059f,$"Seed {seed} late pore {pore.Id} reaches the protected core");
            var corridors=dna["canopy_corridors"].AsGodotArray();
            require(corridors.Count is >=1 and <=4,"Raised morphology exceeded its bounded corridor budget");
            require(Count(pipeline,"hanging_tissue")<=12,"Curtain tissue exceeded the existing fringe budget");
            foreach(var value in corridors)
            {
                var corridor=value.AsGodotDictionary();var center=corridor["center"].AsVector3();var axis=corridor["direction"].AsVector3();
                var side=Vector3.Up.Cross(axis).Normalized();float length=corridor["length"].AsSingle(),width=corridor["width"].AsSingle();
                require(center.IsFinite()&&axis.IsFinite()&&side.LengthSquared()>.9f&&float.IsFinite(length)&&float.IsFinite(width)&&width>0&&length>width,
                    "An architectural passage has invalid dimensions or direction");
                for(int i=0;i<=24;i++)foreach(float offset in new[]{-.24f,0,.24f})
                {
                    var point=center+axis*((i/24f*2-1)*length*.90f)+side*width*offset;
                    float distance=field.Evaluate(point);
                    require(distance>.003f*unit,$"Seed {seed} passage {corridor["feature_id"]} ({corridor["kind"]}) was refilled: normalized field={distance/unit:F6}, station={i}, offset={offset:F2}");
                }
                if(corridor["kind"].AsString()=="fenestration")
                {
                    fenestrations++;
                    var host=pipeline.features[corridor["host_id"].AsInt32()].AsGodotDictionary();
                    float cell=corridor["draft_cell"].AsSingle();
                    require(pipeline._distance(center,host)<-.01f*unit&&corridor["precut_depth"].AsSingle()>=cell*.60f,
                        "A fenestration was placed in empty space instead of thick curtain tissue");
                    require(width>=cell*2&&corridor["height"].AsSingle()>=cell*2,
                        "A canopy opening is too small for the draft extraction grid");
                    int intact=0;foreach(var probe in corridor["rim_probes"].AsGodotArray())
                        if(field.Evaluate(probe.AsVector3())<-.003f*unit)intact++;
                    require(intact>=3,$"Seed {seed} fenestration {corridor["feature_id"]} removed its surrounding tissue bridges: surviving probes={intact}");
                    foreach(var shoulder in corridor["shoulder_probes"].AsGodotArray())
                    {
                        var point=shoulder.AsVector3();float distance=field.Evaluate(point);
                        require(distance<-.01f*unit,distance<-.01f*unit?"":
                            $"Seed {seed} fenestration {corridor["feature_id"]} removed its thick upper shoulder: normalized field={distance/unit:F6}; {DescribeCutters(pipeline,field,point,unit)}");
                        foreach(var pore in field.All)if(pore.Kind=="lattice_opening")
                            require(pore.Distance(point)>=unit*.039f,$"Seed {seed} late pore {pore.Id} reaches a protected canopy shoulder");
                    }
                }
                pipeline._feature("cavity_organ",0,6,center,Vector3.One*unit*.20f,"sac");
            }
            var lateOrgan=new BlobVisualField(pipeline.features,dna,tissues,unit*.075f,true);
            foreach(var value in corridors)
                require(lateOrgan.Evaluate(value.AsGodotDictionary()["center"].AsVector3())>.003f*unit,
                    "A late cavity organ can refill architectural clearance");
        }
        require(fenestrations>0,"Raised anatomy lost all actual canopy fenestrations");
        foreach(string control in new[]{"lattice","cavities"})
        {
            using var pipeline=Grow(28,"auto",new D{[control]=0.0});
            require(Count(pipeline,"canopy_fenestration")==0&&Count(pipeline,"underbody_arch")>0,
                "A zero porous/cavity control still creates canopy fenestrations or disables structural underbody space");
        }
        using(var dense=Grow(24,"auto",new D()))
            require(!dense.dna["canopy_raised"].AsBool()&&Count(dense,"canopy_fenestration","underbody_arch")==0,
                "The dense body family inherited raised curtain openings");
    }

    private static string DescribeCutters(BlobOrganismPipeline pipeline,BlobVisualField field,Vector3 point,float unit)
    {
        var nearest=new List<(BlobVisualField.Primitive Primitive,float Distance)>();
        foreach(var primitive in field.All)
            if(primitive.Subtract&&primitive.Box.HasPoint(point))nearest.Add((primitive,primitive.Distance(point)));
        nearest.Sort((a,b)=>a.Distance.CompareTo(b.Distance));
        var descriptions=new List<string>();
        for(int i=0;i<Math.Min(6,nearest.Count);i++)
        {
            var entry=nearest[i];var feature=pipeline.features[entry.Primitive.Id].AsGodotDictionary();
            descriptions.Add($"{entry.Primitive.Kind}#{entry.Primitive.Id}(parent={feature["parent"]}, pass={entry.Primitive.Pass}, signed_distance={entry.Distance/unit:F6})");
        }
        return descriptions.Count>0?"nearby subtractors: "+string.Join(", ",descriptions):"no subtractor bounds contain the protected point";
    }

    private static void CheckFoldField(BlobBlueprint blueprint,Action<bool,string> require)
    {
        using var pipeline=new BlobOrganismPipeline();
        pipeline.dna=blueprint.plan(17,"contractile",new D());
        pipeline._feature("core",-1,1,Vector3.Zero,Vector3.One,"flesh");
        int folded=pipeline._feature("primary_mass",0,1,new Vector3(1.1f,.37f,-.3f),new Vector3(.7f,.9f,.45f),"flesh");
        pipeline.features[folded].AsGodotDictionary()["fold_strength"]=1.0;
        pipeline._orient(folded,new Vector3(.4f,.2f,.8f).Normalized());
        pipeline._feature("recess",0,3,new Vector3(.5f,.4f,.2f),new Vector3(.15f,.25f,.4f),"flesh",true);
        var field=new BlobVisualField(pipeline.features,pipeline.dna,new[]{"flesh"},.08f,true);
        var coarse=new BlobVisualField(pipeline.features,pipeline.dna,new[]{"flesh"},.08f,false);
        require(field.All[folded].FoldAmplitude>0&&coarse.All[folded].FoldAmplitude==0,
            "Broad anatomical folds were absent or leaked into the smooth construction stage");
        pipeline.dna["controls"].AsGodotDictionary()["folds"]=0.0;
        var disabled=new BlobVisualField(pipeline.features,pipeline.dna,new[]{"flesh"},.08f,true);
        require(disabled.All[folded].FoldAmplitude==0,"The zero folds control did not disable broad anatomical folds");
        bool displaced=false;
        var shape=field.All[folded];var frame=shape.Inverse.Transposed();
        for(int i=0;i<240;i++)
        {
            var p=new Vector3(MathF.Sin(i*2.1f)*3.6f,MathF.Cos(i*.71f)*2.5f,MathF.Sin(i*.41f)*3);
            var fast=field.Owners(p);var slow=field.Owners(p,false);
            require(fast.Owner.Id==slow.Owner.Id&&fast.Other.Id==slow.Other.Id&&fast.Nearest==slow.Nearest&&fast.Second==slow.Second,
                "Folded-field acceleration changed exact nearest-owner selection");
            float y=1-2*(i+.5f)/240,r=MathF.Sqrt(Math.Max(0,1-y*y)),angle=i*2.399963f;
            var surface=shape.Center+frame*(new Vector3(r*MathF.Cos(angle),y,r*MathF.Sin(angle))*shape.Radii);
            float a=shape.Distance(surface),b=disabled.All[folded].Distance(surface);
            require(float.IsFinite(a)&&float.IsFinite(b),"Broad fold field produced a non-finite surface");
            displaced|=Math.Abs(a-b)>.002f;
        }
        require(displaced,"Anatomical folds have metadata but no actual shell displacement");
    }
}

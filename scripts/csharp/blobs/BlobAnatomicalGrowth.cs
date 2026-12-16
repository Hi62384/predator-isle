using Godot;
using System;
using System.Collections.Generic;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>Staged, seed-stable biological growth with explicit authored-profile fixtures.</summary>
internal sealed partial class BlobAnatomicalGrowth
{
    private readonly BlobOrganismPipeline g;
    internal BlobAnatomicalGrowth(BlobOrganismPipeline owner){g=owner;}
    private D dna=>g.dna;
    private D controls=>dna["controls"].AsGodotDictionary();
    private D weights=>dna["weights"].AsGodotDictionary();
    private double size=>N(dna,"size");
    private double Trait(string name)=>dna.TryGetValue("growth_traits",out var traits)?N(traits.AsGodotDictionary(),name):.5;
    private RandomNumberGenerator rng=>g.rng;
    private double R(double a,double b)=>rng.RandfRange((float)a,(float)b);
    private static double N(D d,string key)=>d[key].AsDouble();
    private static Vector3 V(D d,string key)=>d[key].AsVector3();
    private static string S(D d,string key)=>d[key].AsString();
    private static bool B(D d,string key)=>d.TryGetValue(key,out var v)&&v.AsBool();
    private static bool Is(string value,params string[] choices)=>Array.IndexOf(choices,value)>=0;
    private D F(int id)=>g.features[id].AsGodotDictionary();
    private int Feature(string kind,int parent,int pass,Vector3 p,Vector3 r,string tissue,bool subtract=false)=>g._feature(kind,parent,pass,p,r,tissue,subtract);
    private static Vector3 Vec(double x,double y,double z)=>new((float)x,(float)y,(float)z);
    private static double L(double a,double b,double t)=>a+(b-a)*t;
    private static Basis Frame(Vector3 n){var side=Vector3.Up.Cross(n).Normalized();if(side.LengthSquared()<.1)side=Vector3.Right;return new Basis(side,n.Cross(side).Normalized(),n);}
    private Vector3 Normal(double low,double high){double angle=rng.Randf()*Math.Tau;return Vec(Math.Cos(angle),R(low,high),Math.Sin(angle)).Normalized();}
    private int Count(string family,int maximum){double weight=N(weights,family);if(weight<.16)return 0;return Math.Clamp((int)Math.Round(weight*maximum*R(.55,1.1),MidpointRounding.AwayFromZero),0,maximum*2);}
    internal void Blockout()
    {
        var r=V(dna,"core_radii");int count=dna["mass_count"].AsInt32();string plan=S(dna,"body_plan");var central=plan=="compact"?new Vector3(.94f,.94f,.94f):plan=="cluster"?new Vector3(.6f,.65f,.65f):new Vector3(.72f,.72f,.72f);
        bool composed=N(controls,"combinations")>.15&&N(controls,"diversity")>.10&&!Is(S(dna,"profile"),"smooth_mimic")&&!B(dna,"explicit_roll");
        bool amorphous=B(dna,"amorphous_body")&&composed;
        int architecture=dna.TryGetValue("growth_architecture",out var authoredArchitecture)?authoredArchitecture.AsInt32():0;
        bool canopy=amorphous&&architecture!=0&&count>=4;
        // Keep a connected volume below deliberately offset skeletal/muscle
        // masses rather than giving every lobe the same spherical proportions.
        if(composed&&!Is(plan,"flattened","elongated","sagging"))
            central*=new Vector3(.84f,.94f,.83f);
        using var form=new RandomNumberGenerator{Seed=unchecked((ulong)dna["seed"].AsInt64()*104729UL+89119UL)};
        float lean=form.RandfRange(-.28f,.28f),azimuth=form.RandfRange(0,MathF.Tau);
        if(amorphous)central=canopy?architecture switch{1=>new Vector3(.61f,.38f,.46f),2=>new Vector3(.49f,.40f,.53f),_=>new Vector3(.51f,.37f,.48f)}:new Vector3(.70f,.56f,.66f);
        var coreCenter=canopy?Vector3.Up*r.Y*(architecture==3?.32f:architecture==1?.23f:.18f):amorphous?Vector3.Down*r.Y*.12f:Vector3.Zero;
        int core=Feature("core",-1,1,coreCenter,r*central,"flesh");
        dna["canopy_raised"]=canopy;dna["canopy_axis"]=Vec(Math.Cos(azimuth),0,Math.Sin(azimuth));
        if(amorphous)F(core)["fold_strength"]=.38+.22*Trait("collapse");
        for(int i=1;i<count;i++)
        {
            double t=(double)i/Math.Max(count-1,1),angle=rng.Randf()*Math.Tau;var p=Vector3.Zero;var proportions=Vector3.One*(float)R(.48,.78);
            switch(plan){case "compact":p=Vec(Math.Cos(angle),R(-.3,.4),Math.Sin(angle))*r*.3f;break;case "flattened":p=Vec(Math.Cos(angle),-.12,Math.Sin(angle))*r*.6f;proportions.Y=(float)R(.6,.9);break;case "tower":p=Vec(Math.Sin(t*4)*.25,t*1.1-.25,Math.Cos(t*5)*.24)*r;proportions.Y=(float)R(.45,.7);break;case "elongated":p=Vec(Math.Sin(t*5)*.4,-.06,t*1.7-.8)*r;proportions.Z=(float)R(.42,.62);break;case "lopsided":p=Vec(t*.92,t*.45-.2,Math.Sin(t*4)*.3)*r;proportions*=(float)L(.8,1.05,t);break;case "sagging":p=Vec(Math.Cos(angle)*.6,-Math.Abs(Math.Sin(angle))*.36,Math.Sin(angle)*.7)*r;proportions.Y=(float)R(.4,.7);break;case "muscular":p=Vec(Math.Cos(angle)*.55,-.18,Math.Sin(angle)*.5)*r;proportions.Y=.8f;break;default:p=Vec(Math.Cos(angle)*.65,R(-.22,.65),Math.Sin(angle)*.65)*r;break;}
            p.X+=(float)(Math.Sin(t*9)*r.X*N(dna,"asymmetry")*.18);double variance=L(1,R(.64,1.35),Math.Min(1,N(controls,"mass_variation")*.72));var shape=new Vector3((float)R(.76,1.24),(float)R(.78,1.23),(float)R(.76,1.24));proportions*=Vector3.One.Lerp(shape,(float)Math.Min(1,N(controls,"mass_variation")*.75));if(composed)
            {
                float rise=(float)t;
                if(!Is(plan,"elongated","flattened","sagging"))
                {
                    // Alternating raised and low load-bearing lobes form an
                    // asymmetric trunk, crown and folded basal masses.
                    float layer=i%3==1?.32f:i%3==2?-.28f:.48f;
                    p.Y+=r.Y*layer;
                    p.X+=MathF.Cos(azimuth)*r.X*lean*rise;
                    p.Z+=MathF.Sin(azimuth)*r.Z*lean*rise;
                    proportions*=i%3==1?new Vector3(.76f,1.22f,.80f):i%3==2?new Vector3(1.02f,.86f,.83f):new Vector3(.81f,1.10f,.86f);
                }
                else proportions*=i%2==0?new Vector3(.81f,1.17f,1.12f):new Vector3(1.14f,.91f,.79f);
            }
            if(amorphous)
            {
                // Related lobes overlap around a shared load-bearing core. Their
                // height and aspect change with the specimen's growth architecture.
                // The independent stream leaves explicit-profile anatomy unchanged.
                angle=azimuth+i*2.399963+form.RandfRange(-.20f,.20f);
                float x=MathF.Cos((float)angle),z=MathF.Sin((float)angle),u=(float)t;
                bool low=canopy?i<=3:i%3!=1;
                if(canopy&&low)
                {
                    // Rounded, unequal load-bearing lobes share upper shoulders.
                    // Wide, very thin ellipsoids previously formed broad flat
                    // walls; their thickness now carries actual soft volume.
                    angle=azimuth+(i-1)*Math.Tau/3+form.RandfRange(-.24f,.24f);
                    x=MathF.Cos((float)angle);z=MathF.Sin((float)angle);
                    p=new Vector3(x*(i==2?.49f:.46f),i==2?-.25f:-.19f,z*(i==3?.52f:.48f))*r;
                    proportions=architecture==2?new Vector3(.40f,.68f,.39f):new Vector3(.38f,i==2?.69f:.62f,.36f);
                    // Unequal load paths interrupt the regular three-legged
                    // scaffold while preserving overlap at the common shoulder.
                    proportions.X*=form.RandfRange(.86f,1.17f);
                    p.Y+=r.Y*form.RandfRange(-.07f,.06f);
                }
                else if(canopy)
                {
                    p=new Vector3(x*.31f,.26f+(architecture==3?.26f:.13f)*u,z*.32f)*r;
                    proportions=architecture==1?new Vector3(.40f,.29f,.33f):new Vector3(.35f,.34f,.36f);
                }
                else
                {
                    p=new Vector3(x*.47f,low?-.29f:.19f,z*.44f)*r;
                    proportions=low?new Vector3(.71f,.43f,.61f):new Vector3(.51f,.71f,.46f);
                }
                float variation=(float)Math.Min(1,N(controls,"mass_variation"));
                proportions*=Vector3.One.Lerp(new Vector3(form.RandfRange(.84f,1.15f),form.RandfRange(.81f,1.12f),form.RandfRange(.82f,1.16f)),variation);
                variance=L(1,variance,.50);
                float drift=(float)N(dna,"asymmetry")*u;
                p+=new Vector3(MathF.Cos(azimuth)*.21f,low?-.055f:.045f,MathF.Sin(azimuth)*.19f)*r*drift;
            }
            string tissue=composed&&i%3==2?"leg":"flesh";
            var massRadii=r*proportions*(float)variance;
            if(canopy&&i<=3)
            {
                float sin=MathF.Sin((float)angle),cos=MathF.Cos((float)angle);
                massRadii.X*=MathF.Sqrt(sin*sin*r.X*r.X+cos*cos*r.Z*r.Z)/r.X;
                massRadii.Z*=MathF.Sqrt(cos*cos*r.X*r.X+sin*sin*r.Z*r.Z)/r.Z;
            }
            int mass=Feature("primary_mass",0,1,p,massRadii,tissue);
            if(composed)
            {
                bool curtain=canopy&&i<=3;
                double facing=angle+(curtain?0:azimuth*.25);
                var outward=Vec(Math.Cos(facing),form.RandfRange(curtain?.14f:amorphous?-.16f:-.36f,curtain?.30f:amorphous?.16f:.36f),Math.Sin(facing)).Normalized();
                var feature=F(mass);feature["direction"]=outward;feature["face_roll"]=form.RandfRange(curtain?-.18f:amorphous?-.26f:-.58f,curtain?.18f:amorphous?.26f:.58f);
                if(amorphous){feature["fold_strength"]=form.RandfRange(curtain?.46f:.31f,curtain?.83f:.67f);feature["load_bearing"]=p.Y<0;}
                if(curtain)feature["canopy_curtain"]=true;
                g._orient(mass,outward);
            }
        }
        var bounds=F(0)["bounds"].AsAabb();foreach(var value in g.features)bounds=bounds.Merge(value.AsGodotDictionary()["bounds"].AsAabb());var offset=bounds.GetCenter();foreach(var value in g.features){var f=value.AsGodotDictionary();f["center"]=V(f,"center")-offset;var b=f["bounds"].AsAabb();b.Position-=offset;f["bounds"]=b;}dna["core_radii"]=bounds.Size*.5f;dna["ground_contact"]=new Vector3(0,-V(dna,"core_radii").Y,0);
    }
    internal void Development()
    {
        var r=V(dna,"core_radii");string plan=S(dna,"body_plan");bool weighted=N(controls,"combinations")>.15&&S(dna,"profile")!="smooth_mimic"&&S(dna,"locomotion")!="roll";
        int contacts=Is(plan,"elongated","sagging")?3:1;
        if(B(dna,"canopy_raised"))
        {
            foreach(var value in g.features.Duplicate())
            {
                var host=value.AsGodotDictionary();if(S(host,"feature_type")!="primary_mass"||!B(host,"load_bearing"))continue;
                var mass=V(host,"radii");var frame=host["inverse_basis"].AsBasis().Transposed();float height=r.Y*.20f;
                var p=V(host,"center")-frame.Y*mass.Y*.78f+frame.X*mass.X*(host["id"].AsInt32()%2==0?.16f:-.11f);
                // Weight spreads outward at the base, not into the reserved
                // central opening. Orient the pad to the ground rather than
                // copying the tilted host (which left a corner as the foot).
                var outward=V(host,"center");outward.Y=0;outward=outward.Normalized();
                p+=outward*(Math.Min(r.X,r.Z)*.095f);
                // Bring unequal load paths toward a common low datum, but
                // never drag a foot far enough to detach from its parent.
                p.Y=Math.Clamp(-r.Y*.94f+height,p.Y-r.Y*.12f,p.Y+r.Y*.12f);
                var yaw=V(host,"direction");yaw.Y=0;yaw=yaw.Normalized();
                if(yaw.LengthSquared()<.5f)yaw=outward.LengthSquared()>.5f?outward:Vector3.Forward;
                int pad=Feature("belly_contact",host["id"].AsInt32(),2,p,Vec(mass.X*1.10,height,mass.Z*1.23),"belly");
                F(pad)["fold_strength"]=.50;F(pad)["load_bearing"]=true;
                F(pad)["face_roll"]=0f;F(pad)["direction"]=yaw;g._orient(pad,yaw);
            }
        }
        else if(B(dna,"amorphous_body"))
        {
            using var form=new RandomNumberGenerator{Seed=unchecked((ulong)dna["seed"].AsInt64()*32452843UL+49999UL)};
            int pads=3+form.RandiRange(0,2);float azimuth=form.RandfRange(0,MathF.Tau);
            for(int i=0;i<pads;i++)
            {
                float angle=azimuth+i*2.399963f+form.RandfRange(-.14f,.14f);
                float width=form.RandfRange(.41f,.59f),depth=form.RandfRange(.39f,.56f),height=form.RandfRange(.25f,.36f);
                var p=Vec(Math.Cos(angle)*r.X*form.RandfRange(.26f,.43f),-r.Y*(.94f-height),Math.Sin(angle)*r.Z*form.RandfRange(.25f,.43f));
                int pad=Feature("belly_contact",0,2,p,Vec(r.X*width,r.Y*height,r.Z*depth),i%2==0?"flesh":"belly");
                F(pad)["fold_strength"]=.60;F(pad)["load_bearing"]=true;
            }
        }
        else if(B(dna,"reference_growth"))
        {
            // Overlapping asymmetric basal lobes, fused above a broad
            // support region. Do not create a uniform flat oval pedestal.
            int pads=4;
            for(int i=0;i<pads;i++)
            {
                float angle=(float)(i*Math.Tau/pads+N(dna,"asymmetry")*.76);
                var p=Vec(Math.Cos(angle)*r.X*.32,-r.Y*.65,Math.Sin(angle)*r.Z*.38);
                Feature("belly_contact",0,2,p,Vec(r.X*(.43+.07*Math.Sin(angle*2)),r.Y*(.42+.045*Math.Cos(angle)),r.Z*.47),i%2==0?"flesh":"belly");
            }
        }
        else for(int i=0;i<contacts;i++)
        {
            double z=contacts>1?((double)i/Math.Max(contacts-1,1)-.5)*r.Z*1.1:0;
            Feature("belly_contact",0,2,Vec(0,-r.Y*(weighted?.79:.72),z),Vec(r.X*(weighted?.77:.68),r.Y*(weighted?.36:.28),r.Z*(contacts>1?.39:.72)),"belly");
        }if(!B(dna,"amorphous_body")&&Is(plan,"tower","muscular"))foreach(double side in new[]{-1.0,1.0})Feature("weight_buttress",0,2,Vec(r.X*.55*side,-r.Y*.5,0),Vec(r.X*.48,r.Y*.6,r.Z*.65),"leg");
    }
    internal void Primary()
    {
        var territories=new BlobRegionalComposition(dna);
        bool assimilated=B(dna,"reference_growth");
        double exposure=dna.TryGetValue("anatomy_exposure",out var exposureValue)?exposureValue.AsDouble():1;
        int sacs=Math.Min(9,Count("sac",9));
        if(territories.Active&&N(controls,"sacs")>.35&&N(weights,"sac")>.19)sacs=Math.Max(sacs,B(dna,"reference_growth")?3:2);
        // Plan against the pre-sac shell, so a cluster grows sideways into
        // its neighbours rather than piling spheres endlessly onto spheres.
        var sacSites=new List<(Vector3 Normal,Vector3 Center,Vector3 Radii,double Exposure)>();
        for(int i=0;i<sacs;i++)
        {
            var normal=territories.Direction(Normal(0,.9),0,i,sacs);
            // An occasional low, swollen organ weights the silhouette toward
            // the floor instead of collecting every cyst around the crown.
            bool basal=assimilated&&i==2;
            if(basal)normal=new Vector3(normal.X,(float)(-.48-.18*Trait("collapse")),normal.Z).Normalized();
            var site=g._surface(normal);
            double radius=size*R(.25,.51);if(territories.Active&&i>0)radius*=i%3==0?.63:.82;
            var shape=Vec(radius*R(.7,1.35),radius*R(.82,2.1),radius*R(.57,.95));
            var center=site-normal*(float)radius*(territories.Active?.11f:-.08f);
            if(assimilated)
            {
                // Sacs grow as partially swallowed, gravity-loaded tissue. The
                // first sac can remain taut, while its neighbours become folds.
                double cystic=Trait("cystic"),collapse=Trait("collapse");
                bool swollen=i==0||i==2&&cystic>.60;
                shape*=swollen?new Vector3(1.04f,(float)(.91+.16*cystic),(float)(.95+.14*cystic)):
                    new Vector3((float)(1.08+.12*collapse),(float)(.72+.17*cystic),(float)(.69+.18*cystic));
                center=site-normal*(float)radius*(swollen?.18f:.36f)+Vector3.Down*(float)(radius*(.10+.14*collapse));
                if(basal)
                {
                    shape.X*=1.14f;shape.Y*=.83f;shape.Z*=1.12f;
                    center.Y=Math.Max(center.Y-(float)(radius*.28),-V(dna,"core_radii").Y+shape.Y*.88f);
                }
            }
            sacSites.Add((normal,center,shape,R(.4,.95)));
            if(!territories.Active){int id=Feature("inflated_sac",0,3,center,shape,"sac");F(id)["direction"]=normal;F(id)["exposure"]=sacSites[^1].Exposure;g._orient(id,normal);}
        }
        if(territories.Active)foreach(var site in sacSites)
        {
            int id=Feature("inflated_sac",0,3,site.Center,site.Radii,"sac");
            F(id)["direction"]=site.Normal;F(id)["exposure"]=site.Exposure;F(id)["regional_island"]=1;if(assimilated)F(id)["fold_strength"]=id%3==0?.10:.26;g._orient(id,site.Normal);
        }
        for(int i=0,n=Count("nodule",10);i<n;i++){var normal=territories.Direction(Normal(-.3,.8),0,i,n);var site=g._surface(normal);double radius=size*R(.12,.3);int id=Feature("growth_nodule",0,3,site-normal*(float)radius*.5f,Vec(radius,radius*R(.7,1.5),radius),rng.Randf()<.6?"sac":"cartilage");F(id)["direction"]=normal;}
        int mantles=Math.Min(4,Count("lattice",4));
        if(assimilated&&N(controls,"lattice")>.35)mantles=Math.Max(mantles,N(controls,"lattice")>1.35?4:3);
        if(!B(dna,"explicit_roll")&&N(controls,"lattice")>.35&&N(controls,"combinations")>.2&&Is(S(dna,"profile"),"clustered","hollow","porous","rooted"))mantles=Math.Max(1,mantles);
        double mantleAzimuth=assimilated?R(0,Math.Tau):0;
        for(int i=0;i<mantles;i++)
        {
            var normal=territories.Direction(Normal(.12,1.15),1,i,mantles);
            if(assimilated)
            {
                double angle=mantleAzimuth+i*2.399963+R(-.18,.18);
                double elevation=B(dna,"canopy_raised")?(i%3==0?.72:i%3==1?.34:.22):(i%3==0?.58:i%3==1?.10:-.08);
                normal=Vec(Math.Cos(angle),elevation,Math.Sin(angle)).Normalized();
            }
            var site=g._surface(normal);double radius=size*(assimilated?R(.48,.72):R(.48,.79));
            if(B(dna,"canopy_raised"))radius*=i==0?.94:.76;
            var shape=Vec(radius*(assimilated?1.12:1),radius*R(.88,1.17)*(assimilated?(i%2==0?1.10:.87):1),radius*(assimilated?.40:.78));
            // A porous territory is a shallow, uneven layer of the same
            // organism. Deeply seat it so its outline cannot form a separate
            // circular shield or a large head around the cavity cluster.
            int id=Feature("porous_mantle",0,3,site-normal*(float)radius*(assimilated?.31f:.30f),shape,"sponge");
            F(id)["direction"]=normal;if(territories.Active)F(id)["regional_island"]=2;
            if(assimilated)F(id)["face_roll"]=.53*Math.Sin(i*2.31+N(dna,"seed")*.41);
            g._orient(id,normal);
        }
        for(int i=0,n=Count("cavity",3);i<n;i++){var normal=territories.Direction(Normal(-.05,.9),1,i,n);var site=g._surface(normal);double radius=size*R(.2,.42);int id=Feature("recess",0,3,site-normal*(float)radius*.1f,Vec(radius*R(.65,1.5),radius*R(.6,1.3),radius*.75),"cavity",true);F(id)["direction"]=normal;g._orient(id,normal);}
        bool soft=S(dna,"locomotion")=="roll"&&Is(S(dna,"profile"),"swollen","porous","clustered","hollow")&&Is(S(dna,"body_plan"),"compact","multilobe","cluster")&&(B(dna,"explicit_roll")||unchecked((ulong)dna["seed"].AsInt64())%5==0);dna["soft_roller"]=soft;int limbs=soft?0:Count("limb",6);
        // A morphology may have mismatched limbs even when it moves by contraction.
        // Preserve explicit zero controls and the compact rolling safety case.
        if(!soft&&N(controls,"limbs")>.01)
        {
            int minimum=S(dna,"locomotion")=="limb"?2:(int)Math.Round(N(controls,"limbs")*R(1,2.8));
            if(assimilated)
            {
                int budget=S(dna,"locomotion")=="limb"?4:exposure>.64?2:0;
                budget=Math.Clamp(budget+(int)Math.Round(Math.Max(0,N(controls,"limbs")-1)*3),0,5);
                minimum=S(dna,"locomotion")=="limb"?2:0;
                limbs=Math.Clamp(Math.Max(minimum,limbs),0,budget);
            }
            else limbs=Math.Clamp(Math.Max(minimum,limbs),0,7);
        }
        else limbs=0;
        for(int i=0;i<limbs;i++)
        {
            double angle=Math.Tau*i/limbs+R(-.44,.44);
            var normal=Vec(Math.Cos(angle),R(-.72,-.38),Math.Sin(angle)).Normalized();
            var start=g._surface(normal)*.92f;
            bool thick=rng.Randf()<(S(dna,"profile")=="muscular"?.68:.43);
            double radius=size*(thick?R(.18,.32):R(.075,.155));
            if(assimilated){radius*=.80;start=g._surface(normal)-normal*(float)radius*.65f;}
            double reach=R(.60,1.24);if(assimilated)reach*=exposure>.64?.69:.49;
            var end=Vec(start.X+normal.X*size*reach,-V(dna,"core_radii").Y*.97,start.Z+normal.Z*size*reach);
            var side=Vector3.Up.Cross(normal).Normalized();
            var joint=start.Lerp(end,(float)R(.34,.61))+Vector3.Up*(float)(size*R(.20,.55)*(assimilated?.48:1))+normal*(float)(size*R(.13,.36))+side*(float)(size*R(-.20,.20));
            int limb=Path(thick?"muscular_limb":"jointed_limb",0,new A{start,joint,end},radius,"leg","active",3);
            bool hand=!assimilated||exposure>.64||N(controls,"limbs")>1.5;
            F(limb)["radii_profile"]=new A{radius,radius*R(.65,.90),radius*(hand?R(.43,.60):.22)};
            F(limb)["assimilated_root"]=assimilated;
            if(assimilated)GrowAssimilatedRoot("limb_socket",start,normal,radius,"leg");
            else
            {
                Feature("limb_socket",0,3,start,Vec(radius*1.6,radius*R(1.3,1.9),radius*1.65),"leg");
                if(thick)Feature("muscle_shoulder",0,3,start-normal*(float)radius*.3f,Vec(radius*1.7,radius*1.3,radius*1.5),"leg");
            }
            int digits=hand?rng.RandiRange(thick?2:1,thick?4:3):0;if(hand)GrowPalm(limb,end,(end-joint).Normalized(),normal,radius*(thick?1:.80));
            for(int digit=0;digit<digits;digit++)
            {
                float spread=(digit-(digits-1)*.5f)*(float)(radius*.8);
                var tip=end+side*spread+normal*(float)(radius*R(1.12,2.05))+Vector3.Down*(float)(radius*.12);
                var offset=side*spread*.43f+normal*(float)(radius*.20);var root=end+offset;int finger=Path("gripping_digit",limb,new A{root,root.Lerp(tip,.5f)+Vector3.Up*(float)radius*.15f,tip},radius*R(.24,.36),"leg","active",3);F(finger)["terminal_offset"]=offset;
            }
        }
        for(int i=0,n=soft?0:Math.Min(Count("stalk",4),4);i<n;i++)Stalk(i);
        for(int i=0,n=soft?0:Count("tendril",7);i<n;i++)
        {
            var normal=Normal(-.3,assimilated?.50:.8);var start=g._surface(normal)*.94f;double radius=size*R(.06,.18);
            if(assimilated)start=g._surface(normal)-normal*(float)radius*.72f;
            var end=start+normal*(float)size*(float)R(assimilated?.24:.5,assimilated?.62:1.1)+
                Vector3.Down*(float)size*(float)R(assimilated?.78:.5,assimilated?1.32:1.1);
            end.Y=Math.Max(end.Y,(float)(-V(dna,"core_radii").Y*.9));
            var middle=start.Lerp(end,.55f)+Vector3.Up*(float)size*(assimilated?.12f:.35f);
            int id=Path("major_vine",0,new A{start,middle,end,end+new Vector3(-normal.Z,assimilated?.035f:.2f,normal.X)*(float)size*.25f},radius,"root","drag",3);
            if(assimilated)
            {
                F(id)["radii_profile"]=new A{radius,radius*.74,radius*.30,radius*.09};
                F(id)["assimilated_root"]=true;GrowAssimilatedRoot("vine_socket",start,normal,radius,"root");
            }
            else Feature("vine_socket",0,3,start,Vector3.One*(float)radius*1.8f,"root");
            F(id)["ribbon"]=rng.Randf()<.18;
        }
        GrowAccessoryAnatomy(soft);
        GrowStructuralBands(soft);
        // Reserve a visible facial plane after growing body sacs, mantles and sockets.
        // Each face has a different aspect ratio and is separated angularly from its siblings.
        int faces=Math.Min(4,Count("face",3));
        if(N(controls,"faces")>.01)
        {
            int minimum=soft?0:(int)Math.Round(N(controls,"faces")*R(1.7,3.4));
            faces=Math.Clamp(Math.Max(faces,Math.Max(minimum,N(weights,"face")>.65?1:0)),0,N(controls,"faces")<.65?1:4);
        }
        else faces=0;
        if(territories.Active&&!Is(S(dna,"profile"),"mimic","smooth_mimic")&&N(weights,"face")<.54)
        {
            // Some amorphous specimens are entirely faceless. Others carry
            // several masks; avoid assigning an obvious mouth to every blob.
            ulong variant=unchecked((ulong)dna["seed"].AsInt64()*11400714819323198485UL);
            if((variant>>31)%7==0)faces=0;
            else if((variant>>31)%7==1)faces=Math.Min(faces,1);
        }
        if(assimilated)
        {
            // Facial anatomy is an occasional small inclusion, not the default
            // framework of the organism. High controls still request a face-rich
            // specimen, while explicit profiles keep their authored behavior.
            ulong variant=unchecked((ulong)dna["seed"].AsInt64()*7046029254386353131UL+83492791UL);
            int selection=(int)((variant>>32)%10);
            int budget=selection<3?1:selection==9&&exposure>.64?2:0;
            if(N(controls,"faces")>1.2)budget=Math.Clamp(1+(int)Math.Ceiling((N(controls,"faces")-1.2)*3),1,4);
            faces=N(controls,"faces")>1.2?Math.Max(faces,budget):Math.Min(faces,budget);
        }
        double faceAzimuth=R(0,Math.Tau);
        for(int i=0;i<faces;i++)
        {
            int style=rng.RandiRange(0,3);
            bool mimic=Is(S(dna,"profile"),"mimic","smooth_mimic");
            if(!mimic){ulong variant=unchecked((ulong)dna["seed"].AsInt64()*11400714819323198485UL+(ulong)i*7046029254386353131UL);int selection=(int)((variant>>27)%8);if(selection>=3||i==0&&Is(S(dna,"profile"),"hollow","porous","sensory"))style=(selection%2==0?4:5);}
            double angle=faceAzimuth+Math.Tau*i/Math.Max(faces,1)+R(-.19,.19);
            var normal=Vec(Math.Cos(angle),R(-.15,i==0?.84:.75),Math.Sin(angle)).Normalized();var site=g._surface(normal);
            double radius=size*R(i==0?.48:.28,i==0?.78:.59);double width=style==1?R(.98,1.17):style==2?R(.65,.83):style==4?R(1.04,1.27):style==5?R(.83,1.08):R(.81,1.02);
            double height=style==1?R(.90,1.16):style==2?R(1.32,1.65):style==4?R(.98,1.25):style==5?R(1.18,1.48):R(1.14,1.40);
            double burial=R(.025,.12);if(!mimic)burial+=i==0?.13:.26+.06*(i%3);
            if(assimilated)
            {
                // Assimilated masks should interrupt a tissue region without
                // replacing the silhouette with a large recognizable head.
                radius*=style<4?.48:.52;
                burial+=.24;
            }
            int id=Feature("embedded_face",0,3,site-normal*(float)(radius*burial),Vec(radius*width,radius*height,radius*(assimilated?R(.38,.52):R(.69,.91))),"face");
            var face=F(id);face["direction"]=normal;face["exposure"]=R(.65,.95);face["face_style"]=style;face["face_index"]=i;face["face_roll"]=R(mimic?-.32:-.92,mimic?.32:.92);face["assimilated_face"]=assimilated;g._orient(id,normal);
        }
        ReserveCanopyClearance();
    }
    private void ReserveCanopyClearance()
    {
        if(!B(dna,"canopy_raised"))return;
        var r=V(dna,"core_radii");var axis=V(dna,"canopy_axis");
        float angle=MathF.Atan2(axis.Z,axis.X)+MathF.PI/6;
        int count=dna["growth_architecture"].AsInt32()==3?2:1;
        var corridors=new A();
        for(int i=0;i<count;i++)
        {
            var direction=new Vector3(MathF.Cos(angle+i*MathF.PI/3),0,MathF.Sin(angle+i*MathF.PI/3));
            float width=Math.Min(r.X,r.Z)*(i==0?.25f:.18f);
            float length=(Math.Abs(direction.X)*r.X+Math.Abs(direction.Z)*r.Z)*1.35f;
            var center=Vector3.Down*r.Y*.73f;
            int id=Feature("underbody_arch",0,3,center,new Vector3(width,r.Y*.47f,length),"cavity",true);
            F(id)["direction"]=direction;F(id)["structural_clearance"]=true;g._orient(id,direction);
            corridors.Add(new D{["kind"]="underbody",["feature_id"]=id,["center"]=center,["direction"]=direction,["width"]=width,["height"]=r.Y*.47f,["length"]=length});
        }
        // Subtractive fields are evaluated after all additive growth, so later
        // folds and sacs cannot silently fill the reserved negative space.
        dna["canopy_clearance"]=r.Y*.47f;dna["canopy_corridors"]=corridors;
        ReserveCanopyFenestrations(corridors);
    }
    private void ReserveCanopyFenestrations(A corridors)
    {
        // A disabled porous/cavity family must not silently regain openings.
        if(N(controls,"lattice")<=.01||N(controls,"cavities")<=.01)return;
        var hosts=new List<D>();var bounds=F(0)["bounds"].AsAabb();
        foreach(var value in g.features)
        {
            var feature=value.AsGodotDictionary();
            if(B(feature,"canopy_curtain"))hosts.Add(feature);
            if(!B(feature,"subtract")&&!feature.ContainsKey("points"))bounds=bounds.Merge(feature["bounds"].AsAabb());
        }
        if(hosts.Count==0)return;
        float unit=(float)size;
        // Include room for late folds when estimating the draft grid. Each
        // aperture spans at least four cells without refining the whole body.
        float cell=(bounds.Size[(int)bounds.Size.MaxAxisIndex()]+unit*1.1f)/36;
        int first=(int)(unchecked((ulong)dna["seed"].AsInt64())%(ulong)hosts.Count),made=0;
        int wanted=dna["growth_architecture"].AsInt32()==3&&dna["seed"].AsInt64()%5==0?2:1;
        for(int attempt=0;attempt<hosts.Count*3&&made<wanted;attempt++)
        {
            var host=hosts[(first+attempt/3)%hosts.Count];if(B(host,"fenestrated_curtain"))continue;
            var r=V(host,"radii");var frame=host["inverse_basis"].AsBasis().Transposed();int variation=attempt%3;
            float lift=variation==0?.30f:variation==1?.12f:-.02f,tangent=variation==0?.20f:variation==1?.60f:.80f;
            var center=V(host,"center")+frame.Y*r.Y*lift+frame.X*r.X*(attempt%2==0?.08f:-.08f);
            var direction=(V(host,"direction")+frame.X*(attempt%2==0?tangent:-tangent)+Vector3.Up*.12f).Normalized();
            var side=Vector3.Up.Cross(direction).Normalized();var up=direction.Cross(side).Normalized();
            float width=Math.Max(cell*2.1f,Math.Min(r.X*.41f,unit*.32f));
            float height=Math.Max(cell*2.1f,Math.Min(r.Y*.33f,unit*.36f));
            if(width>r.X-cell*1.2f||height>r.Y*.44f)continue;
            var before=new BlobVisualField(g.features,dna,Array.Empty<string>(),cell,false);
            float depth=-before.Evaluate(center);if(depth<cell*.60f)continue;
            float length=direction.Abs().Dot(bounds.Size*.5f)+Math.Abs((bounds.GetCenter()-center).Dot(direction))+unit*.9f;
            var cutterFrame=Frame(direction).Transposed();var cutterRadii=new Vector3(width,height,length);
            var shoulders=new A{V(host,"center")+frame*(new Vector3(-r.X*.22f,r.Y*.58f,-r.Z*.15f)),
                V(host,"center")+frame*(new Vector3(r.X*.22f,r.Y*.58f,-r.Z*.15f))};
            var protectedPoints=new List<Vector3>{V(F(0),"center"),shoulders[0].AsVector3(),shoulders[1].AsVector3()};
            foreach(var published in corridors)
                if(published.AsGodotDictionary().TryGetValue("shoulder_probes",out var priorShoulders))
                    foreach(var point in priorShoulders.AsGodotArray())protectedPoints.Add(point.AsVector3());
            bool protectedSolid=true;
            foreach(var point in protectedPoints)
            {
                float solid=-before.Evaluate(point),cut=((cutterFrame*(point-center))/cutterRadii).Length()-1;
                cut*=Math.Min(width,height);
                if(solid<unit*.035f||cut<Math.Min(solid*.55f,unit*.06f)){protectedSolid=false;break;}
            }
            if(!protectedSolid)continue;
            var rim=new A();int solidRim=0;
            for(int probe=0;probe<8;probe++)
            {
                float angle=probe*MathF.Tau/8;
                var point=center+side*(MathF.Cos(angle)*width*1.42f)+up*(MathF.Sin(angle)*height*1.42f);
                if(before.Evaluate(point)<-cell*.15f){rim.Add(point);solidRim++;}
            }
            if(solidRim<4)continue;
            int id=Feature("canopy_fenestration",host["id"].AsInt32(),3,center,new Vector3(width,height,length),"cavity",true);
            F(id)["direction"]=direction;F(id)["structural_clearance"]=true;g._orient(id,direction);
            var after=new BlobVisualField(g.features,dna,Array.Empty<string>(),cell,false);
            foreach(var point in protectedPoints)
                if(after.Evaluate(point)>-Math.Min(-before.Evaluate(point)*.45f,unit*.04f)){protectedSolid=false;break;}
            if(!protectedSolid){g.features.RemoveAt(id);continue;}
            host["fenestrated_curtain"]=true;
            corridors.Add(new D{["kind"]="fenestration",["feature_id"]=id,["host_id"]=host["id"],["center"]=center,
                ["direction"]=direction,["width"]=width,["height"]=height,["length"]=length,
                ["draft_cell"]=cell,["precut_depth"]=depth,["rim_probes"]=rim,["shoulder_probes"]=shoulders});
            made++;
        }
    }
    // Broad structural bands are actual fused body volumes. Small muscle
    // striations remain in the filtered material maps; no global subdivision.
    private void GrowStructuralBands(bool soft)
    {
        if(soft||B(dna,"explicit_roll")||S(dna,"profile")=="smooth_mimic"||N(controls,"folds")<.15||N(controls,"combinations")<.20)return;
        using var form=new RandomNumberGenerator{Seed=unchecked((ulong)dna["seed"].AsInt64()*67867967UL+55313UL)};
        float Q(float a,float b)=>form.RandfRange(a,b);
        int groups=Math.Clamp((int)Math.Round(N(controls,"combinations")*Q(2,3.9f)),1,4);
        float start=Q(0,MathF.Tau);
        for(int group=0;group<groups;group++)
        {
            float angle=start+group*2.399963f,span=Q(.28f,.85f),baseRadius=(float)size*Q(.085f,.16f);
            int strips=group%2==0?2:1;
            for(int strip=0;strip<strips;strip++)
            {
                var points=new A();var profile=new A();
                for(int j=0;j<5;j++)
                {
                    float t=j/4f,y=-.58f+t*1.48f;
                    float az=angle+(t-.5f)*span+strip*.18f+.10f*MathF.Sin(t*MathF.Tau+group);
                    var normal=Vec(Math.Cos(az),y,Math.Sin(az)).Normalized();
                    float rad=baseRadius*(.64f+.53f*MathF.Sin(MathF.PI*t))*(strip==0?1:.70f);
                    points.Add(g._surface(normal)-normal*rad*.33f);
                    profile.Add(rad);
                }
                int id=Path("structural_muscle_band",0,points,baseRadius,"leg","coupled",3);
                var feature=F(id);feature["radii_profile"]=profile;feature["fused_path"]=true;
                var bounds=new Aabb(points[0].AsVector3(),Vector3.Zero);
                foreach(var point in points)bounds=bounds.Expand(point.AsVector3());
                feature["bounds"]=bounds.Grow(baseRadius*1.5f);
            }
        }
    }
    private void GrowPalm(int limb,Vector3 end,Vector3 tangent,Vector3 outward,double radius)
    {
        var offset=-tangent*(float)(radius*.27);var root=end+offset;var tip=end+outward*(float)(radius*.55);
        int id=Path("gripping_palm",limb,new A{root,end,tip},radius*.51,"leg","coupled",3);
        F(id)["radii_profile"]=new A{radius*.36,radius*.54,radius*.28};F(id)["terminal_offset"]=offset;
    }
    private void GrowAssimilatedRoot(string kind,Vector3 start,Vector3 normal,double radius,string tissue)
    {
        // A shallow fan of fused tissue carries the root into the body. This
        // replaces a separate spherical socket without adding another rig chain.
        int socket=Feature(kind,0,3,start-normal*(float)radius*.12f,Vec(radius*2.05,radius*1.28,radius),tissue);
        F(socket)["direction"]=normal;F(socket)["fold_strength"]=.85;F(socket)["assimilated_root"]=true;g._orient(socket,normal);
        if(N(controls,"folds")<.15)return;
        var side=Vector3.Up.Cross(normal).Normalized();if(side.LengthSquared()<.1f)side=Vector3.Right;
        foreach(float sign in new[]{-1f,1f})
        {
            var a=start+side*(float)radius*1.45f*sign-normal*(float)radius*.23f;
            var b=start+side*(float)radius*.62f*sign;
            var c=start+normal*(float)radius*.36f+Vector3.Down*(float)radius*.12f;
            int fold=Path("assimilation_fold",socket,new A{a,b,c},radius*.44,tissue,"coupled",3);
            F(fold)["fused_path"]=true;F(fold)["radii_profile"]=new A{radius*.35,radius*.44,radius*.27};
        }
    }
    private void GrowAccessoryAnatomy(bool soft)
    {
        if(S(dna,"profile")=="smooth_mimic"||N(controls,"combinations")<.05)return;
        using var random=new RandomNumberGenerator{Seed=unchecked((ulong)(dna["seed"].AsInt64()*19349663L+83492791L))};
        double Q(double a,double b)=>random.RandfRange((float)a,(float)b);
        bool assimilated=B(dna,"reference_growth");
        double exposure=dna.TryGetValue("anatomy_exposure",out var exposureValue)?exposureValue.AsDouble():1;
        int count=Math.Clamp((int)Math.Round(N(controls,"combinations")*Q(assimilated?4.0:1.5,assimilated?6.5:3.5)),0,assimilated?8:5);
        double azimuth=Q(0,Math.Tau);
        for(int i=0;i<count;i++)
        {
            bool canopy=B(dna,"canopy_raised");
            double angle=azimuth+i*2.399963+Q(-.4,.4);var n=Vec(Math.Cos(angle),Q(canopy?.24:-.52,canopy?.66:.38),Math.Sin(angle)).Normalized();
            var site=g._surface(n);double r=size*Q(assimilated?.23:.17,.37);string tissue=random.Randf()<.36f&&N(controls,"sacs")>.05?"sac":"flesh";
            var shape=Vec(r*Q(.72,1.35),r*Q(.85,1.75),r*Q(.70,1.1));
            if(assimilated)shape*=canopy?new Vector3(.78f,1.42f,.62f):new Vector3(.98f,1.30f,.72f);
            var center=site-n*(float)(r*(assimilated?.42:.34))+Vector3.Down*(float)(r*(assimilated?.56:.24));
            if(assimilated)center.Y=Math.Max(center.Y,-V(dna,"core_radii").Y+shape.Y*.72f);
            int id=Feature("hanging_lobe",0,3,center,shape,tissue);
            F(id)["direction"]=n;if(assimilated)F(id)["fold_strength"]=tissue=="sac"?.25:.55+.20*Trait("collapse");g._orient(id,n);
        }
        if(soft||N(controls,"limbs")<.05)return;
        int arms=Math.Clamp((int)Math.Round(N(controls,"limbs")*Q(.8,2.25)),0,3);
        if(assimilated)arms=Math.Min(arms,N(controls,"limbs")>1.5?2:exposure>.64?1:0);
        for(int i=0;i<arms;i++)
        {
            double angle=azimuth+1.1+i*2.7;var normal=Vec(Math.Cos(angle),Q(.05,.56),Math.Sin(angle)).Normalized();
            var start=g._surface(normal)*.95f;var side=Vector3.Up.Cross(normal).Normalized();
            double radius=size*Q(.13,.25)*(assimilated?.78:1);if(assimilated)start=g._surface(normal)-normal*(float)radius*.66f;
            var elbow=start+normal*(float)(size*Q(.38,.78)*(assimilated?.62:1))+Vector3.Up*(float)(size*Q(-.23,.24));
            var end=elbow+side*(float)(size*Q(-.35,.35))+normal*(float)(size*Q(.22,.62)*(assimilated?.55:1))+Vector3.Down*(float)(size*Q(.35,.66));
            end.Y=Math.Max(end.Y,-V(dna,"core_radii").Y*.75f);
            int arm=Path("vestigial_limb",0,new A{start,elbow,end},radius,"leg","drag",3);
            F(arm)["radii_profile"]=new A{radius,radius*Q(.62,.86),radius*.43};F(arm)["assimilated_root"]=assimilated;
            if(assimilated)GrowAssimilatedRoot("limb_socket",start,normal,radius,"leg");
            else {int socket=Feature("limb_socket",0,3,start,Vec(radius*1.65,radius*1.75,radius*1.45),"leg");F(socket)["direction"]=normal;g._orient(socket,normal);}
            GrowPalm(arm,end,(end-elbow).Normalized(),normal,radius);
            int digits=random.RandiRange(2,assimilated?3:4);
            for(int j=0;j<digits;j++)
            {
                float spread=(j-(digits-1)*.5f)*(float)(radius*.76);var offset=side*spread*.48f+normal*(float)(radius*.21);
                var root=end+offset;var tip=end+normal*(float)(radius*Q(.65,1.9))+side*spread+Vector3.Down*(float)(radius*Q(.2,.8));
                int finger=Path("gripping_digit",arm,new A{root,root.Lerp(tip,.48f)+Vector3.Up*(float)(radius*.24),tip},radius*Q(.20,.32),"leg","drag",3);
                F(finger)["terminal_offset"]=offset;
            }
        }
    }
    internal int Path(string kind,int parent,A points,double radius,string tissue,string coupling,int pass)
    {
        var start=points[0].AsVector3();int id=Feature(kind,parent,pass,start,Vector3.One*(float)radius,tissue);var f=F(id);f["points"]=points;var radii=new A();for(int i=0;i<points.Count;i++)radii.Add(radius*L(1,.22,(double)i/Math.Max(points.Count-1,1)));f["radii_profile"]=radii;f["flexibility"]=coupling=="drag"?.8:0.0;f["roll_coupling"]=coupling=="drag"?"drag":"coupled";f["slide_coupling"]=coupling;f["locomotion_relevance"]=coupling=="active"?"locomotor":"passive";f["influence"]=new D{["shape"]="anatomical_sweep",["radius"]=radius};var bounds=new Aabb(start,Vector3.Zero);foreach(var point in points)bounds=bounds.Expand(point.AsVector3());f["bounds"]=bounds.Grow((float)radius);return id;
    }
    internal void Integrate()
    {
        foreach(var value in g.features.Duplicate()){var host=value.AsGodotDictionary();string kind=S(host,"feature_type");if(kind=="embedded_face")Face(host);if(kind=="inflated_sac"&&rng.Randf()<.5){int count=rng.RandiRange(1,3);for(int j=0;j<count;j++){double r=V(host,"radii").X*R(.2,.4);var p=V(host,"center")+Normal(-.3,.7)*V(host,"radii")*.8f;Feature("satellite_sac",host["id"].AsInt32(),4,p,Vector3.One*(float)r,"sac");}}if(Is(kind,"muscular_limb","jointed_limb")){var p=host["points"].AsGodotArray()[0].AsVector3();double r=V(host,"radii").X;Path("attachment_fiber",host["id"].AsInt32(),new A{p+Vector3.Right*(float)r,p+Vector3.Up*(float)r*1.2f,p-Vector3.Right*(float)r},r*.18,"root","coupled",4);}}
    }
    // Sparse groups of real medium-scale pustules, leaving the dense
    // micro-pustules to the shared texture layer. A separate RNG preserves
    // the existing face, body and locomotion choices.
    private void GrowBoilIslands()
    {
        if(N(controls,"detail")<.15||S(dna,"profile")=="smooth_mimic"||B(dna,"explicit_roll"))return;
        using var random=new RandomNumberGenerator{Seed=unchecked((ulong)dna["seed"].AsInt64()*15485863UL+9277UL)};
        int islands=0,vascularIslands=0;
        foreach(var value in g.features.Duplicate())
        {
            var host=value.AsGodotDictionary();string kind=S(host,"feature_type");
            if(!Is(kind,"inflated_sac","growth_nodule","hanging_lobe","primary_mass"))continue;
            var r=V(host,"radii");var n=V(host,"direction").Normalized();if(n.LengthSquared()<.1f)n=V(host,"center").Normalized();if(n.LengthSquared()<.1f)n=Vector3.Up;
            if(N(controls,"veins")>.05&&vascularIslands<2&&kind=="primary_mass"&&random.Randf()<.60f)
            {
                host["vascular_island"]=true;vascularIslands++;continue;
            }
            if(N(controls,"sacs")<.05||islands>=3||random.Randf()>(kind=="inflated_sac"?.27f:.58f))continue;
            var frame=Frame(n);float extent=Math.Min(r.X,r.Y);
            int count=random.RandiRange(4,7);
            for(int j=0;j<count;j++)
            {
                float angle=j*2.399963f+random.RandfRange(-.34f,.34f),spread=j==0?.08f:random.RandfRange(.32f,.64f);
                var normal=(n+frame.X*MathF.Cos(angle)*spread+frame.Y*MathF.Sin(angle)*spread).Normalized();
                float radius=Math.Min((float)size*.135f,extent*random.RandfRange(j==0?.24f:.11f,j==0?.35f:.25f));
                if(radius<size*.025)continue;
                var site=g._surface(normal);
                var local=V(host,"center")+normal*r*.91f;
                // Keep the nodules clustered on this anatomical host, rather
                // than borrowing the silhouette of a distant body mass.
                if(site.DistanceTo(local)<extent*.7f)local=local.Lerp(site,.53f);
                int id=Feature("boil_nodule",host["id"].AsInt32(),5,local,Vec(radius*1.15,radius*.82,radius),"sac");
                F(id)["direction"]=normal;g._orient(id,normal);
            }
            islands++;
        }
    }
    internal void Detail()
    {
        foreach(var value in g.features.Duplicate()){var host=value.AsGodotDictionary();string kind=S(host,"feature_type"),tissue=S(host,"tissue");if(kind=="porous_mantle")Lattice(host,true);if(Is(kind,"inflated_sac","embedded_face","weight_buttress")){if(Is(tissue,"sac","root")&&N(controls,"veins")>.05)Vascular(host);if(Is(tissue,"sac","leg")&&rng.Randf()<N(weights,"fold"))Folds(host);if(Is(tissue,"sac","sponge","stalk")&&N(weights,"lattice")>.4&&rng.Randf()<N(controls,"combinations")*.5)Lattice(host,false);}if(kind=="recess"){double r=V(host,"radii").X;Feature("cavity_organ",host["parent"].AsInt32(),5,V(host,"center")-V(host,"direction")*(float)r*.65f,Vector3.One*(float)r*.27f,"sac");}if(Is(kind,"major_vine","sensory_stalk"))Branches(host);}
        GrowBoilIslands();
    }
}

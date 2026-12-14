using Godot;
using System;
using System.Linq;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

internal sealed partial class BlobAnatomicalGrowth
{
    internal void Additional()
    {
        var hosts=g.features.Duplicate();foreach(var value in hosts)
        {
            var host=value.AsGodotDictionary();int parent=host["id"].AsInt32();if(S(host,"feature_type")!="primary_mass"||parent%2!=0)continue;
            if(N(weights,"stalk")>.25){var normal=new Vector3(.35f,.9f,.2f).Normalized();var start=V(host,"center")+normal*V(host,"radii")*.8f;var tip=start+normal*(float)size*.55f;Path("sensory_sprout",parent,new A{start,start.Lerp(tip,.5f)+Vector3.Right*(float)size*.12f,tip},size*.055,"root","drag",6);}
            if(!B(dna,"reference_growth")&&N(weights,"lattice")>.3)for(int plate=0;plate<3;plate++){var normal=Vec((plate-1.0)*.45,.65,.7).Normalized();var center=V(host,"center")+normal*V(host,"radii")*.87f;int id=Feature("cartilage_plate",parent,6,center,Vec(size*.23,size*.08,size*.3),"cartilage");F(id)["direction"]=normal;g._orient(id,normal);}
        }
        foreach(var value in hosts)
        {
            var host=value.AsGodotDictionary();if(!Is(S(host,"feature_type"),"embedded_face","porous_mantle")||rng.Randf()>=Math.Max(N(weights,"tendril"),.25))continue;int count=N(controls,"fibers")>.001?(int)L(2,8,N(controls,"fibers")*N(weights,"tendril")):0;
            for(int j=0;j<count;j++){var r=V(host,"radii");var frame=host.TryGetValue("inverse_basis",out var localBasis)?localBasis.AsBasis().Transposed():Frame(V(host,"direction"));var start=V(host,"center")+frame*(S(host,"tissue")=="face"?Vec((j%2==0?-1:1)*r.X*(.78+.06*(j/2)), -r.Y*.58,r.Z*.30):Vec(((double)j/Math.Max(count-1,1)-.5)*r.X*1.7,0,r.Z*.75));var end=start+Vec(R(-.2,.2),-size*R(.5,1.2),.25);end.Y=Math.Max(end.Y,(float)(-V(dna,"core_radii").Y*.95));Path(S(host,"tissue")=="face"?"facial_drape":"root_curtain",host["id"].AsInt32(),new A{start,start.Lerp(end,.5f)+Vector3.Forward*.12f,end},size*R(.018,.035),"root","drag",6);}
        }
        GrowLoadedLobules();
        GrowSurfaceGrafts();
        GrowTissueFringes();
        if(N(controls,"membranes")>.05&&N(weights,"membrane")>.25&&!B(dna,"soft_roller"))
        {
            if(B(dna,"reference_growth")){GrowInterlobeWebs();return;}
            using var webRandom=new RandomNumberGenerator{Seed=unchecked((ulong)dna["seed"].AsInt64()*86028121UL+9349UL)};
            int webCount=S(dna,"profile")=="membranous"&&N(controls,"membranes")>.65?2:1;
            for(int web=0;web<webCount;web++)
            {
            float angle=webRandom.RandfRange(0,MathF.Tau)+web*2.4f;
            var normal=Vec(Math.Cos(angle),webRandom.RandfRange(.38f,.92f),Math.Sin(angle)).Normalized();
            var frame=Frame(normal);var basis=g._surface(normal)*.95f;var supports=new A();
            bool prominent=S(dna,"profile")=="membranous";
            float spread=prominent?.40f:.25f,reach=prominent?1.21f:.82f;
            foreach(float side in new[]{-1f,1f})
            {
                var n=(normal+frame.X*side*.22f).Normalized();
                var root=g._surface(n)*.95f;
                var tip=root+normal*(float)size*reach*webRandom.RandfRange(.72f,1.06f)+frame.X*(float)size*spread*side+Vector3.Up*(float)size*.14f;
                var mid=root.Lerp(tip,.47f)+frame.X*side*(float)size*.12f+frame.Y*(float)size*.14f;
                int support=Path("membrane_support",0,new A{root,mid,tip},size*.052,"cartilage","coupled",6);
                F(support)["radii_profile"]=new A{size*.060,size*.035,size*.012};supports.Add(support);
            }
            int id=Feature("supported_membrane",supports[0].AsInt32(),6,basis,Vector3.One*(float)size*.4f,"membrane");
            var sheet=F(id);sheet["sheet"]=true;sheet["points"]=new A{F(supports[0].AsInt32())["points"].AsGodotArray()[0],F(supports[1].AsInt32())["points"].AsGodotArray()[0]};
            sheet["support_ids"]=supports;sheet["web_notch"]=webRandom.RandfRange(.24f,.37f);sheet["web_holes"]=prominent||webRandom.Randf()<.4f;
            }
        }
    }
    private void GrowInterlobeWebs()
    {
        using var random=new RandomNumberGenerator{Seed=unchecked((ulong)dna["seed"].AsInt64()*86028121UL+9349UL)};
        float Q(float a,float b)=>random.RandfRange(a,b);
        int count=N(controls,"membranes")>.65?2:1;
        float azimuth=Q(0,MathF.Tau);
        for(int web=0;web<count;web++)
        {
            float angle=azimuth+web*2.399963f;
            var normal=Vec(Math.Cos(angle),Q(.17f,.46f),Math.Sin(angle)).Normalized();
            var frame=Frame(normal);var supports=new A();
            float span=Q(.27f,.35f),descent=Q(.44f,.63f),airgap=(float)size*Q(.21f,.32f);
            foreach(float side in new[]{-1f,1f})
            {
                var upper=(normal+frame.X*side*span+frame.Y*.29f).Normalized();
                var lower=(normal+frame.X*side*span*Q(.92f,1.08f)-frame.Y*descent).Normalized();
                var root=g._surface(upper)-upper*(float)size*.036f;
                var tip=g._surface(lower)-lower*(float)size*.026f;
                var middleNormal=upper.Lerp(lower,.50f).Normalized();
                var middle=g._surface(middleNormal)+normal*airgap;
                int id=Path("membrane_support",0,new A{root,middle,tip},size*.041,"root","coupled",6);
                var support=F(id);support["radii_profile"]=new A{size*.046,size*.032,size*.037};
                support["body_seated_rib"]=true;support["direction"]=normal;supports.Add(id);
            }
            var a=F(supports[0].AsInt32())["points"].AsGodotArray()[0].AsVector3();
            var b=F(supports[1].AsInt32())["points"].AsGodotArray()[0].AsVector3();
            int membrane=Feature("supported_membrane",supports[0].AsInt32(),6,(a+b)*.5f,Vector3.One*(float)size*.5f,"membrane");
            var sheet=F(membrane);sheet["sheet"]=true;sheet["points"]=new A{a,b};sheet["support_ids"]=supports;
            sheet["web_notch"]=Q(.08f,.16f);sheet["web_holes"]=true;sheet["interlobe_web"]=true;
        }
    }
    private void Face(D host)
    {
        int style=host["face_style"].AsInt32();
        bool assimilated=B(host,"assimilated_face");
        // Narrow masks, wide amphibious faces, long angular faces and soft rounded faces.
        float spacing=(float)(style==1?R(.43,.51):style==2?R(.30,.39):style==3?R(.43,.50):style==4?R(.43,.57):style==5?R(.27,.48):R(.36,.45));
        float eyeWidth=(float)(style==1?R(.23,.28):style==2?R(.15,.20):style==3?R(.20,.26):style>=4?R(.10,.17):R(.18,.23));
        float nose=(float)(style==1?R(.20,.29):style==2?R(.38,.48):style==3?R(.23,.32):style>=4?R(.17,.25):R(.28,.38));
        float mouth=(float)(style==1?R(.53,.65):style==2?R(.33,.42):style==3?R(.46,.58):style==4?R(.47,.61):style==5?R(.30,.43):R(.40,.53));
        if(assimilated)nose*=.62f;
        host["face_proportions"]=new Vector4(spacing,eyeWidth,nose,mouth);
        float eyeHeight=(float)R(.18,.28),mouthHeight=(float)R(-.49,-.37),intensity=(float)R(.86,1.18),jaw=(float)R(.72,1.2);
        if(style>=4){eyeHeight+=.24f;mouthHeight+=.19f;}
        if(assimilated){intensity*=.58f;jaw*=.61f;}
        host["face_traits"]=new Vector4(eyeHeight,mouthHeight,intensity,jaw);
        host["face_relief"]=true;host["eye_spacing"]=spacing;host["nose_length"]=nose;
        bool mimic=S(dna,"profile")=="smooth_mimic";int index=host["face_index"].AsInt32();
        using(var random=new RandomNumberGenerator{Seed=unchecked((ulong)(dna["seed"].AsInt64()*7349+host["id"].AsInt32()*193))})
        {
            host["face_distortion"]=mimic?Vector2.Zero:new Vector2(random.RandfRange(-.27f,.27f),random.RandfRange(-.42f,.42f));
            host["missing_eye"]=!mimic&&(style==5||index>0&&random.Randf()<.30f)?(random.Randf()<.5f?-1:1):0;
        }
        host["face_landmarks"]=new A{"brow","eye_socket","eyelids","eyeball","cheek","nose_bridge","nose_tip","nostril","upper_lip","mouth_slit","lower_lip","chin"};
        // The procedural relief is part of the closed implicit host. Expand sampling bounds
        // to include the nose/lips rather than clipping them at the original ellipsoid.
        host["bounds"]=host["bounds"].AsAabb().Grow(V(host,"radii").Z*.08f);
        // Detail meshes are separately closed and seated on the final extracted
        // facial surface. They never enlarge the global extraction grid.
        if(N(controls,"detail")>.05)FaceOrgans(host,BlobFaceShape.Read(host));
    }
    private void FaceOrgans(D host,BlobFaceShape shape)
    {
        var frame=host["inverse_basis"].AsBasis().Transposed();
        var radius=V(host,"radii");var center=V(host,"center");int parent=host["id"].AsInt32();
        bool assimilated=B(host,"assimilated_face");
        void Organ(string kind,string tissue,Vector3 q,Vector3 dimensions,int direction,Basis? orientation=null)
        {
            var point=center+frame*(q*radius);
            int id=Feature(kind,parent,4,point,dimensions,tissue);
            var organ=F(id);organ["surface_organ"]=true;organ["surface_basis"]=orientation??frame;organ["organ_direction"]=direction;
            organ["direction"]=frame.Z;organ["points"]=new A{point,point+frame.Z*dimensions.Z};
            organ["radii_profile"]=new A{dimensions.X,dimensions.X*.6};
        }
        foreach(float side in new[]{-1f,1f})
        {
            if(!shape.HasEye(side))continue;
            float w=radius.X*shape.Proportions.Y*.74f;
            float h=radius.Y*shape.EyeHeight*.76f;
            Organ("embedded_eye","eye",shape.EyeSite(side),new Vector3(w,h,Math.Min(w,h)*.83f),0);
        }
        // Crooked, partially submerged tooth fragments rather than a standard jaw.
        if(shape.IsMaw)
        {
            int teeth=assimilated?3+parent%3:8+parent%5;
            for(int i=0;i<teeth;i++)
            {
                // Unequal upper/lower groups with gaps, not a radial saw blade.
                bool upper=i<teeth/2+1;int groupCount=upper?teeth/2+1:teeth-(teeth/2+1),slot=upper?i:i-(teeth/2+1);
                float angle=(upper?.18f:MathF.PI+.24f)+(slot+.45f+.16f*MathF.Sin(i*2.4f+parent))*(MathF.PI-.48f)/Math.Max(1,groupCount);
                float w=radius.X*(.021f+.010f*((parent+i)%3))*(assimilated?.74f:1);float h=radius.Y*(.088f+.022f*((parent+2*i)%5))*(assimilated?.58f:1);
                var outward=(frame.X*MathF.Cos(angle)+frame.Y*MathF.Sin(angle)).Normalized();
                var toothFrame=new Basis(outward.Cross(frame.Z).Normalized(),outward,frame.Z);
                Organ("mouth_tooth","cartilage",shape.MawToothSite(angle),new Vector3(w,h,w*.85f),-1,toothFrame);
            }
        }
        else if(shape.Style!=3||parent%2==0)
        {
            int teeth=3+parent%3;
            for(int i=0;i<teeth;i++)
            {
                bool upper=(i+parent)%3!=0;
                float x=((i+.5f)/teeth*1.6f-.8f)*shape.Proportions.W;
                float w=radius.X*(.035f+.009f*((parent+i)%3));
                float h=radius.Y*(.052f+.013f*((parent+2*i)%4))*(assimilated?.58f:1);
                Organ("mouth_tooth","cartilage",shape.ToothSite(x,upper),new Vector3(w,h,w*.72f),upper?-1:1);
            }
        }
    }
    private void Lattice(D host,bool perforate)
    {
        var frame=(host.TryGetValue("inverse_basis",out var basisValue)?basisValue.AsBasis():Basis.Identity).Transposed();var r=V(host,"radii");var center=V(host,"center");bool assimilated=B(dna,"reference_growth");int count=Math.Clamp((int)((assimilated?8:6)*N(controls,"detail")),4,assimilated?10:8),parent=host["id"].AsInt32();
        System.Collections.Generic.List<Vector3>? protectedCanopy=null;
        if(B(dna,"canopy_raised"))
        {
            protectedCanopy=new(){V(F(0),"center")};
            if(dna.TryGetValue("canopy_corridors",out var corridors))foreach(var value in corridors.AsGodotArray())
                if(value.AsGodotDictionary().TryGetValue("shoulder_probes",out var shoulders))
                    foreach(var point in shoulders.AsGodotArray())protectedCanopy.Add(point.AsVector3());
        }
        if(perforate)
        {
            var sites=new System.Collections.Generic.List<(Vector2 Point,float Radius)>();
            for(int i=0;i<count;i++)
            {
                double angle=(i-1)*Math.Tau/Math.Max(1,count-1)+parent*.37+R(-.14,.14),spread=i==0?R(.025,.10):R(.52,.64);
                if(assimilated){angle=i*2.399963+parent*.37+R(-.16,.16);spread=i==0?R(.13,.21):R(.58,.77);}
                double u=Math.Cos(angle)*spread,v=Math.Sin(angle)*spread,z=Math.Sqrt(Math.Max(.05,1-u*u-v*v));
                var direction=(frame*Vec(u*.24,v*.24,1)).Normalized();var p=center+frame*Vec(u*r.X,v*r.Y,z*r.Z);
                double radius=Math.Min(r.X,r.Y)*R(i==0?.26:.115,i==0?.35:.245);
                if(assimilated)radius=Math.Min(r.X,r.Y)*(i==0?R(.22,.31):i==1?R(.15,.23):R(.085,.17));
                var shape=assimilated?Vec(radius,radius*R(.71,1.29),r.Z*R(.98,1.24)):Vector3.Zero;
                if(assimilated)shape.X*=(float)(i==0?R(1.05,1.32):R(.80,1.25));
                float normalized=assimilated?Math.Max(shape.X/r.X,shape.Y/r.Y):(float)(radius/Math.Min(r.X,r.Y));
                var q=new Vector2((float)u,(float)v);
                if(sites.Any(s=>s.Point.DistanceTo(q)<(s.Radius+normalized)*(assimilated?1.04f:1.13f)))continue;
                if(g.features.Any(value=>{var face=value.AsGodotDictionary();return S(face,"feature_type")=="embedded_face"&&g._distance(p,face)<radius*1.35;}))continue;
                if(!assimilated)shape=Vec(radius,radius*R(.71,1.29),r.Z*.88);
                if(!FitCanopyPore(p,direction,ref shape,protectedCanopy))continue;
                int id=Feature("lattice_opening",parent,5,p,shape,"cavity",true);
                F(id)["direction"]=direction;g._orient(id,direction);sites.Add((q,normalized));
            }
        }
        for(int i=0;i<5;i++){double a=i*Math.Tau/5+parent*.13,b=a+Math.Tau/6;var start=center+frame*(Vec(Math.Cos(a)*.8,Math.Sin(a)*.7,.4)*r);var end=center+frame*(Vec(Math.Cos(b)*.8,Math.Sin(b)*.7,.4)*r);var mid=center+frame*(Vec(Math.Cos((a+b)*.5)*.82,Math.Sin((a+b)*.5)*.75,.7)*r);int id=Path("lattice_bridge",parent,new A{start,mid,end},Math.Min(r.X,r.Y)*.1,"sponge","coupled",5);F(id)["fused_path"]=true;}
    }
    private bool FitCanopyPore(Vector3 center,Vector3 direction,ref Vector3 shape,System.Collections.Generic.List<Vector3>? protectedPoints)
    {
        if(protectedPoints is null)return true;
        var inverse=Frame(direction).Transposed();float depth=shape.Z,unit=(float)size;
        // Preserve the opening's visible mouth. Shorten only its inward reach
        // when a late pore would cut the shared core or a canopy shoulder.
        foreach(float factor in new[]{1f,.80f,.62f,.48f})
        {
            shape.Z=depth*factor;float minimum=Math.Min(shape.X,Math.Min(shape.Y,shape.Z));bool safe=true;
            for(int i=0;i<protectedPoints.Count;i++)
            {
                float distance=(((inverse*(protectedPoints[i]-center))/shape).Length()-1)*minimum;
                // The margin also covers the smooth subtraction blend, whose
                // support extends 0.018 size beyond the exact ellipsoid.
                if(distance<unit*(i==0?.060f:.040f)){safe=false;break;}
            }
            if(safe)return true;
        }
        shape.Z=depth;return false;
    }
    // Sculptural hanging flesh, not random free-floating decorative strands.
    // Face roots are reseated on the actual local face module after meshing.
    private void GrowLoadedLobules()
    {
        if(!B(dna,"reference_growth")||B(dna,"soft_roller")||N(controls,"sacs")<.15)return;
        // Secondary sacs bud from the exposed faces of load-bearing tissue.
        // They share its volume instead of adding another row of hanging claws.
        // Keep this stream independent and late so the principal organs retain
        // their identity when only the surface composition is refined.
        using var random=new RandomNumberGenerator{Seed=unchecked((ulong)dna["seed"].AsInt64()*67867967UL+15013UL)};
        int budget=Math.Clamp((int)Math.Round((3+3*Trait("cystic"))*Math.Min(1,N(controls,"sacs"))),2,6),count=0;
        foreach(var raw in g.features.Duplicate())
        {
            var host=raw.AsGodotDictionary();
            if(S(host,"feature_type")!="primary_mass"||!B(host,"load_bearing"))continue;
            var r=V(host,"radii");var frame=host["inverse_basis"].AsBasis().Transposed();
            float scale=Math.Min(r.X,Math.Min(r.Y,r.Z));
            for(int j=0;j<2&&count<budget;j++)
            {
                float x=random.RandfRange(j==0?-.56f:.12f,j==0?-.16f:.56f);
                float y=random.RandfRange(j==0?-.14f:-.48f,j==0?.40f:.02f);
                float z=MathF.Sqrt(Math.Max(.10f,1-x*x-y*y));
                var local=new Vector3(x,y,z);var normal=(frame*(local/r)).Normalized();
                float radius=scale*random.RandfRange(.34f,.49f);
                var surface=V(host,"center")+frame*(local*r);
                if(g._positive_field(surface)<-radius*.45f)continue;
                bool occupied=g.features.Any(value=>
                {
                    var other=value.AsGodotDictionary();string kind=S(other,"feature_type");
                    return (B(other,"subtract")||Is(kind,"porous_mantle","embedded_face"))&&g._distance(surface,other)<radius*.45f;
                });
                if(occupied)continue;
                var center=surface-normal*radius*.40f;
                var shape=new Vector3(radius*random.RandfRange(.90f,1.28f),radius*random.RandfRange(.84f,1.30f),radius*random.RandfRange(.72f,.96f));
                int id=Feature("satellite_sac",host["id"].AsInt32(),6,center,shape,"sac");
                var lobe=F(id);lobe["direction"]=normal;lobe["fold_strength"]=.10;
                lobe["loaded_lobule"]=true;lobe["exposure"]=.52;g._orient(id,normal);
                count++;
            }
            if(count>=budget)break;
        }
        dna["loaded_lobules"]=count;
    }
    private void GrowTissueFringes()
    {
        if(B(dna,"soft_roller")||N(controls,"fibers")<.15||N(controls,"combinations")<.20||S(dna,"profile")=="smooth_mimic")return;
        using var random=new RandomNumberGenerator{Seed=unchecked((ulong)dna["seed"].AsInt64()*49979687UL+7129UL)};
        double Q(double a,double b)=>random.RandfRange((float)a,(float)b);
        bool canopy=B(dna,"canopy_raised");
        int count=0;
        foreach(var value in g.features.Duplicate())
        {
            var host=value.AsGodotDictionary();string kind=S(host,"feature_type");
            bool facial=kind=="embedded_face",curtain=B(host,"canopy_curtain");
            if(!facial&&!curtain&&!Is(kind,"porous_mantle","hanging_lobe","inflated_sac"))continue;
            if(!facial&&!curtain&&random.Randf()>.48f)continue;
            var r=V(host,"radii");if(r.Length()<size*.24)continue;
            var normal=V(host,"direction").Normalized();if(normal.LengthSquared()<.1f)continue;
            var frame=host.TryGetValue("inverse_basis",out var localBasis)?localBasis.AsBasis().Transposed():Frame(normal);
            int number=curtain?2:facial?random.RandiRange(2,4):random.RandiRange(1,3);
            for(int j=0;j<number&&count<12;j++)
            {
                float side=j%2==0?-1:1;
                float x=side*(float)Q(.38,.68),y=(float)Q(curtain?-.42:-.68,curtain?-.20:-.36);
                float z=MathF.Sqrt(Math.Max(.08f,1-x*x-y*y));
                var start=V(host,"center")+frame*(new Vector3(x,y,z)*r);
                float length=(float)(size*Q(curtain?.75:canopy?.62:.32,curtain?1.40:canopy?1.22:.82));
                float radius=(float)(size*Q(curtain?.035:canopy?.046:.027,curtain?.062:canopy?.086:.058));
                var outward=(normal+frame.X*side*.40f).Normalized();
                var end=start+Vector3.Down*length+outward*length*.28f+frame.X*side*length*.12f;
                end.Y=Math.Max(end.Y,-V(dna,"core_radii").Y*.94f);
                if(start.DistanceTo(end)<radius*3)continue;
                var shoulder=start.Lerp(end,.26f)+outward*length*.16f;
                var fold=start.Lerp(end,.65f)+frame.X*(float)(length*Q(-.17,.17));
                int id=Path("hanging_tissue",host["id"].AsInt32(),new A{start,shoulder,fold,end},radius,j%3==0?"leg":"root","drag",6);
                var tissue=F(id);tissue["direction"]=outward;tissue["fringe_style"]=random.RandiRange(0,canopy?1:2);
                tissue["radii_profile"]=new A{radius*1.08,radius*Q(.91,1.35),radius*Q(.42,.73),radius*(curtain?.10:canopy?.19:.085)};
                if(facial)tissue["module_root"]=true;
                count++;
            }
            if(count>=12)break;
        }
    }
    private void GrowSurfaceGrafts()
    {
        if(B(dna,"soft_roller")||N(controls,"combinations")<.15||N(controls,"detail")<.15||S(dna,"profile")=="smooth_mimic")return;
        using var random=new RandomNumberGenerator{Seed=unchecked((ulong)dna["seed"].AsInt64()*32452843UL+1907UL)};
        double Q(double a,double b)=>random.RandfRange((float)a,(float)b);
        int count=0;var hosts=g.features.Duplicate();
        foreach(var raw in hosts)
        {
            var host=raw.AsGodotDictionary();string kind=S(host,"feature_type");
            if(B(host,"fenestrated_curtain")||!Is(kind,"primary_mass","inflated_sac","hanging_lobe","limb_socket","porous_mantle")||random.Randf()>.58f)continue;
            var r=V(host,"radii");if(r.Length()<size*.20)continue;
            var normal=V(host,"direction").Normalized();if(kind=="primary_mass")normal=V(host,"center").Normalized();
            if(normal.LengthSquared()<.1f)normal=Normal(.2,.6);
            int id=Feature("tissue_graft",host["id"].AsInt32(),6,V(host,"center"),r*Vec(Q(.55,.84),Q(.70,1.05),Q(.75,1.05)),count%3==0?"root":"leg");
            var graft=F(id);graft["direction"]=normal;graft["surface_graft"]=true;graft["graft_style"]=random.RandiRange(0,2);g._orient(id,normal);
            // A point marker excludes the graft from global extraction, just
            // like an appendage. It is built against the actual host mesh later.
            graft["points"]=new A{V(graft,"center"),V(graft,"center")+normal*(float)(size*.10)};
            graft["radii_profile"]=new A{r.X*.18,r.X*.12};
            if(++count>=6)break;
        }
    }
    internal void PrepareIntegrated()
    {
        var positive=new BlobPositiveProjection(g.features,dna);double scale=size;
        foreach(var value in g.features)
        {
            var f=value.AsGodotDictionary();if(!f.ContainsKey("points")||!Is(S(f,"feature_type"),"vascular_trunk","vascular_branch","capillary","anatomical_fold","eyelid","face_transition","lattice_bridge","lattice_arch"))continue;var points=f["points"].AsGodotArray();var radii=f["radii_profile"].AsGodotArray();
            if(!B(f,"fused_path"))
            {
                var host=F(Math.Max(f["parent"].AsInt32(),0));for(int steps=0;host.ContainsKey("points")&&host["parent"].AsInt32()>=0;steps++){if(steps>=g.features.Count)throw new ArgumentException("Anatomical parent hierarchy is cyclic.");host=F(host["parent"].AsInt32());}var outward=V(host,"direction");double epsilon=scale*.004;
                for(int i=0;i<points.Count;i++){var original=points[i].AsVector3();double shift=0;for(int iteration=0;iteration<5;iteration++){var point=original+outward*(float)shift;double distance=positive.Evaluate(point),gradient=(positive.Evaluate(point+outward*(float)epsilon)-positive.Evaluate(point-outward*(float)epsilon))/(2*epsilon);if(Math.Abs(gradient)<.15)break;shift=Math.Clamp(shift-distance/gradient,-size*.35,size*.5);}points[i]=original+outward*(float)(shift+radii[i].AsDouble()*.15);}for(int i=0;i<radii.Count;i++)radii[i]=Math.Max(radii[i].AsDouble()*1.6,size*.016);
            }
            f["fused_path"]=true;var bounds=new Aabb(points[0].AsVector3(),Vector3.Zero);foreach(var p in points)bounds=bounds.Expand(p.AsVector3());f["bounds"]=bounds.Grow((float)(radii.Max(v=>v.AsDouble())*1.5));positive.Update(f);
        }
    }
    private void Stalk(int ordinal)
    {
        var normal=Normal(.15,1.15);var start=g._surface(normal)*.93f;
        double length=size*R(.42,1.17);
        var side=Frame(normal).X;
        var end=start+normal*(float)(length*.83)+side*(float)(length*R(-.42,.42))+Vector3.Up*(float)(length*R(-.12,.18));
        var middle=start.Lerp(end,.53f)+side*(float)(length*R(-.23,.23))+Vector3.Up*(float)(length*.18);
        double radius=size*R(.055,.105);
        int id=Path("sensory_stalk",0,new A{start,middle,end},radius,"root","drag",3);
        // Biological forms instead of repeated spherical antenna terminals:
        // thick tapering horn, fork, flattened frond, occasional swollen pod.
        int variety=(int)((unchecked((ulong)dna["seed"].AsInt64())+3UL*(ulong)ordinal)%4);
        F(id)["sensory_form"]=variety;
        F(id)["radii_profile"]=new A{radius*1.55,radius*(variety==2?1.08:.66),radius*(variety==3?.64:.19)};
        Feature("stalk_socket",0,3,start,Vec(radius*2.4,radius*1.65,radius*2.1),"flesh");
        if(variety==3)
        {
            var axis=(end-middle).Normalized();int bulb=Path("sensory_bulb",id,new A{end,end+axis*(float)radius*2.4f},radius*1.7,"sponge","coupled",3);
            F(bulb)["bulb"]=true;F(bulb)["bulb_radii"]=Vec(radius*1.45,radius*2.15,radius*1.20);F(bulb)["flexibility"]=0.0;
        }
        else if(variety==1||variety==2)
        {
            for(int j=0;j<(variety==1?2:3);j++)
            {
                float u=(j-1)*.45f;var root=middle.Lerp(end,.58f+j*.12f);
                var direction=(normal+side*u+Vector3.Down*.31f).Normalized();
                var tip=root+direction*(float)(length*(.29+.09*j));var bend=root.Lerp(tip,.47f)+side*(float)(length*.13*(j%2==0?1:-1));
                int branch=Path("vine_branch",id,new A{root,bend,tip},radius*(variety==2?.41:.48),"root","drag",3);
                F(branch)["ribbon"]=variety==2;F(branch)["radii_profile"]=new A{radius*.43,radius*.28,radius*.055};
            }
        }
    }
    private void Branches(D host)
    {
        if(S(host,"feature_type")=="sensory_stalk"&&rng.Randf()>.3)return;
        bool dependent=B(dna,"reference_growth");
        int count=Math.Max(1,(int)(N(controls,"branches")*rng.RandiRange(2,4)));
        var points=host["points"].AsGodotArray();
        for(int i=0;i<count;i++)
        {
            double t=R(dependent?.25:.45,dependent?.76:.95);
            var start=points[1].AsVector3().Lerp(points[^1].AsVector3(),(float)t);
            double radius=V(host,"radii").X*(dependent?.29:.4);
            var curl=Vec(R(-.30,.30),R(dependent?-.72:-.5,dependent?-.16:.2),R(-.30,.30))*(float)size;
            var tip=start+curl+new Vector3(curl.Z,dependent?-.045f:.07f,-curl.X)*.30f;
            tip.Y=Math.Max(tip.Y,-V(dna,"core_radii").Y*.94f);
            int child=Path("vine_branch",host["id"].AsInt32(),new A{start,start+curl*.45f+Vector3.Up*(dependent?.025f:.1f),start+curl,tip},radius,"root","drag",5);
            if(dependent)F(child)["radii_profile"]=new A{radius,radius*.68,radius*.23,radius*.035};
        }
    }
    private void Vascular(D host)
    {
        var normal=V(host,"direction");var frame=(host.TryGetValue("inverse_basis",out var basisValue)?basisValue.AsBasis():Basis.Identity).Transposed();var r=V(host,"radii");var center=V(host,"center");var root=center+frame*Vec(0,-r.Y*.7,r.Z*.7);var fork=center+frame*Vec(.05*r.X,.05*r.Y,r.Z*.99);var tip=center+frame*Vec(.12*r.X,r.Y*.8,r.Z*.65);double radius=r.X*.018*N(controls,"veins");int trunk=Path("vascular_trunk",host["id"].AsInt32(),new A{root,fork,tip},radius,"vein","coupled",5);
        foreach(double side in new[]{-1.0,1.0}){var end=center+frame*Vec(side*r.X*.7,r.Y*.48,r.Z*.68);int child=Path("vascular_branch",trunk,new A{fork,fork.Lerp(end,.5f)+normal*r.X*.08f,end},radius*.6,"vein","coupled",5);for(int j=0;j<2;j++){var start=fork.Lerp(end,(float)(.45+j*.25));Path("capillary",child,new A{start,start+frame*Vec(side*r.X*.15,r.Y*.17,-r.Z*.03),start+frame*Vec(side*r.X*.2,r.Y*.26,-r.Z*.09)},radius*.3,"vein","coupled",5);}}
    }
    private void Folds(D host)
    {
        var frame=(host.TryGetValue("inverse_basis",out var basisValue)?basisValue.AsBasis():Frame(V(host,"direction")).Transposed()).Transposed();
        var r=V(host,"radii");bool taut=B(dna,"reference_growth")&&S(host,"tissue")=="sac";
        int count=taut?2:Math.Max(2,(int)(N(weights,"fold")*5));
        for(int j=0;j<count;j++)
        {
            double y=taut?(-.74+j*.22)*r.Y:((double)j/Math.Max(count-1,1)-.5)*r.Y*1.5;
            var points=new A();
            for(int i=0;i<5;i++)
            {
                double t=i/4.0*Math.PI,side=taut?.68:.92;
                var local=Vec(Math.Cos(t)*r.X*side,y+Math.Sin(t*2+j*.7)*r.Y*.07,Math.Sin(t)*r.Z*(taut?.68:.95));
                points.Add(V(host,"center")+frame*local);
            }
            double thickness=r.X*(taut?.025:.045);
            int id=Path("anatomical_fold",host["id"].AsInt32(),points,thickness,"flesh","coupled",5);
            F(id)["radii_profile"]=new A{thickness*.55,thickness,thickness*1.20,thickness,thickness*.55};
        }
    }
}

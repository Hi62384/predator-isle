using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PredatorIsle.Blobs;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Fresh geometry, independent topology checks, appearance diversity and rendered evidence.</summary>
public partial class BlobVisualChecks : Node
{
    private int checks;
    private void Require(bool ok,string message){checks++;if(!ok)throw new InvalidOperationException(message);}
    private static D FaceOptions()=>new()
    {
        ["profile"]="smooth_mimic",["body_plan"]="compact",["mass_count"]=3,["diversity"]=0.0,
        ["faces"]=.45,["sacs"]=0.0,["lattice"]=0.0,["limbs"]=0.0,["tentacles"]=0.0,["stalks"]=0.0,
        ["membranes"]=0.0,["cavities"]=0.0,["fibers"]=0.0,["folds"]=0.0,["surface_style"]=0
    };
    public override async void _Ready()
    {
        try
        {
            var args=OS.GetCmdlineUserArgs();
            if(args.Contains("lab-integration"))await CheckInteractiveLab();
            else
            {
                if(!args.Contains("render-only"))
                {
                    var focused=args.FirstOrDefault(value=>value.StartsWith("geometry-seed=",StringComparison.Ordinal));
                    if(args.Contains("highest-quality-modules"))
                    {
                        Require(args.Contains("geometry-only"),"highest-quality-modules requires geometry-only");
                        CheckHighestQualityModules();
                    }
                    else if(focused is not null)
                    {
                        if(!args.Contains("geometry-only")||!long.TryParse(focused["geometry-seed=".Length..],out var seed)||seed<0)
                            throw new InvalidOperationException("geometry-seed requires geometry-only and a nonnegative integer seed");
                        using var options=new D();using var data=Generate(seed,1,options,"auto");
                        GD.Print($"BLOB_FOCUSED_GEOMETRY seed={seed} quality=1");
                    }
                    else
                    {
                        CheckBlueprintsAndFields();
                        CheckGeneratedMeshes();
                        BlobRuntimeChecks.Run(this,Require);
                    }
                }
                if(!args.Contains("geometry-only"))await CheckRendered();
            }
            GD.Print($"Blob appearance checks passed: {checks}");
            GetTree().CallDeferred(SceneTree.MethodName.Quit,0);
        }
        catch(Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().CallDeferred(SceneTree.MethodName.Quit,1);
        }
    }
    private void CheckBlueprintsAndFields()
    {
        var patterns=BlobTissueLibrary.Build();Require(patterns.Length==BlobTissueLibrary.Layers&&patterns.All(p=>p.Length==BlobTissueLibrary.Resolution*BlobTissueLibrary.Resolution*4),"Tissue pattern array is incomplete");
        Require(patterns.Select(p=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(p))).Distinct().Count()==patterns.Length,"Tissue patterns are not independently authored");
        foreach(var pattern in patterns){int low=0,high=0;for(int i=0;i<pattern.Length;i+=4){if(pattern[i+2]<80)low++;if(pattern[i+2]>155)high++;}Require(low+high>pattern.Length/400,"Tissue pattern has no meaningful spatial contrast");}
        BlobMaterialChecks.Run(Require,patterns);
        BlobMaterialChecks.CheckRegionalFolds(Require);
        BlobAnatomyChecks.Run(Require);
        CheckPassageReservation();
        // Deterministic, non-silent, bounded PCM for every biological sound.
        foreach(var kind in Enum.GetValues<BlobBiologicalAudio.Kind>())
        {
            var pcm=BlobBiologicalAudio.Make(kind);
            Require(pcm.Length>1000&&pcm.Length<100000&&pcm.SequenceEqual(BlobBiologicalAudio.Make(kind))&&pcm.Any(x=>x!=0),"Biological audio is empty, nondeterministic or oversized");
        }
        using var blueprint=new BlobBlueprint();
        var plans=new HashSet<string>();var profiles=new HashSet<string>();var styles=new HashSet<int>();
        var fingerprints=new HashSet<Vector3>();
        for(int seed=0;seed<64;seed++)
        {
            using var options=new D();using var dna=blueprint.plan(seed,"auto",options);
            plans.Add(dna["body_plan"].AsString());profiles.Add(dna["profile"].AsString());styles.Add(dna["surface_style"].AsInt32());
            Require(dna["reference_growth"].AsBool()&&dna["profile"].AsString()!="smooth_mimic"&&dna["locomotion"].AsString()!="roll","Ordinary generation selected an isolated or detail-suppressed preset");
            Require(dna["mass_count"].AsInt32()>=4,"Ordinary generation lacks overlapping anatomical masses");
            fingerprints.Add(dna["core_radii"].AsVector3());
            using var repeat=blueprint.plan(seed,"auto",options);
            Require(dna["surface_phase"].AsVector3()==repeat["surface_phase"].AsVector3()&&dna["core_radii"].AsVector3()==repeat["core_radii"].AsVector3(),"Seed appearance is nondeterministic");
        }
        Require(plans.Count>=6&&profiles.Count>=8&&styles.Count==6&&fingerprints.Count>=60,"Appearance planning did not produce diverse identities");
        using(var isolated=blueprint.plan(22,"contractile",FaceOptions()))
            Require(!isolated["reference_growth"].AsBool()&&isolated["profile"].AsString()=="smooth_mimic","Explicit isolated face mode changed");
        using(var roll=blueprint.plan(22,"roll",new D()))
            Require(!roll["reference_growth"].AsBool()&&roll["locomotion"].AsString()=="roll","Explicit roll mode changed");
        var source=FileAccess.GetFileAsString("res://shaders/blob_surface_circulation.gdshaderinc");
        Require(!source.Contains("pow(p.")&&source.Contains("dot(yz,yz)")&&source.Contains("dot(xy,xy)")&&source.Contains("dot(xz,xz)"),"Signed GPU rest coordinates use an undefined square operation");
        var signatures=new HashSet<string>();
        for(int style=0;style<6;style++)
        {
            using var options=new D{["surface_style"]=style};
            using var pipeline=new BlobOrganismPipeline();
            pipeline.dna=blueprint.plan(17,"contractile",options);
            pipeline._feature("core",-1,1,Vector3.Zero,Vector3.One,"flesh");
            pipeline._feature("primary_mass",0,1,new Vector3(2,.5f,0),new Vector3(.5f,1.4f,.8f),"flesh");
            pipeline._feature("recess",0,3,new Vector3(.5f,.4f,.2f),new Vector3(.15f,.25f,.4f),"flesh",true);
            var field=new BlobVisualField(pipeline.features,pipeline.dna,new[]{"flesh"},.08f,true);
            var values=new float[120];
            for(int i=0;i<values.Length;i++)
            {
                float y=1-2*(i+.5f)/values.Length;
                float radius=MathF.Sqrt(1-y*y),angle=i*2.399963f;
                values[i]=field.Evaluate(new Vector3(radius*MathF.Cos(angle),y,radius*MathF.Sin(angle)));
            }
            Require(values.All(float.IsFinite)&&values.Max()-values.Min()>.004f,$"Style {style} has no actual geometric surface variation");
            signatures.Add(string.Join(",",values.Select(v=>MathF.Round(v*10000))));
            var smooth=new BlobVisualField(pipeline.features,pipeline.dna,new[]{"flesh"},.08f,false);
            var projection=new BlobPositiveProjection(pipeline.features,pipeline.dna);
            for(int i=0;i<40;i++){var p=new Vector3(MathF.Sin(i*2.1f)*4,MathF.Cos(i*.71f)*2,MathF.Sin(i*.41f)*3);Require(Math.Abs(projection.Evaluate(p)-pipeline._positive_field(p))<.0001,"Cached structural projection changed the positive field");}
            Require(Math.Abs(smooth.Evaluate(Vector3.Left))<.00001f,"Smooth base stage contains cosmetic displacement");
            for(int i=0;i<180;i++){var p=new Vector3(MathF.Sin(i*2.1f)*4,MathF.Cos(i*.71f)*2,MathF.Sin(i*.41f)*3);var fast=field.Owners(p);var slow=field.Owners(p,false);Require(fast.Owner.Id==slow.Owner.Id&&fast.Other.Id==slow.Other.Id&&fast.Nearest==slow.Nearest&&fast.Second==slow.Second,"Accelerated attribute search changed exact owner selection");}
        }
        Require(signatures.Count==6,"Skin styles share the same geometry");
        using(var regionalPipeline=new BlobOrganismPipeline())
        {
            regionalPipeline.dna=blueprint.plan(17,"contractile",new D());
            regionalPipeline._feature("core",-1,1,Vector3.Zero,Vector3.One,"flesh");
            regionalPipeline._feature("inflated_sac",0,3,Vector3.Right*2,Vector3.One*.5f,"sac");
            regionalPipeline._feature("porous_mantle",0,3,Vector3.Left*2,Vector3.One*.5f,"sponge");
            regionalPipeline._feature("boil_nodule",0,5,Vector3.Up*2,Vector3.One*.4f,"sac");
            var regions=new BlobRegionalSurface(regionalPipeline.dna,regionalPipeline.features);
            var sac=regions.Sample(Vector3.Right*2);var pores=regions.Sample(Vector3.Left*2);var boils=regions.Sample(Vector3.Up*2);var empty=regions.Sample(Vector3.Back*4);
            Require(sac.X>.8f&&sac.Z<.1f&&pores.Z>.8f&&pores.Y<.1f&&boils.Y>.8f&&boils.Z<.1f&&empty.Y==0&&empty.Z==0,"Anatomical regions are not separated or paint holes/boils on unrelated tissue");
        }
        Require(BlobDeformationBindings.RootBlendWeight(0,.2f)==0&&BlobDeformationBindings.RootBlendWeight(.2f,.2f)==1&&Math.Abs(BlobDeformationBindings.RootBlendWeight(.1f,.2f)-.5f)<.0001f,"Chain collar no longer anchors smoothly to the body");
        var distorted=new BlobFaceShape(new Vector4(.38f,.26f,.32f,.46f),new Vector4(.22f,-.44f,1,1),1,new Vector2(.25f,-.38f),1);
        Require(!distorted.HasEye(1)&&distorted.HasEye(-1),"Incomplete face DNA was not respected");
        for(int i=0;i<30;i++)
        {
            float y=-.8f+i*1.6f/29;
            float left=distorted.Relief(new Vector3(-.00001f,y,1)),right=distorted.Relief(new Vector3(.00001f,y,1));
            Require(Math.Abs(left-right)<.001f,"Distorted facial relief contains a centerline discontinuity");
        }
        Require(BlobContactFeedback.IsWaterContact(true,.5f,0,.4f)&&!BlobContactFeedback.IsWaterContact(false,.5f,0,.4f)&&!BlobContactFeedback.IsWaterContact(true,.5f,.6f,.4f)&&!BlobContactFeedback.IsWaterContact(true,.5f,0,1.1f),"Water contact classification is invalid");
        for(int style=0;style<4;style++)
        {
            var face=new BlobFaceShape(new Vector4(.40f,.21f,.32f,.46f),new Vector4(.22f,-.44f,1,1),style);
            float nose=face.Relief(new Vector3(0,.22f-.32f*.85f,1));
            float lip=face.Relief(new Vector3(0,-.44f-.08f,1));
            float slit=face.Relief(new Vector3(0,-.44f,1));
            var pupil=face.Pigment(new Vector3(.40f,.22f,1),new Color(.30f,.24f,.18f));
            Require(nose>.15f&&lip>slit+.10f&&pupil.R<.10f,$"Face style {style} does not have readable nose, mouth and eye structure");
            Require(face.LandmarkWeight(new Vector3(.40f,.22f,1))>.95f,"Eye is not a high-detail region");
        }
        for(int style=4;style<=5;style++)
        {
            var maw=new BlobFaceShape(new Vector4(.48f,.14f,.22f,.46f),new Vector4(.43f,-.22f,1,1),style,new Vector2(.15f,-.16f));
            var center=new Vector3(0,-.22f,1);var rim=maw.MawToothSite(0);
            Require(maw.Relief(center)<-.18f&&maw.Relief(rim)>maw.Relief(center)+.18f&&maw.WetOrganMasks(center).Y>.8f,"Maw did not create a recessed wet opening and raised rim");
            Require(maw.LandmarkWeight(center)>.9f&&rim.IsFinite(),"Maw landmarks are not valid refinement/attachment targets");
        }
    }
    private D Generate(long seed,int quality,D options,string mode="contractile")
    {
        using var pipeline=new BlobOrganismPipeline();
        var data=pipeline.build(seed,quality,mode,7,null,options);
        Require(!data.ContainsKey("error")&&!data.ContainsKey("cancelled"),$"Blob {seed}/{quality} failed: {data}");
        var stats=data["statistics"].AsGodotDictionary();var body=data["body"].AsGodotDictionary();
        var vertices=body["vertices"].AsVector3Array();var indices=body["indices"].AsInt32Array();var normals=body["normals"].AsVector3Array();
        Require(vertices.Length>100&&indices.Length>300,"Missing generated surface");
        var incidence=new Dictionary<(int,int),(int Count,int Direction)>(indices.Length/2);
        void Edge(int a,int b){var key=a<b?(a,b):(b,a);incidence.TryGetValue(key,out var old);incidence[key]=(old.Count+1,old.Direction+(a<b?1:-1));}
        bool trianglesValid=vertices.All(v=>v.IsFinite())&&normals.Length==vertices.Length&&normals.All(n=>n.IsFinite())&&indices.Length%3==0;
        for(int i=0;i+2<indices.Length;i+=3)
        {
            int a=indices[i],b=indices[i+1],c=indices[i+2];
            if((uint)a>=(uint)vertices.Length||(uint)b>=(uint)vertices.Length||(uint)c>=(uint)vertices.Length){trianglesValid=false;break;}
            if(a==b||b==c||c==a||(vertices[b]-vertices[a]).Cross(vertices[c]-vertices[a]).LengthSquared()<1e-16f)trianglesValid=false;
            Edge(a,b);Edge(b,c);Edge(c,a);
        }
        Require(trianglesValid&&incidence.Values.All(v=>v.Count==2&&v.Direction==0),"Final body is not an oriented closed triangle surface");
        if(OS.GetCmdlineUserArgs().Contains("review-diagnostics"))
        {
            var geometric=new Vector3[vertices.Length];
            for(int i=0;i<indices.Length;i+=3)
            {
                int a=indices[i],b=indices[i+1],c=indices[i+2];
                var face=-(vertices[b]-vertices[a]).Cross(vertices[c]-vertices[a]);
                geometric[a]+=face;geometric[b]+=face;geometric[c]+=face;
            }
            int bad=0,opposing=0;double angleSum=0,maximumAngle=0;
            for(int i=0;i<vertices.Length;i++)
            {
                if(!normals[i].IsFinite()||normals[i].LengthSquared()<.90f||normals[i].LengthSquared()>1.10f)bad++;
                float dot=Math.Clamp(normals[i].Normalized().Dot(geometric[i].Normalized()),-1,1);
                if(dot<0)opposing++;
                double angle=Math.Acos(dot)*180/Math.PI;angleSum+=angle;maximumAngle=Math.Max(maximumAngle,angle);
            }
            GD.Print($"BLOB_NORMAL_DIAGNOSTIC seed={seed} vertices={vertices.Length} invalid_or_nonunit={bad} opposing_geometric={opposing} mean_geometric_angle={angleSum/vertices.Length:F3} max_geometric_angle={maximumAngle:F3}");
            if(body.TryGetValue("shell_conditioning",out var conditioning))
                GD.Print($"BLOB_SHELL_CONDITIONING seed={seed} {conditioning}");
            if(body.TryGetValue("field_bounds_probe",out var boundsProbe))
                GD.Print($"BLOB_FIELD_BOUNDS_PROBE seed={seed} {Json.Stringify(boundsProbe)}");
            var lobules=data["features"].AsGodotArray().Select(value=>value.AsGodotDictionary())
                .Where(feature=>feature.TryGetValue("loaded_lobule",out var flag)&&flag.AsBool()).ToArray();
            var owners=body["feature_ids"].AsInt32Array();using var lobuleRecords=new Godot.Collections.Array();
            foreach(var feature in lobules)
                lobuleRecords.Add(new D{["id"]=feature["id"],["parent"]=feature["parent"],["center"]=feature["center"],["radii"]=feature["radii"],
                    ["nearest_owned_body_vertices"]=owners.Count(id=>id==feature["id"].AsInt32())});
            int declared=data["dna"].AsGodotDictionary().TryGetValue("loaded_lobules",out var lobuleCount)?lobuleCount.AsInt32():0;
            Require(declared==lobules.Length&&declared is >=0 and <=6,"Loaded lobule count disagrees with its bounded authored features");
            GD.Print($"BLOB_LOADED_LOBULES seed={seed} dna_count={declared} features={Json.Stringify(lobuleRecords)}");
        }
        CheckCanopyOpenings(data,vertices,indices);
        Require(body["colors"].AsColorArray().Length==vertices.Length&&body["feature_ids"].AsInt32Array().Length==vertices.Length&&body["binds"].AsFloat32Array().Length==vertices.Length*4&&body["chain_binds"].AsFloat32Array().Length==vertices.Length*4,"Geometry lost vertex attributes or skin bindings");
        var uv=body["uvs"].AsVector2Array();var uv2=body["uvs2"].AsVector2Array();
        var colors=body["colors"].AsColorArray();
        var regional=body["regions"].AsFloat32Array();Require(regional.Length==vertices.Length*4&&regional.All(v=>float.IsFinite(v)&&v>=0&&v<=1),"Body regional field buffer is invalid");
        Require(uv.Length==vertices.Length&&uv2.Length==vertices.Length&&uv.All(v=>v.IsFinite()&&v.X>=0&&v.X<=12)&&uv2.All(v=>v.IsFinite()&&v.X>=0&&v.X<=12&&v.Y>=0&&v.Y<=1),"Regional material attributes are invalid");
        Require(colors.All(c=>float.IsFinite(c.R)&&float.IsFinite(c.G)&&float.IsFinite(c.B)&&Math.Max(c.R,Math.Max(c.G,c.B))<=.30f),"Body pigment escaped the charcoal/violet palette");
        foreach(string name in new[]{"lod_medium","lod_far"})
        {
            var level=body[name].AsInt32Array();
            Require(level.Length<=indices.Length&&BlobLocalRefinement.ValidateClosed(vertices,level,normals),"Body LOD is not a valid shared-attribute closed mesh");
        }
        int chainCount=data["rig"].AsGodotDictionary()["chains"].AsGodotArray().Count;
        Require(chainCount<=BlobDeformationBindings.MAX_CHAINS,"Generated chain count exceeded the shader allocation");
        using var seatingCheck=new BlobSurfaceAttachments();
        var occupiedTips=data["appendages"].AsGodotArray().Select(part=>part.AsGodotDictionary()["feature"].AsGodotDictionary())
            .Where(feature=>feature.TryGetValue("bulb",out var bulb)&&bulb.AsBool())
            .Select(feature=>feature["parent"].AsInt32()).ToHashSet();
        foreach(var value in data["appendages"].AsGodotArray())
        {
            var entry=value.AsGodotDictionary();var mesh=entry["mesh"].AsGodotDictionary();var v=mesh["vertices"].AsVector3Array();var n=mesh["normals"].AsVector3Array();
            var binds=mesh["binds"].AsFloat32Array();var cb=mesh["chain_binds"].AsFloat32Array();var anchors=mesh["anchors"].AsFloat32Array();
            var anatomical=entry["feature"].AsGodotDictionary();
            if(anatomical["feature_type"].AsString()=="hanging_tissue")
            {
                Require(anatomical.ContainsKey("surface_attachment"),"Hanging tissue has no actual surface seat");
                var seat=anatomical["surface_attachment"].AsGodotDictionary();var supportingVertices=vertices;var supportingIndices=indices;
                if(seat.TryGetValue("module",out var moduleId))
                {
                    var support=data["appendages"].AsGodotArray().Select(raw=>raw.AsGodotDictionary()).FirstOrDefault(part=>part["feature"].AsGodotDictionary()["id"].AsInt32()==moduleId.AsInt32());
                    Require(support is not null,"Hanging tissue references an absent local module");
                    var supportMesh=support!["mesh"].AsGodotDictionary();supportingVertices=supportMesh["vertices"].AsVector3Array();supportingIndices=supportMesh["indices"].AsInt32Array();
                }
                int triangle=seat["triangle"].AsInt32();var point=seat["point"].AsVector3();
                Require(triangle>=0&&triangle%3==0&&triangle+2<supportingIndices.Length,"Hanging tissue references an invalid support triangle");
                var onTriangle=seatingCheck._closest_triangle(point,supportingVertices[supportingIndices[triangle]],supportingVertices[supportingIndices[triangle+1]],supportingVertices[supportingIndices[triangle+2]]);
                var buried=point-seat["normal"].AsVector3()*seat["burial"].AsSingle();
                Require(point.DistanceTo(onTriangle)<.0001f&&seat["burial"].AsSingle()>0,"Hanging tissue seat lies outside its final supporting surface");
                Require(buried.DistanceTo(mesh["centerline"].AsVector3Array()[0])<.0001f,"Hanging tissue geometry detached from its buried root");
            }
            if(anatomical.TryGetValue("body_seated_rib",out var rib)&&rib.AsBool())
            {
                Require(anatomical.ContainsKey("surface_attachment")&&anatomical.ContainsKey("end_attachment"),"An inter-lobe rib is missing a final body seat");
                var path=mesh["centerline"].AsVector3Array();var planned=anatomical["points"].AsGodotArray();
                foreach(bool atEnd in new[]{false,true})
                {
                    var seat=anatomical[atEnd?"end_attachment":"surface_attachment"].AsGodotDictionary();
                    int triangle=seat["triangle"].AsInt32();var point=seat["point"].AsVector3();
                    Require(triangle>=0&&triangle%3==0&&triangle+2<indices.Length,"Inter-lobe rib seat references an invalid body triangle");
                    var onTriangle=seatingCheck._closest_triangle(point,vertices[indices[triangle]],vertices[indices[triangle+1]],vertices[indices[triangle+2]]);
                    var buried=point-seat["normal"].AsVector3()*seat["burial"].AsSingle();
                    Require(point.DistanceTo(onTriangle)<.0001f&&seat["burial"].AsSingle()>0,"Inter-lobe rib seat lies outside the final body surface");
                    Require(buried.DistanceTo(atEnd?path[^1]:path[0])<.0001f&&buried.DistanceTo(planned[atEnd?planned.Count-1:0].AsVector3())<.0001f,"Published inter-lobe rib geometry detached from its body seat");
                }
            }
            if(anatomical.TryGetValue("surface_finish_vertices",out var finish))
            {
                Require(finish.AsInt32()>0&&finish.AsInt32()<=v.Length*2,"Invalid number of material-matched collar vertices");
                Require(mesh["uvs"].AsVector2Array().All(q=>q.IsFinite()&&q.X>=0&&q.X<=12&&q.Y>=0&&q.Y<=1),"A finished attachment has invalid material coordinates");
                Require(mesh["uvs2"].AsVector2Array().All(q=>q.IsFinite()&&q.X>=0&&q.X<=12&&q.Y>=0&&q.Y<=1),"A finished attachment has invalid blended tissue");
            }
            if(anatomical.TryGetValue("surface_network",out var network)&&network.AsBool())
            {
                Require(anatomical.ContainsKey("surface_attachment")&&anatomical["module_seated"].AsBool(),"Connective tissue has no real surface seat");
                var seat=anatomical["surface_attachment"].AsGodotDictionary();var point=anatomical["points"].AsGodotArray()[0].AsVector3();
                Require(point.IsFinite()&&(point-seat["point"].AsVector3()).Dot(seat["normal"].AsVector3())<0,"Connective root is not buried");
                bool broadSheet=anatomical.TryGetValue("network_broad_sheet",out var broad)&&broad.AsBool();
                if(broadSheet)
                {
                    string topology=anatomical["network_topology"].AsString();
                    int holes=anatomical["network_aperture_count"].AsInt32(),sides=anatomical["network_aperture_sides"].AsInt32();
                    Require(anatomical["feature_type"].AsString() is "surface_veil" or "network_web"&&
                        (topology=="rounded_openwork_v3"&&holes==4&&sides==12&&anatomical["network_triangle_limit"].AsInt32()==296||
                         topology=="rounded_openwork_v4"&&holes==6&&sides==8&&anatomical["network_triangle_limit"].AsInt32()==296||
                         topology=="rounded_openwork_v5"&&holes==6&&sides==10&&anatomical["network_triangle_limit"].AsInt32()==328||
                         topology=="rounded_openwork_v6"&&holes==6&&sides==10&&anatomical["network_triangle_limit"].AsInt32()==BlobOrganismPipeline.NetworkBroadSheetLimit),
                        "The broader connective budget was applied outside a supported marked sheet layout");
                }
                int localLimit=anatomical.TryGetValue("network_triangle_limit",out var sheetLimit)?sheetLimit.AsInt32():240;
                Require(mesh["indices"].AsInt32Array().Length/3<=localLimit,"Connective anatomy exceeds its local detail budget");
                if(anatomical["network_bridge"].AsBool())Require(anatomical.ContainsKey("end_attachment")&&anatomical["flexibility"].AsSingle()==0,"Bridge has an independently moving attached end");
                if(anatomical.TryGetValue("network_motion_owner",out var motion))
                {
                    var source=data["appendages"].AsGodotArray().Select(x=>x.AsGodotDictionary()).FirstOrDefault(x=>x["feature"].AsGodotDictionary()["id"].AsInt32()==motion.AsInt32());
                    Require(source is not null,"Branch motion references an omitted network parent");
                    if(source is not null)
                    {
                        var parentMesh=source["mesh"].AsGodotDictionary();var pb=parentMesh["binds"].AsFloat32Array();var pa=parentMesh["anchors"].AsFloat32Array();
                        Require(binds[1]==pb[1]&&binds[2]==pb[2]&&binds[3]==pb[3]&&anchors.Take(4).SequenceEqual(pa.Take(4)),$"Seed {seed} feature {anatomical["id"]} ({anatomical["feature_type"]}) does not share motion owner {motion.AsInt32()}'s deformation field");
                    }
                }
                if(anatomical["feature_type"].AsString()=="surface_veil")Require(anatomical["veil_openings"].AsInt32()>=2&&anatomical["transparent_veil"].AsBool()&&anatomical.ContainsKey("end_attachment"),"Surface veil lost its openwork topology or seated edges");
                if(anatomical.TryGetValue("network_web",out var web)&&web.AsBool())Require(anatomical["network_supports"].AsGodotArray().Count==2&&anatomical["network_web_openings"].AsInt32()>=2,"Web lacks its two supports or perforated topology");
            }
            if(anatomical.TryGetValue("module_back_kind",out var backingKind))
            {
                int start=anatomical["module_back_start"].AsInt32(),back=anatomical["module_back_triangles"].AsInt32();
                var actual=mesh["indices"].AsInt32Array();
                Require(start>0&&back>0&&start+back<=actual.Length/3,"Tissue backing metadata does not describe its published faces");
                Require(backingKind.AsString()=="conforming_tissue"&&start<=8192&&back<=start+2048,
                    "Module tissue underside exceeded its bounded conforming allocation");
                Require(anatomical["module_back_thickness"].AsSingle()>0&&float.IsFinite(anatomical["module_back_thickness"].AsSingle()),
                    "Module tissue underside has invalid physical thickness");
                if(OS.GetCmdlineUserArgs().Contains("review-diagnostics"))
                    GD.Print($"BLOB_MODULE_BACK seed={seed} id={anatomical["id"]} kind={backingKind} front_triangles={start} back_triangles={back} total_triangles={actual.Length/3} thickness={anatomical["module_back_thickness"]}");
            }
            if(anatomical.TryGetValue("module_kind",out var module)&&module.AsString()=="nest")
            {
                Require(anatomical["module_apertures"].AsInt32()>=3&&anatomical["module_depth"].AsDouble()>.015,"Connected nest lacks real recessed chambers");
                Require(mesh["uvs"].AsVector2Array().Any(x=>(int)x.X==8),"Nest lacks cavity tissue");
                var depths=anatomical["aperture_depths"].AsFloat32Array();var diameters=anatomical["aperture_diameters"].AsFloat32Array();
                Require(depths.Length==diameters.Length&&depths.Length==anatomical["module_apertures"].AsInt32()&&depths.All(x=>float.IsFinite(x)&&x>0)&&diameters.All(x=>float.IsFinite(x)&&x>0),"Nest has invalid physical aperture measurements");
                GD.Print($"BLOB_NEST seed={seed} apertures={depths.Length} diameters={diameters.Min():F3}..{diameters.Max():F3} depths={depths.Min():F3}..{depths.Max():F3}");
            }
            string appendageType=anatomical["feature_type"].AsString();
            if(mesh.TryGetValue("centerline",out var centerline)&&!anatomical.ContainsKey("end_attachment")&&!occupiedTips.Contains(anatomical["id"].AsInt32())&&
                !(anatomical.TryGetValue("surface_network",out var isNetwork)&&isNetwork.AsBool())&&
                appendageType is not ("vascular_trunk" or "vascular_branch" or "capillary" or "anatomical_fold"))
            {
                // Locate the published tip by its retained anatomical parameter,
                // so the check survives vertex compaction and index reordering.
                var along=mesh["mechanics"].AsFloat32Array();var path=centerline.AsVector3Array();
                var tip=path[^1];float radius=anatomical["radii_profile"].AsGodotArray()[^1].AsSingle();
                var endVertices=Enumerable.Range(0,v.Length).Where(i=>along[i*4+3]>=.99999f).ToArray();
                Require(endVertices.Length>=1,$"Seed {seed} feature {anatomical["id"]} lost its anatomical tip parameter");
                float capRadius=endVertices.Max(i=>v[i].DistanceTo(tip));
                float limitRadius=Math.Max(.00035f,Math.Max(radius*.15f,data["dna"].AsGodotDictionary()["size"].AsSingle()*.0002f));
                Require(capRadius<=limitRadius,$"Seed {seed} feature {anatomical["id"]} ({appendageType}) exposes a blunt free-end disc: radius={capRadius:G5}, limit={limitRadius:G5}");
            }
            if(anatomical.TryGetValue("web_hole_cells",out var cells))Require(cells.AsInt32() is 0 or 10,"Unexpected web topology cutout budget");
            var fields=mesh["regions"].AsFloat32Array();Require(fields.Length==v.Length*4&&fields.All(x=>float.IsFinite(x)&&x>=0&&x<=1),"Appendage lost shared regional field attributes");
            Require(binds.Length==v.Length*4&&cb.Length==v.Length*4&&anchors.Length==v.Length*4&&binds.All(float.IsFinite)&&cb.All(float.IsFinite)&&anchors.All(float.IsFinite),"Appendage repair lost per-vertex motion metadata");
            bool valid=true;
            for(int i=0;i<v.Length;i++){int j=i*4;if(cb[j]<0||cb[j]>chainCount||cb[j+1]<0||cb[j+1]>1||cb[j+2]<0||cb[j+2]>chainCount||cb[j+3]<0||cb[j+3]>1||binds[j+2]<-.5f&&(cb[j]<1||cb[j+2]<1))valid=false;}
            Require(valid,"Appendage references missing or invalid chain support");
            if(mesh.TryGetValue("sheet_params",out var sheet))Require(sheet.AsVector2Array().Length==v.Length&&mesh["sheet_offsets"].AsVector2Array().Length==v.Length,"Membrane repair lost surface parameters");
            foreach(string name in new[]{"lod_medium","lod_far"})
                Require(BlobLocalRefinement.ValidateClosed(v,mesh[name].AsInt32Array(),n),"Appendage LOD is invalid");
        }
        Require(stats["lod_far_triangles"].AsInt32()>0&&stats["lod_far_triangles"].AsInt32()<=stats["lod_medium_triangles"].AsInt32()&&stats["lod_medium_triangles"].AsInt32()<=stats["triangles"].AsInt32(),"LOD triangle accounting is invalid");
        var refinement=stats["local_refinement"].AsGodotDictionary();
        int added=refinement["added_triangles"].AsInt32();
        Require(added>=0&&added<=refinement["triangle_budget"].AsInt32()&&added<=(quality==2?18000:14000),"Local triangle budget exceeded");
        Require(indices.Length/3==refinement["base_triangles"].AsInt32()+added,"Triangle accounting disagrees with actual mesh");
        int limit=quality==0?42:quality==1?62:86;
        Require(stats["grid_samples"].AsInt32()<=limit*limit*limit,"Body grid exceeded its bounded resolution");
        Require(stats["visible_far_triangles"].AsInt32()>0&&stats["visible_far_triangles"].AsInt32()<=stats["lod_far_triangles"].AsInt32(),"Distant visible triangle budget is invalid");
        Require(stats["network_count"].AsInt32()<=BlobOrganismPipeline.NetworkLimit&&stats["network_triangles"].AsInt32()<=BlobOrganismPipeline.NetworkTriangleLimit,"Connective anatomy exceeded its bounded allocation");
        Require(stats["module_triangles"].AsInt32()>=0&&stats["body_triangles"].AsInt32()+stats["module_triangles"].AsInt32()<=stats["triangles"].AsInt32(),"Local module triangle accounting is invalid");
        Require(stats["triangles"].AsInt32()>0&&stats["generation_ms"].AsDouble()>0&&double.IsFinite(stats["generation_ms"].AsDouble()),"Missing build statistics");
        var timing=stats["stage_ms"].AsGodotDictionary();Require(timing.Count>=7&&timing.Values.All(x=>double.IsFinite(x.AsDouble())&&x.AsDouble()>=0),"Generation stage timings are invalid");
        GD.Print($"BLOB_STAGES seed={seed} quality={quality} {timing}");
        BlobNetworkChecks.Check(data,Require);
        GD.Print($"BLOB_VISUAL seed={seed} quality={quality} profile={data["dna"].AsGodotDictionary()["profile"]} triangles={stats["triangles"]} local={added} projected={refinement["projected_vertices"]} grid={stats["grid_samples"]} body={stats["body_triangles"]} modules={stats["module_count"]}/{stats["module_triangles"]} lod_medium={stats["lod_medium_triangles"]} lod_far={stats["lod_far_triangles"]} visible_far={stats["visible_far_triangles"]} networks={stats["network_count"]}/{stats["network_triangles"]} veils={stats["veil_count"]} ms={stats["generation_ms"]}");
        return data;
    }
    private void CheckPassageReservation()
    {
        // Two different patches can together cap a passage even though
        // neither caps it alone. The last conflicting patch must not consume
        // the remaining strip, including when a second corridor is present.
        var direction=new Vector3(.7f,.16f,.9f).Normalized();
        var side=Vector3.Up.Cross(direction).Normalized();var up=direction.Cross(side).Normalized();
        var center=new Vector3(3,-1,2);
        using var dna=new D{["canopy_corridors"]=new Godot.Collections.Array{new D{
            ["feature_id"]=17,["center"]=center,["direction"]=direction,["width"]=1f,["height"]=1f,["length"]=3f}}};
        var empty=Array.Empty<Vector3>();var noIndices=Array.Empty<int>();
        using var body=new D{["vertices"]=empty,["indices"]=noIndices};
        var guard=new BlobPassageClearance(dna,body);
        int[] panelIndices={0,1,2,0,2,3};
        Vector3[] Panel(float x,float width,float height,float z=0)
        {
            Vector3 Point(float px,float py)=>center+side*px+up*py+direction*z;
            return new[]{Point(x-width,-height),Point(x+width,-height),Point(x+width,height),Point(x-width,height)};
        }
        Require(guard.TryAccept(Panel(-.24f,.09f,.16f),panelIndices,out _),"First partial passage obstruction should preserve the other strips");
        Require(guard.TryAccept(Panel(0,.09f,.16f),panelIndices,out _),"Second partial obstruction should preserve the right strip");
        Require(!guard.TryAccept(Panel(.24f,.09f,.16f),panelIndices,out int conflict)&&conflict==17,
            "A local module was allowed to close the last reserved strip");
        Require(guard.TryAccept(Panel(.24f,.09f,.16f,4),panelIndices,out _),"A separated surface was rejected after a failed candidate");
        using(var report=guard.Report())
            Require(report["open_masks"].AsInt32Array().SequenceEqual(new[]{4})&&report["rejected_attempts"].AsInt32()==1,
                "Failed passage transaction changed the remaining strip");
        // Finite strip clearance is not merely a zero-width central ray.
        Require(!guard.TryAccept(Panel(.24f+.045f,.010f,.10f),panelIndices,out _),
            "A patch grazing the finite strip was not rejected");
        // Synthetic LOD triangles which close the surviving strip must use
        // the finer index level. The full level lives outside that strip.
        var lodVertices=Panel(-.24f,.09f,.16f).Concat(Panel(.24f,.09f,.16f)).ToArray();
        int[] fine={0,1,2,0,2,3,0,1,2,0,2,3};
        int[] coarse={4,5,6,4,6,7};
        using var lod=new D{["vertices"]=lodVertices,["indices"]=fine,["lod_medium"]=coarse,["lod_far"]=coarse};
        guard.PreserveLods(lod);
        Require(lod["lod_medium"].AsInt32Array().SequenceEqual(fine)&&lod["lod_far"].AsInt32Array().SequenceEqual(fine),
            "Coarser indices closed a preserved opening");
        Require(!BlobPassageClearance.TriangleHitsBox(new Vector3(2,2,0),new Vector3(2,0,2),new Vector3(0,2,2),Vector3.One*.5f),
            "Triangle AABB overlap alone rejected a separated diagonal surface");
        Require(BlobPassageClearance.TriangleHitsBox(new Vector3(-2,-2,0),new Vector3(2,-2,0),new Vector3(0,2,0),Vector3.One*.5f),
            "Triangle crossing the interior of a reserved strip was missed");
        // An obstructed body is reported rather than silently repaired by
        // discarding unrelated modules.
        using var cappedBody=new D{["vertices"]=Panel(0,.8f,.8f),["indices"]=panelIndices};
        var capped=new BlobPassageClearance(dna,cappedBody);
        using var cappedReport=capped.Report();
        Require(cappedReport["unprotected"].AsInt32()==1,"A passage with a closed body shell was falsely certified");
    }

    private void CheckCanopyOpenings(D data,Vector3[] vertices,int[] indices)
    {
        var dna=data["dna"].AsGodotDictionary();
        if(!dna.TryGetValue("canopy_corridors",out var authored))return;
        var corridors=authored.AsGodotArray();
        Require(corridors.Count is >=1 and <=4,"Raised body lost its bounded negative-space layout");
        var pads=data["features"].AsGodotArray().Select(x=>x.AsGodotDictionary())
            .Where(x=>x["feature_type"].AsString()=="belly_contact"&&x.TryGetValue("load_bearing",out var support)&&support.AsBool()).ToArray();
        Require(pads.Length>0&&pads.All(p=>p["direction"].AsVector3().IsFinite()&&Math.Abs(p["direction"].AsVector3().Y)<.001f&&
            (p["inverse_basis"].AsBasis()*Vector3.Up).Dot(Vector3.Up)>.999f),
            "A raised organism has tilted rather than gravity-aligned basal contact tissue");
        var bounds=new Aabb(vertices[0],Vector3.Zero);foreach(var point in vertices)bounds=bounds.Expand(point);
        var patches=new List<(Vector3[] Vertices,int[] Indices)>();
        var allLevels=new List<(Vector3[] Vertices,int[] Indices)>();
        var body=data["body"].AsGodotDictionary();
        allLevels.Add((vertices,body["lod_medium"].AsInt32Array()));allLevels.Add((vertices,body["lod_far"].AsInt32Array()));
        foreach(var raw in data["appendages"].AsGodotArray())
        {
            var part=raw.AsGodotDictionary();var feature=part["feature"].AsGodotDictionary();
            if(!feature.TryGetValue("module_kind",out var kind)||kind.AsString() is not ("face" or "nest" or "cavity" or "graft"))continue;
            var mesh=part["mesh"].AsGodotDictionary();var points=mesh["vertices"].AsVector3Array();
            patches.Add((points,mesh["indices"].AsInt32Array()));
            allLevels.Add((points,mesh["lod_medium"].AsInt32Array()));allLevels.Add((points,mesh["lod_far"].AsInt32Array()));
        }
        static bool Clear(Vector3 from,Vector3 delta,Vector3[] points,int[] triangles)
        {
            for(int i=0;i<triangles.Length;i+=3)
            {
                var a=points[triangles[i]];var edge1=points[triangles[i+1]]-a;var edge2=points[triangles[i+2]]-a;
                var cross=delta.Cross(edge2);double determinant=edge1.Dot(cross);
                if(Math.Abs(determinant)<1e-10)continue;
                double inverse=1/determinant;var relative=from-a;
                double u=relative.Dot(cross)*inverse;if(u<0||u>1)continue;
                var q=relative.Cross(edge1);double v=delta.Dot(q)*inverse;if(v<0||u+v>1)continue;
                double t=edge2.Dot(q)*inverse;if(t>0&&t<1)return false;
            }
            return true;
        }
        using var reservation=data["passage_clearance"].AsGodotDictionary();
        Require(reservation["unprotected"].AsInt32()==0&&reservation["chosen_masks"].AsInt32Array().Length==corridors.Count&&
            reservation["chosen_masks"].AsInt32Array().All(mask=>mask is 1 or 2 or 4),
            $"Seed {dna["seed"]} has no reserved passage in the completed body");
        GD.Print($"BLOB_PASSAGE_RESERVATION seed={dna["seed"]} rejected={reservation["rejected_attempts"]} lod_fallbacks={reservation["lod_fallbacks"]}");
        foreach(var value in corridors)
        {
            var corridor=value.AsGodotDictionary();var center=corridor["center"].AsVector3();
            Require(bounds.HasPoint(center),"Planned arch clearance lies outside the published body's footprint");
            var axis=corridor["direction"].AsVector3();var side=Vector3.Up.Cross(axis).Normalized();
            float length=corridor["length"].AsSingle(),width=corridor["width"].AsSingle();
            int unoccluded=0,allLodsOpen=0;
            foreach(float offset in new[]{-.24f,0,.24f})
            {
                var from=center+side*width*offset-axis*length*.90f;
                var delta=axis*length*1.80f;
                Require(Clear(from,delta,vertices,indices),$"Seed {dna["seed"]} published body geometry fills an architectural passage");
                if(patches.All(patch=>Clear(from,delta,patch.Vertices,patch.Indices)))
                {
                    unoccluded++;
                    if(allLevels.All(level=>Clear(from,delta,level.Vertices,level.Indices)))allLodsOpen++;
                }
            }
            Require(unoccluded>0,$"Seed {dna["seed"]} opaque anatomical patches cap an architectural passage");
            Require(allLodsOpen>0,$"Seed {dna["seed"]} a coarser mesh level closes the last shared architectural passage");
        }
    }
    private void CheckFace(D data)
    {
        var faces=data["features"].AsGodotArray().Where(v=>v.AsGodotDictionary()["feature_type"].AsString()=="embedded_face").Select(v=>v.AsGodotDictionary()).ToArray();
        Require(faces.Length>0,"Face-enabled mimic produced no face");
        var motion=new BlobFacialMotion();motion.Configure(data["rig"].AsGodotDictionary()["facial_motion"].AsGodotArray());
        var f0=faces[0];var frame0=f0["inverse_basis"].AsBasis().Transposed();var radii0=f0["radii"].AsVector3();var shape0=BlobFaceShape.Read(f0);
        var lip=f0["center"].AsVector3()+frame0*(shape0.ToothSite(0,false)*radii0);
        motion.Step(0);var a=motion.Apply(lip,1);motion.Step(1.7);var b=motion.Apply(lip,1);
        Require(a.IsFinite()&&b.IsFinite()&&a.DistanceTo(b)>1e-5f&&motion.Apply(lip,0)==lip,"Facial rig does not move a lower lip independently or cannot be disabled");
        var modules=data["appendages"].AsGodotArray().Select(v=>v.AsGodotDictionary()).Where(v=>v["feature"].AsGodotDictionary().TryGetValue("module_kind",out var k)&&k.AsString()=="face").ToArray();
        Require(modules.Length>0,"No independently seated local face mesh was produced");
        foreach(var entry in modules)
        {
            var feature=entry["feature"].AsGodotDictionary();var mesh=entry["mesh"].AsGodotDictionary();
            var vertices=mesh["vertices"].AsVector3Array();var indices=mesh["indices"].AsInt32Array();var normals=mesh["normals"].AsVector3Array();var uv=mesh["uvs"].AsVector2Array();
            Require(feature["module_apertures"].AsInt32()>=2&&feature["module_depth"].AsDouble()>.015,"Local face lacks physical aperture depth");
            Require(vertices.Length>=1000&&BlobLocalRefinement.ValidateClosed(vertices,indices,normals),"Dedicated facial geometry is not a closed high-detail surface");
            Require(uv.Any(v=>(int)v.X==12)&&uv.Any(v=>(int)v.X==8),"Mouth or socket lacks separate interior tissue");
            var collars=mesh["mechanics"].AsFloat32Array();
            Require(Enumerable.Range(0,vertices.Length).Any(i=>collars[i*4+3]>.9f),"Facial module has no buried seam collar");
            Require(Enumerable.Range(0,vertices.Length).Count(i=>collars[i*4+3]>.15f&&collars[i*4+3]<.85f)>12,"Face lacks a substantial gradual fusion zone");
        }
        var eyes=data["appendages"].AsGodotArray().Select(v=>v.AsGodotDictionary()["feature"].AsGodotDictionary()).Where(f=>f["feature_type"].AsString()=="embedded_eye").ToArray();
        Require(eyes.Length>0&&eyes.All(f=>f.TryGetValue("module_seated",out var v)&&v.AsBool()),"Visible eyes were not seated on the local aperture mesh");
    }
    private void CheckHighestQualityModules()
    {
        using var isolatedOptions=FaceOptions();
        using(var face=Generate(22,2,isolatedOptions))CheckFace(face);
        // This ordinary specimen publishes both the largest retained eight-
        // aperture nest in the review set and an embedded face. Highest quality
        // must retain them instead of silently hitting the backing allocation.
        using var defaults=new D();using var ordinary=Generate(23,2,defaults,"auto");
        var modules=ordinary["appendages"].AsGodotArray()
            .Select(part=>part.AsGodotDictionary()["feature"].AsGodotDictionary())
            .Where(feature=>feature.ContainsKey("module_kind")).ToArray();
        Require(modules.Any(feature=>feature["module_kind"].AsString()=="nest"&&feature["module_apertures"].AsInt32()>=7),
            "Highest quality silently omitted the ordinary specimen's many-aperture nest");
        Require(modules.Any(feature=>feature["module_kind"].AsString()=="face"),
            "Highest quality silently omitted the ordinary specimen's embedded face");
        GD.Print("BLOB_HIGHEST_QUALITY_MODULES isolated_face=22 ordinary_face_and_nest=23");
    }
    private void CheckGeneratedMeshes()
    {
        using var options=FaceOptions();
        using(var mimic=Generate(22,1,options))CheckFace(mimic);
        using(var draft=Generate(22,0,options))CheckFace(draft);
        CheckHighestQualityModules();
        using var noFaces=FaceOptions();noFaces["faces"]=0.0;
        using(var plain=Generate(22,0,noFaces))
            Require(!plain["features"].AsGodotArray().Any(v=>v.AsGodotDictionary()["feature_type"].AsString()=="embedded_face"),"Zero faces control ignored");
        using var porous=new D{["profile"]="porous",["body_plan"]="flattened",["surface_style"]=2,["faces"]=0.0};
        using var rooted=new D{["profile"]="rooted",["body_plan"]="elongated",["surface_style"]=3,["faces"]=0.0};
        using(var a=Generate(43,0,porous))
        using(var b=Generate(81,0,rooted))
        {
            Require(!a["body"].AsGodotDictionary()["vertices"].AsVector3Array().SequenceEqual(b["body"].AsGodotDictionary()["vertices"].AsVector3Array()),"Different body types produced identical meshes");
        }
        // Reproduce the actual reported specimens using the default generator,
        // not a forced showcase profile. Each is a cold direct pipeline build.
        var representedTissues=new HashSet<int>();var faceStyles=new HashSet<int>();int facialSpecimens=0,mixedFaces=0,modularFaces=0,modularHoles=0,grafts=0,seatedFringes=0,curtainFringes=0,structuralBands=0,networks=0,forks=0,networkWebs=0,canopyWebs=0,sideSlings=0,overheadWebs=0,fenestrations=0,veils=0;
        for(long seed=22;seed<=32;seed++)
        {
            using var defaults=new D();using var specimen=Generate(seed,0,defaults,"auto");
            var body=specimen["body"].AsGodotDictionary();networks+=specimen["statistics"].AsGodotDictionary()["network_count"].AsInt32();
            var summary=specimen["statistics"].AsGodotDictionary();veils+=summary["veil_count"].AsInt32();
            if(specimen["dna"].AsGodotDictionary().TryGetValue("canopy_corridors",out var passages))
                fenestrations+=passages.AsGodotArray().Count(value=>value.AsGodotDictionary().TryGetValue("kind",out var kind)&&kind.AsString()=="fenestration");
            Require(summary["network_count"].AsInt32()>=12,$"Ordinary seed {seed} lacks minimum connective detail");
            foreach(var entry in specimen["appendages"].AsGodotArray())
            {
                var part=entry.AsGodotDictionary()["feature"].AsGodotDictionary();
                if(part["feature_type"].AsString()=="network_fork")forks++;
                if(part["feature_type"].AsString()=="network_web")networkWebs++;
                if(part.TryGetValue("network_canopy_web",out var canopy)&&canopy.AsBool())
                {
                    canopyWebs++;
                    if(part.TryGetValue("network_canopy_style",out var style))
                    {if(style.AsString()=="side_sling")sideSlings++;else if(style.AsString()=="overhead")overheadWebs++;}
                }
            }
            foreach(var uv in body["uvs"].AsVector2Array())representedTissues.Add((int)uv.X);
            foreach(var value in specimen["appendages"].AsGodotArray()){var e=value.AsGodotDictionary();foreach(var uv in e["mesh"].AsGodotDictionary()["uvs"].AsVector2Array())representedTissues.Add((int)uv.X);if(e["feature"].AsGodotDictionary().TryGetValue("module_kind",out var k)){if(k.AsString()=="face")modularFaces++;else if(k.AsString() is "cavity" or "nest")modularHoles++;else if(k.AsString()=="graft")grafts++;}}
            foreach(var value in specimen["appendages"].AsGodotArray())
            {
                var feature=value.AsGodotDictionary()["feature"].AsGodotDictionary();
                if(feature["feature_type"].AsString()!="hanging_tissue"||!feature.ContainsKey("surface_attachment"))continue;
                seatedFringes++;
                var parent=specimen["features"].AsGodotArray()[feature["parent"].AsInt32()].AsGodotDictionary();
                if(parent.TryGetValue("canopy_curtain",out var curtain)&&curtain.AsBool())curtainFringes++;
            }
            structuralBands+=specimen["features"].AsGodotArray().Count(v=>{var q=v.AsGodotDictionary();return q["feature_type"].AsString()=="structural_muscle_band"&&q.TryGetValue("fused_path",out var fused)&&fused.AsBool();});
            int faces=specimen["features"].AsGodotArray().Count(v=>v.AsGodotDictionary()["feature_type"].AsString()=="embedded_face");
            if(faces>0)facialSpecimens++;
            if(faces>=2)mixedFaces++;
            foreach(var value in specimen["features"].AsGodotArray()){var feature=value.AsGodotDictionary();if(feature["feature_type"].AsString()=="embedded_face")faceStyles.Add(feature["face_style"].AsInt32());}
        }
        Require(facialSpecimens<=6&&mixedFaces<=2,"Recognizable faces still dominate the ordinary blob population");
        Require(modularFaces>=1&&modularHoles>=11,"Default seeds lost occasional embedded faces or distributed physical cavities");
        GD.Print($"BLOB_ANATOMY_POPULATION facial_specimens={facialSpecimens} multi_face_specimens={mixedFaces} face_modules={modularFaces} cavity_modules={modularHoles} face_styles={string.Join(',',faceStyles.OrderBy(x=>x))}");
        GD.Print($"BLOB_NETWORK_POPULATION forks={forks} webs={networkWebs} canopy_webs={canopyWebs} side_slings={sideSlings} overhead_webs={overheadWebs} fenestrations={fenestrations} veils={veils}");
        Require(grafts>=5,"Default seeds lack surface-fitted layered tissue grafts");
        Require(seatedFringes>=3&&curtainFringes>=6,"The default population lacks actual seated curtain drapes");
        Require(structuralBands>=8,"Default population lacks fused structural muscle composition");
        Require(networks>=55,"Default population lacks densely seated secondary connective anatomy");
        Require(forks>=8,"Default population lacks connected branching tissue");
        Require(veils>=11,"Ordinary population lacks translucent surface coverage");
        Require(canopyWebs>=3,"Ordinary population omits the elevated perforated tissue bands");
        Require(sideSlings>=3&&overheadWebs<=sideSlings,"Ordinary tissue canopies reverted to repeated overhead handles");
        Require(fenestrations>=3,"Ordinary population omits physical openings through the tissue canopy");
        Require(representedTissues.Count>=7,"Default specimens lack regional tissue diversity");
        foreach(long seed in new long[]{38,40,7,17,39,58,97,137}){using var defaults=new D();using var specimen=Generate(seed,0,defaults,"auto");}
        using(var options38=new D())
        {
            using(var detail38=Generate(38,1,options38,"auto"))
                Require(detail38["statistics"].AsGodotDictionary()["module_count"].AsInt32()>0,"Detailed seed 38 lost all local anatomy");
            using(var highest38=Generate(38,2,options38,"auto"))
                Require(highest38["statistics"].AsGodotDictionary()["module_count"].AsInt32()>0,"Highest quality seed 38 lost all local anatomy");
        }
        CheckCache();
        using var cancellation=new BlobBuildControls();cancellation.cancel();
        using var pipeline=new BlobOrganismPipeline();using var cancelled=pipeline.build(7,1,"auto",7,cancellation,new D());
        Require(cancelled.TryGetValue("cancelled",out var flag)&&flag.AsBool(),"Pre-cancelled build generated a published organism");
    }
    private void CheckCache()
    {
        using var cache=new BlobMeshCache();using var options=FaceOptions();options["validation_nonce"]=Time.GetTicksUsec().ToString();
        string key=cache.key(22,0,"contractile",7,options);string path=cache.DIRECTORY+"/"+key+".bin";
        try
        {
            var timer=System.Diagnostics.Stopwatch.StartNew();
            using var cold=cache.build(22,0,"contractile",7,null,options);double coldMs=timer.Elapsed.TotalMilliseconds;
            timer.Restart();using var hot=cache.build(22,0,"contractile",7,null,options);double hotMs=timer.Elapsed.TotalMilliseconds;
            Require(!cold.ContainsKey("error")&&!hot.ContainsKey("error")&&!cold["cache_hit"].AsBool()&&hot["cache_hit"].AsBool(),"Cold/cache replay did not use the expected paths");
            var a=cold["body"].AsGodotDictionary();var b=hot["body"].AsGodotDictionary();
            Require(a["vertices"].AsVector3Array().SequenceEqual(b["vertices"].AsVector3Array())&&a["indices"].AsInt32Array().SequenceEqual(b["indices"].AsInt32Array())&&a["lod_far"].AsInt32Array().SequenceEqual(b["lod_far"].AsInt32Array()),"Cached geometry or LOD changed the specimen");
            GD.Print($"BLOB_CACHE cold_ms={coldMs:F2} cached_ms={hotMs:F2}");
        }
        finally{if(FileAccess.FileExists(path))DirAccess.RemoveAbsolute(path);}
    }
    private async Task Capture(SubViewport viewport,string filename,Image? sheet=null,int slot=-1,Image? background=null)
    {
        for(int i=0;i<3;i++)
        {
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        }
        using var image=viewport.GetTexture().GetImage();
        Require(image!=null&&!image.IsEmpty()&&image.GetWidth()==viewport.Size.X,"Missing rendered blob frame");
        var colors=new HashSet<int>();
        for(int y=0;y<image!.GetHeight();y+=4)for(int x=0;x<image.GetWidth();x+=4)
        {
            var c=image.GetPixel(x,y);colors.Add(((int)(c.R*31)<<10)|((int)(c.G*31)<<5)|(int)(c.B*31));
        }
        Require(colors.Count>12,"Blob screenshot appears blank or unshaded");
        if(background is not null)
        {
            int changed=0;for(int y=0;y<image.GetHeight();y+=4)for(int x=0;x<image.GetWidth();x+=4){var a=image.GetPixel(x,y);var b=background.GetPixel(x,y);if(Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B)>.09f)changed++;}
            Require(changed>=80,"Rendered specimen did not substantially differ from the empty studio");
            GD.Print($"BLOB_RENDER {filename} changed_samples={changed} renderer={RenderingServer.GetCurrentRenderingMethod()}");
        }
        if(OS.GetCmdlineUserArgs().Contains("smoke-render"))filename=RenderingServer.GetCurrentRenderingMethod()+"-"+filename;
        Require(image.SavePng("res://data/blob-visual-validation/"+filename+".png")==Error.Ok,"Could not save rendered blob evidence");
        if(sheet is not null&&slot>=0){image.Resize(320,240,Image.Interpolation.Lanczos);if(image.GetFormat()!=Image.Format.Rgba8)image.Convert(Image.Format.Rgba8);int columns=sheet.GetWidth()/320;sheet.BlitRect(image,new Rect2I(0,0,320,240),new Vector2I(slot%columns*320,slot/columns*240));}
    }
    // Test the GPU-generated body silhouette itself, not the much weaker
    // assertion that some pixels changed when an actor was visible.
    private async Task CheckGpuBodyPose(SubViewport viewport,Node3D lab,BlobOrganism actor)
    {
        var floor=lab.GetNode<MeshInstance3D>("Floor");
        var shell=actor.render_instances[0];
        if(shell.MaterialOverride is not ShaderMaterial material)throw new InvalidOperationException("Body mask requires the real shader material");
        string original=actor.Get("locomotion").AsString();
        bool[] visibility=actor.render_instances.Select(m=>m.Visible).ToArray();
        bool effects=actor.effects_enabled;bool floorVisible=floor.Visible;
        actor.SetPhysicsProcess(false);actor.SetProcess(false);actor.simulation_enabled=false;actor.effects_enabled=false;
        floor.Visible=false;
        for(int i=1;i<actor.render_instances.Count;i++)actor.render_instances[i].Visible=false;
        material.SetShaderParameter("debug_pose_mask",true);
        try
        {
            async Task<(int Total,int Largest)> Mask(string label)
            {
                for(int i=0;i<2;i++)
                {
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                }
                using var image=viewport.GetTexture().GetImage();
                int width=image.GetWidth()/3,height=image.GetHeight()/3;
                var occupied=new bool[width*height];int count=0;
                for(int y=0;y<height;y++)for(int x=0;x<width;x++)
                {
                    var p=image.GetPixel(x*3,y*3);
                    if(p.R+p.G+p.B>1.95f&&Math.Min(p.R,Math.Min(p.G,p.B))>.54f){occupied[y*width+x]=true;count++;}
                }
                int largest=0;var queue=new Queue<int>();
                for(int i=0;i<occupied.Length;i++)
                {
                    if(!occupied[i])continue;occupied[i]=false;queue.Enqueue(i);int area=0;
                    while(queue.Count>0)
                    {
                        int current=queue.Dequeue();area++;
                        int x=current%width,y=current/width;
                        void Visit(int j){if(!occupied[j])return;occupied[j]=false;queue.Enqueue(j);}
                        if(x>0)Visit(current-1);if(x+1<width)Visit(current+1);
                        if(y>0)Visit(current-width);if(y+1<height)Visit(current+width);
                    }
                    largest=Math.Max(largest,area);
                }
                string renderer=RenderingServer.GetCurrentRenderingMethod();
                GD.Print($"BLOB_POSE_MASK {renderer} {label} pixels={count} largest={largest}");
                Require(image.SavePng($"res://data/blob-visual-validation/{renderer}-seed-28-{label}-mask.png")==Error.Ok,"Pose mask evidence could not be saved");
                return (count,largest);
            }
            actor.rest_pose_enabled=true;actor.UpdateUniforms();
            var rest=await Mask("rest");Require(rest.Total>=100&&rest.Largest>=80,"Rest body GPU mask is empty");
            actor.rest_pose_enabled=false;actor.set_locomotion("contractile");
            for(int sample=0;sample<3;sample++)
            {
                for(int step=0;step<18;step++)actor.simulate(1.0/60);
                actor.UpdateUniforms();
                var live=await Mask("pose-"+sample);
                Require(live.Total>=rest.Total*.58&&live.Largest>=rest.Largest*.53,"Animated GPU shell disappears or fragments despite finite CPU geometry");
                Require((double)live.Largest/live.Total>=(double)rest.Largest/rest.Total*.72,"Animated GPU shell breaks into disconnected regions");
            }
        }
        finally
        {
            material.SetShaderParameter("debug_pose_mask",false);
            for(int i=0;i<actor.render_instances.Count;i++)actor.render_instances[i].Visible=visibility[i];
            floor.Visible=floorVisible;actor.rest_pose_enabled=true;actor.effects_enabled=effects;actor.set_locomotion(original);
            actor.UpdateUniforms();actor.SetPhysicsProcess(true);actor.SetProcess(true);
        }
    }
    // Original, bounded HDR studio environment. The neutral lab remains
    // the control. These softbox lobes provide actual view-dependent
    // reflections to the wet shaders, not image postprocessing.
    // Close-range evidence uses the real material and fixed rest geometry,
    // never a synthetic portrait or a brightness-only screenshot assertion.
    private async Task CheckWetSurface(SubViewport viewport,Node3D lab,BlobOrganism actor,BlobLabCamera camera,string label)
    {
        var oldSize=viewport.Size;float oldCameraSize=camera.Size;var oldTransform=camera.GlobalTransform;
        string prefix=OS.GetCmdlineUserArgs().Contains("smoke-render")?RenderingServer.GetCurrentRenderingMethod()+"-":"";
        var hydration=actor.materials.Select(m=>m.GetShaderParameter("hydration_level")).ToArray();
        var micro=actor.materials.Select(m=>m.GetShaderParameter("micro_tissue_ready")).ToArray();
        async Task<Image> Frame()
        {
            for(int i=0;i<3;i++)
            {
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            }
            return viewport.GetTexture().GetImage();
        }
        int Difference(Image a,Image b,float threshold)
        {
            int changed=0;
            for(int y=0;y<a.GetHeight();y+=4)for(int x=0;x<a.GetWidth();x+=4)
            {
                var u=a.GetPixel(x,y);var v=b.GetPixel(x,y);
                if(Math.Abs(u.R-v.R)+Math.Abs(u.G-v.G)+Math.Abs(u.B-v.B)>threshold)changed++;
            }
            return changed;
        }
        try
        {
            viewport.Size=new Vector2I(1200,900);camera.Size=oldCameraSize*.65f;
            using var wet=await Frame();
            Require(wet.GetWidth()==1200&&wet.GetHeight()==900,"High-resolution close-up did not reach the requested render target");
            Require(wet.SavePng("res://data/blob-visual-validation/"+prefix+label+"-wet-macro.png")==Error.Ok,"Could not save close-range wet material");
            foreach(var mat in actor.materials)mat.SetShaderParameter("hydration_level",0.0f);
            using var dry=await Frame();
            Require(dry.SavePng("res://data/blob-visual-validation/"+prefix+label+"-dry-macro.png")==Error.Ok,"Could not save same-geometry dry comparison");
            int coatChange=Difference(wet,dry,.035f);
            Require(coatChange>=80,"Hydration control does not affect visible material at close range");
            for(int i=0;i<actor.materials.Count;i++)
            {
                actor.materials[i].SetShaderParameter("hydration_level",hydration[i]);
                actor.materials[i].SetShaderParameter("micro_tissue_ready",false);
            }
            using var coarse=await Frame();
            Require(coarse.SavePng("res://data/blob-visual-validation/"+prefix+label+"-without-microdetail.png")==Error.Ok,"Could not save microstructure control evidence");
            int microChange=Difference(wet,coarse,.015f);
            Require(microChange>=25,"The native-resolution microstructure is not visible on the rendered body");
            GD.Print($"BLOB_SURFACE_RENDER {prefix}{label} wetness_changed={coatChange} micro_changed={microChange}");
            for(int i=0;i<actor.materials.Count;i++)actor.materials[i].SetShaderParameter("micro_tissue_ready",micro[i]);
            camera.Size=oldCameraSize;
            await CaptureReferenceStudio(viewport,lab,actor,camera,label);
        }
        finally
        {
            for(int i=0;i<actor.materials.Count;i++)
            {
                actor.materials[i].SetShaderParameter("hydration_level",hydration[i]);
                actor.materials[i].SetShaderParameter("micro_tissue_ready",micro[i]);
            }
            viewport.Size=oldSize;camera.Size=oldCameraSize;camera.GlobalTransform=oldTransform;
        }
    }
    // Shared camera/material evidence for the full gate and quick art-review
    // loop. This uses actual generated meshes and the same studio as the lab.
    private async Task CaptureReferenceStudio(SubViewport viewport,Node3D lab,BlobOrganism actor,BlobLabCamera camera,string label,Image? sheet=null,int slot=-1)
    {
        var oldSize=viewport.Size;float oldCameraSize=camera.Size;var oldTransform=camera.GlobalTransform;
        var world=lab.GetNode<WorldEnvironment>("Environment");
        var key=lab.GetNode<DirectionalLight3D>("Key");var fill=lab.GetNode<DirectionalLight3D>("Fill");
        var floor=lab.GetNode<MeshInstance3D>("Floor");
        var original=world.Environment??throw new InvalidOperationException("Blob studio has no environment");
        var oldFloor=floor.MaterialOverride;float oldKey=key.LightEnergy,oldFill=fill.LightEnergy;
        using var studio=(Godot.Environment)original.Duplicate();
        using var floorMaterial=BlobReferenceStudio.CreateFloor();
        using var sky=BlobReferenceStudio.CreateSky();
        var rim=BlobReferenceStudio.CreateRim();
        try
        {
            viewport.Size=new Vector2I(1200,900);
            BlobReferenceStudio.Apply(studio,sky,key,fill);
            world.Environment=studio;floor.MaterialOverride=floorMaterial;lab.AddChild(rim);
            if(OS.GetCmdlineUserArgs().Contains("review-diagnostics"))RecordReviewState(viewport,actor,camera,floor,label);
            await Capture(viewport,label+"-studio-body",sheet,slot);
            if(OS.GetCmdlineUserArgs().Contains("review-diagnostics"))await CaptureArtDiagnostics(viewport,actor,camera,label+"-body",studio);
            camera.Size=oldCameraSize*.58f;
            await Capture(viewport,label+"-studio-macro");
            var parts=actor.anatomy["appendages"].AsGodotArray();
            var attachment=parts.Select(v=>v.AsGodotDictionary()["feature"].AsGodotDictionary())
                .Where(v=>v.ContainsKey("surface_finish_vertices")&&v.ContainsKey("surface_attachment"))
                .OrderByDescending(v=>v["radii"].AsVector3().X).FirstOrDefault();
            float scale=actor.anatomy["dna"].AsGodotDictionary()["size"].AsSingle();
            if(attachment is not null)
            {
                var seat=attachment["surface_attachment"].AsGodotDictionary();
                var focus=actor.body.GlobalPosition+seat["point"].AsVector3();
                var outward=(seat["normal"].AsVector3()+Vector3.Up*.14f).Normalized();
                if(outward.LengthSquared()>.5f&&Math.Abs(outward.Y)<.95f)
                {
                    camera.Size=Math.Max(scale*.52f,attachment["radii"].AsVector3().X*7f);
                    camera.GlobalPosition=focus+outward*Math.Max(scale*3,3);camera.LookAt(focus);
                    await Capture(viewport,label+"-studio-attachment");
                    if(OS.GetCmdlineUserArgs().Contains("review-diagnostics"))await CaptureArtDiagnostics(viewport,actor,camera,label+"-attachment",studio);
                }
            }
            if(OS.GetCmdlineUserArgs().Contains("review-render"))
            {
                // Compare membrane thickness and attachment transitions at the
                // real surface, not an artificially isolated material swatch.
                var membrane=parts.Select(v=>v.AsGodotDictionary())
                    .Where(v=>v["feature"].AsGodotDictionary().ContainsKey("network_aperture_rings"))
                    .OrderByDescending(v=>v["mesh"].AsGodotDictionary()["vertices"].AsVector3Array()
                        .Aggregate(new Aabb(v["mesh"].AsGodotDictionary()["vertices"].AsVector3Array()[0],Vector3.Zero),(box,p)=>box.Expand(p)).Size.LengthSquared())
                    .FirstOrDefault();
                if(membrane is not null)
                {
                    var vertices=membrane["mesh"].AsGodotDictionary()["vertices"].AsVector3Array();
                    var box=new Aabb(vertices[0],Vector3.Zero);foreach(var p in vertices)box=box.Expand(p);
                    var focus=actor.body.GlobalPosition+box.GetCenter();
                    var direction=(oldTransform.Origin-focus).Normalized();
                    camera.Size=Math.Max(scale*.55f,box.Size.Length()*1.15f);
                    camera.GlobalPosition=focus+direction*Math.Max(scale*3,3);camera.LookAt(focus);
                    await Capture(viewport,label+"-studio-membrane");
                }
            }
        }
        finally
        {
            rim.Free();world.Environment=original;floor.MaterialOverride=oldFloor;
            key.LightEnergy=oldKey;fill.LightEnergy=oldFill;
            viewport.Size=oldSize;camera.Size=oldCameraSize;camera.GlobalTransform=oldTransform;
        }
    }
    private void RecordReviewState(SubViewport viewport,BlobOrganism actor,BlobLabCamera camera,MeshInstance3D floor,string label)
    {
        static float[] Point(Vector3 p)=>new[]{p.X,p.Y,p.Z};
        static float[] Transform(Transform3D t)=>new[]{t.Basis.X.X,t.Basis.X.Y,t.Basis.X.Z,t.Basis.Y.X,t.Basis.Y.Y,t.Basis.Y.Z,
            t.Basis.Z.X,t.Basis.Z.Y,t.Basis.Z.Z,t.Origin.X,t.Origin.Y,t.Origin.Z};
        var normal=floor.GlobalBasis.Y.Normalized();var ground=floor.GlobalPosition;var transform=actor.body.GlobalTransform;
        var body=actor.anatomy["body"].AsGodotDictionary()["vertices"].AsVector3Array();
        float threshold=actor.anatomy["dna"].AsGodotDictionary()["size"].AsSingle()*.02f;
        float bodyMinimum=float.PositiveInfinity,appendageMinimum=float.PositiveInfinity;int nearGround=0;
        foreach(var p in body)
        {
            float distance=(transform*p-ground).Dot(normal);bodyMinimum=Math.Min(bodyMinimum,distance);
            if(distance>=-threshold&&distance<=threshold)nearGround++;
        }
        foreach(var part in actor.anatomy["appendages"].AsGodotArray())
            foreach(var p in part.AsGodotDictionary()["mesh"].AsGodotDictionary()["vertices"].AsVector3Array())
                appendageMinimum=Math.Min(appendageMinimum,(transform*p-ground).Dot(normal));
        using var record=new D{["camera_projection"]=camera.Projection.ToString(),["camera_size"]=camera.Size,
            ["camera_transform"]=Transform(camera.GlobalTransform),["body_transform"]=Transform(transform),
            ["viewport_width"]=viewport.Size.X,["viewport_height"]=viewport.Size.Y,["floor_origin"]=Point(ground),["floor_normal"]=Point(normal),
            ["rest_pose"]=actor.rest_pose_enabled,["leg_support"]=actor.solver.use_leg_support,["body_floor_clearance"]=bodyMinimum,
            ["appendage_floor_clearance"]=float.IsFinite(appendageMinimum)?appendageMinimum:bodyMinimum,
            ["body_near_floor_vertices"]=nearGround,["near_floor_distance"]=threshold};
        using var file=Godot.FileAccess.Open("res://data/blob-visual-validation/"+label+"-review-state.json",Godot.FileAccess.ModeFlags.Write);
        Require(file is not null,"Could not save review camera and ground-contact state");
        file!.StoreString(Json.Stringify(record,"  "));
        GD.Print($"BLOB_REVIEW_GROUND {label} body_clearance={bodyMinimum:G5} near_floor_vertices={nearGround} leg_support={actor.solver.use_leg_support}");
    }
    private static MeshInstance3D[] ResidueNodes(BlobOrganism actor)=>actor.GetChildren().OfType<MeshInstance3D>()
        .Where(node=>!node.IsQueuedForDeletion()&&node.MaterialOverride is ShaderMaterial material&&
            material.Shader?.ResourcePath.EndsWith("/blob_contact_residue.gdshader",StringComparison.Ordinal)==true).ToArray();
    private async Task CaptureContactPool(SubViewport viewport,BlobOrganism actor,BlobLabCamera camera,MeshInstance3D mark,string label)
    {
        var oldTransform=camera.GlobalTransform;float oldCameraSize=camera.Size;var oldSize=viewport.Size;
        bool bodyVisible=actor.body.Visible;var marks=ResidueNodes(actor);var visible=marks.Select(node=>node.Visible).ToArray();
        try
        {
            // Explicitly isolated residue evidence. The whole live actor and
            // observer-created footprint are captured separately beforehand.
            actor.body.Visible=false;viewport.Size=new Vector2I(1200,900);
            var focus=mark.GlobalPosition;camera.Size=Math.Max(1.2f,Math.Max(mark.GlobalBasis.X.Length(),mark.GlobalBasis.Z.Length())*1.75f);
            camera.GlobalPosition=focus+new Vector3(.55f,1.25f,1.2f).Normalized()*3;camera.LookAt(focus);
            foreach(var node in marks)node.Visible=false;
            await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
            using var background=viewport.GetTexture().GetImage();
            for(int i=0;i<marks.Length;i++)marks[i].Visible=visible[i]&&marks[i].GetInstanceId()==mark.GetInstanceId();
            await Capture(viewport,label,background:background);
            if(mark.MaterialOverride is ShaderMaterial material&&!material.GetShaderParameter("water_ripple").AsBool())
            {
                // Inspect the real shaded dry-pool plane from its normal:
                // displacement cannot shift the UV margin sideways in this
                // orthographic view. Freeze effects and remove unrelated drops
                // for the two-frame differential image.
                var overlays=actor.GetChildren().OfType<GeometryInstance3D>()
                    .Where(node=>node.GetInstanceId()!=mark.GetInstanceId()).ToArray();
                var overlayVisibility=overlays.Select(node=>node.Visible).ToArray();
                bool processing=actor.IsProcessing(),physics=actor.IsPhysicsProcessing();
                try
                {
                    actor.SetProcess(false);actor.SetPhysicsProcess(false);
                    foreach(var node in overlays)node.Visible=false;
                    camera.GlobalPosition=focus+mark.GlobalBasis.Y.Normalized()*3;
                    camera.LookAt(focus,mark.GlobalBasis.Z.Normalized());
                    mark.Visible=false;
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    using var empty=viewport.GetTexture().GetImage();
                    mark.Visible=true;
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    using var filled=viewport.GetTexture().GetImage();
                    bool Changed(float x,float z)
                    {
                        var pixel=camera.UnprojectPosition(mark.ToGlobal(new Vector3(x,0,z)));
                        int ix=(int)MathF.Round(pixel.X),iy=(int)MathF.Round(pixel.Y);
                        Require(ix>=0&&ix<filled.GetWidth()&&iy>=0&&iy<filled.GetHeight(),
                            "Residue boundary sample escaped the review viewport");
                        var a=filled.GetPixel(ix,iy);var b=empty.GetPixel(ix,iy);
                        return Math.Abs(a.R-b.R)+Math.Abs(a.G-b.G)+Math.Abs(a.B-b.B)>.035f;
                    }
                    int border=0,center=0;
                    for(int i=0;i<=10;i++)
                    {
                        float t=-.40f+i*.08f;
                        if(Changed(-.485f,t))border++;if(Changed(.485f,t))border++;
                        if(Changed(t,-.485f))border++;if(Changed(t,.485f))border++;
                    }
                    for(int x=-2;x<=2;x++)for(int z=-2;z<=2;z++)
                        if(Changed(x*.075f,z*.075f))center++;
                    Require(center>=16&&border==0,"Dry slime coverage reaches its plane boundary or has no visible interior");
                    GD.Print($"BLOB_RESIDUE_BOUNDARY {label} interior={center}/25 changed_margin={border}/44");
                }
                finally
                {
                    for(int i=0;i<overlays.Length;i++)if(GodotObject.IsInstanceValid(overlays[i]))overlays[i].Visible=overlayVisibility[i];
                    actor.SetProcess(processing);actor.SetPhysicsProcess(physics);
                }
            }
        }
        finally
        {
            for(int i=0;i<marks.Length;i++)if(GodotObject.IsInstanceValid(marks[i]))marks[i].Visible=visible[i];
            actor.body.Visible=bodyVisible;camera.GlobalTransform=oldTransform;camera.Size=oldCameraSize;viewport.Size=oldSize;
        }
    }
    private async Task CheckContactPools(SubViewport viewport,BlobOrganism actor,BlobLabCamera camera,string label)
    {
        var feedback=actor.ContactFeedback!;actor.travel_enabled=false;actor.playback_rate=1;
        feedback.Reset();
        var point=actor.GlobalPosition+camera.GlobalBasis.X*1.2f;point.Y=actor.GlobalPosition.Y;
        Require(feedback.EmitContact(new BlobContactFeedback.Contact(point,Vector3.Up,false,.3f,true)),"Dry contact pool rejected a valid footprint");
        feedback.Update(1.0/60,0);
        var nodes=ResidueNodes(actor);var allocation=nodes.Select(node=>node.GetInstanceId()).OrderBy(id=>id).ToArray();
        Require(nodes.Length is >0 and <=4&&feedback.ActiveMarks==1,"A dry footprint did not use the bounded mark pool");
        var dry=nodes.Single(node=>node.Visible);var material=(ShaderMaterial)dry.MaterialOverride!;
        var normal=dry.GlobalBasis.Y.Normalized();var tangent=dry.GlobalBasis.X.Normalized();
        float initialWidth=dry.GlobalBasis.X.Length(),initialDeposit=material.GetShaderParameter("deposit").AsSingle();
        ulong sharedMesh=dry.Mesh!.GetInstanceId();
        var compatibleNormal=new Vector3(.16f,.98f,.03f).Normalized();
        for(int i=0;i<32;i++)
        {
            var nearby=point+new Vector3(MathF.Sin(i)*.018f,0,MathF.Cos(i)*.018f);
            Require(feedback.EmitContact(new BlobContactFeedback.Contact(nearby,compatibleNormal,false,.9f,true)),"Compatible repeated contact was rejected");
            feedback.Update(.01,0);
        }
        var footprint=material.GetShaderParameter("footprint").AsVector2();
        Require(feedback.ActiveMarks==1&&dry.Visible&&dry.GlobalBasis.X.Length()>initialWidth&&
            material.GetShaderParameter("deposit").AsSingle()>initialDeposit,"Nearby dry contacts failed to coalesce into the original growing deposit");
        Require(dry.GlobalBasis.Y.Normalized().Dot(normal)>.99999f&&dry.GlobalBasis.X.Normalized().Dot(tangent)>.99999f,
            "A compatible tilted contact rotated an established ground deposit");
        Require(footprint.X<=1.1501f&&footprint.Y<=1.8001f&&
            Math.Abs(footprint.X-dry.GlobalBasis.X.Length())<.0001f&&Math.Abs(footprint.Y-dry.GlobalBasis.Z.Length())<.0001f&&
            material.GetShaderParameter("deposit").AsSingle()<=1,"Merged contact dimensions or deposition escaped their physical bounds");
        Require(ResidueNodes(actor).Select(node=>node.GetInstanceId()).OrderBy(id=>id).SequenceEqual(allocation)&&
            ResidueNodes(actor).All(node=>node.Mesh!.GetInstanceId()==sharedMesh),"Repeated deposits rebuilt their pooled nodes or shared mesh");
        await CaptureContactPool(viewport,actor,camera,dry,label+"-coalesced-contact-pool");
        // Water remains a separately labelled synthetic-plane fixture. It
        // must not absorb or replace the existing dry deposit at the same site.
        Require(feedback.EmitContact(new BlobContactFeedback.Contact(point,Vector3.Up,true,.9f,false)),"Water splash pool rejected a valid contact");
        feedback.Update(.05,0);
        var water=ResidueNodes(actor).Single(node=>node.Visible&&((ShaderMaterial)node.MaterialOverride!).GetShaderParameter("water_ripple").AsBool());
        Require(feedback.ActiveMarks==2&&dry.Visible&&!material.GetShaderParameter("water_ripple").AsBool(),"Water merged into an existing dry slime deposit");
        await CaptureContactPool(viewport,actor,camera,water,label+"-synthetic-water-pool");
        for(int i=0;i<10;i++)
        {
            Require(feedback.EmitContact(new BlobContactFeedback.Contact(point+Vector3.Right*(3+i*2),Vector3.Up,false,.8f,true)),"Separated valid contact was rejected");
            feedback.Update(.01,0);
            Require(feedback.ActiveMarks<=4&&feedback.ActiveDrops<=12,"Contact feedback exceeded its pool budget");
        }
        Require(ResidueNodes(actor).Select(node=>node.GetInstanceId()).OrderBy(id=>id).SequenceEqual(allocation),"Pool recycling allocated new residue nodes");
        for(int i=0;i<600;i++)feedback.Update(.05,0);
        Require(feedback.ActiveMarks==0&&feedback.ActiveDrops==0&&ResidueNodes(actor).Length==nodes.Length,
            "Contact residue failed to expire or discarded its reusable nearby pool");
        GD.Print($"BLOB_CONTACT_POOL {label} width={footprint.X:F4} length={footprint.Y:F4} merged_hits=32 nodes={nodes.Length} expired_after=30s");
    }
    // Optional same-camera geometry diagnosis. These temporary meshes are
    // built from published buffers and use no tissue or deformation shaders.
    private async Task CaptureArtDiagnostics(SubViewport viewport,BlobOrganism actor,BlobLabCamera camera,string label,Godot.Environment environment)
    {
        var previousVisibility=actor.render_instances.Select(instance=>instance.Visible).ToArray();
        bool previousProcess=actor.IsProcessing();actor.SetProcess(false);
        var root=new Node3D{Name="ArtDiagnosticMeshes"};actor.body.AddChild(root);
        var entries=new List<(int Id,string Group,MeshInstance3D Instance,Color Color)>();
        var identityMaterials=new List<StandardMaterial3D>();
        using var records=new Godot.Collections.Array();
        using var clay=new StandardMaterial3D{AlbedoColor=new Color(.42f,.43f,.46f),Roughness=.9f,Metallic=0,MetallicSpecular=.2f};
        void Add(D mesh,int id,string group,string kind,int parent)
        {
            var vertices=mesh["vertices"].AsVector3Array();var indices=mesh["indices"].AsInt32Array();
            if(vertices.Length==0||indices.Length==0)return;
            using var arrays=new Godot.Collections.Array();arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex]=vertices;arrays[(int)Mesh.ArrayType.Normal]=mesh["normals"];
            arrays[(int)Mesh.ArrayType.Index]=indices;
            using var nativeMesh=new ArrayMesh();nativeMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
            var instance=new MeshInstance3D{Mesh=nativeMesh,MaterialOverride=clay};root.AddChild(instance);
            uint code=unchecked((uint)(id+2)*2654435761u)&0x00ffffffu;
            var color=id<0?new Color(.12f,.12f,.12f):new Color(((code>>16)&255)/255f,((code>>8)&255)/255f,(code&255)/255f);
            entries.Add((id,group,instance,color));
            var projected=vertices.Select(vertex=>camera.UnprojectPosition(actor.body.ToGlobal(vertex))).ToArray();
            var minimum=projected.Aggregate((a,b)=>a.Min(b));var maximum=projected.Aggregate((a,b)=>a.Max(b));
            records.Add(new D{["id"]=id,["group"]=group,["type"]=kind,["parent"]=parent,["triangles"]=indices.Length/3,
                ["color"]=color.ToHtml(false),["screen_min"]=minimum,["screen_max"]=maximum});
        }
        try
        {
            foreach(var instance in actor.render_instances)instance.Visible=false;
            Add(actor.anatomy["body"].AsGodotDictionary(),-1,"body","body",-1);
            foreach(var value in actor.anatomy["appendages"].AsGodotArray())
            {
                var part=value.AsGodotDictionary();var feature=part["feature"].AsGodotDictionary();
                bool network=feature.TryGetValue("surface_network",out var flag)&&flag.AsBool();
                string group=network?"networks":feature.ContainsKey("module_kind")?"modules":"appendages";
                Add(part["mesh"].AsGodotDictionary(),feature["id"].AsInt32(),group,feature["feature_type"].AsString(),feature["parent"].AsInt32());
            }
            await Capture(viewport,label+"-diagnostic-clay");
            foreach(var entry in entries)entry.Instance.Visible=entry.Group is "body" or "modules";
            await Capture(viewport,label+"-diagnostic-body-modules");
            foreach(var entry in entries)entry.Instance.Visible=entry.Group=="networks";
            await Capture(viewport,label+"-diagnostic-networks");
            foreach(var entry in entries)entry.Instance.Visible=entry.Group=="appendages";
            await Capture(viewport,label+"-diagnostic-appendages");
            foreach(var entry in entries)
            {
                entry.Instance.Visible=true;
                var material=new StandardMaterial3D{AlbedoColor=entry.Color,ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded};
                identityMaterials.Add(material);entry.Instance.MaterialOverride=material;
            }
            var originalTone=environment.TonemapMode;
            environment.TonemapMode=Godot.Environment.ToneMapper.Linear;
            try{await Capture(viewport,label+"-diagnostic-feature-ids");}
            finally{environment.TonemapMode=originalTone;}
            using var file=Godot.FileAccess.Open("res://data/blob-visual-validation/"+label+"-diagnostic-features.json",Godot.FileAccess.ModeFlags.Write);
            Require(file is not null,"Could not save diagnostic feature identity map");
            file!.StoreString(Json.Stringify(records,"  "));
        }
        finally
        {
            root.Free();foreach(var material in identityMaterials)material.Dispose();
            for(int i=0;i<actor.render_instances.Count;i++)actor.render_instances[i].Visible=previousVisibility[i];
            actor.SetProcess(previousProcess);
        }
    }
    // Exercise the actual interactive scene, including the asynchronous
    // workshop and UI signals that the isolated render fixture removes.
    private async Task CheckInteractiveLab()
    {
        Require(DisplayServer.GetName()!="headless","Interactive lab validation requires a renderer");
        Require(DirAccess.MakeDirRecursiveAbsolute("res://data/blob-visual-validation")==Error.Ok,"Could not create lab evidence directory");
        var viewport=new SubViewport{Size=new Vector2I(1280,720),OwnWorld3D=true,RenderTargetUpdateMode=SubViewport.UpdateMode.Always,Scaling3DScale=.8f};
        AddChild(viewport);
        var lab=GD.Load<PackedScene>("res://scenes/labs/blob_lab.tscn").Instantiate<Node3D>();
        var workshop=lab.GetNode<BlobWorkshop>("Workshop");
        var camera=lab.GetNode<BlobLabCamera>("Camera");
        viewport.AddChild(lab);
        T Widget<T>(string name) where T:Node=>lab.FindChild(name,true,false) as T??throw new InvalidOperationException("Missing lab control "+name);
        async Task<BlobOrganism> WaitForBlob(BlobOrganism? previous,long seed)
        {
            ulong start=Time.GetTicksMsec();
            while(Time.GetTicksMsec()-start<90000)
            {
                var creature=workshop.creature;
                if(GodotObject.IsInstanceValid(creature)&&!ReferenceEquals(previous,creature)&&creature!.anatomy.Count>0)
                {
                    Require(creature.anatomy["dna"].AsGodotDictionary()["seed"].AsInt64()==seed,"Interactive lab published the wrong seed");
                    return creature;
                }
                if(workshop.status.Text.Contains("failed",StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException(workshop.status.Text);
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            throw new InvalidOperationException("Interactive lab generation timed out: "+workshop.status.Text);
        }
        void ChooseLighting(int index)
        {
            var choice=Widget<OptionButton>("BlobLabLighting");choice.Selected=index;
            choice.EmitSignal(OptionButton.SignalName.ItemSelected,(long)index);
            Require(workshop.lighting_preset==index,"Lighting selection did not reach the workshop");
        }
        void MaterialValue(BlobOrganism actor,string uniform,float value)
        {
            Require(actor.materials.Count>0&&actor.materials.All(m=>Math.Abs(m.GetShaderParameter(uniform).AsSingle()-value)<.0001f),
                $"Interactive lab did not apply {uniform} across every real render batch");
        }
        try
        {
            var rest=Widget<CheckButton>("Inspect_Exact_rest_mesh");rest.ButtonPressed=true;
            var actor=await WaitForBlob(null,22);
            Require(Math.Abs(viewport.Scaling3DScale-1)<.001f,"The lab is still using reduced gameplay render resolution");
            Require(actor.rest_pose_enabled&&!actor.simulation_enabled,"Rest inspection selection was lost during first generation");
            Require(workshop.lighting_preset==6&&Widget<OptionButton>("BlobLabLighting").Selected==6,"The reference lighting preset was not selected by default");
            var environment=lab.GetNode<WorldEnvironment>("Environment").Environment;
            Require(environment.Sky?.SkyMaterial is PanoramaSkyMaterial,"Interactive reference studio lacks the actual HDR panorama");
            var floor=lab.GetNode<MeshInstance3D>("Floor");
            Require(floor.MaterialOverride is StandardMaterial3D,"Reference studio has no wet reflective floor");
            BlobMaterialChecks.CheckRuntimeBindings(actor,Require);
            var controls=actor.anatomy["dna"].AsGodotDictionary()["controls"].AsGodotDictionary();
            float wetness=controls["wetness"].AsSingle(),micro=controls["microdetail"].AsSingle();
            Widget<HSlider>("Preview_wetness").Value=0;MaterialValue(actor,"hydration_level",0);
            Widget<HSlider>("Preview_microdetail").Value=0;MaterialValue(actor,"microdetail",0);
            Require(controls["wetness"].AsSingle()==wetness&&controls["microdetail"].AsSingle()==micro,"Live shader preview modified the authored DNA");
            Widget<Button>("ResetSurfacePreview").EmitSignal(Button.SignalName.Pressed);
            MaterialValue(actor,"hydration_level",wetness);MaterialValue(actor,"microdetail",micro);
            ChooseLighting(5);
            Require(actor.materials.All(m=>!m.GetShaderParameter("tissue_enabled").AsBool()),"Clay mode did not disable tissue rendering");
            ChooseLighting(0);
            Require(floor.MaterialOverride is ShaderMaterial&&environment.Sky?.SkyMaterial is ProceduralSkyMaterial,"Neutral studio did not restore its original floor and reflections");
            Require(actor.materials.All(m=>m.GetShaderParameter("tissue_enabled").AsBool()),"Leaving clay mode did not restore the completed material pass");
            ChooseLighting(6);
            var feature=actor.anatomy["appendages"].AsGodotArray()
                .Select(raw=>raw.AsGodotDictionary()["feature"].AsGodotDictionary())
                .Where(q=>q.ContainsKey("surface_finish_vertices")&&q.ContainsKey("surface_attachment"))
                .OrderByDescending(q=>q["radii"].AsVector3().X).FirstOrDefault();
            Require(feature is not null,"Lab fixture has no finished root to inspect");
            Widget<Button>("InspectSurfaceRoot").EmitSignal(Button.SignalName.Pressed);
            var seat=feature!["surface_attachment"].AsGodotDictionary();
            Require(actor.rest_pose_enabled&&camera.focus.DistanceTo(actor.body.ToGlobal(seat["point"].AsVector3()))<.001f&&Math.Abs(camera.HOffset)<.001f,
                "Attachment inspector did not frame the actual rest-pose root");
            await Capture(viewport,"lab-surface-inspection");
            // Early geometry passes remain untextured when lighting is changed.
            workshop.quality=0;workshop.last_pass=6;workshop.seed_value=23;workshop.generate();
            var draft=await WaitForBlob(actor,23);
            Require(draft.rest_pose_enabled&&!draft.simulation_enabled,"Regeneration lost the exact rest toggle");
            Require(draft.materials.All(m=>!m.GetShaderParameter("tissue_enabled").AsBool()),"Reference lighting enabled materials in an early generation pass");
            ChooseLighting(0);ChooseLighting(6);
            Require(draft.materials.All(m=>!m.GetShaderParameter("tissue_enabled").AsBool()),"Lighting switch bypassed early-pass material isolation");
            workshop.last_pass=7;workshop.generate();
            var complete=await WaitForBlob(draft,23);
            Require(complete.rest_pose_enabled&&complete.materials.All(m=>m.GetShaderParameter("tissue_enabled").AsBool()),"Full regeneration did not restore finished materials in rest mode");
            Require(complete.anatomy["appendages"].AsGodotArray().Any(raw=>raw.AsGodotDictionary()["feature"].AsGodotDictionary().TryGetValue("surface_liquid_fringe",out var flag)&&flag.AsBool()),
                "Interactive lab did not use the new permanent mucus generator");
            BlobMaterialChecks.CheckRuntimeBindings(complete,Require);
            await Capture(viewport,"lab-regenerated");
        }
        finally
        {
            lab.Free();
            Require(Math.Abs(viewport.Scaling3DScale-.8f)<.001f,"Exiting the lab did not restore the previous gameplay resolution scale");
            await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
            viewport.Free();
        }
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
    }
    private async Task MeasureLiveRender(SubViewport viewport, BlobOrganism actor, BlobLabCamera camera, long seed)
    {
        const int warmupFrames = 120;
        const int measuredFrames = 360;
        var frameTimes = new double[measuredFrames];
        var gpuTimes = new double[measuredFrames];
        var viewportRid = viewport.GetViewportRid();
        RenderingServer.ViewportSetMeasureRenderTime(viewportRid, true);
        try
        {
            actor.rest_pose_enabled = false;
            actor.simulation_enabled = true;
            actor.travel_enabled = true;
            actor.effects_enabled = true;
            actor.biological_audio_enabled = false;
            actor.direction = Vector3.Forward;
            actor.speed = .65;
            var cameraOffset = camera.GlobalPosition - actor.GlobalPosition;
            ulong previousFrame = Time.GetTicksUsec();
            for (int i = 0; i < warmupFrames + measuredFrames; i++)
            {
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
                camera.GlobalPosition = actor.GlobalPosition + cameraOffset;
                await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
                ulong frame = Time.GetTicksUsec();
                if (i >= warmupFrames)
                {
                    frameTimes[i - warmupFrames] = (frame - previousFrame) / 1000.0;
                    gpuTimes[i - warmupFrames] = RenderingServer.ViewportGetMeasuredRenderTimeGpu(viewportRid);
                }
                previousFrame = frame;
            }

            Array.Sort(frameTimes);
            Array.Sort(gpuTimes);
            int p95 = (int)Math.Ceiling(measuredFrames * .95) - 1;
            GD.Print($"BLOB_DESKTOP_RENDER seed={seed} renderer={RenderingServer.GetCurrentRenderingMethod()} " +
                $"frames={measuredFrames} resolution={viewport.Size.X}x{viewport.Size.Y} fps={1000 / frameTimes.Average():F1} " +
                $"frame_p95_ms={frameTimes[p95]:F2} gpu_p50_ms={gpuTimes[measuredFrames / 2]:F2} gpu_p95_ms={gpuTimes[p95]:F2}");
        }
        finally
        {
            RenderingServer.ViewportSetMeasureRenderTime(viewportRid, false);
        }
    }

    private async Task CheckRendered()
    {
        Require(DisplayServer.GetName()!="headless","Rendered test requires a graphics device");
        BlobMaterialChecks.CheckShaderControls(Require);
        Require(DirAccess.MakeDirRecursiveAbsolute("res://data/blob-visual-validation")==Error.Ok,"Could not create evidence directory");
        var viewport=new SubViewport{Size=new Vector2I(800,600),OwnWorld3D=true,RenderTargetUpdateMode=SubViewport.UpdateMode.Always};
        AddChild(viewport);
        var lab=GD.Load<PackedScene>("res://scenes/labs/blob_lab.tscn").Instantiate<Node3D>();
        lab.GetNode("Workshop").Free();lab.GetNode("UI").Free();
        viewport.AddChild(lab);
        var camera=lab.GetNode<BlobLabCamera>("Camera");camera.HOffset=0;camera.VOffset=0;camera.Current=true;
        bool wide=OS.GetCmdlineUserArgs().Contains("reference-gallery");
        bool review=OS.GetCmdlineUserArgs().Contains("review-render");
        bool measure=OS.GetCmdlineUserArgs().Contains("benchmark-render");
        Require(!measure || review && !wide, "benchmark-render requires review-render without reference-gallery");
        if(measure)DisplayServer.WindowSetVsyncMode(DisplayServer.VSyncMode.Disabled);
        var reviewSeeds=new long[]{22,23,28,31};
        var selectedSeed=OS.GetCmdlineUserArgs().FirstOrDefault(value=>value.StartsWith("review-seed=",StringComparison.Ordinal)||value.StartsWith("review-seeds=",StringComparison.Ordinal));
        if(selectedSeed is not null)
        {
            var requested=selectedSeed[(selectedSeed.IndexOf('=')+1)..].Split(',');
            if(!review||requested.Length is <1 or >8||requested.Any(value=>!long.TryParse(value,out var seed)||seed<0))
                throw new InvalidOperationException("review-seeds requires review-render and one to eight nonnegative integer seeds");
            reviewSeeds=requested.Select(long.Parse).ToArray();
        }
        using var sheet=Image.CreateEmpty(wide?2560:review?reviewSeeds.Length*320:1600,wide?1200:480,false,Image.Format.Rgba8);sheet.Fill(new Color(.12f,.12f,.13f));
        var textureLease=BlobTissueLibrary.Acquire();var microLease=BlobTissueLibrary.AcquireMicro();
        try
        {
            bool smoke=OS.GetCmdlineUserArgs().Contains("smoke-render");
            int fringeSpecimens=0,ordinarySpecimens=0;
            var specimens=wide?Enumerable.Range(1,40).Select(s=>((long)s,"reference-seed-"+s,-1)):review?reviewSeeds.Select(s=>(s,"seed-"+s,-1)):smoke?new[]{(22L,"mimic",0),(26L,"seed-26",-1),(28L,"seed-28",-1)}.AsEnumerable():new[]{(22L,"mimic",0),(43L,"porous",2),(81L,"rooted",3)}.Concat(Enumerable.Range(22,11).Select(s=>((long)s,"seed-"+s,-1)));
            foreach(var item in specimens)
            {
                using var options=item.Item3<0?new D():item.Item2=="mimic"?FaceOptions():new D{["profile"]=item.Item2,["surface_style"]=item.Item3,["faces"]=0.0};
                using var data=Generate(item.Item1,!wide&&(item.Item3<0||item.Item2=="mimic")?1:0,options,item.Item3<0?"auto":"contractile");
                if(item.Item3<0)
                {
                    var metrics=data["statistics"].AsGodotDictionary();
                    Require(metrics["network_count"].AsInt32()>=12,$"Ordinary render seed {item.Item1} lacks connective coverage");
                    Require(metrics["veil_count"].AsInt32()>0,$"Ordinary render seed {item.Item1} lacks translucent detail");
                    int fringe=data["appendages"].AsGodotArray().Count(v=>v.AsGodotDictionary()["feature"].AsGodotDictionary().TryGetValue("surface_liquid_fringe",out var flag)&&flag.AsBool());
                    ordinarySpecimens++;if(fringe>0)fringeSpecimens++;
                    Require(fringe<=(wide?BlobOrganismPipeline.DraftFringeLimit:BlobOrganismPipeline.DetailedFringeLimit),"Permanent liquid fringe exceeded its local allocation");
                    GD.Print($"BLOB_LIQUID_FRINGE seed={item.Item1} pieces={fringe}");
                }
                var actor=new BlobOrganism{simulation_enabled=false,travel_enabled=false,rest_pose_enabled=true};
                lab.AddChild(actor);
                try
                {
                    actor.configure(data);
                    BlobMaterialChecks.CheckRuntimeBindings(actor,Require);
                    Require(actor.materials.All(m=>m.GetShaderParameter("tissue_maps_ready").AsBool()),"Rendered material did not receive the shared mipmapped tissue library");
                    if(data["statistics"].AsGodotDictionary()["veil_count"].AsInt32()>0)Require(actor.render_instances.Any(x=>x.Name=="TranslucentBiologicalVeils"&&x.MaterialOverride is ShaderMaterial m&&m.Shader?.ResourcePath.EndsWith("/blob_veil.gdshader",StringComparison.Ordinal)==true),"Transparent sheet geometry did not reach its real render batch");
                    var body=data["body"].AsGodotDictionary();var vertices=body["vertices"].AsVector3Array();
                    var bounds=new Aabb(vertices[0],Vector3.Zero);foreach(var v in vertices)bounds=bounds.Expand(v);
                    foreach(var raw in data["appendages"].AsGodotArray())foreach(var v in raw.AsGodotDictionary()["mesh"].AsGodotDictionary()["vertices"].AsVector3Array())bounds=bounds.Expand(v);
                    var target=actor.body.GlobalPosition+bounds.GetCenter();
                    var face=data["features"].AsGodotArray().Select(v=>v.AsGodotDictionary()).FirstOrDefault(f=>f["feature_type"].AsString()=="embedded_face");
                    var direction=face is null?new Vector3(.6f,.24f,1).Normalized():face["direction"].AsVector3();
                    if(item.Item3<0)
                    {
                        // Ordinary blobs do not all have a front. Sample a
                        // deterministic view of the dominant exterior zones,
                        // rather than orienting every generation to its mouth.
                        var zone=data["features"].AsGodotArray().Select(x=>x.AsGodotDictionary())
                            .Where(x=>x["feature_type"].AsString() is "porous_mantle" or "inflated_sac")
                            .OrderByDescending(x=>x["radii"].AsVector3().LengthSquared()).FirstOrDefault();
                        if(zone is not null&&zone["direction"].AsVector3().LengthSquared()>.1f)
                        {
                            var n=zone["direction"].AsVector3().Normalized();float angle=(item.Item1%2==0?.48f:-.48f);
                            direction=n.Rotated(Vector3.Up,angle);
                        }
                    }
                    direction.Y=Math.Clamp(direction.Y,.16f,.40f);direction=direction.Normalized();
                    camera.Projection=Camera3D.ProjectionType.Orthogonal;
                    camera.Position=target+direction*(bounds.Size.Length()+3);camera.LookAt(target);
                    var extent=bounds.Size*.5f;var right=camera.GlobalBasis.X.Abs();var up=camera.GlobalBasis.Y.Abs();camera.Size=Math.Max(extent.Dot(up)*2,extent.Dot(right)*1.5f)*1.12f;
                    if(measure)
                    {
                        await MeasureLiveRender(viewport, actor, camera, item.Item1);
                        continue;
                    }
                    float wholeBodySize=camera.Size;
                    actor.Visible=false;
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    using var background=viewport.GetTexture().GetImage();actor.Visible=true;
                    await Capture(viewport,item.Item2+"-body",!smoke&&item.Item3<0&&(wide||review||item.Item1>=23)?sheet:null,wide?(int)item.Item1-1:review?ordinarySpecimens-1:(int)item.Item1-23,background);
                    if(item.Item3<0)RecordReviewState(viewport,actor,camera,lab.GetNode<MeshInstance3D>("Floor"),
                        RenderingServer.GetCurrentRenderingMethod()+"-"+item.Item2+"-neutral");
                    if(review)await CaptureReferenceStudio(viewport,lab,actor,camera,item.Item2,sheet,ordinarySpecimens+reviewSeeds.Length-1);
                    if(!wide&&!review&&item.Item3<0&&item.Item1==28){await CheckWetSurface(viewport,lab,actor,camera,item.Item2);await CheckGpuBodyPose(viewport,lab,actor);}
                    if(!wide&&item.Item3<0&&(review||item.Item1 is 23 or 28 or 31))
                    {
                        // A second view documents the back and sides, not
                        // just a single favorable angle of the creature.
                        var original=camera.GlobalTransform;var reverse=direction.Rotated(Vector3.Up,MathF.PI*.74f);
                        camera.Position=target+reverse*(bounds.Size.Length()+3);camera.LookAt(target);
                        await Capture(viewport,item.Item2+"-opposite-side");
                        camera.GlobalTransform=original;
                    }
                    if(!wide)
                    {
                    if(face is not null&&item.Item2=="mimic")
                    {
                        CheckFace(data);
                        var radii=face["radii"].AsVector3();target=actor.body.GlobalPosition+face["center"].AsVector3()+direction*radii.Z*.65f;
                        camera.Size=Math.Max(radii.Y*2.5f,radii.X*2.7f);
                        camera.Position=target+direction*5;camera.LookAt(target);
                        await Capture(viewport,item.Item2+"-face");
                    }
                    if(item.Item3<0&&item.Item1 is 26 or 28)
                    {
                        actor.debug_regions=true;actor.UpdateUniforms();await Capture(viewport,item.Item2+"-material-regions");actor.debug_regions=false;actor.UpdateUniforms();
                    }
                    if(item.Item3<0&&item.Item1 is 23 or 28)
                    {
                        var cavity=data["features"].AsGodotArray().Select(v=>v.AsGodotDictionary()).FirstOrDefault(v=>v.TryGetValue("module_kind",out var k)&&k.AsString() is "cavity" or "nest");
                        if(cavity is not null)
                        {
                            var r=cavity["radii"].AsVector3();var normal=cavity["inverse_basis"].AsBasis().Transposed().Z;
                            var focus=actor.body.GlobalPosition+cavity["center"].AsVector3();camera.Size=Math.Max(r.X,r.Y)*4.5f;
                            camera.Position=focus+normal*3.5f+Vector3.Up*.25f;camera.LookAt(focus);
                            await Capture(viewport,item.Item2+"-cavity-closeup");
                        }
                    }
                    if(item.Item3<0&&item.Item1 is 23 or 28 or 31)
                    {
                        // Static rest screenshots omit simulated mucus.
                        // Capture the real native effect geometry at a
                        // reproducible live playback interval as well.
                        actor.rest_pose_enabled=false;actor.simulation_enabled=true;actor.effects_enabled=true;actor.biological_audio_enabled=false;
                        actor.UpdateUniforms();camera.Size=wholeBodySize;camera.Position=target+direction*(bounds.Size.Length()+3);camera.LookAt(target);
                        for(int frame=0;frame<18;frame++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                        await Capture(viewport,item.Item2+"-live-wetness");
                        Require(actor.DetachedSalivaCount<=16&&actor.SalivaFilamentSegments<=90,"Live mucus exceeded its allocation");
                    }
                    if(item.Item3<0&&(item.Item1==26||review&&OS.GetCmdlineUserArgs().Contains("review-contact")&&item.Item1==reviewSeeds[^1]))
                    {
                        actor.rest_pose_enabled=false;actor.simulation_enabled=true;actor.effects_enabled=true;actor.biological_audio_enabled=true;
                        actor.UpdateUniforms();camera.Size=wholeBodySize;camera.Position=target+direction*Math.Min(bounds.Size.Length()+3,20);
                        for(int i=0;i<20;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                        await Capture(viewport,item.Item2+"-animated");
                        var anchors=BlobLivingEffects.SelectAnchors(data);
                        if(anchors.Count>0)Require(actor.biological_emitters>0&&actor.biological_emitters<=6,"Biological effects were not created within the per-blob budget");
                        foreach(var node in actor.body.GetChildren().OfType<MeshInstance3D>())Require(node.Mesh is not SphereMesh,"A legacy spherical biological particle survived");
                        Require(actor.DetachedSalivaCount<=16&&actor.SalivaFilamentSegments<=90,"Fluid drops or strand segments exceeded the per-blob budget");
                        // A controlled displacement on the real actor exercises the
                        // contact observer, pooled particles, marks and audio. It is
                        // a flat-lab fixture, not a terrain locomotion benchmark.
                        actor.SetPhysicsProcess(false);actor.SetProcess(false);
                        actor.set_locomotion("contractile");actor.travel_enabled=true;
                        actor.solver.use_leg_support=false;actor.solver._solve_support(0,true);
                        actor.UpdateUniforms();Require(actor.solver.contact_count>0,"Flat contact fixture has no grounded body samples");
                        actor.ContactFeedback!.Reset();actor._Process(1.0/60);
                        actor.GlobalPosition+=new Vector3(.65f,0,0);actor.solver.phase+=.4;actor._Process(1.0/60);actor._Process(1.0/60);
                        Require(actor.contact_effect_count>0&&actor.contact_effect_count<=12&&actor.ContactFeedback.ActiveMarks>0,"Real contact observer failed to create bounded feedback");
                        var audio=actor.GetNodeOrNull<AudioStreamPlayer3D>("BiologicalVoice");
                        Require(audio is not null&&audio.Stream is AudioStreamWav,"Ground contact did not trigger synthesized positional sound");
                        await Capture(viewport,item.Item2+"-contact-feedback");
                        await CheckContactPools(viewport,actor,camera,item.Item2);
                        actor.effects_enabled=false;actor.biological_audio_enabled=false;
                        actor._Process(1.0/60);
                        Require(actor.contact_effect_count==0&&actor.ContactFeedback.ActiveMarks==0,"Disabling contact effects left live pooled resources");
                        actor.SetProcess(true);
                        for(int i=0;i<3;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                        Require(actor.biological_emitters==0&&actor.DetachedSalivaCount==0&&actor.SalivaFilamentSegments==0,"Disabling biological effects did not release emitters");
                        Require(ResidueNodes(actor).Length==0,"Disabling contact effects retained residue mesh instances");
                    }
                    }
                }
                finally{actor.Free();}
                // Process the removal of the actor's collision owners while its
                // private World3D is still live (including the last specimen).
                await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
                await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
            }
            Require(ordinarySpecimens==0||fringeSpecimens>0,"The wet population omitted all permanent liquid fringes");
            GD.Print($"BLOB_LIQUID_POPULATION {fringeSpecimens}/{ordinarySpecimens}");
            if(!smoke&&!measure)Require(sheet.SavePng(wide?"res://data/blob-visual-validation/reference-seeds-01-40.png":review?"res://data/blob-visual-validation/review-neutral-and-studio.png":"res://data/blob-visual-validation/seeds-23-32-contact-sheet.png")==Error.Ok,"Could not save seed contact sheet");
            // Exercise native shader import even when the isolated studio has
            // no moving ground contacts and therefore no residue instances.
            using var residue=GD.Load<Shader>("res://shaders/blob_contact_residue.gdshader");
            Require(residue is not null,"Contact residue shader did not load");
        }
        finally
        {
            // The isolated render world must be destroyed before the test
            // reports completion. Do not defer its deletion to engine teardown.
            viewport.Free();
            if(textureLease is not null)BlobTissueLibrary.Release();
            if(microLease is not null)BlobTissueLibrary.ReleaseMicro();
        }
        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
    }
}

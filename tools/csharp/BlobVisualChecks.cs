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
                    CheckBlueprintsAndFields();
                    CheckGeneratedMeshes();
                    BlobRuntimeChecks.Run(this,Require);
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
                Require(mesh["indices"].AsInt32Array().Length/3<=240,"Small connective anatomy exceeds local detail budget");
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
            if(anatomical.TryGetValue("rounded_apertures",out var rounded))
            {
                int count=anatomical["module_apertures"].AsInt32();
                Require(rounded.AsInt32()>0&&rounded.AsInt32()<=count,"A facial or cavity module retained only stepped grid rims");
                GD.Print($"BLOB_ROUNDED_APERTURES seed={seed} feature={anatomical["id"].AsInt32()} count={rounded.AsInt32()}/{count}");
            }
            if(anatomical.TryGetValue("module_kind",out var module)&&module.AsString()=="nest")
            {
                Require(anatomical["module_apertures"].AsInt32()>=3&&anatomical["module_depth"].AsDouble()>.015,"Connected nest lacks real recessed chambers");
                Require(mesh["uvs"].AsVector2Array().Any(x=>(int)x.X==8),"Nest lacks cavity tissue");
                var depths=anatomical["aperture_depths"].AsFloat32Array();var diameters=anatomical["aperture_diameters"].AsFloat32Array();
                Require(depths.Length==diameters.Length&&depths.Length==anatomical["module_apertures"].AsInt32()&&depths.All(x=>float.IsFinite(x)&&x>0)&&diameters.All(x=>float.IsFinite(x)&&x>0),"Nest has invalid physical aperture measurements");
                GD.Print($"BLOB_NEST seed={seed} apertures={depths.Length} diameters={diameters.Min():F3}..{diameters.Max():F3} depths={depths.Min():F3}..{depths.Max():F3}");
            }
            if(anatomical.TryGetValue("web_hole_cells",out var cells))
            {
                Require(cells.AsInt32() is 0 or 10,"Unexpected web topology cutout budget");
                if(cells.AsInt32()>0)
                {
                    Require(anatomical.TryGetValue("organic_sheet_apertures",out var apertures)&&apertures.AsGodotArray().Count==2,"Supported membrane retained rectangular cell cutouts");
                    foreach(var raw in apertures.AsGodotArray())
                    {
                        var ring=raw.AsVector2Array();
                        Require(ring.Length>=16&&ring.All(q=>q.IsFinite()),"Membrane aperture lacks a rounded contour");
                        Require(ring.Distinct().Count()==ring.Length,"Membrane contour contains repeated vertices");
                    }
                }
            }
            if(anatomical["feature_type"].AsString()=="mouth_tooth")
            {
                Require(anatomical.TryGetValue("tooth_contained",out var flag)&&flag.AsBool(),"Published tooth was not fitted inside its mouth");
                var host=data["features"].AsGodotArray()[anatomical["parent"].AsInt32()].AsGodotDictionary();
                var inverse=host["inverse_basis"].AsBasis();var center=host["center"].AsVector3();var radii=host["radii"].AsVector3();
                var opening=anatomical["tooth_aperture_center"].AsVector2();var extent=anatomical["tooth_aperture_radius"].AsVector2();var shape=anatomical["tooth_aperture_shape"].AsVector4();
                float scale=anatomical["tooth_aperture_scale"].AsSingle(),rim=anatomical["tooth_rim_limit"].AsSingle();
                bool organic=anatomical["tooth_aperture_organic"].AsBool();
                Require(v.All(vertex=>{
                    var q=(inverse*(vertex-center))/radii;var d=new Vector2(q.X,q.Y)-opening;
                    var normalized=new Vector2(d.X/extent.X,(d.Y-shape.X*Math.Clamp(d.X*d.X/(extent.X*extent.X),0,1)-d.X*shape.Y)/extent.Y);
                    float angle=MathF.Atan2(normalized.Y,normalized.X);
                    float contour=organic?1+.14f*MathF.Sin(angle*2+shape.Z*5)+.09f*MathF.Sin(angle*3+shape.W*4)+.045f*MathF.Cos(angle*5-shape.Z*3):1;
                    return normalized.Length()/contour<=scale*1.025f&&q.Z<=rim+.002f;
                }),"Actual tooth mesh protrudes outside its fitted mouth aperture");
            }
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
        Require(stats["organic_enrichment"].AsInt32()<=BlobOrganismPipeline.EnrichmentLimit&&stats["translucent_sacs"].AsInt32()<=BlobOrganismPipeline.EnrichmentSacLimit,"Fine biological detail exceeded its budget");
        Require(stats["veil_triangles"].AsInt32()<=stats["network_triangles"].AsInt32()&&double.IsFinite(stats["veil_area"].AsDouble()),"Transparent anatomy cost accounting is invalid");
        GD.Print($"BLOB_ENRICHMENT seed={seed} quality={quality} extra={stats["organic_enrichment"]} sacs={stats["translucent_sacs"]} veil_tris={stats["veil_triangles"]} veil_area={stats["veil_area"]}");
        if(data["dna"].AsGodotDictionary().TryGetValue("enrichment_diagnostics",out var growthDiagnostics))
            GD.Print($"BLOB_ENRICHMENT_DIAGNOSTICS seed={seed} quality={quality} {growthDiagnostics}");
        Require(stats["module_triangles"].AsInt32()>=0&&stats["body_triangles"].AsInt32()+stats["module_triangles"].AsInt32()<=stats["triangles"].AsInt32(),"Local module triangle accounting is invalid");
        Require(stats["triangles"].AsInt32()>0&&stats["generation_ms"].AsDouble()>0&&double.IsFinite(stats["generation_ms"].AsDouble()),"Missing build statistics");
        var timing=stats["stage_ms"].AsGodotDictionary();Require(timing.Count>=7&&timing.Values.All(x=>double.IsFinite(x.AsDouble())&&x.AsDouble()>=0),"Generation stage timings are invalid");
        GD.Print($"BLOB_STAGES seed={seed} quality={quality} {timing}");
        BlobNetworkChecks.Check(data,Require);
        GD.Print($"BLOB_VISUAL seed={seed} quality={quality} profile={data["dna"].AsGodotDictionary()["profile"]} triangles={stats["triangles"]} local={added} projected={refinement["projected_vertices"]} grid={stats["grid_samples"]} body={stats["body_triangles"]} modules={stats["module_count"]}/{stats["module_triangles"]} lod_medium={stats["lod_medium_triangles"]} lod_far={stats["lod_far_triangles"]} visible_far={stats["visible_far_triangles"]} networks={stats["network_count"]}/{stats["network_triangles"]} veils={stats["veil_count"]} ms={stats["generation_ms"]}");
        return data;
    }
    private void CheckCanopyOpenings(D data,Vector3[] vertices,int[] indices)
    {
        var dna=data["dna"].AsGodotDictionary();
        if(!dna.TryGetValue("canopy_corridors",out var authored))return;
        var corridors=authored.AsGodotArray();
        Require(corridors.Count is >=1 and <=4,"Raised body lost its bounded negative-space layout");
        var bounds=new Aabb(vertices[0],Vector3.Zero);foreach(var point in vertices)bounds=bounds.Expand(point);
        var patches=new List<(Vector3[] Vertices,int[] Indices)>();
        foreach(var raw in data["appendages"].AsGodotArray())
        {
            var part=raw.AsGodotDictionary();var feature=part["feature"].AsGodotDictionary();
            if(!feature.TryGetValue("module_kind",out var kind)||kind.AsString() is not ("face" or "nest" or "cavity" or "graft"))continue;
            var mesh=part["mesh"].AsGodotDictionary();patches.Add((mesh["vertices"].AsVector3Array(),mesh["indices"].AsInt32Array()));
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
        foreach(var value in corridors)
        {
            var corridor=value.AsGodotDictionary();var center=corridor["center"].AsVector3();
            Require(bounds.HasPoint(center),"Planned arch clearance lies outside the published body's footprint");
            var axis=corridor["direction"].AsVector3();var side=Vector3.Up.Cross(axis).Normalized();
            float length=corridor["length"].AsSingle(),width=corridor["width"].AsSingle();
            int unoccluded=0;
            foreach(float offset in new[]{-.24f,0,.24f})
            {
                var from=center+side*width*offset-axis*length*.90f;
                var delta=axis*length*1.80f;
                Require(Clear(from,delta,vertices,indices),$"Seed {dna["seed"]} published body geometry fills an architectural passage");
                if(patches.All(patch=>Clear(from,delta,patch.Vertices,patch.Indices)))unoccluded++;
            }
            Require(unoccluded>0,$"Seed {dna["seed"]} opaque anatomical patches cap an architectural passage");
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
    private void CheckGeneratedMeshes()
    {
        BlobNetworkChecks.CheckCompactGrowthProfiles(Require);
        using var options=FaceOptions();
        using(var mimic=Generate(22,1,options))CheckFace(mimic);
        using(var draft=Generate(22,0,options))CheckFace(draft);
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
        var representedTissues=new HashSet<int>();var faceStyles=new HashSet<int>();int facialSpecimens=0,mixedFaces=0,modularFaces=0,modularHoles=0,grafts=0,seatedFringes=0,curtainFringes=0,structuralBands=0,networks=0,forks=0,networkWebs=0,canopyWebs=0,sideSlings=0,overheadWebs=0,fenestrations=0,veils=0,enriched=0,sacSpecimens=0;
        for(long seed=22;seed<=32;seed++)
        {
            using var defaults=new D();using var specimen=Generate(seed,0,defaults,"auto");
            var body=specimen["body"].AsGodotDictionary();networks+=specimen["statistics"].AsGodotDictionary()["network_count"].AsInt32();
            var summary=specimen["statistics"].AsGodotDictionary();veils+=summary["veil_count"].AsInt32();
            if(summary["organic_enrichment"].AsInt32()>=8)enriched++;
            if(summary["translucent_sacs"].AsInt32()>0)sacSpecimens++;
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
        // Fail early in headless geometry, rather than rendering every
        // specimen before discovering that compact organs were all rejected.
        Require(enriched>=6,"Most ordinary draft specimens lost layered secondary biology");
        Require(sacSpecimens>=8,"Translucent sac placement still starves most ordinary draft specimens");
        GD.Print($"BLOB_ENRICHED_GEOMETRY_POPULATION extra={enriched}/11 sac={sacSpecimens}/11");
        foreach(long seed in new long[]{7,17,39,58,97,137}){using var defaults=new D();using var specimen=Generate(seed,0,defaults,"auto");}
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
            // Separate reference-style presentation; neutral-light captures
            // above remain comparable to the previous revision.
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
                BlobReferenceStudio.Apply(studio,sky,key,fill);
                world.Environment=studio;floor.MaterialOverride=floorMaterial;lab.AddChild(rim);
                camera.Size=oldCameraSize;
                await Capture(viewport,label+"-studio-body");
                camera.Size=oldCameraSize*.58f;
                await Capture(viewport,label+"-studio-macro");
                // Inspect a substantial attachment insertion on the real
                // mesh under the same lights. No new geometry or retouching.
                var parts=actor.anatomy["appendages"].AsGodotArray();
                var attachment=parts.Select(v=>v.AsGodotDictionary()["feature"].AsGodotDictionary())
                    .Where(v=>v.ContainsKey("surface_finish_vertices")&&v.ContainsKey("surface_attachment"))
                    .OrderByDescending(v=>v["radii"].AsVector3().X).FirstOrDefault();
                if(attachment is not null)
                {
                    var seat=attachment["surface_attachment"].AsGodotDictionary();
                    var focus=actor.body.GlobalPosition+seat["point"].AsVector3();
                    var outward=(seat["normal"].AsVector3()+Vector3.Up*.14f).Normalized();
                    if(outward.LengthSquared()>.5f&&Math.Abs(outward.Y)<.95f)
                    {
                        float scale=actor.anatomy["dna"].AsGodotDictionary()["size"].AsSingle();
                        camera.Size=Math.Max(scale*.52f,attachment["radii"].AsVector3().X*7f);
                        camera.GlobalPosition=focus+outward*Math.Max(scale*3,3);
                        camera.LookAt(focus);
                        await Capture(viewport,label+"-studio-attachment");
                    }
                }
            }
            finally
            {
                rim.Free();world.Environment=original;floor.MaterialOverride=oldFloor;key.LightEnergy=oldKey;fill.LightEnergy=oldFill;
            }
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
            var transparent=Widget<CheckButton>("PreviewTransparentTissue");
            transparent.ButtonPressed=false;
            Require(actor.render_instances.Where(x=>x.Name=="TranslucentBiologicalVeils").All(x=>!x.Visible),"Lab could not isolate transparent rendering");
            transparent.ButtonPressed=true;
            Require(actor.render_instances.Where(x=>x.Name=="TranslucentBiologicalVeils").All(x=>x.Visible),"Lab failed to restore transparent rendering");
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
    // Profile the actual detailed default seed, not the smooth-mimic
    // fixture also numbered 22. Post-draw wall time is comparative
    // renderer evidence, not a physical-GPU FPS prediction.
    private async Task ProfileLoadedBlob(SubViewport viewport,BlobOrganism actor,long seed)
    {
        actor.SetProcess(false);actor.SetPhysicsProcess(false);actor.travel_enabled=false;actor.biological_audio_enabled=false;
        var translucent=actor.render_instances.Where(x=>x.Name=="TranslucentBiologicalVeils").ToArray();
        static long[] Pipelines()=>new[]{
            (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsMesh),
            (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsSurface),
            (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsDraw),
            (long)RenderingServer.GetRenderingInfo(RenderingServer.RenderingInfo.PipelineCompilationsSpecialization)};
        try
        {
            foreach(var mode in new[]{"rest","animated","live-fx","without-transparency","live-fx-reenabled"})
            {
                if(mode=="live-fx-reenabled")
                {
                    actor.effects_enabled=false;actor._Process(1.0/60);
                    Require(actor.biological_emitters==0,"Effect restart retained active emitters");
                }
                actor.rest_pose_enabled=mode=="rest";actor.simulation_enabled=!actor.rest_pose_enabled;
                actor.effects_enabled=mode is "live-fx" or "without-transparency" or "live-fx-reenabled";
                foreach(var instance in translucent)instance.Visible=mode!="without-transparency";
                actor.UpdateUniforms();
                var wall=new List<double>();var cpu=new List<double>();var effects=new List<double>();
                var allFrames=new List<double>();var pipelineStart=Pipelines();int peakFrame=-1;double peak=0;
                long[] peakDelta=new long[4];
                for(int frame=0;frame<20;frame++)
                {
                    var before=Pipelines();ulong start=Time.GetTicksUsec();
                    if(!actor.rest_pose_enabled)actor.simulate(1.0/60);
                    ulong effectStart=Time.GetTicksUsec();actor._Process(1.0/60);
                    double effectMs=(Time.GetTicksUsec()-effectStart)/1000.0;
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    double frameMs=(Time.GetTicksUsec()-start)/1000.0;var after=Pipelines();allFrames.Add(frameMs);
                    if(frameMs>peak){peak=frameMs;peakFrame=frame;for(int i=0;i<4;i++)peakDelta[i]=after[i]-before[i];}
                    if(frame>=4){wall.Add(frameMs);cpu.Add(actor.rest_pose_enabled?0:actor.last_simulation_usec/1000.0);effects.Add(effectMs);}
                }
                wall.Sort();cpu.Sort();effects.Sort();var pipelineEnd=Pipelines();
                Require(wall.All(v=>double.IsFinite(v)&&v>0),"Runtime profiling lost real rendered frames");
                Require(actor.biological_emitters<=BlobLivingEffects.PerBlobLimit&&actor.SecretionBeadCount<=BlobLivingEffects.PerBlobLimit,
                    "Loaded-blob fluid effects exceeded their per-actor budget");
                GD.Print($"BLOB_LOADED_PROFILE seed={seed} renderer={RenderingServer.GetCurrentRenderingMethod()} mode={mode} wall_median_ms={wall[wall.Count/2]:F2} wall_peak_ms={wall[^1]:F2} cpu_median_ms={cpu[cpu.Count/2]:F3} effects_cpu_median_ms={effects[effects.Count/2]:F3} emitters={actor.biological_emitters} secretion_beads={actor.SecretionBeadCount} veil_visible={mode!="without-transparency"}");
                GD.Print($"BLOB_PIPELINE_PROFILE seed={seed} renderer={RenderingServer.GetCurrentRenderingMethod()} mode={mode} first_frame_ms={allFrames[0]:F2} full_peak_ms={peak:F2} peak_frame={peakFrame} peak_mesh_surface_draw_specialization={string.Join(',',peakDelta)} stage_mesh_surface_draw_specialization={string.Join(',',pipelineEnd.Select((n,i)=>n-pipelineStart[i]))}");
            }
        }
        finally
        {
            actor.effects_enabled=false;actor._Process(1.0/60);
            foreach(var instance in translucent)instance.Visible=true;
            actor.rest_pose_enabled=true;actor.simulation_enabled=false;actor.UpdateUniforms();
            actor.SetProcess(true);actor.SetPhysicsProcess(true);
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
        using var sheet=Image.CreateEmpty(wide?2560:1600,wide?1200:480,false,Image.Format.Rgba8);sheet.Fill(new Color(.12f,.12f,.13f));
        var textureLease=BlobTissueLibrary.Acquire();var microLease=BlobTissueLibrary.AcquireMicro();
        try
        {
            if(!wide&&BlobEffectMeshes.PreparePipelineWarmup(lab))
            {
                var template=lab.GetNode<Node3D>("BlobEffectPipelineWarmup");
                Require(!template.Visible&&template.GetChildren().OfType<MultiMeshInstance3D>().All(n=>n.Multimesh?.VisibleInstanceCount==0),"Renderer warmup published visible effect geometry");
                Require(template.GetChildren().OfType<GpuParticles3D>().All(n=>!n.Emitting),"Renderer warmup emitted real particles");
                Require(!BlobEffectMeshes.PreparePipelineWarmup(lab),"Renderer warmup duplicated its template");
                for(int frame=0;frame<3;frame++)
                {
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                    await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                }
                GD.Print("BLOB_EFFECT_PIPELINE_WARMUP "+RenderingServer.GetCurrentRenderingMethod());
            }
            bool smoke=OS.GetCmdlineUserArgs().Contains("smoke-render");
            int fringeSpecimens=0,ordinarySpecimens=0,enrichedSpecimens=0,sacSpecimens=0;
            var specimens=wide?Enumerable.Range(1,40).Select(s=>((long)s,"reference-seed-"+s,-1)):smoke?new[]{(22L,"mimic",0),(22L,"seed-22",-1),(26L,"seed-26",-1),(28L,"seed-28",-1)}.AsEnumerable():new[]{(22L,"mimic",0),(43L,"porous",2),(81L,"rooted",3)}.Concat(Enumerable.Range(22,11).Select(s=>((long)s,"seed-"+s,-1)));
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
                    if(metrics["organic_enrichment"].AsInt32()>=8)enrichedSpecimens++;
                    if(metrics["translucent_sacs"].AsInt32()>0)sacSpecimens++;
                    Require(fringe<=(wide?12:16),"Permanent liquid fringe exceeded its local allocation");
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
                    float wholeBodySize=camera.Size;
                    actor.Visible=false;
                    await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
                    using var background=viewport.GetTexture().GetImage();actor.Visible=true;
                    await Capture(viewport,item.Item2+"-body",!smoke&&item.Item3<0&&(wide||item.Item1>=23)?sheet:null,wide?(int)item.Item1-1:(int)item.Item1-23,background);
                    if(!wide&&item.Item3<0&&item.Item1==28){await CheckWetSurface(viewport,lab,actor,camera,item.Item2);await CheckGpuBodyPose(viewport,lab,actor);}
                    if(!wide&&item.Item3<0&&item.Item1 is 23 or 28 or 31)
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
                        Require(actor.DetachedSalivaCount<=BlobLivingEffects.DropLimit&&actor.SalivaFilamentSegments<=BlobLivingEffects.PerBlobLimit*BlobLivingEffects.MaxFilaments*BlobLivingEffects.Segments&&actor.SecretionBeadCount<=BlobLivingEffects.PerBlobLimit,"Live mucus exceeded its allocation");
                    }
                    if(item.Item3<0&&item.Item1==26)
                    {
                        actor.rest_pose_enabled=false;actor.simulation_enabled=true;actor.effects_enabled=true;
                        actor.UpdateUniforms();camera.Position=target+direction*Math.Min(bounds.Size.Length()+3,20);
                        for(int i=0;i<20;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                        await Capture(viewport,"seed-26-animated");
                        var anchors=BlobLivingEffects.SelectAnchors(data);
                        if(anchors.Count>0)Require(actor.biological_emitters>0&&actor.biological_emitters<=BlobLivingEffects.PerBlobLimit,"Biological effects were not created within the per-blob budget");
                        foreach(var node in actor.body.GetChildren().OfType<MeshInstance3D>())Require(node.Mesh is not SphereMesh,"A legacy spherical biological particle survived");
                        Require(actor.DetachedSalivaCount<=BlobLivingEffects.DropLimit&&actor.SalivaFilamentSegments<=BlobLivingEffects.PerBlobLimit*BlobLivingEffects.MaxFilaments*BlobLivingEffects.Segments,"Fluid drops or strand segments exceeded the per-blob budget");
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
                        await Capture(viewport,"seed-26-contact-feedback");
                        // Exercise the exact same pool and ripple shader on a
                        // synthetic water plane, separately from terrain sampling.
                        var waterPoint=actor.GlobalPosition+Vector3.Right*.8f;
                        Require(actor.ContactFeedback.EmitContact(new BlobContactFeedback.Contact(waterPoint,Vector3.Up,true,.9f,false)),"Water splash pool rejected a valid contact");
                        actor._Process(1.0/60);Require(actor.ContactFeedback.ActiveMarks<=4&&actor.contact_effect_count<=12,"Water feedback exceeded its pool budget");
                        await Capture(viewport,"seed-26-water-feedback");
                        actor.effects_enabled=false;actor.biological_audio_enabled=false;
                        actor._Process(1.0/60);
                        Require(actor.contact_effect_count==0&&actor.ContactFeedback.ActiveMarks==0,"Disabling contact effects left live pooled resources");
                        actor.SetProcess(true);
                        for(int i=0;i<3;i++)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);
                        Require(actor.biological_emitters==0&&actor.DetachedSalivaCount==0&&actor.SalivaFilamentSegments==0&&actor.SecretionBeadCount==0,"Disabling biological effects did not release emitters");
                    }
                    }
                    if(!wide&&item.Item3<0&&item.Item1 is 22 or 28)
                    {
                        camera.Size=wholeBodySize;camera.Position=target+direction*(bounds.Size.Length()+3);camera.LookAt(target);
                        await ProfileLoadedBlob(viewport,actor,item.Item1);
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
            Require(ordinarySpecimens==0||enrichedSpecimens*2>=ordinarySpecimens,"Most ordinary specimens lost their layered secondary biology");
            Require(ordinarySpecimens==0||sacSpecimens*4>=ordinarySpecimens*3,"Translucent sacs are missing from too many ordinary rendered specimens");
            GD.Print($"BLOB_ENRICHED_POPULATION extra={enrichedSpecimens}/{ordinarySpecimens} sac={sacSpecimens}/{ordinarySpecimens}");
            if(!smoke)Require(sheet.SavePng(wide?"res://data/blob-visual-validation/reference-seeds-01-40.png":"res://data/blob-visual-validation/seeds-23-32-contact-sheet.png")==Error.Ok,"Could not save seed contact sheet");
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

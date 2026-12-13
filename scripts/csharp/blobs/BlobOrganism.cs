using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>One deformable tissue frame, three render groups and a bounded anatomical collision cage.</summary>
public partial class BlobOrganism : CharacterBody3D
{
    [Signal] public delegate void SeekCompletedEventHandler();
    public BlobAppendageContacts contacts{get;set;}=new();
    public BlobSurfaceCirculation solver{get;set;}=new();
    public double playback_rate{get;set;}=1;
    public bool debug_features{get;set;}
    public bool debug_regions{get;set;}
    public bool debug_strain{get;set;}
    public bool rest_pose_enabled{get;set;}
    public Transform3D initial_transform{get;set;}=Transform3D.Identity;
    public double rest_height{get;set;}=1;
    public int seek_token{get;set;}
    public string gait_fallback_reason{get;set;}="";
    public bool debug_contacts{get;set;}
    public bool gait_enabled{get;set;}=true;
    public double body_contact_slip{get;set;}
    public D anatomy{get;set;}=new();
    private string locomotion="roll";
    public override Variant _Get(StringName property)=>property=="locomotion"?(Variant)locomotion:default(Variant);
    public override Godot.Collections.Array<D> _GetPropertyList()=>new(){new D{["name"]="locomotion",["type"]=(int)Variant.Type.String,["usage"]=(int)PropertyUsageFlags.Default}};
    public override bool _Set(StringName property,Variant value){if(property=="locomotion"){locomotion=value.AsString();return true;}return false;}
    public double speed{get;set;}
    public Vector3 direction{get;set;}=Vector3.Forward;
    public double ground_height{get;set;}
    public Node3D body{get;set;}=new();
    public Godot.Collections.Array<D> attachments{get;set;}=new();
    public Godot.Collections.Array<ShaderMaterial> materials{get;set;}=new();
    public Godot.Collections.Array<MeshInstance3D> render_instances{get;set;}=new();
    public Skeleton3D skeleton{get;set;}=new();
    public Node? terrain{get;set;}
    public bool travel_enabled{get;set;}
    public bool simulation_enabled{get;set;}=true;
    public bool effects_enabled{get;set;}=true;
    public bool biological_audio_enabled{get;set;}=true;
    public int contact_effect_count=>contactFeedback?.ActiveDrops??0;
    internal BlobContactFeedback? ContactFeedback=>contactFeedback;
    private BlobContactFeedback? contactFeedback;
    private BlobBiologicalAudio? biologicalAudio;
    private double poseUploadAccumulator;
    public int biological_emitters=>livingEffects?.ActiveCount??0;
    internal int DetachedSalivaCount=>livingEffects?.VisibleDropCount??0;
    internal int SalivaFilamentSegments=>livingEffects?.VisibleFilamentSegments??0;
    private BlobLivingEffects? livingEffects;
    private float materialDetail=1;
    private double shellRestHeight=.01,limbRestHeight=.01;
    private Texture2DArray? tissueTexture,microTissueTexture;
    public bool debug_circulation{get;set;}
    public double phase{get;set;}
    public double roll_angle{get;set;}
    public int lod_count{get;set;}
    public ulong last_simulation_usec{get;set;}
    private double stallTime,strokeTime,rearLag,rearLagVelocity;
    private int lastCycles;
    private readonly MeshInstance3D debugMesh=new();
    // The deformable organism already runs visual deformation on the GPU.
    // Reuse its optional debug draw resources instead of creating a new
    // ImmediateMesh and material on every physics frame.
    private readonly ImmediateMesh debugLines=new();
    private readonly StandardMaterial3D debugLineMaterial=new()
    {
        ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,
        VertexColorUseAsAlbedo=true
    };
    private readonly List<Vector3> bodyContactRest=new();
    private readonly Dictionary<int,Vector3> bodyGrips=new();
    private readonly List<CollisionShape3D> collisionNodes=new();
    private readonly BlobCurveFrames Frames=new();
    private D Dna=>anatomy["dna"].AsGodotDictionary();
    private D Rig=>anatomy["rig"].AsGodotDictionary();
    private static bool Is(string v,params string[] choices)=>Array.IndexOf(choices,v)>=0;
    private static double Smooth(double a,double b,double x){double t=Math.Clamp((x-a)/(b-a),0,1);return t*t*(3-2*t);}
    private static double Mod(double value,double modulus)=>value-Math.Floor(value/modulus)*modulus;
    public void configure(D data)
    {
        anatomy=data;initial_transform=GlobalTransform;var bodyMesh=data["body"].AsGodotDictionary();var features=data["features"].AsGodotArray();var appendages=data["appendages"].AsGodotArray();var vertices=bodyMesh["vertices"].AsVector3Array();double lowest=0;
        foreach(var p in vertices)lowest=Math.Min(lowest,p.Y);rest_height=-lowest+.01;
        if(!Rig.ContainsKey("obstacle_volumes"))
        {
            var volumes=new A();Rig["obstacle_volumes"]=volumes;foreach(var value in features){var f=value.AsGodotDictionary();var radii=f["radii"].AsVector3();if(f.ContainsKey("points")||f["subtract"].AsBool()||radii[(int)radii.MaxAxisIndex()]<Dna["size"].AsDouble()*.18)continue;volumes.Add(new D{["center"]=f["center"],["radii"]=radii,["basis"]=(f.TryGetValue("inverse_basis",out var basis)?basis.AsBasis():Basis.Identity).Transposed(),["feature_id"]=f["id"]});}
        }
        locomotion=Dna["locomotion"].AsString();var core=Dna["core_radii"].AsVector3();
        for(int cell=0;cell<3;cell++)foreach(double edge in new[]{-1.0,1.0}){var target=new Vector3(0,(float)(-core.Y*.85),(float)((cell-1.0)*core.Z*.45+edge*core.Z*.24));double best=double.PositiveInfinity;int selected=0;for(int i=0;i<vertices.Length;i++){double score=vertices[i].DistanceSquaredTo(target);if(score<best){best=score;selected=i;}}bodyContactRest.Add(vertices[selected]);}
        solver.configure(Dna,Rig,bodyMesh);tissueTexture=BlobTissueLibrary.Acquire();microTissueTexture=BlobTissueLibrary.AcquireMicro();AddChild(body);body.Name="DeformableShell";
        var coupledMeshes=new List<D>();var membraneMeshes=new List<D>();var detailMeshes=new List<D>();var veilMeshes=new List<D>();
        foreach(var value in appendages)
        {
            var item=value.AsGodotDictionary();var f=item["feature"].AsGodotDictionary();
            (f.TryGetValue("transparent_veil",out var veil)&&veil.AsBool()?veilMeshes:f["tissue"].AsString()=="membrane"?membraneMeshes:IsNearDetail(f)?detailMeshes:coupledMeshes).Add(item["mesh"].AsGodotDictionary());attachments.Add(new D{["feature"]=f});
        }
        using var coupled=MergeGroups(coupledMeshes);using var membranes=MergeGroups(membraneMeshes);using var micro=MergeGroups(detailMeshes);using var veils=MergeGroups(veilMeshes);
        var groups=new[]{bodyMesh,coupled,membranes,micro,veils};
        for(int index=0;index<groups.Length;index++)
        {
            var group=groups[index];if(group["vertices"].AsVector3Array().Length==0)continue;
            var instance=MakeInstance(group,MakeMaterial(index==4,index==4));
            if(index==4){instance.Name="TranslucentBiologicalVeils";instance.VisibilityRangeEnd=55;instance.VisibilityRangeEndMargin=8;instance.CastShadow=GeometryInstance3D.ShadowCastingSetting.Off;}
            if(index==3){instance.Name="NearAnatomicalDetail";instance.VisibilityRangeEnd=55;instance.VisibilityRangeEndMargin=8;}
            body.AddChild(instance);render_instances.Add(instance);
        }
        skeleton.Name="AnatomicalCage";body.AddChild(skeleton);var bones=Rig["bone_positions"].AsGodotArray();for(int i=0;i<bones.Count;i++){skeleton.AddBone($"mass_{i}");if(i>0)skeleton.SetBoneParent(i,0);var parent=i>0?bones[0].AsVector3():Vector3.Zero;skeleton.SetBoneRest(i,new Transform3D(Basis.Identity,bones[i].AsVector3()-parent));}skeleton.ResetBonePoses();
        foreach(var value in Rig["collision_proxies"].AsGodotArray().Take(5))
        {
            var proxy=value.AsGodotDictionary();var radii=proxy["radii"].AsVector3();
            // The native CollisionShape3D retains the shape resource. Release our
            // temporary managed reference immediately, rather than relying on
            // finalization after an organism or its physics world is destroyed.
            using var shape=new SphereShape3D{Radius=(float)Math.Max(.12,Math.Min(radii.X,Math.Min(radii.Y,radii.Z))*.9)};
            var collision=new CollisionShape3D{Shape=shape,Position=solver.map_point(proxy["center"].AsVector3())+Vector3.Up*(float)solver.height};
            AddChild(collision);collisionNodes.Add(collision);
        }
        SetMeta("blob_dna",Dna);SetMeta("blob_rig",Rig);AddChild(debugMesh);
        if(!Dna.ContainsKey("roll_compatibility"))Dna["roll_compatibility"]=features.Any(v=>v.AsGodotDictionary()["feature_type"].AsString()=="embedded_face")?.28:Rig["chains"].AsGodotArray().Any(v=>v.AsGodotDictionary()["kind"].AsString()=="leg")?.5:1.0;
        contacts.configure(this,Rig["chains"].AsGodotArray());set_locomotion(locomotion);UpdateRestSupport();UpdateUniforms();
        if(anatomy["stages"].AsGodotArray()[^1].AsGodotDictionary()["pass"].AsInt32()==7)
        {
            livingEffects=new BlobLivingEffects(this,data);
            contactFeedback=new BlobContactFeedback(this);
            biologicalAudio=new BlobBiologicalAudio(this,BlobLivingEffects.SelectAnchors(data));
        }
    }
    private ShaderMaterial MakeMaterial(bool membrane,bool veil=false)
    {
        var mat=new ShaderMaterial{Shader=GD.Load<Shader>(veil?"res://shaders/blob_veil.gdshader":membrane?"res://shaders/blob_membrane.gdshader":"res://shaders/blob_organism.gdshader")};var stages=anatomy["stages"].AsGodotArray();mat.SetShaderParameter("tissue_enabled",stages[^1].AsGodotDictionary()["pass"].AsInt32()==7);var controls=Dna["controls"].AsGodotDictionary();
        mat.SetShaderParameter("hydration_level",controls["wetness"]);mat.SetShaderParameter("translucency",controls["translucency"]);mat.SetShaderParameter("tissue_variant_seed",(float)(Dna["seed"].AsInt64()%8191));
        mat.SetShaderParameter("roughness_scale",controls["roughness"]);mat.SetShaderParameter("vein_visibility",controls["veins"]);mat.SetShaderParameter("microdetail",controls["microdetail"]);
        mat.SetShaderParameter("fold_visibility",Dna["profile"].AsString()=="smooth_mimic"?0f:Math.Clamp(controls["folds"].AsSingle(),0,1));
        if(!membrane&&Dna.TryGetValue("surface_style",out var style))mat.SetShaderParameter("surface_style",style);
        if(Dna.TryGetValue("surface_phase",out var surfacePhase))mat.SetShaderParameter("surface_phase",surfacePhase);
        if(Dna.TryGetValue("surface_scale",out var scale))mat.SetShaderParameter("surface_scale",scale);
        if(tissueTexture is not null){mat.SetShaderParameter("tissue_patterns",tissueTexture);mat.SetShaderParameter("tissue_maps_ready",true);}
        if(microTissueTexture is not null){mat.SetShaderParameter("micro_tissue_patterns",microTissueTexture);mat.SetShaderParameter("micro_tissue_ready",true);}
        mat.SetShaderParameter("tissue_unit",Math.Max(.12,Dna["size"].AsDouble()));mat.SetShaderParameter("follow_through",controls["follow_through"]);mat.SetShaderParameter("wobble",controls["wobble"]);materials.Add(mat);return mat;
    }
    private void UpdateRestSupport()
    {
        // A decorative strand cannot carry the organism's weight. Using all
        // appendage bounds here made the entire mass hover above its tail or
        // mucus. Only an actual leg and its gripping extremities may raise a
        // limb-driven rest pose above the body's own supporting surface.
        float bottom=0;
        foreach(var p in anatomy["body"].AsGodotDictionary()["vertices"].AsVector3Array())bottom=Math.Min(bottom,p.Y);
        shellRestHeight=-bottom+.01;
        var features=anatomy["features"].AsGodotArray();var ids=Rig["chain_ids"].AsGodotDictionary();var chains=Rig["chains"].AsGodotArray();
        foreach(var value in anatomy["appendages"].AsGodotArray())
        {
            var entry=value.AsGodotDictionary();var feature=entry["feature"].AsGodotDictionary();
            if(!Is(feature["feature_type"].AsString(),"muscular_limb","jointed_limb","gripping_palm","gripping_digit"))continue;
            int id=feature["id"].AsInt32();bool supporting=false;
            for(int steps=0;id>=0&&steps<features.Count;steps++)
            {
                if(ids.TryGetValue(id,out var chain)){supporting=chains[chain.AsInt32()].AsGodotDictionary()["kind"].AsString()=="leg";break;}
                id=features[id].AsGodotDictionary()["parent"].AsInt32();
            }
            if(supporting)foreach(var p in entry["mesh"].AsGodotDictionary()["vertices"].AsVector3Array())bottom=Math.Min(bottom,p.Y);
        }
        limbRestHeight=-bottom+.01;rest_height=solver.use_leg_support?limbRestHeight:shellRestHeight;
    }
    internal static bool IsNearDetail(D feature)
    {
        string kind=feature["feature_type"].AsString();
        if(feature.TryGetValue("transparent_veil",out var veil)&&veil.AsBool())return true;
        if(feature.TryGetValue("network_near_only",out var near)&&near.AsBool())return true;
        if(kind is "embedded_eye" or "mouth_tooth" or "capillary" or "attachment_fiber" or "facial_drape" or "root_curtain" or "tissue_graft")return true;
        return feature.TryGetValue("module_kind",out var module)&&module.AsString()=="cavity";
    }
    private MeshInstance3D MakeInstance(D data,Material material)
    {
        using var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);foreach(var pair in new[]{("vertices",Mesh.ArrayType.Vertex),("normals",Mesh.ArrayType.Normal),("indices",Mesh.ArrayType.Index),("colors",Mesh.ArrayType.Color),("uvs",Mesh.ArrayType.TexUV),("uvs2",Mesh.ArrayType.TexUV2),("anchors",Mesh.ArrayType.Custom0),("binds",Mesh.ArrayType.Custom1),("chain_binds",Mesh.ArrayType.Custom2),("regions",Mesh.ArrayType.Custom3)})arrays[(int)pair.Item2]=data[pair.Item1];
        ulong flags=((ulong)Mesh.ArrayCustomFormat.RgbaFloat<<(int)Mesh.ArrayFormat.FormatCustom0Shift)|((ulong)Mesh.ArrayCustomFormat.RgbaFloat<<(int)Mesh.ArrayFormat.FormatCustom1Shift)|((ulong)Mesh.ArrayCustomFormat.RgbaFloat<<(int)Mesh.ArrayFormat.FormatCustom2Shift)|((ulong)Mesh.ArrayCustomFormat.RgbaFloat<<(int)Mesh.ArrayFormat.FormatCustom3Shift);
        using var lods=new D();var indices=data["indices"].AsInt32Array();int previous=indices.Length;
        foreach(var level in new[]{("lod_medium",.045f),("lod_far",.14f)})
        {
            if(!data.TryGetValue(level.Item1,out var value))continue;var reduced=value.AsInt32Array();
            if(reduced.Length>0&&reduced.Length<previous){lods[level.Item2]=reduced;previous=reduced.Length;}
        }
        // Godot 4.x bindings do not fence every native-call argument's
        // managed lifetime (godotengine/godot#125198). Keep all input
        // containers, including optional ones, owned until import returns.
        var blendShapes=new Godot.Collections.Array<A>();
        using var blendShapeStorage=(A)blendShapes;
        using var importer=new ImporterMesh();importer.AddSurface(Mesh.PrimitiveType.Triangles,arrays,blendShapes,lods,material,"anatomical_surface",flags);
        lod_count+=importer.GetSurfaceLodCount(0);var core=Dna["core_radii"].AsVector3();var mesh=importer.GetMesh();
        var instance=new MeshInstance3D{Mesh=mesh,MaterialOverride=material,ExtraCullMargin=(float)(Math.Max(core.Y,core.Z)*1.5),LodBias=.8f};
        GC.KeepAlive(mesh);GC.KeepAlive(material);return instance;
    }
    // Copy each native packed buffer once. Repeated Concat on the accumulated
    // group was quadratic in appendage count and caused large temporary RAM spikes.
    private static D MergeGroups(List<D> meshes)
    {
        var vertices=new List<Vector3>();var normals=new List<Vector3>();var colors=new List<Color>();
        var uv=new List<Vector2>();var uv2=new List<Vector2>();var anchors=new List<float>();var mechanics=new List<float>();var binds=new List<float>();var chains=new List<float>();var regions=new List<float>();
        var indices=new List<int>();var medium=new List<int>();var far=new List<int>();
        foreach(var mesh in meshes)
        {
            int offset=vertices.Count;
            vertices.AddRange(mesh["vertices"].AsVector3Array());normals.AddRange(mesh["normals"].AsVector3Array());colors.AddRange(mesh["colors"].AsColorArray());
            uv.AddRange(mesh["uvs"].AsVector2Array());uv2.AddRange(mesh["uvs2"].AsVector2Array());
            anchors.AddRange(mesh["anchors"].AsFloat32Array());mechanics.AddRange(mesh["mechanics"].AsFloat32Array());binds.AddRange(mesh["binds"].AsFloat32Array());chains.AddRange(mesh["chain_binds"].AsFloat32Array());regions.AddRange(mesh["regions"].AsFloat32Array());
            var full=mesh["indices"].AsInt32Array();
            foreach(int i in full)indices.Add(i+offset);
            foreach(int i in mesh.TryGetValue("lod_medium",out var m)?m.AsInt32Array():full)medium.Add(i+offset);
            foreach(int i in mesh.TryGetValue("lod_far",out var l)?l.AsInt32Array():full)far.Add(i+offset);
        }
        return new D{["vertices"]=vertices.ToArray(),["normals"]=normals.ToArray(),["colors"]=colors.ToArray(),["uvs"]=uv.ToArray(),["uvs2"]=uv2.ToArray(),["anchors"]=anchors.ToArray(),["mechanics"]=mechanics.ToArray(),["binds"]=binds.ToArray(),["chain_binds"]=chains.ToArray(),["regions"]=regions.ToArray(),["indices"]=indices.ToArray(),["lod_medium"]=medium.ToArray(),["lod_far"]=far.ToArray()};
    }
    public override void _Process(double delta)
    {
        if(anatomy.Count==0||!IsInstanceValid(body))return;
        var camera=GetViewport().GetCamera3D();
        float distance=camera is null?float.PositiveInfinity:camera.GlobalPosition.DistanceTo(GlobalPosition);
        float detail=1-Math.Clamp((distance-22)/48,0,1);
        solver.facial_detail=1-Math.Clamp((distance-32)/45,0,1);solver.secondary_detail=1-Math.Clamp((distance-32)/55,0,1);
        if(Math.Abs(detail-materialDetail)>.055f||detail==0&&materialDetail!=0||detail==1&&materialDetail!=1){materialDetail=detail;foreach(var material in materials)material.SetShaderParameter("detail_quality",detail);foreach(var instance in render_instances)instance.LodBias=Mathf.Lerp(.42f,.80f,detail);}
        livingEffects?.Update(distance);
        var contact=contactFeedback?.Update(delta,distance);
        biologicalAudio?.Update(distance,contact);
    }
    public override void _ExitTree()
    {
        livingEffects?.Release();livingEffects=null;contactFeedback?.Release();contactFeedback=null;
        biologicalAudio?.Release();biologicalAudio=null;
        if(tissueTexture is not null){BlobTissueLibrary.Release();tissueTexture=null;}
        if(microTissueTexture is not null){BlobTissueLibrary.ReleaseMicro();microTissueTexture=null;}
    }
    public override void _PhysicsProcess(double delta){if(simulation_enabled&&!rest_pose_enabled)simulate(delta);}
    public void simulate(double delta)
    {
        if(anatomy.Count==0)return;ulong started=Time.GetTicksUsec();double dt=Math.Clamp(delta*playback_rate,0,.04);if(dt<=0)return;
        if(direction.LengthSquared()>.01){double desired=Math.Atan2(-direction.X,-direction.Z);solver.heading+=Math.Clamp(Mathf.AngleDifference(solver.heading,desired),-dt*.65,dt*.65);}var steering=Vector3.Forward.Rotated(Vector3.Up,(float)solver.heading);SampleGround();double traction=gait_enabled?contacts.traction(locomotion):0,drive=1;
        if(Is(locomotion,"limb","vine","drag","multicontact"))drive=traction;else if(locomotion=="hybrid")drive=.55+.45*traction;
        // Body contact is used exclusively by contractile movement. Other
        // locomotion modes previously copied the full body mesh and bind
        // buffers every physics tick without ever consuming the result.
        bool muscle=Is(locomotion,"contractile","peristaltic","undulate","pulse");
        var previous=muscle?BodyContactPoints():Array.Empty<Vector3>();
        strokeTime+=dt*Math.Abs(speed);solver.strain=Vector3.Zero;
        if(Is(locomotion,"contractile","peristaltic","undulate","pulse")){double stroke=Mod(strokeTime,1.4)/1.4;var strain=Vector3.Zero;for(int chamber=0;chamber<3;chamber++){double t=Mod(stroke-chamber*(Is(locomotion,"peristaltic","undulate")?.22:0),1),envelope=Smooth(0,.3,t)*(1-Smooth(.55,.95,t));strain[chamber]=(float)(envelope*(locomotion=="pulse"?.13:.22));}solver.strain=strain;drive=.25+.75*Smooth(0,.35,stroke)*(1-Smooth(.6,.95,stroke));}
        double dragTarget=locomotion=="drag"?.12*Math.Min(Math.Abs(speed),1)*traction:0;rearLagVelocity+=((dragTarget-rearLag)*12-rearLagVelocity*6)*dt;rearLag+=rearLagVelocity*dt;var strainValue=solver.strain;strainValue.Z+=(float)rearLag;solver.strain=strainValue;if(locomotion=="drag")drive*=.45;
        solver.step(dt,speed*drive,locomotion);var muscleDelta=muscle?BodyContactDrive(previous):Vector3.Zero;if(!muscle)bodyGrips.Clear();double distance=solver.current_speed*dt;
        if(travel_enabled){var before=GlobalPosition;var displacement=steering*(float)distance;if(Is(locomotion,"vine","limb","drag","multicontact"))displacement=contacts.pull_displacement(dt,steering,solver.current_speed,locomotion);if(muscle)displacement=muscleDelta;if(IsInsideTree())MoveAndCollide(displacement);else Position+=displacement;distance=(GlobalPosition-before).Dot(steering);if(IsInstanceValid(terrain))ground_height=terrain!.Call("get_height_at",GlobalPosition).AsDouble();var p=GlobalPosition;p.Y=(float)(p.Y+(ground_height-p.Y)*(1-Math.Exp(-dt*14)));GlobalPosition=p;}
        solver.advance_distance(distance);solver._solve_support(0,false);phase=solver.phase;roll_angle=solver.circulation;contacts.gait_enabled=gait_enabled;contacts.secondary_enabled=solver.secondary_enabled;contacts.step(dt,locomotion,steering,solver.current_speed);
        int cycles=contacts.chains.Sum(c=>c.AsGodotDictionary()["cycles"].AsInt32());if(cycles>lastCycles)stallTime=0;else if(travel_enabled&&gait_enabled&&Math.Abs(speed)>.2&&Is(locomotion,"vine","limb","drag","multicontact"))stallTime+=dt;if(!gait_enabled)stallTime=0;lastCycles=cycles;
        if(stallTime>1.8){string previousMode=locomotion;set_locomotion("contractile");gait_fallback_reason=$"{previousMode.Capitalize()} could not establish a safe grip; using contraction";}
        poseUploadAccumulator+=dt;double uploadInterval=materialDetail>=.9f?0:materialDetail>.1f?1.0/30:1.0/15;if(!simulation_enabled||poseUploadAccumulator>=uploadInterval||debug_contacts){UpdateUniforms();poseUploadAccumulator=0;}var bones=Rig["bone_positions"].AsGodotArray();for(int i=0;i<skeleton.GetBoneCount();i++){var parent=i>0?solver.map_point(bones[0].AsVector3()):Vector3.Zero;skeleton.SetBonePosePosition(i,solver.map_point(bones[i].AsVector3())-parent);}var proxies=Rig["collision_proxies"].AsGodotArray();for(int i=0;i<collisionNodes.Count;i++)collisionNodes[i].Position=solver.map_point(proxies[i].AsGodotDictionary()["center"].AsVector3())+Vector3.Up*(float)solver.height;DrawDebug();last_simulation_usec=Time.GetTicksUsec()-started;
    }
    private void SampleGround()
    {
        if(!IsInstanceValid(terrain))return;float extent=Math.Max(solver.footprint.X,solver.footprint.Y);solver.footprint=Vector2.One*extent;
        for(int z=0;z<3;z++)for(int x=0;x<3;x++){var sample=GlobalPosition+new Vector3((x-1)*extent,0,(z-1)*extent);solver.ground[z*3+x]=(float)(terrain!.Call("get_height_at",sample).AsDouble()-GlobalPosition.Y);}
    }
    public void UpdateUniforms()
    {
        var p=body.Position;p.Y=(float)(rest_pose_enabled?rest_height:solver.height);body.Position=p;var uniforms=solver.uniforms();uniforms.Merge(contacts.uniforms(),true);foreach(var material in materials){foreach(var pair in uniforms)material.SetShaderParameter(pair.Key.AsStringName(),pair.Value);material.SetShaderParameter("debug_circulation",debug_circulation);material.SetShaderParameter("debug_features",debug_features);material.SetShaderParameter("debug_regions",debug_regions);material.SetShaderParameter("debug_strain",debug_strain);material.SetShaderParameter("rest_pose",rest_pose_enabled);if(material.Shader?.ResourcePath.EndsWith("/blob_organism.gdshader",StringComparison.Ordinal)==true){material.SetShaderParameter("biology_time",solver.phase);material.SetShaderParameter("biology_idle",solver.idle_enabled);}}
    }
    public void _update_uniforms()=>UpdateUniforms();
    public Vector3 attachment_position(int featureId)
    {
        var features=anatomy["features"].AsGodotArray();var f=features[featureId].AsGodotDictionary();var ids=Rig["chain_ids"].AsGodotDictionary();int id=featureId;
        for(int steps=0;id>=0;steps++){if(id>=features.Count||steps>=features.Count)throw new ArgumentException("Anatomical attachments require an acyclic hierarchy.");if(ids.TryGetValue(id,out var chainId)){var c=contacts.chains[chainId.AsInt32()].AsGodotDictionary();var points=c["points"].AsVector3Array();if(id==featureId)return points[0];if(Is(f["feature_type"].AsString(),"sensory_bulb","gripping_digit","gripping_palm"))return points[^1];return Frames.point(points,f.TryGetValue("parent_along",out var along)?along.AsDouble():.5);}id=features[id].AsGodotDictionary()["parent"].AsInt32();}return GlobalPosition+Vector3.Up*(float)solver.height+solver.map_point(f["center"].AsVector3());
    }
    public void set_locomotion(string mode)
    {
        if(mode=="creep")mode="limb";if(!solver.MODES.Contains(mode))return;gait_fallback_reason="";stallTime=0;string requested=mode;
        bool Reachable(D c,string kind,double fraction){var root=contacts._root(c);return c["kind"].AsString()==kind&&root.Y-contacts._terrain_target(root).Y<c["length"].AsDouble()*fraction;}
        bool legs=contacts.chains.Any(c=>Reachable(c.AsGodotDictionary(),"leg",.94)),vines=contacts.chains.Any(c=>Reachable(c.AsGodotDictionary(),"vine",.82));if(mode=="hybrid"&&solver.roll_safe)mode="roll";if(Is(mode,"roll","hybrid")&&!solver.roll_safe)mode=legs?"limb":vines?"vine":"contractile";if(mode=="limb"&&!legs)mode=vines?"vine":"contractile";if(Is(mode,"vine","drag")&&!vines)mode=legs?"limb":"contractile";if(mode=="multicontact"&&!(legs||vines))mode="peristaltic";if(mode!=requested)gait_fallback_reason=$"{requested.Capitalize()} is incompatible with this anatomy; using {mode}";solver.use_leg_support=mode=="limb";rest_height=solver.use_leg_support?limbRestHeight:shellRestHeight;if(mode!=locomotion){locomotion=mode;contacts.force_release=true;bodyGrips.Clear();}
        // The rest-pose inspector deliberately stops physics. Reflect gait
        // changes immediately instead of waiting for a simulation update.
        if(rest_pose_enabled){var p=body.Position;p.Y=(float)rest_height;body.Position=p;}
    }
    private void DrawDebug()
    {
        debugMesh.Visible=debug_contacts;
        if(!debug_contacts)return;
        debugLines.ClearSurfaces();
        debugLines.SurfaceBegin(Mesh.PrimitiveType.Lines,debugLineMaterial);
        foreach(var value in contacts.chains){var c=value.AsGodotDictionary();debugLines.SurfaceSetColor(c["state"].AsString()=="stance"&&c["active"].AsBool()?Colors.Green:Colors.Orange);var points=c["points"].AsVector3Array();for(int i=0;i<7;i++){debugLines.SurfaceAddVertex(points[i]-GlobalPosition);debugLines.SurfaceAddVertex(points[i+1]-GlobalPosition);}var target=c["target"].AsVector3()-GlobalPosition;foreach(var axis in new[]{Vector3.Right,Vector3.Up,Vector3.Forward}){debugLines.SurfaceAddVertex(target-axis*.07f);debugLines.SurfaceAddVertex(target+axis*.07f);}}
        debugLines.SurfaceSetColor(Colors.Cyan);foreach(var sample in solver.support_samples){var point=solver.map_bound(sample["p"].AsVector3(),sample["group"].AsInt32(),sample["weight"].AsDouble())+Vector3.Up*(float)solver.height;debugLines.SurfaceAddVertex(point);debugLines.SurfaceAddVertex(point+Vector3.Up*.05f);}debugLines.SurfaceEnd();
        if(!ReferenceEquals(debugMesh.Mesh,debugLines))debugMesh.Mesh=debugLines;
    }
    private Vector3[] BodyContactPoints()
    {
        return bodyContactRest.Select(p=>solver.map_point(p)+Vector3.Up*(float)solver.height).ToArray();
    }
    private Vector3 BodyContactDrive(Vector3[] previous)
    {
        var current=BodyContactPoints();var correction=Vector3.Zero;int count=0;var used=new HashSet<int>();double stroke=Mod(strokeTime,1.4)/1.4;
        for(int cell=0;cell<3;cell++){double t=Mod(stroke-cell*(Is(locomotion,"peristaltic","undulate")?.22:0),1);int index=cell*2+(speed<0?(t<.5?1:0):(t<.5?0:1));used.Add(index);if(!bodyGrips.ContainsKey(index))bodyGrips[index]=GlobalPosition+previous[index];var residual=bodyGrips[index]-(GlobalPosition+current[index]);residual.Y=0;correction+=residual;count++;}
        foreach(int index in bodyGrips.Keys.ToArray())if(!used.Contains(index))bodyGrips.Remove(index);correction/=Math.Max(count,1);body_contact_slip=0;foreach(int index in used){var residual=bodyGrips[index]-(GlobalPosition+current[index]+correction);residual.Y=0;body_contact_slip=Math.Max(body_contact_slip,residual.Length());}return correction.LimitLength(.04f);
    }
    public Signal seek(double seconds)
    {
        int token=++seek_token;Callable.From(()=>SeekPlayback(seconds,token)).CallDeferred();return new Signal(this,SignalName.SeekCompleted);
    }
    private async void SeekPlayback(double seconds,int token)
    {
        try
        {
            if(token!=seek_token||!IsInsideTree()||IsQueuedForDeletion())return;simulation_enabled=false;rest_pose_enabled=false;contactFeedback?.Reset();biologicalAudio?.Stop();livingEffects?.Release();GlobalTransform=initial_transform;solver=new BlobSurfaceCirculation();solver.configure(Dna,Rig,anatomy["body"].AsGodotDictionary());contacts=new BlobAppendageContacts();contacts.configure(this,Rig["chains"].AsGodotArray());strokeTime=0;rearLag=0;rearLagVelocity=0;bodyGrips.Clear();phase=0;roll_angle=0;stallTime=0;lastCycles=0;set_locomotion(locomotion);
            for(int frame=0;frame<(int)Math.Ceiling(Math.Clamp(seconds,0,12)*30);frame++){if(token!=seek_token||!IsInstanceValid(this)||IsQueuedForDeletion())return;simulate(1.0/30);if(frame%8==0)await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}if(token==seek_token&&IsInstanceValid(this)&&!IsQueuedForDeletion())UpdateUniforms();
        }
        catch(Exception error){if(IsInstanceValid(this)&&!IsQueuedForDeletion()){simulation_enabled=false;GD.PushError("Organism replay stopped: "+error.Message);}}
        finally{if(IsInstanceValid(this)&&!IsQueuedForDeletion())EmitSignal(SignalName.SeekCompleted);}
    }
}

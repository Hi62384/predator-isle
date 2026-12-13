using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>Shared endpoint skinning with bounded, protected anatomical material islands.</summary>
public partial class BlobDeformationBindings : RefCounted
{
    public const int MAX_GROUPS=32,MAX_CHAINS=16,JOINTS=8;
    private readonly BlobCurveFrames Frames=new();
    private readonly OrganicCurveGeometry Curves=new();
    private static string Text(D d,string key)=>d[key].AsString();
    private static bool Flag(D d,string key)=>d.TryGetValue(key,out var v)&&v.AsBool();
    private static bool Is(string value,params string[] choices)=>Array.IndexOf(choices,value)>=0;
    public D finalize(D data)
    {
        var groups=new A();var groupIds=new D();var chains=new A();var chainIds=new D();
        var features=data["features"].AsGodotArray();var dna=data["dna"].AsGodotDictionary();var rig=data["rig"].AsGodotDictionary();double size=dna["size"].AsDouble();
        for(int pass=0;pass<2;pass++)foreach(var value in features)
        {
            var f=value.AsGodotDictionary();string kind=Text(f,"feature_type"),tissue=Text(f,"tissue");
            bool protect=Is(kind,"embedded_face","sensory_stalk","sensory_sprout","muscular_limb","jointed_limb","major_vine","vestigial_limb");
            if(protect!=(pass==0)||(!protect&&!Is(kind,"inflated_sac","satellite_sac","growth_nodule","porous_mantle","cartilage_plate","bruise_patch"))||groups.Count>=MAX_GROUPS)continue;
            var radii=f["radii"].AsVector3();var direction=f["direction"].AsVector3();
            if(f.ContainsKey("points")){var points=f["points"].AsGodotArray();radii=Vector3.One*(float)Math.Max((double)radii.X*3,size*.22);direction=(points[1].AsVector3()-points[0].AsVector3()).Normalized();}
            double stiffness=tissue switch{"face"=>.94,"cartilage"=>.9,"sponge"=>.8,"sac"=>.35,_=>.65};
            groupIds[f["id"]]=groups.Count;
            groups.Add(new D{["feature_id"]=f["id"],["center"]=f["center"],["radii"]=radii,["direction"]=direction,["stiffness"]=stiffness,["protected"]=protect,["minimum_scale"]=stiffness>.8?.91:.74,["circulation_gain"]=protect?0.0:1.0,["tissue"]=tissue});
        }
        foreach(string kind in new[]{"membrane_support","muscular_limb","jointed_limb","major_vine","vestigial_limb","sensory_stalk","sensory_sprout"})foreach(var value in features)
        {
            var f=value.AsGodotDictionary();if(Text(f,"feature_type")!=kind||chains.Count>=MAX_CHAINS||Flag(f,"omitted"))continue;
            var points=new A();foreach(var p in f["points"].AsGodotArray()){var v=p.AsVector3();points.Add(new A{v.X,v.Y,v.Z});}
            var curve=Curves.sample(new D{["points"]=points,["radii"]=f["radii_profile"]},8,true);
            var rest=f.TryGetValue("binding_curve",out var existing)?existing.AsVector3Array():resample(curve["points"].AsVector3Array(),JOINTS);
            if(rest.Length!=JOINTS)throw new ArgumentException("An anatomical binding must contain eight joints.");
            f["binding_curve"]=rest;var lengths=new float[JOINTS-1];double length=0;
            for(int i=0;i<lengths.Length;i++){lengths[i]=rest[i].DistanceTo(rest[i+1]);length+=lengths[i];}
            chainIds[f["id"]]=chains.Count;double phase=f["id"].AsDouble()*.61803398875;phase-=Math.Floor(phase);
            chains.Add(new D{["feature_id"]=f["id"],["kind"]=kind=="major_vine"?"vine":Is(kind,"sensory_stalk","sensory_sprout","membrane_support","vestigial_limb")?"passive":"leg",["rest"]=rest,["lengths"]=lengths,["length"]=length,["radius"]=f["radii"].AsVector3().X,["phase"]=phase,["stiffness"]=Is(kind,"muscular_limb","jointed_limb")?.85:.4,["group"]=groupIds.TryGetValue(f["id"],out var group)?group.AsInt32():-1});
        }
        rig["facial_motion"]=BlobFacialMotion.Author(features);
        rig["material_groups"]=groups;rig["chains"]=chains;rig["chain_ids"]=chainIds;rig["group_ids"]=groupIds;
        BindMesh(data["body"].AsGodotDictionary(),features,groupIds,chains,chainIds,-1);
        foreach(var value in data["appendages"].AsGodotArray()){var item=value.AsGodotDictionary();BindMesh(item["mesh"].AsGodotDictionary(),features,groupIds,chains,chainIds,item["feature"].AsGodotDictionary()["id"].AsInt32());}
        bool face=features.Any(v=>Text(v.AsGodotDictionary(),"feature_type")=="embedded_face"),legs=chains.Any(v=>Text(v.AsGodotDictionary(),"kind")=="leg"),vines=chains.Any(v=>Text(v.AsGodotDictionary(),"kind")=="vine");
        var core=dna["core_radii"].AsVector3();bool safe=chains.Count==0&&!face&&Math.Max((double)core.Y/core.Z,(double)core.Z/core.Y)<1.4;
        rig["binding_version"]=4;rig["roll_safe"]=safe;dna["requested_locomotion"]=dna["locomotion"];
        if(!safe&&Is(Text(dna,"locomotion"),"roll","hybrid"))dna["locomotion"]=legs?"limb":vines?"vine":"contractile";
        dna["protected_anatomy"]=groups.Any(v=>Flag(v.AsGodotDictionary(),"protected"));dna["roll_compatibility"]=face?.28:legs?.5:1.0;
        return new D{["groups"]=groups.Count,["chains"]=chains.Count,["maximum_groups"]=MAX_GROUPS,["maximum_chains"]=MAX_CHAINS,["joint_count"]=chains.Count*JOINTS};
    }
    private void BindMesh(D mesh,A features,D groups,A chains,D chainIds,int featureId)
    {
        var vertices=mesh["vertices"].AsVector3Array();var owners=mesh["feature_ids"].AsInt32Array();
        var binds=new float[vertices.Length*4];var chainBinds=new float[vertices.Length*4];
        if(featureId<0)
        {
            // Body vertices cannot be independently animated chain/sheet surfaces.
            // Resolve each feature ancestry once rather than crossing Variant dictionaries
            // for every new high-detail facial vertex.
            var groupByFeature=new int[features.Count];
            for(int i=0;i<groupByFeature.Length;i++)groupByFeature[i]=ancestor(i,features,groups)+1;
            for(int i=0;i<vertices.Length;i++){binds[i*4]=groupByFeature[owners[i]];binds[i*4+2]=.4f;}
            mesh["binds"]=binds;mesh["chain_binds"]=chainBinds;return;
        }
        var anchors=mesh["anchors"].AsFloat32Array();
        var feature=features[featureId].AsGodotDictionary();
        if(Flag(feature,"surface_network"))
        {
            float length=0;
            int motionOwner=feature.TryGetValue("network_motion_owner",out var motionId)?motionId.AsInt32():featureId;
            if(motionOwner<0||motionOwner>featureId)throw new ArgumentException("Invalid connective tissue motion ancestor.");
            var motionFeature=features[motionOwner].AsGodotDictionary();
            // A child of either a static sheet or a flexible strand must
            // publish the parent's complete motion contract. The rest
            // shader ignores a static anchor, but leaving per-piece anchors
            // in that case makes attachment metadata inconsistent.
            int g=ancestor(motionOwner,features,groups)+1;
            var points=motionFeature["points"].AsGodotArray();
            for(int j=1;j<points.Count;j++)length+=points[j-1].AsVector3().DistanceTo(points[j].AsVector3());
            var root=motionFeature["center"].AsVector3();float flex=motionFeature["flexibility"].AsSingle();
            float phaseValue=(float)(motionOwner*.61803398875-Math.Floor(motionOwner*.61803398875));
            for(int i=0;i<vertices.Length;i++)
            {
                int j=i*4;binds[j]=g;binds[j+2]=flex>.01f?.8f:.4f;
                anchors[j]=root.X;anchors[j+1]=root.Y;anchors[j+2]=root.Z;anchors[j+3]=flex>.01f?flex:0;
                if(flex>.01f){binds[j+1]=Math.Max(.06f,length);binds[j+3]=phaseValue;}
            }
            mesh["binds"]=binds;mesh["chain_binds"]=chainBinds;mesh["anchors"]=anchors;return;
        }
        var parameters=mesh.TryGetValue("sheet_params",out var sheetParameters)?sheetParameters.AsVector2Array():Array.Empty<Vector2>();
        var sheetOffsets=mesh.TryGetValue("sheet_offsets",out var sheetData)?sheetData.AsVector2Array():Array.Empty<Vector2>();var mechanics=mesh["mechanics"].AsFloat32Array();
        var rests=chains.Select(v=>v.AsGodotDictionary()["rest"].AsVector3Array()).ToArray();var normals=rests.Select(r=>Frames.normals(r)).ToArray();
        float freeLength=0,freeFlexibility=0;int freeOwner=featureId;var freeRoot=Vector3.Zero;
        // Children of an unbound flexible branch must inherit the same field;
        // independently moving a finger and its parent palm detaches them.
        for(int id=featureId;id>=0;)
        {
            var host=features[id].AsGodotDictionary();
            if(host.TryGetValue("flexibility",out var flex)&&flex.AsDouble()>.05&&host.ContainsKey("points"))
            {
                var points=host["points"].AsGodotArray();float length=0;
                for(int j=1;j<points.Count;j++)length+=points[j-1].AsVector3().DistanceTo(points[j].AsVector3());
                if(length>.06f){freeOwner=id;freeLength=length;freeFlexibility=(float)Math.Clamp(flex.AsDouble(),0,.9);freeRoot=host["center"].AsVector3();}
            }
            id=host["parent"].AsInt32();
        }
        // Decode the mesh's single owner and chain once. Per-vertex native
        // dictionary lookups dominated detailed face/graft binding cost.
        int owner=featureId,group=ancestor(owner,features,groups)+1,chain=ancestor(owner,features,chainIds);
        var f=features[owner].AsGodotDictionary();string kind=Text(f,"feature_type");
        bool eye=kind=="embedded_eye",sheet=Flag(f,"sheet"),direct=chainIds.ContainsKey(owner);
        var eyeInverse=eye?f["surface_basis"].AsBasis().Transposed():Basis.Identity;
        var eyeCenter=eye?f["center"].AsVector3():Vector3.Zero;var eyeRadii=eye?f["radii"].AsVector3():Vector3.One;
        int parent=f["parent"].AsInt32();float phase=(float)(parent*.61803398875-Math.Floor(parent*.61803398875));
        int supportA=-1,supportB=-1;
        if(sheet){var ids=f["support_ids"].AsGodotArray();supportA=chainIds.TryGetValue(ids[0],out var av)?av.AsInt32():-1;supportB=chainIds.TryGetValue(ids[1],out var bv)?bv.AsInt32():-1;}
        bool validSheet=sheet&&supportA>=0&&supportB>=0&&parameters.Length==vertices.Length&&sheetOffsets.Length==vertices.Length;
        double fixedT=1;float collarEnd=.18f;
        if(chain>=0)
        {
            if(!direct){if(f.TryGetValue("parent_along",out var along))fixedT=along.AsDouble();else if(!Is(kind,"gripping_digit","gripping_palm","sensory_bulb"))fixedT=closest_parameter(f["center"].AsVector3(),rests[chain]);}
            var c=chains[chain].AsGodotDictionary();collarEnd=c["kind"].AsString()=="web"?0:Math.Clamp(c["radius"].AsSingle()*2.3f/Math.Max(.05f,c["length"].AsSingle()),.085f,.24f);
            int chainFeature=c["feature_id"].AsInt32();
            if(Text(features[chainFeature].AsGodotDictionary(),"feature_type")=="membrane_support")collarEnd=0;
        }
        var frameCache=new Dictionary<double,(Vector3 Point,Basis Inverse)>();
        for(int i=0;i<vertices.Length;i++)
        {
            int at=i*4;binds[at]=group;binds[at+2]=.4f;
            if(eye)
            {
                var q=eyeInverse*(vertices[i]-eyeCenter)/eyeRadii;
                binds[at+1]=Math.Clamp((q.X+1)*.5f,0,1);
                binds[at+3]=Math.Clamp((q.Y+1)*.5f,0,1);
                anchors[at+3]=1+phase;
            }
            if(sheet)
            {
                // A partially allocated sheet cannot be skinned to one support.
                // Retain its valid continuous body deformation instead.
                if(validSheet)
                {
                    chainBinds[at]=supportA+1;chainBinds[at+1]=parameters[i].X;chainBinds[at+2]=supportB+1;chainBinds[at+3]=parameters[i].Y;binds[at+2]=-1;
                    anchors[at]=sheetOffsets[i].X;anchors[at+1]=sheetOffsets[i].Y;anchors[at+2]=0;anchors[at+3]=0;
                }
            }
            else if(chain>=0)
            {
                double t=direct?Math.Clamp(mechanics[at+3],0,1):fixedT;
                if(!frameCache.TryGetValue(t,out var frame))
                {
                    frame=(Frames.point(rests[chain],t),Frames.frame(rests[chain],normals[chain],t).Transposed());
                    frameCache.Add(t,frame);
                }
                var offset=frame.Inverse*(vertices[i]-frame.Point);
                anchors[at]=offset.X;anchors[at+1]=offset.Y;anchors[at+2]=offset.Z;
                chainBinds[at]=chain+1;chainBinds[at+1]=(float)t;
                chainBinds[at+3]=RootBlendWeight((float)t,collarEnd);
            }
            else if(freeLength>.06f)
            {
                // This marker is distinct from sheet (-1) and ordinary body
                // (.4) bindings. Eye data uses .4, so no collision of layouts.
                binds[at+2]=.8f;binds[at+1]=freeLength;
                binds[at+3]=(float)(freeOwner*.61803398875-Math.Floor(freeOwner*.61803398875));
                anchors[at]=freeRoot.X;anchors[at+1]=freeRoot.Y;anchors[at+2]=freeRoot.Z;
                anchors[at+3]=freeFlexibility;
            }
        }
        mesh["binds"]=binds;mesh["chain_binds"]=chainBinds;mesh["anchors"]=anchors;
    }
    internal static float RootBlendWeight(float t,float end)
    {
        if(end<=.0001f)return 1;
        float u=Math.Clamp(t/end,0,1);return u*u*(3-2*u);
    }
    public int ancestor(int id,A features,D table)
    {
        int current=id;for(int steps=0;current>=0;steps++)
        {
            if(current>=features.Count||steps>=features.Count)throw new ArgumentException("Anatomical parent references must form a valid acyclic hierarchy.");
            if(table.TryGetValue(current,out var value))return value.AsInt32();current=features[current].AsGodotDictionary()["parent"].AsInt32();
        }
        return -1;
    }
    public Vector3[] resample(Vector3[] points,int count)
    {
        if(points.Length<2||count<1)throw new ArgumentException("Curve resampling needs at least two source points and one output point.");
        var distances=new float[points.Length];for(int i=1;i<points.Length;i++)distances[i]=(float)((double)distances[i-1]+points[i].DistanceTo(points[i-1]));
        var result=new Vector3[count];for(int i=0;i<count;i++){double desired=(double)i/Math.Max(count-1,1)*distances[^1];int segment=0;while(segment<points.Length-2&&distances[segment+1]<desired)segment++;double t=(desired-distances[segment])/Math.Max((double)distances[segment+1]-distances[segment],.0001);result[i]=points[segment].Lerp(points[segment+1],(float)t);}return result;
    }
    public double closest_parameter(Vector3 point,Vector3[] joints)
    {
        double best=double.PositiveInfinity,result=0;for(int i=0;i<joints.Length-1;i++){var line=joints[i+1]-joints[i];double t=Math.Clamp((double)(point-joints[i]).Dot(line)/Math.Max(line.LengthSquared(),.000001),0,1);double distance=point.DistanceSquaredTo(joints[i]+line*(float)t);if(distance<best){best=distance;result=(i+t)/(joints.Length-1);}}return result;
    }
}

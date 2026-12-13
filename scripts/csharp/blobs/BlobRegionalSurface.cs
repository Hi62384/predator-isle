using Godot;
using System;
using System.Collections.Generic;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

/// <summary>Rest-space vascular, pustule, porous and connective zones.
/// Compact influences are tied to actual anatomy; dominant regions are
/// mutually suppressed so the skin does not become a uniform mixture.</summary>
internal sealed class BlobRegionalSurface
{
    private readonly record struct Zone(Vector3 Center,Vector3 InverseRadius,Basis Inverse,Vector4 Weight,bool ConfinePores);
    private readonly List<Zone> zones=new();
    private readonly Vector3 phase;
    private readonly float size,veins,detail,boils,holes,folds;
    private readonly bool enriched;
    internal BlobRegionalSurface(D dna,A features)
    {
        size=Math.Max(.15f,dna["size"].AsSingle());phase=dna["surface_phase"].AsVector3();enriched=dna.TryGetValue("reference_growth",out var growth)&&growth.AsBool();
        var controls=dna["controls"].AsGodotDictionary();
        veins=Math.Clamp(controls["veins"].AsSingle(),0,1.6f);
        detail=Math.Clamp(controls["detail"].AsSingle(),0,1.5f);
        folds=Math.Clamp(controls["folds"].AsSingle(),0,1.5f);
        boils=Math.Clamp(controls["sacs"].AsSingle(),0,1);
        holes=Math.Clamp(Math.Max(controls["lattice"].AsSingle(),controls["cavities"].AsSingle()),0,1);
        foreach(var raw in features)
        {
            var f=raw.AsGodotDictionary();string kind=f["feature_type"].AsString();
            if(f.TryGetValue("omitted",out var omitted)&&omitted.AsBool())continue;
            Vector4 weight=kind switch
            {
                "inflated_sac" or "satellite_sac"=>new(1,.10f,0,0),
                "growth_nodule" or "boil_nodule" or "network_tissue_knot"=>new(.35f,1,0,.16f),
                "network_sac"=>new(1,.48f,0,.18f),
                "network_rootlet"=>new(.66f,0,0,.84f),
                "hanging_lobe"=>new(.12f,.48f,0,.42f),
                "vascular_island"=>new(1,0,0,.18f),
                "porous_mantle"=>new(.08f,0,1,.20f),
                "lattice_opening" or "recess" or "cavity_organ"=>new(.12f,0,1,.72f),
                "embedded_face"=>new(.18f,0,.05f,.65f),
                "limb_socket" or "muscle_shoulder" or "vine_socket" or "stalk_socket" or "tissue_graft" or "structural_muscle_band"=>new(.36f,0,0,1),
                "vascular_trunk" or "vascular_branch"=>new(1,0,0,.1f),
                "hanging_tissue" or "slime_cord" or "mucus_tether" or "tissue_bridge" or "network_fork" or "network_crown" or "network_web" or "network_drape" or "surface_veil"=>new(.30f,0,0,.95f),
                _=>Vector4.Zero
            };
            if(f.TryGetValue("vascular_island",out var vascular)&&vascular.AsBool())weight=new Vector4(1,weight.Y,weight.Z,Math.Max(weight.W,.18f));
            // A folded anatomical lobe needs connective material across its
            // folds, not only within a tiny tube's insertion collar. Explicit
            // smooth specimens have no fold strength and keep their skin.
            if(f.TryGetValue("fold_strength",out var foldStrength))
                weight=new Vector4(weight.X,weight.Y,weight.Z,Math.Max(weight.W,Math.Clamp(foldStrength.AsSingle()*folds*detail*.55f,0,.72f)));
            if(weight==Vector4.Zero)continue;
            var r=f["radii"].AsVector3();
            // At an actual opening preserve the broad rim field, while
            // thin decorative tendrils affect only their insertion.
            float factor=kind=="porous_mantle"?1.52f:kind is "lattice_opening" or "recess"?1.32f:kind=="boil_nodule"?2.15f:1.24f;
            r=r*factor+Vector3.One*size*(kind is "slime_cord" or "mucus_tether" or "tissue_bridge" or "network_fork" or "network_crown" or "network_web" or "network_drape" or "surface_veil"?.025f:.065f);
            var center=f["center"].AsVector3();
            if(f.TryGetValue("surface_attachment",out var seat))center=seat.AsGodotDictionary()["point"].AsVector3();
            var inverse=f.TryGetValue("inverse_basis",out var basis)?basis.AsBasis():Basis.Identity;
            zones.Add(new Zone(center,new Vector3(1/Math.Max(r.X,.025f),1/Math.Max(r.Y,.025f),1/Math.Max(r.Z,.025f)),inverse,weight,kind=="porous_mantle"));
        }
    }
    private static float S(float a,float b,float x){float t=Math.Clamp((x-a)/(b-a),0,1);return t*t*(3-2*t);}
    internal Vector4 Sample(Vector3 p)
    {
        var q=p/size+phase;
        // Restrained patchy background capillaries. Holes and pustules
        // are never painted uniformly on an otherwise smooth creature.
        float patches=MathF.Sin(q.X*2.7f+MathF.Sin(q.Z*1.8f))*MathF.Cos(q.Y*2.3f+q.Z);
        var result=new Vector4(S(.28f,.85f,patches)*.18f,0,0,0);
        if(enriched)
        {
            float islands=MathF.Sin(q.X*3.4f+MathF.Cos(q.Y*2.1f))*MathF.Cos(q.Z*3.1f+q.Y*.82f);
            float mottles=MathF.Cos(q.X*6.1f-q.Z*3.7f+MathF.Sin(q.Y*4.9f));
            result.X=Math.Max(result.X,S(-.15f,.72f,patches)*.78f);
            result.Y=S(.27f,.76f,islands*.72f+mottles*.28f)*.92f;
        }
        foreach(var zone in zones)
        {
            float t=((zone.Inverse*(p-zone.Center))*zone.InverseRadius).LengthSquared();
            if(t>=1.45f)continue;
            var w=zone.Weight*(1-S(.38f,1.45f,t));
            // Keep porous pigment near the actual mantle footprint. Its
            // vascular/connective border still uses the broader falloff;
            // several mantles must not paint every adjacent sac as sponge.
            if(zone.ConfinePores)w.Z=zone.Weight.Z*(1-S(.22f,.70f,t));
            result=new Vector4(Math.Max(result.X,w.X),Math.Max(result.Y,w.Y),Math.Max(result.Z,w.Z),Math.Max(result.W,w.W));
        }
        float porous=Math.Clamp(result.Z*holes*detail,0,1);
        float pustule=Math.Clamp(result.Y*boils*detail,0,1)*(1-porous*.94f);
        return new Vector4(Math.Clamp(result.X*veins,0,1),pustule,porous,Math.Clamp(result.W,0,1));
    }
    internal void Paint(D mesh,bool enabled)
    {
        var vertices=mesh["vertices"].AsVector3Array();var values=new float[vertices.Length*4];
        if(enabled)for(int i=0;i<vertices.Length;i++){var v=Sample(vertices[i]);int j=i*4;values[j]=v.X;values[j+1]=v.Y;values[j+2]=v.Z;values[j+3]=v.W;}
        mesh["regions"]=values;
    }
}

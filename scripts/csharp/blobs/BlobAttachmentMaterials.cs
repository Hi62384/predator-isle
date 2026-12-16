using Godot;
using System;
using System.Collections.Generic;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

public partial class BlobOrganismPipeline
{
    // Do not weld moving chains into the shell or move published seats.
    // Blend root and bridge-end normals, pigments, wetness and tissue
    // mixtures using the real support triangles after all meshes exist.
    private void FinishAttachmentMaterials(A appendages,BlobSurfaceAttachments shell)
    {
        var published=new Dictionary<int,D>();
        var indexes=new Dictionary<int,BlobSurfaceAttachments>();
        foreach(var value in appendages)
        {
            using var part=value.AsGodotDictionary();using var feature=part["feature"].AsGodotDictionary();
            published[feature["id"].AsInt32()]=part["mesh"].AsGodotDictionary();
        }
        BlobSurfaceAttachments? Index(int id,int self)
        {
            if(id==self||!published.TryGetValue(id,out var data))return null;
            if(indexes.TryGetValue(id,out var existing))return existing;
            var index=new BlobSurfaceAttachments();index.configure(data,Size);
            indexes.Add(id,index);return index;
        }
        try
        {
            foreach(var value in appendages)
            {
                if(Cancelled())return;
                using var part=value.AsGodotDictionary();using var feature=part["feature"].AsGodotDictionary();
                if(B(feature,"surface_organ"))continue;
                bool liquid=B(feature,"transparent_veil");
                using var mesh=part["mesh"].AsGodotDictionary();
                if(!mesh.ContainsKey("centerline"))continue;
                int id=feature["id"].AsInt32(),parent=feature["parent"].AsInt32();
                var vertices=mesh["vertices"].AsVector3Array();var normals=mesh["normals"].AsVector3Array();
                var color=mesh["colors"].AsColorArray();var uv=mesh["uvs"].AsVector2Array();
                var uv2=mesh["uvs2"].AsVector2Array();var mechanics=mesh["mechanics"].AsFloat32Array();
                float radius=Math.Max((float)Size*.003f,V(feature,"radii").X);
                int changed=0;
                void BlendEnd(string key,bool ending)
                {
                    if(!feature.TryGetValue(key,out var authored))return;
                    using var seat=authored.AsGodotDictionary();
                    var point=seat["point"].AsVector3();
                    float burial=seat.TryGetValue("burial",out var depth)?depth.AsSingle():radius*.84f;
                    float width=Math.Max((float)Size*.006f,burial/.85f);
                    int owner=seat.TryGetValue("owner",out var o)?o.AsInt32():-1;
                    int module=seat.TryGetValue("module",out var m)?m.AsInt32():-1;
                    // First resolve the authored seat itself. A combined
                    // projection can reference either the body or a module.
                    // Use the actual closest triangle, not a nominal feature.
                    BlobSurfaceAttachments support=shell;
                    float searchDistance=width*.6f+(float)Size*.003f;
                    using var baseSeat=shell.NearestWithin(point,searchDistance);
                    float distance=baseSeat.Count>0?baseSeat["distance"].AsSingle():float.PositiveInfinity;
                    foreach(int candidate in new[]{owner,module,parent})
                    {
                        var idx=Index(candidate,id);if(idx is null)continue;
                        using var projected=idx.NearestWithin(point,searchDistance);
                        if(projected.Count==0)continue;
                        float d=projected["distance"].AsSingle();
                        if(d<distance||d<=distance+(float)Size*.0001f&&(candidate==owner||candidate==module))
                        {distance=d;support=idx;}
                    }
                    if(distance>searchDistance)return;
                    for(int i=0;i<vertices.Length;i++)
                    {
                        float t=mechanics[i*4+3];if(ending)t=1-t;
                        if(t>.44f||vertices[i].DistanceSquaredTo(point)>width*width*9)continue;
                        // Per-vertex sampling across the visible collar
                        // preserves color and blended anatomy around its rim.
                        using var hit=support.NearestWithin(vertices[i],width*1.35f);
                        if(hit.Count==0)continue;
                        float d=hit["distance"].AsSingle();
                        float gain=(1-Smooth01(.04f,.43f,t))*(1-Smooth01(width*.12f,width*1.35f,d));
                        if(gain<.015f)continue;
                        var n=normals[i].Lerp(hit["normal"].AsVector3(),gain*.85f).Normalized();
                        if(n.IsFinite()&&n.LengthSquared()>.1f)normals[i]=n;
                        // Liquid keeps its optical thickness and category;
                        // only pigment/normal joins blend into the wet host.
                        if(!liquid)
                        {
                            var blend=BlobMaterialMix.Blend(uv[i],uv2[i],hit["material_uv"].AsVector2(),hit["material_uv2"].AsVector2(),gain);
                            uv[i]=blend.Primary;uv2[i]=blend.Secondary;
                        }
                        color[i]=color[i].Lerp(hit["color"].AsColor(),gain);
                        changed++;
                    }
                }
                BlendEnd("surface_attachment",false);BlendEnd("end_attachment",true);
                if(changed>0)
                {
                    mesh["normals"]=normals;mesh["colors"]=color;mesh["uvs"]=uv;mesh["uvs2"]=uv2;
                    feature["surface_finish_vertices"]=changed;
                }
            }
        }
        finally
        {
            foreach(var index in indexes.Values)index.Dispose();
            foreach(var data in published.Values)data.Dispose();
        }
    }
}

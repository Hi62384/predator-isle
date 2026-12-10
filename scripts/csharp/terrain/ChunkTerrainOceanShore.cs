using Godot;
using System;

namespace PredatorIsle.Terrain;

public partial class ChunkTerrain
{
    private OceanShorePlan? oceanShorePlan;
    private OceanShoreRenderer? oceanShoreRenderer;
    private ulong oceanShoreNextScan;
    private Vector2 oceanShoreLastFocus=Vector2.Inf;
    private bool BlockedOceanShore(Vector2 point)
    {
        var cell=new Vector2I(Mathf.FloorToInt(point.X/64f),Mathf.FloorToInt(point.Y/64f));
        return oceanPublishedCells.Contains(cell);
    }
    private float? PublishedOceanHeight(Vector2 point)
    {
        // Fine, already-published terrain only. A missing tile postpones
        // its visual effects instead of triggering procedural generation.
        double span=chunk_size;
        var key=new Vector3I((int)Math.Floor(point.X/span),(int)Math.Floor(point.Y/span),0);
        return committedRender.TryGetValue(key,out var data)&&OceanShorePlan.TryHeight(data,point,out float height)?height:null;
    }
    private void InvalidateOceanShoreEffects()
    {
        oceanShoreRenderer?.Hide();oceanShoreNextScan=0;oceanShoreLastFocus=Vector2.Inf;
    }
    private void UpdateOceanShoreEffects(Vector3 eye)
    {
        if(DisplayServer.GetName()=="headless"||!nested_rings||!ocean_shore_detail||!ocean_wave_geometry||
            !ocean_breaking_waves||authority_only||_teleport_pending||_water is not {Visible:true}||
            !eye.IsFinite()||eye.Y<water_level-.5||eye.Y>water_level+22||
            oceanBaseMaterial is null)
        {
            if(oceanShorePlan is not null)InvalidateOceanShoreEffects();
            return;
        }
        Vector2 focus=new(eye.X,eye.Z);
        ulong now=Time.GetTicksUsec();
        bool relocated=!oceanShoreLastFocus.IsFinite()||oceanShoreLastFocus.DistanceSquaredTo(focus)>12*12;
        if(relocated)InvalidateOceanShoreEffects();
        if(now<oceanShoreNextScan)return;
        // At most two scans a second. Every height comes from immutable
        // managed mesh buffers; no worker, raycast or native data readback.
        oceanShoreNextScan=now+500000;
        oceanShoreLastFocus=focus;
        oceanShorePlan??=new OceanShorePlan();
        oceanShorePlan.Rebuild(focus,(float)water_level,PublishedOceanHeight,BlockedOceanShore);
        if(oceanShorePlan.Count==0){oceanShoreRenderer?.Hide();return;}
        oceanShoreRenderer??=new OceanShoreRenderer(this,oceanBaseMaterial,ocean_spray);
        oceanShoreRenderer.Publish(oceanShorePlan.Origin,oceanShorePlan.Anchors,(float)water_level);
        oceanShoreRenderer.SetSprayVisible(ocean_spray);
    }
}

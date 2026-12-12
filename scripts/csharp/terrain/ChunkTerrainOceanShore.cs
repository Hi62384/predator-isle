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
        if(oceanPublishedCells.Count==0)return false;
        // Expand the point by the maximum local sheet/spray excursion.
        // Even a diagonal corner of an excluded 64m cell stays clear.
        int x0=Mathf.FloorToInt((point.X-6f)/64f),x1=Mathf.FloorToInt((point.X+6f)/64f);
        int z0=Mathf.FloorToInt((point.Y-6f)/64f),z1=Mathf.FloorToInt((point.Y+6f)/64f);
        for(int z=z0;z<=z1;z++)for(int x=x0;x<=x1;x++)
            if(oceanPublishedCells.Contains(new Vector2I(x,z)))return true;
        return false;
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
        // Hide immediately, but keep the admission deadline. A rapid
        // camera teleport or successive cave publications cannot bypass
        // the strict two-scans-per-second limit.
        oceanShoreRenderer?.Hide();oceanShoreLastFocus=Vector2.Inf;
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

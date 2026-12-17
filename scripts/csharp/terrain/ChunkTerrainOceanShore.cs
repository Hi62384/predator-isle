using Godot;
using System;

namespace PredatorIsle.Terrain;

public partial class ChunkTerrain
{
    private OceanShorePlan? oceanShorePlan;
    private OceanShoreRenderer? oceanShoreRenderer;
    private OceanShoreFilmRenderer? oceanShoreFilm;
    private OceanShoreField? oceanShoreField;
    private Image? oceanShoreImage;
    private ImageTexture? oceanShoreTexture;
    private ImageTexture? waveDepthTexture;
    private const int DepthSide=129;
    private readonly float[] waveDepths=new float[DepthSide*DepthSide];
    private void PublishWaveDepth(Vector3 eye)
    {
        if(ringLayout is null || _water?.MaterialOverride is not ShaderMaterial surface)return;
        // Cover the full clipmap plus a movement margin between scans.
        const float spacing=5f;
        var origin=(new Vector2(eye.X,eye.Z)/spacing).Floor()*spacing-Vector2.One*320;
        double size=ringLayout.BaseSize;
        for(int z=0;z<DepthSide;z++)
        for(int x=0;x<DepthSide;x++)
        {
            var p=origin+new Vector2(x,z)*spacing;
            var owner=CommittedSurface(new Vector2I((int)Math.Floor(p.X/size),(int)Math.Floor(p.Y/size)));
            waveDepths[z*DepthSide+x]=owner is not null && OceanShorePlan.TryHeight(owner,p,out float h,true)
                ?Math.Clamp((float)water_level-h,0,12):0;
        }
        // A missing or dry tile must not create a vertical wall in the
        // displaced surface. Limit recovery to one metre per grid step,
        // propagating shallower depths only, so dry samples remain dry.
        for(int i=0;i<waveDepths.Length;i++)
        {
            if(i%DepthSide!=0)waveDepths[i]=Math.Min(waveDepths[i],waveDepths[i-1]+1);
            if(i>=DepthSide)waveDepths[i]=Math.Min(waveDepths[i],waveDepths[i-DepthSide]+1);
        }
        for(int i=waveDepths.Length-1;i>=0;i--)
        {
            if(i%DepthSide!=DepthSide-1)waveDepths[i]=Math.Min(waveDepths[i],waveDepths[i+1]+1);
            if(i+DepthSide<waveDepths.Length)waveDepths[i]=Math.Min(waveDepths[i],waveDepths[i+DepthSide]+1);
        }
        var bytes=System.Runtime.InteropServices.MemoryMarshal.AsBytes(waveDepths.AsSpan()).ToArray();
        using var image=Image.CreateFromData(DepthSide,DepthSide,false,Image.Format.Rf,bytes);
        if(waveDepthTexture is null)waveDepthTexture=ImageTexture.CreateFromImage(image);
        else waveDepthTexture.Update(image);
        surface.SetShaderParameter("wave_depth",waveDepthTexture);
        surface.SetShaderParameter("depth_origin",origin);
    }
    private ulong oceanShoreFieldNextScan,oceanShoreFieldLastScan;
    private bool oceanShoreFieldBound,oceanShoreConstraintBound;
    internal double LastOceanShoreFieldMilliseconds{get;private set;}
    private double oceanPresentationTime,oceanShoreFieldPreviousTime;
    private void AdvanceOceanPresentationTime(double delta)
    {
        if(DisplayServer.GetName()=="headless"||authority_only||oceanBaseMaterial is null)return;
        oceanPresentationTime+=Math.Max(0,delta);
        RenderingServer.GlobalShaderParameterSet("predator_ocean_time",(float)oceanPresentationTime);
        // Retain complete FFT snapshots while the sea is too distant
        // for the opaque-ocean LOD to resolve them.
        var camera=GetViewport().GetCamera3D();
        bool resolvedSea=camera is null||Math.Abs(camera.GlobalPosition.Y-water_level)<11000;
        if(_water is {Visible:true}&&dynamicOceanSpectrum is not null&&resolvedSea)
        {
            double speed=Math.Clamp((double)P("wave_speed"),0,5);
            dynamicOceanSpectrum.Advance(delta*speed,oceanPresentationTime*speed);
        }
    }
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
    private void InvalidateOceanShoreEffects(bool includeFilm=true)
    {
        // Hide immediately, but keep the admission deadline. A rapid
        // camera teleport or successive cave publications cannot bypass
        // the strict two-scans-per-second limit.
        oceanShoreRenderer?.Hide();oceanShoreLastFocus=Vector2.Inf;
        if(includeFilm)
        {
            oceanShoreFilm?.Hide();
            if(oceanShoreField?.SetFilmActive(false)==true&&oceanShoreImage is not null&&oceanShoreTexture is not null)
            {
                oceanShoreImage.SetData(OceanShoreField.Side,OceanShoreField.Side,false,Image.Format.Rgbaf,oceanShoreField.Bytes);
                oceanShoreTexture.Update(oceanShoreImage);
            }
        }
    }
    private void InitializeOceanShoreField()
    {
        if(DisplayServer.GetName()=="headless"||authority_only||!nested_rings||
            !(ocean_shore_detail||ocean_wave_geometry)||oceanShoreTexture is not null)return;
        oceanShoreField=new OceanShoreField();oceanShoreField.SetEnabled(false);
        oceanShoreImage=Image.CreateFromData(OceanShoreField.Side,OceanShoreField.Side,false,
            Image.Format.Rgbaf,oceanShoreField.Bytes);
        oceanShoreTexture=ImageTexture.CreateFromImage(oceanShoreImage);
        // This happens before either LOD or per-chunk material duplication.
        // Admission/origin then move inside the shared texture, not uniforms
        // that would be stranded on a previously duplicated chunk material.
        _terrain_material.SetShaderParameter("ocean_shore_map",oceanShoreTexture);
        _terrain_material.SetShaderParameter("ocean_shore_enabled",true);
        _terrain_material.SetShaderParameter("ocean_shore_speed",(float)P("wave_speed"));
    }
    private void BindOceanShoreField(bool enabled)
    {
        void Bind(ShaderMaterial? material)
        {
            if(material is null)return;
            material.SetShaderParameter("ocean_shore_enabled",oceanShoreTexture is not null);
            if(oceanShoreTexture is null)return;
            material.SetShaderParameter("ocean_shore_map",oceanShoreTexture!);
            material.SetShaderParameter("ocean_shore_speed",(float)P("wave_speed"));
        }
        Bind(_water?.MaterialOverride as ShaderMaterial);Bind(oceanBaseMaterial);Bind(oceanRefractedMaterial);Bind(oceanFarMaterial);
        Bind(_terrain_material);
        foreach(var entry in _lod_materials)
        {
            var material=entry.Value.As<ShaderMaterial>();
            if(material!=_terrain_material)Bind(material);
        }
        oceanShoreFieldBound=enabled;
    }
    private void UpdateOceanShoreField(Vector3 eye)
    {
        if(!oceanShoreConstraintBound&&oceanBaseMaterial is not null)
        {
            foreach(var material in new[]{oceanBaseMaterial,oceanRefractedMaterial,oceanFarMaterial})
                material?.SetShaderParameter("ocean_shore_required",nested_rings&&ocean_wave_geometry);
            oceanShoreConstraintBound=true;
        }
        // The sea-to-land geometry constraint is independent of decorative
        // breakers and spray. Turning those off must not reintroduce islands.
        bool enabled=DisplayServer.GetName()!="headless"&&nested_rings&&(ocean_shore_detail||ocean_wave_geometry)&&
            !authority_only&&!_teleport_pending&&_water is {Visible:true}&&
            eye.IsFinite()&&eye.Y>water_level-2&&eye.Y<water_level+280&&oceanBaseMaterial is not null;
        if(!enabled)
        {
            oceanShoreFilm?.Hide();
            if(oceanShoreFieldBound)
            {
                oceanShoreField!.SetEnabled(false);
                oceanShoreImage!.SetData(OceanShoreField.Side,OceanShoreField.Side,false,
                    Image.Format.Rgbaf,oceanShoreField.Bytes);
                oceanShoreTexture!.Update(oceanShoreImage);
                BindOceanShoreField(false);
            }
            return;
        }
        ulong now=Time.GetTicksUsec();
        if(now<oceanShoreFieldNextScan)return;
        float elapsed=(float)Math.Max(0,oceanPresentationTime-oceanShoreFieldPreviousTime);
        oceanShoreFieldPreviousTime=oceanPresentationTime;
        oceanShoreFieldLastScan=now;oceanShoreFieldNextScan=now+500000;
        PublishWaveDepth(eye);
        oceanShoreField??=new OceanShoreField();
        float time=(float)oceanPresentationTime*Math.Clamp((float)P("wave_speed"),0,5);
        oceanShoreField.Rebuild(new Vector2(eye.X,eye.Z),(float)water_level,time,elapsed,
            PublishedOceanHeight,BlockedOceanShore);
        bool film=ocean_shore_detail&&ocean_wave_geometry&&eye.Y>=water_level-.5&&eye.Y<=water_level+22&&
            oceanShoreField.HasRunupNear(new Vector2(eye.X,eye.Z),38f);
        oceanShoreField.SetFilmActive(film);
        LastOceanShoreFieldMilliseconds=(Time.GetTicksUsec()-now)*.001;
        if(oceanShoreImage is null)
        {
            oceanShoreImage=Image.CreateFromData(OceanShoreField.Side,OceanShoreField.Side,false,
                Image.Format.Rgbaf,oceanShoreField.Bytes);
            oceanShoreTexture=ImageTexture.CreateFromImage(oceanShoreImage);
        }
        else
        {
            oceanShoreImage.SetData(OceanShoreField.Side,OceanShoreField.Side,false,
                Image.Format.Rgbaf,oceanShoreField.Bytes);
            oceanShoreTexture!.Update(oceanShoreImage);
        }
        BindOceanShoreField(true);
        if(film)
        {
            oceanShoreFilm??=new OceanShoreFilmRenderer(this);
            oceanShoreFilm.Publish(oceanShoreField.Origin+Vector2.One*(OceanShoreField.Span*.5f),(float)water_level,
                oceanShoreTexture!,(float)P("wave_speed"));
        }
        else oceanShoreFilm?.Hide();
    }
    private void UpdateOceanShoreEffects(Vector3 eye)
    {
        UpdateOceanShoreField(eye);
        // The FFT surface generates its own breaking crests.
        if(dynamicOceanSpectrum?.HasUpstream==true)return;
        if(DisplayServer.GetName()=="headless"||!nested_rings||!ocean_shore_detail||!ocean_wave_geometry||
            !ocean_breaking_waves||authority_only||_teleport_pending||_water is not {Visible:true}||
            !eye.IsFinite()||eye.Y<water_level-.5||eye.Y>water_level+22||
            oceanBaseMaterial is null)
        {
            if(oceanShorePlan is not null)InvalidateOceanShoreEffects(false);
            return;
        }
        Vector2 focus=new(eye.X,eye.Z);
        ulong now=Time.GetTicksUsec();
        bool relocated=!oceanShoreLastFocus.IsFinite()||oceanShoreLastFocus.DistanceSquaredTo(focus)>55*55;
        // Ordinary movement keeps the preceding valid lip/spray batch
        // until its replacement is available. Large relocations and cave
        // invalidations still discard the old geometry immediately.
        if(relocated)InvalidateOceanShoreEffects(false);
        if(now<oceanShoreNextScan)return;
        // At most two scans a second. Every height comes from immutable
        // managed mesh buffers; no worker, raycast or native data readback.
        oceanShoreNextScan=now+500000;
        oceanShoreLastFocus=focus;
        oceanShorePlan??=new OceanShorePlan();
        oceanShorePlan.Rebuild(focus,(float)water_level,PublishedOceanHeight,BlockedOceanShore);
        if(oceanShorePlan.Count==0){oceanShoreRenderer?.Hide();return;}
        oceanShoreRenderer??=new OceanShoreRenderer(this,oceanBaseMaterial,ocean_spray,dynamicOceanSpectrum);
        oceanShoreRenderer.Publish(oceanShorePlan.Origin,oceanShorePlan.Anchors,(float)water_level);
        oceanShoreRenderer.SetSprayVisible(ocean_spray);
    }
}

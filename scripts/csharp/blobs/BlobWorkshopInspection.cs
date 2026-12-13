using Godot;
using System;
using System.Linq;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

public partial class BlobWorkshop
{
    private Godot.Environment LabEnvironment=>GetParent().GetNode<WorldEnvironment>("Environment").Environment;
    private const int ReferenceLighting=6,ClayLighting=5;
    private Sky? neutralSky,referenceSky;
    private Material? gridFloor;
    private StandardMaterial3D? wetFloor;
    private DirectionalLight3D? studioRim;
    private bool lightingInitialized;
    private Color neutralBackground,neutralAmbientColor;
    private Variant neutralAmbientSource,neutralSkyContribution,neutralReflectionSource;
    private Label? surfaceSummary,performanceSummary;
    private double diagnosticElapsed;
    private CheckButton? transparentPreview;
    private static readonly (string Label,string Control,string Uniform,double Max)[] SurfacePreviews=
    {
        ("Live wetness","wetness","hydration_level",2),
        ("Live roughness","roughness","roughness_scale",2),
        ("Live microdetail","microdetail","microdetail",2),
        ("Live translucency","translucency","translucency",2)
    };
    private void SurfacePreviewControls(Control rows)
    {
        rows.AddChild(new Label{Text="Live surface comparison"});
        rows.AddChild(new Label{Text="Shader preview only; grow again to change geometry and fluid sources.",AutowrapMode=TextServer.AutowrapMode.WordSmart,CustomMinimumSize=new Vector2(195,0)});
        foreach(var field in SurfacePreviews)
        {
            var label=new Label();rows.AddChild(label);
            var slider=new HSlider{Name="Preview_"+field.Control,MinValue=0,MaxValue=field.Max,Step=.01,Value=Blueprint.CONTROL_DEFAULTS[field.Control].AsDouble()};
            void Refresh(double value){label.Text=$"{field.Label}: {value:F2}";}
            Refresh(slider.Value);
            slider.ValueChanged+=value=>{Refresh(value);if(HasCreature)foreach(var mat in creature!.materials)mat.SetShaderParameter(field.Uniform,(float)value);};
            // Reset without recursively affecting generator options. Setting
            // Value emits the same real UI signal and updates the live label.
            rows.AddChild(slider);runtimeWidgets[field.Label]=slider;
        }
        var reset=new Button{Name="ResetSurfacePreview",Text="Restore generated materials"};reset.Pressed+=ResetSurfacePreview;rows.AddChild(reset);
        surfaceSummary=new Label{AutowrapMode=TextServer.AutowrapMode.WordSmart,CustomMinimumSize=new Vector2(195,0)};rows.AddChild(surfaceSummary);
        rows.AddChild(new Label{Text="Runtime diagnostics"});
        transparentPreview=new CheckButton{Name="PreviewTransparentTissue",Text="Show transparent tissue",ButtonPressed=true};
        transparentPreview.Toggled+=_=>ApplyTransparentPreview();rows.AddChild(transparentPreview);
        performanceSummary=new Label{Name="BlobPerformanceSummary",AutowrapMode=TextServer.AutowrapMode.WordSmart,CustomMinimumSize=new Vector2(195,0)};rows.AddChild(performanceSummary);
    }
    private void ApplyTissueStage()
    {
        if(!HasCreature)return;
        var stages=creature!.anatomy["stages"].AsGodotArray();
        bool enabled=lighting_preset!=ClayLighting&&stages.Count>0&&stages[^1].AsGodotDictionary()["pass"].AsInt32()==7;
        foreach(var mat in creature.materials)mat.SetShaderParameter("tissue_enabled",enabled);
    }
    private void ResetSurfacePreview()
    {
        if(!HasCreature)return;
        var data=creature!.anatomy;
        var controls=data["dna"].AsGodotDictionary()["controls"].AsGodotDictionary();
        foreach(var field in SurfacePreviews)
        {
            float value=controls[field.Control].AsSingle();
            if(runtimeWidgets.TryGetValue(field.Label,out var widget)&&widget is HSlider slider)
            {
                slider.Value=Math.Clamp(value,0,(float)field.Max);
                // Restore the exact authored value even if the display step rounds it.
            }
            foreach(var mat in creature.materials)mat.SetShaderParameter(field.Uniform,value);
        }
        int fringes=0,collars=0;
        foreach(var raw in data["appendages"].AsGodotArray())
        {
            var feature=raw.AsGodotDictionary()["feature"].AsGodotDictionary();
            if(feature.TryGetValue("surface_liquid_fringe",out var flag)&&flag.AsBool())fringes++;
            if(feature.TryGetValue("surface_finish_vertices",out var count))collars+=count.AsInt32();
        }
        var stats=data["statistics"].AsGodotDictionary();
        if(surfaceSummary is not null)surfaceSummary.Text=$"Permanent mucus: {fringes} strands\nFine growths: {stats["organic_enrichment"].AsInt32()}\nTranslucent sacs: {stats["translucent_sacs"].AsInt32()}\nMaterial-matched collar vertices: {collars:N0}";
        ApplyTransparentPreview();ApplyTissueStage();RefreshPerformance(1);
    }
    private void ApplyTransparentPreview()
    {
        if(!HasCreature||transparentPreview is null)return;
        foreach(var instance in creature!.render_instances)
            if(instance.Name=="TranslucentBiologicalVeils")instance.Visible=transparentPreview.ButtonPressed;
    }
    private void RefreshPerformance(double delta)
    {
        diagnosticElapsed+=delta;
        if(diagnosticElapsed<.5||performanceSummary is null||!HasCreature)return;
        diagnosticElapsed=0;
        var actor=creature!;var stats=actor.anatomy["statistics"].AsGodotDictionary();
        performanceSummary.Text=$"FPS: {Engine.GetFramesPerSecond()}\nLast simulation step: {actor.last_simulation_usec/1000.0:F2} ms\nTransparent triangles: {stats["veil_triangles"].AsInt32():N0}\nTransparent surface area: {stats["veil_area"].AsDouble():F2} m² (overdraw proxy)\nActive emitters: {actor.biological_emitters}\nLive strand segments: {actor.SalivaFilamentSegments}\nSecretion beads: {actor.SecretionBeadCount}";
    }
    private void InspectSurfaceRoot()
    {
        if(!HasCreature||camera is not BlobLabCamera lab)return;
        var feature=creature!.anatomy["appendages"].AsGodotArray()
            .Select(raw=>raw.AsGodotDictionary()["feature"].AsGodotDictionary())
            .Where(f=>f.ContainsKey("surface_attachment")&&f.ContainsKey("surface_finish_vertices"))
            .OrderByDescending(f=>f["radii"].AsVector3().X).FirstOrDefault();
        if(feature is null){status.Text="No material-finished attachment in this specimen";return;}
        ((BaseButton)runtimeWidgets["Exact rest mesh"]).ButtonPressed=true;
        creature.rest_pose_enabled=true;creature.simulation_enabled=false;creature.UpdateUniforms();
        lab.focus_surface_root(creature,feature);
    }
    private void EnvironmentSlider(Control rows,string title,double min,double max,double value,Action<double> callback)
    {
        rows.AddChild(new Label{Text=title});var slider=new HSlider{MinValue=min,MaxValue=max,Step=(max-min)/100,Value=value};slider.ValueChanged+=v=>callback(v);rows.AddChild(slider);
    }
    private void InspectionControls(CanvasLayer ui)
    {
        var panel=new PanelContainer{Position=new Vector2(16,112)};ui.AddChild(panel);var scroll=new ScrollContainer{CustomMinimumSize=new Vector2(215,480)};panel.AddChild(scroll);var rows=new VBoxContainer{CustomMinimumSize=new Vector2(195,0)};scroll.AddChild(rows);
        var light=new OptionButton{Name="BlobLabLighting"};foreach(string title in new[]{"Neutral studio","Daylight","Overcast","Low sun","Dark / rim","Clay","Reference / wet studio"})light.AddItem(title);light.Selected=lighting_preset;light.ItemSelected+=i=>Lighting((int)i);rows.AddChild(light);
        rows.AddChild(new Label{Text="Exposure"});var exposure=new HSlider{MinValue=.25,MaxValue=2,Step=.05,Value=1,TooltipText="Exposure"};exposure.ValueChanged+=v=>LabEnvironment.TonemapExposure=(float)v;rows.AddChild(exposure);
        var background=new ColorPickerButton{Color=new Color(.13f,.145f,.15f),Text="Background",TooltipText="Background color"};background.Color=LabEnvironment.BackgroundColor;background.ColorChanged+=color=>LabEnvironment.BackgroundColor=color;rows.AddChild(background);
        SurfacePreviewControls(rows);
        var play=new Button{Text="Play / pause"};play.Pressed+=()=>{if(HasCreature)creature!.simulation_enabled=!creature.simulation_enabled;};rows.AddChild(play);
        var step=new Button{Text="Step 1/60 s"};step.Pressed+=()=>{if(!HasCreature)return;creature!.simulation_enabled=false;((BaseButton)runtimeWidgets["Exact rest mesh"]).ButtonPressed=false;double rate=creature.playback_rate;creature.playback_rate=1;try{creature.simulate(1.0/60);}finally{creature.playback_rate=rate;}};rows.AddChild(step);
        foreach(string name in new[]{"Playback rate","Travel speed"}){rows.AddChild(new Label{Text=name});var slider=new HSlider{MinValue=name=="Playback rate"?0:-1,MaxValue=2,Step=.05,Value=name=="Playback rate"?1:.65};slider.ValueChanged+=v=>{if(!HasCreature)return;if(name=="Playback rate")creature!.playback_rate=v;else creature!.speed=v;};rows.AddChild(slider);runtimeWidgets[name]=slider;}
        modeSelector=new OptionButton();foreach(string mode in Blueprint.MODES)modeSelector.AddItem(mode.Capitalize());modeSelector.ItemSelected+=i=>{if(HasCreature)creature!.set_locomotion(Blueprint.MODES[(int)i].AsString());};rows.AddChild(modeSelector);
        foreach(string name in new[]{"Idle tissue","Secondary chains","Contact gait","Biological effects","Biological audio","Feature colors","Material regions","Contact / cage debug","Exact rest mesh","Strain colors"})
        {
            var toggle=new CheckButton{Name="Inspect_"+name.Replace(" ","_").Replace("/",""),Text=name,ButtonPressed=name is "Idle tissue" or "Secondary chains" or "Contact gait" or "Biological effects" or "Biological audio"};toggle.Toggled+=on=>{if(!HasCreature)return;switch(name){case "Idle tissue":creature!.solver.idle_enabled=on;break;case "Secondary chains":creature!.solver.secondary_enabled=on;break;case "Contact gait":creature!.gait_enabled=on;break;case "Biological effects":creature!.effects_enabled=on;break;case "Biological audio":creature!.biological_audio_enabled=on;break;case "Feature colors":creature!.debug_features=on;break;case "Material regions":creature!.debug_regions=on;break;case "Contact / cage debug":creature!.debug_contacts=on;break;case "Strain colors":creature!.debug_strain=on;break;default:creature!.rest_pose_enabled=on;if(on)creature.simulation_enabled=false;break;}creature.UpdateUniforms();};rows.AddChild(toggle);runtimeWidgets[name]=toggle;
        }
        rows.AddChild(new Label{Text="Scrub replay (seconds)"});var timeline=new HSlider{MinValue=0,MaxValue=12,Step=.1};rows.AddChild(timeline);timeline.DragEnded+=_=>{if(HasCreature){((BaseButton)runtimeWidgets["Exact rest mesh"]).ButtonPressed=false;creature!.seek(timeline.Value);}};
        var follow=new CheckButton{Text="Follow creature",ButtonPressed=true};follow.Toggled+=on=>{if(camera is BlobLabCamera lab)lab.follow_enabled=on;};rows.AddChild(follow);
        EnvironmentSlider(rows,"Travel heading",-180,180,0,v=>{if(HasCreature)creature!.direction=Vector3.Forward.Rotated(Vector3.Up,(float)(v*Math.PI/180));});
        var feature=new SpinBox{MinValue=0,MaxValue=1000,Prefix="Feature "};rows.AddChild(feature);var focusButton=new Button{Text="Focus feature"};focusButton.Pressed+=()=>{if(HasCreature&&camera is BlobLabCamera lab)lab.focus_feature(creature!,Math.Clamp((int)feature.Value,0,creature!.anatomy["features"].AsGodotArray().Count-1));};rows.AddChild(focusButton);
        var metadata=new Label{AutowrapMode=TextServer.AutowrapMode.WordSmart,CustomMinimumSize=new Vector2(185,90)};rows.AddChild(metadata);feature.ValueChanged+=value=>{if(!HasCreature)return;var features=creature!.anatomy["features"].AsGodotArray();var f=features[Math.Clamp((int)value,0,features.Count-1)].AsGodotDictionary();string role=f.TryGetValue("animation_role",out var r)?r.AsString():f["locomotion_relevance"].AsString(),omission=f.TryGetValue("omission_reason",out var o)?o.AsString():f.TryGetValue("fused_path",out var fused)&&fused.AsBool()?"Integrated":"Surface/curve attached";metadata.Text=$"{f["feature_type"].AsString()}\nTissue: {f["tissue"].AsString()} · parent {f["parent"].AsInt32()}\n{role}\n{omission}";};
        var inspectRoot=new Button{Name="InspectSurfaceRoot",Text="Inspect blended attachment root"};inspectRoot.Pressed+=InspectSurfaceRoot;rows.AddChild(inspectRoot);
        var views=new OptionButton();foreach(string title in new[]{"Front","Back","Left","Right","Top","Bottom","Three-quarter"})views.AddItem(title);views.Selected=6;views.ItemSelected+=i=>{if(camera is BlobLabCamera lab)lab.quick_view((int)i);};rows.AddChild(views);
        var floorToggle=new CheckButton{Text="Show ground",ButtonPressed=true};floorToggle.Toggled+=on=>GetParent().GetNode<Node3D>("Floor").Visible=on;rows.AddChild(floorToggle);
        var key=GetParent().GetNode<DirectionalLight3D>("Key");var environment=LabEnvironment;
        EnvironmentSlider(rows,"Light intensity",0,4,1.5,v=>key.LightEnergy=(float)v);
        EnvironmentSlider(rows,"Light azimuth",-180,180,-35,v=>{var rotation=key.RotationDegrees;rotation.Y=(float)v;key.RotationDegrees=rotation;});
        EnvironmentSlider(rows,"Light elevation",-85,5,-45,v=>{var rotation=key.RotationDegrees;rotation.X=(float)v;key.RotationDegrees=rotation;});
        EnvironmentSlider(rows,"Warm / cool light",0,1,.5,v=>key.LightColor=new Color(1,.65f,.38f).Lerp(new Color(.65f,.8f,1),(float)v));
        EnvironmentSlider(rows,"Ambient light",0,2,.6,v=>environment.AmbientLightEnergy=(float)v);
        EnvironmentSlider(rows,"Sky reflections",0,2,.4,v=>{if(environment.Sky?.SkyMaterial is Material sky)sky.Set("energy_multiplier",(float)v);});
        EnvironmentSlider(rows,"Shadow softness",0,4,.5,v=>key.LightAngularDistance=(float)v);
        var groundColor=new ColorPickerButton{Color=new Color(.21f,.225f,.22f),TooltipText="Ground color"};groundColor.ColorChanged+=color=>{var floor=GetParent().GetNode<GeometryInstance3D>("Floor");if(floor.MaterialOverride is ShaderMaterial mat)mat.SetShaderParameter("base_color",color);else if(floor.MaterialOverride is StandardMaterial3D wet)wet.AlbedoColor=color;};rows.AddChild(groundColor);
        var tone=new OptionButton();foreach(string title in new[]{"Linear","Reinhard","Filmic","ACES"})tone.AddItem(title);tone.Selected=2;tone.ItemSelected+=i=>environment.TonemapMode=(Godot.Environment.ToneMapper)i;rows.AddChild(tone);
    }
    private void Lighting(int index)
    {
        if(index<0||index>ReferenceLighting)return;
        var environment=LabEnvironment;var key=GetParent().GetNode<DirectionalLight3D>("Key");var fill=GetParent().GetNode<DirectionalLight3D>("Fill");
        var floor=GetParent().GetNode<MeshInstance3D>("Floor");
        if(!lightingInitialized)
        {
            neutralBackground=environment.BackgroundColor;neutralAmbientColor=environment.AmbientLightColor;
            neutralAmbientSource=environment.Get("ambient_light_source");neutralSkyContribution=environment.Get("ambient_light_sky_contribution");
            neutralReflectionSource=environment.Get("reflected_light_source");
            gridFloor=floor.MaterialOverride;neutralSky=environment.Sky;
            if(neutralSky is null)
            {
                neutralSky=new Sky{SkyMaterial=new ProceduralSkyMaterial{SkyTopColor=new Color(.23f,.31f,.42f),SkyHorizonColor=new Color(.65f,.7f,.72f),EnergyMultiplier=.4f}};
                neutralReflectionSource=(int)Godot.Environment.ReflectionSource.Sky;
            }
            lightingInitialized=true;
        }
        lighting_preset=index;
        key.LightAngularDistance=.5f;key.LightColor=index==3?new Color(1,.63f,.35f):new Color(1,.96f,.93f);
        key.RotationDegrees=new Vector3(index==3?-12:-45,-35,0);fill.LightColor=index==4?new Color(.5f,.65f,1):new Color(.85f,.89f,1);
        if(index==ReferenceLighting)
        {
            if(DisplayServer.GetName()!="headless")referenceSky??=BlobReferenceStudio.CreateSky();
            wetFloor??=BlobReferenceStudio.CreateFloor();
            if(!IsInstanceValid(studioRim)){studioRim=BlobReferenceStudio.CreateRim();AddChild(studioRim);}
            studioRim!.Visible=true;floor.MaterialOverride=wetFloor;
            BlobReferenceStudio.Apply(environment,referenceSky,key,fill);
        }
        else
        {
            if(IsInstanceValid(studioRim))studioRim!.Visible=false;
            environment.Sky=neutralSky;environment.Set("reflected_light_source",neutralReflectionSource);
            environment.BackgroundColor=neutralBackground;environment.AmbientLightColor=neutralAmbientColor;
            environment.Set("ambient_light_source",neutralAmbientSource);environment.Set("ambient_light_sky_contribution",neutralSkyContribution);
            floor.MaterialOverride=gridFloor;
            key.LightEnergy=new[]{1.5f,1.9f,.65f,2,.7f,1.2f}[index];
            fill.LightEnergy=new[]{1.1f,.35f,.5f,.25f,.9f,.6f}[index];
            environment.AmbientLightEnergy=new[]{.85f,.55f,.9f,.3f,.12f,.65f}[index];
        }
        ApplyTissueStage();
    }
}

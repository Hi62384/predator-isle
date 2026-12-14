using Godot;
using System;
using System.Text.Json;

namespace PredatorIsle.Animals;

/// <summary>Standalone, isolated studio for authored animal models and reproducible variants.</summary>
public partial class ProceduralAnimalLab : Node3D
{
    private sealed record SavedRecipe(string Model,AnimalRecipe Recipe,int Motion,float MotionRate=1,float MotionIntensity=1);
    private const string SavePath="user://procedural_animal_lab_recipe.json";
    private Node3D stage=null!;
    private Camera3D camera=null!;
    private PlaneMesh floor=null!;
    private OptionButton speciesField=null!,pattern=null!,motion=null!;
    private SpinBox seed=null!,size=null!,condition=null!,limbs=null!,horns=null!,tone=null!,health=null!,speed=null!,stamina=null!,motionRate=null!,motionIntensity=null!;
    private Label stats=null!,status=null!,notice=null!;
    private AnimalPreview? preview;
    private AnimalSpecies species=AnimalCatalog.All[0];
    private AnimalRecipe appliedRecipe;
    private string loadMessage="";
    private float yaw=.8f,pitch=.24f,zoom=1;
    private Vector3 target=Vector3.Zero;
    private float fit=4;
    private bool initializing;
    public AnimalPreview? ActivePreview=>preview;
    public AnimalRecipe CurrentRecipe=>appliedRecipe;

    public override void _Ready()
    {
        BuildUi();
        SelectSpecies(0);
    }

    private static Label LabelFor(string value,int font=14)
    {
        var label=new Label{Text=value,AutowrapMode=TextServer.AutowrapMode.WordSmart};
        label.AddThemeFontSizeOverride("font_size",font);
        return label;
    }
    private static void Heading(VBoxContainer parent,string text)
    {
        var label=LabelFor(text,17);
        label.AddThemeColorOverride("font_color",new Color(.73f,.83f,.91f));
        parent.AddChild(label);
    }
    private static Button ActionButton(Container parent,string title,Action action)
    {
        var button=new Button{Text=title,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};
        button.Pressed+=action;parent.AddChild(button);return button;
    }
    private static HBoxContainer Row(VBoxContainer parent)
    {
        var row=new HBoxContainer();row.AddThemeConstantOverride("separation",7);
        parent.AddChild(row);return row;
    }
    private static SpinBox Numeric(VBoxContainer parent,string title,double min,double max,double step,double value)
    {
        var row=Row(parent);
        row.AddChild(new Label{Text=title,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill});
        var field=new SpinBox{MinValue=min,MaxValue=max,Step=step,Value=value,CustomMinimumSize=new Vector2(126,0)};
        row.AddChild(field);return field;
    }

    private void BuildUi()
    {
        var canvas=new CanvasLayer();AddChild(canvas);
        var ui=new Control();canvas.AddChild(ui);ui.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var background=new ColorRect{Color=new Color(.065f,.078f,.09f),MouseFilter=Control.MouseFilterEnum.Ignore};
        ui.AddChild(background);background.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var margin=new MarginContainer();
        ui.AddChild(margin);margin.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        foreach(string side in new[]{"left","top","right","bottom"})margin.AddThemeConstantOverride("margin_"+side,12);
        var layout=new HBoxContainer();layout.AddThemeConstantOverride("separation",12);margin.AddChild(layout);
        var left=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill,SizeFlagsVertical=Control.SizeFlags.ExpandFill};
        layout.AddChild(left);
        left.AddChild(LabelFor("PROCEDURAL ANIMAL LAB",25));
        left.AddChild(LabelFor("Imported anatomy  •  seeded individuals  •  natural coat variation"));
        var view=new SubViewportContainer{Stretch=true,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill,
            SizeFlagsVertical=Control.SizeFlags.ExpandFill,CustomMinimumSize=new Vector2(260,240)};
        left.AddChild(view);
        var viewport=new SubViewport{Size=new Vector2I(800,600),OwnWorld3D=true,
            RenderTargetUpdateMode=SubViewport.UpdateMode.Always};
        view.AddChild(viewport);
        view.GuiInput+=OrbitInput;
        left.AddChild(LabelFor("Drag left mouse to orbit • scroll to zoom • Fit view restores framing",13));
        status=LabelFor("",13);left.AddChild(status);
        BuildStage(viewport);

        var panel=new PanelContainer{CustomMinimumSize=new Vector2(365,0)};
        layout.AddChild(panel);
        var rightMargin=new MarginContainer();panel.AddChild(rightMargin);
        foreach(string side in new[]{"left","top","right","bottom"})rightMargin.AddThemeConstantOverride("margin_"+side,12);
        var scroll=new ScrollContainer{HorizontalScrollMode=ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical=Control.SizeFlags.ExpandFill,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};
        rightMargin.AddChild(scroll);
        var fields=new VBoxContainer{SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};
        fields.AddThemeConstantOverride("separation",8);scroll.AddChild(fields);
        Heading(fields,"Source animal");
        speciesField=new OptionButton{FitToLongestItem=false,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};
        foreach(var item in AnimalCatalog.All)speciesField.AddItem(item.Name);
        fields.AddChild(speciesField);
        speciesField.ItemSelected+=index=>SelectSpecies((int)index);
        seed=Numeric(fields,"Seed",int.MinValue,int.MaxValue,1,0);
        var seeds=Row(fields);
        ActionButton(seeds,"Generate seed",()=>SetRecipe(AnimalRecipe.Randomized(species,(int)seed.Value),true));
        ActionButton(seeds,"Randomize",()=>SetRecipe(AnimalRecipe.Randomized(species,Random.Shared.Next()),true));
        Heading(fields,"Anatomy");
        fields.AddChild(LabelFor("Scale is the model's reference longest dimension. Shape edits are bounded and regional.",12));
        size=Numeric(fields,"Base size (m)",.01,20,.01,1);
        condition=Numeric(fields,"Body condition",.8,1.25,.01,1);
        limbs=Numeric(fields,"Limb proportions",.85,1.15,.01,1);
        horns=Numeric(fields,"Horn / tusk size",.7,1.3,.01,1);
        Heading(fields,"Coat / skin");
        pattern=new OptionButton{FitToLongestItem=false,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};
        fields.AddChild(pattern);
        tone=Numeric(fields,"Natural tone",-1,1,.05,0);
        fields.AddChild(LabelFor("−1: darker natural shade • 0: authored color • +1: subtle species-specific tint",12));
        Heading(fields,"Gameplay stats");
        health=Numeric(fields,"Health multiplier",.5,2,.05,1);
        speed=Numeric(fields,"Speed multiplier",.5,2,.05,1);
        stamina=Numeric(fields,"Stamina multiplier",.5,2,.05,1);
        stats=LabelFor("",14);fields.AddChild(stats);
        var apply=Row(fields);
        ActionButton(apply,"Apply variation",()=>Apply(ReadRecipe()));
        ActionButton(apply,"Reset",()=>SetRecipe(AnimalRecipe.Default(species),true));
        Heading(fields,"Animation preview");
        motion=new OptionButton{FitToLongestItem=false,SizeFlagsHorizontal=Control.SizeFlags.ExpandFill};
        fields.AddChild(motion);
        motion.ItemSelected+=index=>SetMotion((int)index);
        motionRate=Numeric(fields,"Cycle speed",.25,3,.05,1);
        motionIntensity=Numeric(fields,"Motion intensity",0,1.5,.05,1);
        motionRate.ValueChanged+=_=>ApplyMotionParameters();
        motionIntensity.ValueChanged+=_=>ApplyMotionParameters();
        ActionButton(fields,"Bake loop animation",SaveMotion);
        ActionButton(fields,"Fit view",FitView);
        Heading(fields,"Recipe");
        var save=Row(fields);ActionButton(save,"Save recipe",SaveRecipe);ActionButton(save,"Load recipe",LoadRecipe);
        notice=LabelFor("Edits are applied only when requested; originals stay unchanged.",12);
        fields.AddChild(notice);
    }

    private void BuildStage(SubViewport viewport)
    {
        stage=new Node3D{Name="AnimalPreviewStage"};viewport.AddChild(stage);
        var environment=new WorldEnvironment{Environment=new Godot.Environment{
            BackgroundMode=Godot.Environment.BGMode.Color,BackgroundColor=new Color(.105f,.135f,.16f),
            AmbientLightSource=Godot.Environment.AmbientSource.Color,AmbientLightColor=new Color(.76f,.83f,.91f),
            AmbientLightEnergy=.55f}};
        stage.AddChild(environment);
        stage.AddChild(new DirectionalLight3D{RotationDegrees=new Vector3(-46,-35,0),
            LightEnergy=1.35f,LightColor=new Color(1,.93f,.84f),ShadowEnabled=true});
        stage.AddChild(new DirectionalLight3D{RotationDegrees=new Vector3(-24,140,0),
            LightEnergy=.65f,LightColor=new Color(.72f,.85f,1)});
        stage.AddChild(new DirectionalLight3D{RotationDegrees=new Vector3(-64,70,0),
            LightEnergy=.35f,LightColor=new Color(1,.97f,.9f)});
        floor=new PlaneMesh{Size=new Vector2(12,12),Material=new StandardMaterial3D{
            AlbedoColor=new Color(.19f,.23f,.25f),Roughness=.92f}};
        stage.AddChild(new MeshInstance3D{Name="StageFloor",Mesh=floor,Position=new Vector3(0,-.003f,0)});
        camera=new Camera3D{Name="AnimalCamera",Fov=39,Near=.002f,Far=200,Current=true};
        stage.AddChild(camera);UpdateCamera();
    }

    public void SelectSpecies(int index)
    {
        if(index<0||index>=AnimalCatalog.All.Length)return;
        initializing=true;
        species=AnimalCatalog.All[index];speciesField.Select(index);
        if(preview!=null){stage.RemoveChild(preview);preview.QueueFree();preview=null;}
        var candidate=new AnimalPreview{Name="Animal"};
        stage.AddChild(candidate);
        loadMessage="";
        try
        {
            if(candidate.Load(species,out loadMessage))preview=candidate;
        }
        catch(Exception ex){loadMessage="Import failed: "+ex.Message;}
        if(preview==null){stage.RemoveChild(candidate);candidate.QueueFree();}
        size.MinValue=species.ReferenceSize*.5f;size.MaxValue=species.ReferenceSize*1.8f;
        size.Step=species.ReferenceSize<.5f?.001:.01;
        bool compact=species.Body is AnimalBody.Turtle or AnimalBody.Arthropod;
        condition.MinValue=compact?.9:.8;condition.MaxValue=compact?1.12:1.25;
        horns.Editable=species.Horns;
        limbs.Editable=species.Body!=AnimalBody.Serpent;
        pattern.Clear();foreach(var p in species.Patterns)pattern.AddItem(p.Name);
        motion.Clear();foreach(var m in Enum.GetValues<AnimalMotion>())motion.AddItem(m.ToString());
        foreach(var m in Enum.GetValues<AnimalMotion>())
            if(m!=AnimalMotion.Rest&&preview?.SupportsMotion(m)!=true)motion.SetItemDisabled((int)m,true);
        ApplyMotionParameters();
        if(preview!=null)for(int i=0;i<preview.ClipCount;i++)motion.AddItem("Imported: "+preview.ClipLabel(i));
        motion.Select(0);
        SetRecipe(AnimalRecipe.Default(species),true);
        initializing=false;
        FitView();
    }

    private AnimalRecipe ReadRecipe()=>new AnimalRecipe((int)seed.Value,(float)size.Value,(float)condition.Value,
        (float)limbs.Value,(float)horns.Value,pattern.Selected,(float)tone.Value,(float)health.Value,
        (float)speed.Value,(float)stamina.Value).Constrained(species);
    public void SetRecipe(AnimalRecipe recipe,bool apply)
    {
        var r=recipe.Constrained(species);
        seed.SetValueNoSignal(r.Seed);size.SetValueNoSignal(r.Size);
        condition.SetValueNoSignal(r.Condition);limbs.SetValueNoSignal(r.Limbs);horns.SetValueNoSignal(r.Horns);
        pattern.Select(r.Pattern);tone.SetValueNoSignal(r.Tone);
        health.SetValueNoSignal(r.HealthMultiplier);speed.SetValueNoSignal(r.SpeedMultiplier);
        stamina.SetValueNoSignal(r.StaminaMultiplier);
        if(apply)Apply(r);
    }
    private void Apply(AnimalRecipe recipe)
    {
        var next=recipe.Constrained(species);
        var oldSize=appliedRecipe.Size;
        try
        {
            preview?.Apply(next);
            appliedRecipe=next;
            var s=next.Stats(species);
            stats.Text=$"Mass: {s.MassKg:N2} kg\nHealth: {s.Health:N0}   •   Strength: {s.RelativeStrength:F2}×\nSpeed: {s.SpeedMps:F2} m/s   •   Stamina: {s.Stamina:N0}";
            float dimension=Math.Max(next.Size,.05f);
            floor.Size=new Vector2(dimension*5,dimension*5);
            if(preview!=null)target=preview.PreviewBounds.GetCenter();
            if(initializing||Math.Abs(oldSize-next.Size)>.0001f)FitView();else UpdateCamera();
            notice.Text=$"Applied seed {next.Seed}. Save to reproduce this individual.";
            UpdateStatus();
        }
        catch(Exception error)
        {notice.Text="Variation could not be applied: "+error.Message;GD.PushWarning(notice.Text);}
    }
    private void UpdateStatus()
    {
        if(preview==null){status.Text=loadMessage.Length>0?loadMessage:"No imported preview available.";return;}
        var p=preview;
        string line=$"{p.MeshCount} visible meshes • {p.ModifiedMeshes} reshaped • {p.TintedSurfaces} coat surfaces • {p.PatternSurfaces} pattern surfaces\n"+
            $"Rig: {p.LimbBones} limb roots, {p.HornBones} horn roots, {p.AnimationBones} animation bones • {p.ClipCount} imported clips";
        if(p.Warning.Length>0)line+="\n"+p.Warning;
        if(motion.Selected>0&&motion.Selected<5&&p.AnimationBones==0)line+="\nNo recognized rig for procedural motion; source mesh is preserved.";
        if(motion.Selected>=5)line+="\nImported clip preview uses the original animation tracks; rig-scale controls may be overridden by those tracks.";
        status.Text=line;
    }
    private void SetMotion(int index)
    {
        if(preview!=null)
        {
            if(index>=0&&index<5)preview.SetMotion((AnimalMotion)index);
            else if(index>=5)preview.PlayClip(index-5);
        }
        UpdateStatus();
    }

    private void ApplyMotionParameters()=>preview?.SetMotionParameters((float)motionRate.Value,(float)motionIntensity.Value);

    private void SaveMotion()
    {
        try
        {
            var animation=preview?.BakeMotion();
            if(animation==null){notice.Text="Select a supported procedural motion before baking.";return;}
            string path=$"user://animal_{species.Model}_{motion.GetItemText(motion.Selected)}.tres";
            var error=ResourceSaver.Save(animation,path);
            notice.Text=error==Error.Ok?"Saved loop: "+ProjectSettings.GlobalizePath(path):"Animation save failed: "+error;
        }
        catch(Exception error){notice.Text="Animation save failed: "+error.Message;}
    }

    private void FitView()
    {
        var bounds=preview?.PreviewBounds??new Aabb(new Vector3(-.5f,0,-.5f),Vector3.One);
        target=bounds.GetCenter();
        float radius=Math.Max(bounds.Size.Length()*.5f,.035f);
        fit=radius/MathF.Tan(Mathf.DegToRad(camera.Fov*.5f))*1.18f;
        zoom=1;UpdateCamera();
    }
    private void UpdateCamera()
    {
        float distance=Math.Max(.02f,fit*zoom);
        var offset=new Vector3(MathF.Sin(yaw)*MathF.Cos(pitch),MathF.Sin(pitch),MathF.Cos(yaw)*MathF.Cos(pitch));
        camera.Position=target+offset*distance;
        camera.Near=Math.Max(.0005f,distance*.001f);camera.Far=Math.Max(20,distance*50);
        camera.LookAt(target,Vector3.Up);
    }
    private void OrbitInput(InputEvent e)
    {
        if(e is InputEventMouseMotion drag&&(drag.ButtonMask&MouseButtonMask.Left)!=(MouseButtonMask)0)
        {
            yaw-=drag.Relative.X*.008f;pitch=Math.Clamp(pitch+drag.Relative.Y*.008f,-.30f,1.30f);UpdateCamera();
        }
        else if(e is InputEventMouseButton wheel&&wheel.Pressed)
        {
            if(wheel.ButtonIndex==MouseButton.WheelUp)zoom=Math.Max(.25f,zoom*.88f);
            else if(wheel.ButtonIndex==MouseButton.WheelDown)zoom=Math.Min(4,zoom/ .88f);
            else return;
            UpdateCamera();
        }
    }
    private void SaveRecipe()
    {
        try
        {
            using var f=FileAccess.Open(SavePath,FileAccess.ModeFlags.Write);
            if(f==null){notice.Text="Could not open recipe for writing.";return;}
            f.StoreString(JsonSerializer.Serialize(new SavedRecipe(species.Model,appliedRecipe,(motion.Selected>=0&&motion.Selected<5?motion.Selected:0),
                (float)motionRate.Value,(float)motionIntensity.Value),
                new JsonSerializerOptions{WriteIndented=true}));
            notice.Text="Saved applied recipe: "+SavePath;
        }
        catch(Exception ex){notice.Text="Save failed: "+ex.Message;}
    }
    private void LoadRecipe()
    {
        try
        {
            using var f=FileAccess.Open(SavePath,FileAccess.ModeFlags.Read);
            if(f==null){notice.Text="No saved animal recipe yet.";return;}
            var saved=JsonSerializer.Deserialize<SavedRecipe>(f.GetAsText());
            if(saved==null){notice.Text="Invalid recipe.";return;}
            int index=Array.FindIndex(AnimalCatalog.All,s=>s.Model==saved.Model);
            if(index<0){notice.Text="Saved animal is not in the current catalog.";return;}
            if(species.Model!=saved.Model)SelectSpecies(index);
            SetRecipe(saved.Recipe,true);
            int choice=Math.Clamp(saved.Motion,0,4);
            if(motion.IsItemDisabled(choice))choice=0;
            motionRate.SetValueNoSignal(saved.MotionRate>0?saved.MotionRate:1);
            motionIntensity.SetValueNoSignal(saved.MotionIntensity);
            ApplyMotionParameters();
            motion.Select(choice);SetMotion(choice);
            notice.Text="Loaded recipe: "+SavePath;
        }
        catch(Exception ex){notice.Text="Load failed: "+ex.Message;}
    }
}

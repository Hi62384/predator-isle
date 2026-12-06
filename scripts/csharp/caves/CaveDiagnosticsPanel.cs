using Godot;
using System;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>Explicit in-game recording, report export and sparse network inspection.</summary>
internal partial class CaveDiagnosticsPanel:CanvasLayer
{
    internal CaveStreamer Stream=null!;
    private PanelContainer panel=null!;
    private Label status=null!;
    private Label feedback=null!;
    private CheckButton recording=null!,network=null!;
    private MeshInstance3D? graph;
    private double elapsed;
    public override void _Ready()
    {
        Layer=30;Name="CaveDiagnostics";
        panel=new PanelContainer{Visible=false,Position=new Vector2(18,48),CustomMinimumSize=new Vector2(550,0)};
        var margin=new MarginContainer();foreach(string side in new[]{"left","right","top","bottom"})margin.AddThemeConstantOverride("margin_"+side,12);
        var body=new VBoxContainer();body.AddThemeConstantOverride("separation",8);
        body.AddChild(new Label{Text="Cave diagnostics   ·   Ctrl+Shift+D"});
        status=new Label();body.AddChild(status);
        recording=new CheckButton{Text="Record cave timings",ButtonPressed=Stream.DiagnosticsEnabled};
        recording.Toggled+=enabled=>Stream.DiagnosticsEnabled=enabled;body.AddChild(recording);
        network=new CheckButton{Text="Show routes and resident cells"};network.Toggled+=ShowGraph;body.AddChild(network);
        var buttons=new HBoxContainer();
        var copy=new Button{Text="Copy report"};copy.Pressed+=()=>Export(true);buttons.AddChild(copy);
        var save=new Button{Text="Export report"};save.Pressed+=()=>Export(false);buttons.AddChild(save);
        var close=new Button{Text="Close"};close.Pressed+=()=>{panel.Hide();SetProcess(network.ButtonPressed);};buttons.AddChild(close);body.AddChild(buttons);
        feedback=new Label{Text="Ctrl+Shift+C copies a report during play.",AutowrapMode=TextServer.AutowrapMode.WordSmart};body.AddChild(feedback);
        margin.AddChild(body);panel.AddChild(margin);AddChild(panel);
        SetProcess(false);
    }
    public override void _Input(InputEvent input)
    {
        if(input is not InputEventKey{Pressed:true,Echo:false,CtrlPressed:true,ShiftPressed:true} key)return;
        if(key.PhysicalKeycode==Key.D)
        {
            panel.Visible=!panel.Visible;SetProcess(panel.Visible||network.ButtonPressed);UpdateStatus();GetViewport().SetInputAsHandled();
        }
        else if(key.PhysicalKeycode==Key.C){Export(true);GetViewport().SetInputAsHandled();}
    }
    public override void _Process(double delta)
    {
        elapsed+=delta;if(elapsed<.5)return;elapsed=0;if(panel.Visible)UpdateStatus();if(network.ButtonPressed)ShowGraph(true);
    }
    private void UpdateStatus()
    {
        status.Text=Stream.debug_text()+"\n"+Stream.GenerationBackendSummary;
        recording.SetPressedNoSignal(Stream.DiagnosticsEnabled);
    }
    private void Export(bool copy)
    {
        string report=Json.Stringify(Stream.debug_graph(),"  ");
        if(copy&&DisplayServer.GetName()!="headless")DisplayServer.ClipboardSet(report);
        string path="user://cave_diagnostics_"+DateTime.UtcNow.ToString("yyyyMMdd_HHmmss")+".json";
        using var file=Godot.FileAccess.Open(path,Godot.FileAccess.ModeFlags.Write);
        if(file is null){feedback.Text="Could not write report: "+Godot.FileAccess.GetOpenError();return;}
        file.StoreString(report);
        feedback.Text=(copy?"Copied and saved: ":"Saved: ")+ProjectSettings.GlobalizePath(path);
        GD.Print(feedback.Text);
    }
    private void ShowGraph(bool visible)
    {
        if(graph is not null){graph.QueueFree();graph=null;}
        SetProcess(panel.Visible||visible);
        if(!visible)return;
        var lines=new ImmediateMesh();
        var material=new StandardMaterial3D{ShadingMode=BaseMaterial3D.ShadingModeEnum.Unshaded,VertexColorUseAsAlbedo=true,
            NoDepthTest=true,Transparency=BaseMaterial3D.TransparencyEnum.Alpha};
        lines.SurfaceBegin(Mesh.PrimitiveType.Lines,material);int count=0;
        void Segment(Vector3 a,Vector3 b,Color color){if(count>=24000)return;lines.SurfaceSetColor(color);lines.SurfaceAddVertex(a);lines.SurfaceAddVertex(b);count+=2;}
        if(Stream._bundle.TryGetValue("regions",out var regions))
            foreach(var raw in regions.AsGodotArray())
            {
                var region=raw.AsGodotDictionary();if(!region.TryGetValue("edges",out var edges))continue;
                foreach(var value in edges.AsGodotArray())
                {
                    var edge=value.AsGodotDictionary();var points=edge["points"].AsVector3Array();
                    bool entrance=edge.TryGetValue("entrance",out var mouth)&&mouth.AsBool();
                    var color=entrance?new Color(1,.75f,.15f):new Color(.2f,1,.65f);
                    for(int i=1;i<points.Length;i++)Segment(points[i-1]+Vector3.Up,points[i]+Vector3.Up,color);
                }
            }
        foreach(var key in Stream._wanted.Keys)
        {
            var cell=key.AsVector3I();var low=(Vector3)cell*64;bool resident=Stream._cells.ContainsKey(cell);
            var color=resident?new Color(.25f,.6f,1,.65f):new Color(1,.3f,.2f,.8f);
            foreach(int axis in new[]{0,1,2})for(int a=0;a<2;a++)for(int b=0;b<2;b++)
            {
                var first=low;first[(axis+1)%3]+=a*64;first[(axis+2)%3]+=b*64;var second=first;second[axis]+=64;Segment(first,second,color);
            }
        }
        if(count==0){lines.Dispose();network.SetPressedNoSignal(false);return;}
        lines.SurfaceEnd();graph=new MeshInstance3D{Name="CaveDebugNetwork",Mesh=lines,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};Stream.AddChild(graph);
    }
    public override void _ExitTree(){if(graph is not null&&GodotObject.IsInstanceValid(graph))graph.QueueFree();graph=null;}
}

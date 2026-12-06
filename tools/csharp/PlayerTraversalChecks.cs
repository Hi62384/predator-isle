using Godot;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using PredatorIsle.Player;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Measures the real controller's step contract with physical solid
/// ledges. No graph labels, teleport advances or jump input can pass a ledge.</summary>
internal static class PlayerTraversalChecks
{
    internal static async Task<D> Run(Node3D owner,Action<bool,string> require)
    {
        var records=new A();double oldScale=Engine.TimeScale;int oldTicks=Engine.PhysicsTicksPerSecond;
        try
        {
            Engine.PhysicsTicksPerSecond=240;Engine.TimeScale=4;
            foreach(float height in new[]{.20f,PlayerTraversalProfile.MaximumStep,PlayerTraversalProfile.MaximumStep+.15f})
            {
                var fixture=new Node3D{Name="PlayerStepContract"};owner.AddChild(fixture);
                var shapes=new List<BoxShape3D>();
                void Floor(float x,float top)
                {
                    var shape=new BoxShape3D{Size=new Vector3(10,1,8)};shapes.Add(shape);
                    var body=new StaticBody3D{Position=new Vector3(x,top-.5f,0),CollisionLayer=1,CollisionMask=0};
                    body.AddChild(new CollisionShape3D{Shape=shape});fixture.AddChild(body);
                }
                Floor(-5,0);Floor(5,height);
                var walker=new CaveWalkingController();fixture.AddChild(walker);
                try
                {
                    await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.PhysicsFrame);
                    await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.PhysicsFrame);
                    bool allowed=height<=PlayerTraversalProfile.MaximumStep;
                    foreach(bool descending in allowed?new[]{false,true}:new[]{false})
                    {
                        float start=descending?2:-2,target=-start;
                        require(walker.TryActivate(new Vector3(start,PlayerTraversalProfile.EyeHeight+height+1,0),out string reason),
                            "Step fixture could not activate the real capsule: "+reason);
                        int ticks=0;
                        for(;ticks<180;ticks++)
                        {
                            if(Math.Abs(walker.GlobalPosition.X-target)<.12)break;
                            walker.Walk(1d/60,descending?Vector3.Left:Vector3.Right,false);
                            await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.PhysicsFrame);
                        }
                        bool reached=Math.Abs(walker.GlobalPosition.X-target)<.12;
                        require(reached==allowed,$"Real capsule {(reached?"crossed a prohibited":"failed an admitted")} {height:F3}m step at {walker.GlobalPosition}");
                        records.Add(new D{["height_m"]=height,["descending"]=descending,["allowed"]=allowed,
                            ["crossed"]=reached,["physics_steps"]=ticks,["final_position"]=walker.GlobalPosition});
                        walker.Deactivate();
                    }
                }
                finally
                {
                    fixture.QueueFree();await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.PhysicsFrame);
                    foreach(var shape in shapes)shape.Dispose();
                }
            }
        }
        finally{Engine.TimeScale=oldScale;Engine.PhysicsTicksPerSecond=oldTicks;}
        return new D{["cases"]=records,["capsule_height_m"]=PlayerTraversalProfile.Height,
            ["capsule_radius_m"]=PlayerTraversalProfile.Radius,["maximum_step_m"]=PlayerTraversalProfile.MaximumStep,
            ["jumping"]=false,["flying"]=false};
    }
}

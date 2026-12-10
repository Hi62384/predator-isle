using Godot;
using System;

namespace PredatorIsle.Player;

/// <summary>Camera-local, cosmetic viewmodel. No collision, lights, or per-frame mesh work.</summary>
public partial class FirstPersonHands : Node3D
{
    private FreeCamera camera = null!;
    private GroundPlayer body = null!;
    private MeshInstance3D left = null!, right = null!;
    private double elapsed;
    private float gaitPhase, gaitBlend;

    public override void _Ready()
    {
        camera = (FreeCamera)GetParent();
        body = camera.GetNode<GroundPlayer>("PlayerBody");
        var meshes = FirstPersonHandMesh.BuildPair();
        var material = new ShaderMaterial
        {
            Shader = GD.Load<Shader>("res://shaders/first_person_skin.gdshader")
        };
        left = MakeHand("LeftHand", meshes.Left, material);
        right = MakeHand("RightHand", meshes.Right, material);
        AdvancePose(0, 0);
        Hide();
    }

    private MeshInstance3D MakeHand(string name, ArrayMesh mesh, Material material)
    {
        var hand = new MeshInstance3D
        {
            Name = name, Mesh = mesh, MaterialOverride = material,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off
        };
        AddChild(hand);
        return hand;
    }

    public override void _Process(double delta)
    {
        bool display = camera.Current && !camera.Flying && !camera.AwaitingGround && !camera.InventoryOpen;
        if (Visible != display) Visible = display;
        if (!display) return;
        float speed = new Vector2(body.Velocity.X, body.Velocity.Z).Length();
        AdvancePose(delta, speed);
    }

    internal void AdvancePose(double delta, float horizontalSpeed)
    {
        float dt = (float)Math.Clamp(delta, 0, .1);
        elapsed = (elapsed + dt) % 2400;
        float time = (float)elapsed;
        float target = Mathf.Clamp(horizontalSpeed / GroundPlayer.WalkSpeed, 0, 1.4f);
        gaitBlend = Mathf.Lerp(gaitBlend, target, 1 - Mathf.Exp(-dt * 7));
        gaitPhase = (gaitPhase + dt * (4.5f + horizontalSpeed * .85f)) % Mathf.Tau;
        Pose(left, -1, time, gaitPhase + Mathf.Pi);
        Pose(right, 1, time, gaitPhase);
    }

    private void Pose(Node3D hand, float side, float time, float step)
    {
        // Separate, low-amplitude breathing and wrist drift. The secondary
        // oscillator prevents both hands moving as one rigid mirrored object.
        float breath = Mathf.Sin(time * Mathf.Tau / 4.8f);
        float drift = Mathf.Sin(time * Mathf.Tau / 7.5f + side * .7f);
        float flex = Mathf.Sin(time * Mathf.Tau / 3.2f + side * 1.3f);
        float swing = Mathf.Sin(step) * gaitBlend;
        float rise = Mathf.Cos(step * 2) * gaitBlend;
        hand.Position = new Vector3(side * (.235f + drift * .003f),
            -.245f + breath * .005f + flex * .002f + rise * .0045f,
            -.55f + drift * .004f + swing * .022f);
        hand.Rotation = new Vector3(.07f + breath * .015f + swing * .045f,
            side * (.20f + drift * .012f),
            side * (-.34f + flex * .015f) + swing * .018f);
    }
}

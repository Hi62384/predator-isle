using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Player;

/// <summary>
/// Camera-local skinned human arm assets. The authored geometry and original
/// skin UVs are imported once; animation only updates transforms and bones.
/// </summary>
public partial class FirstPersonHands : Node3D
{
    private const string AssetPath = "res://assets/player/hands/";
    private FreeCamera camera = null!;
    private GroundPlayer body = null!;
    private HandRig left = null!, right = null!;
    private double elapsed;
    private float gaitPhase, gaitBlend, sprintBlend;
    private float lowerProgress;
    private bool locomotion;
    // Hysteresis rejects small collision/slope corrections without making
    // a slow deliberate walk display raised hands. Transitions are timed,
    // not an exponential fade which never quite reaches the endpoint.
    private const float EnterMovingSpeed=.18f, LeaveMovingSpeed=.08f;
    private const float LowerSeconds=.24f, RaiseSeconds=.32f;
    internal bool Stowed => lowerProgress>=1f;

    private sealed class FingerJoint
    {
        public int Bone, Digit, Segment;
        public Vector3 Axis;
        public Quaternion Rest;
    }

    private sealed class HandRig
    {
        public Node3D Pivot = null!;
        public Skeleton3D Skeleton = null!;
        public MeshInstance3D Surface = null!;
        public Texture2D Albedo = null!;
        public int Wrist;
        public Quaternion WristRest;
        public readonly List<FingerJoint> Fingers = new();
    }

    public override void _Ready()
    {
        camera = (FreeCamera)GetParent();
        body = camera.GetNode<GroundPlayer>("PlayerBody");
        left = LoadHand("LeftHand", "left", -1);
        right = LoadHand("RightHand", "right", 1);
        AdvancePose(0, 0);
        Hide();
    }

    private static T Descendant<T>(Node node) where T : Node
    {
        foreach (Node child in node.GetChildren())
        {
            if (child is T match) return match;
            var nested = FindDescendant<T>(child);
            if (nested is not null) return nested;
        }
        throw new InvalidOperationException($"Authored hand asset is missing {typeof(T).Name}.");
    }

    private static T? FindDescendant<T>(Node node) where T : Node
    {
        if (node is T match) return match;
        foreach (Node child in node.GetChildren())
        {
            var nested = FindDescendant<T>(child);
            if (nested is not null) return nested;
        }
        return null;
    }

    private static Texture2D LoadNormalMap(string path,bool normal=true)
    {
        var texture = GD.Load<Texture2D>(path)
            ?? throw new InvalidOperationException("Missing baked skin normal map: " + path);
        if (DisplayServer.GetName() == "headless") return texture;
        using var image = texture.GetImage();
        if (image == null || image.IsEmpty() || image.HasMipmaps()) return texture;
        if (image.IsCompressed() && image.Decompress() != Error.Ok)
            throw new InvalidOperationException("Cannot decompress skin normal map: " + path);
        image.GenerateMipmaps(normal);
        return ImageTexture.CreateFromImage(image);
    }

    private HandRig LoadHand(string name, string asset, float side)
    {
        var packed = GD.Load<PackedScene>(AssetPath + asset + ".gltf")
            ?? throw new InvalidOperationException("Missing imported human arm: " + asset);
        var shader = GD.Load<Shader>("res://shaders/first_person_skin.gdshader")
            ?? throw new InvalidOperationException("Missing human skin shader.");
        var albedo = GD.Load<Texture2D>(AssetPath + asset + "_albedo.png")
            ?? throw new InvalidOperationException("Missing original human skin texture: " + asset);
        var anatomicalNormal = LoadNormalMap(AssetPath + asset + "_normal.png");
        var detail = LoadNormalMap(AssetPath + asset + "_detail.png",false);
        var microNormal = LoadNormalMap(AssetPath + "skin_micro_normal.png");
        var epidermisNormal = LoadNormalMap(AssetPath + "skin_epidermis_normal.png");
        var epidermisChannels = LoadNormalMap(AssetPath + "skin_epidermis_channels.png",false);
        var root = new Node3D { Name = name };
        AddChild(root);
        var model = packed.Instantiate<Node3D>();
        root.AddChild(model);
        var skeleton = Descendant<Skeleton3D>(root);
        var surface = Descendant<MeshInstance3D>(root);
        if (surface.Mesh is null || surface.Skin is null)
            throw new InvalidOperationException("Imported hand has no skinned mesh.");
        var material = new ShaderMaterial { Shader = shader };
        material.SetShaderParameter("skin_albedo", albedo);
        material.SetShaderParameter("skin_anatomical_normal", anatomicalNormal);
        material.SetShaderParameter("skin_detail", detail);
        material.SetShaderParameter("skin_micro_normal", microNormal);
        material.SetShaderParameter("skin_epidermis_normal", epidermisNormal);
        material.SetShaderParameter("skin_epidermis_channels", epidermisChannels);
        material.SetShaderParameter("hand_side", side);
        surface.MaterialOverride = material;
        surface.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
        // The original mesh is lit by the scene, but must not pollute
        // world reflection/GI bakes or have its fingertips culled while flexing.
        surface.GIMode = GeometryInstance3D.GIModeEnum.Disabled;
        surface.ExtraCullMargin = .15f;

        var rig = new HandRig { Pivot = root, Skeleton = skeleton, Surface = surface,
            Albedo = albedo, Wrist = -1 };
        for (int i = 0; i < skeleton.GetBoneCount(); i++)
        {
            string bone = skeleton.GetBoneName(i);
            if (bone.StartsWith("wrist", StringComparison.OrdinalIgnoreCase))
            {
                rig.Wrist = i;
                rig.WristRest = skeleton.GetBoneRest(i).Basis.GetRotationQuaternion();
            }

            // Importers may sanitize suffixes. The digit/segment prefix is
            // authored in the source rig and does not depend on node names.
            if (!bone.StartsWith("finger", StringComparison.OrdinalIgnoreCase) ||
                bone.Length < 9 || bone[7] != '-' ||
                bone[6] < '1' || bone[6] > '5' || bone[8] < '1' || bone[8] > '3')
                continue;
            int digit = bone[6] - '0', segment = bone[8] - '0';
            var rest = skeleton.GetBoneGlobalRest(i);
            Vector3 direction = Vector3.Zero;
            var children = skeleton.GetBoneChildren(i);
            if (children.Length > 0)
                direction = skeleton.GetBoneGlobalRest(children[0]).Origin - rest.Origin;
            else
            {
                int parent = skeleton.GetBoneParent(i);
                if (parent >= 0) direction = rest.Origin - skeleton.GetBoneGlobalRest(parent).Origin;
            }
            if (direction.LengthSquared() < 1e-8f) continue;
            Vector3 palm = digit == 1 ? new Vector3(side * .45f, -.9f, -.15f) : Vector3.Down;
            Vector3 axis = direction.Normalized().Cross(palm).Normalized();
            if (axis.LengthSquared() < .5f) continue;
            rig.Fingers.Add(new FingerJoint
            {
                Bone = i, Digit = digit, Segment = segment,
                Axis = (rest.Basis.Inverse() * axis).Normalized(),
                Rest = skeleton.GetBoneRest(i).Basis.GetRotationQuaternion()
            });
        }
        if (rig.Wrist < 0 || rig.Fingers.Count != 15)
            throw new InvalidOperationException($"Imported {asset} arm has an incomplete finger rig ({rig.Fingers.Count}).");
        return rig;
    }

    public override void _Process(double delta)
    {
        bool display = camera.Current && !camera.Flying && !camera.AwaitingGround && !camera.ModalOpen;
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
        if(!float.IsFinite(horizontalSpeed))horizontalSpeed=0;
        locomotion=horizontalSpeed>(locomotion?LeaveMovingSpeed:EnterMovingSpeed);
        lowerProgress=Mathf.MoveToward(lowerProgress,locomotion?1f:0f,
            dt/(locomotion?LowerSeconds:RaiseSeconds));
        float target = Mathf.Clamp(horizontalSpeed / GroundPlayer.WalkSpeed, 0, 1);
        float sprint = Mathf.Clamp((horizontalSpeed - GroundPlayer.WalkSpeed) /
            (GroundPlayer.RunSpeed - GroundPlayer.WalkSpeed), 0, 1);
        float blend = 1 - Mathf.Exp(-dt * 7);
        gaitBlend = Mathf.Lerp(gaitBlend, target, blend);
        sprintBlend = Mathf.Lerp(sprintBlend, sprint, blend);
        gaitPhase = (gaitPhase + dt * (4.8f + horizontalSpeed * .85f)) % Mathf.Tau;
        Pose(left, -1, time, gaitPhase + Mathf.Pi);
        Pose(right, 1, time, gaitPhase);
    }

    private void Pose(HandRig hand, float side, float time, float step)
    {
        // Keep the entire pose low in camera space. The former -0.195 m
        // wrist offset still placed the fingertips halfway up the screen.
        // Move the rig down without shrinking the authored hands or changing
        // the natural finger pose; gait motion stays below the aiming area.
        // Slightly asymmetric wrist height and rotation avoid the mirrored claw silhouette.
        float breath = Mathf.Sin(time * Mathf.Tau / 4.8f);
        float drift = Mathf.Sin(time * Mathf.Tau / 7.5f + side * .7f);
        float relax = Mathf.Sin(time * Mathf.Tau / 3.9f + side * 1.1f);
        float swing = Mathf.Sin(step) * gaitBlend;
        float rise = Mathf.Cos(step * 2) * gaitBlend;
        // Reference 16:9 framing, adjusted for the actual camera frustum.
        Vector2 size = camera.GetViewport().GetVisibleRect().Size;
        float aspect = size.X / Math.Max(size.Y, 1f);
        float fovScale = Mathf.Tan(Mathf.DegToRad(camera.Fov * .5f)) / Mathf.Tan(Mathf.DegToRad(72f * .5f));
        float horizontal = Mathf.Clamp(aspect / (16f / 9f) * fovScale, .65f, 1.8f);
        float vertical = Mathf.Clamp(fovScale, .72f, 1.4f);
        float lower=lowerProgress*lowerProgress*(3f-2f*lowerProgress);
        hand.Pivot.Position = new Vector3(side * (.365f * horizontal + drift * .003f + sprintBlend * .012f),
            -.315f * vertical + side * .009f + breath * .004f + rise * .005f - sprintBlend * .025f - lower*1.1f*vertical,
            -.365f + side * .008f + drift * .004f + swing * (.022f + sprintBlend * .027f));
        hand.Pivot.Rotation = new Vector3(.83f + side * .035f + breath * .012f + swing * .045f - sprintBlend * .10f,
            side * (.29f + drift * .012f), side * (-.13f + relax * .014f) + swing * .022f);

        // Hide only after the wrist has traveled below the view. This
        // guarantees zero visible fingers on any supported camera frustum
        // and avoids rendering/animating the skinned surfaces while stowed.
        hand.Pivot.Visible=!Stowed;
        if(Stowed)return;

        hand.Skeleton.SetBonePoseRotation(hand.Wrist, hand.WristRest *
            new Quaternion(Vector3.Right, breath * .018f + swing * .03f) *
            new Quaternion(Vector3.Back, side * (relax * .013f)));

        foreach (FingerJoint finger in hand.Fingers)
        {
            // The model already has a softly curved rest pose. Add only
            // modest flexion, with the ring and little fingers naturally
            // curling more than the index. The thumb remains opposed/open.
            float baseCurl = finger.Digit == 1
                ? (finger.Segment == 1 ? 8f : 6f)
                : finger.Segment == 1 ? 11f + (finger.Digit - 2) * 3f
                : finger.Segment == 2 ? 14f + (finger.Digit - 2) * 2f : 7f;
            float pulse = Mathf.Sin(time * Mathf.Tau / (4.3f + finger.Digit * .27f)
                + finger.Digit * .73f + side * .95f + finger.Segment * .34f);
            float movingCurl = gaitBlend * (finger.Digit == 1 ? 1.5f : 3f)
                + sprintBlend * (finger.Digit == 1 ? 2f : 8f);
            float degrees = baseCurl + movingCurl + pulse * (finger.Segment == 1 ? 1.8f : 1.1f);
            hand.Skeleton.SetBonePoseRotation(finger.Bone,
                finger.Rest * new Quaternion(finger.Axis, Mathf.DegToRad(degrees)));
        }
    }
}

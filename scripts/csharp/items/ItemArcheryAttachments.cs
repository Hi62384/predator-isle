using System;
using Godot;
using VariantArray = Godot.Collections.Array;
using VariantDictionary = Godot.Collections.Dictionary;

namespace PredatorIsle.ItemStudio;

/// <summary>Builds removable visual attachments for the archery families.</summary>
public partial class ItemArcheryAttachments : RefCounted
{
    private const string AssetRoot = "res://studio_sources/PredatorIsleItemGenerator/assets/modules/archery/";
    private readonly ItemProfileGeometry _profiles = new();
    private readonly ItemSweepGeometry _sweeps = new();

    public void Apply(Node3D root, VariantDictionary config, bool bow, Vector3 mount, bool compound, GodotObject bridge)
    {
        using var attachments = Object(config, "attachments");
        using var settings = Object(config, "attachment_settings");
        using var contacts = root.GetMeta("intended_contacts", new VariantArray()).AsGodotArray();
        using var sockets = new VariantArray();
        string target = bow ? (compound ? "ContouredRiserSpine" : "BowStaveBody")
            : (compound ? "ShapedChassis" : "ShapedStockBody");
        foreach (string id in new[] { "bow_sight", "crossbow_sight", "bow_stabilizer", "archery_quiver", "arrow_feed_magazine", "bolt_magazine" })
        {
            if (Active(attachments, id))
            {
                contacts.Add(new VariantDictionary
                {
                    ["id"] = id + "_body_mount",
                    ["point"] = Coordinates(mount),
                    ["target_path"] = target,
                    ["max_gap_m"] = 0.030
                });
            }
        }
        root.SetMeta("intended_contacts", contacts);

        string sight = bow ? "bow_sight" : "crossbow_sight";
        string sightSocket = compound ? "compound_sight_mount" : "archery_sight_mount";
        sockets.Add(Socket(sightSocket, mount, sight));
        if (Active(attachments, sight))
        {
            Node3D group = Group(root, sight, sightSocket);
            Vector3 center = mount + (bow ? new Vector3(-0.065f, 0.10f, 0.018f) : new Vector3(0, 0.065f, 0.035f));
            Part(group, config, Tube(0.0045, 8, mount, center), "SeatedSightBracket", "aluminum_alloy", bridge);
            MeshInstance3D housing = Part(group, config, Pipe(0.022, 0.0035, 24,
                new Vector3(0, -0.005f, 0), new Vector3(0, 0.005f, 0)), "SightHousing", "aluminum_alloy", bridge);
            housing.Rotation = bow ? new Vector3(0, 0, Mathf.Pi * 0.5f) : new Vector3(Mathf.Pi * 0.5f, 0, 0);
            housing.Position = center;
            Part(group, config, Tube(0.0013, 6, center + new Vector3(0, -0.019f, 0), center), "SightPin", "steel", bridge);
        }

        if (bow)
        {
            Vector3 stabilizer = mount + new Vector3(0, -0.065f, 0);
            sockets.Add(Socket("stabilizer_mount", stabilizer, "bow_stabilizer"));
            if (Active(attachments, "bow_stabilizer"))
            {
                Node3D group = Group(root, "bow_stabilizer", "stabilizer_mount");
                Part(group, config, Tube(0.007, 10, stabilizer, stabilizer + new Vector3(0.24f, 0, 0)),
                    "StabilizerShaft", "carbon_fiber_composite", bridge);
                Part(group, config, Tube(0.016, 16, stabilizer + new Vector3(0.20f, 0, 0), stabilizer + new Vector3(0.27f, 0, 0)),
                    "DampedEndWeight", "natural_rubber", bridge);
            }

            sockets.Add(Socket("archery_quiver_mount", mount, "archery_quiver"));
            if (Active(attachments, "archery_quiver"))
            {
                Node3D group = Group(root, "archery_quiver", "archery_quiver_mount");
                Vector3 start = mount + new Vector3(0, -0.17f, -0.09f);
                Part(group, config, Pipe(0.034, 0.003, 24, start, start + new Vector3(0, 0.37f, 0)), "OpenQuiverBody", "leather", bridge);
                Part(group, config, Tube(0.034, 24, start, start + new Vector3(0, 0.008f, 0)), "QuiverHeel", "leather", bridge);
                foreach (double dy in new[] { -0.07, 0.08 })
                    Part(group, config, Tube(0.004, 8, mount + new Vector3(0, (float)dy, 0), mount + new Vector3(0, (float)dy, -0.061f)),
                        "QuiverMount" + dy.ToString(System.Globalization.CultureInfo.InvariantCulture), "steel", bridge);
            }
        }

        string feed = bow ? "arrow_feed_magazine" : "bolt_magazine";
        VariantDictionary feedSocket = Socket("projectile_feed_mount", mount, feed);
        feedSocket["visual_only"] = true;
        sockets.Add(feedSocket);
        if (Active(attachments, feed))
        {
            using var feedSettings = Object(settings, feed);
            int capacity = (int)Number(feedSettings, "capacity", bow ? 4 : 6);
            bool supported = bow ? capacity is 2 or 4 or 6 : capacity is 2 or 6 or 12;
            if (!supported)
                return;

            string path = AssetRoot + (bow ? "arrow_feed_" : "bolt_feed_") + capacity + ".tscn";
            if (ResourceLoader.Load<PackedScene>(path) is not { } scene)
                return;

            Node3D group = Group(root, feed, "projectile_feed_mount");
            group.SetMeta("capacity", capacity);
            group.SetMeta("feed_simulation", false);
            group.SetMeta("animation_clips", false);
            var model = scene.Instantiate<Node3D>();
            model.Name = "AuthoredFeedModule";
            group.AddChild(model);
            float offset = (float)Number(feedSettings, "mount_offset", 0);
            model.Position = mount + (bow ? new Vector3(-0.09f, 0.11f + offset, 0.055f) : new Vector3(0, 0.034f + offset, -0.02f));
            foreach (Node child in model.FindChildren("*", "MeshInstance3D", true, false))
            {
                var mesh = (MeshInstance3D)child;
                string material = mesh.GetMeta("default_material", "steel").AsString();
                Configure(mesh, config, material, bridge);
                mesh.SetMeta("attachment_part", true);
            }

            Vector3 destination = model.Position + (bow ? new Vector3(0.19f, 0, 0) : new Vector3(0, 0, 0.14f));
            if (bow)
            {
                Part(group, config, Tube(0.007, 10, mount, destination), "SeatedFeedMount", "aluminum_alloy", bridge);
            }
            else
            {
                Vector2[] outline = [new(0.025f, -0.032f), new(-0.19f, -0.032f),
                    new(-0.19f, 0.0295f + offset), new(0.005f, 0.0295f + offset)];
                MeshInstance3D support = Part(group, config, _profiles.Profile(outline, 0.036, 0.0015), "SeatedFeedMount", "aluminum_alloy", bridge);
                support.Rotation = new Vector3(0, Mathf.Pi * 0.5f, 0);
                support.Position = mount;
                MeshInstance3D saddle = Part(group, config, _profiles.RoundedBox(new Vector3(0.052f, 0.014f, 0.12f), 0.003),
                    "HousingMountingSaddle", "hard_polymer", bridge);
                saddle.Position = mount + new Vector3(0, -0.024f, 0.065f);
            }
        }
        root.SetMeta("sockets", sockets);
    }

    public void ReloadComponent(Node3D root, VariantDictionary config, Vector3 mount, GodotObject bridge)
    {
        using var options = Object(config, "optional_components");
        string id = Active(options, "lever_reload") ? "lever_reload" : Active(options, "crank_reload") ? "crank_reload" : "";
        if (id.Length == 0 || ResourceLoader.Load<PackedScene>(AssetRoot + id + "_exterior.tscn") is not { } scene)
            return;

        var component = scene.Instantiate<Node3D>();
        component.Name = id == "lever_reload" ? "LeverReloadComponent" : "CrankReloadComponent";
        component.Position = mount;
        component.SetMeta("component_id", id);
        root.AddChild(component);
        using var materials = Object(config, "materials");
        string material = materials.TryGetValue(id, out var selected) ? selected.AsString() : "steel";
        foreach (Node child in component.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mesh = (MeshInstance3D)child;
            Configure(mesh, config, material, bridge);
            mesh.SetMeta("component_id", id);
        }
    }

    public bool ModulesAvailable(VariantDictionary config)
    {
        using var options = Object(config, "optional_components");
        using var attachments = Object(config, "attachments");
        using var settings = Object(config, "attachment_settings");
        foreach (string id in new[] { "lever_reload", "crank_reload" })
        {
            if (Active(options, id) && !HasScene(AssetRoot + id + "_exterior.tscn"))
                return false;
        }

        foreach (string id in new[] { "arrow_feed_magazine", "bolt_magazine" })
        {
            if (!Active(attachments, id))
                continue;

            bool bow = id == "arrow_feed_magazine";
            using var feedSettings = Object(settings, id);
            int capacity = (int)Number(feedSettings, "capacity", bow ? 4 : 6);
            string path = AssetRoot + (bow ? "arrow_feed_" : "bolt_feed_") + capacity + ".tscn";
            if (!HasScene(path))
                return false;
        }
        return true;
    }

    private static bool HasScene(string path) => ResourceLoader.Exists(path) && ResourceLoader.Load(path) is PackedScene;

    private static Node3D Group(Node3D root, string id, string socket)
    {
        var group = new Node3D { Name = id };
        group.SetMeta("attachment_id", id);
        group.SetMeta("socket_id", socket);
        group.SetMeta("removable", true);
        root.AddChild(group);
        return group;
    }

    private static MeshInstance3D Part(Node3D root, VariantDictionary config, Mesh mesh, string name, string material, GodotObject bridge) =>
        (MeshInstance3D)bridge.Call("add_part", root, config, mesh, name, material).AsGodotObject()!;

    private static void Configure(MeshInstance3D mesh, VariantDictionary config, string material, GodotObject bridge) =>
        bridge.Call("configure_part", mesh, config, material);

    private ArrayMesh Tube(double radius, int sides, params Vector3[] points)
    {
        using var path = Path(points);
        return _sweeps.Tube(path, radius, sides);
    }

    private ArrayMesh Pipe(double radius, double wall, int sides, params Vector3[] points)
    {
        using var path = Path(points);
        return _sweeps.Pipe(path, radius, wall, sides);
    }

    private static VariantArray Path(Vector3[] points)
    {
        var path = new VariantArray();
        foreach (Vector3 point in points)
            path.Add(point);
        return path;
    }

    private static VariantDictionary Object(VariantDictionary values, string key) =>
        values.TryGetValue(key, out var value) && value.VariantType == Variant.Type.Dictionary
            ? value.AsGodotDictionary() : new VariantDictionary();

    private static bool Active(VariantDictionary values, string key) =>
        values.TryGetValue(key, out var value) && value.AsBool();

    private static double Number(VariantDictionary values, string key, double fallback) =>
        values.TryGetValue(key, out var value) ? value.AsDouble() : fallback;

    private static VariantArray Coordinates(Vector3 point) => new() { point.X, point.Y, point.Z };

    private static VariantDictionary Socket(string id, Vector3 point, string compatible) => new()
    {
        ["id"] = id,
        ["position"] = Coordinates(point),
        ["compatible"] = new VariantArray { compatible }
    };
}

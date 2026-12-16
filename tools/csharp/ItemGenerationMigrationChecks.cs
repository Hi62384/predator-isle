using System;
using System.Linq;
using Godot;
using PredatorIsle.ItemStudio;
using Array = Godot.Collections.Array;
using Dictionary = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

public partial class ItemGenerationMigrationChecks : Node
{
    private const string Core = "res://studio_sources/PredatorIsleItemGenerator/scripts/core/";

    public override async void _Ready()
    {
        try
        {
            CheckMeshCache();
            CheckSeedStructure();
            CheckGeometryMetrics();
            CheckConfigurationValues();
            CheckPublicGenerator();
            const string referenceOption = "--legacy-seed=";
            var reference = OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith(referenceOption, StringComparison.Ordinal));
            if (reference != null)
                CompareLegacyShapes(reference[referenceOption.Length..]);
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            GD.Print("Item Studio C# generation migration checks passed.");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private static void CheckMeshCache()
    {
        using var cache = new ItemGeneratedMeshCache();
        using var image = Image.CreateEmpty(2, 2, false, Image.Format.Rgba8);
        using var texture = ImageTexture.CreateFromImage(image);
        using var material = new StandardMaterial3D { AlbedoTexture = texture, AlbedoColor = Colors.White };
        using var surface = new StandardMaterial3D { AlbedoColor = Colors.Blue };
        using var overall = new StandardMaterial3D { AlbedoColor = Colors.Red };
        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.SetMaterial(material);
        tool.AddVertex(Vector3.Zero);
        tool.AddVertex(Vector3.Forward);
        tool.AddVertex(Vector3.Right);
        using var mesh = tool.Commit();
        var root = new Node3D();
        try
        {
            var first = new MeshInstance3D { Name = "First", Mesh = mesh, MaterialOverride = overall };
            first.SetSurfaceOverrideMaterial(0, surface);
            root.AddChild(first);
            root.AddChild(new MeshInstance3D { Name = "Second", Mesh = mesh });
            using var metadata = new Dictionary { ["stage"] = 1 };
            root.SetMeta("component_data", metadata);
            using var stats = new Dictionary { ["detail"] = metadata };
            using var warnings = new Array { "a warning" };

            cache.StoreResult("first", root, 25_000, stats, warnings);
            cache.StoreResult("second", root, 25_000, stats, warnings);
            cache.StoreResult("third", root, 25_000, stats, warnings);
            cache.StoreResult("fourth", root, 25_000, stats, warnings);
            metadata["stage"] = 9;
            warnings.Clear();

            using var a = cache.Fetch("first");
            using var b = cache.Fetch("first");
            var aRoot = a["root"].As<Node3D>();
            var bRoot = b["root"].As<Node3D>();
            try
            {
                var aMesh = aRoot.GetNode<MeshInstance3D>("First");
                var bMesh = bRoot.GetNode<MeshInstance3D>("First");
                Require(aMesh.Mesh == aRoot.GetNode<MeshInstance3D>("Second").Mesh &&
                    aMesh.Mesh != bMesh.Mesh && aMesh.Mesh != mesh, "Cache should preserve sharing within one result.");
                var aBase = (StandardMaterial3D)aMesh.Mesh.SurfaceGetMaterial(0);
                var bBase = (StandardMaterial3D)bMesh.Mesh.SurfaceGetMaterial(0);
                Require(aBase != bBase && aBase.AlbedoTexture == texture, "Editable materials should keep their shared texture.");
                aBase.AlbedoColor = Colors.Magenta;
                ((StandardMaterial3D)aMesh.GetSurfaceOverrideMaterial(0)).AlbedoColor = Colors.Yellow;
                ((StandardMaterial3D)aMesh.MaterialOverride).AlbedoColor = Colors.Green;
                Require(bBase.AlbedoColor == Colors.White &&
                    ((StandardMaterial3D)bMesh.GetSurfaceOverrideMaterial(0)).AlbedoColor == Colors.Blue &&
                    ((StandardMaterial3D)bMesh.MaterialOverride).AlbedoColor == Colors.Red, "Material layers leaked across hits.");
                using var aMeta = aRoot.GetMeta("component_data").AsGodotDictionary();
                using var bMeta = bRoot.GetMeta("component_data").AsGodotDictionary();
                using var bStats = b["stats"].AsGodotDictionary();
                using var detail = bStats["detail"].AsGodotDictionary();
                using var bWarnings = b["warnings"].AsGodotArray();
                aMeta["stage"] = 5;
                Require(bMeta["stage"].AsInt32() == 1 && detail["stage"].AsInt32() == 1 && bWarnings.Count == 1,
                    "Editable metadata, returned stats, and warnings should stay isolated.");
            }
            finally
            {
                aRoot.Free();
                bRoot.Free();
            }

            cache.StoreResult("fifth", root, 50_000, stats, warnings);
            using var oldest = cache.Fetch("second");
            using var nextOldest = cache.Fetch("third");
            Require(oldest.Count == 0 && nextOldest.Count == 0 && cache.EntryCount() == 3 && cache.TotalTriangles() == 100_000,
                "Cache did not evict the oldest entries to meet its triangle budget.");
            cache.StoreResult("oversized", root, 100_001, stats, warnings);
            using var oversized = cache.Fetch("oversized");
            Require(oversized.Count == 0, "An oversized item entered the cache.");
            using var retained = cache.Fetch("fifth");
            var retainedRoot = retained["root"].As<Node3D>();
            try
            {
                cache.Clear();
                var retainedMesh = retainedRoot.GetNode<MeshInstance3D>("First");
                var retainedBase = (StandardMaterial3D)retainedMesh.Mesh.SurfaceGetMaterial(0);
                Require(retainedBase.AlbedoTexture == texture &&
                    ((StandardMaterial3D)retainedMesh.GetSurfaceOverrideMaterial(0)).AlbedoColor == Colors.Blue &&
                    ((StandardMaterial3D)retainedMesh.MaterialOverride).AlbedoColor == Colors.Red,
                    "A fetched model must keep its material layers after the cache releases its template.");
            }
            finally { retainedRoot.Free(); }
        }
        finally
        {
            cache.Clear();
            root.Free();
        }
    }

    private static void CheckSeedStructure()
    {
        using var implementation = new ItemSeedStructure();
        using var config = new Dictionary { ["seed"] = 731 };
        using var fabric = new Dictionary { ["id"] = "hammock" };
        using var authored = new Dictionary { ["id"] = "hammock", ["method"] = "premade" };
        using var mesh = new PlaneMesh { Size = new Vector2(2, 2), SubdivideWidth = 1, SubdivideDepth = 1 };
        var root = new Node3D { Position = new Vector3(2, 3, 4) };
        try
        {
            var item = new MeshInstance3D { Mesh = mesh };
            root.AddChild(item);
            var preview = new MeshInstance3D { Mesh = mesh, Position = new Vector3(0, 10, 0) };
            preview.SetMeta("preview_only", true);
            root.AddChild(preview);
            using var center = new Array { 0, 0, 0 };
            using var edge = new Array { 1, 0, 1 };
            using var contact = new Dictionary { ["point"] = center };
            using var socket = new Dictionary { ["position"] = edge };
            using var contacts = new Array { contact };
            using var sockets = new Array { socket };
            root.SetMeta("intended_contacts", contacts);
            root.SetMeta("sockets", sockets);

            using var unsupported = implementation.Apply(root, authored, config);
            Require(!unsupported["supported"].AsBool() && item.Mesh == mesh, "Fixed profiles should keep their original geometry.");
            using var first = implementation.Apply(root, fabric, config);
            Require(first["family"].AsString() == "cloth_profile" && first["mesh_nodes"].AsInt32() == 1 &&
                first["minimum_jacobian"].AsSingle() > .65f && first["max_displacement_m"].AsSingle() > .01f,
                "Seeded cloth did not create a bounded deformation.");
            using var warpedContact = root.GetMeta("intended_contacts").AsGodotArray()[0].AsGodotDictionary();
            using var warpedCenter = warpedContact["point"].AsGodotArray();
            using var warpedSocket = root.GetMeta("sockets").AsGodotArray()[0].AsGodotDictionary();
            using var warpedEdge = warpedSocket["position"].AsGodotArray();
            using var arrays = item.Mesh.SurfaceGetArrays(0);
            var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            Require(vertices.Any(vertex => vertex.IsEqualApprox(new Vector3(0, warpedCenter[1].AsSingle(), 0))) &&
                center[1].AsInt32() == 0 && Math.Abs(warpedEdge[1].AsSingle()) < .00001f &&
                normals.All(normal => normal.IsFinite() && normal.Length() > .99f),
                "Geometry, normals, contact and edge anchor should use one consistent warp.");
            var resultMesh = item.Mesh;
            first["style"] = -1;
            using var second = implementation.Apply(root, fabric, config);
            Require(item.Mesh == resultMesh && preview.Mesh == mesh && second["style"].AsInt32() == 3,
                "A repeated pass should retain its shape, skip preview geometry and isolate its report.");
        }
        finally { root.Free(); }
    }

    private static void CheckGeometryMetrics()
    {
        using var metrics = new ItemGeometryMetrics();
        using var tool = new SurfaceTool();
        tool.Begin(Mesh.PrimitiveType.Triangles);
        tool.AddVertex(Vector3.Zero);
        tool.AddVertex(Vector3.Forward);
        tool.AddVertex(Vector3.Right);
        tool.AddVertex(Vector3.Right);
        tool.AddVertex(Vector3.Forward);
        tool.AddVertex(new Vector3(1, 0, -1));
        using var unindexed = tool.Commit();
        tool.Index();
        using var indexed = tool.Commit();
        using var primitive = new PlaneMesh();
        var root = new Node3D { Position = new Vector3(3, 4, 5) };
        try
        {
            Require(metrics.BoundsOf(root) == new Aabb(), "An empty mesh tree should have empty bounds.");
            var group = new Node3D { Position = Vector3.Up, RotationDegrees = new Vector3(0, 90, 0) };
            var first = new MeshInstance3D { Mesh = indexed, Scale = new Vector3(2, 1, 1) };
            var second = new MeshInstance3D { Mesh = unindexed, Position = Vector3.Right * 7 };
            var third = new MeshInstance3D { Mesh = primitive, Position = Vector3.Back * 5 };
            root.AddChild(group);
            group.AddChild(first);
            root.AddChild(second);
            root.AddChild(third);
            root.AddChild(new MeshInstance3D { Position = Vector3.One * 500 });
            var preview = new Node3D { Position = new Vector3(100, 100, 100) };
            preview.SetMeta("preview_only", true);
            root.AddChild(preview);
            preview.AddChild(new MeshInstance3D { Mesh = indexed });
            var expected = (root.Transform * group.Transform * first.Transform * indexed.GetAabb())
                .Merge(root.Transform * second.Transform * unindexed.GetAabb())
                .Merge(root.Transform * third.Transform * primitive.GetAabb());
            Require(metrics.BoundsOf(root).IsEqualApprox(expected),
                "Bounds should include transformed renderable meshes and exclude empty and preview-only branches.");
        }
        finally { root.Free(); }
    }

    private static void CheckConfigurationValues()
    {
        using var validator = new ItemConfigurationValues();
        using var nested = new Array { 731, true, "linen", default(Variant), .75 };
        using var configuration = new Dictionary { ["components"] = nested };
        using var value = Variant.From(configuration);
        Require(validator.IsFinite(value) && validator.IsFinite(.25, 12) && !validator.IsFinite(.25, 13),
            "JSON-compatible configuration should allow finite values through the depth boundary.");
        nested.Add(double.PositiveInfinity);
        Require(!validator.IsFinite(value) && !validator.IsFinite(double.NaN) && !validator.IsFinite(Vector3.One),
            "Configuration must reject nonfinite values and non-JSON engine types.");
        using var invalidKey = new Dictionary { [7] = "material" };
        using var invalidValue = Variant.From(invalidKey);
        using var array = new Array();
        array.Resize(257);
        using var tooLarge = Variant.From(array);
        Require(!validator.IsFinite(invalidValue) && !validator.IsFinite(tooLarge),
            "Configuration must enforce string dictionary keys and its container budget.");
    }

    private static void CheckPublicGenerator()
    {
        using var registry = GD.Load<GDScript>(Core + "BlueprintRegistry.gd").New().AsGodotObject();
        using var generator = GD.Load<GDScript>(Core + "ItemGenerator.gd").New().AsGodotObject();
        generator.Call("clear_cache");
        using var config = registry.Call("default_config", "spear_staff", "staff").AsGodotDictionary();
        config["seed"] = 731;
        using var first = generator.Call("generate", config).AsGodotDictionary();
        using var second = generator.Call("generate", config).AsGodotDictionary();
        var a = first["root"].As<Node3D>();
        var b = second["root"].As<Node3D>();
        try
        {
            Require(a != null && b != null && first["status"].AsString() == "ready" &&
                !first["cache_hit"].AsBool() && second["cache_hit"].AsBool() &&
                first["triangles"].AsInt32() == second["triangles"].AsInt32(), "Normal generation should produce a model, then a cache hit.");
            using var firstSeed = a!.GetMeta("seed_structure").AsGodotDictionary();
            using var secondSeed = b!.GetMeta("seed_structure").AsGodotDictionary();
            Require(firstSeed["family"].AsString() == "shaft_profile" &&
                firstSeed["vertices"].AsInt32() == secondSeed["vertices"].AsInt32() &&
                firstSeed["minimum_jacobian"].AsSingle() > .65f, "The generator and its cache should retain the seeded mesh report.");
        }
        finally
        {
            a?.Free();
            b?.Free();
            generator.Call("clear_cache");
        }
    }

    private static void CompareLegacyShapes(string path)
    {
        using var source = GD.Load<GDScript>(path);
        Require(source != null && source.CanInstantiate(), "Could not load the previous seed implementation.");
        using var legacy = source!.New().AsGodotObject();
        using var implementation = new ItemSeedStructure();
        using var shape = new BoxMesh { SubdivideWidth = 2, SubdivideHeight = 3, SubdivideDepth = 2 };
        using var tool = new SurfaceTool();
        tool.CreateFrom(shape, 0);
        using var input = tool.Commit();
        int compared = 0;
        foreach (string id in new[] { "dagger", "staff", "waterskin", "hammock" })
        foreach (int seed in new[] { 0, 1, 2, 731, int.MaxValue })
        {
            using var blueprint = new Dictionary { ["id"] = id };
            using var config = new Dictionary { ["seed"] = seed };
            var a = new MeshInstance3D { Mesh = input };
            var b = new MeshInstance3D { Mesh = input };
            try
            {
                using var oldReport = legacy.Call("apply", a, blueprint, config).AsGodotDictionary();
                using var newReport = implementation.Apply(b, blueprint, config);
                Require(oldReport["family"].AsString() == newReport["family"].AsString() &&
                    oldReport["style"].AsInt32() == newReport["style"].AsInt32() &&
                    Math.Abs(oldReport["variation"].AsDouble() - newReport["variation"].AsDouble()) < .000001,
                    $"Seed descriptor changed for {id}/{seed}.");
                using var oldArrays = a.Mesh.SurfaceGetArrays(0);
                using var newArrays = b.Mesh.SurfaceGetArrays(0);
                CompareVectors(oldArrays, newArrays, Mesh.ArrayType.Vertex, .000002f, id, seed);
                CompareVectors(oldArrays, newArrays, Mesh.ArrayType.Normal, .002f, id, seed);
                compared++;
            }
            finally
            {
                a.Free();
                b.Free();
            }
        }
        GD.Print($"Seed shape parity passed for {compared} profile and seed combinations.");
    }

    private static void CompareVectors(Array oldArrays, Array newArrays, Mesh.ArrayType kind, float tolerance, string id, int seed)
    {
        var expected = oldArrays[(int)kind].AsVector3Array();
        var actual = newArrays[(int)kind].AsVector3Array();
        Require(expected.Length > 0 && actual.Length == expected.Length &&
            expected.Zip(actual).All(pair => pair.First.DistanceTo(pair.Second) <= tolerance),
            $"{kind} changed beyond tolerance for {id}/{seed}.");
    }

    private static void Require(bool condition, string message)
    {
        if (!condition)
            throw new InvalidOperationException(message);
    }
}

using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>
/// Streams an existing CaveMeshEvidenceExport PLY through eight exact camera
/// depth buffers. It never regenerates a cave or chooses an attractive view.
/// </summary>
public partial class CaveMeshEvidenceRender : Node
{
    public override async void _Ready()
    {
        string folder = "", output = ""; int first = 0, count = 64; var records = new A(); var failures = new A();
        try
        {
            foreach (var argument in OS.GetCmdlineUserArgs())
            {
                if (argument.StartsWith("input=")) folder = ProjectSettings.GlobalizePath(argument[6..]);
                else if (argument.StartsWith("output=")) output = ProjectSettings.GlobalizePath(argument[7..]);
                else if (argument.StartsWith("start=")) first = Math.Max(0, int.Parse(argument[6..]));
                else if (argument.StartsWith("cases=")) count = Math.Clamp(int.Parse(argument[6..]), 1, 64);
            }
            if (string.IsNullOrWhiteSpace(folder)) throw new ArgumentException("input=export-folder is required");
            if (string.IsNullOrWhiteSpace(output)) output = folder;
            Directory.CreateDirectory(output);
            var report = Json.ParseString(File.ReadAllText(Path.Combine(folder, "evidence.json"))).AsGodotDictionary();
            foreach (var value in report["cases"].AsGodotArray())
            {
                var entry = value.AsGodotDictionary(); int index = entry["index"].AsInt32();
                if (index < first || index >= first + count) continue;
                if (!entry.ContainsKey("mesh") || !entry.TryGetValue("interior_camera_valid", out var valid) || !valid.AsBool())
                { records.Add(new D { ["id"] = entry["id"], ["rendered"] = false, ["reason"] = "Source capture supplied no verified-air interior mesh" }); continue; }
                string id = entry["id"].AsString();
                try
                {
                    var views = Cameras(entry);
                    string path = Path.Combine(folder, entry["mesh"].AsString());
                    long triangles = ReadTriangles(path, views);
                    var images = new A();
                    for (int i = 0; i < views.Length; i++) images.Add(views[i].Save(Path.Combine(output, id + $"-depth-view-{i}.png")));
                    using var mesh = File.OpenRead(path);
                    records.Add(new D { ["id"] = id, ["rendered"] = true, ["triangles"] = triangles,
                        ["mesh_sha256"] = Convert.ToHexString(SHA256.HashData(mesh)).ToLowerInvariant(), ["views"] = images });
                    GD.Print("CAVE_EXACT_PERSPECTIVE " + id + " triangles=" + triangles);
                }
                catch (Exception error) { failures.Add(id + ": " + error); GD.PrintErr(error); }
                File.WriteAllText(Path.Combine(output, "perspective-render.json"), Json.Stringify(new D {
                    ["schema"] = "actual-cave-mesh-perspective-v1", ["cases"] = records, ["failures"] = failures,
                    ["sampling"] = "Exact source camera, four cardinals, up/down, and the axis of the most frequently measured geological boundary controller; ties by lower controller ID. No cave/camera selection by appearance." }, "  "));
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        catch (Exception error) { failures.Add(error.ToString()); GD.PrintErr(error); }
        GetTree().Quit(failures.Count == 0 ? 0 : 1);
    }

    private static Vector3 Vec(Variant value)
    {
        var values = value.AsGodotArray();
        return new Vector3(values[0].AsSingle(), values[1].AsSingle(), values[2].AsSingle());
    }

    private static CaveMeshEvidencePerspective[] Cameras(D entry)
    {
        var eye = Vec(entry["camera_eye_world_metres"]);
        if(entry.TryGetValue("clear_views",out var clear))
            return clear.AsGodotArray().Select((value,index)=>{
                var view=value.AsGodotDictionary();
                return new CaveMeshEvidencePerspective(eye,Vec(view["direction"]),
                    $"Open sightline {index+1}: {view["center_sightline_metres"].AsDouble():F1}m",1600,1000,true);
            }).ToArray();
        var directions = new[] { Vector3.Right, Vector3.Left, Vector3.Back, Vector3.Forward,
            Vector3.Up, Vector3.Down, Vector3.Back, Vector3.Forward };
        var labels = new[] { "+X east", "-X west", "+Z south", "-Z north", "+Y ceiling", "-Y floor",
            "+Z south (hydraulic axis unavailable)", "-Z north (hydraulic axis unavailable)" };
        var counts = new Dictionary<int, int>(); var axes = new Dictionary<int, Vector3>();
        if (entry.TryGetValue("camera_field_profiles", out var raw))
            foreach (var ray in raw.AsGodotArray())
            foreach (var profile in ray.AsGodotDictionary()["profiles"].AsGodotArray())
            foreach (var wall in profile.AsGodotDictionary()["walls"].AsGodotArray())
            {
                var record = wall.AsGodotDictionary();
                if (!record.TryGetValue("kind", out var kind) || kind.AsInt32() != 4) continue;
                int controller = record["controller"].AsInt32() / 2;
                counts[controller] = counts.GetValueOrDefault(controller) + 1;
                axes[controller] = Vec(record["end"]) - Vec(record["begin"]);
            }
        if (counts.Count > 0)
        {
            int controller = counts.OrderByDescending(p => p.Value).ThenBy(p => p.Key).First().Key;
            var axis = axes[controller];
            if (axis.LengthSquared() > .000001f)
            {
                directions[6] = axis.Normalized(); directions[7] = -directions[6];
                labels[6] = "+hydraulic axis (controller " + controller + ")";
                labels[7] = "-hydraulic axis (controller " + controller + ")";
            }
        }
        return Enumerable.Range(0, directions.Length).Select(i => new CaveMeshEvidencePerspective(eye, directions[i], labels[i])).ToArray();
    }

    private static long ReadTriangles(string path, CaveMeshEvidencePerspective[] views)
    {
        using var reader = new BinaryReader(File.OpenRead(path));
        var header = new StringBuilder();
        while (header.Length < 4096 && !header.ToString().EndsWith("end_header\n", StringComparison.Ordinal))
            header.Append((char)reader.ReadByte());
        string text = header.ToString();
        if (!text.StartsWith("ply\nformat binary_little_endian 1.0\n", StringComparison.Ordinal) ||
            !text.Contains("comment actual Godot CaveMesher 2m triangles; offline evidence\n", StringComparison.Ordinal) ||
            !text.Contains("property float x\nproperty float y\nproperty float z\nproperty float nx\nproperty float ny\nproperty float nz\n", StringComparison.Ordinal))
            throw new InvalidDataException("Expected the production evidence export's six-float triangle-stream PLY");
        int vertices = int.Parse(text.Split('\n').Single(line => line.StartsWith("element vertex ", StringComparison.Ordinal))[15..]);
        if (vertices < 0 || vertices > 60000000 || vertices % 3 != 0) throw new InvalidDataException("Invalid evidence vertex count");
        Vector3 ReadVector() => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
        for (int i = 0; i < vertices; i += 3)
        {
            var a = ReadVector(); var an = ReadVector(); var b = ReadVector(); var bn = ReadVector(); var c = ReadVector(); var cn = ReadVector();
            if (!a.IsFinite() || !b.IsFinite() || !c.IsFinite() || !an.IsFinite() || !bn.IsFinite() || !cn.IsFinite())
                throw new InvalidDataException("Non-finite evidence vertex or normal");
            var normal = an + bn + cn;
            foreach (var view in views) view.Triangle(a, b, c, normal);
        }
        for (int i = 0; i < vertices; i += 3)
            if (reader.ReadByte() != 3 || reader.ReadInt32() != i || reader.ReadInt32() != i + 2 || reader.ReadInt32() != i + 1)
                throw new InvalidDataException("PLY faces differ from the recorded production triangle stream");
        return vertices / 3;
    }
}

using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>
/// Exports actual production-resolution cave triangles and scalar cross-sections
/// for offline geometry inspection. No screenshot or live-game acceptance is
/// implied. The fixed sequence includes rejected and empty cases in its report.
/// </summary>
public partial class CaveMeshEvidenceExport : Node
{
    private readonly A cases = new(), failures = new();
    private string output = "user://cave-mesh-evidence", revision = "unspecified";
    private int start, count = 1, maximumCells = 27;
    private bool world, interior, fixedEye, ordinaryEye, floorEye, searchAir, surveySchedule, allCells, projectionOnly, formationAudit;
    private string walkingView="";
    private bool clearViews;
    private long? explicitSeed;
    private Vector2I? explicitRegion;
    private Vector3? explicitAnchor;
    private TerrainBenchmarkResources? sourceResources;
    private Resource? sourceTerrain, sourceCaves;
    private static readonly Vector2I[] Regions = { new(0, 0), new(1, 0), new(-1, 1), new(0, -1) };

    public override async void _Ready()
    {
        try
        {
            foreach (string arg in OS.GetCmdlineUserArgs())
            {
                if (arg == "world") world = true;
                else if (arg == "interior") interior = true;
                else if (arg == "fixed-eye") { interior = true; fixedEye = true; }
                else if (arg == "ordinary-air-eye") { interior = true; ordinaryEye = true; }
                else if (arg == "floor-eye") { interior = true; floorEye = true; }
                else if (arg == "search-air") searchAir = true;
                else if (arg == "survey-schedule") surveySchedule = true;
                else if (arg == "all-cells") allCells = true;
                else if (arg == "projection-only") projectionOnly = true;
                else if (arg == "formation-audit") formationAudit = true;
                else if (arg=="clear-views") clearViews=true;
                else if (arg.StartsWith("walkable-view=")) { walkingView=arg[14..];interior=true; }
                else if (arg.StartsWith("output=")) output = arg[7..];
                else if (arg.StartsWith("revision=")) revision = arg[9..];
                else if (arg.StartsWith("start=")) start = Math.Clamp(int.Parse(arg[6..]), 0, 100000);
                else if (arg.StartsWith("cases=")) count = Math.Clamp(int.Parse(arg[6..]), 1, 64);
                else if (arg.StartsWith("max-cells=")) maximumCells = Math.Clamp(int.Parse(arg[10..]), 1, 216);
                else if (arg.StartsWith("seed=")) explicitSeed = long.Parse(arg[5..], CultureInfo.InvariantCulture);
                else if (arg.StartsWith("region="))
                {
                    var p = arg[7..].Split(','); explicitRegion = new Vector2I(int.Parse(p[0]), int.Parse(p[1]));
                }
                else if (arg.StartsWith("anchor="))
                {
                    var p = arg[7..].Split(','); explicitAnchor = new Vector3(float.Parse(p[0], CultureInfo.InvariantCulture),
                        float.Parse(p[1], CultureInfo.InvariantCulture), float.Parse(p[2], CultureInfo.InvariantCulture));
                }
            }
            if(walkingView.Length>0&&(!world||explicitAnchor.HasValue||fixedEye||floorEye||ordinaryEye||
                walkingView is not ("fissure" or "gallery" or "vault" or "room" or "connector")))
                throw new ArgumentException("walkable-view requires a production region and one of fissure/gallery/vault/room/connector");
            if ((fixedEye || floorEye) && !explicitAnchor.HasValue)
                throw new ArgumentException("fixed-eye/floor-eye require an explicit anchor=x,y,z");
            if (searchAir && (!ordinaryEye || fixedEye || floorEye))
                throw new ArgumentException("search-air is only valid with ordinary-air-eye, never a fixed comparison camera");
            output = ProjectSettings.GlobalizePath(output); Directory.CreateDirectory(output);
            for (int index = start; index < start + count; index++)
            {
                ulong seedRank = CaveGeometryMetrics.Rank(index, 19, -7, 0x51a7c0de);
                ulong regionRank = CaveGeometryMetrics.Rank(index, -11, 31, 0x51a7c0de);
                long seed = explicitSeed ?? (surveySchedule ? (long)(seedRank & 0x7fffffff) : 17 + 104729L * index);
                var cell = explicitRegion ?? (surveySchedule ?
                    new Vector2I((int)(regionRank % 17) - 8, (int)((regionRank >> 16) % 17) - 8) : Regions[index % Regions.Length]);
                string id = $"{(world ? "world" : "synthetic")}{(interior ? "-interior" : "")}-{index:D3}-seed-{seed}-region-{cell.X}-{cell.Y}";
                var record = new D { ["id"] = id, ["index"] = index, ["seed"] = seed,
                    ["region"] = new A { cell.X, cell.Y }, ["world_terrain"] = world,
                    ["capture_mode"] = floorEye ? "same-xz-canonical-floor-interior" : fixedEye ? "fixed-free-camera-interior" : ordinaryEye ? "ordinary-air-camera-interior" :
                        interior ? "supported-walking-interior" : "ordinary-void-geometry" };
                cases.Add(record);
                try
                {
                    if (world) Production(seed, cell, record); else Synthetic(seed, cell, record);
                }
                catch (Exception error)
                {
                    record["export_error"] = error.ToString(); failures.Add(id + ": " + error.Message);
                    GD.PrintErr(error);
                }
                // Flush metadata after every case so interrupted exports retain
                // their exact seed, location and completed payload identities.
                SaveReport();
                await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            }
        }
        catch (Exception error) { failures.Add(error.ToString()); GD.PrintErr(error); }
        try { SaveReport(); } catch (Exception error) { GD.PrintErr(error); }
        // ResourceLoader caches these native resources across every case.
        // Keep both source graphs and their managed script wrappers alive
        // until the complete fixed cohort has finished using them.
        sourceResources?.Dispose();
        sourceResources = null; sourceTerrain = null; sourceCaves = null;
        GetTree().Quit(failures.Count == 0 ? 0 : 1);
    }

    private void SaveReport()
    {
        var report = new D { ["schema"] = "actual-cave-mesh-evidence-v1", ["revision"] = revision,
            ["schedule"] = surveySchedule ? "fixed-splitmix-coordinate-schedule-v1; identical seeds/regions to CaveGeometrySurvey" :
                "seed=17+104729*index; regions=(0,0),(1,0),(-1,1),(0,-1)",
            ["sampling"] = "Hash-selected geological-volume ordinal (legacy: seeded node ordinal) unless an explicit anchor is recorded; interior mode chooses nearest supported walking landmark; fixed-eye preserves the exact eye; floor-eye keeps exact XZ and finds the first supported floor within32m vertically; ordinary-air-eye preserves the selected eye unless search-air explicitly enables the recorded fixed6-axis offsets at4/8/16/32m, taking the first point with2m air clearance. No attractiveness ranking or replacement caves. Interior views use all four fixed cardinal directions.",
            ["cases"] = cases, ["failures"] = failures, ["godot"] = Engine.GetVersionInfo()["string"],
            ["display_server"] = DisplayServer.GetName(), ["extraction_step_metres"] = 2,
            ["maximum_cells_per_case"] = maximumCells,
            ["all_indexed_region_cells"] = allCells,
            ["projection_only"] = projectionOnly,
            ["scope"] = "Bounded actual 2m production cave mesh extraction with production smoothing and 2m compiled-field slices. Offline renders are not in-game screenshots. This does not verify live physics, frame pacing, entrance flight, textures or lighting transitions. PLY faces reverse Godot clockwise indices to preserve the supplied normals in conventional CCW viewers." };
        File.WriteAllText(Path.Combine(output, "evidence.json"), Json.Stringify(report, "  "));
    }

    private void Synthetic(long seed, Vector2I cell, D record)
    {
        // A fixed flat overburden makes geometric differences legible. The
        // production option below uses the actual terrain and biome pipeline.
        var surface = Callable.From<double, double, double>((x, z) => 120);
        var water = Callable.From<double, double, double>((x, z) => -2000);
        using var network = new CaveNetwork { activity = .82, EntrancesPerRegion = 3,
            geological_morphology = true, chamber_variety = true };
        network.configure(surface, water, seed, -1000);
        var clock = Stopwatch.StartNew(); var region = network.region(cell);
        record["generation_ms"] = clock.Elapsed.TotalMilliseconds;
        record["generation_profile"] = network.LastGenerationProfile.Duplicate();
        if (!Admitted(region, record)) return;
        using var field = new CaveField { maximum_depth = -1000, minimum_roof = network.minimum_roof };
        if (!field.compile(new A { region }, surface)) throw new InvalidOperationException("Generated region did not compile");
        Extract(field, region, seed, cell, record);
    }

    private void Production(long seed, Vector2I cell, D record)
    {
        sourceResources ??= new TerrainBenchmarkResources();
        var terrain = sourceTerrain ??= sourceResources.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
        var caves = sourceCaves ??= sourceResources.Retain(GD.Load<Resource>("res://config/caves/cave_settings.tres"));
        using var work = new CaveWorkload();
        if (!work.configure(terrain, caves, seed, 0)) throw new InvalidOperationException("Production configuration rejected");
        var clock = Stopwatch.StartNew(); var region = work.network.region(cell);
        record["generation_ms"] = clock.Elapsed.TotalMilliseconds;
        record["generation_profile"] = work.network.LastGenerationProfile.Duplicate();
        if (!Admitted(region, record)) return;
        var bundle = new D { ["cell"] = cell, ["regions"] = new A { region }, ["connections"] = new A(), ["local_only"] = true };
        if (!work.use_bundle(bundle) || work.field is not CaveField field) throw new InvalidOperationException("Production field rejected");
        if (field is PortalCaveField portal) portal.include_surface_air = false;
        Extract(field, region, seed, cell, record);
    }

    private static bool Admitted(D region, D record)
    {
        record["valid"] = region["valid"];
        record["reason"] = region.TryGetValue("reason", out var reason) ? reason : "";
        if (!region["valid"].AsBool()) { GD.Print("CAVE_MESH_EVIDENCE rejected " + record["id"]); return false; }
        record["geology_first"] = region.TryGetValue("geology_first", out var geological) && geological.AsBool();
        record["entrances"] = region["entrances"].AsGodotArray().Count;
        return true;
    }

    private void Extract(CaveField field, D region, long seed, Vector2I cell, D record)
    {
        var volumes = region.TryGetValue("geological_volumes", out var raw) ? raw.AsGodotArray() : new A();
        record["geological_volumes"] = volumes.Count;
        record["geological_remnants"] = region.TryGetValue("geological_remnants", out var remnantRaw) ? remnantRaw.AsGodotArray().Count : 0;
        if (formationAudit)
        {
            record["formation_audit"] = CaveFormationAudit.Measure(field, region, seed);
            GD.Print("CAVE_FORMATION_AUDIT " + record["id"]);
            return;
        }
        Vector3 anchor;
        if (explicitAnchor.HasValue) anchor = explicitAnchor.Value;
        else if (volumes.Count > 0)
        {
            ulong rank = CaveGeometryMetrics.Rank(cell.X, cell.Y, (int)record["index"].AsInt32(), seed);
            int ordinal = (int)(rank % (ulong)volumes.Count);
            var v = volumes[ordinal].AsGodotDictionary();
            anchor = (v["a"].AsVector3() + v["b"].AsVector3()) * .5f;
            record["selected_volume_ordinal"] = ordinal;
        }
        else
        {
            var nodes = region["nodes"].AsGodotArray().Select(v => v.AsGodotDictionary())
                .Where(v => v["level"].AsInt32() >= 0).ToArray();
            if (nodes.Length == 0) throw new InvalidOperationException("No geometric sampling anchor exists");
            int ordinal = (int)(CaveGeometryMetrics.Rank(cell.X, cell.Y, 0, seed) % (ulong)nodes.Length);
            anchor = nodes[ordinal]["point"].AsVector3() + Vector3.Up * 4;
            record["selected_legacy_node_ordinal"] = ordinal;
        }
        record["anchor_selection"] = explicitAnchor.HasValue ? "explicit-coordinate" : "fixed-hash-ordinal";
        if(walkingView.Length>0)
        {
            record["requested_walking_view"]=walkingView;
            var edges=region["edges"].AsGodotArray().Select(v=>v.AsGodotDictionary()).ToArray();
            Vector3 floor=Vector3.Inf,look=Vector3.Forward;
            if(walkingView=="room")
            {
                var nodes=region["nodes"].AsGodotArray().Select(v=>v.AsGodotDictionary())
                    .Where(n=>n["level"].AsInt32()>=0&&n["chamber_radius"].AsDouble()>24).ToArray();
                if(nodes.Length>0)floor=nodes[0]["point"].AsVector3();
            }
            else if(walkingView=="connector")
            {
                // Sample fixed stations in each admitted natural passage,
                // not the centre of whichever huge cavity overlaps a route.
                // Preserve the first physically supported, low ceiling view.
                foreach(var edge in edges.Where(e=>!e["entrance"].AsBool()))
                {
                    var ps=edge["points"].AsVector3Array();
                    for(int at=3;at<ps.Length-3;at+=3)
                    {
                        var p=ps[at];
                        if(field.sample(p+Vector3.Up*1.7f)>=-.2||
                            field.sample(p-Vector3.Up*.2f)<0||
                            field.sample(p+Vector3.Up*.2f)>=0||
                            field.sample(p+Vector3.Up*6.5f)<0)continue;
                        floor=p;look=(ps[at+1]-ps[at-1]).Normalized();
                        record["connector_edge_from"]=edge["from"];
                        record["connector_edge_to"]=edge["to"];
                        record["connector_station"]=at;
                        break;
                    }
                    if(floor.IsFinite())break;
                }
            }
            else
            {
                foreach(var edge in edges)
                {
                    if(!edge.TryGetValue("walking_morphology",out var value))continue;
                    var candidate=value.AsGodotArray().Select(v=>v.AsGodotDictionary()).FirstOrDefault(v=>v["shape"].AsString()==walkingView);
                    if(candidate is null)continue;
                    floor=candidate["anchor"].AsVector3();look=candidate["direction"].AsVector3();
                    record["macro_shape"]=candidate.Duplicate();
                    break;
                }
            }
            if(!floor.IsFinite())throw new InvalidOperationException("Fixed production region lacks requested morphology: "+walkingView);
            anchor=floor+Vector3.Up*1.7f;
            bool supported=field.sample(anchor)<-.2&&field.sample(floor-Vector3.Up*.2f)>=0&&field.sample(floor+Vector3.Up*.2f)<0;
            if(!supported)throw new InvalidOperationException("Requested morphology camera failed actual floor and air proof");
            record["anchor_selection"]="first deterministic matching morphology in fixed region";
            record["camera_eye_world_metres"]=Vec(anchor);record["camera_eye_signed_distance"]=field.sample(anchor);
            record["interior_camera_valid"]=true;record["camera_floor_support_verified"]=true;
            record["walking_view_direction"]=Vec(look);
        }
        else if (floorEye)
        {
            record["requested_camera_eye_world_metres"] = Vec(anchor);
            record["floor_search_metres"] = new A { anchor.Y - 32, anchor.Y + 32, .5 };
            bool found = false;
            double previous = field.sample(anchor - Vector3.Up * 32);
            for (float y = anchor.Y - 31.5f; y <= anchor.Y + 32; y += .5f)
            {
                var point = new Vector3(anchor.X, y, anchor.Z); double current = field.sample(point);
                if (previous >= 0 && current < 0)
                {
                    float low = y - .5f, high = y;
                    for (int refine = 0; refine < 12; refine++)
                    {
                        float middle = (low + high) * .5f;
                        if (field.sample(new Vector3(anchor.X, middle, anchor.Z)) < 0) high = middle; else low = middle;
                    }
                    var floor = new Vector3(anchor.X, (low + high) * .5f, anchor.Z); var eye = floor + Vector3.Up * 1.7f;
                    if (field.sample(floor - Vector3.Up * .2f) >= 0 && field.sample(floor + Vector3.Up * .2f) < 0 &&
                        field.sample(eye) < -.2)
                    {
                        anchor = eye; found = true; record["canonical_floor_world_metres"] = Vec(floor);
                        record["camera_eye_world_metres"] = Vec(eye); record["camera_eye_signed_distance"] = field.sample(eye);
                        record["floor_support_signed_distance"] = field.sample(floor - Vector3.Up * .2f);
                        record["camera_directions"] = new A { Vec(Vector3.Right), Vec(Vector3.Left), Vec(Vector3.Back), Vec(Vector3.Forward) };
                        break;
                    }
                }
                previous = current;
            }
            record["supported_camera_found"] = found; record["interior_camera_valid"] = found;
            record["camera_floor_support_verified"] = found;
            if (!found)
            {
                record["reason"] = "No supported canonical floor at the exact requested XZ within the recorded vertical search; no horizontal relocation";
                GD.Print("CAVE_MESH_EVIDENCE same-XZ floor unavailable " + record["id"]); return;
            }
        }
        else if (fixedEye || ordinaryEye)
        {
            double distance = field.sample(anchor);
            record["requested_camera_eye_world_metres"] = Vec(anchor);
            if (searchAir)
            {
                var attempts = new A { new D { ["point"] = Vec(anchor), ["distance"] = distance } };
                var origin = anchor; var directions = new[] { Vector3.Right, Vector3.Left, Vector3.Up, Vector3.Down, Vector3.Back, Vector3.Forward };
                int first = (int)(CaveGeometryMetrics.Rank(cell.X, cell.Y, record["index"].AsInt32(), seed) % 6);
                foreach (int radius in new[] { 4, 8, 16, 32 })
                {
                    if (distance < -2) break;
                    for (int ordinal = 0; ordinal < directions.Length; ordinal++)
                    {
                        var candidate = origin + directions[(first + ordinal) % directions.Length] * radius;
                        double sample = field.sample(candidate);
                        attempts.Add(new D { ["point"] = Vec(candidate), ["distance"] = sample });
                        if (sample >= -2) continue;
                        anchor = candidate; distance = sample; break;
                    }
                }
                record["camera_search_attempts"] = attempts;
                record["minimum_camera_clearance_metres"] = 2;
            }
            record["camera_eye_signed_distance"] = distance;
            record["interior_camera_valid"] = double.IsFinite(distance) && distance < (searchAir ? -2 : -.2);
            record["camera_floor_support_verified"] = false;
            if (!record["interior_camera_valid"].AsBool())
            {
                record["reason"] = searchAir ? "No point in the recorded deterministic camera search passed canonical air clearance; no replacement cave was chosen" :
                    "The exact requested camera is not in canonical cave air; no camera relocation or replacement view was used";
                GD.Print("CAVE_MESH_EVIDENCE fixed camera blocked " + record["id"]); return;
            }
            record["camera_eye_world_metres"] = Vec(anchor);
            record["camera_directions"] = new A { Vec(Vector3.Right), Vec(Vector3.Left), Vec(Vector3.Back), Vec(Vector3.Forward) };
        }
        else if (interior)
        {
            record["original_sampling_anchor_world_metres"] = Vec(anchor);
            var landmarks = region["nodes"].AsGodotArray().Select(v => v.AsGodotDictionary())
                .Where(v => v["level"].AsInt32() >= 0)
                .OrderBy(v => v["point"].AsVector3().DistanceSquaredTo(anchor))
                .ThenBy(v => v["id"].AsString(), StringComparer.Ordinal);
            bool found = false;
            foreach (var landmark in landmarks)
            {
                var floor = landmark["point"].AsVector3();
                var eye = floor + Vector3.Up * 1.7f;
                if (field.sample(eye) >= -.2 || field.sample(floor - Vector3.Up * .2f) < 0 ||
                    field.sample(floor + Vector3.Up * .2f) >= 0) continue;
                anchor = eye; found = true;
                record["walking_anchor_id"] = landmark["id"];
                record["walking_anchor_mandatory"] = landmark.TryGetValue("mandatory", out var mandatory) && mandatory.AsBool();
                record["camera_eye_world_metres"] = Vec(eye);
                record["camera_eye_signed_distance"] = field.sample(eye);
                record["floor_support_signed_distance"] = field.sample(floor - Vector3.Up * .2f);
                record["camera_directions"] = new A { Vec(Vector3.Right), Vec(Vector3.Left), Vec(Vector3.Back), Vec(Vector3.Forward) };
                break;
            }
            record["supported_camera_found"] = found;
            record["interior_camera_valid"] = found;
            record["camera_floor_support_verified"] = found;
            if (!found)
            {
                record["reason"] = "No supported walking landmark passed canonical field checks; no interior view substituted";
                GD.Print("CAVE_MESH_EVIDENCE no supported camera " + record["id"]); return;
            }
        }
        record["anchor_world_metres"] = Vec(anchor);
        if (interior) record["camera_field_profiles"] = CameraProfiles(field, anchor);
        if (interior&&clearViews)
        {
            // Fixed, geometry-measured sightlines rather than blindly aiming
            // along cardinal axes, the floor, or the closest wall.
            var ranked=new System.Collections.Generic.List<(Vector3 Direction,double Score,double Centre)>();
            double Ray(Vector3 direction)
            {
                for(double t=.5;t<=120;t+=.5)
                    if(field.sample(anchor+direction*(float)t)>=0)return t;
                return 120;
            }
            for(int i=0;i<48;i++)
            {
                double angle=i*Math.Tau/48;
                var dir=new Vector3((float)Math.Cos(angle),0,(float)Math.Sin(angle));
                double center=Ray(dir);
                var side=new Vector3(-dir.Z,0,dir.X);
                double l=Ray((dir-side*.18f).Normalized()),r=Ray((dir+side*.18f).Normalized());
                double score=center*.5+Math.Min(l,r)*.3+(l+r)*.1;
                ranked.Add((dir,score,center));
            }
            var views=new A();
            var chosen=new System.Collections.Generic.List<Vector3>();
            foreach(var candidate in ranked.OrderByDescending(v=>v.Score))
            {
                if(candidate.Centre<4||chosen.Any(d=>d.Dot(candidate.Direction)>.60f))continue;
                chosen.Add(candidate.Direction);
                views.Add(new D{["direction"]=Vec(candidate.Direction),["center_sightline_metres"]=candidate.Centre,
                    ["visibility_score"]=candidate.Score});
                if(chosen.Count>=3)break;
            }
            if(chosen.Count==0)
            {
                var best=ranked.OrderByDescending(v=>v.Score).First();
                views.Add(new D{["direction"]=Vec(best.Direction),["center_sightline_metres"]=best.Centre,
                    ["visibility_score"]=best.Score,["warning"]="No long horizontal sightline at the fixed eye"});
            }
            record["clear_views"]=views;
            record["clear_view_policy"]="Fixed validated eye; visibility-ranked horizontal directions only; no cave or eye replacement";
        }
        var keys = field.chunks.Keys.Select(v => v.AsVector3I()).ToArray();
        record["total_indexed_chunks"] = keys.Length;
        if (keys.Length == 0) throw new InvalidDataException("Admitted region produced no indexed field chunks");
        if (allCells && keys.Length > 8192) throw new InvalidDataException("Complete-region capture exceeds the explicit 8192-chunk export limit");
        var selected = allCells ? keys.OrderBy(k => k.X).ThenBy(k => k.Y).ThenBy(k => k.Z).ToArray() :
            keys.OrderBy(k => ((Vector3)k * 64 + Vector3.One * 32).DistanceSquaredTo(anchor))
                .ThenBy(k => k.X).ThenBy(k => k.Y).ThenBy(k => k.Z).Take(maximumCells).ToArray();
        record["complete_indexed_region_mesh"] = selected.Length == keys.Length;
        var selectedMin = selected.Select(k => (Vector3)k * 64).Aggregate(Vector3.One * float.PositiveInfinity, (a, b) => a.Min(b));
        var selectedMax = selected.Select(k => (Vector3)(k + Vector3I.One) * 64).Aggregate(Vector3.One * float.NegativeInfinity, (a, b) => a.Max(b));
        record["extraction_bounds"] = new A { Vec(selectedMin), Vec(selectedMax) };
        var box = new Aabb(selectedMin, selectedMax - selectedMin);
        var camera = new Vector3(.6f, .7f, .4f).Normalized();
        var rightAxis = new Vector3(camera.Z, 0, -camera.X).Normalized();
        var projections = projectionOnly ? new[] {
            new CaveMeshEvidenceProjection(box, Vector3.Right, Vector3.Back, Vector3.Up, "top",2048),
            new CaveMeshEvidenceProjection(box, Vector3.Right, Vector3.Up, Vector3.Forward, "side",2048),
            new CaveMeshEvidenceProjection(box, rightAxis, camera.Cross(rightAxis), camera, "oblique",2048),
            new CaveMeshEvidenceProjection(box, -rightAxis, new Vector3(-camera.X,camera.Y,-camera.Z).Cross(-rightAxis),
                new Vector3(-camera.X,camera.Y,-camera.Z), "reverse-oblique",2048)
        } : Array.Empty<CaveMeshEvidenceProjection>();
        var chunks = new A(); int totalVertices = 0;
        string prefix = record["id"].AsString();
        string spoolPath = Path.Combine(output, prefix + ".vertices.tmp");
        double meshMilliseconds = 0;
        float minimumY = float.PositiveInfinity, maximumY = float.NegativeInfinity;
        var clock = Stopwatch.StartNew();
        using var mesher = new CaveMesher { SmoothSurface = true };
        using (var spool = new BinaryWriter(projectionOnly ? Stream.Null : File.Create(spoolPath)))
        foreach (var key in selected)
        {
            var meshClock = Stopwatch.StartNew();
            using var arrays = mesher.build(field, key, 2);
            meshMilliseconds += meshClock.Elapsed.TotalMilliseconds;
            int count = 0;
            if (arrays.Count > 0)
            {
                var points = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var ns = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array(); count = points.Length;
                if (points.Length != ns.Length || points.Length % 3 != 0) throw new InvalidDataException("Invalid production mesh arrays");
                if ((long)totalVertices + count > 60000000) throw new InvalidDataException("Capture exceeds the explicit 60-million-vertex export limit");
                for (int i = 0; i < points.Length; i++)
                {
                    var p = points[i] + (Vector3)key * 64;
                    if (!p.IsFinite() || !ns[i].IsFinite()) throw new InvalidDataException("Non-finite production mesh");
                    minimumY = Math.Min(minimumY, p.Y); maximumY = Math.Max(maximumY, p.Y);
                    if (!projectionOnly)
                    {
                        spool.Write(p.X); spool.Write(p.Y); spool.Write(p.Z);
                        spool.Write(ns[i].X); spool.Write(ns[i].Y); spool.Write(ns[i].Z);
                    }
                }
                if (projectionOnly)
                    for (int i = 0; i < count; i += 3)
                    {
                        var offset = (Vector3)key * 64; var normal = ns[i] + ns[i + 1] + ns[i + 2];
                        foreach (var projection in projections)
                            projection.Triangle(points[i] + offset, points[i + 1] + offset, points[i + 2] + offset, normal);
                    }
                totalVertices += count;
            }
            chunks.Add(new D { ["cell"] = new A { key.X, key.Y, key.Z }, ["vertices"] = count });
        }
        record["extraction_ms"] = clock.Elapsed.TotalMilliseconds; record["chunks"] = chunks;
        record["extraction_includes_export_projection"] = true;
        record["mesh_build_ms"] = meshMilliseconds;
        record["vertices"] = totalVertices; record["triangles"] = totalVertices / 3;
        if (totalVertices > 0) { record["mesh_minimum_world_y"] = minimumY; record["mesh_maximum_world_y"] = maximumY; }
        if (projectionOnly)
        {
            var rendered = new A(); int view = 0;
            foreach (var projection in projections) rendered.Add(projection.Save(Path.Combine(output, prefix + $"-projection-{view++}.png")));
            record["mesh_projections"] = rendered;
        }
        else
        {
            string meshPath = Path.Combine(output, prefix + ".ply");
            WritePly(meshPath, spoolPath, totalVertices); File.Delete(spoolPath);
            record["mesh"] = Path.GetFileName(meshPath);
        }
        // Entire regional slices preserve network context outside the bounded
        // 3-D extraction. Binary float distances remain available for review.
        float lower = Math.Max(-1016, keys.Min(k => k.Y) * 64f), upper = keys.Max(k => k.Y + 1) * 64f;
        var xzOrigin = new Vector2(cell.X * 1536f, cell.Y * 1536f);
        record["horizontal_slice"] = Slice(field, Path.Combine(output, prefix + "-horizontal.f32"),
            new Vector3(xzOrigin.X, anchor.Y, xzOrigin.Y), Vector3.Right, Vector3.Back, 769, 769);
        record["vertical_slice"] = Slice(field, Path.Combine(output, prefix + "-vertical.f32"),
            new Vector3(xzOrigin.X, lower, anchor.Z), Vector3.Right, Vector3.Up, 769,
            Math.Clamp((int)Math.Ceiling((upper - lower) / 2) + 1, 2, 2049));
        File.WriteAllText(Path.Combine(output, prefix + ".json"), Json.Stringify(record, "  "));
        GD.Print($"CAVE_MESH_EVIDENCE {prefix}: {totalVertices / 3} triangles, {selected.Length} cells, anchor {anchor}");
    }

    // A fixed diagnostic, not a camera-selection heuristic. Attribute the
    // visible cardinal sightlines to the actual field controllers so an
    // entrance strip cannot be mistaken for an eroded material front.
    private static A CameraProfiles(CaveField field, Vector3 eye)
    {
        var result = new A();
        foreach (var direction in new[] { Vector3.Right, Vector3.Left, Vector3.Back, Vector3.Forward })
        {
            var profiles = new A(); var side = direction.Cross(Vector3.Up);
            for (int along = 0; along <= 160; along += 8)
            {
                var center = eye + direction * along;
                if (field.sample(center) >= 0) break;
                var walls = new A();
                foreach (var radial in new[] { side, -side, Vector3.Up, Vector3.Down })
                {
                    var wall = new D { ["direction"] = Vec(radial), ["reached_wall"] = false };
                    for (int metres = 1; metres <= 80; metres++)
                    {
                        if (field.sample(center + radial * metres) < 0) continue;
                        float low = metres - 1, high = metres;
                        for (int refine = 0; refine < 10; refine++)
                        {
                            float middle = (low + high) * .5f;
                            if (field.sample(center + radial * middle) < 0) low = middle; else high = middle;
                        }
                        var point = center + radial * high;
                        double distance = field.SampleWithController(point, out int controller);
                        wall["reached_wall"] = true; wall["distance_metres"] = high;
                        wall["point"] = Vec(point); wall["signed_distance"] = distance; wall["controller"] = controller;
                        int feature = controller / 2;
                        if (controller >= 0 && feature < field.Kinds.Count)
                        {
                            wall["kind"] = field.Kinds[feature]; wall["style"] = field.Styles[feature];
                            wall["begin"] = Vec(field.Begins[feature]); wall["end"] = Vec(field.Ends[feature]);
                            wall["radius_height"] = new A { field.Dimensions[feature].X, field.Dimensions[feature].Y };
                            var shape = field.GeologicalSections[feature];
                            wall["material_faces_enabled"] = shape.Enabled;
                            if (shape.Enabled)
                            {
                                wall["bed_normal"] = Vec(shape.BedNormal); wall["fault_normal"] = Vec(shape.FaultNormal);
                                wall["material_limits"] = new A { shape.Limits.X, shape.Limits.Y, shape.Limits.Z, shape.Limits.W };
                                wall["hydraulic_aperture"] = new A { shape.Aperture.X, shape.Aperture.Y };
                            }
                        }
                        break;
                    }
                    walls.Add(wall);
                }
                profiles.Add(new D { ["along_metres"] = along, ["walls"] = walls });
            }
            result.Add(new D { ["direction"] = Vec(direction), ["maximum_probe_metres"] = 160,
                ["maximum_wall_distance_metres"] = 80, ["profiles"] = profiles });
        }
        return result;
    }

    private static D Slice(CaveField field, string path, Vector3 origin, Vector3 u, Vector3 v, int columns, int rows)
    {
        int air = 0;
        using (var writer = new BinaryWriter(File.Create(path)))
            for (int row = 0; row < rows; row++)
            for (int column = 0; column < columns; column++)
            {
                float distance = (float)field.sample(origin + u * (column * 2) + v * (row * 2));
                if (!float.IsFinite(distance)) throw new InvalidDataException("Non-finite scalar slice");
                if (distance < 0) air++;
                writer.Write(distance);
            }
        return new D { ["file"] = Path.GetFileName(path), ["format"] = "little-endian-float32-row-major",
            ["origin"] = Vec(origin), ["u_axis"] = Vec(u), ["v_axis"] = Vec(v), ["columns"] = columns,
            ["rows"] = rows, ["step_metres"] = 2, ["air_samples"] = air };
    }

    private static A Vec(Vector3 p) => new() { p.X, p.Y, p.Z };

    private static void WritePly(string path, string spoolPath, int vertexCount)
    {
        using var writer = new BinaryWriter(File.Create(path));
        string header = "ply\nformat binary_little_endian 1.0\ncomment actual Godot CaveMesher 2m triangles; offline evidence\n" +
            $"element vertex {vertexCount}\nproperty float x\nproperty float y\nproperty float z\n" +
            "property float nx\nproperty float ny\nproperty float nz\n" +
            $"element face {vertexCount / 3}\nproperty list uchar int vertex_indices\nend_header\n";
        writer.Write(Encoding.ASCII.GetBytes(header));
        writer.Flush();
        using (var source = File.OpenRead(spoolPath)) source.CopyTo(writer.BaseStream);
        for (int i = 0; i < vertexCount; i += 3)
        { writer.Write((byte)3); writer.Write(i); writer.Write(i + 2); writer.Write(i + 1); }
    }
}

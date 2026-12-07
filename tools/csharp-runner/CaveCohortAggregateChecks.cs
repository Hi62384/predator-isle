using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

/// <summary>Exercise acceptance and rejection of actual aggregator input
/// structures. Synthetic receipts here validate the merge controller only;
/// they are never written as cave generation evidence.</summary>
internal static class CaveCohortAggregateChecks
{
    internal static int Run()
    {
        int checks = 0;
        void Require(bool ok, string reason) { checks++; if (!ok) throw new InvalidOperationException(reason); }
        CaveCohortAggregate.Validation Validate(JsonObject[] nodes) => CaveCohortAggregate.Validate(nodes.Select((node, i) =>
            new CaveCohortAggregate.Input($"csharp_check_cave-generation-safety-shard-{i}-of-4_latest.json", JsonSerializer.SerializeToElement(node))).ToArray());
        void Reject(string reason, Action<JsonObject[]> edit)
        {
            var nodes = Fixture(); edit(nodes);
            Require(!Validate(nodes).Passed, "Aggregate incorrectly accepted " + reason);
        }
        var complete = Validate(Fixture());
        Require(complete.Passed, "Complete original schedule rejected: " + string.Join("; ", complete.Failures));
        var minimum = Validate(Fixture(syntheticCount: 16, worldCount: 2));
        Require(minimum.Passed, "Original minimum admission thresholds changed: " + string.Join("; ", minimum.Failures));
        Require(!Validate(Fixture(syntheticCount: 15, worldCount: 2)).Passed, "Too few synthetic networks accepted.");
        Require(!Validate(Fixture(worldCount: 1)).Passed, "Too few actual-world networks accepted.");
        Require(!Validate(Fixture(deep: false)).Passed, "Cohort without a deep connected network accepted.");
        Require(!Validate(Fixture(loops: 0)).Passed, "Cohort without reconnecting branches accepted.");
        Require(!Validate(Fixture(chambers: 0)).Passed, "Cohort without geological chambers accepted.");
        Require(!Validate(Fixture(repeatPlans: true)).Passed, "Repeated whole layouts accepted.");
        Require(!CaveCohortAggregate.Validate(Array.Empty<CaveCohortAggregate.Input>()).Passed, "Empty capture accepted.");
        var missing = Fixture().Take(3).ToArray(); Require(!Validate(missing).Passed, "Missing shard accepted.");
        Reject("duplicate shard", n => n[3] = (JsonObject)n[2].DeepClone());
        Reject("unvisited synthetic case", n => Cases(n[0]).RemoveAt(0));
        Reject("repeated synthetic index", n => Cases(n[0])[1] = Cases(n[0])[0]!.DeepClone());
        Reject("changed scheduled seed", n => Cases(n[0])[0]!["seed"] = 1);
        Reject("changed scheduled region", n => Cases(n[0])[0]!["region"]![0] = 100);
        Reject("wrong shard assignment", n => Cases(n[0])[0]!["cohort_index"] = 1);
        Reject("missing valid field", n => ((JsonObject)Cases(n[0])[0]!).Remove("valid"));
        Reject("missing plan identity", n => ((JsonObject)Cases(n[0])[0]!).Remove("plan_sha256"));
        Reject("failed semantic report", n => n[1]["passed"] = false);
        Reject("incomplete shard", n => Measurements(n[1])["completed_shard"] = false);
        Reject("wrong mode", n => n[1]["mode"] = "cave-generation-safety-known-facets");
        Reject("changed assembly", n => n[1]["assembly_sha256"] = new string('c', 64));
        Reject("changed executed module", n => n[1]["assembly_identity"]!["module_version_id"] = Guid.NewGuid().ToString());
        Reject("changed source bytes", n => n[1]["source_sha256"]!["res://scripts/csharp/caves/CaveNetwork.cs"] = new string('c', 64));
        Reject("missing source inventory entry", n => ((JsonObject)n[1]["source_sha256"]!).Remove("res://scripts/csharp/caves/CaveNetwork.cs"));
        Reject("omitted original route suite", n => Measurements(n[0])["route_checks_completed"] = false);
        Reject("changed admission total", n => Quality(n[0])["admitted"] = 7);
        Reject("changed route total", n => Quality(n[0])["traversal_edges"] = 7);
        Reject("missing collision case", n => Collisions(n[0]).RemoveAt(0));
        Reject("unvisited world case", n => Collisions(n[0]).RemoveAt(Collisions(n[0]).Count - 1));
        Reject("omitted floor lane", n => Collisions(n[0])[0]!["floor_rays"] = 602);
        Reject("omitted shoulder ray", n => Collisions(n[0])[0]!["head_and_shoulder_rays"] = 602);
        Reject("weakened facet grade", n => Collisions(n[0])[0]!["permitted_grade"] = .3);
        Reject("unrelaxed extraction", n => Collisions(n[0])[0]!["smooth_surface"] = false);
        Reject("failed floor facet", n => Collisions(n[0])[0]!["collision_floor_facet_grade"]!["max"] = .3);
        Reject("mismatched physical route distance", n => Collisions(n[0])[0]!["route_length_m"] = 500);
        Reject("omitted decoration collision", n => Collisions(n[0])[0]!["decoration_owner_chunks"] = 0);
        Reject("omitted canonical terrain boundary", n => Collisions(n[0])[0]!["canonical_surface_extracted_chunks"] = 0);
        Reject("reduced decoration density", n => Collisions(n[0])[0]!["decoration_products"]!["formation_density"] = 0);
        Reject("omitted roof-cover case", n => ((JsonArray)Quality(n[0])["rock_cover_and_geometric_opening_cases"]!).RemoveAt(0));
        Console.WriteLine($"cave-cohort-aggregate --self-test: PASS ({checks} acceptance/rejection scenarios; {complete.Checks} checks in complete merge)");
        return 0;
    }

    private static JsonObject Measurements(JsonObject node) => (JsonObject)node["measurements"]!;
    private static JsonObject Quality(JsonObject node) => (JsonObject)Measurements(node)["quality"]!;
    private static JsonArray Cases(JsonObject node) => (JsonArray)Quality(node)["cases"]!;
    private static JsonArray Collisions(JsonObject node) => (JsonArray)Quality(node)["complete_collision_route_cases"]!;
    private static JsonArray ArrayOf(IEnumerable<JsonObject> values) => new(values.Select(x => (JsonNode)x).ToArray());

    private static JsonObject[] Fixture(int syntheticCount = 32, int worldCount = 8, bool deep = true, int loops = 1, int chambers = 1, bool repeatPlans = false)
    {
        var result = new JsonObject[4];
        for (int shard = 0; shard < 4; shard++)
        {
            var cases = new List<JsonObject>(); var collisions = new List<JsonObject>(); var covers = new List<JsonObject>();
            int admitted = 0, admittedWorld = 0, localDeep = 0;
            for (int index = shard; index < 40; index += 4)
            {
                bool world = index >= 32, active = world ? index - 32 < worldCount : index < syntheticCount;
                int schedule = world ? index - 32 : index;
                var identity = CaveCohortAggregate.ScheduledIdentity(schedule);
                var record = new JsonObject { ["family"] = world ? "actual-world" : "synthetic", ["cohort_index"] = index,
                    ["schedule_index"] = schedule, ["seed"] = identity.Seed, ["region"] = new JsonArray(identity.X, identity.Z), ["valid"] = active };
                if (!active) record["reason"] = "fixture-rejection";
                if (!world)
                {
                    record["landscape"] = index % 4; record["plan_ms"] = 1;
                    if (active)
                    {
                        admitted++; bool low = deep && index == 0; if (low) localDeep++;
                        record["plan_sha256"] = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("plan-" + (repeatPlans ? 0 : index))));
                        record["route_count"] = 1; record["route_metres"] = 600; record["reachable_node_fraction"] = 1;
                        record["minimum_connected_floor_y"] = low ? -900 : -100;
                        record["loops"] = loops; record["geological_chambers"] = chambers; record["surface_entrances"] = 1; record["mandatory_anchors"] = 1;
                    }
                    cases.Add(record);
                }
                if (active)
                {
                    var physical = Collision();
                    if (world) { record["collision"] = physical; admittedWorld++; }
                    else foreach (var pair in record.Where(p => p.Key is "family" or "cohort_index" or "schedule_index" or "seed" or "region")) physical[pair.Key] = pair.Value!.DeepClone();
                    collisions.Add(world ? record : physical);
                    covers.Add(new JsonObject { ["family"] = world ? "actual-world" : "synthetic", ["seed"] = identity.Seed,
                        ["region"] = new JsonArray(identity.X, identity.Z), ["sampled_columns"] = 1, ["roof_band_samples"] = 5,
                        ["covered_rock_samples"] = 4, ["bounded_opening_air_samples"] = 1, ["above_surface_feature_air_samples"] = 0 });
                }
                else if (world) collisions.Add(record);
            }
            var source = new JsonObject();
            foreach (string required in new[] { "scripts/csharp/caves/CaveRegionGrowth.cs", "scripts/csharp/caves/CaveNetwork.cs",
                "scripts/csharp/caves/CaveMesher.cs", "tools/csharp/CaveGenerationQualityChecks.cs", "tools/csharp/CaveGenerationSafetySurvey.cs",
                "tools/csharp/CaveRouteChecks.cs", "tools/csharp/CaveTraversalMeshChecks.cs", "config/caves/cave_settings.tres" }) source["res://" + required] = new string('a', 64);
            var quality = new JsonObject { ["schema"] = "traversable-geology-v4", ["algorithm_revision"] = 4, ["focused_known_facets"] = false,
                ["global_acceptance_requires_aggregation"] = true, ["cohort_shard_index"] = shard, ["cohort_shard_count"] = 4,
                ["scheduled_synthetic_cases"] = 32, ["scheduled_actual_world_cases"] = 8, ["requested"] = 8, ["admitted"] = admitted,
                ["rejected"] = 8 - admitted, ["unique_plan_hashes"] = repeatPlans && admitted > 0 ? 1 : admitted,
                ["surface_entrances"] = admitted, ["mandatory_anchors"] = admitted, ["loops"] = admitted * loops, ["geological_chambers"] = admitted * chambers,
                ["traversal_edges"] = admitted, ["connected_route_metres"] = admitted * 600, ["deep_connected_networks"] = localDeep,
                ["minimum_connected_floor_y"] = localDeep > 0 ? -900 : -100, ["collision_source_rays"] = (admitted + admittedWorld) * 1806,
                ["cases"] = ArrayOf(cases), ["complete_collision_route_cases"] = ArrayOf(collisions), ["rock_cover_and_geometric_opening_cases"] = ArrayOf(covers) };
            result[shard] = new JsonObject { ["passed"] = true, ["checks"] = 1000, ["error"] = "", ["mode"] = $"cave-generation-safety-shard-{shard}-of-4",
                ["assembly_sha256"] = new string('b', 64), ["assembly_identity"] = new JsonObject { ["sha256"] = new string('b', 64),
                    ["module_version_id"] = "00000000-0000-0000-0000-000000000001", ["hash_status"] = "On-disk PE module identity matches executed assembly" },
                ["source_sha256"] = source, ["measurements"] = new JsonObject { ["shard_index"] = shard, ["shard_count"] = 4, ["failure_count"] = 0,
                    ["failures"] = new JsonArray(), ["completed_shard"] = true, ["completed_cohort"] = false, ["completed_focused_cases"] = false,
                    ["route_checks_completed"] = shard == 0, ["route_checks"] = shard == 0 ? 100 : 0,
                    ["requested_synthetic_cases"] = 8, ["requested_actual_world_cases"] = 2, ["elapsed_ms"] = 100,
                    ["process_cpu_ms"] = 95, ["main_thread_cpu_available"] = true, ["main_thread_cpu_ms"] = 90, ["quality"] = quality } };
        }
        return result;
    }

    private static JsonObject Distribution(long count, double min, double max) => new() { ["count"] = count, ["min"] = min, ["max"] = max };
    private static JsonObject Collision() => new()
    {
        ["routes"] = 1, ["sample_positions"] = 301, ["route_length_m"] = 600, ["permitted_grade"] = .2,
        ["extraction_grade_tolerance"] = .05, ["smooth_surface"] = true, ["maximum_sample_spacing_m"] = 2,
        ["floor_rays"] = 903, ["head_and_shoulder_rays"] = 903, ["failed_facet_count"] = 0,
        ["per_route"] = new JsonArray(new JsonObject { ["from"] = "start", ["to"] = "end", ["sample_positions"] = 301, ["length_m"] = 600 }),
        ["collision_floor_offset_m"] = Distribution(903, 0, 0), ["collision_floor_grade"] = Distribution(300, 0, .2),
        ["collision_floor_facet_grade"] = Distribution(903, 0, .2), ["extracted_chunks"] = 10, ["decoration_owner_chunks"] = 50,
        ["canonical_surface_extracted_chunks"]=2,["interior_extracted_chunks"]=8,
        ["decoration_products"] = new JsonObject { ["unique_owner_cells"] = 50, ["nonempty_owner_cells"] = 5,
            ["geological_collision_triangles"] = 100, ["biome_collision_triangles"] = 10, ["formation_density"] = .75, ["adjacent_owner_reach_m"] = 64 }
    };
}

using Godot;
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using PredatorIsle.Terrain;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;
using Data = PredatorIsle.Terrain.TerrainRingMeshGeometry.Data;

namespace PredatorIsle.Checks;

/// <summary>
/// Differential evidence for the call-local TerrainIslands invariant hoist.
/// The separate reference copies the original d222 implementation. These four
/// full products use the existing generation fixture's saved settings and cases;
/// comparing their complete hashes between two strictly guarded processes is a
/// correctness check, not a generation benchmark or a cross-platform golden.
/// </summary>
internal static class TerrainIslandInvariantChecks
{
    internal static D Measurements { get; } = new();
    private const string ReferenceSource = "f9a8a239638450c2cb0d91f31c95360390597200";
    private const string EncodingVersion = "typed-little-endian-raw-bits-v1";

    internal static void Run(Action<bool,string> require)
    {
        Measurements.Clear();
        var rows = new A();
        Measurements["schema_version"] = 1;
        Measurements["encoding"] = EncodingVersion;
        Measurements["reference_source_blob"] = ReferenceSource;
        Measurements["seed"] = TerrainGenerationPerformanceChecks.Seed;
        Measurements["resolution"] = TerrainGenerationPerformanceChecks.Resolution;
        Measurements["settings_path"] = "res://config/world/terrain_settings.tres";
        Measurements["process_architecture"] = RuntimeInformation.ProcessArchitecture.ToString();
        Measurements["little_endian"] = BitConverter.IsLittleEndian;
        Measurements["reference_passed"] = false;
        Measurements["complete"] = false;
        Measurements["rings"] = rows;
        Measurements["scope"] = "Independent original island arithmetic/cache/configuration oracle, followed by four cold full ring products from the existing saved-settings generation cases. Exact typed hashes cover all numerical channels, collision, sidecars, explicit water generation and CPU-produced GPU pages. No native GPU upload, collision installation, timing threshold, or performance claim. Product/ground revisions and managed/native object identities are excluded; original owner/mask/quality/math remain unchanged.";
        require(BitConverter.IsLittleEndian, "Island payload encoding requires the explicitly recorded little-endian runtime.");
        EncodingChecks(require);
        ComparisonChecks(require);
        try
        {
            TerrainIslandInvariantReferenceChecks.Run(require);
            Measurements["reference_passed"] = true;
            using var resources = new TerrainBenchmarkResources();
            var settings = resources.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
            require(settings is not null, "Island differential fixture could not load the saved terrain settings.");
            foreach (int level in TerrainGenerationPerformanceChecks.Levels)
            {
                require(level == rows.Count, "Island fixture must retain the original ordered levels zero through three.");
                var row = new D { ["level"] = level, ["complete"] = false };
                rows.Add(row);
                BuildRing(settings!, resources, level, row, require);
            }
            require(rows.Count == 4, "Island differential fixture must emit all four physical rings.");
            Measurements["complete"] = true;
        }
        finally
        {
            // Preserve the independent oracle's partial evidence even when its
            // first failing assertion exits before any physical ring is built.
            Measurements["reference"] = TerrainIslandInvariantReferenceChecks.Measurements;
        }
        CompareBaselineIfRequested(Measurements,require);
    }

    private static void BuildRing(Resource settings,TerrainBenchmarkResources resources,
        int level,D row,Action<bool,string> require)
    {
        using var builder = new TerrainMeshBuilder
        {
            settings = resources.Retain(settings.DuplicateDeep(Resource.DeepDuplicateMode.All)),
            world_seed = TerrainGenerationPerformanceChecks.Seed,
            water_level = 0
        };
        builder._configure_noise();
        var patch = TerrainGenerationPerformanceChecks.Patch(level);
        row["origin_x"] = patch.OriginX;
        row["origin_z"] = patch.OriginZ;
        row["size_metres"] = patch.Size;
        row["surface_only"] = false;
        row["shape_refinement"] = true;
        row["cold_builder"] = true;
        long before = builder._native_height.CanonicalEvaluations;
        var data = new TerrainRingMeshGeometry(new TerrainRingTopology()).Build(
            builder, patch, TerrainGenerationPerformanceChecks.Resolution);
        using var owned = new OwnedProducts();
        owned.Track(data);
        try
        {
            require(data.Patch == patch, "Island fixture changed the requested physical ring owner.");
            require(data.Products is not null && data.Products.Vertices.Length == data.Topology.VertexCount,
                "Island fixture lost a complete numerical vertex lattice.");
            var products = data.Products ?? throw new InvalidOperationException("Missing complete island vertex products.");
            foreach (var vertex in products.Vertices)
                require(vertex.IsFinite(), "Island fixture produced a non-finite physical terrain vertex.");
            require(level > 1 || data.AuthoritativeGround.Count > 0,
                "Island fixture lost the near ring's authoritative ground.");
            require(data.PreparedGroundShape is null,
                "Numerical island fixture unexpectedly installed or retained a native collision shape.");
            row["canonical_evaluations"] = builder._native_height.CanonicalEvaluations - before;
            row["vertices"] = products.Vertices.Length;
            row["topology_indices"] = data.Topology.Indices.Length;
            row["authoritative_ground_slots"] = data.AuthoritativeGround.Count;
            row["structures_slots"] = data.Structures.Count;
            row["feature_entries"] = data.Features.Count;
            row["collision_entries"] = data.Collision.Count;
            row["refinement_regions"] = data.RefinementRegions.Length;
            row["additional_bytes"] = data.AdditionalBytes;
            var arrays = data.Arrays;
            owned.Track(data);
            var water = owned.Track(TerrainRingWater.Build(data,data.WaterLevel,data.BeachesEnabled,data.WaterEnabled));
            var page = TerrainGpuGridPage.Create(products,data.Topology.Axis.Length);
            row["water_slots"] = water.Count;
            row["gpu_page_bytes"] = page.Bytes.Length;
            var categories = new D();
            row["payloads"] = categories;
            using var combined = new PayloadWriter();

            Add("patch_topology", w =>
            {
                w.Int(patch.Key.X); w.Int(patch.Key.Y); w.Int(patch.Key.Z);
                w.Double(patch.Size); w.ULong(patch.Hole.CoveredBits);
                w.Int(patch.DetailDivisor); w.Bool(patch.LocalGround); w.ULong(patch.ExactGroundCells);
                w.Int(data.Topology.Denominator);
                w.Raw(data.Topology.Axis.Span); w.Raw(data.Topology.Indices.Span);
            });
            Add("vertex_products", w =>
            {
                w.Raw(products.Vertices); w.Raw(products.Normals); w.Raw(products.Colors);
                w.Raw(products.Uv); w.Raw(products.Surface);
                w.Raw(products.C0); w.Raw(products.C1); w.Raw(products.C2); w.Raw(products.C3);
            });
            Add("cpu_surface", w => w.Array(arrays));
            Add("material_sidecars", w =>
            {
                w.Int(data.ExtensionRows); w.Int(data.ExtensionMask); w.Int(data.BadlandsSlot);
                w.Raw(data.ExtensionData); w.Int(data.AlienFlowRows); w.Raw(data.AlienFlow);
            });
            Add("authoritative_ground", w => w.Array(data.AuthoritativeGround));
            Add("collision", w => w.Dictionary(data.Collision));
            Add("local_water_source", w => w.Array(data.LocalWater));
            Add("generated_water", w => w.Array(water));
            Add("structures", w => w.Array(data.Structures));
            Add("features", w => w.Dictionary(data.Features));
            Add("structure_flow", w => w.Dictionary(data.StructureFlow));
            Add("refinement_regions", w => w.Raw(data.RefinementRegions));
            Add("gpu_page", w =>
            {
                w.Int(page.Rows); w.Int(page.ControlMask); w.Int(page.Bands);
                w.Int(page.BaseBands); w.Bool(page.HasConstantColor);
                w.Scalar(page.ConstantColor); w.Scalar(page.Bounds); w.Raw(page.Bytes);
            });
            Add("flags", w =>
            {
                w.Bool(data.WaterEnabled); w.Bool(data.BeachesEnabled); w.Double(data.WaterLevel);
                w.Bool(data.HasMountain); w.Bool(data.HasStructureCollision);
                w.Long(data.AdditionalBytes); w.Long(data.PreparedGroundShapeBytes);
            });
            row["combined_sha256"] = combined.Finish();
            row["category_count"] = categories.Count;
            require(categories.Count == 14, "Island fixture omitted a complete numerical payload category.");
            row["complete"] = true;

            void Add(string name,Action<PayloadWriter> write)
            {
                using var output = new PayloadWriter();
                write(output);
                string digest = output.Finish();
                categories[name] = new D
                {
                    ["sha256"] = digest, ["encoded_bytes"] = output.Bytes,
                    ["variant_values"] = output.VariantValues
                };
                combined.Text(name); combined.Long(output.Bytes); combined.Text(digest);
            }
        }
        finally
        {
            // Arrays may have materialized during a failing hash. Only fixture-
            // owned actual wrapper objects are released, once, after last use.
            owned.Track(data);
        }
    }

    private static void EncodingChecks(Action<bool,string> require)
    {
        static string Encode(Action<PayloadWriter> write)
        {
            using var output = new PayloadWriter(); write(output); return output.Finish();
        }
        string Float(float value) => Encode(w => w.Raw(new[] { value }));
        string Double(double value) => Encode(w => w.Double(value));
        require(Float(0f) != Float(BitConverter.Int32BitsToSingle(unchecked((int)0x80000000))),
            "Payload witness collapsed float signed zero.");
        require(Double(0d) != Double(BitConverter.Int64BitsToDouble(unchecked((long)0x8000000000000000UL))),
            "Payload witness collapsed double signed zero.");
        require(Float(BitConverter.Int32BitsToSingle(0x7fc00001)) != Float(BitConverter.Int32BitsToSingle(0x7fc00002)),
            "Payload witness collapsed distinct float NaN payloads.");
        require(Double(BitConverter.Int64BitsToDouble(0x7ff8000000000001L)) != Double(BitConverter.Int64BitsToDouble(0x7ff8000000000002L)),
            "Payload witness collapsed distinct double NaN payloads.");
        using var a = new A { 1, 2 };
        using var b = new A { 1, 3 };
        require(Encode(w => w.Array(a)) == Encode(w => w.Array(a)), "Payload witness is not repeatable.");
        require(Encode(w => w.Array(a)) != Encode(w => w.Array(b)), "Payload witness missed a changed collection value.");
        using var floats = new A { 1.0, 2.0 };
        require(Encode(w => w.Array(a)) != Encode(w => w.Array(floats)), "Payload witness collapsed integer and floating Variant types.");
        using var d = new D { ["first"] = 1, ["second"] = 2 };
        using var reversed = new D { ["second"] = 2, ["first"] = 1 };
        require(Encode(w => w.Dictionary(d)) != Encode(w => w.Dictionary(reversed)), "Payload witness failed to preserve dictionary emission order.");
        Measurements["encoding_checks"] = 8;
    }


    private static readonly string[] PayloadNames =
    {
        "patch_topology", "vertex_products", "cpu_surface", "material_sidecars",
        "authoritative_ground", "collision", "local_water_source", "generated_water",
        "structures", "features", "structure_flow", "refinement_regions", "gpu_page", "flags"
    };

    private static void CompareBaselineIfRequested(D measurements,Action<bool,string> require)
    {
        const string prefix="island-baseline=";
        string? path=null;
        foreach(string argument in OS.GetCmdlineUserArgs())
        {
            if(!argument.StartsWith(prefix,StringComparison.Ordinal))continue;
            if(path is not null)throw new InvalidOperationException("Multiple island baseline reports were supplied.");
            path=argument[prefix.Length..];
        }
        var comparison=new D
        {
            ["requested"]=path is not null, ["verified"]=false,
            ["scope"]="Exact measurement comparison only. The outer strict runner/workflow must separately prove this report came from the original d222 runtime with native exit zero, clean logs, fresh matching PE and unchanged guarded inputs. A passed semantic file alone does not establish native acceptance."
        };
        measurements["cross_role"]=comparison;
        if(path is null)return;
        try
        {
            if(string.IsNullOrWhiteSpace(path))throw new InvalidOperationException("Island baseline report path is empty.");
            path=Path.GetFullPath(path);
            var info=new FileInfo(path);
            if(!info.Exists||(info.Attributes&FileAttributes.ReparsePoint)!=0)
                throw new InvalidOperationException("Island baseline report must be an existing regular file.");
            using var input=new FileStream(path,FileMode.Open,System.IO.FileAccess.Read,FileShare.Read);
            if(input.Length<=0||input.Length>2*1024*1024)
                throw new InvalidOperationException("Island baseline report exceeds its bounded semantic-file size.");
            var bytes=new byte[checked((int)input.Length)];
            input.ReadExactly(bytes);
            if(input.ReadByte()!=-1)throw new InvalidOperationException("Island baseline report changed length while reading.");
            comparison["baseline_report_sha256"]=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
            comparison["baseline_report_bytes"]=bytes.Length;
            var report=System.Text.Json.Nodes.JsonNode.Parse(bytes) as System.Text.Json.Nodes.JsonObject
                ?? throw new InvalidOperationException("Island baseline semantic root is not an object.");
            var actual=System.Text.Json.Nodes.JsonNode.Parse(Json.Stringify(measurements)) as System.Text.Json.Nodes.JsonObject
                ?? throw new InvalidOperationException("Island current measurement root is not an object.");
            MatchBaseline(report,actual);
            comparison["baseline_assembly_sha256"]=report["assembly_sha256"]!.GetValue<string>();
            comparison["compared_ring_count"]=4;
            comparison["compared_payload_categories"]=4*PayloadNames.Length;
            comparison["verified"]=true;
            require(true,"Island baseline and candidate have identical complete numerical evidence.");
        }
        catch
        {
            measurements["complete"]=false;
            throw;
        }
    }

    private static void MatchBaseline(System.Text.Json.Nodes.JsonObject report,System.Text.Json.Nodes.JsonObject actual)
    {
        static void Need(bool condition,string message)
        {if(!condition)throw new InvalidOperationException(message);}
        Need(report["mode"]?.GetValue<string>()=="terrain-island-invariants","Baseline semantic mode is incorrect.");
        Need(report["passed"]?.GetValue<bool>()==true,"Baseline semantic result is not passed.");
        Need(report["error"]?.GetValue<string>()=="","Baseline semantic contains an error.");
        Need(report["checks"] is not null&&report["checks"]!.GetValue<long>()>0,"Baseline semantic assertion count is invalid.");
        Need(IsHash(report["assembly_sha256"]?.GetValue<string>()),"Baseline semantic assembly hash is invalid.");
        var expected=report["measurements"] as System.Text.Json.Nodes.JsonObject
            ?? throw new InvalidOperationException("Baseline measurements are missing.");
        Shape(expected);
        Shape(actual);
        var left=(System.Text.Json.Nodes.JsonObject)expected.DeepClone();
        var right=(System.Text.Json.Nodes.JsonObject)actual.DeepClone();
        // This is the sole role-dependent object. Every numerical, schema,
        // scope, platform and independent-reference field remains compared.
        left.Remove("cross_role");right.Remove("cross_role");
        Need(System.Text.Json.Nodes.JsonNode.DeepEquals(left,right),
            "Cross-role complete numerical measurements differ.");

        static void Shape(System.Text.Json.Nodes.JsonObject data)
        {
            Need(data["schema_version"]?.GetValue<long>()==1,"Island measurement schema is incorrect.");
            Need(data["encoding"]?.GetValue<string>()==EncodingVersion,"Island measurement encoding is incorrect.");
            Need(data["reference_source_blob"]?.GetValue<string>()==ReferenceSource,"Island measurement reference source is incorrect.");
            Need(data["seed"]?.GetValue<long>()==TerrainGenerationPerformanceChecks.Seed&&
                data["resolution"]?.GetValue<long>()==TerrainGenerationPerformanceChecks.Resolution,
                "Island measurement workload is incorrect.");
            Need(data["settings_path"]?.GetValue<string>()=="res://config/world/terrain_settings.tres",
                "Island measurement settings are incorrect.");
            Need(data["complete"]?.GetValue<bool>()==true&&data["reference_passed"]?.GetValue<bool>()==true,
                "Island measurements are incomplete.");
            Need(data["reference"] is System.Text.Json.Nodes.JsonObject reference&&reference["completed"]?.GetValue<bool>()==true,
                "Island reference evidence is incomplete.");
            var rings=data["rings"] as System.Text.Json.Nodes.JsonArray;
            Need(rings is not null&&rings.Count==4,"Island measurement ring count is incorrect.");
            for(int i=0;i<4;i++)
            {
                var ring=rings![i] as System.Text.Json.Nodes.JsonObject;
                Need(ring is not null&&ring["level"]?.GetValue<long>()==i&&ring["complete"]?.GetValue<bool>()==true,
                    "Island physical ring order/completion is incorrect.");
                var validRing=ring??throw new InvalidOperationException("Island physical ring is missing.");
                Need(validRing["category_count"]?.GetValue<long>()==PayloadNames.Length&&IsHash(validRing["combined_sha256"]?.GetValue<string>()),
                    "Island ring category count or combined hash is incorrect.");
                var payloads=validRing["payloads"] as System.Text.Json.Nodes.JsonObject;
                Need(payloads is not null&&payloads.Count==PayloadNames.Length,"Island ring payload categories are missing.");
                foreach(string name in PayloadNames)
                {
                    var payload=payloads![name] as System.Text.Json.Nodes.JsonObject;
                    Need(payload is not null&&IsHash(payload["sha256"]?.GetValue<string>())&&
                        payload["encoded_bytes"]?.GetValue<long>()>=0&&payload["variant_values"]?.GetValue<long>()>=0,
                        "Island payload witness is invalid: "+name);
                }
            }
        }
    }

    private static bool IsHash(string? text)
    {
        if(text is null||text.Length!=64)return false;
        foreach(char character in text)
            if(character is not (>= '0' and <= '9') and not (>= 'a' and <= 'f'))return false;
        return true;
    }

    private static void ComparisonChecks(Action<bool,string> require)
    {
        // Parsed JSON is intentional: controls must exercise the same numeric
        // node representation as a real serialized Godot evidence report.
        System.Text.Json.Nodes.JsonObject Fixture()
        {
            var payloads=new System.Text.Json.Nodes.JsonObject();
            foreach(string name in PayloadNames)
                payloads[name]=new System.Text.Json.Nodes.JsonObject
                {["sha256"]=new string('a',64),["encoded_bytes"]=8,["variant_values"]=0};
            var rings=new System.Text.Json.Nodes.JsonArray();
            for(int i=0;i<4;i++)rings.Add(new System.Text.Json.Nodes.JsonObject
            {
                ["level"]=i,["complete"]=true,["category_count"]=14,["combined_sha256"]=new string('b',64),
                ["payloads"]=payloads.DeepClone()
            });
            var data=new System.Text.Json.Nodes.JsonObject
            {
                ["schema_version"]=1,["encoding"]=EncodingVersion,["reference_source_blob"]=ReferenceSource,
                ["seed"]=TerrainGenerationPerformanceChecks.Seed,["resolution"]=TerrainGenerationPerformanceChecks.Resolution,
                ["settings_path"]="res://config/world/terrain_settings.tres",["complete"]=true,["reference_passed"]=true,
                ["reference"]=new System.Text.Json.Nodes.JsonObject{["completed"]=true,["actual_numeric_sha256"]=new string('c',64)},
                ["rings"]=rings,["cross_role"]=new System.Text.Json.Nodes.JsonObject{["requested"]=false}
            };
            var report=new System.Text.Json.Nodes.JsonObject
            {
                ["mode"]="terrain-island-invariants",["passed"]=true,["checks"]=1,["error"]="",
                ["assembly_sha256"]=new string('d',64),["measurements"]=data
            };
            return Parse(report);
        }
        static System.Text.Json.Nodes.JsonObject Parse(System.Text.Json.Nodes.JsonObject value)=>
            (System.Text.Json.Nodes.JsonObject)System.Text.Json.Nodes.JsonNode.Parse(value.ToJsonString())!;
        int controls=0;
        var positive=Fixture();
        var observed=(System.Text.Json.Nodes.JsonObject)positive["measurements"]!.DeepClone();
        observed["cross_role"]=new System.Text.Json.Nodes.JsonObject{["requested"]=true,["verified"]=false};
        MatchBaseline(positive,Parse(observed));
        require(true,"Island comparison accepts identical evidence with only role-dependent comparison metadata.");
        controls++;
        Reject((report,_)=>report["passed"]=false,"Baseline semantic result is not passed.");
        Reject((report,_)=>report["mode"]="other","Baseline semantic mode is incorrect.");
        Reject((report,_)=>report["error"]="failure","Baseline semantic contains an error.");
        Reject((report,_)=>report["checks"]=0,"Baseline semantic assertion count is invalid.");
        Reject((report,_)=>report["assembly_sha256"]="","Baseline semantic assembly hash is invalid.");
        Reject((_,data)=>data["schema_version"]=2,"Island measurement schema is incorrect.");
        Reject((_,data)=>data["complete"]=false,"Island measurements are incomplete.");
        Reject((_,data)=>data["reference"]!["completed"]=false,"Island reference evidence is incomplete.");
        Reject((_,data)=>((System.Text.Json.Nodes.JsonArray)data["rings"]!).RemoveAt(3),"Island measurement ring count is incorrect.");
        Reject((_,data)=>data["rings"]![0]!["level"]=1,"Island physical ring order/completion is incorrect.");
        Reject((_,data)=>((System.Text.Json.Nodes.JsonObject)data["rings"]![0]!["payloads"]!).Remove("collision"),
            "Island ring payload categories are missing.");
        Reject((_,data)=>data["rings"]![0]!["payloads"]!["collision"]!["sha256"]=new string('e',64),
            "Cross-role complete numerical measurements differ.");
        Reject((_,data)=>data["rings"]![1]!["payloads"]!["generated_water"]!["encoded_bytes"]=9,
            "Cross-role complete numerical measurements differ.");
        Reject((_,data)=>data["reference"]!["actual_numeric_sha256"]=new string('f',64),
            "Cross-role complete numerical measurements differ.");
        Reject((_,data)=>data["unexpected_field"]="not silently omitted",
            "Cross-role complete numerical measurements differ.");
        Measurements["comparison_controls"]=controls;

        void Reject(Action<System.Text.Json.Nodes.JsonObject,System.Text.Json.Nodes.JsonObject> mutation,string reason)
        {
            var report=Fixture();
            var data=(System.Text.Json.Nodes.JsonObject)report["measurements"]!.DeepClone();
            mutation(report,data);
            report=Parse(report);data=Parse(data);
            bool rejected=false;
            try{MatchBaseline(report,data);}
            catch(InvalidOperationException error){rejected=error.Message.Contains(reason,StringComparison.Ordinal);}
            require(rejected,"Island comparison rejects its intended counterexample: "+reason);
            controls++;
        }
    }

    /// <summary>
    /// A fixture-only lossless encoder of numeric terrain payloads. It never
    /// serializes a Resource, RID, Callable or other identity-bearing object.
    /// Types, lengths, collection order and every floating-point bit are kept.
    /// No numerical tolerance, sorting, quantization or omitted payload leaf.
    /// </summary>
    private sealed class PayloadWriter : IDisposable
    {
        private readonly HashStream stream = new();
        private readonly BinaryWriter writer;
        private long variantValues;
        private bool finished;
        internal PayloadWriter() => writer = new BinaryWriter(stream,Encoding.UTF8,true);
        internal long Bytes => stream.Bytes;
        internal long VariantValues => variantValues;
        internal void Int(int value) => writer.Write(value);
        internal void Long(long value) => writer.Write(value);
        internal void ULong(ulong value) => writer.Write(value);
        internal void Bool(bool value) => writer.Write(value);
        internal void Double(double value) => writer.Write(BitConverter.DoubleToInt64Bits(value));
        internal void Text(string value) => writer.Write(value);
        internal void Raw<T>(T[] values) where T : unmanaged => Raw<T>(values.AsSpan());
        internal void Raw<T>(ReadOnlySpan<T> values) where T : unmanaged
        {
            var bytes = MemoryMarshal.AsBytes(values);
            writer.Write(values.Length); writer.Write(bytes.Length); writer.Write(bytes);
        }
        internal void Scalar<T>(T value) where T : unmanaged
        {
            Span<T> values = stackalloc T[1]; values[0] = value;
            writer.Write(MemoryMarshal.AsBytes(values));
        }
        internal void Array(A value) { writer.Write((int)Variant.Type.Array); ArrayBody(value,0); }
        internal void Dictionary(D value) { writer.Write((int)Variant.Type.Dictionary); DictionaryBody(value,0); }
        private void ArrayBody(A values,int depth)
        {
            Depth(depth); writer.Write(values.Count);
            for (int i=0;i<values.Count;i++) { using var value = values[i]; Value(value,depth+1); }
        }
        private void DictionaryBody(D values,int depth)
        {
            Depth(depth); writer.Write(values.Count);
            using A keys = (A)values.Keys;
            for (int i=0;i<keys.Count;i++)
            {
                using var key = keys[i]; using var value = values[key];
                Value(key,depth+1); Value(value,depth+1);
            }
        }
        private static void Depth(int depth)
        { if (depth>48) throw new InvalidOperationException("Terrain payload exceeds the bounded collection depth."); }
        private void Value(Variant value,int depth)
        {
            Depth(depth); variantValues++; writer.Write((int)value.VariantType);
            switch (value.VariantType)
            {
                case Variant.Type.Nil: return;
                case Variant.Type.Bool: Bool(value.AsBool()); return;
                case Variant.Type.Int: Long(value.AsInt64()); return;
                case Variant.Type.Float: Double(value.AsDouble()); return;
                case Variant.Type.String: Text(value.AsString()); return;
                case Variant.Type.Vector2: Scalar(value.AsVector2()); return;
                case Variant.Type.Vector2I: Scalar(value.AsVector2I()); return;
                case Variant.Type.Vector3: Scalar(value.AsVector3()); return;
                case Variant.Type.Vector3I: Scalar(value.AsVector3I()); return;
                case Variant.Type.Vector4: Scalar(value.AsVector4()); return;
                case Variant.Type.Vector4I: Scalar(value.AsVector4I()); return;
                case Variant.Type.Rect2: Scalar(value.AsRect2()); return;
                case Variant.Type.Rect2I: Scalar(value.AsRect2I()); return;
                case Variant.Type.Color: Scalar(value.AsColor()); return;
                case Variant.Type.Aabb: Scalar(value.AsAabb()); return;
                case Variant.Type.Transform2D: Scalar(value.AsTransform2D()); return;
                case Variant.Type.Transform3D: Scalar(value.AsTransform3D()); return;
                case Variant.Type.Basis: Scalar(value.AsBasis()); return;
                case Variant.Type.Quaternion: Scalar(value.AsQuaternion()); return;
                case Variant.Type.Plane: Scalar(value.AsPlane()); return;
                case Variant.Type.Projection: Scalar(value.AsProjection()); return;
                case Variant.Type.Array:
                    using (var array=value.AsGodotArray()) ArrayBody(array,depth+1);
                    return;
                case Variant.Type.Dictionary:
                    using (var dictionary=value.AsGodotDictionary()) DictionaryBody(dictionary,depth+1);
                    return;
                case Variant.Type.PackedByteArray: Raw(value.AsByteArray()); return;
                case Variant.Type.PackedInt32Array: Raw(value.AsInt32Array()); return;
                case Variant.Type.PackedInt64Array: Raw(value.AsInt64Array()); return;
                case Variant.Type.PackedFloat32Array: Raw(value.AsFloat32Array()); return;
                case Variant.Type.PackedFloat64Array: Raw(value.AsFloat64Array()); return;
                case Variant.Type.PackedVector2Array: Raw(value.AsVector2Array()); return;
                case Variant.Type.PackedVector3Array: Raw(value.AsVector3Array()); return;
                case Variant.Type.PackedVector4Array: Raw(value.AsVector4Array()); return;
                case Variant.Type.PackedColorArray: Raw(value.AsColorArray()); return;
                case Variant.Type.PackedStringArray:
                    var strings=value.AsStringArray(); writer.Write(strings.Length);
                    foreach (string text in strings) Text(text);
                    return;
                default:
                    throw new InvalidOperationException("Unsupported or identity-bearing terrain payload Variant: "+value.VariantType);
            }
        }
        internal string Finish()
        {
            if(finished) throw new InvalidOperationException("Payload witness was already finalized.");
            finished=true; writer.Flush(); return stream.Finish();
        }
        public void Dispose() { writer.Dispose(); stream.Dispose(); }
    }

    private sealed class HashStream : Stream
    {
        private readonly IncrementalHash hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        internal long Bytes { get; private set; }
        internal string Finish() => Convert.ToHexString(hash.GetHashAndReset()).ToLowerInvariant();
        public override bool CanRead=>false;
        public override bool CanSeek=>false;
        public override bool CanWrite=>true;
        public override long Length=>Bytes;
        public override long Position { get=>Bytes; set=>throw new NotSupportedException(); }
        public override void Flush() { }
        public override void Write(byte[] buffer,int offset,int count) => Write(buffer.AsSpan(offset,count));
        public override void Write(ReadOnlySpan<byte> buffer) { hash.AppendData(buffer); Bytes=checked(Bytes+buffer.Length); }
        public override int Read(byte[] buffer,int offset,int count) => throw new NotSupportedException();
        public override long Seek(long offset,SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();
        protected override void Dispose(bool disposing) { if(disposing) hash.Dispose(); base.Dispose(disposing); }
    }

    private sealed class OwnedProducts : IDisposable
    {
        private readonly HashSet<IDisposable> values=new(ReferenceEqualityComparer.Instance);
        internal void Track(Data data)
        {
            values.Add(data.Structures); values.Add(data.Features); values.Add(data.StructureFlow);
            values.Add(data.Collision); values.Add(data.AuthoritativeGround); values.Add(data.LocalWater);
            if(data.CpuArraysMaterialized) values.Add(data.Arrays);
        }
        internal A Track(A value) { values.Add(value); return value; }
        public void Dispose() { foreach(var value in values) value.Dispose(); values.Clear(); }
    }
}

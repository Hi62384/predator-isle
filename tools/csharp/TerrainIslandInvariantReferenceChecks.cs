using Godot;
using PredatorIsle.Terrain;
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Security.Cryptography;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>
/// Exact differential controls for the call-local island invariant hoist.
/// The oracle is a renamed, otherwise byte-identical d222 TerrainIslands implementation.
/// These checks do not establish whole-world throughput or replace canonical cave gates.
/// </summary>
internal static class TerrainIslandInvariantReferenceChecks
{
    private const string OriginalCommit = "d222ebe6b6aa3db531c5f249e13c26a6a14044e6";
    private const string OriginalBlob = "f9a8a239638450c2cb0d91f31c95360390597200";
    private const string ReferenceBlob = "05c5d02c1f754789013ebbaded40e0983be484fc";
    private const string CandidateBlob = "7a6096c2e45b6cd7f85f73c7442163fd20721c4e";
    private static readonly string[] MirrorFields =
        { "sitesMirror", "planesMirror", "ownersMirror", "certificatesMirror" };

    internal static D Measurements { get; private set; } = new();

    internal static D Run(Action<bool, string> require)
    {
        Measurements = new D
        {
            ["original_commit"] = OriginalCommit,
            ["original_terrain_islands_blob"] = OriginalBlob,
            ["renamed_reference_blob"] = ReferenceBlob,
            ["proposed_terrain_islands_blob"] = CandidateBlob,
            ["comparison"] = "exact IEEE bits and exact numeric native-mirror bytes",
            ["forced_gc"] = false,
            ["nonfinite_sites_do_not_call_noise"] = true,
            ["whole_world_or_performance_acceptance"] = false,
            ["completed"] = false,
        };
        using var check = new Checks(require);
        using var pair = new Pair();
        var savedBefore = Values(pair.Saved);

        check.Phase("finite candidates, planes and warm queries");
        Finite(pair, check);
        check.Phase("clamps, signed zero, nonfinite Sites and seeds");
        EdgeSites(pair, check);
        check.Phase("native mirror import, mutation, clear and stable handles");
        Mirrors(pair, check);
        check.Phase("snapshot mutation and configure boundary");
        SnapshotBoundary(pair, check);
        check.Phase("single-site and original exception ordering");
        ExceptionalInputs(pair, check);
        check.Phase("natural managed and native-mirror cache eviction");
        Eviction(pair, check, false);
        Eviction(pair, check, true);

        check.Doubles(Values(pair.Saved), savedBefore, "borrowed saved configuration unchanged");
        check.Finish();
        Measurements["completed"] = true;
        Measurements["phase"] = "complete";
        return Measurements;
    }

    private static void Finite(Pair p, Checks c)
    {
        var profiles = new (string Name, Action<TerrainConfiguration> Change)[]
        {
            ("saved", _ => { }),
            ("clamp minima", s => { Defaults(s); s.island_size = 16; s.island_spacing = 1;
                s.island_position_jitter = 0; s.island_size_variation = 0; s.island_spacing_variation = 0; }),
            ("above clamp maxima", s => { Defaults(s); s.island_size = 2048.125; s.island_spacing = 371.75;
                s.island_position_jitter = 1.25; s.island_size_variation = .8; s.island_spacing_variation = 1.1; }),
            ("next representable clamp values", s => { Defaults(s); s.island_size = Math.BitIncrement(16);
                s.island_spacing = Math.BitIncrement(1); s.island_position_jitter = Math.BitDecrement(1);
                s.island_size_variation = Math.BitDecrement(.7); s.island_spacing_variation = Math.BitDecrement(.95); }),
        };
        var cells = new[] { Vector2I.Zero, new Vector2I(-1, -1), new Vector2I(13, -17),
            new Vector2I(-4096, 2047), new Vector2I(1048575, -1048576) };
        foreach (var profile in profiles)
        {
            profile.Change(p.Settings);
            foreach (long seed in new long[] { 73921, -17, -73921 })
            {
                p.Configure(seed);
                foreach (var cell in cells) CompareSites(p, c, cell, profile.Name);
                c.Double(p.Actual.gap(), p.Expected.gap(), "gap");
                c.Double(p.Actual.pitch(), p.Expected.pitch(), "pitch");
                double pitch = p.Actual.pitch();
                foreach (var point in new[] { Vector2.Zero, new Vector2(-.125f, .375f),
                    new Vector2(853.8931f, 79.08285f), new Vector2(-131.25f, 198.5f),
                    new Vector2((float)(pitch * .5), (float)(pitch * -1.5)) })
                {
                    Mask(p, c, point.X, point.Y, false, 0);
                    Mask(p, c, point.X, point.Y, false, 0);
                    Mask(p, c, point.X, point.Y, true, 0);
                    Mask(p, c, point.X, point.Y, true, 3500);
                }
                foreach (var planes in Field<Dictionary<Vector3I, Vector3[]>>(p.Actual, "_planes").Values)
                    c.Require(planes.Length == 24, "ordinary 25-site owner has all 24 boundary planes");
                State(p, c, "finite state");
                c.Case();
            }
        }
    }

    private static void EdgeSites(Pair p, Checks c)
    {
        double minusZero = BitConverter.Int64BitsToDouble(unchecked((long)0x8000000000000000UL));
        double nan1 = BitConverter.Int64BitsToDouble(unchecked((long)0x7ff8000000001234UL));
        double nan2 = BitConverter.Int64BitsToDouble(unchecked((long)0xfff8000000004321UL));
        var profiles = new (string Name, Action<TerrainConfiguration> Change)[]
        {
            ("below size and spacing clamps", s => { s.island_size = -32; s.island_spacing = -7; }),
            ("signed zeros", s => { s.island_size = minusZero; s.island_spacing = minusZero;
                s.island_position_jitter = minusZero; s.island_size_variation = minusZero;
                s.island_spacing_variation = minusZero; }),
            ("subnormal", s => { s.island_size = double.Epsilon; s.island_spacing = double.Epsilon;
                s.island_position_jitter = double.Epsilon; s.island_size_variation = double.Epsilon; }),
            ("negative jitter and variation", s => { s.island_position_jitter = -.25; s.island_size_variation = -.75; }),
            ("positive infinite jitter and variation", s => { s.island_position_jitter = double.PositiveInfinity;
                s.island_size_variation = double.PositiveInfinity; }),
            ("negative infinite jitter and variation", s => { s.island_position_jitter = double.NegativeInfinity;
                s.island_size_variation = double.NegativeInfinity; }),
            ("nan jitter", s => s.island_position_jitter = nan1),
            ("nan weight", s => s.island_size_variation = nan2),
            ("nan size", s => s.island_size = nan1),
            ("nan spacing", s => s.island_spacing = nan2),
            ("infinite size", s => s.island_size = double.PositiveInfinity),
            ("infinite spacing", s => s.island_spacing = double.PositiveInfinity),
            ("finite overflow", s => { s.island_size = double.MaxValue; s.island_spacing = double.MaxValue; }),
        };
        foreach (var profile in profiles)
        {
            Defaults(p.Settings);
            profile.Change(p.Settings);
            foreach (long seed in new[] { -1L, long.MinValue, long.MaxValue })
            {
                // Sites does not consult either noise object. Keep native noise settings finite.
                p.Configure(seed, coherentNoise: false);
                CompareSites(p, c, Vector2I.Zero, profile.Name);
                CompareSites(p, c, new Vector2I(-17, 23), profile.Name);
                c.Double(p.Actual.gap(), p.Expected.gap(), "edge gap");
                c.Double(p.Actual.pitch(), p.Expected.pitch(), "edge pitch");
                State(p, c, "edge Sites state");
                c.Case();
            }
        }
        // The nonfinite parameter here is used only after finite coordinates and noise calls.
        foreach (double spacingVariation in new[] { minusZero, nan1, double.NegativeInfinity, double.PositiveInfinity })
        {
            Defaults(p.Settings, flat: true);
            p.Settings.island_spacing_variation = spacingVariation;
            p.Configure(-73921);
            Mask(p, c, 0, 0, false, 0);
            State(p, c, "nonfinite plane arithmetic");
            c.Case();
        }
    }

    private static void Mirrors(Pair p, Checks c)
    {
        Defaults(p.Settings, flat: true);
        p.Configure(-17);
        Mask(p, c, 0, 0, false, 0);
        var actualHandles = p.Mirrors(false);
        var expectedHandles = p.Mirrors(true);
        State(p, c, "exposed numeric mirrors");
        var cell = Vector2I.Zero;
        var actualCached = Sites(p.Actual, cell);
        var expectedCached = Sites(p.Expected, cell);
        var actualPlaneKey = Field<Dictionary<Vector3I, Vector3[]>>(p.Actual, "_planes").Keys.Single();
        var expectedPlaneKey = Field<Dictionary<Vector3I, Vector3[]>>(p.Expected, "_planes").Keys.Single();
        var actualPlanes = Planes(p.Actual, actualPlaneKey);
        var expectedPlanes = Planes(p.Expected, expectedPlaneKey);

        PutSites(actualHandles[0], cell, new[] { new[] { 900d, 800d, 0d, .125d } });
        PutSites(expectedHandles[0], cell, new[] { new[] { 900d, 800d, 0d, .125d } });
        Put(actualHandles[1], actualPlaneKey, new[] { new Vector3(0, 0, -999) });
        Put(expectedHandles[1], expectedPlaneKey, new[] { new Vector3(0, 0, -999) });
        c.Require(ReferenceEquals(actualCached, Sites(p.Actual, cell)) &&
            ReferenceEquals(expectedCached, Sites(p.Expected, cell)),
            "existing managed site entries remain authoritative over same-key mirror replacement");
        c.Require(ReferenceEquals(actualPlanes, Planes(p.Actual, actualPlaneKey)) &&
            ReferenceEquals(expectedPlanes, Planes(p.Expected, expectedPlaneKey)),
            "existing managed plane entries remain authoritative over same-key mirror replacement");
        Mask(p, c, 0, 0, false, 0);
        State(p, c, "same-key mirror replacement");

        actualHandles[0].Clear(); expectedHandles[0].Clear();
        var regeneratedA = Sites(p.Actual, cell); var regeneratedB = Sites(p.Expected, cell);
        c.Require(!ReferenceEquals(actualCached, regeneratedA) && !ReferenceEquals(expectedCached, regeneratedB),
            "empty site mirror invalidates managed sites");
        c.Sites(regeneratedA, regeneratedB, "regenerated sites");
        actualHandles[1].Clear(); expectedHandles[1].Clear();
        Mask(p, c, 0, 0, false, 0);
        c.Require(!ReferenceEquals(actualPlanes, Planes(p.Actual, actualPlaneKey)) &&
            !ReferenceEquals(expectedPlanes, Planes(p.Expected, expectedPlaneKey)),
            "empty plane mirror invalidates managed planes");
        State(p, c, "mirror clear");

        p.Configure(-17);
        for (int i = 0; i < 4; i++)
            c.Require(ReferenceEquals(actualHandles[i], p.Mirrors(false)[i]) &&
                ReferenceEquals(expectedHandles[i], p.Mirrors(true)[i]) &&
                actualHandles[i].Count == 0 && expectedHandles[i].Count == 0,
                "configure clears but preserves each escaped numeric mirror handle");
        var imported = new[] { new[] { 0d, 0d, 0d, .25d }, new[] { 100d, 0d, 0d, .75d } };
        PutSites(actualHandles[0], cell, imported); PutSites(expectedHandles[0], cell, imported);
        var key = new Vector3I(0, 0, 0);
        Put(actualHandles[1], key, new[] { new Vector3(0, 0, 100) });
        Put(expectedHandles[1], key, new[] { new Vector3(0, 0, 100) });
        Put(actualHandles[2], cell, 0); Put(expectedHandles[2], cell, 0);
        Mask(p, c, 0, 0, false, 0);
        c.Sites(Sites(p.Actual, cell), imported, "imported site payload used");
        c.Require(Planes(p.Actual, key).Length == 1 && Planes(p.Expected, key).Length == 1,
            "imported previous-owner plane payload is honored");
        Put(actualHandles[3], cell, new Vector3(0, 0, 1000000));
        Put(expectedHandles[3], cell, new Vector3(0, 0, 1000000));
        Mask(p, c, 0, 0, true, 0);
        State(p, c, "native imports and certificate shortcut");
        actualHandles[2].Clear(); expectedHandles[2].Clear();
        actualHandles[3].Clear(); expectedHandles[3].Clear();
        Mask(p, c, 1, 1, false, 0);
        State(p, c, "mutable owner and certificate mirrors");
        c.Case();
    }

    private static void SnapshotBoundary(Pair p, Checks c)
    {
        Defaults(p.Settings, flat: true);
        p.Configure(-73921);
        var mirrorsA = p.Mirrors(false); var mirrorsB = p.Mirrors(true);
        var numbersA = Numbers(p.Actual); var numbersB = Numbers(p.Expected);
        c.Require(!ReferenceEquals(numbersA, numbersB), "reference and actual own separate captured numeric dictionaries");
        double pitchA = p.Actual.pitch();
        var before = p.Expected.candidate(new Vector2I(137, -241));
        Mask(p, c, 0, 0, false, 0);
        p.Settings.island_size = 3217.125; p.Settings.island_spacing = 17.25;
        p.Settings.island_position_jitter = .125; p.Settings.island_size_variation = .3;
        p.Settings.island_spacing_variation = .1;
        c.Double(p.Actual.pitch(), pitchA, "resource mutation does not change captured pitch");
        c.Double(p.Expected.pitch(), pitchA, "old implementation snapshot boundary");
        c.Doubles(p.Actual.candidate(new Vector2I(137, -241)), before, "uncached candidate uses captured A");
        CompareSites(p, c, new Vector2I(137, -241), "resource changed without configure");
        c.Double(numbersA["island_size"], 1388.89, "actual captured A retained");
        c.Double(numbersB["island_size"], 1388.89, "original captured A retained");
        State(p, c, "pre-reconfigure A");

        p.Configure(73921);
        for (int i = 0; i < 4; i++)
            c.Require(ReferenceEquals(mirrorsA[i], p.Mirrors(false)[i]) &&
                ReferenceEquals(mirrorsB[i], p.Mirrors(true)[i]) &&
                mirrorsA[i].Count == 0 && mirrorsB[i].Count == 0,
                "A to B configure preserves and clears numeric mirror aliases");
        c.Require(ReferenceEquals(numbersA, Numbers(p.Actual)) && ReferenceEquals(numbersB, Numbers(p.Expected)),
            "configure refreshes each existing snapshot dictionary");
        c.Double(numbersA["island_size"], 3217.125, "actual captures B");
        c.Double(numbersB["island_size"], 3217.125, "original captures B");
        c.Require(BitConverter.DoubleToInt64Bits(p.Actual.pitch()) != BitConverter.DoubleToInt64Bits(pitchA),
            "configure B changes the captured arithmetic");
        CompareSites(p, c, new Vector2I(137, -241), "configured B");
        Mask(p, c, -31.25, 41.75, false, 0);
        State(p, c, "configured B state");
        c.Case();
    }

    private static void ExceptionalInputs(Pair p, Checks c)
    {
        Defaults(p.Settings, flat: true);
        p.Configure(-17);
        var a = p.Mirrors(false); var b = p.Mirrors(true);
        Numbers(p.Actual).Remove("island_spacing_variation");
        Numbers(p.Expected).Remove("island_spacing_variation");
        var single = new[] { new[] { 0d, 0d, 0d, .5d } };
        PutSites(a[0], Vector2I.Zero, single); PutSites(b[0], Vector2I.Zero, single);
        Mask(p, c, 0, 0, false, 0);
        c.Require(Field<Dictionary<Vector3I, Vector3[]>>(p.Actual, "_planes").Values.Single().Length == 0 &&
            Field<Dictionary<Vector3I, Vector3[]>>(p.Expected, "_planes").Values.Single().Length == 0,
            "single-site import creates zero pairs without reading missing spacing variation");
        c.Require(double.IsPositiveInfinity(p.Actual.mask(0, 0)) && double.IsPositiveInfinity(p.Expected.mask(0, 0)),
            "single-site infinite interior remains the original behavior");
        State(p, c, "single site without spacing parameter");

        p.Configure(-17);
        Numbers(p.Actual).Remove("island_spacing_variation");
        Numbers(p.Expected).Remove("island_spacing_variation");
        var malformed = new[] { new[] { 0d, 0d, 0d, .5d }, new[] { 100d, 0d, 0d } };
        PutSites(a[0], Vector2I.Zero, malformed); PutSites(b[0], Vector2I.Zero, malformed);
        c.Exception(() => p.Actual.mask(0, 0), () => p.Expected.mask(0, 0),
            typeof(IndexOutOfRangeException), "malformed pair fails before missing spacing lookup");
        State(p, c, "malformed pair partial state");

        p.Configure(-17);
        PutSites(a[0], Vector2I.Zero, System.Array.Empty<double[]>());
        PutSites(b[0], Vector2I.Zero, System.Array.Empty<double[]>());
        c.Exception(() => p.Actual.mask(0, 0), () => p.Expected.mask(0, 0),
            typeof(IndexOutOfRangeException), "empty imported candidate list");
        State(p, c, "empty import partial state");

        p.Configure(-17);
        var coincident = new[] { new[] { 0d, 0d, 0d, .25d }, new[] { 0d, 0d, 0d, .75d } };
        PutSites(a[0], Vector2I.Zero, coincident); PutSites(b[0], Vector2I.Zero, coincident);
        Mask(p, c, 0, 0, false, 0);
        State(p, c, "coincident imported sites retain zero-length plane arithmetic");

        p.Configure(-17);
        var cell = new Vector2I(7, -9);
        var warmA = Sites(p.Actual, cell); var warmB = Sites(p.Expected, cell);
        Numbers(p.Actual).Remove("island_position_jitter"); Numbers(p.Expected).Remove("island_position_jitter");
        Numbers(p.Actual).Remove("island_size_variation"); Numbers(p.Expected).Remove("island_size_variation");
        c.Require(ReferenceEquals(warmA, Sites(p.Actual, cell)) && ReferenceEquals(warmB, Sites(p.Expected, cell)),
            "warm Sites hit does not read missing candidate parameters");
        c.Exception(() => Sites(p.Actual, cell + Vector2I.One), () => Sites(p.Expected, cell + Vector2I.One),
            typeof(KeyNotFoundException), "cold Sites retains first missing-parameter failure", "island_position_jitter");
        State(p, c, "missing parameters on cold miss");
        c.Case();
    }

    private static void Eviction(Pair p, Checks c, bool mirrored)
    {
        Defaults(p.Settings, flat: true);
        p.Configure(-73921);
        // Mirrors are intentionally already exposed by the earlier suite. Use a fresh pair
        // for the managed case so the two compatibility modes are independently exercised.
        if (!mirrored)
        {
            using var managed = new Pair();
            Defaults(managed.Settings, flat: true);
            managed.Configure(-73921);
            EvictionCore(managed, c, false);
            return;
        }
        p.Mirrors(false); p.Mirrors(true);
        EvictionCore(p, c, true);
    }

    private static void EvictionCore(Pair p, Checks c, bool mirrored)
    {
        var dropped = new int[4]; var previous = new int[4];
        double pitch = p.Actual.pitch();
        for (int i = 0; i < 520; i++)
        {
            Mask(p, c, i * pitch, -3 * pitch, false, 0);
            var actual = Counts(p.Actual); var expected = Counts(p.Expected);
            c.Require(actual.SequenceEqual(expected), "cache cardinalities follow the original rollover policy");
            for (int j = 0; j < 4; j++)
            {
                if (actual[j] < previous[j]) dropped[j]++;
                previous[j] = actual[j];
            }
            c.Require(actual[0] <= 513 && actual[1] <= 128 && actual[2] <= 512 && actual[3] <= 512,
                "cache capacities preserve original strict and inclusive bounds");
        }
        c.Require(dropped[0] >= 1 && dropped[1] >= 4 && dropped[2] >= 1 && dropped[3] >= 1,
            "natural distinct-cell traversal exercised every cache eviction");
        State(p, c, mirrored ? "mirrored eviction remainder" : "managed eviction remainder");
        string prefix = mirrored ? "mirror_" : "managed_";
        Measurements[prefix + "site_evictions"] = dropped[0];
        Measurements[prefix + "plane_evictions"] = dropped[1];
        Measurements[prefix + "owner_evictions"] = dropped[2];
        Measurements[prefix + "certificate_evictions"] = dropped[3];
        c.Case();
    }

    private static void CompareSites(Pair p, Checks c, Vector2I cell, string label)
    {
        var actual = Sites(p.Actual, cell); var expected = Sites(p.Expected, cell);
        c.Require(actual.Length == 25 && expected.Length == 25, label + ": complete 25-site neighborhood");
        c.Sites(actual, expected, label);
        int index = 0;
        for (int z = -2; z <= 2; z++) for (int x = -2; x <= 2; x++)
        {
            var at = cell + new Vector2I(x, z);
            var originalPublic = p.Expected.candidate(at);
            c.Doubles(actual[index], originalPublic, "Sites candidate versus preserved public arithmetic");
            c.Doubles(p.Actual.candidate(at), originalPublic, "unchanged public candidate");
            index++;
        }
        c.Require(ReferenceEquals(actual, Sites(p.Actual, cell)) && ReferenceEquals(expected, Sites(p.Expected, cell)),
            "warm Sites retains the exact cached managed product");
    }

    private static void Mask(Pair p, Checks c, double x, double z, bool height, double limit)
    {
        c.Double(p.Actual.mask(x, z, height, limit), p.Expected.mask(x, z, height, limit), "mask");
        c.Mask();
    }

    private static void State(Pair p, Checks c, string label)
    {
        var aSites = Field<Dictionary<Vector2I, double[][]>>(p.Actual, "_sites");
        var bSites = Field<Dictionary<Vector2I, double[][]>>(p.Expected, "_sites");
        c.Require(aSites.Count == bSites.Count, label + ": managed site count");
        foreach (var key in aSites.Keys.OrderBy(k => k.X).ThenBy(k => k.Y))
        {
            c.Require(bSites.ContainsKey(key), label + ": site key");
            c.Sites(aSites[key], bSites[key], label + ": site");
        }
        var aPlanes = Field<Dictionary<Vector3I, Vector3[]>>(p.Actual, "_planes");
        var bPlanes = Field<Dictionary<Vector3I, Vector3[]>>(p.Expected, "_planes");
        c.Require(aPlanes.Count == bPlanes.Count, label + ": managed plane count");
        foreach (var key in aPlanes.Keys.OrderBy(k => k.X).ThenBy(k => k.Y).ThenBy(k => k.Z))
        {
            c.Require(bPlanes.ContainsKey(key), label + ": plane key");
            c.Vectors(aPlanes[key], bPlanes[key], label + ": plane");
        }
        var aOwners = Field<Dictionary<Vector2I, int>>(p.Actual, "_owners");
        var bOwners = Field<Dictionary<Vector2I, int>>(p.Expected, "_owners");
        c.Require(aOwners.Count == bOwners.Count && aOwners.All(v => bOwners.TryGetValue(v.Key, out int n) && n == v.Value),
            label + ": managed owner values");
        var aCert = Field<Dictionary<Vector2I, Vector3>>(p.Actual, "_certificates");
        var bCert = Field<Dictionary<Vector2I, Vector3>>(p.Expected, "_certificates");
        c.Require(aCert.Count == bCert.Count, label + ": managed certificate count");
        foreach (var key in aCert.Keys.OrderBy(k => k.X).ThenBy(k => k.Y))
        {
            c.Require(bCert.ContainsKey(key), label + ": certificate key");
            c.Vector(aCert[key], bCert[key], label + ": certificate");
        }
        foreach (string field in MirrorFields)
        {
            var a = FieldOrNull<D>(p.Actual, field); var b = FieldOrNull<D>(p.Expected, field);
            c.Require((a is null) == (b is null), label + ": mirror activation");
            if (a is null || b is null) continue;
            using var av = Variant.From(a); using var bv = Variant.From(b);
            c.Bytes(GD.VarToBytes(av), GD.VarToBytes(bv), label + ": exact numeric mirror payload");
        }
    }

    private static int[] Counts(object sampler)
    {
        return new[]
        {
            FieldOrNull<D>(sampler, "sitesMirror")?.Count ?? Field<Dictionary<Vector2I, double[][]>>(sampler, "_sites").Count,
            FieldOrNull<D>(sampler, "planesMirror")?.Count ?? Field<Dictionary<Vector3I, Vector3[]>>(sampler, "_planes").Count,
            FieldOrNull<D>(sampler, "ownersMirror")?.Count ?? Field<Dictionary<Vector2I, int>>(sampler, "_owners").Count,
            FieldOrNull<D>(sampler, "certificatesMirror")?.Count ?? Field<Dictionary<Vector2I, Vector3>>(sampler, "_certificates").Count,
        };
    }

    private static FieldInfo PrivateField(object owner, string name) =>
        owner.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new InvalidOperationException("Pinned differential field missing: " + name);
    private static T Field<T>(object owner, string name) where T : class =>
        PrivateField(owner, name).GetValue(owner) as T
        ?? throw new InvalidOperationException("Pinned differential field has unexpected type: " + name);
    private static T? FieldOrNull<T>(object owner, string name) where T : class =>
        PrivateField(owner, name).GetValue(owner) as T;
    private static Dictionary<string, double> Numbers(object sampler) =>
        Field<Dictionary<string, double>>(Field<object>(sampler, "_parameters"), "_numbers");
    private static double[][] Sites(object sampler, Vector2I cell) =>
        (double[][])(sampler.GetType().GetMethod("Sites", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Pinned Sites method missing")).Invoke(sampler, new object[] { cell })!;
    private static Vector3[] Planes(object sampler, Vector3I key)
    {
        object?[] args = { key, null };
        bool found = (bool)(sampler.GetType().GetMethod("TryPlanes", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException("Pinned TryPlanes method missing")).Invoke(sampler, args)!;
        if (!found) throw new InvalidOperationException("Expected plane cache entry was missing");
        return (Vector3[])args[1]!;
    }

    private static void PutSites(D dictionary, Vector2I cell, double[][] sites)
    {
        using var payload = new A();
        foreach (var site in sites) { using var value = Variant.From(site); payload.Add(value); }
        using var key = Variant.From(cell); using var data = Variant.From(payload);
        dictionary[key] = data;
    }
    private static void Put(D dictionary, Vector3I cell, Vector3[] planes)
    {
        using var key = Variant.From(cell); using var data = Variant.From(planes);
        dictionary[key] = data;
    }
    private static void Put(D dictionary, Vector2I cell, int owner)
    {
        using var key = Variant.From(cell); using var data = Variant.From(owner);
        dictionary[key] = data;
    }
    private static void Put(D dictionary, Vector2I cell, Vector3 certificate)
    {
        using var key = Variant.From(cell); using var data = Variant.From(certificate);
        dictionary[key] = data;
    }

    private static double[] Values(TerrainConfiguration s) => new[]
    {
        s.island_size, s.island_spacing, s.island_spacing_variation, s.island_size_variation,
        s.island_position_jitter, s.island_coast_irregularity, s.shoreline_detail_size,
        s.shoreline_detail_strength, (double)s.island_octaves, s.land_threshold, s.coast_width,
    };
    private static void Defaults(TerrainConfiguration s, bool flat = false)
    {
        s.island_size = 1388.89; s.island_spacing = 250; s.island_spacing_variation = .75;
        s.island_size_variation = .65; s.island_position_jitter = 1;
        s.island_coast_irregularity = flat ? 0 : .3; s.shoreline_detail_size = 350;
        s.shoreline_detail_strength = flat ? 0 : 90; s.island_octaves = 4;
        s.land_threshold = .4; s.coast_width = .13;
    }

    private sealed class Pair : IDisposable
    {
        internal readonly TerrainConfiguration Saved;
        internal readonly TerrainConfiguration Settings;
        internal readonly TerrainIslands Actual;
        internal readonly TerrainIslandsD222Reference Expected;
        private readonly FastNoiseLite continent;
        private readonly FastNoiseLite shoreline;
        private readonly A nativePins = new();
        private readonly List<GodotObject> owned = new();
        private bool disposed;

        internal Pair()
        {
            Saved = TerrainSavedConfiguration.Load<TerrainConfiguration>("res://config/world/terrain_settings.tres");
            Settings = Own((TerrainConfiguration)Saved.Duplicate());
            continent = Own(new FastNoiseLite()); shoreline = Own(new FastNoiseLite());
            Actual = Own(new TerrainIslands()); Expected = Own(new TerrainIslandsD222Reference());
            foreach (object sampler in new object[] { Actual, Expected })
            {
                var hash = Own(Field<TerrainRegions>(sampler, "_hash"));
                Own(hash.warp_large); Own(hash.warp_small);
            }
        }

        private T Own<T>(T value) where T : GodotObject
        {
            if (owned.Any(v => ReferenceEquals(v, value))) return value;
            owned.Add(value);
            using var variant = Variant.From((GodotObject)value);
            nativePins.Add(variant);
            return value;
        }

        internal void Configure(long seed, bool coherentNoise = true)
        {
            Setup(continent, unchecked(seed + 1327), coherentNoise ? 3 / Math.Max(Settings.island_size, 1) : .001,
                coherentNoise ? Settings.island_octaves : 4, .52);
            Setup(shoreline, unchecked(seed + 1429), coherentNoise ? 1 / Math.Max(Settings.shoreline_detail_size, 50) : .003, 3, .45);
            Actual.configure(Settings, seed, continent, shoreline);
            Expected.configure(Settings, seed, continent, shoreline);
        }

        private static void Setup(FastNoiseLite noise, long seed, double frequency, int octaves, double gain)
        {
            noise.Seed = unchecked((int)seed); noise.NoiseType = FastNoiseLite.NoiseTypeEnum.SimplexSmooth;
            noise.Frequency = (float)frequency; noise.FractalType = FastNoiseLite.FractalTypeEnum.Fbm;
            noise.FractalOctaves = octaves; noise.FractalGain = (float)gain;
        }

        internal D[] Mirrors(bool reference) => reference
            ? new[] { Expected.sites_cache, Expected.plane_cache, Expected.owner_cache, Expected.coast_certificates }
            : new[] { Actual.sites_cache, Actual.plane_cache, Actual.owner_cache, Actual.coast_certificates };

        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            // These exact outer mirror wrappers belong only to this fixture. Escaped handles
            // are used through the assertions above; no mirror escapes in Measurements.
            foreach (object sampler in new object[] { Actual, Expected })
                foreach (string name in MirrorFields)
                {
                    var mirror = FieldOrNull<D>(sampler, name);
                    if (mirror is null) continue;
                    PrivateField(sampler, name).SetValue(sampler, null);
                    mirror.Clear(); mirror.Dispose();
                }
            Actual.settings = null!; Actual.continent = null!; Actual.shoreline = null!;
            Expected.settings = null!; Expected.continent = null!; Expected.shoreline = null!;
            nativePins.Clear(); nativePins.Dispose();
            for (int i = owned.Count - 1; i >= 0; i--) owned[i].Dispose();
            owned.Clear();
            // Saved and its shallowly shared configuration/texture children are borrowed.
            // The empty typed arrays created inside TerrainRegions are left to their normal
            // managed lifetime; this fixture does not claim zero temporary native wrappers.
        }
    }

    private sealed class Checks : IDisposable
    {
        private readonly Action<bool, string> require;
        private readonly IncrementalHash actualHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        private readonly IncrementalHash expectedHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        private int checks, cases, doubles, floats, masks, mirrors, exceptions;
        internal Checks(Action<bool, string> require) { this.require = require; }
        internal void Phase(string phase) { Measurements["phase"] = phase; }
        internal void Require(bool condition, string message)
        {
            Measurements["checks"] = ++checks;
            require(condition, "Island invariant differential: " + message);
        }
        internal void Double(double actual, double expected, string label)
        {
            long a = BitConverter.DoubleToInt64Bits(actual), b = BitConverter.DoubleToInt64Bits(expected);
            Span<byte> bytes = stackalloc byte[8];
            BinaryPrimitives.WriteInt64LittleEndian(bytes, a); actualHash.AppendData(bytes);
            BinaryPrimitives.WriteInt64LittleEndian(bytes, b); expectedHash.AppendData(bytes);
            doubles++;
            Require(a == b, label + " double bits");
        }
        private void Float(float actual, float expected, string label)
        {
            int a = BitConverter.SingleToInt32Bits(actual), b = BitConverter.SingleToInt32Bits(expected);
            Span<byte> bytes = stackalloc byte[4];
            BinaryPrimitives.WriteInt32LittleEndian(bytes, a); actualHash.AppendData(bytes);
            BinaryPrimitives.WriteInt32LittleEndian(bytes, b); expectedHash.AppendData(bytes);
            floats++;
            Require(a == b, label + " float bits");
        }
        internal void Doubles(double[] actual, double[] expected, string label)
        {
            Require(actual.Length == expected.Length, label + " component count");
            for (int i = 0; i < actual.Length; i++) Double(actual[i], expected[i], label);
        }
        internal void Sites(double[][] actual, double[][] expected, string label)
        {
            Require(actual.Length == expected.Length, label + " site count");
            for (int i = 0; i < actual.Length; i++) Doubles(actual[i], expected[i], label);
        }
        internal void Vector(Vector3 actual, Vector3 expected, string label)
        { Float(actual.X, expected.X, label); Float(actual.Y, expected.Y, label); Float(actual.Z, expected.Z, label); }
        internal void Vectors(Vector3[] actual, Vector3[] expected, string label)
        {
            Require(actual.Length == expected.Length, label + " plane count");
            for (int i = 0; i < actual.Length; i++) Vector(actual[i], expected[i], label);
        }
        internal void Bytes(byte[] actual, byte[] expected, string label)
        {
            actualHash.AppendData(actual); expectedHash.AppendData(expected);
            mirrors++;
            Require(actual.AsSpan().SequenceEqual(expected), label);
        }
        internal void Mask() { masks++; }
        internal void Case() { Measurements["completed_cases"] = ++cases; }
        internal void Exception(Action actual, Action expected, Type expectedType, string label, string? messageFragment = null)
        {
            static System.Exception? Failure(Action action)
            {
                try { action(); return null; }
                catch (System.Exception e)
                {
                    while (e is TargetInvocationException invocation && invocation.InnerException is not null) e = invocation.InnerException;
                    return e;
                }
            }
            var a = Failure(actual); var b = Failure(expected);
            exceptions++;
            Require(a?.GetType() == expectedType && b?.GetType() == expectedType, label + ": exact original exception type");
            Require(a is not null && b is not null && string.Equals(a.Message, b.Message, StringComparison.Ordinal),
                label + ": exact original exception message");
            if (messageFragment is not null)
                Require(a is not null && a.Message.Contains(messageFragment, StringComparison.Ordinal),
                    label + ": original first missing key");
        }
        internal void Finish()
        {
            string actual = Convert.ToHexString(actualHash.GetHashAndReset());
            string expected = Convert.ToHexString(expectedHash.GetHashAndReset());
            Require(actual == expected, "complete ordered numeric evidence hashes match");
            Measurements["actual_numeric_sha256"] = actual;
            Measurements["reference_numeric_sha256"] = expected;
            Measurements["double_components"] = doubles;
            Measurements["float_components"] = floats;
            Measurements["mask_queries"] = masks;
            Measurements["mirror_byte_comparisons"] = mirrors;
            Measurements["exception_controls"] = exceptions;
        }
        public void Dispose() { actualHash.Dispose(); expectedHash.Dispose(); }
    }
}

using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using PredatorIsle.Caves;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Geological planning contracts independent of navigation metadata.</summary>
internal static class CaveErosionPlanChecks
{
    internal static D Measurements { get; private set; } = new();

    internal static void Run(Action<bool, string> require)
    {
        int taperProbes = CheckTaper(require);
        int transportProbes = CheckTransport(require);
        var materialMeasurements = CheckMaterials(require);
        var stratigraphy = CaveStratigraphyChecks.Run(require);
        var bounds = new Aabb(new Vector3(0, -1000, 0), new Vector3(1536, 1090, 1536));
        bool Admit(Vector3 a, Vector3 b, float radius, float height) =>
            a.Min(b).Y - height >= -994 && a.Max(b).Y + height <= 88;
        CaveErosionPlan.Plan Build(long seed) => CaveErosionPlan.Build(bounds, seed, 256, Admit);
        long[] seeds = { 73921, 178650, 283379, 388108 };
        var sequential = seeds.Select(Build).ToArray();
        var parallel = new CaveErosionPlan.Plan[seeds.Length];
        Parallel.For(0, seeds.Length, i => parallel[seeds.Length - 1 - i] = Build(seeds[seeds.Length - 1 - i]));
        int witnesses = 0, floors = 0, scalarProbes = 0, axisProbes = 0, exchangeVolumes = 0;
        var cases = new A();
        for (int i = 0; i < sequential.Length; i++)
        {
            var plan = sequential[i]; var other = parallel[i];
            require(plan.Volumes.Count > 0 && plan.Volumes.Count <= 256, "Geological work exceeded its volume bound or produced no fixture geometry");
            require(plan.Remnants.Count <= 96 && plan.MaterialSamples <= 20000, "Geological planning memory is unbounded");
            require(plan.Volumes.SequenceEqual(other.Volumes) && plan.Remnants.SequenceEqual(other.Remnants),
                "Geological geometry changes with concurrent worker scheduling");
            require(plan.Transport == other.Transport, "Historical transport changes with worker scheduling");
            require(plan.Transport.SuppliedWork > 0 && plan.Transport.SpentWork > 0 &&
                plan.Transport.SpentWork <= plan.Transport.SuppliedWork + .001 &&
                plan.Transport.ExpandedCells > 0 && plan.Transport.ExpandedCells <= plan.Volumes.Count,
                "Historical dissolution exceeds finite supplied work or omits its residence phase");
            int exchange=plan.Volumes.Count(v=>v.Exchange);
            require(exchange==plan.Transport.ExchangeVolumes && plan.Transport.ExchangeWork>=0 &&
                plan.Transport.ExchangeWork<=plan.Transport.SpentWork && exchange<=64,
                "Hydraulic exchange accounting exceeded the bounded material budget");
            require(plan.Volumes.Take(plan.Volumes.Count-exchange).All(v=>!v.Exchange) &&
                plan.Volumes.Skip(plan.Volumes.Count-exchange).All(v=>v.Exchange),"Secondary exchange geometry changed primary material-cell identity");
            exchangeVolumes+=exchange;
            foreach (var volume in plan.Volumes.Concat(plan.Remnants))
            {
                require(volume.A.IsFinite() && volume.B.IsFinite() && float.IsFinite(volume.Radius) &&
                    float.IsFinite(volume.Height) && volume.Radius > 0 && volume.Height > 0, "Non-finite geological primitive");
            }
            foreach (var volume in plan.Volumes)
            {
                require(Admit(volume.A, volume.B, volume.Radius, volume.Height), "Published erosion bypassed terrain/depth admission");
                require(!volume.Shape.Enabled && volume.Shape.BedNormal == Vector3.Zero && volume.Shape.FaultNormal == Vector3.Zero &&
                    volume.Shape.Limits == Vector4.Zero, "New geology retained material in a moving hydraulic frame instead of the shared world field");
                require(volume.Shape.Aperture.IsFinite() && volume.Shape.Aperture.X >= .35f && volume.Shape.Aperture.Y >= .35f &&
                    Math.Max(volume.Shape.Aperture.X, volume.Shape.Aperture.Y) == 1, "Invalid hydraulic aperture variation");
                require(volume.Distance(volume.A) < -.25 && volume.Distance(volume.Center) < -.25 &&
                    volume.Distance(volume.B) < -.25, "Hydraulic envelope blocks its own inlet or axis");
                var envelope = volume with { Shape = default };
                for (int probe = 0; probe < 8; probe++)
                {
                    var point = volume.Center + new Vector3((probe & 1) == 0 ? -.9f : .9f,
                        (probe & 2) == 0 ? -.9f : .9f, (probe & 4) == 0 ? -.9f : .9f) *
                        new Vector3(volume.Radius, volume.Height, volume.Radius);
                    require(volume.Distance(point) >= envelope.Distance(point),
                        "Hydraulic taper expands air outside its admitted geometric envelope");
                }
            }
            // CSG is a material operation, not a traversal-order operation.
            var permuted = new CaveErosionPlan.Plan(plan.Volumes.Reverse().ToList(), plan.Remnants.Reverse().ToList(),
                plan.MaterialSamples, plan.RejectedVolumes, plan.BudgetReached, materialSeed: plan.MaterialSeed);
            var eroded = new CaveErosionPlan.Plan(plan.Volumes.ToList(), new(),
                plan.MaterialSamples, plan.RejectedVolumes, plan.BudgetReached, materialSeed: plan.MaterialSeed);
            require(eroded.ComponentCount <= 8, "Hydraulic front continuity was lost between admitted material cells");
            foreach (var volume in plan.Volumes)
            {
                int count = Math.Max(1, (int)Math.Ceiling(volume.A.DistanceTo(volume.B) / 1.2f));
                for (int probe = 0; probe <= count; probe++)
                {
                    var point = volume.A.Lerp(volume.B, probe / (float)count);
                    require(eroded.SignedDistance(point) < -1.2,
                        "An admitted hydraulic front crosses resistant world material or loses its continuous open axis");
                    axisProbes++;
                }
            }
            foreach (var remnant in plan.Remnants)
            {
                require(eroded.SignedDistance(remnant.A) >= 2.9 && eroded.SignedDistance(remnant.B) >= 2.9,
                    "Retained geological material is not attached to enclosing rock at both ends");
                foreach (var point in new[] { remnant.A, remnant.Center, remnant.B })
                    require(plan.SignedDistance(point) >= eroded.SignedDistance(point),
                        "Retained material introduced air outside the admitted erosion envelope");
            }
            for (int volumeIndex = 0; volumeIndex < plan.Volumes.Count; volumeIndex++)
            {
                var volume = plan.Volumes[volumeIndex];
                foreach (int neighbor in plan.Neighbors(volumeIndex))
                {
                    require(neighbor >= 0 && neighbor < plan.Volumes.Count && neighbor != volumeIndex,
                        "Invalid geometry-derived adjacency");
                    require(plan.Neighbors(neighbor).Contains(volumeIndex), "Geological overlap adjacency is asymmetric");
                    require(plan.ComponentOf(volumeIndex) == plan.ComponentOf(neighbor), "Connected geometric volumes have different component labels");
                    require(plan.TryOverlap(volumeIndex, neighbor, out var witness) && plan.SignedDistance(witness) < -1,
                        "Geological connection has no measured open-space witness");
                    witnesses++;
                }
                for (int p = 0; p < 4; p++)
                {
                    var point = volume.Center + new Vector3(p - 1.5f, .7f - p * .4f, p * .6f - .9f) * volume.Radius;
                    double a = plan.SignedDistance(point), b = permuted.SignedDistance(point);
                    require(double.IsFinite(a) && a == b && a == other.SignedDistance(point),
                        "Geological CSG changes with primitive order or generation schedule");
                    scalarProbes++;
                }
                if (volumeIndex % 16 != 0) continue;
                var xz = new Vector2(volume.Center.X, volume.Center.Z);
                if (!plan.TryFloor(xz, -1000, 90, 8, out var floor)) continue;
                require(plan.SignedDistance(floor - Vector3.Up * .04f) >= 0 &&
                    plan.SignedDistance(floor + Vector3.Up * .04f) < 0, "Geological floor query lacks supporting rock");
                for (int p = 1; p <= 8; p++)
                    require(plan.SignedDistance(floor + Vector3.Up * p) < 0, "Geological floor query claims blocked headroom");
                floors++;
            }
            cases.Add(new D { ["seed"] = seeds[i], ["volumes"] = plan.Volumes.Count,
                ["retained_rock_volumes"] = plan.Remnants.Count, ["geometric_components"] = plan.ComponentCount,
                ["material_samples"] = plan.MaterialSamples, ["budget_reached"] = plan.BudgetReached,
                ["hydraulic_sources"] = plan.Transport.Sources, ["maximum_material_front_generation"] = plan.Transport.MaximumGeneration,
                ["residence_expanded_cells"] = plan.Transport.ExpandedCells, ["hydraulic_exchange_volumes"] = exchange, ["hydraulic_exchange_work"] = plan.Transport.ExchangeWork, ["supplied_erosion_work"] = plan.Transport.SuppliedWork,
                ["spent_erosion_work"] = plan.Transport.SpentWork, ["mean_source_radius"] = plan.Transport.MeanSourceRadius,
                ["mean_transported_radius"] = plan.Transport.MeanTransportedRadius });
        }
        require(exchangeVolumes>0,"Fixed aquifers produced no secondary hydraulic exchange geometry");
        require(witnesses > 0 && floors > 0, "Geological fixtures supplied no actual overlap or supported floor samples");
        require(sequential.Skip(1).Any(p => !p.Volumes.SequenceEqual(sequential[0].Volumes)), "Independent seeds produced identical geology");
        var closed = CaveErosionPlan.Build(bounds, seeds[0], 256, (_, _, _, _) => false);
        require(closed.Volumes.Count == 0 && closed.Remnants.Count == 0, "Rejected terrain still emitted cave geometry");
        foreach (var invalid in new[] { new Aabb(Vector3.Zero, Vector3.Zero),
                     new Aabb(Vector3.Zero, new Vector3(float.NaN, 100, 100)),
                     new Aabb(Vector3.Zero, new Vector3(10000000, 100, 100)) })
            require(CaveErosionPlan.Build(invalid, seeds[0], 256, Admit).Volumes.Count == 0,
                "Invalid/unbounded formation envelope was accepted");
        var surfaceColumns = new HashSet<Vector2>();
        int surfaceCalls = 0;
        var localSurface = CaveErosionPlan.Build(bounds, seeds[0], 256, Admit, point =>
        {
            surfaceCalls++;
            require(surfaceColumns.Add(point), "Local recharge resampled a source column for every vertical stratum");
            return bounds.End.Y;
        });
        require(surfaceCalls > 0 && surfaceCalls <= 128 &&
            localSurface.Volumes.SequenceEqual(sequential[0].Volumes) && localSurface.Remnants.SequenceEqual(sequential[0].Remnants),
            "A constant local terrain changes formation or exceeds the bounded recharge sampling budget");
        require(CaveErosionPlan.Build(bounds, seeds[0], 256, Admit, _ => double.NaN).Volumes.Count == 0,
            "Unknown local terrain silently fabricates recharge sources");
        Measurements = new D { ["schema"] = "geological-plan-contracts-v5", ["cases"] = cases,
            ["world_stratigraphy"] = stratigraphy, ["hydraulic_exchange_volumes"] = exchangeVolumes, ["continuous_hydraulic_axis_samples"] = axisProbes,
            ["cached_local_surface_columns"] = surfaceCalls,
            ["open_overlap_witnesses"] = witnesses, ["supported_floor_samples"] = floors,
            ["order_independent_scalar_samples"] = scalarProbes, ["analytical_taper_reference_samples"] = taperProbes,
            ["material_contrast"] = materialMeasurements, ["transport_response_samples"] = transportProbes };
    }

    private static int CheckTransport(Action<bool, string> require)
    {
        double pressure = 1;
        for (int hop = 0; hop < 32; hop++)
            pressure = CaveErosionPlan.TransportPressure(pressure, .6, 1, 0);
        require(pressure > .5 && pressure < .9,
            "An ordinary connected aquifer either loses all head after a few cells or has no dissipative loss");
        require(CaveErosionPlan.TransportPressure(.8, .8, 1, 0) > CaveErosionPlan.TransportPressure(.8, .2, 1, 0) &&
            CaveErosionPlan.TransportPressure(.8, .6, 1, -.1) < CaveErosionPlan.TransportPressure(.8, .6, 1, .1),
            "Permeability or world-space hydraulic head opposes the expected transport response");
        int probes = 0;
        foreach (long seed in new long[] { 73921, 178650, 283379, 388108 })
        for (int i = 0; i < 128; i++)
        {
            var point = new Vector3((float)CaveGeology.Hash(i, 17, 3, seed) * 1536,
                (float)CaveGeology.Hash(i, 19, 7, seed) * 1090 - 1000,
                (float)CaveGeology.Hash(i, 23, 11, seed) * 1536);
            var rock = CaveGeology.At(point, seed);
            var source = CaveErosionPlan.ApertureResponse(rock, 1);
            var downstream = CaveErosionPlan.ApertureResponse(rock, .4);
            require(source.Size.X >= downstream.Size.X && source.Size.Y >= downstream.Size.Y &&
                source.Size.X / downstream.Size.X < 1.18 && source.Size.Y / downstream.Size.Y < 1.18,
                "Identical material has a privileged source cavern and a pressure-collapsed downstream tube");
            probes++;
        }
        return probes;
    }

    private static D CheckMaterials(Action<bool, string> require)
    {
        int soft = 0, cemented = 0, gentle = 0, steep = 0, count = 0;
        double softHardness = 0, hardHardness = 0, softSolubility = 0, hardSolubility = 0;
        foreach (long seed in new long[] { 73921, 178650, 283379, 388108 })
        for (int index = 0; index < 512; index++)
        {
            var point = new Vector3((float)(CaveGeology.Hash(index, 1, 2, seed) - .5) * 12288,
                (float)CaveGeology.Hash(index, 3, 5, seed) * 1090 - 1000,
                (float)(CaveGeology.Hash(index, 7, 11, seed) - .5) * 12288);
            var rock = CaveGeology.At(point, seed);
            require(rock.Grain.IsFinite() && Math.Abs(rock.Grain.LengthSquared() - 1) < .00001 &&
                rock.BedNormal.Y >= 0 && rock.Hardness is >= 0 and <= 1 && rock.Density is >= 0 and <= 1 &&
                rock.Solubility is >= 0 and <= 1 && rock.Cementation is >= 0 and <= 1 &&
                rock.Permeability is >= .025 and <= 1, "Invalid material mixture or permeability tensor");
            var nearby = CaveGeology.At(point + new Vector3(.1f, -.1f, .1f), seed);
            require(Math.Abs(rock.Hardness - nearby.Hardness) < .06 && Math.Abs(rock.Solubility - nearby.Solubility) < .06,
                "Folded material composition changes discontinuously in world coordinates");
            if (rock.Cementation < .03) { soft++; softHardness += rock.Hardness; softSolubility += rock.Solubility; }
            if (rock.Cementation > .3) { cemented++; hardHardness += rock.Hardness; hardSolubility += rock.Solubility; }
            if (Math.Abs(rock.Grain.Y) < .3) gentle++;
            if (Math.Abs(rock.Grain.Y) > .65) steep++;
            count++;
        }
        require(soft > 100 && cemented > 100 && hardHardness / cemented > softHardness / soft + .12 &&
            hardSolubility / cemented < softSolubility / soft - .12,
            "Folded beds do not preserve a meaningful resistant/soluble material contrast");
        require(gentle > count / 20 && steep > count / 20,
            "Historical permeability forcing lost either bed-parallel or steep-fault transport");
        return new D { ["samples"] = count, ["soluble_host_samples"] = soft, ["cemented_bed_samples"] = cemented,
            ["mean_host_hardness"] = softHardness / soft, ["mean_bed_hardness"] = hardHardness / cemented,
            ["mean_host_solubility"] = softSolubility / soft, ["mean_bed_solubility"] = hardSolubility / cemented,
            ["gentle_transport_samples"] = gentle, ["steep_transport_samples"] = steep };
    }

    private static int CheckTaper(Action<bool, string> require)
    {
        int probes = 0;
        var apertures = new[] { new Vector2(1, .35f), new Vector2(.35f, 1),
            new Vector2(.7f, 1), new Vector2(1, .7f), Vector2.One, Vector2.Zero };
        var axes = new[] { Vector3.Zero, new Vector3(.1f, .2f, .1f), new Vector3(.5f, 0, 0),
            new Vector3(2, 1, 3), new Vector3(12, -3, 5) };
        foreach (var aperture in apertures)
        foreach (var axis in axes)
        {
            var shape = new CaveErosionPlan.CrossSection(default, default, default, aperture);
            var material = shape with { BedNormal = Vector3.Up, FaultNormal = Vector3.Right,
                Limits = new Vector4(.4f, .55f, .6f, .7f) };
            var reverse = material with { Aperture = new Vector2(aperture.Y, aperture.X) };
            double start = aperture.X > 0 ? aperture.X : 1, end = aperture.Y > 0 ? aperture.Y : 1;
            for (int probe = 0; probe < 48; probe++)
            {
                var point = axis * (float)CaveGeology.Hash(probe, 0, 0, 1193) + new Vector3(
                    (float)(CaveGeology.Hash(probe, 1, 0, 1193) - .5),
                    (float)(CaveGeology.Hash(probe, 2, 0, 1193) - .5),
                    (float)(CaveGeology.Hash(probe, 3, 0, 1193) - .5)) * 4;
                double At(double t)
                {
                    double x = point.X - axis.X * t, y = point.Y - axis.Y * t, z = point.Z - axis.Z * t;
                    return Math.Sqrt(x * x + y * y + z * z) - (start + (end - start) * t);
                }
                // Independent convex one-dimensional search, including the
                // endpoint-containing case and zero-length hydraulic fronts.
                double low = 0, high = 1;
                for (int iteration = 0; iteration < 64; iteration++)
                {
                    double a = low + (high - low) / 3, b = high - (high - low) / 3;
                    if (At(a) < At(b)) high = b; else low = a;
                }
                double reference = Math.Min(Math.Min(At(0), At(1)), At((low + high) * .5)) * 12;
                double actual = shape.Distance(point, axis, 12);
                require(Math.Abs(actual - reference) < .0002,
                    "Hydraulic taper differs from independent continuous-envelope minimization");
                double clipped = material.Distance(point, axis, 12);
                require(clipped + .000001 >= actual, "Material retention expanded the hydraulic envelope");
                require(Math.Abs(clipped - reverse.Distance(point - axis, -axis, 12)) < .0002,
                    "Hydraulic taper changes when endpoint order is reversed");
                var delta = new Vector3(.017f, .013f, -.011f);
                require(Math.Abs(material.Distance(point + delta, axis, 12) - clipped) <= delta.Length() * 12 + .0002,
                    "Hydraulic taper/material profile violates its conservative distance bound");
                probes++;
            }
        }
        return probes;
    }
}

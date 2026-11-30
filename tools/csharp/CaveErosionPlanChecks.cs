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
        var bounds = new Aabb(new Vector3(0, -1000, 0), new Vector3(1536, 1090, 1536));
        bool Admit(Vector3 a, Vector3 b, float radius, float height) =>
            a.Min(b).Y - height >= -994 && a.Max(b).Y + height <= 88;
        CaveErosionPlan.Plan Build(long seed) => CaveErosionPlan.Build(bounds, seed, 256, Admit);
        long[] seeds = { 73921, 178650, 283379, 388108 };
        var sequential = seeds.Select(Build).ToArray();
        var parallel = new CaveErosionPlan.Plan[seeds.Length];
        Parallel.For(0, seeds.Length, i => parallel[seeds.Length - 1 - i] = Build(seeds[seeds.Length - 1 - i]));
        int witnesses = 0, floors = 0, scalarProbes = 0;
        var cases = new A();
        for (int i = 0; i < sequential.Length; i++)
        {
            var plan = sequential[i]; var other = parallel[i];
            require(plan.Volumes.Count > 0 && plan.Volumes.Count <= 256, "Geological work exceeded its volume bound or produced no fixture geometry");
            require(plan.Remnants.Count <= 96 && plan.MaterialSamples <= 20000, "Geological planning memory is unbounded");
            require(plan.Volumes.SequenceEqual(other.Volumes) && plan.Remnants.SequenceEqual(other.Remnants),
                "Geological geometry changes with concurrent worker scheduling");
            foreach (var volume in plan.Volumes.Concat(plan.Remnants))
            {
                require(volume.A.IsFinite() && volume.B.IsFinite() && float.IsFinite(volume.Radius) &&
                    float.IsFinite(volume.Height) && volume.Radius > 0 && volume.Height > 0, "Non-finite geological primitive");
            }
            foreach (var volume in plan.Volumes)
            {
                require(Admit(volume.A, volume.B, volume.Radius, volume.Height), "Published erosion bypassed terrain/depth admission");
                require(volume.Shape.Enabled && volume.Shape.BedNormal.IsFinite() && volume.Shape.FaultNormal.IsFinite() &&
                    volume.Shape.BedNormal.Y >= 0 && volume.Shape.Limits.IsFinite() && Math.Abs(volume.Shape.BedNormal.LengthSquared() - 1) < .00001 &&
                    Math.Abs(volume.Shape.FaultNormal.LengthSquared() - 1) < .00001, "Invalid material-face profile");
                require(volume.Distance(volume.A) < -.25 && volume.Distance(volume.Center) < -.25 &&
                    volume.Distance(volume.B) < -.25, "Material-face constraints block their hydraulic inlet or axis");
                var envelope = volume with { Shape = default };
                for (int probe = 0; probe < 8; probe++)
                {
                    var point = volume.Center + new Vector3((probe & 1) == 0 ? -.9f : .9f,
                        (probe & 2) == 0 ? -.9f : .9f, (probe & 4) == 0 ? -.9f : .9f) *
                        new Vector3(volume.Radius, volume.Height, volume.Radius);
                    require(volume.Distance(point) >= envelope.Distance(point),
                        "Material-face constraints expand air outside the admitted geometric envelope");
                }
            }
            // CSG is a material operation, not a traversal-order operation.
            var permuted = new CaveErosionPlan.Plan(plan.Volumes.Reverse().ToList(), plan.Remnants.Reverse().ToList(),
                plan.MaterialSamples, plan.RejectedVolumes, plan.BudgetReached);
            var eroded = new CaveErosionPlan.Plan(plan.Volumes.ToList(), new(),
                plan.MaterialSamples, plan.RejectedVolumes, plan.BudgetReached);
            require(eroded.ComponentCount <= 8, "Hydraulic front continuity was lost between admitted material cells");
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
                ["material_samples"] = plan.MaterialSamples, ["budget_reached"] = plan.BudgetReached });
        }
        require(witnesses > 0 && floors > 0, "Geological fixtures supplied no actual overlap or supported floor samples");
        require(sequential.Skip(1).Any(p => !p.Volumes.SequenceEqual(sequential[0].Volumes)), "Independent seeds produced identical geology");
        var closed = CaveErosionPlan.Build(bounds, seeds[0], 256, (_, _, _, _) => false);
        require(closed.Volumes.Count == 0 && closed.Remnants.Count == 0, "Rejected terrain still emitted cave geometry");
        foreach (var invalid in new[] { new Aabb(Vector3.Zero, Vector3.Zero),
                     new Aabb(Vector3.Zero, new Vector3(float.NaN, 100, 100)),
                     new Aabb(Vector3.Zero, new Vector3(10000000, 100, 100)) })
            require(CaveErosionPlan.Build(invalid, seeds[0], 256, Admit).Volumes.Count == 0,
                "Invalid/unbounded formation envelope was accepted");
        Measurements = new D { ["schema"] = "geological-plan-contracts-v2", ["cases"] = cases,
            ["open_overlap_witnesses"] = witnesses, ["supported_floor_samples"] = floors,
            ["order_independent_scalar_samples"] = scalarProbes };
    }
}

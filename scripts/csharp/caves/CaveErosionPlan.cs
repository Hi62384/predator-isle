using Godot;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;

namespace PredatorIsle.Caves;

/// <summary>
/// Bounded invasion and dissolution of three-dimensional rock. A source floods
/// permeable neighbouring material; each admitted volume describes material
/// removed by that process. Navigation is derived later from the final CSG.
/// No room, route, entrance or walking grade is an input to this plan.
/// </summary>
internal static class CaveErosionPlan
{
    internal const float CellSize = 56;
    internal const int MaximumVolumes = 768;
    private const int MaximumSources = 8;

    internal readonly record struct TransportReport(int Sources, int MaximumGeneration,
        int ExpandedCells, double SuppliedWork, double SpentWork,
        double MeanSourceRadius, double MeanTransportedRadius,
        int ExchangeVolumes = 0, double ExchangeWork = 0);

    /// <summary>
    /// Tapered hydraulic aperture with optional local profile constraints for
    /// persisted/fixture geometry. New geological formation leaves those local
    /// planes disabled: CaveStratigraphy retains the actual world material.
    /// Limits, when enabled, are (+bed, -bed, +fault, -fault).
    /// </summary>
    internal readonly record struct CrossSection(Vector3 BedNormal, Vector3 FaultNormal, Vector4 Limits,
        Vector2 Aperture = default)
    {
        internal const float BevelMetres = 2;
        internal bool Enabled => BedNormal.LengthSquared() > .5f;

        /// <summary>
        /// Hydraulic aperture varies along the material front. This is the
        /// exact minimum distance to the continuous family of metric spheres,
        /// not a few disconnected balls or a uniform-radius connecting tube.
        /// Material planes use the ordinary non-expansive axis projection:
        /// taking their maximum with this envelope remains 1-Lipschitz.
        /// </summary>
        internal double Distance(Vector3 offset, Vector3 axis, float metreScale)
        {
            float lengthSquared = axis.LengthSquared();
            float projection = offset.Dot(axis) / Math.Max(lengthSquared, .000001f);
            var residual = offset - axis * Math.Clamp(projection, 0, 1);
            float start = Aperture.X > 0 ? Aperture.X : 1;
            float end = Aperture.Y > 0 ? Aperture.Y : 1;
            float delta = end - start;
            double envelope;
            if (Math.Abs(delta) < .000001f)
                envelope = (residual.Length() - (double)start) * metreScale;
            else if (lengthSquared <= delta * delta + .000001f)
                envelope = Math.Min(offset.Length() - (double)start, (offset - axis).Length() - (double)end) * metreScale;
            else
            {
                float radial = (offset - axis * projection).Length();
                float optimum = Math.Clamp(projection + radial * delta /
                    MathF.Sqrt(lengthSquared * (lengthSquared - delta * delta)), 0, 1);
                envelope = ((offset - axis * optimum).Length() - (double)(start + delta * optimum)) * metreScale;
            }
            return Apply(residual, envelope, metreScale);
        }

        internal double Apply(Vector3 residual, double distance, float scale)
        {
            if (!Enabled) return distance;
            float bed = residual.Dot(BedNormal), fault = residual.Dot(FaultNormal);
            distance = SmoothMaximum(distance, (bed - Limits.X) * scale);
            distance = SmoothMaximum(distance, (-bed - Limits.Y) * scale);
            distance = SmoothMaximum(distance, (fault - Limits.Z) * scale);
            return SmoothMaximum(distance, (-fault - Limits.W) * scale);
        }
        private static double SmoothMaximum(double a, double b)
        {
            double h = Math.Max(BevelMetres - Math.Abs(a - b), 0) / BevelMetres;
            return Math.Max(a, b) + h * h * BevelMetres * .25;
        }
    }

    internal readonly record struct Volume(Vector3 A, Vector3 B, float Radius, float Height,
        Vector3I Cell, double Erosion, CrossSection Shape = default, bool Exchange = false)
    {
        internal Vector3 Center => (A + B) * .5f;
        internal Aabb Bounds => new(A.Min(B) - new Vector3(Radius, Height, Radius),
            A.Max(B) - A.Min(B) + new Vector3(Radius, Height, Radius) * 2);
        internal Vector3 ClosestAxisPoint(Vector3 point)
        {
            var scale = new Vector3(Radius, Height, Radius);
            var offset = (point - A) / scale; var axis = (B - A) / scale;
            float t = Math.Clamp(offset.Dot(axis) / Math.Max(axis.LengthSquared(), .000001f), 0, 1);
            return A.Lerp(B, t);
        }
        internal double Distance(Vector3 point)
        {
            var scale = new Vector3(Radius, Height, Radius);
            var offset = (point - A) / scale;
            var axis = (B - A) / scale;
            return Shape.Distance(offset, axis, Math.Min(Radius, Height));
        }
    }

    /// <summary>
    /// Arrays and spatial indexes are private after construction. Geometric
    /// neighbours are measured after subtraction, never used to carve routes.
    /// SignedDistance includes the same world material as formation and the
    /// undeformed analytical CSG. Final traversal must still be checked against
    /// the compiled deformed field and collision.
    /// </summary>
    internal sealed class Plan
    {
        private const float BinSize = 112;
        private readonly Volume[] volumes, remnants;
        private readonly Dictionary<Vector3I, int[]> voidBins, rockBins;
        private readonly int[][] neighbors;
        private readonly int[] components;
        private readonly Dictionary<(int, int), Vector3> overlaps = new();
        internal IReadOnlyList<Volume> Volumes { get; }
        internal IReadOnlyList<Volume> Remnants { get; }
        internal int ComponentCount { get; private set; }
        internal int MaterialSamples { get; }
        internal int RejectedVolumes { get; }
        internal bool BudgetReached { get; }
        internal TransportReport Transport { get; }
        internal long? MaterialSeed { get; }

        internal Plan(List<Volume> voids, List<Volume> solids, int materialSamples, int rejected,
            bool capped, bool connectivity = true, TransportReport transport = default, long? materialSeed = null)
        {
            volumes = voids.ToArray(); remnants = solids.ToArray();
            Volumes = new ReadOnlyCollection<Volume>(volumes);
            Remnants = new ReadOnlyCollection<Volume>(remnants);
            MaterialSamples = materialSamples; RejectedVolumes = rejected; BudgetReached = capped;
            Transport = transport; MaterialSeed = materialSeed;
            voidBins = Index(volumes); rockBins = Index(remnants);
            neighbors = new int[volumes.Length][]; components = new int[volumes.Length];
            if (connectivity) BuildConnectivity();
        }

        private static Vector3I Bin(Vector3 p) => new((int)Math.Floor(p.X / BinSize),
            (int)Math.Floor(p.Y / BinSize), (int)Math.Floor(p.Z / BinSize));

        private static Dictionary<Vector3I, int[]> Index(Volume[] source)
        {
            var temporary = new Dictionary<Vector3I, List<int>>();
            for (int i = 0; i < source.Length; i++)
            {
                var box = source[i].Bounds.Grow(4);
                var first = Bin(box.Position); var last = Bin(box.End);
                for (int z = first.Z; z <= last.Z; z++)
                for (int y = first.Y; y <= last.Y; y++)
                for (int x = first.X; x <= last.X; x++)
                {
                    var key = new Vector3I(x, y, z);
                    if (!temporary.TryGetValue(key, out var list)) temporary.Add(key, list = new());
                    list.Add(i);
                }
            }
            return temporary.ToDictionary(pair => pair.Key, pair => pair.Value.ToArray());
        }

        internal double SignedDistance(Vector3 point)
        {
            if (!point.IsFinite()) return 4;
            var key = Bin(point);
            if (!voidBins.TryGetValue(key, out var open)) return 4;
            double distance = 4;
            foreach (int index in open) distance = Math.Min(distance, volumes[index].Distance(point));
            if (distance >= 4) return distance;
            if (MaterialSeed.HasValue)
                distance = Math.Max(distance, CaveStratigraphy.RetainedDistance(point, CaveStratigraphy.FoldSeed(MaterialSeed.Value)));
            if (!rockBins.TryGetValue(key, out var solid)) return distance;
            foreach (int index in solid) distance = Math.Max(distance, -remnants[index].Distance(point));
            return distance;
        }

        internal ReadOnlySpan<int> Neighbors(int volume) => neighbors[volume];
        internal int ComponentOf(int volume) => components[volume];
        internal bool TryOverlap(int first, int second, out Vector3 point) =>
            overlaps.TryGetValue(first < second ? (first, second) : (second, first), out point);

        private void BuildConnectivity()
        {
            var links = new List<int>[volumes.Length];
            for (int i = 0; i < links.Length; i++) links[i] = new();
            var examined = new HashSet<(int, int)>();
            foreach (var bucket in voidBins.OrderBy(pair => pair.Key.X).ThenBy(pair => pair.Key.Y).ThenBy(pair => pair.Key.Z))
            {
                CaveJobCancellation.Checkpoint();
                var entries = bucket.Value;
                for (int a = 0; a < entries.Length; a++)
                for (int b = a + 1; b < entries.Length; b++)
                {
                    int first = entries[a], second = entries[b];
                    if (!examined.Add((first, second))) continue;
                    if (!volumes[first].Bounds.Intersects(volumes[second].Bounds)) continue;
                    if (!MeasureOverlap(first, second, out var overlap)) continue;
                    links[first].Add(second); links[second].Add(first);
                    overlaps.Add((first, second), overlap);
                }
            }
            Array.Fill(components, -1);
            var pending = new Queue<int>();
            for (int i = 0; i < volumes.Length; i++)
            {
                links[i].Sort(); neighbors[i] = links[i].ToArray();
                if (components[i] >= 0) continue;
                int component = ComponentCount++;
                components[i] = component; pending.Enqueue(i);
                while (pending.TryDequeue(out int current))
                    foreach (int next in links[current])
                        if (components[next] < 0) { components[next] = component; pending.Enqueue(next); }
            }
        }

        private bool MeasureOverlap(int first, int second, out Vector3 overlap)
        {
            var a = volumes[first]; var b = volumes[second];
            // Hydraulic fronts meet near their actual inlet/end faces, often
            // far from the line joining sweep midpoints. Checking only that
            // midpoint line falsely fragments curved narrow conduits.
            ReadOnlySpan<Vector3> endpoints = stackalloc Vector3[] { a.A, a.B, b.A, b.B };
            foreach (var point in endpoints)
                if (Math.Max(a.Distance(point), b.Distance(point)) < -1.25 && SignedDistance(point) < -1.25)
                { overlap = point; return true; }
            var direction = b.Center - a.Center;
            var side = direction.Cross(Vector3.Up).Normalized();
            if (side.LengthSquared() < .1f) side = Vector3.Right;
            float reach = Math.Min(Math.Min(a.Radius, b.Radius), Math.Min(a.Height, b.Height)) * .35f;
            ReadOnlySpan<Vector3> offsets = stackalloc Vector3[] { Vector3.Zero, side * reach, -side * reach,
                Vector3.Up * reach, Vector3.Down * reach };
            foreach (var offset in offsets)
                for (int step = 0; step <= 8; step++)
                {
                    var point = a.Center.Lerp(b.Center, step / 8f) + offset;
                    if (Math.Max(a.Distance(point), b.Distance(point)) > -1.25 || SignedDistance(point) > -1.25) continue;
                    overlap = point; return true;
                }
            overlap = default; return false;
        }

        internal bool TryFloor(Vector2 xz, float lowY, float highY, float headroom, out Vector3 floor)
        {
            floor = default;
            if (!xz.IsFinite() || !float.IsFinite(lowY) || !float.IsFinite(highY) ||
                !float.IsFinite(headroom) || headroom <= 0 || highY - lowY < headroom ||
                Math.Abs(lowY) > 100000 || Math.Abs(highY) > 100000 || highY - lowY > 20000) return false;
            float step = Math.Clamp(headroom * .2f, .5f, 1.5f);
            double previous = SignedDistance(new Vector3(xz.X, lowY, xz.Y));
            for (float y = lowY + step; y < highY; y += step)
            {
                double current = SignedDistance(new Vector3(xz.X, y, xz.Y));
                if (previous >= 0 && current < 0)
                {
                    float low = y - step, high = y;
                    for (int i = 0; i < 15; i++)
                    {
                        float mid = (low + high) * .5f;
                        if (SignedDistance(new Vector3(xz.X, mid, xz.Y)) < 0) high = mid; else low = mid;
                    }
                    var candidate = new Vector3(xz.X, high, xz.Y);
                    bool clear = candidate.Y + headroom < highY;
                    for (int probe = 1; probe <= 8 && clear; probe++)
                        clear = SignedDistance(candidate + Vector3.Up * (headroom * probe / 8)) < -.05;
                    if (clear) { floor = candidate; return true; }
                }
                previous = current;
            }
            return false;
        }
    }

    private readonly record struct Material(Vector3 Point, CaveGeology.Rock Rock);
    private readonly record struct Front(Vector3I Cell, Vector3I Inlet, double Pressure, int Source, int Generation);
    private readonly record struct Source(Vector3I Cell, double Supply);

    /// <summary>Resumable execution only: every numerical operation and its order
    /// remain identical to Build. A parked discovery releases its worker slot.</summary>
    internal sealed class Construction : IDisposable
    {
        private readonly IEnumerator<Plan?> steps;
        internal Plan? Result { get; private set; }
        internal Construction(Aabb bounds,long seed,int budget,
            Func<Vector3,Vector3,float,float,bool> admit,Func<Vector2,double>? surface)
            =>steps=BuildSteps(bounds,seed,budget,admit,surface).GetEnumerator();
        internal bool Advance()
        {
            CaveJobCancellation.Checkpoint();
            if(Result is not null)return true;
            if(!steps.MoveNext())throw new InvalidOperationException("Cave formation ended without a result");
            Result=steps.Current;return Result is not null;
        }
        public void Dispose()=>steps.Dispose();
    }
    internal static Plan Build(Aabb ownershipBounds, long seed, int budget,
        Func<Vector3, Vector3, float, float, bool> admit, Func<Vector2, double>? surfaceHeight = null)
    {
        using var construction=new Construction(ownershipBounds,seed,budget,admit,surfaceHeight);
        while(!construction.Advance()) { }
        return construction.Result!;
    }
    private static IEnumerable<Plan?> BuildSteps(Aabb ownershipBounds,long seed,int budget,
        Func<Vector3,Vector3,float,float,bool> admit,Func<Vector2,double>? surfaceHeight)
    {
        var output = new List<Volume>(); var retained = new List<Volume>();
        if (!ownershipBounds.Position.IsFinite() || !ownershipBounds.Size.IsFinite() ||
            ownershipBounds.Size.X <= 0 || ownershipBounds.Size.Y <= 0 || ownershipBounds.Size.Z <= 0 ||
            ownershipBounds.Size.X > 4096 || ownershipBounds.Size.Z > 4096 || ownershipBounds.Size.Y > 12000 ||
            Math.Abs(ownershipBounds.Position.X) > 1e10 || Math.Abs(ownershipBounds.Position.Z) > 1e10 ||
            Math.Abs(ownershipBounds.Position.Y) > 100000 || budget <= 0)
        { yield return new Plan(output, retained, 0, 0, false); yield break; }
        budget = Math.Min(budget, MaximumVolumes);
        var material = new Dictionary<Vector3I, Material>();
        int faceSamples = 0;
        var rejected = new HashSet<Vector3I>();
        var accepted = new HashSet<Vector3I>();
        var acceptedVolumes = new Dictionary<Vector3I, int>();
        var acceptedPressure = new Dictionary<Vector3I, double>();
        var acceptedSources = new List<int>();
        var acceptedGenerations = new List<int>();
        var candidates = new List<Source>();
        var rechargeSurface = new Dictionary<Vector2I, double>();
        Vector3I Cell(Vector3 p) => new((int)Math.Floor(p.X / CellSize), (int)Math.Floor(p.Y / CellSize), (int)Math.Floor(p.Z / CellSize));
        Material Read(Vector3I key)
        {
            if (material.TryGetValue(key, out var found)) return found;
            var jitter = new Vector3((float)(CaveGeology.Hash(key.X, key.Y, key.Z, seed + 1103) - .5),
                (float)(CaveGeology.Hash(key.X, key.Y, key.Z, seed + 1129) - .5),
                (float)(CaveGeology.Hash(key.X, key.Y, key.Z, seed + 1151) - .5)) * (CellSize * .32f);
            var point = ((Vector3)key + Vector3.One * .5f) * CellSize + jitter;
            found = new Material(point, CaveGeology.At(point, seed)); material.Add(key, found); return found;
        }
        bool Admitted(ref Volume volume, bool preserveInvasionAxis = false)
        {
            if (admit(volume.A, volume.B, volume.Radius, volume.Height)) return true;
            // Impermeable caprock and the lower geological boundary limit
            // erosion near a formation edge. Reduce removal, never clip a
            // visible face at the ownership boundary or fabricate a route.
            var center = volume.Center;
            for (int attempt = 0; attempt < 5; attempt++)
            {
                volume = volume with { A = preserveInvasionAxis ? volume.A : center.Lerp(volume.A, .78f),
                    B = preserveInvasionAxis ? volume.B : center.Lerp(volume.B, .78f),
                    Radius = volume.Radius * .78f, Height = volume.Height * .78f, Erosion = volume.Erosion * .78 };
                if (volume.Radius < 5 || volume.Height < 5) return false;
                if (admit(volume.A, volume.B, volume.Radius, volume.Height)) return true;
            }
            return false;
        }

        uint materialSeed = CaveStratigraphy.FoldSeed(seed);
        bool MaterialAxis(ref Volume volume, bool source)
        {
            var middle = volume.Center;
            for (int attempt = 0; attempt < (source ? 13 : 1); attempt++)
            {
                float length = volume.A.DistanceTo(volume.B), walked = 0;
                var direction = length > .0001f ? (volume.B - volume.A) / length : Vector3.Zero;
                // The retained scalar is 1-Lipschitz. Each step is smaller
                // than the clearance to resistant material, so all material
                // between samples is certified, including thin cemented beds.
                // Grazing unresolved boundaries reject conservatively; the
                // process can reach that cell through another hydraulic inlet.
                bool clear = false;
                for (int sample = 0; sample < 512; sample++)
                {
                    float value = CaveStratigraphy.RetainedDistance(volume.A + direction * walked, materialSeed);
                    if (value >= -1.3f) break;
                    float advance = (-value - 1.3f) * .95f;
                    if (length - walked <= advance) { clear = true; break; }
                    if (advance < .05f) break;
                    walked += advance;
                }
                if (clear) return true;
                if (!source) return false;
                volume = volume with { A = middle.Lerp(volume.A, .72f), B = middle.Lerp(volume.B, .72f) };
            }
            return false;
        }

        // Recharge is evaluated in the formation before any empty cells exist.
        // World-anchored sparse sources supply independently selected aquifers
        // at multiple depths, including buried systems with no surface mouth.
        var first = Cell(ownershipBounds.Position); var last = Cell(ownershipBounds.End);
        const int sourceStride = 3;
        int Align(int v) => (int)Math.Ceiling(v / (double)sourceStride) * sourceStride;
        for (int z = Align(first.Z); z <= last.Z; z += sourceStride)
        for (int y = first.Y; y <= last.Y; y++)
        for (int x = Align(first.X); x <= last.X; x += sourceStride)
        {
            if((x-Align(first.X))%(sourceStride*8)==0)yield return null;
            var key = new Vector3I(x, y, z); var sample = Read(key); var rock = sample.Rock;
            if (!ownershipBounds.HasPoint(sample.Point)) continue;
            // Recharge depth is local to the world terrain, not the highest
            // mountain in the ownership box. One world-anchored height per
            // source column avoids resampling the same terrain for every
            // underground stratum. It affects historical supply only; exact
            // caprock/geometry admission still samples the full envelope.
            double surface = ownershipBounds.End.Y;
            if (surfaceHeight is not null)
            {
                var column = new Vector2I(x, z);
                if (!rechargeSurface.TryGetValue(column, out surface))
                {
                    surface = surfaceHeight(new Vector2((x + .5f) * CellSize, (z + .5f) * CellSize));
                    rechargeSurface.Add(column, surface);
                }
                if (!double.IsFinite(surface)) continue;
            }
            double recharge = Math.Exp(-Math.Max(0, surface - sample.Point.Y) / 110) * rock.Permeability;
            // Recharge and historical head locate water supply, not a future
            // chamber. Ranking sources by the same dissolution response that
            // set cavity size made every source an outsized spherical hub.
            double hydraulicHead = rock.HydraulicHead - sample.Point.Y * .00014;
            double supply = .62 * rock.Discharge + .2 * recharge + .12 * hydraulicHead +
                .06 * CaveGeology.Hash(key.X, key.Y, key.Z, seed + 1201);
            candidates.Add(new Source(key, supply));
        }
        candidates.Sort((a, b) =>
        {
            int score = b.Supply.CompareTo(a.Supply);
            if (score != 0) return score;
            int x = a.Cell.X.CompareTo(b.Cell.X); if (x != 0) return x;
            int y = a.Cell.Y.CompareTo(b.Cell.Y); return y != 0 ? y : a.Cell.Z.CompareTo(b.Cell.Z);
        });
        double regionalRecharge = CaveGeology.Sample(ownershipBounds.GetCenter(), seed + 1289, 1150);
        int sourceLimit = Math.Min(Math.Min(MaximumSources, 2 + (int)(regionalRecharge * 9)), Math.Max(1, budget / 40));
        var sources = new List<Source>();
        foreach (var candidate in candidates)
        {
            yield return null;
            var sourceMaterial = Read(candidate.Cell);
            var point = sourceMaterial.Point;
            // Sources need separation, but advancing fronts can meet and
            // reconnect. There is no prescribed sequence of rooms.
            if (sources.Any(s => Read(s.Cell).Point.DistanceSquaredTo(point) < 210 * 210)) continue;
            if (!Dissolves(sourceMaterial.Rock, 1)) { rejected.Add(candidate.Cell); continue; }
            var initial = MakeVolume(candidate.Cell, sourceMaterial, 1, seed, null);
            if (!Admitted(ref initial) || !MaterialAxis(ref initial, true)) { rejected.Add(candidate.Cell); continue; }
            sources.Add(candidate); if (sources.Count >= sourceLimit) break;
        }

        // Growth consumes bounded material cells. Front pressure depends on
        // permeability, gravity, joint alignment and historical discharge.
        // Historical discharge supplies finite erosion work at each source.
        // Narrow fractures consume less transported sediment than caverns;
        // equal graph sizes or identical per-aquifer primitive quotas are not imposed.
        var queues = new PriorityQueue<Front, (double, long)>[sources.Count];
        var seen = new HashSet<Vector3I>[sources.Count];
        var remainingWork = new double[sources.Count];
        var expansionWork = new double[sources.Count];
        var spentExpansion = new double[sources.Count];
        double suppliedWork = 0, spentWork = 0;
        long order = 0;
        for (int i = 0; i < sources.Count; i++)
        {
            queues[i] = new(); seen[i] = new();
            queues[i].Enqueue(new Front(sources[i].Cell, sources[i].Cell, 1, i, 0), (-1, order++));
            var sample = Read(sources[i].Cell);
            double history = CaveGeology.Sample(sample.Point, seed + 1301, 370);
            double work = (.8 + 18 * history * history * sample.Rock.Discharge) * 1000000;
            suppliedWork += work;
            // Water first establishes an invaded volume. Continued residence
            // and converging historical flow then dissolve material around it.
            // Both phases consume the same finite sediment-transport budget.
            remainingWork[i] = work * .72;
            expansionWork[i] = work * .28;
        }
        var reach = ownershipBounds.Grow(CellSize * 2);
        int proposals = 0, proposalLimit = Math.Max(64, budget * 12);
        bool progress = true;
        while (progress && output.Count < budget && proposals < proposalLimit)
        {
            progress = false;
            for (int source = 0; source < sources.Count && output.Count < budget && proposals < proposalLimit; source++)
            {
                yield return null;
                if (remainingWork[source] <= 0 || queues[source].Count == 0) continue;
                progress = true;
                var front = queues[source].Dequeue();
                if (accepted.Contains(front.Cell) || seen[source].Contains(front.Cell)) continue;
                proposals++;
                var sample = Read(front.Cell); var rock = sample.Rock;
                if (!reach.HasPoint(sample.Point)) continue;
                if (!Dissolves(rock, front.Pressure))
                { rejected.Add(front.Cell); seen[source].Add(front.Cell); continue; }
                // Boundary-limited admission and collapse can move a front
                // away from its material lattice point. Continue from its
                // actual admitted hydraulic axis, not an unrelated landmark.
                Vector3? inlet = front.Generation == 0 ? null :
                    output[acceptedVolumes[front.Inlet]].ClosestAxisPoint(Read(front.Inlet).Point);
                var volume = MakeVolume(front.Cell, sample, front.Pressure, seed, inlet,
                    front.Generation == 0 ? null : (Read(front.Inlet).Rock, acceptedPressure[front.Inlet]));
                if (!Admitted(ref volume, front.Generation > 0))
                { rejected.Add(front.Cell); seen[source].Add(front.Cell); continue; }
                volume = volume with { Shape = volume.Shape with { Aperture = ResolvedAperture(volume) } };
                if (!MaterialAxis(ref volume, front.Generation == 0))
                { rejected.Add(front.Cell); continue; }
                double cost = WorkCost(volume, rock);
                if (cost > remainingWork[source]) continue;
                if (front.Generation > 0)
                {
                    // A permeable cell on the other side of a cemented bed is
                    // not reachable just because its end samples are soluble.
                    // Test the material actually crossed by an affordable
                    // front. Other inlets may still reach this cell around it.
                    var crossing = CaveGeology.At((Read(front.Inlet).Point + sample.Point) * .5f, seed);
                    faceSamples++;
                    if (!Dissolves(crossing, front.Pressure)) { rejected.Add(front.Cell); continue; }
                }
                if (accepted.Add(front.Cell))
                {
                    acceptedVolumes.Add(front.Cell, output.Count);
                    acceptedPressure.Add(front.Cell, front.Pressure);
                    acceptedSources.Add(source); acceptedGenerations.Add(front.Generation);
                    output.Add(volume);
                    // The transported sediment includes the complete sweep,
                    // not only its end cap. Narrow fissures can travel farther
                    // without assigning every aquifer the same cell count.
                    remainingWork[source] -= cost; spentWork += cost;
                }
                for (int dz = -1; dz <= 1; dz++)
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0 && dz == 0) continue;
                    var key = front.Cell + new Vector3I(dx, dy, dz);
                    if (seen[source].Contains(key) || accepted.Contains(key)) continue;
                    var next = Read(key); if (!reach.HasPoint(next.Point)) continue;
                    var delta = next.Point - sample.Point;
                    double distance = delta.Length() / CellSize;
                    var direction = delta.Normalized();
                    double alignment = Math.Abs(direction.Dot(rock.Grain));
                    double joint = 1 - Math.Abs(direction.Dot(rock.FractureNormal));
                    double bedCrossing = Math.Abs(direction.Dot(rock.BedNormal));
                    double transmission = (.18 + .48 * next.Rock.Permeability + .34 * joint) *
                        (1 - .72 * rock.Anisotropy * (1 - alignment)) *
                        (1 - (.2 * rock.BedPhase + .58 * rock.Cementation * (1 - .85 * rock.Fracture)) * bedCrossing);
                    double pressure = TransportPressure(front.Pressure, transmission, distance,
                        rock.HydraulicHead - next.Rock.HydraulicHead);
                    if (pressure < .36) continue;
                    double priority = pressure * (.52 + next.Rock.Dissolution * .3 + next.Rock.Connectivity * .18);
                    queues[source].Enqueue(new Front(key, front.Cell, pressure, source, front.Generation + 1), (-priority, order++));
                }
            }
        }

        // Residence reacts to the admitted three-dimensional material field.
        // Neighbouring incoming flow and poor outward drainage increase
        // dissolution; a branching invasion tree is never used as a chamber
        // template. This can merge fronts, leave rock islands, or enlarge one
        // side of an aquifer while resistant beds keep another side narrow.
        var expansionFactors = new double[output.Count];
        var expansionNeeds = new double[output.Count];
        var requestedExpansion = new double[sources.Count];
        for (int i = 0; i < output.Count; i++)
        {
            yield return null;
            var volume = output[i]; var sample = Read(volume.Cell); var rock = sample.Rock;
            double incoming = 0, outgoing = 0, contacts = 0;
            for (int dz = -1; dz <= 1; dz++)
            for (int dy = -1; dy <= 1; dy++)
            for (int dx = -1; dx <= 1; dx++)
            {
                if (dx == 0 && dy == 0 && dz == 0) continue;
                var key = volume.Cell + new Vector3I(dx, dy, dz);
                if (!accepted.Contains(key)) continue;
                var neighbor = Read(key); var delta = neighbor.Point - sample.Point;
                double distanceSquared = Math.Max(.25, delta.LengthSquared() / (CellSize * CellSize));
                var direction = delta.Normalized();
                incoming += Math.Max(0, -neighbor.Rock.Grain.Dot(direction)) * neighbor.Rock.Discharge *
                    neighbor.Rock.Permeability / distanceSquared;
                outgoing += Math.Max(0, rock.Grain.Dot(direction)) * rock.Discharge * rock.Permeability / distanceSquared;
                contacts += Math.Min(rock.Permeability, neighbor.Rock.Permeability) / distanceSquared;
            }
            double convergence = Math.Max(0, incoming - outgoing) / (.1 + incoming + outgoing);
            double residence = Math.Clamp(.2 * Math.Sqrt(incoming) + .55 * convergence + .2 * Math.Min(1, contacts / 5), 0, 1);
            double reaction = (.25 + .75 * rock.Dissolution) * (.25 + .75 * rock.Weakness);
            double factor = 1 + (.12 + .7 * residence) * reaction + rock.Collapse * .18;
            expansionFactors[i] = factor;
            expansionNeeds[i] = WorkCost(volume with { Radius = volume.Radius * (float)factor,
                Height = volume.Height * (float)factor }, rock) - WorkCost(volume, rock);
            requestedExpansion[acceptedSources[i]] += expansionNeeds[i];
        }
        int expandedCells = 0;
        for (int i = 0; i < output.Count; i++)
        {
            yield return null;
            var volume = output[i]; var rock = Read(volume.Cell).Rock; int source = acceptedSources[i];
            double originalCost = WorkCost(volume, rock);
            double available = Math.Min(expansionNeeds[i], expansionWork[source] * expansionNeeds[i] /
                Math.Max(requestedExpansion[source], .000001));
            // Cubic scaling bounds both the swept and cap volumes. A common
            // proportion of each source's reserve avoids spending all later
            // dissolution on its first cell and recreating a central hub.
            double factor = Math.Min(expansionFactors[i], Math.Cbrt(1 + available / Math.Max(originalCost, 1)));
            for (int attempt = 0; attempt < 4 && factor > 1.005; attempt++)
            {
                var enlarged = volume with { Radius = volume.Radius * (float)factor,
                    Height = volume.Height * (float)factor };
                if (admit(enlarged.A, enlarged.B, enlarged.Radius, enlarged.Height))
                {
                    double extra = WorkCost(enlarged, rock) - originalCost;
                    if (extra <= available + .001) { volume = enlarged; spentWork += extra; spentExpansion[source] += extra; expandedCells++; }
                    break;
                }
                factor = 1 + (factor - 1) * .5;
            }
            output[i] = volume with { Shape = new CrossSection(default, default, default, ResolvedAperture(volume)) };
        }

        int sourceCells = 0, transportedCells = 0, maximumGeneration = 0;
        double sourceRadii = 0, transportedRadii = 0;
        for (int i = 0; i < output.Count; i++)
        {
            maximumGeneration = Math.Max(maximumGeneration, acceptedGenerations[i]);
            if (acceptedGenerations[i] == 0) { sourceCells++; sourceRadii += output[i].Radius; }
            else { transportedCells++; transportedRadii += output[i].Radius; }
        }
        // First-arrival invasion only admits one inlet per material cell. It
        // is an efficient way to discover an aquifer, but it must not prohibit
        // later cross-flow through an erodible partition between two invaded
        // cells. Spend only the unconsumed historical work, in a bounded
        // second reaction pass. This is geology, not a navigation graph.
        int primaryCount = output.Count, exchangeCount = 0;
        double exchangeSpent = 0;
        int exchangeLimit = Math.Min(Math.Min(64, primaryCount / 5), budget - primaryCount);
        if (exchangeLimit > 0)
        {
            var available = new double[sources.Count];
            for (int i = 0; i < available.Length; i++)
                available[i] = Math.Max(0, remainingWork[i]) + Math.Max(0, expansionWork[i] - spentExpansion[i]);
            var exchanges = new List<(int Left, int Right, double Priority)>();
            for (int i = 0; i < primaryCount; i++)
            {
                yield return null;
                var cell = output[i].Cell; var here = Read(cell);
                for (int dz = -1; dz <= 1; dz++)
                for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dy == 0 && dz == 0) continue;
                    if (!acceptedVolumes.TryGetValue(cell + new Vector3I(dx,dy,dz), out int j) || j <= i) continue;
                    if (available[acceptedSources[i]] + available[acceptedSources[j]] < 1) continue;
                    var there = Read(output[j].Cell);
                    var delta = there.Point - here.Point;
                    if (delta.LengthSquared() < 1) continue;
                    var direction = delta.Normalized();
                    double joint = 1 - .5 * (Math.Abs(direction.Dot(here.Rock.FractureNormal)) +
                        Math.Abs(direction.Dot(there.Rock.FractureNormal)));
                    double conductance = Math.Min(here.Rock.Permeability, there.Rock.Permeability) *
                        (.25 + .75 * joint);
                    double head = Math.Abs(here.Rock.HydraulicHead - there.Rock.HydraulicHead);
                    double demand = conductance * (.2 + head + .5 * (here.Rock.Discharge + there.Rock.Discharge));
                    exchanges.Add((i,j,demand));
                }
            }
            foreach (var contact in exchanges.OrderByDescending(c => c.Priority).ThenBy(c => c.Left).ThenBy(c => c.Right))
            {
                yield return null;
                if (exchangeCount >= exchangeLimit) break;
                if (contact.Priority < .075) break;
                var left = output[contact.Left]; var right = output[contact.Right];
                int leftSource = acceptedSources[contact.Left], rightSource = acceptedSources[contact.Right];
                double allowance = available[leftSource] + (leftSource == rightSource ? 0 : available[rightSource]);
                if (allowance < 1000) continue;
                var a = left.ClosestAxisPoint(right.Center); var b = right.ClosestAxisPoint(left.Center);
                float span = a.DistanceTo(b);
                if (span < 12 || span > CellSize * 2.5f) continue;
                // Do not excavate a duplicate of an already merged pair or
                // a long, resistant wall. Sample the actual separation in
                // the pre-exchange envelopes, not the landmark positions.
                double gap = double.NegativeInfinity;
                for (int k = 1; k < 8; k++)
                {
                    var point = a.Lerp(b,k / 8f);
                    gap = Math.Max(gap, Math.Min(left.Distance(point),right.Distance(point)));
                }
                if (gap < 1 || gap > 44) continue;
                double pressure = Math.Min(acceptedPressure[left.Cell],acceptedPressure[right.Cell]);
                var middle = a.Lerp(b,.5f); var rock = CaveGeology.At(middle,seed); faceSamples++;
                if (!Dissolves(rock,pressure) || rock.Permeability < .11) continue;
                var firstRock = CaveGeology.At(a.Lerp(b,.25f),seed);
                var lastRock = CaveGeology.At(a.Lerp(b,.75f),seed); faceSamples += 2;
                if (!Dissolves(firstRock,pressure) || !Dissolves(lastRock,pressure)) continue;
                var reaction = ApertureResponse(rock,pressure);
                // The same material may dissolve a narrow fracture or a wide
                // partition. No fixed connection width or walkable height.
                float radius = Math.Min(reaction.Size.X, Math.Max(left.Radius,right.Radius));
                float height = Math.Min(reaction.Size.Y, Math.Max(left.Height,right.Height));
                float taper = .6f + .4f * (float)Math.Min(firstRock.Dissolution,lastRock.Dissolution);
                var shape = new CrossSection(default,default,default,
                    firstRock.Dissolution >= lastRock.Dissolution ? new Vector2(1,taper) : new Vector2(taper,1));
                var volume = new Volume(a,b,radius,height,left.Cell,reaction.Erosion,shape,true);
                if (!Admitted(ref volume,true) || !MaterialAxis(ref volume,false)) continue;
                volume = volume with { Shape = volume.Shape with { Aperture = ResolvedAperture(volume) } };
                double cost = WorkCost(volume,rock);
                if (cost > allowance || volume.Distance(a) >= -1.3 || volume.Distance(b) >= -1.3) continue;
                double firstPayment = Math.Min(cost,available[leftSource]);
                available[leftSource] -= firstPayment;
                if (leftSource != rightSource) available[rightSource] -= cost - firstPayment;
                output.Add(volume); exchangeCount++; exchangeSpent += cost; spentWork += cost;
            }
        }
        var transport = new TransportReport(sources.Count, maximumGeneration, expandedCells, suppliedWork, spentWork,
            sourceCells == 0 ? 0 : sourceRadii / sourceCells,
            transportedCells == 0 ? 0 : transportedRadii / transportedCells, exchangeCount, exchangeSpent);

        // Surviving resistant material is retained inside the eroded envelope.
        // It comes from the same lithology, not a pillar/bridge template menu.
        // Subtraction can join floor and ceiling, divide a gallery or preserve
        // a bed. Navigation can subsequently protect only its narrow clearance.
        var rawPlan = new Plan(output, retained, material.Count + faceSamples, rejected.Count, output.Count >= budget, false, materialSeed: seed);
        int solidLimit = Math.Min(96, Math.Max(4, output.Count / 5));
        foreach (var pair in material.OrderByDescending(p => p.Value.Rock.Resistance *
                     (.7 + .3 * CaveGeology.Hash(p.Key.X, p.Key.Y, p.Key.Z, seed + 1327)))
                     .ThenBy(p => p.Key.X).ThenBy(p => p.Key.Y).ThenBy(p => p.Key.Z))
        {
            yield return null;
            var sample = pair.Value; var rock = sample.Rock;
            if (rock.Resistance < .18 || rawPlan.SignedDistance(sample.Point) > -7) continue;
            double persistence = rock.Resistance * (.45 + .55 * rock.Bedding);
            if (persistence < .14) continue;
            if (retained.Any(solid => solid.Distance(sample.Point) < 2)) continue;
            var tangent = rock.Grain - rock.BedNormal * rock.Grain.Dot(rock.BedNormal);
            if (tangent.LengthSquared() < .001f) tangent = rock.BedNormal.Cross(rock.FractureNormal);
            if (tangent.LengthSquared() < .001f) tangent = Vector3.Right;
            tangent = tangent.Normalized();
            // Bed orientation and mineral stiffness continuously interpolate
            // between shelves, ribs and vertical residual columns. Both ends
            // must meet existing enclosing rock: a floating capsule is not a
            // retained geological structure.
            var axis = (tangent * (float)(.15 + rock.BedPhase * rock.BedPhase * 3) +
                rock.BedNormal * (float)((.4 + rock.Mineral * rock.Mineral * 2) * (1 - rock.BedPhase))).Normalized();
            float radius = (float)(3 + rock.Resistance * 20 + rock.BedPhase * 3);
            float height = (float)((4 + rock.Hardness * 11) * (1 - rock.BedPhase * .5));
            // A residual rib needs a dissolved apron. Do not turn a narrow
            // hydraulic conduit into an impermeable plug merely because its
            // centre happens to lie in a resistant sample.
            if (rawPlan.SignedDistance(sample.Point) > -(radius + 6)) continue;
            if (!Anchor(rawPlan, sample.Point, -axis, out var a) || !Anchor(rawPlan, sample.Point, axis, out var b)) continue;
            var solid = new Volume(a, b, radius, height, pair.Key, -persistence);
            // This solid is intersected with the already admitted erosion
            // envelope. Its abutments may extend into caprock: unlike a void,
            // retained material cannot create new air beyond admission bounds.
            retained.Add(solid); if (retained.Count >= solidLimit) break;
        }
        yield return new Plan(output, retained, material.Count + faceSamples, rejected.Count, output.Count >= budget, transport: transport, materialSeed: seed);
    }

    private static bool Dissolves(CaveGeology.Rock rock, double pressure) =>
        (.86 + .14 * pressure) * (.2 + .68 * rock.Dissolution + .12 * rock.Weakness) >= .12 + rock.Resistance * .3;

    internal static double TransportPressure(double pressure, double transmission, double distance, double headDrop)
    {
        // Hydraulic head is transported through an invaded aquifer. Multiplying
        // the remaining head by permeability at every cell extinguishes all
        // fronts after a few hops and forces radial source-shaped networks.
        // Darcy-style dissipative loss instead accumulates along the material
        // path while world-space head differences drive local flow.
        double resistance = 1 - Math.Clamp(transmission, 0, 1);
        return Math.Clamp(pressure - (.006 + .022 * resistance * resistance) * distance +
            Math.Clamp(headDrop, -.2, .2) * .07, 0, 1);
    }

    private static double WorkCost(Volume volume, CaveGeology.Rock rock)
    {
        var scale = new Vector3(volume.Radius, volume.Height, volume.Radius);
        double a = volume.Shape.Aperture.X > 0 ? volume.Shape.Aperture.X : 1;
        double b = volume.Shape.Aperture.Y > 0 ? volume.Shape.Aperture.Y : 1;
        double removed = Math.PI * volume.Radius * volume.Radius * volume.Height *
            (2.0 / 3 * (a * a * a + b * b * b) + ((volume.B - volume.A) / scale).Length() *
                (a * a + a * b + b * b) / 3);
        return removed * (.25 + .75 * rock.Density) / (.3 + rock.Solubility);
    }

    private static Vector2 ResolvedAperture(Volume volume) => volume.Shape.Aperture.Max(Vector2.One *
        Math.Max(.35f, Math.Min(1, 3.5f / Math.Min(volume.Radius, volume.Height))));

    private static bool Anchor(Plan raw, Vector3 point, Vector3 direction, out Vector3 anchor)
    {
        for (float distance = 8; distance <= 320; distance += 8)
        {
            var next = point + direction * distance;
            if (raw.SignedDistance(next) < 3) continue;
            anchor = next; return true;
        }
        anchor = default; return false;
    }

    internal static (Vector2 Size, double Erosion) ApertureResponse(CaveGeology.Rock rock, double pressure)
    {
        // Dissolution controls cross-section, pressure transports it between
        // cells, and collapse raises the roof into mechanically weaker beds.
        // The same material has the same removal potential near a recharge
        // source and hundreds of metres downstream. Pressure determines where
        // transport reaches; local chemistry and collapse determine its shape.
        double erosion = Math.Clamp((rock.Dissolution * (.6 + .4 * rock.Weakness) + .15 * rock.Collapse) *
            (.96 + .04 * Math.Clamp(pressure, 0, 1)), 0, 1);
        // Transport through a joint does not automatically remove the whole
        // surrounding bed. Broad excavation accelerates only after chemical
        // weakening exceeds the confining material's resistance. This smooth
        // nonlinear reaction preserves narrow invaded passages in ordinary
        // rock while soluble, weak formations can merge into large caverns.
        // A large linear aperture coefficient made nearly every admitted cell
        // a broad gallery and erased the narrow-passage population altogether.
        double onset = .26 + .12 * rock.Resistance;
        double opening = Math.Clamp((erosion - onset) / .6, 0, 1);
        double expansion = .6 + .8 * rock.Expansion;
        float radius = (float)(5.5 + 14 * erosion + 165 * Math.Pow(opening, 2.4) * expansion);
        float height = (float)(4.5 + 8 * erosion + 95 * Math.Pow(opening, 2.1) * expansion +
            Math.Pow(rock.Fracture, 3) * rock.Anisotropy * 8);
        return (new Vector2(radius, height), erosion);
    }

    private static Volume MakeVolume(Vector3I cell, Material sample, double pressure, long seed, Vector3? inlet,
        (CaveGeology.Rock Rock, double Pressure)? upstream = null)
    {
        var rock = sample.Rock;
        var downstream = ApertureResponse(rock, pressure);
        var incoming = upstream.HasValue ? ApertureResponse(upstream.Value.Rock, upstream.Value.Pressure) : downstream;
        // The material front connects apertures produced by its actual
        // upstream and downstream pressures. Its upstream cavity already
        // exists, so the transition need not inherit an arbitrarily large
        // upstream chamber radius along the complete advancing front.
        var maximum = incoming.Size.Max(downstream.Size);
        var minimum = incoming.Size.Min(downstream.Size);
        maximum = maximum.Min(minimum / .35f);
        float from = Math.Min(1, Math.Min(incoming.Size.X / maximum.X, incoming.Size.Y / maximum.Y));
        float to = Math.Min(1, Math.Min(downstream.Size.X / maximum.X, downstream.Size.Y / maximum.Y));
        float common = Math.Max(from, to);
        maximum *= common;
        var aperture = new Vector2(from / common, to / common);
        float extent = (float)(8 + rock.Anisotropy * 20 + rock.Discharge * 10);
        double uneven = CaveGeology.Hash(cell.X, cell.Y, cell.Z, seed + 1223) - .5;
        var drift = rock.Grain * extent;
        var center = sample.Point + rock.FractureNormal * (float)(rock.Collapse * uneven * 12);
        // Transport through a material face is geometrically continuous with
        // its inlet even when only a narrow fracture dissolves. This is the
        // historical hydraulic invasion, not a traversal/landmark edge.
        return new Volume(inlet ?? center - drift * (float)(.52 + downstream.Erosion * .34),
            center + drift * (inlet.HasValue ? .3f : 1) + Vector3.Up * (float)(rock.Collapse * 5),
            maximum.X, maximum.Y, cell, downstream.Erosion, new CrossSection(default, default, default, aperture));
    }
}

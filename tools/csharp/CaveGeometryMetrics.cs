using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using PredatorIsle.Caves;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>
/// Measurements of the compiled void and extracted triangles, independent of
/// room labels, route samples and primitive counts. All surveys are bounded.
/// Occupancy estimates have an explicit resolution and sampling uncertainty;
/// local topology is not misreported as whole-network connectivity.
/// </summary>
internal static class CaveGeometryMetrics
{
    internal const string Schema = "cave-geometry-survey-v4";
    private const int Grid = 8;
    private const float Voxel = 8;
    private static readonly Vector3I[] Neighbours =
        { Vector3I.Left, Vector3I.Right, Vector3I.Down, Vector3I.Up, Vector3I.Forward, Vector3I.Back };
    internal sealed record Result(D Report, double[] Descriptor);
    private sealed record Section(Vector3 Center, Vector3 Tangent, double Width, double Height,
        double Asymmetry, double Sightline, double Floor, double Ceiling, bool Censored,bool SurfaceExposed);

    // A geological opening can extend above terrain without enabling the
    // portal field's global daylight union. Such exterior feature air is not
    // underground volume. Analysis rays that leave terrain are censored;
    // treating a bounded weathering envelope's exterior cap as a cave ceiling
    // would turn an open entrance into a misleading closed cross-section.
    private sealed class SubsurfaceField:ICaveField
    {
        private readonly ICaveField source;
        private readonly Func<double,double,double> surface;
        internal int SurfaceTerminatedRays;
        internal SubsurfaceField(ICaveField field,Func<double,double,double> terrain){source=field;surface=terrain;}
        internal double Cover(Vector3 p)=>surface(p.X,p.Z)-p.Y;
        internal double RawSample(Vector3 p)=>source.Sample(p);
        public double Sample(Vector3 p)
        {double value=source.Sample(p);return value>=0?value:Cover(p)<0?1:value;}
        public Vector3 Normal(Vector3 p)=>source.Normal(p);
        public bool HasChunk(Vector3I p)=>source.HasChunk(p);
        public A PreciseShores=>source.PreciseShores;
        public bool HasSurfaceColumn(Vector2I p)=>source.HasSurfaceColumn(p);
        public double SurfaceHeight(Vector2 p)=>surface(p.X,p.Y);
    }

    internal static Result Measure(ICaveField field, GodotObject source, IEnumerable<Vector3I> chunkKeys,
        Func<double, double, double> surface, long seed, bool extended, Action<bool, string> require,
        bool includeMeshes = true)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        var chunks = chunkKeys.Distinct().OrderBy(k => k.X).ThenBy(k => k.Y).ThenBy(k => k.Z).ToArray();
        var selected = chunks.OrderBy(k => Rank(k.X, k.Y, k.Z, seed)).ThenBy(k => k.X)
            .ThenBy(k => k.Y).ThenBy(k => k.Z).Take(extended ? 96 : 32).ToArray();
        var candidates = new List<(Vector3 Point, ulong Rank)>();
        var occupiedChunks = new List<Vector3I>();
        var chunkVolumes = new List<double>();
        var depth = new double[6];
        var elevation = new double[5];
        long samples = 0, air = 0,exteriorAir=0;
        double lowest = double.PositiveInfinity, highest = double.NegativeInfinity;
        const double cellVolume = Voxel * Voxel * Voxel;
        double weight = (double)chunks.Length / Math.Max(1, selected.Length);
        foreach (var key in selected)
        {
            int chunkAir = 0;
            for (int z = 0; z < Grid; z++) for (int y = 0; y < Grid; y++) for (int x = 0; x < Grid; x++)
            {
                int wx = key.X * Grid + x, wy = key.Y * Grid + y, wz = key.Z * Grid + z;
                // Reproducible stratified jitter avoids a periodic lattice hiding
                // thin features. The schedule depends on coordinates and seed only.
                float J(int salt) => (float)((Rank(wx, wy, wz, seed + salt) >> 11) * (1.0 / (1UL << 53)) - .5) * 3;
                var p = (Vector3)key * 64 + new Vector3((x + .5f) * Voxel + J(11),
                    (y + .5f) * Voxel + J(23), (z + .5f) * Voxel + J(37));
                double value = field.Sample(p); samples++;
                require(double.IsFinite(value), "Non-finite sampled cave field at " + p);
                if (value >= 0) continue;
                double cover = surface(p.X, p.Z) - p.Y;
                require(double.IsFinite(cover),"Non-finite terrain cover in geometry survey at "+p);
                if(cover<0){exteriorAir++;continue;}
                air++; chunkAir++;
                lowest = Math.Min(lowest, p.Y); highest = Math.Max(highest, p.Y);
                int band = cover < 100 ? 0 : cover < 250 ? 1 : cover < 500 ? 2 : cover < 750 ? 3 : cover < 1000 ? 4 : 5;
                depth[band] += cellVolume * weight;
                int worldBand = p.Y < -900 ? 0 : p.Y < -600 ? 1 : p.Y < -300 ? 2 : p.Y < 0 ? 3 : 4;
                elevation[worldBand] += cellVolume * weight;
                candidates.Add((p, Rank(wx, wy, wz, seed + 101)));
            }
            chunkVolumes.Add(chunkAir * cellVolume);
            if (chunkAir > 0) occupiedChunks.Add(key);
        }
        var analysis=new SubsurfaceField(field,surface);
        var points = candidates.OrderBy(c => c.Rank).Take(extended ? 96 : 32).Select(c => c.Point).ToArray();
        var attemptedSections=points.Select(p=>CrossSection(analysis,p)).Where(s=>s is not null).Select(s=>s!).ToArray();
        var sections=attemptedSections.Where(s=>!s.SurfaceExposed).ToArray();
        var traces = new List<D>();
        var traced = new Dictionary<Section,D>();
        foreach (var section in sections.Take(extended ? 6 : 3))
        { var trace=Trace(analysis,section); traces.Add(trace);traced.Add(section,trace); }
        // Broad caverns often have no local centreline. Their failed traces
        // must not dilute the rate of repetitive *passage* geometry.
        var passageTraces=new List<D>();
        foreach(var section in sections.Where(s=>s.Width<24).Take(extended?6:3))
        {
            if(!traced.TryGetValue(section,out var trace))trace=Trace(analysis,section);
            passageTraces.Add(trace);
        }
        var eligiblePassages=passageTraces.Where(t=>t["length_m"].AsDouble()>=48).ToArray();
        var localTopology = new A();
        foreach (var key in occupiedChunks.Take(extended ? 4 : 2)) localTopology.Add(Topology(analysis, (Vector3)key * 64 - Vector3.One * 32));
        int broad = sections.Count(s => s.Width >= 32 && s.Height >= 12);
        int narrow = sections.Count(s => s.Width < 20);
        double volume = air * cellVolume * weight;
        double standardError = 0;
        if (chunkVolumes.Count > 1 && selected.Length < chunks.Length)
        {
            double mean = chunkVolumes.Average();
            double variance = chunkVolumes.Sum(v => (v - mean) * (v - mean)) / (chunkVolumes.Count - 1);
            standardError = chunks.Length * Math.Sqrt(variance / chunkVolumes.Count * (1.0 - (double)selected.Length / chunks.Length));
        }
        var report = new D
        {
            ["indexed_chunks"] = chunks.Length, ["sampled_chunks"] = selected.Length,
            ["sampled_chunk_keys"] = Vectors(selected), ["field_samples"] = samples, ["air_samples"] = air,
            ["above_surface_feature_air_samples"]=exteriorAir,["all_feature_air_samples"]=air+exteriorAir,
            ["sampling_voxel_m"] = Voxel, ["void_volume_estimate_m3"] = volume,
            ["above_surface_feature_air_volume_estimate_m3"]=exteriorAir*cellVolume*weight,
            ["all_feature_air_volume_estimate_m3"]=(air+exteriorAir)*cellVolume*weight,
            ["between_chunk_standard_error_m3"] = standardError,
            ["volume_estimator"] = "Equal-probability chunk sample; one jittered field probe per 8m stratum. Underground volume requires nonnegative terrain cover; all above-surface feature air is separately retained. SE measures between-chunk uncertainty, not sub-voxel discretization error.",
            ["void_volume_by_cover_m3"] = Named(depth, "0-100", "100-250", "250-500", "500-750", "750-1000", "1000+"),
            ["void_volume_by_world_y_m3"] = Named(elevation, "below_-900", "-900_-600", "-600_-300", "-300_0", "above_0"),
            ["sampled_min_y"] = double.IsFinite(lowest) ? lowest : 0,
            ["sampled_max_y"] = double.IsFinite(highest) ? highest : 0,
            ["sampled_vertical_span_m"] = air > 0 ? highest - lowest : 0,
            ["cross_sections"] = sections.Length, ["section_origins"] = Points(sections.Select(s => s.Center)),
            ["section_geometry_available"]=sections.Length>0,
            ["cross_section_attempts"]=points.Length,["surface_exposed_sections"]=attemptedSections.Count(s=>s.SurfaceExposed),
            ["surface_exposed_section_origins"]=Points(attemptedSections.Where(s=>s.SurfaceExposed).Select(s=>s.Center)),
            ["width_m"] = Distribution(sections.Select(s => s.Width)),
            ["height_m"] = Distribution(sections.Select(s => s.Height)),
            ["cross_section_asymmetry"] = Distribution(sections.Select(s => s.Asymmetry)),
            ["uninterrupted_horizontal_sightline_m"] = Distribution(sections.Select(s => s.Sightline)),
            ["censored_sections"] = sections.Count(s => s.Censored),
            ["ray_limit_m"] = 192,
            ["broad_void_sample_fraction"] = Fraction(broad, sections.Length),
            ["narrow_void_sample_fraction"] = Fraction(narrow, sections.Length),
            ["broad_void_estimate_m3"] = volume * Fraction(broad, points.Length),
            ["classification"] = "Broad: field-derived transverse width >=32m and height >=12m. Sections begin at uniform-by-underground-void probes. Sections with any analysis ray leaving the terrain are counted as surface-exposed and excluded without resampling; their weathering-envelope caps are not cave ceilings. Broad volume is a lower estimate from classified probes; unknown/exposed volume is retained separately. Capped interior rays are reported.",
            ["unclassified_surface_exposed_void_estimate_m3"]=volume*Fraction(attemptedSections.Count(s=>s.SurfaceExposed),points.Length),
            ["field_derived_traces"] = new A(traces.Select(d => (Variant)d)),
            ["field_trace_attempts"]=traces.Count,["field_traces_reaching_48m"]=traces.Count(t=>t["length_m"].AsDouble()>=48),
            ["passage_derived_traces"]=new A(passageTraces.Select(d=>(Variant)d)),
            ["passage_trace_attempts"]=passageTraces.Count,["passage_traces_reaching_48m"]=eligiblePassages.Length,
            ["repetitive_passage_trace_fraction"]=Fraction(eligiblePassages.Count(t=>t["repetitive_corridor"].AsBool()),eligiblePassages.Length),
            ["passage_trace_rate_available"]=eligiblePassages.Length>0,
            ["trace_coverage_note"]="Passage traces start only in actual transverse width <24m. Repetition rate is conditional on traces reaching 48m; unavailable cases are retained and excluded from that rate's summary, never counted as nonrepetitive.",
            ["surface_profiles"]=SurfaceProfiles(analysis,sections.Take(extended?24:8).ToArray()),
            ["local_128m_topology_windows"] = localTopology,
            ["repetitive_corridor_trace_fraction"] = Fraction(traces.Count(t => t["repetitive_corridor"].AsBool()), traces.Count)
        };
        report["surface_terminated_analysis_rays"]=analysis.SurfaceTerminatedRays;
        if (includeMeshes)
            report["extracted_meshes"] = CheckMeshes(field, source, occupiedChunks.Take(extended ? 4 : 1).ToArray(), require);
        report["measurement_ms"] = timer.Elapsed.TotalMilliseconds;
        double Median(IEnumerable<double> values) => Quantile(values, .5);
        var descriptor = new[]
        {
            Math.Log(1 + volume), Median(sections.Select(s => s.Width)), Median(sections.Select(s => s.Height)),
            Median(sections.Select(s => s.Asymmetry)), Median(sections.Select(s => s.Sightline)),
            Fraction(broad, sections.Length), Fraction(narrow,sections.Length),
            air > 0 ? highest - lowest : 0, volume > 0 ? depth[0] / volume : 0,
            volume > 0 ? depth[5] / volume : 0
        };
        return new(report, descriptor);
    }

    private static D SurfaceProfiles(ICaveField field,Section[] sections)
    {
        var result=new D();
        foreach(float scale in new[]{4f,8f,16f})
        {
            var floor=new List<double>();var ceiling=new List<double>();var width=new List<double>();int attempted=0,censored=0,solid=0;
            foreach(var section in sections)
            {
                var lateral=section.Tangent.Cross(Vector3.Up);
                foreach(var direction in new[]{section.Tangent,lateral})
                {
                    attempted++;var a=section.Center-direction*scale;var b=section.Center+direction*scale;
                    if(field.Sample(a)>=0||field.Sample(b)>=0){solid++;continue;}
                    float ad=Ray(field,a,Vector3.Down),bd=Ray(field,b,Vector3.Down);
                    float au=Ray(field,a,Vector3.Up),bu=Ray(field,b,Vector3.Up);
                    if(ad<192&&bd<192&&section.Center.Y-section.Floor<192)
                        floor.Add(section.Floor-.5*(a.Y-ad+b.Y-bd));else censored++;
                    if(au<192&&bu<192&&section.Ceiling-section.Center.Y<192)
                        ceiling.Add(section.Ceiling-.5*(a.Y+au+b.Y+bu));else censored++;
                    if(direction!=section.Tangent)continue;
                    float al=Ray(field,a,-lateral),ar=Ray(field,a,lateral),bl=Ray(field,b,-lateral),br=Ray(field,b,lateral);
                    if(al<192&&ar<192&&bl<192&&br<192)width.Add(section.Width-.5*(al+ar+bl+br));else censored++;
                }
            }
            D Residual(List<double> values)
            {
                var d=Distribution(values.Select(Math.Abs));
                d["rms_m"]=values.Count>0?Math.Sqrt(values.Average(v=>v*v)):0;return d;
            }
            result[scale+"m"]=new D{["attempted_profiles"]=attempted,["censored_profiles"]=censored,["profiles_with_solid_probe"]=solid,
                ["floor_residual_m"]=Residual(floor),["ceiling_residual_m"]=Residual(ceiling),["wall_width_residual_m"]=Residual(width)};
        }
        result["scope"]="Actual field boundaries in fixed horizontal 4m/8m/16m profiles around uniform-by-void samples; these include broad caverns without a well-defined centreline. Probes landing in solid and ray-capped profiles are counted rather than filled with zero variation.";
        return result;
    }

    internal static D Distribution(IEnumerable<double> values)
    {
        var a = values.Where(double.IsFinite).OrderBy(v => v).ToArray();
        double Q(double p) => a.Length == 0 ? 0 : a[(int)Math.Round((a.Length - 1) * p)];
        return new D { ["count"] = a.Length, ["min"] = Q(0), ["p10"] = Q(.1), ["p25"] = Q(.25),
            ["p50"] = Q(.5), ["p75"] = Q(.75), ["p90"] = Q(.9), ["p95"] = Q(.95), ["max"] = Q(1),
            ["mean"] = a.Length > 0 ? a.Average() : 0 };
    }
    private static double Quantile(IEnumerable<double> values, double p)
    { var a = values.OrderBy(v => v).ToArray(); return a.Length == 0 ? 0 : a[(int)Math.Round((a.Length - 1) * p)]; }
    private static double Fraction(int n, int d) => d == 0 ? 0 : (double)n / d;
    private static D Named(double[] numbers, params string[] names)
    { var d = new D(); for (int i = 0; i < numbers.Length; i++) d[names[i]] = numbers[i]; return d; }
    private static A Points(IEnumerable<Vector3> points)
    { var a = new A(); foreach (var p in points) a.Add(new A { p.X, p.Y, p.Z }); return a; }
    private static A Vectors(IEnumerable<Vector3I> points)
    { var a = new A(); foreach (var p in points) a.Add(new A { p.X, p.Y, p.Z }); return a; }

    // Stable local sampling schedule, independent of the generator's own noise.
    internal static ulong Rank(int x, int y, int z, long seed)
    {
        ulong v = unchecked((ulong)seed ^ (ulong)(long)x * 0x9e3779b97f4a7c15UL ^
            (ulong)(long)y * 0xbf58476d1ce4e5b9UL ^ (ulong)(long)z * 0x94d049bb133111ebUL);
        v = (v ^ (v >> 30)) * 0xbf58476d1ce4e5b9UL;
        v = (v ^ (v >> 27)) * 0x94d049bb133111ebUL;
        return v ^ (v >> 31);
    }

    internal static float Ray(ICaveField field, Vector3 p, Vector3 direction, float maximum = 192, float step = 1)
    {
        if (field.Sample(p) >= 0) return 0;
        var underground=field as SubsurfaceField;
        double verticalTerrain=underground is not null&&direction.X==0&&direction.Z==0
            ?underground.SurfaceHeight(new Vector2(p.X,p.Z)):double.NaN;
        for (float distance = step; distance <= maximum; distance += step)
        {
            var point=p+direction*distance;
            if(underground is not null)
            {
                if((double.IsFinite(verticalTerrain)?verticalTerrain-point.Y:underground.Cover(point))<0)
                {underground.SurfaceTerminatedRays++;return maximum;}
                if(underground.RawSample(point)<0)continue;
            }
            else if(field.Sample(point)<0)continue;
            float air = distance - step, solid = distance;
            for (int i = 0; i < 5; i++)
            {
                float mid = (air + solid) * .5f;
                if (field.Sample(p + direction * mid) < 0) air = mid; else solid = mid;
            }
            return (air + solid) * .5f;
        }
        return maximum;
    }

    private static Section? CrossSection(ICaveField field, Vector3 point, Vector3? forcedDirection = null)
    {
        if (field.Sample(point) >= 0) return null;
        var underground=field as SubsurfaceField;int exposedBefore=underground?.SurfaceTerminatedRays??0;
        var tangent = forcedDirection ?? Vector3.Right;
        if (forcedDirection is null)
        {
            float longest = -1;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * MathF.PI / 8;
                var direction = new Vector3(MathF.Cos(angle), 0, MathF.Sin(angle));
                float chord = Ray(field, point, direction) + Ray(field, point, -direction);
                if (chord > longest) { longest = chord; tangent = direction; }
            }
        }
        tangent = new Vector3(tangent.X, 0, tangent.Z).Normalized();
        var lateral = tangent.Cross(Vector3.Up);
        float left = Ray(field, point, -lateral), right = Ray(field, point, lateral);
        float down = Ray(field, point, Vector3.Down), up = Ray(field, point, Vector3.Up);
        var centered = point + lateral * ((right - left) * .5f) + Vector3.Up * ((up - down) * .5f);
        if (field.Sample(centered) < 0) point = centered;
        left = Ray(field, point, -lateral); right = Ray(field, point, lateral);
        down = Ray(field, point, Vector3.Down); up = Ray(field, point, Vector3.Up);
        double width = left + right, height = up + down;
        if (width < .25 || height < .25) return null;
        float floor = point.Y - down, ceiling = point.Y + up;
        double asymmetry = 0, cutWeight = 0;
        // Mirror differences at five elevations measure the *shape* around a
        // recentered section, rather than mistaking an off-centre probe for asymmetry.
        foreach (float fraction in new[] { .1f, .3f, .5f, .7f, .9f })
        {
            var p = new Vector3(point.X, Mathf.Lerp(floor, ceiling, fraction), point.Z);
            if (field.Sample(p) >= 0) continue;
            float a = Ray(field, p, lateral), b = Ray(field, p, -lateral);
            asymmetry += Math.Abs(a - b); cutWeight += a + b;
        }
        double sight = Math.Max(Ray(field, point, tangent), Ray(field, point, -tangent));
        bool surfaceExposed=(underground?.SurfaceTerminatedRays??0)>exposedBefore;
        return new Section(point, tangent, width, height, cutWeight > 0 ? asymmetry / cutWeight : 0,
            sight, floor, ceiling, left >= 192 || right >= 192 || down >= 192 || up >= 192 || sight >= 192||surfaceExposed,surfaceExposed);
    }

    private static D Trace(ICaveField field, Section start)
    {
        var sections = new List<Section> { start };
        var points = new List<Vector3> { start.Center };
        var point = start.Center; var direction = start.Tangent;
        var previousTangent = start.Tangent;
        double length = 0, turn = 0;
        // Each step is derived from the void's directional clearance. This is a
        // measurement trace, not a claim that a character can walk the route.
        for (int i = 0; i < 24; i++)
        {
            var bestDirection = direction; double best = -1;
            foreach (float angle in new[] { -.55f, -.275f, 0f, .275f, .55f })
            {
                var candidate = direction.Rotated(Vector3.Up, angle);
                double score = Ray(field, point, candidate, 48, 1) - Math.Abs(angle) * 10;
                if (score > best) { best = score; bestDirection = candidate; }
            }
            var next = point + bestDirection * 4;
            if (field.Sample(next) >= 0) break;
            var s = CrossSection(field, next, bestDirection);
            if (s is null||s.SurfaceExposed) break;
            // Large recenter jumps are not a valid local centreline step.
            var shift = s.Center - next;
            if (shift.Length() > 4 || points.Any(p => p.DistanceTo(s.Center) < 1)) break;
            float stepLength = point.DistanceTo(s.Center);
            bool clear = true;
            for (float offset = 1; offset < stepLength; offset++)
                if (field.Sample(point.Lerp(s.Center, offset / stepLength)) >= 0) { clear = false; break; }
            if (!clear) break;
            var actualTangent = (s.Center - point).Normalized();
            length += stepLength;
            turn += Math.Acos(Math.Clamp(previousTangent.Dot(actualTangent), -1f, 1f));
            previousTangent = actualTangent;
            direction = bestDirection; point = s.Center;
            points.Add(point); sections.Add(s);
        }
        double Cv(Func<Section, double> f)
        {
            var a = sections.Select(f).ToArray(); double mean = a.Average();
            return Math.Sqrt(a.Sum(v => (v - mean) * (v - mean)) / a.Length) / Math.Max(Math.Abs(mean), .01);
        }
        var distances = new double[points.Count];
        for (int i = 1; i < points.Count; i++) distances[i] = distances[i - 1] + points[i - 1].DistanceTo(points[i]);
        double Relief(Func<Section, double> f, double metres)
        {
            double sum = 0; int n = 0;
            double At(double distance)
            {
                int right = Array.BinarySearch(distances, distance);
                if (right >= 0) return f(sections[right]);
                right = ~right;
                int left = Math.Max(0, right - 1); right = Math.Min(right, sections.Count - 1);
                double t = (distance - distances[left]) / Math.Max(distances[right] - distances[left], 1e-8);
                return f(sections[left]) * (1 - t) + f(sections[right]) * t;
            }
            for (int i = 0; i < sections.Count; i++)
            {
                if (distances[i] < metres || distances[i] + metres > distances[^1]) continue;
                double d = f(sections[i]) - .5 * (At(distances[i] - metres) + At(distances[i] + metres));
                sum += d * d; n++;
            }
            return n == 0 ? 0 : Math.Sqrt(sum / n);
        }
        double widthCv = Cv(s => s.Width), heightCv = Cv(s => s.Height);
        double displacement = points[0].DistanceTo(points[^1]);
        double tortuosity = displacement > 0 ? length / displacement : 1;
        bool repetitive = length >= 48 && sections.Average(s => s.Width) < 24 && widthCv < .08 && heightCv < .08 &&
            sections.Average(s => s.Asymmetry) < .06 && sections.Max(s => s.Sightline) >= 64 && Relief(s => s.Floor, 8) < .4;
        return new D
        {
            ["origin"] = new A { start.Center.X, start.Center.Y, start.Center.Z }, ["samples"] = sections.Count,
            ["length_m"] = length, ["tortuosity"] = tortuosity, ["turn_radians_per_m"] = length > 0 ? turn / length : 0,
            ["width_coefficient_variation"] = widthCv, ["height_coefficient_variation"] = heightCv,
            ["floor_residual_rms_m"] = new D { ["4m"] = Relief(s => s.Floor, 4), ["8m"] = Relief(s => s.Floor, 8), ["16m"] = Relief(s => s.Floor, 16) },
            ["ceiling_residual_rms_m"] = new D { ["4m"] = Relief(s => s.Ceiling, 4), ["8m"] = Relief(s => s.Ceiling, 8), ["16m"] = Relief(s => s.Ceiling, 16) },
            ["wall_width_residual_rms_m"] = new D { ["4m"] = Relief(s => s.Width, 4), ["8m"] = Relief(s => s.Width, 8), ["16m"] = Relief(s => s.Width, 16) },
            ["relief_sampling"] = "Residual from samples interpolated at actual 4, 8 and 16 metre arc-length offsets; no recenter jumps over 4m or segments crossing solid are accepted.",
            ["repetitive_corridor"] = repetitive,
            ["classification"] = "Local >=48m trace, mean width <24m, width/height CV <.08, asymmetry <.06, >=64m sightline, and 8m floor residual <.4m. Diagnostic threshold, not an aesthetic acceptance guarantee."
        };
    }

    internal static D Topology(ICaveField field, Vector3 origin)
    {
        const int n = 16;
        var cells = new bool[n * n * n];
        int At(int x, int y, int z) => x + n * (y + n * z);
        for (int z = 0; z < n; z++) for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            cells[At(x, y, z)] = field.Sample(origin + new Vector3(x + .5f, y + .5f, z + .5f) * Voxel) < 0;
        var visited = new bool[cells.Length];
        int Components(bool air, bool diagonal, out int enclosed, out int largest)
        {
            Array.Clear(visited); int components = 0; enclosed = 0; largest = 0;
            var queue = new Queue<Vector3I>();
            for (int z = 0; z < n; z++) for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
            {
                int id = At(x, y, z); if (visited[id] || cells[id] != air) continue;
                components++; int count = 0; bool boundary = false;
                queue.Enqueue(new(x, y, z)); visited[id] = true;
                while (queue.TryDequeue(out var p))
                {
                    count++; boundary |= p.X == 0 || p.Y == 0 || p.Z == 0 || p.X == n - 1 || p.Y == n - 1 || p.Z == n - 1;
                    for (int dz = -1; dz <= 1; dz++) for (int dy = -1; dy <= 1; dy++) for (int dx = -1; dx <= 1; dx++)
                    {
                        int distance = Math.Abs(dx) + Math.Abs(dy) + Math.Abs(dz);
                        if (distance == 0 || (!diagonal && distance != 1)) continue;
                        int qx = p.X + dx, qy = p.Y + dy, qz = p.Z + dz;
                        if (qx < 0 || qy < 0 || qz < 0 || qx >= n || qy >= n || qz >= n) continue;
                        int q = At(qx, qy, qz); if (visited[q] || cells[q] != air) continue;
                        visited[q] = true; queue.Enqueue(new(qx, qy, qz));
                    }
                }
                if (!boundary) enclosed++; largest = Math.Max(largest, count);
            }
            return components;
        }
        int air6 = Components(true, false, out _, out int largestAir);
        int air26 = Components(true, true, out _, out _);
        int solid6 = Components(false, false, out int enclosedRock, out _);
        // Euler characteristic of the union of closed occupied cubes; the
        // compatible topology convention is 26-connected void / 6-connected rock.
        var vertices = new HashSet<Vector3I>();
        var edges = new HashSet<(Vector3I, int)>();
        var faces = new HashSet<(Vector3I, int)>(); int cubes = 0;
        for (int z = 0; z < n; z++) for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
        {
            if (!cells[At(x, y, z)]) continue; cubes++;
            for (int dz = 0; dz < 2; dz++) for (int dy = 0; dy < 2; dy++) for (int dx = 0; dx < 2; dx++)
                vertices.Add(new(x + dx, y + dy, z + dz));
            for (int a = 0; a < 2; a++) for (int b = 0; b < 2; b++)
            {
                edges.Add((new(x, y + a, z + b), 0)); edges.Add((new(x + a, y, z + b), 1)); edges.Add((new(x + a, y + b, z), 2));
            }
            for (int a = 0; a < 2; a++)
            { faces.Add((new(x + a, y, z), 0)); faces.Add((new(x, y + a, z), 1)); faces.Add((new(x, y, z + a), 2)); }
        }
        int euler = vertices.Count - edges.Count + faces.Count - cubes;
        int tunnels = air26 + enclosedRock - euler;
        int verticallyStacked = 0, solidRunsSurroundedByAir = 0;
        for (int z = 0; z < n; z++) for (int x = 0; x < n; x++)
        {
            int runs = 0; bool previous = false;
            for (int y = 0; y < n; y++) { bool current = cells[At(x, y, z)]; if (current && !previous) runs++; previous = current; }
            if (runs > 1) verticallyStacked++;
        }
        for (int y = 0; y < n; y++) for (int z = 0; z < n; z++)
        {
            bool seenAir = false, inRock = false;
            for (int x = 0; x < n; x++)
            {
                bool current = cells[At(x, y, z)];
                if (current) { if (inRock) solidRunsSurroundedByAir++; seenAir = true; inRock = false; }
                else if (seenAir) inRock = true;
            }
        }
        return new D
        {
            ["origin"] = new A { origin.X, origin.Y, origin.Z }, ["size_m"] = 128, ["voxel_m"] = Voxel,
            ["air_voxels"] = cubes, ["void_components_6_connected"] = air6,
            ["void_components_26_connected"] = air26, ["largest_void_component_fraction"] = Fraction(largestAir, cubes),
            ["solid_components_6_connected"] = solid6, ["enclosed_rock_components"] = enclosedRock,
            ["void_euler_characteristic"] = euler, ["local_topological_tunnels"] = tunnels,
            ["vertically_stacked_air_columns"] = verticallyStacked,
            ["solid_intervals_between_air"] = solidRunsSurroundedByAir,
            ["scope"] = "Local 128m window at 8m resolution; narrow connections can be missed. Tunnels are cubical-complex beta1, not graph edges; enclosed rock is beta2. Solid intervals include pillars/walls but are not individually classified bridges."
        };
    }

    private static D CheckMeshes(ICaveField field, GodotObject source, Vector3I[] keys, Action<bool, string> require)
    {
        int triangles = 0, reversed = 0, uncertain = 0, boundaryPairs = 0, emitted = 0;
        int unrelaxedReversed = 0;
        var reversedExamples = new A();
        var extractions=new A();
        double maxEdge = 0; var watch = System.Diagnostics.Stopwatch.StartNew();
        using var mesher = new CaveMesher { SmoothSurface = true, capture_boundary_values = true };
        using var neighbour = new CaveMesher { SmoothSurface = true, capture_boundary_values = true };
        A Extract(CaveMesher extractor,Vector3I key)
        {
            long before=GC.GetAllocatedBytesForCurrentThread();
            var timer=System.Diagnostics.Stopwatch.StartNew();var arrays=extractor.build(source,key,2);
            double elapsed=timer.Elapsed.TotalMilliseconds;
            long allocated=GC.GetAllocatedBytesForCurrentThread()-before;
            int count=arrays.Count==0?0:arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length;
            extractions.Add(new D{["chunk"]=new A{key.X,key.Y,key.Z},["extraction_ms"]=elapsed,
                ["triangles"]=count/3,["output_numeric_bytes"]=count*40L,["managed_allocated_bytes"]=allocated});
            return arrays;
        }
        foreach (var key in keys)
        {
            int reversedBefore = reversed;
            using var arrays = Extract(mesher,key);
            if (arrays.Count == 0) continue;
            emitted++; var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var normals = arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            require(vertices.Length % 3 == 0 && normals.Length == vertices.Length, "Extracted cave mesh has malformed triangle arrays");
            for (int i = 0; i < vertices.Length; i += 3)
            {
                var a = vertices[i] + mesher.origin; var b = vertices[i + 1] + mesher.origin; var c = vertices[i + 2] + mesher.origin;
                require(a.IsFinite() && b.IsFinite() && c.IsFinite(), "Non-finite extracted cave triangle");
                var cross = (c - a).Cross(b - a);
                require(cross.LengthSquared() > 0, "Degenerate extracted cave triangle");
                for (int j = 0; j < 3; j++) require(normals[i + j].IsFinite() && normals[i + j].LengthSquared() > .5f,
                    "Invalid cave normal");
                maxEdge = Math.Max(maxEdge, Math.Max(a.DistanceTo(b), Math.Max(b.DistanceTo(c), c.DistanceTo(a))));
                var middle = (a + b + c) / 3; var normal = cross.Normalized();
                // Inward-facing surface normal points toward air. Near tangencies
                // and sub-voxel features are reported as uncertain, not silently passed.
                double front = field.Sample(middle + normal * .5f), back = field.Sample(middle - normal * .5f);
                if (front > .1 && back < -.1)
                {
                    reversed++;
                    if(reversedExamples.Count<16)reversedExamples.Add(new D
                    {
                        ["chunk"]=new A{key.X,key.Y,key.Z},["a"]=new A{a.X,a.Y,a.Z},
                        ["b"]=new A{b.X,b.Y,b.Z},["c"]=new A{c.X,c.Y,c.Z},
                        ["front_field"]=front,["back_field"]=back,["field_normal_dot_face"]=field.Normal(middle).Dot(normal)
                    });
                }
                else if (!(front < -.1 && back > .1)) uncertain++;
                triangles++;
            }
            if(reversed>reversedBefore)
            {
                using var raw=new CaveMesher();
                using var unrelaxed=raw.build(source,key,2);
                if(unrelaxed.Count>0)
                {
                    var rawVertices=unrelaxed[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                    for(int i=0;i<rawVertices.Length;i+=3)
                    {
                        var a=rawVertices[i]+raw.origin;var b=rawVertices[i+1]+raw.origin;var c=rawVertices[i+2]+raw.origin;
                        var middle=(a+b+c)/3;var normal=(c-a).Cross(b-a).Normalized();
                        if(field.Sample(middle+normal*.5f)>.1&&field.Sample(middle-normal*.5f)<-.1)unrelaxedReversed++;
                    }
                }
            }
            var adjacent = key + Vector3I.Right;
            if (!field.HasChunk(adjacent)) continue;
            using var right = Extract(neighbour,adjacent);
            if (right.Count == 0 || mesher.boundary_values.Count != 6 || neighbour.boundary_values.Count != 6) continue;
            var faceA = mesher.boundary_values[1].AsFloat32Array(); var faceB = neighbour.boundary_values[0].AsFloat32Array();
            require(faceA.AsSpan().SequenceEqual(faceB), "Adjacent cave extraction lattices disagree on their shared face");
            var rv = right[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            float boundary = (key.X + 1) * 64;
            var va = vertices.Select(v => v + mesher.origin).Where(v => Math.Abs(v.X - boundary) < .00001f).ToHashSet();
            var vb = rv.Select(v => v + neighbour.origin).Where(v => Math.Abs(v.X - boundary) < .00001f).ToHashSet();
            require(va.SetEquals(vb), "Adjacent cave meshes expose different shared-face crossing vertices");
            boundaryPairs++;
        }
        require(reversed == 0, "Extracted cave mesh has field-confirmed reversed triangles: " + reversed);
        return new D { ["selected_chunks"] = keys.Length, ["nonempty_meshes"] = emitted, ["triangles"] = triangles,
            ["field_confirmed_reversed_triangles"] = reversed, ["orientation_uncertain_triangles"] = uncertain,
            ["reversed_examples"]=reversedExamples,["unrelaxed_reversed_in_affected_chunks"]=unrelaxedReversed,["chunk_keys"]=Vectors(keys),
            ["verified_shared_faces"] = boundaryPairs, ["maximum_triangle_edge_m"] = maxEdge,
            ["production_extractions"]=extractions,
            ["extraction_measurement_scope"]="Production 2m CPU extraction including normals, smoothing and packed-array output; separate from field generation, geometry inspection and live physics attachment. Output numeric bytes count positions, normals and colors; allocation counts are current-thread managed allocations, not total memory.",
            ["mesh_step_m"] = 2, ["elapsed_ms"] = watch.Elapsed.TotalMilliseconds,
            ["collision_scope"] = "These are the production mesher's collision-source triangles. Live physics attachment and character clearance require the separate runtime checks." };
    }

    internal static D Similarity(IReadOnlyList<double[]> descriptors)
    {
        if (descriptors.Count < 2) return new D { ["pairs"] = 0 };
        int dimensions = descriptors[0].Length;
        var scales = new double[dimensions];
        for (int i = 0; i < dimensions; i++)
        {
            double mean = descriptors.Average(d => d[i]);
            scales[i] = Math.Sqrt(descriptors.Sum(d => (d[i] - mean) * (d[i] - mean)) / descriptors.Count);
        }
        var distances = new List<double>();
        for (int a = 0; a < descriptors.Count; a++) for (int b = a + 1; b < descriptors.Count; b++)
        {
            double sum = 0;
            for (int i = 0; i < dimensions; i++) { double delta = (descriptors[a][i] - descriptors[b][i]) / Math.Max(scales[i], 1e-6); sum += delta * delta; }
            distances.Add(Math.Sqrt(sum / dimensions));
        }
        return new D { ["pairs"] = distances.Count, ["standardized_morphology_distance"] = Distribution(distances),
            ["near_duplicate_fraction_below_0_1"] = (double)distances.Count(d => d < .1) / distances.Count,
            ["scope"] = "Distance between available enclosed-underground geometry distribution descriptors, standardized within this sample. Cases without an enclosed section remain in the cohort and are reported unavailable, never assigned zero dimensions. A diagnostic for similar outputs, not proof of perceptual uniqueness." };
    }
}

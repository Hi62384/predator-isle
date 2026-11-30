using Godot;
using System;

namespace PredatorIsle.Caves;

/// <summary>
/// Seeded material and hydraulic conditions in world coordinates. These are
/// formation inputs, not room identifiers or a choice of chamber templates.
/// All noise is bounded, aperiodic value noise with continuous first derivatives.
/// </summary>
internal static class CaveGeology
{
    internal static double Hash(long x, long y, long z, long seed)
    {
        ulong h = unchecked((ulong)x * 0x9e3779b185ebca87UL ^ (ulong)y * 0xc2b2ae3d27d4eb4fUL ^
                            (ulong)z * 0x165667b19e3779f9UL ^ (ulong)seed);
        h ^= h >> 30; h = unchecked(h * 0xbf58476d1ce4e5b9UL);
        h ^= h >> 27; h = unchecked(h * 0x94d049bb133111ebUL); h ^= h >> 31;
        return (h >> 11) * (1.0 / 9007199254740992.0);
    }

    private readonly record struct Noise(double Value, Vector3 Gradient);
    internal static double Sample(Vector3 point, long seed, double scale)
    {
        double x = point.X / scale, y = point.Y / scale, z = point.Z / scale;
        long ix = (long)Math.Floor(x), iy = (long)Math.Floor(y), iz = (long)Math.Floor(z);
        double u = Fade(x - ix), v = Fade(y - iy), w = Fade(z - iz);
        return Lerp(Lerp(Lerp(Hash(ix, iy, iz, seed), Hash(ix + 1, iy, iz, seed), u),
                Lerp(Hash(ix, iy + 1, iz, seed), Hash(ix + 1, iy + 1, iz, seed), u), v),
            Lerp(Lerp(Hash(ix, iy, iz + 1, seed), Hash(ix + 1, iy, iz + 1, seed), u),
                Lerp(Hash(ix, iy + 1, iz + 1, seed), Hash(ix + 1, iy + 1, iz + 1, seed), u), v), w);
    }

    // The analytic gradient reuses the same eight lattice values. Fracture
    // direction therefore follows the fracture field instead of unrelated RNG.
    private static Noise SampleGradient(Vector3 point, long seed, double scale)
    {
        double x = point.X / scale, y = point.Y / scale, z = point.Z / scale;
        long ix = (long)Math.Floor(x), iy = (long)Math.Floor(y), iz = (long)Math.Floor(z);
        double tx = x - ix, ty = y - iy, tz = z - iz;
        double u = Fade(tx), v = Fade(ty), w = Fade(tz);
        double du = 6 * tx * (1 - tx) / scale, dv = 6 * ty * (1 - ty) / scale,
            dw = 6 * tz * (1 - tz) / scale;
        double a = Hash(ix, iy, iz, seed), b = Hash(ix + 1, iy, iz, seed),
            c = Hash(ix, iy + 1, iz, seed), d = Hash(ix + 1, iy + 1, iz, seed),
            e = Hash(ix, iy, iz + 1, seed), f = Hash(ix + 1, iy, iz + 1, seed),
            g = Hash(ix, iy + 1, iz + 1, seed), h = Hash(ix + 1, iy + 1, iz + 1, seed);
        double ab = Lerp(a, b, u), cd = Lerp(c, d, u), ef = Lerp(e, f, u), gh = Lerp(g, h, u);
        return new Noise(Lerp(Lerp(ab, cd, v), Lerp(ef, gh, v), w), new Vector3(
            (float)(Lerp(Lerp(b - a, d - c, v), Lerp(f - e, h - g, v), w) * du),
            (float)(Lerp(cd - ab, gh - ef, w) * dv),
            (float)((Lerp(ef, gh, v) - Lerp(ab, cd, v)) * dw)));
    }

    /// <summary>Dimensionless material properties, except displacement in metres.</summary>
    internal readonly record struct Rock(
        double Solubility, double Discharge, double Fracture, double Bedding, Vector3 Grain,
        double Hardness, double Density, double Mineral, double Anisotropy,
        double Weakness, double Collapse, double Expansion, double Connectivity,
        double HydraulicHead, double SurfaceDeformation, Vector3 FractureNormal,
        double BedPhase, Vector3 BedNormal, double Cementation)
    {
        internal double Dissolution => Solubility * (.22 + .78 * Discharge) * (1 - .42 * Hardness);
        internal double Permeability => Math.Clamp((.08 + .44 * Fracture + .23 * Weakness +
            .25 * Solubility - .13 * Density) * (1 - .72 * Cementation * (1 - .85 * Fracture)), .025, 1);
        internal double Resistance => Hardness * (.38 + .62 * Density) * (1 - .62 * Solubility);
    }

    internal static Rock At(Vector3 position, long seed)
    {
        // Formation-scale displacement bends beds and moves the joint fields.
        // Its amplitude is finite and independent of discovery and region IDs.
        double surfaceDeformation = (Sample(position, seed + 191, 790) - .5) * 80;
        var warped = position + new Vector3(
            (float)(Sample(position, seed + 11, 430) - .5),
            (float)(Sample(position, seed + 23, 360) - .5 + surfaceDeformation / 320),
            (float)(Sample(position, seed + 37, 470) - .5)) * 112;
        double formation = Sample(warped, seed + 71, 610);
        double mineral = Sample(warped, seed + 72, 130);
        double hardness = Math.Clamp(.12 + .63 * (1 - formation) + .25 * mineral, 0, 1);
        double density = Math.Clamp(.24 + .48 * Sample(warped, seed + 79, 245) + .28 * hardness, 0, 1);
        double soluble = Math.Clamp(.12 + .71 * formation + .17 * (1 - mineral), 0, 1);
        var fractureField = SampleGradient(warped, seed + 103, 155);
        var secondaryFault = SampleGradient(warped, seed + 107, 73);
        double fracture = Math.Clamp(1 - Math.Abs(fractureField.Value - .5) * 4.3, 0, 1);
        fracture = Math.Max(fracture * .86, Math.Clamp(1 - Math.Abs(secondaryFault.Value - .5) * 7, 0, 1) * .72);
        var normal = fractureField.Gradient + secondaryFault.Gradient * .35f;
        if (normal.LengthSquared() < 1e-12f) normal = new Vector3(.71f, .23f, .67f);
        normal = normal.Normalized();
        // Folded beds have a long horizontal and short vertical correlation
        // length. They create resistant shelves as well as soluble seams.
        var beddingCoordinates = new Vector3(warped.X * .36f,
            warped.Y * 2.7f + (float)(Sample(warped, seed + 113, 320) - .5) * 110,
            warped.Z * .36f);
        var bedField = SampleGradient(beddingCoordinates, seed + 127, 104);
        double bed = bedField.Value;
        var bedNormal = bedField.Gradient * new Vector3(.36f, 2.7f, .36f);
        if (bedNormal.LengthSquared() < 1e-12f) bedNormal = Vector3.Up;
        bedNormal = bedNormal.Normalized();
        // A material gradient may point toward either side of a bed. Give
        // roof/floor constraints a canonical upward orientation so roof
        // collapse never switches to the lower face when the gradient flips.
        if (bedNormal.Y < 0) bedNormal = -bedNormal;
        double bedding = 1 - Math.Abs(2 * bed - 1);
        hardness = Math.Clamp(hardness + (bed - .5) * .24, 0, 1);
        soluble = Math.Clamp(soluble + (.5 - bed) * .28, 0, 1);
        // Mineral cement creates real resistant strata inside otherwise
        // soluble formations. A small additive hardness perturbation left
        // large source cavities chemically homogeneous and unable to retain
        // internal beds. This mixture changes the rock, not surface noise.
        double cementPhase = Math.Clamp((bed - .54) / .25, 0, 1);
        double cement = Fade(cementPhase) * (.55 + .45 * mineral);
        hardness = Lerp(hardness, .96, cement);
        density = Lerp(density, .94, cement * .8);
        soluble *= 1 - .88 * cement;
        var hydraulic = SampleGradient(new Vector3(warped.X, warped.Y * 1.6f, warped.Z), seed + 83, 255);
        double discharge = Math.Clamp(.15 + .6 * hydraulic.Value + .25 * fracture, 0, 1);
        var flow = -hydraulic.Gradient;
        flow.Y = flow.Y * 1.6f - .00024f;
        // Apply a permeability tensor to historical hydraulic forcing.
        // Soluble beds carry lateral flow; fractures retain their independent
        // orientation and can breach cemented beds to connect steep levels.
        // No walking-grade or horizontal-route rule constrains this field.
        double matrixConductivity = .035 + .11 * soluble * (1 - .7 * density);
        double fractureConductivity = .08 + 1.9 * fracture * fracture * (1 - .45 * hardness);
        double bedConductivity = (.12 + 2.8 * bedding * bedding * soluble) *
            (1 - .55 * density) * (1 - .8 * cement);
        var fractureFlow = flow - normal * flow.Dot(normal);
        var bedFlow = flow - bedNormal * flow.Dot(bedNormal);
        var grain = flow * (float)matrixConductivity + fractureFlow * (float)fractureConductivity +
            bedFlow * (float)bedConductivity;
        if (grain.LengthSquared() < 1e-12f) grain = normal.Cross(Vector3.Up);
        if (grain.LengthSquared() < 1e-12f) grain = Vector3.Right;
        grain = grain.Normalized();
        double anisotropy = Math.Clamp(.18 + .5 * fracture + .32 * bedding, 0, 1);
        double weakness = Math.Clamp(.51 * fracture + .34 * (1 - hardness) + .15 * (1 - density), 0, 1);
        double collapse = Math.Clamp(weakness * (1 - .48 * density) * (.3 + .7 * discharge), 0, 1);
        double expansion = Math.Clamp(soluble * discharge * (1 - hardness * .47) + collapse * .3, 0, 1);
        double connectivity = Math.Clamp(.5 * fracture + .32 * weakness + .18 * discharge, 0, 1);
        return new Rock(soluble, discharge, fracture, bedding, grain, hardness, density, mineral,
            anisotropy, weakness, collapse, expansion, connectivity,
            hydraulic.Value + position.Y * .00014,
            surfaceDeformation, normal, bed, bedNormal, cement);
    }

    private static double Fade(double t) => t * t * (3 - 2 * t);
    private static double Lerp(double a, double b, double t) => a + (b - a) * t;
}

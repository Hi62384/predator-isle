using System;
using System.Numerics;

namespace PredatorIsle.Checks;

/// <summary>
/// Finds repeated, locally parallel cloud slices without treating a smooth
/// horizon or a single long cloud edge as a banding defect. Rotation-invariant
/// spectral concentration is measured in bounded, overlapping 64-pixel tiles.
/// Broad slices use display luminance at a common 480-pixel width; fine
/// integration ridges are checked independently at native capture resolution.
/// </summary>
public static class SkyBandingMetrics
{
    public readonly record struct Result(double Coherence, int Candidates, int Tiles);
    public const double MaximumCoherence = .92;
    public const double MaximumFineCoherence = .70;
    private const int TileSize = 64;

    public static Result Measure(double[] luminance, int width, int height,
        Func<int, int, bool>? includeCenter = null) =>
        MeasureBand(luminance, width, height, includeCenter, 6, .006, 1, 18, 3);

    public static Result MeasureFine(double[] luminance, int width, int height,
        Func<int, int, bool>? includeCenter = null) =>
        MeasureBand(luminance, width, height, includeCenter, 2, .002, 4, 28, 8);

    private static Result MeasureBand(double[] luminance, int width, int height,
        Func<int, int, bool>? includeCenter, double broadSigma, double minimumRms,
        int minimumRadius, int maximumRadius, int minimumPeakRadius)
    {
        if (width < TileSize || height < TileSize || luminance.Length != width * height)
            throw new ArgumentException("Banding input must contain complete 64-pixel tiles.");

        var fine = Blur(luminance, width, height, .5);
        var broad = Blur(luminance, width, height, broadSigma);
        for (int i = 0; i < fine.Length; i++) fine[i] -= broad[i];
        var taper = new double[TileSize];
        for (int i = 0; i < TileSize; i++)
            taper[i] = .5 - .5 * Math.Cos(2 * Math.PI * i / (TileSize - 1));
        var spectrum = new Complex[TileSize * TileSize];
        var line = new Complex[TileSize];
        var power = new double[spectrum.Length];
        double maximum = 0;
        int candidates = 0, tiles = 0;
        for (int top = 2; top + TileSize < height - 2; top += 8)
        for (int left = 2; left + TileSize < width - 2; left += 12)
        {
            if (includeCenter != null && !includeCenter(left + TileSize / 2, top + TileSize / 2))
                continue;
            tiles++;
            double energy = 0;
            for (int y = 0; y < TileSize; y++)
            for (int x = 0; x < TileSize; x++)
            {
                double value = fine[(top + y) * width + left + x] * taper[x] * taper[y];
                spectrum[y * TileSize + x] = new Complex(value, 0);
                energy += value * value;
            }
            // Sub-visible structure and output dithering are not cloud bands.
            if (Math.Sqrt(energy / spectrum.Length) < minimumRms) continue;
            for (int y = 0; y < TileSize; y++)
            {
                Array.Copy(spectrum, y * TileSize, line, 0, TileSize);
                Fft(line);
                Array.Copy(line, 0, spectrum, y * TileSize, TileSize);
            }
            for (int x = 0; x < TileSize; x++)
            {
                for (int y = 0; y < TileSize; y++) line[y] = spectrum[y * TileSize + x];
                Fft(line);
                for (int y = 0; y < TileSize; y++) spectrum[y * TileSize + x] = line[y];
            }
            double total = 0, peakPower = 0;
            int peakX = 0, peakY = 0, peakRadiusSquared = 0;
            for (int y = 0; y < TileSize; y++)
            for (int x = 0; x < TileSize; x++)
            {
                int fx = x <= TileSize / 2 ? x : x - TileSize;
                int fy = y <= TileSize / 2 ? y : y - TileSize;
                int radiusSquared = fx * fx + fy * fy;
                var value = spectrum[y * TileSize + x];
                double p = radiusSquared >= minimumRadius * minimumRadius && radiusSquared <= maximumRadius * maximumRadius
                    ? value.Real * value.Real + value.Imaginary * value.Imaginary : 0;
                power[y * TileSize + x] = p;
                total += p;
                if (p <= peakPower) continue;
                peakPower = p;
                peakX = x;
                peakY = y;
                peakRadiusSquared = radiusSquared;
            }
            // Keep the lower passband power in the denominator, even below
            // the minimum peak frequency, to distinguish isolated edges.
            if (peakRadiusSquared < minimumPeakRadius * minimumPeakRadius || total <= 0) continue;
            candidates++;
            double concentrated = 0;
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
                concentrated += power[((peakY + y + TileSize) % TileSize) * TileSize
                    + (peakX + x + TileSize) % TileSize];
            // Real-valued input has an equal, opposite-frequency peak.
            maximum = Math.Max(maximum, Math.Min(1, 2 * concentrated / total));
        }
        return new Result(maximum, candidates, tiles);
    }

    private static double[] Blur(double[] input, int width, int height, double sigma)
    {
        int radius = (int)Math.Ceiling(sigma * 4);
        var kernel = new double[2 * radius + 1];
        double sum = 0;
        for (int i = -radius; i <= radius; i++)
        {
            double weight = Math.Exp(-i * i / (2 * sigma * sigma));
            kernel[i + radius] = weight;
            sum += weight;
        }
        for (int i = 0; i < kernel.Length; i++) kernel[i] /= sum;
        var horizontal = new double[input.Length];
        var result = new double[input.Length];
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            double value = 0;
            for (int i = -radius; i <= radius; i++)
                value += kernel[i + radius] * input[y * width + Math.Clamp(x + i, 0, width - 1)];
            horizontal[y * width + x] = value;
        }
        for (int y = 0; y < height; y++)
        for (int x = 0; x < width; x++)
        {
            double value = 0;
            for (int i = -radius; i <= radius; i++)
                value += kernel[i + radius] * horizontal[Math.Clamp(y + i, 0, height - 1) * width + x];
            result[y * width + x] = value;
        }
        return result;
    }

    // In-place radix-two FFT: O(64 log 64), with one reusable line buffer.
    private static void Fft(Complex[] values)
    {
        for (int i = 1, j = 0; i < values.Length; i++)
        {
            int bit = values.Length >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) (values[i], values[j]) = (values[j], values[i]);
        }
        for (int length = 2; length <= values.Length; length <<= 1)
        {
            var step = Complex.FromPolarCoordinates(1, -2 * Math.PI / length);
            for (int start = 0; start < values.Length; start += length)
            {
                var phase = Complex.One;
                for (int i = 0; i < length / 2; i++)
                {
                    var even = values[start + i];
                    var odd = values[start + i + length / 2] * phase;
                    values[start + i] = even + odd;
                    values[start + i + length / 2] = even - odd;
                    phase *= step;
                }
            }
        }
    }
}

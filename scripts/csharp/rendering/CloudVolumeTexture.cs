using Godot;
using System;

namespace PredatorIsle.Rendering;

/// <summary>Reconstructs the baked periodic density volume once, including
/// true three-dimensional mip levels. A 2D atlas cannot filter between its
/// slices when a grazing cloud ray covers many voxels.</summary>
internal static class CloudVolumeTexture
{
    internal const int Size = 32;

    internal static ImageTexture3D Create(Texture2D atlas)
    {
        using var image = atlas.GetImage();
        if (image == null || image.GetWidth() != 272 || image.GetHeight() != 136)
            throw new InvalidOperationException("The cloud density atlas must be 272 by 136 pixels.");
        if (image.IsCompressed() && image.Decompress() != Error.Ok)
            throw new InvalidOperationException("The cloud density atlas could not be decompressed.");
        image.Convert(Image.Format.Rgba8);
        byte[] source = image.GetData();
        byte[] level = new byte[Size * Size * Size * 4];
        for (int z = 0; z < Size; z++)
        for (int y = 0; y < Size; y++)
        {
            int from = (((z / 8) * 34 + y + 1) * 272 + (z % 8) * 34 + 1) * 4;
            Buffer.BlockCopy(source, from, level, (z * Size + y) * Size * 4, Size * 4);
        }
        var slices = new Godot.Collections.Array<Image>();
        try
        {
            for (int size = Size; size >= 1; size /= 2)
            {
                for (int z = 0; z < size; z++)
                {
                    byte[] pixels = new byte[size * size * 4];
                    Buffer.BlockCopy(level, z * pixels.Length, pixels, 0, pixels.Length);
                    slices.Add(Image.CreateFromData(size, size, false, Image.Format.Rgba8, pixels));
                }
                if (size > 1) level = Downsample(level, size);
            }
            var texture = new ImageTexture3D();
            if (texture.Create(Image.Format.Rgba8, Size, Size, Size, true, slices) != Error.Ok)
            {
                texture.Dispose();
                throw new InvalidOperationException("Could not create the filtered cloud density volume.");
            }
            return texture;
        }
        finally
        {
            foreach (var slice in slices) slice.Dispose();
        }
    }

    internal static byte[] Downsample(byte[] source, int size)
    {
        if (size < 2 || (size & (size - 1)) != 0 || source.Length != size * size * size * 4)
            throw new ArgumentException("Cloud mip levels must be complete power-of-two RGBA volumes.");
        int next = size / 2;
        byte[] result = new byte[next * next * next * 4];
        for (int z = 0; z < next; z++)
        for (int y = 0; y < next; y++)
        for (int x = 0; x < next; x++)
        for (int channel = 0; channel < 4; channel++)
        {
            int sum = 0;
            for (int dz = 0; dz < 2; dz++)
            for (int dy = 0; dy < 2; dy++)
            for (int dx = 0; dx < 2; dx++)
                sum += source[(((z * 2 + dz) * size + y * 2 + dy) * size + x * 2 + dx) * 4 + channel];
            result[((z * next + y) * next + x) * 4 + channel] = (byte)((sum + 4) / 8);
        }
        return result;
    }
}

using System;
using System.Collections.Generic;
using Godot;

namespace PredatorIsle.ItemStudio;

/// <summary>Smooths shared positions while preserving deliberate hard edges.</summary>
public partial class ItemSelectiveNormals : RefCounted
{
    public ArrayMesh SmoothCurves(Mesh mesh, double maxAngleDegrees)
    {
        var result = new ArrayMesh();
        double limit = Math.Cos(Math.PI * maxAngleDegrees / 180.0);
        for (int surface = 0; surface < mesh.GetSurfaceCount(); surface++)
        {
            using var arrays = mesh.SurfaceGetArrays(surface);
            using var vertexValue = arrays[(int)Mesh.ArrayType.Vertex];
            using var normalValue = arrays[(int)Mesh.ArrayType.Normal];
            Vector3[] vertices = vertexValue.AsVector3Array();
            Vector3[] normals = normalValue.AsVector3Array();
            var groups = new Dictionary<(long X, long Y, long Z), List<int>>();
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 point = vertices[i];
                var key = (Quantize(point.X), Quantize(point.Y), Quantize(point.Z));
                if (!groups.TryGetValue(key, out var indices))
                {
                    indices = new List<int>();
                    groups.Add(key, indices);
                }
                indices.Add(i);
            }

            var output = (Vector3[])normals.Clone();
            foreach (List<int> indices in groups.Values)
            {
                foreach (int i in indices)
                {
                    Vector3 sum = Vector3.Zero;
                    var unique = new List<Vector3>();
                    foreach (int j in indices)
                    {
                        Vector3 normal = normals[j];
                        if (normals[i].Dot(normal) < limit)
                            continue;

                        bool found = false;
                        foreach (Vector3 other in unique)
                        {
                            if (other.Dot(normal) > 0.999999)
                            {
                                found = true;
                                break;
                            }
                        }
                        if (!found)
                        {
                            unique.Add(normal);
                            sum += normal;
                        }
                    }

                    if (sum.LengthSquared() > 0.1)
                        output[i] = sum.Normalized();
                }
            }

            arrays[(int)Mesh.ArrayType.Normal] = output;
            using var temporary = new ArrayMesh();
            temporary.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arrays);
            using var tool = new SurfaceTool();
            tool.CreateFrom(temporary, 0);
            tool.GenerateTangents();
            tool.Commit(result);
            result.SurfaceSetMaterial(surface, mesh.SurfaceGetMaterial(surface));
        }
        return result;
    }

    private static long Quantize(float value) =>
        (long)Math.Round((double)value * 10000000, MidpointRounding.AwayFromZero);
}

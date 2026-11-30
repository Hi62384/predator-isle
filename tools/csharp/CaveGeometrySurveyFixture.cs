using Godot;
using System;
using PredatorIsle.Caves;
using A = Godot.Collections.Array;

namespace PredatorIsle.Checks;

/// <summary>Independent analytic shapes validate the measurement instrument.</summary>
internal partial class CaveGeometrySurveyFixture : RefCounted, ICaveField
{
    internal Func<Vector3, double> Sampler = _ => 1;
    public double Sample(Vector3 point) => Sampler(point);
    public Vector3 Normal(Vector3 p)
    {
        const float e = .01f;
        return -new Vector3((float)(Sample(p + Vector3.Right * e) - Sample(p - Vector3.Right * e)),
            (float)(Sample(p + Vector3.Up * e) - Sample(p - Vector3.Up * e)),
            (float)(Sample(p + Vector3.Back * e) - Sample(p - Vector3.Back * e))).Normalized();
    }
    public bool HasChunk(Vector3I key) => true;
    public A PreciseShores { get; } = new();
    public bool HasSurfaceColumn(Vector2I column) => false;
    public double SurfaceHeight(Vector2 point) => 1000;
}

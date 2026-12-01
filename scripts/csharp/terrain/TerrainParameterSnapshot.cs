using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Terrain;

/// <summary>Numeric controls from the worker's retained preset; refreshed when that worker is configured.</summary>
internal sealed class TerrainParameterSnapshot
{
    private readonly Dictionary<string, double> _numbers = new();
    public double this[string key] => _numbers[key];
    public void Capture(Resource settings, string prefix = "")
    {
        _numbers.Clear();
        foreach (var property in settings.GetPropertyList())
        {
            var type = (Variant.Type)property["type"].AsInt32();
            if (type is not (Variant.Type.Float or Variant.Type.Int)) continue;
            string name = property["name"].AsString();
            if (!name.StartsWith(prefix, StringComparison.Ordinal)) continue;
            var value=settings.Get(name);
            if(value.VariantType is not (Variant.Type.Float or Variant.Type.Int))
                throw new InvalidOperationException($"Terrain numeric setting '{name}' returned {value.VariantType} from {settings.GetType().FullName} instance {settings.GetInstanceId()} (native references {settings.GetReferenceCount()}); expected {type}.");
            _numbers[name[prefix.Length..]] = value.AsDouble();
        }
    }
}

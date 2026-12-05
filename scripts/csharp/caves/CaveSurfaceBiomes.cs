using Godot;
using System.Collections.Generic;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;
public partial class CaveSurfaceBiomes : RefCounted
{
    public D bind(A arrays, GodotObject field, Vector3I key) => bind(arrays, field, key, new A());
    public D bind(A arrays, GodotObject field, Vector3I key, A chosen_ids)
        => BindWithCache(arrays, field, key, chosen_ids, new Dictionary<Vector3, Vector4>());

    // Portal material groups in one cell often share boundary vertices. Their
    // biome field and chosen IDs are identical, so reuse those exact weights
    // across groups as well as within each group. The cache belongs to one
    // cell invocation and is never shared between workers or biome sets.
    internal D BindWithCache(A arrays, GodotObject field, Vector3I key, A chosen_ids,
        Dictionary<Vector3, Vector4> cache)
    {
        var native = field as CaveField; var ids = chosen_ids.Count > 0 ? chosen_ids : native != null ? native.biome_ids_for_cell(key) : field.Call("biome_ids_for_cell", key).AsGodotArray();
        if (ids.Count > 4) return new D { ["valid"] = false, ["reason"] = "More than four surface-biome overlaps in one cave cell", ["arrays"] = new A(), ["ids"] = ids };
        if (ids.Count == 0 || arrays.Count == 0) return new D { ["valid"] = true, ["arrays"] = arrays, ["ids"] = ids };
        var sampler=native is null?null:new CaveFieldBiomes.WeightSampler(native,ids);
        var output = arrays.Duplicate(); var vertices = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array(); var first = new Vector2[vertices.Length]; var second = new Vector2[vertices.Length]; var origin = (Vector3)key * 64;
        for (int i = 0; i < vertices.Length; i++)
        {
            var point = vertices[i] + origin;
            if (!cache.TryGetValue(point, out var weights)) { weights = sampler is not null ? sampler.Sample(point) : field.Call("biome_weights_at", point, ids).AsVector4(); cache[point] = weights; }
            first[i] = new Vector2(weights.X, weights.Y); second[i] = new Vector2(weights.Z, weights.W);
        }
        output[(int)Mesh.ArrayType.TexUV] = first; output[(int)Mesh.ArrayType.TexUV2] = second; return new D { ["valid"] = true, ["arrays"] = output, ["ids"] = ids };
    }
}

using Godot;

namespace PredatorIsle.ItemStudio;

public partial class ItemSurfaceBuilder : RefCounted
{
    public ArrayMesh BuildSurface(Godot.Collections.Array vertices, Godot.Collections.Array uvs, bool smooth)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        surface.SetSmoothGroup(smooth ? 0u : uint.MaxValue);
        for (int index = 0; index < vertices.Count; index++)
        {
            surface.SetUV(uvs[index].AsVector2());
            surface.AddVertex(vertices[index].AsVector3());
        }

        surface.GenerateNormals();
        surface.GenerateTangents();
        surface.Index();
        return surface.Commit();
    }
}

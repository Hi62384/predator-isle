using System;
using System.Collections.Generic;

namespace PredatorIsle.Player;

internal enum ResourceKind { None, Wood, Stone, IronOre, Iron, Fiber, Rope, Leather }

internal readonly record struct ResourceDefinition(ResourceKind Kind, string Name, string Description, int Space, string Color);

internal static class InventoryResources
{
    internal static readonly IReadOnlyList<ResourceDefinition> All = Array.AsReadOnly(new[]
    {
        new ResourceDefinition(ResourceKind.Wood, "Wood", "Rough-cut timber for tools, structures and fuel.", 1, "bf9260"),
        new ResourceDefinition(ResourceKind.Stone, "Stone", "Dense, weathered rock used for construction and primitive tools.", 2, "a9b3b6"),
        new ResourceDefinition(ResourceKind.IronOre, "Iron ore", "Unrefined mineral with iron-rich deposits; ready for smelting.", 3, "c58a69"),
        new ResourceDefinition(ResourceKind.Iron, "Iron", "Refined metal stock for durable equipment and components.", 2, "b8c9cc"),
        new ResourceDefinition(ResourceKind.Fiber, "Fiber", "Harvested plant strands for weaving and binding.", 1, "aaba7b"),
        new ResourceDefinition(ResourceKind.Rope, "Rope", "Twisted fibers made into strong, flexible cordage.", 2, "d2b58a"),
        new ResourceDefinition(ResourceKind.Leather, "Leather", "Worked hide for protective equipment and flexible materials.", 2, "b87b59")
    });

    internal static bool IsValid(ResourceKind kind) => (int)kind >= 1 && (int)kind <= All.Count;
    internal static ResourceDefinition Get(ResourceKind kind) =>
        IsValid(kind) ? All[(int)kind - 1] : throw new ArgumentOutOfRangeException(nameof(kind));
}

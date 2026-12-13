using System;
using System.Collections.Generic;

namespace PredatorIsle.Player;

internal readonly record struct InventoryAddress(bool Quick, int Index)
{
    internal static InventoryAddress Backpack(int index) => new(false, index);
    internal static InventoryAddress Hotbar(int index) => new(true, index);
}

internal readonly record struct ItemStack(ResourceKind Kind, int Quantity)
{
    internal bool IsEmpty => Quantity <= 0;
    internal int Space => IsEmpty ? 0 : InventoryResources.Get(Kind).Space * Quantity;
}

/// <summary>
/// Single source of truth for backpack and hotbar. Rows are presentation/storage addresses,
/// never a capacity limit. Empty rows are trimmed only at the tail; occupied addresses stay put.
/// </summary>
internal sealed class SpaceInventory
{
    internal const int Columns = 6, MinimumRows = 3, QuickSlots = 9, DefaultCapacity = 1000;
    private readonly List<ItemStack> backpack = new();
    private readonly ItemStack[] hotbar = new ItemStack[QuickSlots];
    internal int Capacity { get; }
    internal int UsedSpace { get; private set; }
    internal int FreeSpace => Capacity - UsedSpace;
    internal int BackpackSlots => backpack.Count;
    internal int Revision { get; private set; }
    internal event Action? Changed;

    internal SpaceInventory(int capacity = DefaultCapacity)
    {
        if (capacity < 1) throw new ArgumentOutOfRangeException(nameof(capacity));
        Capacity = capacity;
        AppendRows(MinimumRows);
    }

    internal static SpaceInventory WithTestResources()
    {
        var result = new SpaceInventory();
        int[] quantities = { 120, 100, 50, 25, 80, 20, 20 };
        foreach (var definition in InventoryResources.All)
            result.Add(definition.Kind, quantities[(int)definition.Kind - 1]);
        return result;
    }

    internal bool IsAddress(InventoryAddress address) =>
        address.Index >= 0 && address.Index < (address.Quick ? hotbar.Length : backpack.Count);

    internal ItemStack At(InventoryAddress address) =>
        !IsAddress(address) ? default : address.Quick ? hotbar[address.Index] : backpack[address.Index];

    private void Set(InventoryAddress address, ItemStack stack)
    {
        if (address.Quick) hotbar[address.Index] = stack;
        else backpack[address.Index] = stack;
    }

    internal int Count(ResourceKind kind)
    {
        int total = 0;
        foreach (var stack in backpack) if (stack.Kind == kind) total += stack.Quantity;
        foreach (var stack in hotbar) if (stack.Kind == kind) total += stack.Quantity;
        return total;
    }

    internal int CanAdd(ResourceKind kind, int requested) =>
        requested <= 0 || !InventoryResources.IsValid(kind) ? 0 :
            Math.Min(requested, FreeSpace / InventoryResources.Get(kind).Space);

    internal int Add(ResourceKind kind, int requested)
    {
        int accepted = CanAdd(kind, requested);
        if (accepted == 0) return 0;
        int index = backpack.FindIndex(stack => stack.Kind == kind && !stack.IsEmpty);
        if (index < 0) index = FirstEmpty();
        var previous = backpack[index];
        backpack[index] = new ItemStack(kind, previous.Quantity + accepted);
        UsedSpace += accepted * InventoryResources.Get(kind).Space;
        Publish();
        return accepted;
    }

    internal bool CanMove(InventoryAddress source, InventoryAddress target, int quantity)
    {
        if (!IsAddress(source) || !IsAddress(target) || source == target || quantity <= 0) return false;
        var from = At(source);
        var to = At(target);
        return !from.IsEmpty && quantity <= from.Quantity &&
            (to.IsEmpty || to.Kind == from.Kind || quantity == from.Quantity);
    }

    internal bool Move(InventoryAddress source, InventoryAddress target, int quantity)
    {
        if (!CanMove(source, target, quantity)) return false;
        var from = At(source);
        var to = At(target);
        if (to.IsEmpty || to.Kind == from.Kind)
        {
            Set(target, new ItemStack(from.Kind, to.Quantity + quantity));
            Set(source, quantity == from.Quantity ? default : new ItemStack(from.Kind, from.Quantity - quantity));
        }
        else
        {
            Set(target, from);
            Set(source, to);
        }
        Publish();
        return true;
    }

    internal bool Split(InventoryAddress source, int quantity)
    {
        var stack = At(source);
        if (quantity <= 0 || quantity >= stack.Quantity) return false;
        return Move(source, InventoryAddress.Backpack(FirstEmpty()), quantity);
    }

    internal bool Remove(InventoryAddress source, ResourceKind expectedKind, int quantity)
    {
        var stack = At(source);
        if (stack.Kind != expectedKind || quantity <= 0 || quantity > stack.Quantity) return false;
        Set(source, stack.Quantity == quantity ? default : new ItemStack(stack.Kind, stack.Quantity - quantity));
        UsedSpace -= quantity * InventoryResources.Get(stack.Kind).Space;
        Publish();
        return true;
    }

    internal bool RemoveResource(ResourceKind kind, int quantity)
    {
        if (!InventoryResources.IsValid(kind) || quantity <= 0 || Count(kind) < quantity) return false;
        int remaining = quantity;
        // Backpack first so a resource-list drop preserves assigned quick items if possible.
        for (int i = 0; i < backpack.Count && remaining > 0; i++)
            remaining = Consume(InventoryAddress.Backpack(i), kind, remaining);
        for (int i = 0; i < hotbar.Length && remaining > 0; i++)
            remaining = Consume(InventoryAddress.Hotbar(i), kind, remaining);
        UsedSpace -= quantity * InventoryResources.Get(kind).Space;
        Publish();
        return true;
    }

    private int Consume(InventoryAddress address, ResourceKind kind, int remaining)
    {
        var stack = At(address);
        if (stack.Kind != kind || stack.IsEmpty) return remaining;
        int amount = Math.Min(remaining, stack.Quantity);
        Set(address, amount == stack.Quantity ? default : new ItemStack(kind, stack.Quantity - amount));
        return remaining - amount;
    }

    private int FirstEmpty()
    {
        int index = backpack.FindIndex(stack => stack.IsEmpty);
        if (index >= 0) return index;
        index = backpack.Count;
        AppendRows(2);
        return index;
    }

    private void AppendRows(int rows)
    {
        for (int i = 0; i < rows * Columns; i++) backpack.Add(default);
    }

    private bool LastRowsEmpty(int rows)
    {
        for (int i = backpack.Count - rows * Columns; i < backpack.Count; i++)
            if (!backpack[i].IsEmpty) return false;
        return true;
    }

    private void Publish()
    {
        // Grow by two entire rows when any slot in the last row is occupied.
        if (!LastRowsEmpty(1)) AppendRows(2);
        // Remove one row at a time, leaving at least two trailing empty rows
        // and never shrinking below the initial three rows.
        while (backpack.Count > MinimumRows * Columns && LastRowsEmpty(3))
            backpack.RemoveRange(backpack.Count - Columns, Columns);
        Revision++;
        Changed?.Invoke();
    }
}

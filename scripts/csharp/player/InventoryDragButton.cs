using Godot;
using System;

namespace PredatorIsle.Player;

public partial class InventoryDragButton : Button
{
    internal Func<InventoryDragButton, Variant>? StartDrag;
    internal Func<Variant, bool>? AcceptDrag;
    internal Action<Variant>? ReceiveDrag;

    public override Variant _GetDragData(Vector2 atPosition) => StartDrag?.Invoke(this) ?? default;
    public override bool _CanDropData(Vector2 atPosition, Variant data) => AcceptDrag?.Invoke(data) == true;
    public override void _DropData(Vector2 atPosition, Variant data) => ReceiveDrag?.Invoke(data);
}

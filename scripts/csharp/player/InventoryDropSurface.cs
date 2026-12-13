using Godot;
using System;

namespace PredatorIsle.Player;

public partial class InventoryDropSurface : Control
{
    internal Func<Vector2, Variant, bool>? AcceptDrag;
    internal Action<Variant>? ReceiveDrag;
    public override bool _CanDropData(Vector2 atPosition, Variant data) => AcceptDrag?.Invoke(atPosition, data) == true;
    public override void _DropData(Vector2 atPosition, Variant data)
    {
        if (_CanDropData(atPosition, data)) ReceiveDrag?.Invoke(data);
    }
}

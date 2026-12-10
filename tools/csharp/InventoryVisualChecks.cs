using Godot;
using System;
using System.Threading.Tasks;
using PredatorIsle.Player;

namespace PredatorIsle.Checks;

public partial class InventoryVisualChecks : Node
{
    private int checks;

    private void Require(bool condition, string message)
    {
        checks++;
        if (!condition) throw new InvalidOperationException(message);
    }

    public override async void _Ready()
    {
        try
        {
            Require(DisplayServer.GetName() != "headless", "Inventory visual check needs a real renderer.");
            string dir = "res://data/inventory-visual";
            Require(DirAccess.MakeDirRecursiveAbsolute(dir) == Error.Ok, "Cannot create screenshot directory.");
            await CaptureLayout(new Vector2I(1280, 720), dir);
            await CaptureLayout(new Vector2I(1536, 1024), dir);
            GD.Print($"Inventory visual checks passed: {checks}");
            GetTree().Quit();
        }
        catch (Exception error)
        {
            GD.PushError(error.ToString());
            GetTree().Quit(1);
        }
    }

    private async Task CaptureLayout(Vector2I size, string directory)
    {
        var viewport = new SubViewport
        {
            Size = size, OwnWorld3D = true,
            RenderTargetUpdateMode = SubViewport.UpdateMode.Always
        };
        AddChild(viewport);
        // A simple deterministic background lets screenshots show the real
        // translucent panels, blur and HUD without generating terrain.
        var background = new ColorRect { Color = new Color(.25f, .40f, .52f),
            MouseFilter = Control.MouseFilterEnum.Ignore };
        viewport.AddChild(background);
        background.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var ground = new ColorRect { Color = new Color(.24f, .31f, .20f),
            MouseFilter = Control.MouseFilterEnum.Ignore };
        background.AddChild(ground);
        ground.AnchorRight = 1;
        ground.AnchorTop = .64f;
        ground.AnchorBottom = 1;
        var hud = new PlayerInventoryHud();
        viewport.AddChild(hud);
        var root = hud.GetNode<Control>("InventoryRoot");
        var panel = (Control)root.FindChild("InventoryPanel", true, false)!;
        var hotbar = (Control)root.FindChild("Hotbar", true, false)!;
        var vitals = (Control)root.FindChild("PlayerVitals", true, false)!;
        string suffix = size.X + "x" + size.Y;
        await WaitDraw();
        Save(viewport, $"{directory}/HUD-{suffix}.png");
        hud.SetOpen(true);
        await WaitDraw();
        var bounds = new Rect2(Vector2.Zero, new Vector2(size.X, size.Y));
        Require(bounds.Encloses(panel.GetGlobalRect()), $"Inventory clipped at {suffix}.");
        Require(bounds.Encloses(hotbar.GetGlobalRect()), $"Hotbar clipped at {suffix}.");
        Require(!panel.GetGlobalRect().Intersects(hotbar.GetGlobalRect()), "Inventory overlaps hotbar.");
        Require(!vitals.GetGlobalRect().Intersects(hotbar.GetGlobalRect()), "Vitals overlap hotbar.");
        foreach (string pane in new[] { "EquipmentPanel", "BackpackPanel", "ItemInspectorPanel" })
        {
            var control = (Control)root.FindChild(pane, true, false)!;
            Require(panel.GetGlobalRect().Encloses(control.GetGlobalRect()), pane + " escaped the panel.");
        }
        var slots = root.FindChildren("Backpack*", "Button", true, false);
        Require(slots.Count == 30, "Missing backpack slots.");
        foreach (var node in slots)
        {
            var slot = (Button)node;
            Require(slot.Size.X >= 45 && slot.Size.Y >= 45 && Math.Abs(slot.Size.X - slot.Size.Y) < 3,
                $"Backpack slot {slot.Name} is too small or not square: {slot.Size}.");
        }
        Require(root.FindChild("CharacterPreview", true, false) is null, "Mannequin still appears in equipment.");
        Require(root.FindChildren("Navigation*", "Button", true, false).Count == 2, "Unexpected navigation tabs.");
        Require(root.FindChildren("Category*", "Button", true, false).Count == 0, "Backpack filters still appear.");
        Require(root.FindChild("ItemSearch", true, false) is LineEdit, "Item search is missing.");
        var equipment = (Button)root.FindChild("Equipment0", true, false)!;
        Require(equipment.Icon != null, "Equipment icon did not load.");
        Save(viewport, $"{directory}/Inventory-{suffix}.png");
        var first = (Button)root.FindChild("Backpack1", true, false)!;
        first.EmitSignal(BaseButton.SignalName.Pressed);
        await WaitDraw();
        Require(first.ButtonPressed && ((Label)root.FindChild("SelectionTitle", true, false)!).Text == "Backpack slot 1",
            "Selected storage slot does not update the inspector.");
        Save(viewport, $"{directory}/Selected-{suffix}.png");
        hud.SetOpen(false);
        Require(!first.ButtonPressed && hud.SelectedQuickSlot == 0, "Closing inventory lost quick slot selection.");
        viewport.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task WaitDraw()
    {
        for (int i = 0; i < 4; i++)
        {
            await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
            await ToSignal(RenderingServer.Singleton, RenderingServer.SignalName.FramePostDraw);
        }
    }

    private void Save(SubViewport viewport, string path)
    {
        using var image = viewport.GetTexture().GetImage();
        Require(image != null && !image.IsEmpty() && image.GetWidth() == viewport.Size.X,
            "No rendered inventory frame.");
        Require(image!.SavePng(path) == Error.Ok, "Failed to save inventory screenshot.");
    }
}

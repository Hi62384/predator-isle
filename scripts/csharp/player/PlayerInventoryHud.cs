using Godot;
using System;

namespace PredatorIsle.Player;

/// <summary>Presentation only. No item ownership, equipment effects, or player-stat simulation.</summary>
public partial class PlayerInventoryHud : CanvasLayer
{
    public const int QuickSlotCount = 9;
    public const int BackpackSlotCount = 30;
    private static readonly string[] EquipmentNames = { "Head", "Chest", "Hands", "Legs", "Feet", "Off-hand" };
    private static readonly Color Accent = new("d9bc83");
    private static readonly Color TextColor = new("e6e9e4");
    private static readonly Color Muted = new("a4b2b1");
    private readonly Button[] quickSlots = new Button[QuickSlotCount];
    private readonly Button[] backpackSlots = new Button[BackpackSlotCount];
    private readonly Button[] equipmentSlots = new Button[EquipmentNames.Length];
    private Control overlay = null!;
    private Label selection = null!;
    private Button? inspectedSlot;
    public bool IsOpen { get; private set; }
    public int SelectedQuickSlot { get; private set; }
    internal event Action? CloseRequested;

    public override void _Ready()
    {
        Layer = 5;
        var root = new Control { Name = "InventoryRoot", MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

        overlay = new Control { Name = "InventoryOverlay", MouseFilter = Control.MouseFilterEnum.Stop };
        root.AddChild(overlay);
        overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var shade = new ColorRect { Color = new Color(0.025f, 0.035f, 0.04f, .68f), MouseFilter = Control.MouseFilterEnum.Ignore };
        overlay.AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        overlay.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        center.OffsetBottom = -112;
        BuildInventory(center);

        // The same quick slots remain visible and selectable in both views.
        var hud = new CenterContainer { Name = "QuickAccess", MouseFilter = Control.MouseFilterEnum.Ignore };
        root.AddChild(hud);
        hud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
        hud.OffsetTop = -104;
        hud.OffsetBottom = -14;
        BuildQuickAccess(hud);
        SetOpen(false);
        SelectQuickSlot(0);
    }

    private static StyleBoxFlat Surface(Color fill, Color border, int radius = 5, int margin = 0, int borderWidth = 1)
    {
        var box = new StyleBoxFlat
        {
            BgColor = fill, BorderColor = border,
            ContentMarginLeft = margin, ContentMarginRight = margin,
            ContentMarginTop = margin, ContentMarginBottom = margin
        };
        box.SetCornerRadiusAll(radius);
        box.SetBorderWidthAll(borderWidth);
        return box;
    }

    private static Label Caption(string text, int size = 13, Color? color = null)
    {
        var label = new Label { Text = text, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? Muted);
        return label;
    }

    private static VBoxContainer Column(int separation)
    {
        var box = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", separation);
        return box;
    }

    private static HBoxContainer Row(int separation)
    {
        var box = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        box.AddThemeConstantOverride("separation", separation);
        return box;
    }

    private static GridContainer Grid(int columns, int separation)
    {
        var grid = new GridContainer { Columns = columns, MouseFilter = Control.MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", separation);
        grid.AddThemeConstantOverride("v_separation", separation);
        return grid;
    }

    private static Button Slot(string name, string text, string hint, Vector2 size, bool toggle = true)
    {
        var button = new Button
        {
            Name = name, Text = text, TooltipText = hint, CustomMinimumSize = size,
            FocusMode = Control.FocusModeEnum.None, ToggleMode = toggle
        };
        button.AddThemeFontSizeOverride("font_size", 13);
        button.AddThemeColorOverride("font_color", Muted);
        button.AddThemeColorOverride("font_hover_color", TextColor);
        button.AddThemeColorOverride("font_pressed_color", Accent);
        button.AddThemeStyleboxOverride("normal", Surface(new("1b2529"), new("45545a"), 5, 3));
        button.AddThemeStyleboxOverride("hover", Surface(new("29383b"), new("889b99"), 5, 3));
        button.AddThemeStyleboxOverride("pressed", Surface(new("34382f"), Accent, 5, 3, 2));
        button.AddThemeStyleboxOverride("hover_pressed", Surface(new("3a4034"), Accent, 5, 3, 2));
        return button;
    }

    private void BuildInventory(Control parent)
    {
        var panel = new PanelContainer
        {
            Name = "InventoryPanel", CustomMinimumSize = new Vector2(736, 0),
            MouseFilter = Control.MouseFilterEnum.Stop
        };
        panel.AddThemeStyleboxOverride("panel", Surface(new("151e22"), new("56676a"), 10, 18));
        parent.AddChild(panel);
        var content = Column(10);
        panel.AddChild(content);

        var header = Row(12);
        content.AddChild(header);
        var title = Column(1);
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        header.AddChild(title);
        title.AddChild(Caption("PREDATOR ISLE  /  PLAYER", 12, Accent));
        title.AddChild(Caption("Inventory", 30, TextColor));
        var close = Slot("CloseInventory", "Close  [Tab / Esc]", "Return to the world", new Vector2(136, 36), false);
        close.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        close.Pressed += () => CloseRequested?.Invoke();
        header.AddChild(close);

        var subtitle = Caption("Equipment and backpack  •  Empty slots ready for the item system.", 14);
        content.AddChild(subtitle);
        content.AddChild(new HSeparator { MouseFilter = Control.MouseFilterEnum.Ignore });

        var body = Row(24);
        content.AddChild(body);
        var equipment = Column(8);
        body.AddChild(equipment);
        equipment.AddChild(Caption("EQUIPMENT", 14, TextColor));
        equipment.AddChild(Caption("Armor & secondary hand"));
        var equipmentGrid = Grid(2, 6);
        equipment.AddChild(equipmentGrid);
        for (int i = 0; i < EquipmentNames.Length; i++)
        {
            string name = EquipmentNames[i];
            var slot = Slot("Equipment" + i, name + "\n—", name + " equipment slot (empty)", new Vector2(106, 68));
            equipmentSlots[i] = slot;
            equipmentGrid.AddChild(slot);
            slot.Pressed += () => Inspect(slot, name + " equipment slot");
        }
        equipment.AddChild(Caption("Armor  0  /  no equipment", 13));
        equipment.AddChild(Caption("Equipment bonuses not active", 12));

        var backpack = Column(8);
        backpack.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        body.AddChild(backpack);
        var backpackHeader = Row(8);
        backpack.AddChild(backpackHeader);
        var backpackTitle = Caption("BACKPACK", 14, TextColor);
        backpackTitle.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        backpackHeader.AddChild(backpackTitle);
        backpackHeader.AddChild(Caption("0 / 30"));
        backpack.AddChild(Caption("General storage"));
        var storage = Grid(6, 6);
        backpack.AddChild(storage);
        for (int i = 0; i < BackpackSlotCount; i++)
        {
            int index = i + 1;
            var slot = Slot("Backpack" + index, "·", "Backpack slot " + index + " (empty)", new Vector2(60, 47));
            backpackSlots[i] = slot;
            storage.AddChild(slot);
            slot.Pressed += () => Inspect(slot, "Backpack slot " + index);
        }

        content.AddChild(new HSeparator { MouseFilter = Control.MouseFilterEnum.Ignore });
        selection = Caption("Quick slot 1 selected  •  Empty", 15, TextColor);
        content.AddChild(selection);
        content.AddChild(Caption("1–9 select quick slots  •  Wheel cycles on foot  •  Flight wheel changes speed", 13));
        content.AddChild(Caption("Interface preview — items, armor effects and survival stats are not implemented.", 12));
    }

    private void BuildQuickAccess(Control parent)
    {
        var frame = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        frame.AddThemeStyleboxOverride("panel", Surface(new Color(.055f, .08f, .09f, .93f), new("46575b"), 8, 7));
        parent.AddChild(frame);
        var column = Column(5);
        frame.AddChild(column);
        var vitals = Row(12);
        column.AddChild(vitals);
        AddVital(vitals, "HEALTH", 100, new("a95b53"));
        AddVital(vitals, "STAMINA", 100, new("a6a76b"));
        AddVital(vitals, "ARMOR", 0, new("829eb1"));
        var slots = Row(5);
        slots.Name = "Hotbar";
        column.AddChild(slots);
        for (int i = 0; i < QuickSlotCount; i++)
        {
            int index = i;
            var slot = Slot("QuickSlot" + (index + 1), (index + 1) + "\n—",
                "Quick slot " + (index + 1) + " (empty)", new Vector2(56, 43));
            quickSlots[i] = slot;
            slots.AddChild(slot);
            slot.Pressed += () => SelectQuickSlot(index);
        }
    }

    private static void AddVital(Control parent, string name, int value, Color color)
    {
        var group = Column(2);
        group.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        parent.AddChild(group);
        group.AddChild(Caption(name + "  " + value, 11, TextColor));
        var meter = new ProgressBar
        {
            Name = name, MaxValue = 100, Value = value, ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, 5), MouseFilter = Control.MouseFilterEnum.Ignore
        };
        meter.AddThemeStyleboxOverride("background", Surface(new("303b3e"), new("303b3e"), 2, 0, 0));
        meter.AddThemeStyleboxOverride("fill", Surface(color, color, 2, 0, 0));
        group.AddChild(meter);
    }

    internal void SetOpen(bool value)
    {
        IsOpen = value;
        overlay.Visible = value;
        foreach (var button in quickSlots)
            button.MouseFilter = value ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore;
        if (!value) SelectQuickSlot(SelectedQuickSlot);
    }

    private void Inspect(Button button, string description)
    {
        if (inspectedSlot != null) inspectedSlot.SetPressedNoSignal(false);
        inspectedSlot = button;
        button.SetPressedNoSignal(true);
        selection.Text = description + "  •  Empty";
    }

    internal void SelectQuickSlot(int index)
    {
        if (index < 0 || index >= QuickSlotCount) return;
        SelectedQuickSlot = index;
        for (int i = 0; i < quickSlots.Length; i++)
            quickSlots[i].SetPressedNoSignal(i == index);
        if (inspectedSlot != null)
        {
            inspectedSlot.SetPressedNoSignal(false);
            inspectedSlot = null;
        }
        selection.Text = "Quick slot " + (index + 1) + " selected  •  Empty";
    }

    internal void CycleQuickSlot(int delta) =>
        SelectQuickSlot((SelectedQuickSlot + delta + QuickSlotCount) % QuickSlotCount);
}

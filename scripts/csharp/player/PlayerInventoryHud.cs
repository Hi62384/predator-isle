using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Player;

/// <summary>Inventory presentation; slot identity and input remain independent of future item data.</summary>
public partial class PlayerInventoryHud : CanvasLayer
{
    public const int QuickSlotCount = 9;
    public const int BackpackSlotCount = 30;
    private static readonly string[] EquipmentNames = { "Head", "Chest", "Hands", "Legs", "Feet", "Off-hand" };
    private static readonly Color Accent = new("e4b76a");
    private static readonly Color TextColor = new("eef0ed");
    private static readonly Color Muted = new("a4afb3");
    private static readonly Color Border = new("3c494e");
    private readonly Button[] quickSlots = new Button[QuickSlotCount];
    private readonly Button[] backpackSlots = new Button[BackpackSlotCount];
    private readonly Button[] equipmentSlots = new Button[EquipmentNames.Length];
    private readonly Dictionary<string, Texture2D> icons = new();
    private Control overlay = null!;
    private Label selection = null!, inspectorSubtitle = null!, inspectorDescription = null!;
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

        var shade = new ColorRect { Color = new Color(.025f, .035f, .04f, .66f),
            MouseFilter = Control.MouseFilterEnum.Ignore };
        if (DisplayServer.GetName() != "headless")
        {
            var shader = GD.Load<Shader>("res://shaders/inventory_backdrop.gdshader");
            if (shader != null) shade.Material = new ShaderMaterial { Shader = shader };
        }
        overlay.AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        BuildInventory(overlay);

        var hud = new Control { Name = "QuickAccess", MouseFilter = Control.MouseFilterEnum.Ignore };
        root.AddChild(hud);
        hud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
        hud.OffsetLeft = 20;
        hud.OffsetRight = -20;
        hud.OffsetTop = -97;
        hud.OffsetBottom = -15;
        BuildQuickAccess(hud);
        SetOpen(false);
        SelectQuickSlot(0);
    }

    private static StyleBoxFlat Surface(Color fill, Color border, int radius = 5,
        int margin = 0, int borderWidth = 1, bool selected = false)
    {
        var box = new StyleBoxFlat
        {
            BgColor = fill, BorderColor = border,
            ContentMarginLeft = margin, ContentMarginRight = margin,
            ContentMarginTop = margin, ContentMarginBottom = margin
        };
        box.SetCornerRadiusAll(radius);
        box.SetBorderWidthAll(borderWidth);
        if (selected)
        {
            box.ShadowColor = new Color(.93f, .64f, .22f, .23f);
            box.ShadowSize = 5;
        }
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

    private static Control Space()
    {
        return new Control { MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill };
    }

    private static void Rule(Control parent)
    {
        var line = new ColorRect { Color = new Color(.62f, .69f, .72f, .16f),
            CustomMinimumSize = new Vector2(0, 1), MouseFilter = Control.MouseFilterEnum.Ignore };
        parent.AddChild(line);
    }

    private static Button Slot(string name, string text, string hint, Vector2 size, bool toggle = true)
    {
        var button = new Button
        {
            Name = name, Text = text, TooltipText = hint, CustomMinimumSize = size,
            FocusMode = Control.FocusModeEnum.None, ToggleMode = toggle
        };
        button.AddThemeFontSizeOverride("font_size", 13);
        button.AddThemeColorOverride("font_color", TextColor);
        button.AddThemeColorOverride("font_hover_color", Colors.White);
        button.AddThemeColorOverride("font_pressed_color", Accent);
        button.AddThemeColorOverride("font_disabled_color", new Color(.49f, .55f, .57f, .8f));
        button.AddThemeStyleboxOverride("normal", Surface(new Color(.064f, .092f, .105f, .85f), Border, 4, 3));
        button.AddThemeStyleboxOverride("hover", Surface(new("263137"), new("829093"), 4, 3));
        button.AddThemeStyleboxOverride("pressed", Surface(new("342c1e"), Accent, 4, 3, 2, true));
        button.AddThemeStyleboxOverride("hover_pressed", Surface(new("433624"), Accent, 4, 3, 2, true));
        button.AddThemeStyleboxOverride("disabled", Surface(new Color(.055f, .075f, .084f, .58f),
            new Color(.30f, .36f, .39f, .38f), 4, 3));
        return button;
    }

    // Small vector pictograms, not font-dependent emoji or image placeholders.
    private Texture2D? Icon(string key)
    {
        if (DisplayServer.GetName() == "headless") return null;
        if (icons.TryGetValue(key, out var cached)) return cached;
        string paths = key switch
        {
            "Head" => "<path d='M4 16v-3a8 8 0 0 1 16 0v3M2 16h20M7 13h10M12 5v5'/>",
            "Chest" => "<path d='M8 4l4 3 4-3 6 4-3 5-3-2v10H8V11l-3 2-3-5zM12 7v14'/>",
            "Hands" => "<path d='M7 12V5a1.5 1.5 0 0 1 3 0v5-7a1.5 1.5 0 0 1 3 0v7-5a1.5 1.5 0 0 1 3 0v6-3a1.5 1.5 0 0 1 3 0v7c0 4-3 7-7 7-3 0-5-2-7-5l-2-4a2 2 0 0 1 4-1z'/>",
            "Legs" => "<path d='M6 3h12l2 18h-6l-2-10-2 10H4zM6 7h12M12 3v5'/>",
            "Feet" => "<path d='M5 4h7v9l3 3 5 1 2 4H3v-6l2-3zM3 18h16M5 9h7M5 12h7'/>",
            "Off-hand" => "<path d='M12 3l8 4v6c0 4-5 8-8 9-3-1-8-5-8-9V7zM9 12h6M12 9v6'/>",
            "Bag" => "<rect x='5' y='6' width='14' height='15' rx='3'/><path d='M9 6V4a3 3 0 0 1 6 0v2M5 12h14M9 15h6v3H9z'/>",
            "All" => "<rect x='3' y='3' width='7' height='7' rx='1'/><rect x='14' y='3' width='7' height='7' rx='1'/><rect x='3' y='14' width='7' height='7' rx='1'/><rect x='14' y='14' width='7' height='7' rx='1'/>",
            "Tools" => "<path d='M3 21l11-11M13 4l3-2 6 6-2 3-4-4-3 3zM3 4l4 1 14 14-3 3L4 8z'/>",
            "Supplies" => "<path d='M9 3h6M10 3v7l-6 9c-.6 1 .2 2 1.5 2h13c1 0 2-1 1-2l-6-9V3M7 15h10'/>",
            "Materials" => "<path d='M12 3l9 5v9l-9 5-9-5V8zM3 8l9 5 9-5M12 13v9'/>",
            "Food" => "<path d='M4 20c1-11 8-17 17-17 0 10-4 17-13 16M4 20L17 7'/>",
            "Journal" => "<path d='M3 4h7l2 2 2-2h7v16h-7l-2 2-2-2H3zM12 6v16'/>",
            "Map" => "<path d='M12 22s7-7 7-12a7 7 0 0 0-14 0c0 5 7 12 7 12z'/><circle cx='12' cy='10' r='2.4'/>",
            "Skills" => "<circle cx='12' cy='5' r='3'/><circle cx='5' cy='18' r='3'/><circle cx='19' cy='18' r='3'/><path d='M11 8L6 15M13 8l5 7M8 18h8'/>",
            "Settings" => "<circle cx='12' cy='12' r='4'/><path d='M12 2v4M12 18v4M2 12h4M18 12h4M5 5l3 3M16 16l3 3M19 5l-3 3M8 16l-3 3'/>",
            "Health" => "<path d='M12 21L3 12C-1 6 6 2 12 8c6-6 13-2 9 4z'/>",
            "Stamina" => "<path d='M13 2L4 14h7l-1 8 10-13h-8z'/>",
            _ => "<rect x='4' y='4' width='16' height='16' rx='3'/><path d='M8 12h8M12 8v8'/>"
        };
        string svg = "<svg xmlns='http://www.w3.org/2000/svg' width='64' height='64' viewBox='0 0 24 24'><g fill='none' stroke='#b8c2c5' stroke-width='1.45' stroke-linecap='round' stroke-linejoin='round'>" + paths + "</g></svg>";
        using var image = new Image();
        if (image.LoadSvgFromString(svg) != Error.Ok) return null;
        var texture = ImageTexture.CreateFromImage(image);
        icons.Add(key, texture);
        return texture;
    }

    private void SetIcon(Button button, string key, int maxWidth)
    {
        var icon = Icon(key);
        if (icon is null) return;
        button.Icon = icon;
        button.ExpandIcon = true;
        button.AddThemeConstantOverride("icon_max_width", maxWidth);
    }

    private VBoxContainer Pane(Control parent, string name, float weight, float minWidth)
    {
        var frame = new PanelContainer
        {
            Name = name, CustomMinimumSize = new Vector2(minWidth, 0),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = weight, MouseFilter = Control.MouseFilterEnum.Stop
        };
        frame.AddThemeStyleboxOverride("panel", Surface(new Color(.043f, .063f, .077f, .91f),
            new Color(.38f, .45f, .48f, .70f), 7, 12));
        parent.AddChild(frame);
        var content = Column(9);
        frame.AddChild(content);
        return content;
    }

    private void BuildInventory(Control parent)
    {
        var layout = Column(10);
        layout.Name = "InventoryPanel";
        parent.AddChild(layout);
        layout.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        layout.OffsetLeft = 18;
        layout.OffsetRight = -18;
        layout.OffsetTop = 13;
        layout.OffsetBottom = -112;

        var nav = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        nav.AddThemeStyleboxOverride("panel", Surface(new Color(.035f, .055f, .072f, .88f),
            new Color(.34f, .41f, .45f, .55f), 5, 7));
        layout.AddChild(nav);
        var tabs = Row(8);
        nav.AddChild(tabs);
        var brand = Column(0);
        brand.CustomMinimumSize = new Vector2(140, 0);
        brand.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        brand.AddChild(Caption("PREDATOR ISLE", 15, TextColor));
        brand.AddChild(Caption("SURVIVAL", 10, Accent));
        tabs.AddChild(brand);
        string[] tabNames = { "Inventory", "Crafting", "Skills", "Journal", "Map", "Settings" };
        string[] tabIcons = { "Bag", "Tools", "Skills", "Journal", "Map", "Settings" };
        for (int i = 0; i < tabNames.Length; i++)
        {
            bool active = i == 0;
            var tab = Slot("Navigation" + i, tabNames[i], active ? "Inventory" : "Not available in this build",
                new Vector2(88, 36), active);
            SetIcon(tab, tabIcons[i], 18);
            tab.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            tab.ButtonPressed = active;
            tab.Disabled = !active;
            if (active) tab.Pressed += () => tab.SetPressedNoSignal(true);
            tabs.AddChild(tab);
        }
        var close = Slot("CloseInventory", "Tab / Esc   ×", "Return to the world",
            new Vector2(100, 36), false);
        close.Pressed += () => CloseRequested?.Invoke();
        tabs.AddChild(close);

        var body = Row(10);
        body.Name = "InventoryColumns";
        body.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        layout.AddChild(body);
        BuildEquipment(Pane(body, "EquipmentPanel", 1.0f, 288));
        BuildBackpack(Pane(body, "BackpackPanel", 1.55f, 410));
        BuildInspector(Pane(body, "ItemInspectorPanel", .92f, 260));
    }

    private void BuildEquipment(VBoxContainer content)
    {
        content.AddChild(Caption("Equipment", 23, TextColor));
        Rule(content);
        var equipment = Row(8);
        equipment.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        content.AddChild(equipment);

        var portrait = Column(2);
        portrait.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        equipment.AddChild(portrait);
        var avatar = new TextureRect
        {
            Name = "CharacterPreview", ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(95, 180), MouseFilter = Control.MouseFilterEnum.Ignore
        };
        if (DisplayServer.GetName() != "headless")
            avatar.Texture = GD.Load<Texture2D>("res://assets/ui/inventory_avatar.svg");
        portrait.AddChild(avatar);
        var preview = Caption("Equipment preview", 11);
        preview.HorizontalAlignment = HorizontalAlignment.Center;
        portrait.AddChild(preview);

        var slots = Column(4);
        slots.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        equipment.AddChild(slots);
        for (int i = 0; i < EquipmentNames.Length; i++)
        {
            string name = EquipmentNames[i];
            var entry = Row(6);
            slots.AddChild(entry);
            var slot = Slot("Equipment" + i, "", name + " equipment slot (empty)", new Vector2(49, 47));
            SetIcon(slot, name, 30);
            equipmentSlots[i] = slot;
            entry.AddChild(slot);
            var label = Caption(name.ToUpperInvariant(), 11, TextColor);
            label.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
            entry.AddChild(label);
            slot.Pressed += () => Inspect(slot, name, "Equipment slot");
        }
        Rule(content);
        var armor = Row(8);
        content.AddChild(armor);
        var armorTitle = Caption("ARMOR", 12);
        armorTitle.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        armor.AddChild(armorTitle);
        armor.AddChild(Caption("0", 19, TextColor));
        content.AddChild(Caption("No armor equipped", 12));
    }

    private void BuildBackpack(VBoxContainer content)
    {
        var header = Row(6);
        content.AddChild(header);
        var title = Caption("Backpack", 23, TextColor);
        title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        header.AddChild(title);
        var capacity = Column(4);
        capacity.CustomMinimumSize = new Vector2(88, 0);
        header.AddChild(capacity);
        var count = Caption("0 / 30", 13, TextColor);
        count.HorizontalAlignment = HorizontalAlignment.Right;
        capacity.AddChild(count);
        capacity.AddChild(Meter("BackpackCapacity", 0, 30, Accent, 5));

        var filters = Row(5);
        content.AddChild(filters);
        string[] categories = { "All", "Tools", "Supplies", "Food", "Materials" };
        for (int i = 0; i < categories.Length; i++)
        {
            string name = categories[i];
            var button = Slot("Category" + i, i == 0 ? "All" : "", name,
                new Vector2(i == 0 ? 55 : 33, 31), i == 0);
            SetIcon(button, name, 16);
            button.Disabled = i != 0;
            button.ButtonPressed = i == 0;
            if (i == 0) button.Pressed += () => button.SetPressedNoSignal(true);
            filters.AddChild(button);
        }
        var search = new LineEdit
        {
            Name = "ItemSearch", PlaceholderText = "Search items", Editable = false,
            FocusMode = Control.FocusModeEnum.None,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(85, 31), TooltipText = "Available once items are implemented"
        };
        search.AddThemeFontSizeOverride("font_size", 12);
        search.AddThemeStyleboxOverride("normal", Surface(new("111c23"), Border, 4, 5));
        search.AddThemeStyleboxOverride("read_only", Surface(new("111c23"), Border, 4, 5));
        filters.AddChild(search);
        Rule(content);
        var storage = Grid(6, 6);
        storage.Name = "BackpackGrid";
        storage.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        content.AddChild(storage);
        for (int i = 0; i < BackpackSlotCount; i++)
        {
            int index = i + 1;
            var cell = new AspectRatioContainer
            {
                Ratio = 1, CustomMinimumSize = new Vector2(49, 49),
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                SizeFlagsVertical = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore
            };
            storage.AddChild(cell);
            var slot = Slot("Backpack" + index, "", "Backpack slot " + index + " (empty)", Vector2.Zero);
            backpackSlots[i] = slot;
            cell.AddChild(slot);
            slot.Pressed += () => Inspect(slot, "Backpack slot " + index, "Storage slot");
        }
        content.AddChild(Caption("30 storage slots", 11));
    }

    private void BuildInspector(VBoxContainer content)
    {
        selection = Caption("Quick slot 1", 22, TextColor);
        selection.Name = "SelectionTitle";
        selection.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        content.AddChild(selection);
        inspectorSubtitle = Caption("Quick access", 12);
        content.AddChild(inspectorSubtitle);
        Rule(content);
        var display = new PanelContainer
        {
            Name = "ItemPreview", CustomMinimumSize = new Vector2(0, 120),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore
        };
        display.AddThemeStyleboxOverride("panel", Surface(new Color(.026f, .042f, .055f, .72f),
            new Color(.30f, .36f, .39f, .48f), 5, 12));
        content.AddChild(display);
        var placeholder = Column(7);
        placeholder.Alignment = BoxContainer.AlignmentMode.Center;
        display.AddChild(placeholder);
        var art = new TextureRect
        {
            CustomMinimumSize = new Vector2(0, 53), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            Texture = Icon("Materials"), MouseFilter = Control.MouseFilterEnum.Ignore,
            Modulate = new Color(1, 1, 1, .47f)
        };
        placeholder.AddChild(art);
        var empty = Caption("EMPTY SLOT", 12);
        empty.HorizontalAlignment = HorizontalAlignment.Center;
        placeholder.AddChild(empty);
        inspectorDescription = Caption("No item assigned to this quick slot.", 13);
        inspectorDescription.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        content.AddChild(inspectorDescription);
        Rule(content);
        foreach (string stat in new[] { "Durability", "Weight", "Item type" })
        {
            var row = Row(8);
            var label = Caption(stat, 12);
            label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            row.AddChild(label);
            row.AddChild(Caption("—", 13));
            content.AddChild(row);
        }
        Rule(content);
        var actions = Row(5);
        content.AddChild(actions);
        foreach (string action in new[] { "Equip", "Drop", "Split" })
        {
            var button = Slot("Action" + action, action, "Select an item first", new Vector2(60, 32), false);
            button.Disabled = true;
            button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
            actions.AddChild(button);
        }
    }

    private void BuildQuickAccess(Control parent)
    {
        // Left-aligned compact vitals and a centered nine-slot hotbar, not
        // one giant bordered debug-style panel across the bottom of the view.
        var vitals = Column(5);
        vitals.Name = "PlayerVitals";
        parent.AddChild(vitals);
        vitals.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft);
        vitals.OffsetTop = -75;
        vitals.OffsetRight = 218;
        AddVital(vitals, "HEALTH", 100, new("c55d54"), "Health");
        AddVital(vitals, "STAMINA", 100, new("d8ac53"), "Stamina");
        AddVital(vitals, "ARMOR", 0, new("8198aa"), "Off-hand");

        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        parent.AddChild(center);
        center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var slots = Row(5);
        slots.Name = "Hotbar";
        center.AddChild(slots);
        for (int i = 0; i < QuickSlotCount; i++)
        {
            int index = i;
            var slot = Slot("QuickSlot" + (index + 1), "",
                "Quick slot " + (index + 1) + " (empty)", new Vector2(58, 62));
            quickSlots[i] = slot;
            slots.AddChild(slot);
            var number = Caption((index + 1).ToString(), 12, TextColor);
            number.Position = new Vector2(6, 3);
            slot.AddChild(number);
            slot.Pressed += () => SelectQuickSlot(index);
        }
    }

    private static ProgressBar Meter(string name, int value, int maximum, Color color, float height)
    {
        var meter = new ProgressBar
        {
            Name = name, MaxValue = maximum, Value = value, ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, height), MouseFilter = Control.MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        meter.AddThemeStyleboxOverride("background", Surface(new("29343a"), new("29343a"), 2, 0, 0));
        meter.AddThemeStyleboxOverride("fill", Surface(color, color, 2, 0, 0));
        return meter;
    }

    private void AddVital(Control parent, string name, int value, Color color, string icon)
    {
        var row = Row(6);
        row.CustomMinimumSize = new Vector2(0, 20);
        parent.AddChild(row);
        var picture = new TextureRect
        {
            Texture = Icon(icon), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, Modulate = color,
            CustomMinimumSize = new Vector2(18, 18), MouseFilter = Control.MouseFilterEnum.Ignore
        };
        row.AddChild(picture);
        var bar = Meter(name, value, 100, color, 8);
        bar.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;
        row.AddChild(bar);
        var valueLabel = Caption(value.ToString(), 12, TextColor);
        valueLabel.CustomMinimumSize = new Vector2(26, 0);
        valueLabel.HorizontalAlignment = HorizontalAlignment.Right;
        valueLabel.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, .85f));
        valueLabel.AddThemeConstantOverride("outline_size", 3);
        row.AddChild(valueLabel);
    }

    internal void SetOpen(bool value)
    {
        IsOpen = value;
        overlay.Visible = value;
        foreach (var button in quickSlots)
            button.MouseFilter = value ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore;
        if (!value) SelectQuickSlot(SelectedQuickSlot);
    }

    private void Inspect(Button button, string title, string subtitle)
    {
        if (inspectedSlot != null) inspectedSlot.SetPressedNoSignal(false);
        inspectedSlot = button;
        button.SetPressedNoSignal(true);
        selection.Text = title;
        inspectorSubtitle.Text = subtitle;
        inspectorDescription.Text = "Nothing is stored in this slot.";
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
        selection.Text = "Quick slot " + (index + 1);
        inspectorSubtitle.Text = "Quick access";
        inspectorDescription.Text = "No item assigned to this quick slot.";
    }

    internal void CycleQuickSlot(int delta) =>
        SelectQuickSlot((SelectedQuickSlot + delta + QuickSlotCount) % QuickSlotCount);
}

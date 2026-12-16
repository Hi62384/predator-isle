using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Player;

/// <summary>Survival inventory: two views of one space-limited model and real drag/drop controls.</summary>
public partial class PlayerInventoryHud : CanvasLayer
{
    public const int QuickSlotCount = SpaceInventory.QuickSlots;
    internal SpaceInventory Inventory { get; } = SpaceInventory.WithTestResources();
    private static readonly string[] EquipmentNames = { "Head", "Chest", "Hands", "Legs", "Feet", "Off-hand" };
    private static readonly Color Accent = new("e8bc79"), Ink = new("edf1eb"), Muted = new("a7b9bd"),
        Dim = new("71868c"), Border = new("34494f"), Teal = new("7fc5b6"), Danger = new("df9a84");
    private readonly List<SlotView> backpack = new();
    private readonly List<SlotView> quick = new();
    private readonly List<Button> equipment = new();
    private readonly Dictionary<ResourceKind, Texture2D?> icons = new();
    private readonly Dictionary<ResourceKind, ResourceRow> resourceRows = new();
    private InventoryDropSurface overlay = null!;
    private Control layout = null!, hotbar = null!;
    private GridContainer grid = null!;
    private ScrollContainer slotScroll = null!, resourceScroll = null!;
    private Button slotsMode = null!, resourcesMode = null!, dropButton = null!, splitButton = null!, pinButton = null!, maxButton = null!;
    private Label capacity = null!, free = null!, selection = null!, subtitle = null!, description = null!,
        quantityText = null!, unitText = null!, totalText = null!, notice = null!, previewText = null!, listEmpty = null!, pickupText = null!;
    private ProgressBar meter = null!;
    private TextureRect preview = null!;
    private PanelContainer pickupPanel = null!;
    private LineEdit search = null!;
    private LineEdit amount = null!;
    private int actionQuantity=1,actionMaximum=1;
    private HSlider amountSlider = null!;
    private InventoryAddress? selectedAddress = InventoryAddress.Hotbar(0);
    private ResourceKind selectedResource;
    private int selectedEquipment = -1;
    private bool resourceMode, refreshQueued, dropPending, iconBakeStarted;
    internal bool ResourceIconsReady {get;private set;}
    internal Texture2D? ResourceIcon(ResourceKind kind)=>Art(kind);
    private InventoryDropRequest? drag;
    public bool IsOpen { get; private set; }
    public int SelectedQuickSlot { get; private set; }
    internal bool IsEditingText => IsOpen && GetViewport().GuiGetFocusOwner() is LineEdit;
    internal event Action? CloseRequested;
    internal event Action<InventoryDropRequest>? DropRequested;

    private sealed record SlotView(InventoryDragButton Button, TextureRect Art, Label Name, Label Quantity);
    private sealed record ResourceRow(InventoryDragButton Button, Label Quantity, Label Space);

    public override void _Ready()
    {
        Layer = 5;
        var root = new Control { Name = "InventoryRoot", MouseFilter = Control.MouseFilterEnum.Ignore };
        AddChild(root);
        root.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        overlay = new InventoryDropSurface { Name = "InventoryOverlay", MouseFilter = Control.MouseFilterEnum.Stop };
        root.AddChild(overlay);
        overlay.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var shade = new ColorRect { Color = new Color(.025f, .035f, .04f, .62f), MouseFilter = Control.MouseFilterEnum.Ignore };
        if (DisplayServer.GetName() != "headless")
        {
            var shader = GD.Load<Shader>("res://shaders/inventory_backdrop.gdshader");
            if (shader != null) shade.Material = new ShaderMaterial { Shader = shader };
        }
        overlay.AddChild(shade);
        shade.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        BuildInventory();
        BuildQuickAccess(root);
        BuildPickup(root);
        overlay.AcceptDrag = (position, data) => ValidDrag(data) &&
            !layout.GetGlobalRect().HasPoint(overlay.GetGlobalRect().Position + position) &&
            !hotbar.GetGlobalRect().HasPoint(overlay.GetGlobalRect().Position + position);
        overlay.ReceiveDrag = data => { if (ValidDrag(data) && drag is { } ticket) RequestDrop(ticket); };
        Inventory.Changed += ScheduleRefresh;
        Refresh();
        SetOpen(false);
    }

    public override void _ExitTree()
    {
        Inventory.Changed -= ScheduleRefresh;
        foreach (var texture in icons.Values) texture?.Dispose();
        icons.Clear();
    }

    private static StyleBoxFlat Surface(Color fill, Color border, int radius = 7, int margin = 0, int width = 1)
    {
        var box = new StyleBoxFlat { BgColor = fill, BorderColor = border,
            ContentMarginLeft = margin, ContentMarginRight = margin, ContentMarginTop = margin, ContentMarginBottom = margin };
        box.SetCornerRadiusAll(radius);
        box.SetBorderWidthAll(width);
        return box;
    }

    private static Label Caption(string value, int size = 13, Color? color = null)
    {
        var label = new Label { Text = value, MouseFilter = Control.MouseFilterEnum.Ignore };
        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color ?? Muted);
        return label;
    }

    private static VBoxContainer Column(int separation)
    {
        var result = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        result.AddThemeConstantOverride("separation", separation);
        return result;
    }

    private static HBoxContainer Row(int separation)
    {
        var result = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        result.AddThemeConstantOverride("separation", separation);
        return result;
    }

    private static Control Spacer(bool vertical = false) => new()
    {
        MouseFilter = Control.MouseFilterEnum.Ignore,
        SizeFlagsHorizontal = vertical ? Control.SizeFlags.Fill : Control.SizeFlags.ExpandFill,
        SizeFlagsVertical = vertical ? Control.SizeFlags.ExpandFill : Control.SizeFlags.Fill
    };

    private static void Rule(Control parent)
    {
        parent.AddChild(new ColorRect { Color = new Color(.40f, .56f, .56f, .25f),
            CustomMinimumSize = new Vector2(0, 1), MouseFilter = Control.MouseFilterEnum.Ignore });
    }

    private static T StyleButton<T>(T button, string name, string text, Vector2 size, bool toggle = false) where T : Button
    {
        button.Name = name; button.Text = text; button.CustomMinimumSize = size;
        button.FocusMode = Control.FocusModeEnum.None; button.ToggleMode = toggle;
        button.AddThemeFontSizeOverride("font_size", 13);
        button.AddThemeColorOverride("font_color", Ink);
        button.AddThemeColorOverride("font_hover_color", Colors.White);
        button.AddThemeColorOverride("font_pressed_color", Accent);
        button.AddThemeColorOverride("font_disabled_color", Dim);
        button.AddThemeStyleboxOverride("normal", Surface(new("17282f"), Border, 7, 5));
        button.AddThemeStyleboxOverride("hover", Surface(new("233d43"), new("68918e"), 7, 5));
        var selected = Surface(new("383429"), Accent, 7, 5, 2);
        selected.ShadowColor = new Color(.91f, .67f, .32f, .19f); selected.ShadowSize = 5;
        button.AddThemeStyleboxOverride("pressed", selected);
        button.AddThemeStyleboxOverride("hover_pressed", selected);
        button.AddThemeStyleboxOverride("disabled", Surface(new("142126"), new("27383d"), 7, 5));
        return button;
    }

    private static Button ButtonFor(string name, string text, Vector2 size, bool toggle = false) =>
        StyleButton(new Button(), name, text, size, toggle);

    private Texture2D? Art(ResourceKind kind)
    {
        if (kind == ResourceKind.None) return null;
        var authored=ResourceInventoryIcons.Dedicated(kind);
        if(authored is not null)return authored;
        if (!icons.TryGetValue(kind, out var icon)) { icon = ResourceInventoryIcons.Create(kind); icons[kind] = icon; }
        return icon;
    }

    private static TextureRect Picture(Vector2 size) => new()
    {
        CustomMinimumSize = size, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
        StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = Control.MouseFilterEnum.Ignore
    };

    private static Texture2D? EquipmentIcon(int index)
    {
        if (DisplayServer.GetName() == "headless") return null;
        string[] paths = {
            "M4 16v-3a8 8 0 0 1 16 0v3M2 16h20M7 13h10M12 5v5",
            "M8 4l4 3 4-3 6 4-3 5-3-2v10H8V11l-3 2-3-5zM12 7v14",
            "M7 12V5l3-2v7l3-7v7l3-5v6l3-3v6c0 4-3 7-7 7l-5-3-3-6z",
            "M6 3h12l2 18h-6l-2-10-2 10H4zM6 7h12",
            "M5 4h7v9l3 3 5 1 2 4H3v-6l2-3zM3 18h16",
            "M12 3l8 4v6c0 4-5 8-8 9-3-1-8-5-8-9V7zM9 12h6M12 9v6"
        };
        using var image = new Image();
        return image.LoadSvgFromString("<svg xmlns='http://www.w3.org/2000/svg' width='48' height='48' viewBox='0 0 24 24'><path fill='none' stroke='#97aaa9' stroke-width='1.5' stroke-linejoin='round' stroke-linecap='round' d='" + paths[index] + "'/></svg>") == Error.Ok
            ? ImageTexture.CreateFromImage(image) : null;
    }

    private static VBoxContainer Pane(Control parent, string name, float weight, float minimum)
    {
        var frame = new PanelContainer { Name = name, CustomMinimumSize = new Vector2(minimum, 0),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsStretchRatio = weight, MouseFilter = Control.MouseFilterEnum.Stop };
        var surface = Surface(new Color(.055f, .09f, .11f, .97f), Border, 11, 13);
        surface.ShadowColor = new Color(0, 0, 0, .30f); surface.ShadowSize = 5;
        frame.AddThemeStyleboxOverride("panel", surface);
        parent.AddChild(frame);
        var content = Column(7); frame.AddChild(content); return content;
    }

    private void BuildInventory()
    {
        var panel = Column(9);
        layout = panel; panel.Name = "InventoryPanel";
        overlay.AddChild(panel);
        panel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        panel.OffsetLeft = 54; panel.OffsetRight = -54; panel.OffsetTop = 22; panel.OffsetBottom = -119;

        var header = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Stop };
        header.AddThemeStyleboxOverride("panel", Surface(new("101e26"), Border, 10, 9));
        panel.AddChild(header);
        var nav = Row(9); header.AddChild(nav);
        var brand = Column(0);
        brand.CustomMinimumSize = new Vector2(170, 0);
        brand.AddChild(Caption("P R E D A T O R   I S L E", 12, Accent));
        brand.AddChild(Caption("Survival inventory", 20, Ink));
        nav.AddChild(brand);
        var inventory = ButtonFor("Navigation0", "Inventory", new Vector2(110, 38), true);
        inventory.ButtonPressed = true; inventory.Pressed += () => inventory.SetPressedNoSignal(true); nav.AddChild(inventory);
        var crafting = ButtonFor("Navigation1", "Crafting", new Vector2(104, 38)); crafting.Disabled = true; nav.AddChild(crafting);
        nav.AddChild(Spacer());
        nav.AddChild(Caption("FIELD PACK   /   01", 11, Dim));
        var close = ButtonFor("CloseInventory", "TAB / ESC   ×", new Vector2(112, 38));
        close.Pressed += () => CloseRequested?.Invoke(); nav.AddChild(close);

        var body = Row(10); body.Name = "InventoryColumns"; body.SizeFlagsVertical = Control.SizeFlags.ExpandFill; panel.AddChild(body);
        BuildEquipment(Pane(body, "EquipmentPanel", .58f, 180));
        BuildBackpack(Pane(body, "BackpackPanel", 1.75f, 480));
        BuildInspector(Pane(body, "ItemInspectorPanel", .88f, 258));

        var footer = Row(12); panel.AddChild(footer);
        notice = Caption("Drag a stack to organize it, or outside the panel to drop it.", 12, Muted);
        notice.Name = "InventoryNotice"; notice.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        notice.TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis;
        footer.AddChild(notice);
        footer.AddChild(Caption("SPACE LIMIT  •  NO SLOT LIMIT", 11, Teal));
    }

    private void BuildEquipment(VBoxContainer content)
    {
        content.AddChild(Caption("01  /  LOADOUT", 11, Teal));
        content.AddChild(Caption("Equipment", 23, Ink)); Rule(content);
        var stack = Column(6); stack.Name = "EquipmentSlots"; stack.SizeFlagsVertical = Control.SizeFlags.ExpandFill; content.AddChild(stack);
        for (int i = 0; i < EquipmentNames.Length; i++)
        {
            int index = i;
            var button = ButtonFor("Equipment" + i, EquipmentNames[i], new Vector2(0, 41), true);
            button.Alignment = HorizontalAlignment.Left; button.Icon = EquipmentIcon(i); button.ExpandIcon = true;
            button.AddThemeConstantOverride("icon_max_width", 25);
            button.TooltipText = EquipmentNames[i] + " equipment slot (empty)";
            button.Pressed += () => { selectedAddress = null; selectedResource = ResourceKind.None; selectedEquipment = index; RefreshSelection(true); };
            equipment.Add(button); stack.AddChild(button);
        }
        Rule(content);
        content.AddChild(Caption("ARMOR RATING", 11, Dim));
        var armor = Row(6); armor.AddChild(Caption("0", 26, Ink)); armor.AddChild(Caption("/ 100", 12)); content.AddChild(armor);
        content.AddChild(Caption("No armor equipped", 11));
    }

    private void BuildBackpack(VBoxContainer content)
    {
        var title = Row(7); content.AddChild(title);
        var titles = Column(0); titles.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; title.AddChild(titles);
        titles.AddChild(Caption("02  /  STORAGE", 11, Teal)); titles.AddChild(Caption("Backpack", 24, Ink));
        var counts = Column(1); title.AddChild(counts);
        capacity = Caption("", 20, Accent); capacity.Name = "SpaceUsed"; capacity.HorizontalAlignment = HorizontalAlignment.Right; counts.AddChild(capacity);
        free = Caption("", 11, Muted); free.HorizontalAlignment = HorizontalAlignment.Right; counts.AddChild(free);
        meter = Meter("BackpackCapacity", 0, Inventory.Capacity, Teal, 7); content.AddChild(meter);

        var modes = Row(6); content.AddChild(modes);
        slotsMode = ButtonFor("SlotViewMode", "▦   Slots", new Vector2(92, 33), true);
        resourcesMode = ButtonFor("ResourceViewMode", "≡   Resources", new Vector2(112, 33), true);
        slotsMode.Pressed += () => SetResourceMode(false); resourcesMode.Pressed += () => SetResourceMode(true);
        modes.AddChild(slotsMode); modes.AddChild(resourcesMode);
        search = new LineEdit { Name = "ItemSearch", PlaceholderText = "Search resources", SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(110, 33), ClearButtonEnabled = true };
        search.AddThemeFontSizeOverride("font_size", 12);
        search.AddThemeStyleboxOverride("normal", Surface(new("0e1c23"), Border, 6, 6));
        search.AddThemeStyleboxOverride("focus", Surface(new("0e1c23"), Teal, 6, 6));
        search.TextChanged += _ => ApplySearch(); modes.AddChild(search);
        Rule(content);

        slotScroll = new ScrollContainer { Name = "SlotScroll", SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        content.AddChild(slotScroll);
        var center = new CenterContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        slotScroll.AddChild(center);
        grid = new GridContainer { Name = "BackpackGrid", Columns = SpaceInventory.Columns, MouseFilter = Control.MouseFilterEnum.Ignore };
        grid.AddThemeConstantOverride("h_separation", 6); grid.AddThemeConstantOverride("v_separation", 6);
        center.AddChild(grid);

        resourceScroll = new ScrollContainer { Name = "ResourceScroll", SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        content.AddChild(resourceScroll);
        var list = Column(5); list.Name = "ResourceList"; list.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; resourceScroll.AddChild(list);
        var headings = Row(10); headings.AddChild(Caption("MATERIAL", 11, Dim)); headings.AddChild(Spacer());
        var units = Caption("COUNT", 11, Dim); units.CustomMinimumSize = new Vector2(62, 0); headings.AddChild(units);
        var space = Caption("SPACE", 11, Dim); space.CustomMinimumSize = new Vector2(64, 0); headings.AddChild(space); list.AddChild(headings);
        foreach (var definition in InventoryResources.All) BuildResourceRow(list, definition);
        listEmpty = Caption("No resources match your search.", 13); list.AddChild(listEmpty);
        resourceScroll.Hide();
        content.AddChild(Caption("Stacks share the same capacity, including hotbar items.", 11, Dim));
    }

    private void BuildResourceRow(Control list, ResourceDefinition definition)
    {
        var kind = definition.Kind;
        var button = StyleButton(new InventoryDragButton(), "Resource" + kind, "", new Vector2(0, 48), true);
        button.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; list.AddChild(button);
        var row = Row(9); button.AddChild(row); row.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        row.OffsetLeft = 8; row.OffsetRight = -9; row.OffsetTop = 3; row.OffsetBottom = -3;
        var art = Picture(new Vector2(42, 38)); art.Texture = Art(kind); row.AddChild(art);
        var label = Caption(definition.Name, 15, Ink); label.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; row.AddChild(label);
        var quantity = Caption("", 16, Ink); quantity.CustomMinimumSize = new Vector2(62, 0); row.AddChild(quantity);
        var space = Caption("", 13, Teal); space.CustomMinimumSize = new Vector2(64, 0); row.AddChild(space);
        button.Pressed += () => { selectedAddress = null; selectedResource = kind; selectedEquipment = -1; RefreshSelection(true); };
        button.StartDrag = source => StartDrag(source, null, kind);
        resourceRows.Add(kind, new ResourceRow(button, quantity, space));
    }

    private SlotView MakeSlot(InventoryAddress address)
    {
        string name = address.Quick ? "QuickSlot" : "Backpack";
        var button = StyleButton(new InventoryDragButton(), name + (address.Index + 1), "",
            address.Quick ? new Vector2(58, 62) : new Vector2(70, 70), true);
        var art = Picture(new Vector2(0, 0)); button.AddChild(art);
        art.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        art.OffsetLeft = 9; art.OffsetRight = -9; art.OffsetTop = 7; art.OffsetBottom = address.Quick ? -10 : -22;
        var index = Caption((address.Index + 1).ToString(), 10, Dim); button.AddChild(index); index.Position = new Vector2(5, 2);
        var title = Caption("", 10, Muted); title.HorizontalAlignment = HorizontalAlignment.Center; button.AddChild(title);
        title.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide); title.OffsetTop = -18; title.OffsetBottom = -4;
        var quantity = Caption("", 13, Ink); quantity.HorizontalAlignment = HorizontalAlignment.Right; button.AddChild(quantity);
        quantity.AnchorLeft = 0; quantity.AnchorRight = 1; quantity.AnchorTop = 1; quantity.AnchorBottom = 1;
        quantity.OffsetLeft = 17; quantity.OffsetRight = -5;
        quantity.OffsetTop = address.Quick ? -19 : -31; quantity.OffsetBottom = address.Quick ? -3 : -16;
        quantity.AddThemeColorOverride("font_outline_color", new Color(.02f, .04f, .05f, .95f));
        quantity.AddThemeConstantOverride("outline_size", 4);
        button.Pressed += () =>
        {
            if (address.Quick) SelectQuickSlot(address.Index);
            else { selectedAddress = address; selectedResource = ResourceKind.None; selectedEquipment = -1; RefreshSelection(true); }
        };
        button.StartDrag = source => StartDrag(source, address, ResourceKind.None);
        button.AcceptDrag = data => CanMoveDrag(data, address);
        button.ReceiveDrag = data =>
        {
            if (CanMoveDrag(data, address) && drag is { Address: { } from } ticket &&
                Inventory.Move(from, address, ticket.Quantity))
            {
                if (address.Quick) SelectQuickSlot(address.Index);
                else { selectedAddress = address; selectedResource = ResourceKind.None; selectedEquipment = -1; }
                ShowNotice("Stack moved."); ScheduleRefresh();
            }
            drag = null;
        };
        return new SlotView(button, art, title, quantity);
    }

    private void BuildInspector(VBoxContainer content)
    {
        content.AddChild(Caption("03  /  ITEM DETAILS", 11, Teal));
        selection = Caption("Quick slot 1", 23, Ink); selection.Name = "SelectionTitle";
        selection.AutowrapMode = TextServer.AutowrapMode.WordSmart; content.AddChild(selection);
        subtitle = Caption("Quick access", 12, Accent); content.AddChild(subtitle);
        var card = new PanelContainer { Name = "ItemPreview", CustomMinimumSize = new Vector2(0, 96),
            SizeFlagsVertical = Control.SizeFlags.ExpandFill, MouseFilter = Control.MouseFilterEnum.Ignore };
        card.AddThemeStyleboxOverride("panel", Surface(new("0b1920"), Border, 9, 7)); content.AddChild(card);
        var previewColumn = Column(1); card.AddChild(previewColumn);
        preview = Picture(new Vector2(0, 67)); preview.SizeFlagsVertical = Control.SizeFlags.ExpandFill; previewColumn.AddChild(preview);
        previewText = Caption("EMPTY SLOT", 11, Dim); previewText.HorizontalAlignment = HorizontalAlignment.Center; previewColumn.AddChild(previewText);
        description = Caption("", 12); description.AutowrapMode = TextServer.AutowrapMode.WordSmart; content.AddChild(description);
        Rule(content);
        quantityText = Stat(content, "Quantity"); unitText = Stat(content, "Space per item"); totalText = Stat(content, "Total space");
        Rule(content);
        var amountRow = Row(5); content.AddChild(amountRow);
        amountRow.AddChild(Caption("Amount", 12));
        // All inputs share one integer, without SpinBox's deferred internal parse.
        amount = new LineEdit { Name = "ActionAmount", Text = "1", MaxLength = 12,
            Alignment = HorizontalAlignment.Right, SelectAllOnFocus = true,
            CustomMinimumSize = new Vector2(62, 32), SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        amount.AddThemeStyleboxOverride("normal", Surface(new("111e24"), Border, 5, 4));
        amount.AddThemeStyleboxOverride("focus", Surface(new("111e24"), Teal, 5, 4));
        amountRow.AddChild(amount);
        maxButton = ButtonFor("ActionMax", "MAX", new Vector2(43, 32));
        maxButton.Pressed += () => SetActionQuantity(actionMaximum); amountRow.AddChild(maxButton);
        amountSlider = new HSlider { Name = "ActionAmountSlider", MinValue = 1, MaxValue = 1,
            Step = 1, Value = 1, CustomMinimumSize = new Vector2(0, 20),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TooltipText = "Choose how many items to split or drop." };
        amountSlider.AddThemeStyleboxOverride("slider", Surface(new("17282f"), Border, 5, 2));
        amountSlider.AddThemeStyleboxOverride("grabber_area", Surface(Teal, Teal, 5, 2, 0));
        amountSlider.AddThemeStyleboxOverride("grabber_area_highlight", Surface(Accent, Accent, 5, 2, 0));
        amountSlider.ValueChanged += value => SetActionQuantity((int)Math.Round(value));
        amount.TextChanged += text =>
        {
            actionQuantity=ParseActionQuantity(text);
            amountSlider.SetValueNoSignal(actionQuantity);
            UpdateActions();
        };
        amount.TextSubmitted += _ => CommitActionQuantity();
        amount.FocusExited += CommitActionQuantityOnExit;
        content.AddChild(amountSlider);
        var actions = Row(5); content.AddChild(actions);
        splitButton = ButtonFor("ActionSplit", "Split", new Vector2(64, 34));
        splitButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        splitButton.Pressed += () =>
        {
            int quantity=CommitActionQuantity();
            if (selectedAddress is { } address && Inventory.Split(address, quantity)) ShowNotice("Stack split into a new slot.");
        };
        actions.AddChild(splitButton);
        dropButton = ButtonFor("ActionDrop", "Drop ↓", new Vector2(64, 34));
        dropButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        dropButton.AddThemeColorOverride("font_color", Danger);
        dropButton.Pressed += () => { int quantity=CommitActionQuantity(); var stack = SelectedStack(); if (!stack.IsEmpty) RequestDrop(new InventoryDropRequest(selectedAddress, stack.Kind, quantity, Inventory.Revision)); };
        actions.AddChild(dropButton);
        pinButton = ButtonFor("ActionEquip", "Move to hotbar", new Vector2(0, 32));
        pinButton.Pressed += () =>
        {
            if (selectedAddress is not { Quick: false } address) return;
            var stack = Inventory.At(address);
            for (int i = 0; i < QuickSlotCount; i++)
            {
                var target = InventoryAddress.Hotbar(i);
                if (!Inventory.At(target).IsEmpty) continue;
                if (Inventory.Move(address, target, stack.Quantity))
                { SelectQuickSlot(i); ShowNotice("Stack assigned to hotbar."); }
                break;
            }
        };
        content.AddChild(pinButton);
    }

    private static Label Stat(Control parent, string name)
    {
        var row = Row(5); parent.AddChild(row);
        var title = Caption(name, 12, Muted); title.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill; row.AddChild(title);
        var value = Caption("—", 13, Ink); row.AddChild(value); return value;
    }

    private void BuildQuickAccess(Control root)
    {
        var hud = new Control { Name = "QuickAccess", MouseFilter = Control.MouseFilterEnum.Ignore };
        root.AddChild(hud); hud.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomWide);
        hud.OffsetLeft = 20; hud.OffsetRight = -20; hud.OffsetTop = -95; hud.OffsetBottom = -15;
        var vitals = Column(5); vitals.Name = "PlayerVitals"; hud.AddChild(vitals);
        vitals.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.BottomLeft); vitals.OffsetTop = -75; vitals.OffsetRight = 218;
        AddVital(vitals, "HEALTH", 100, new("c76c62"));
        AddVital(vitals, "STAMINA", 100, Accent);
        AddVital(vitals, "ARMOR", 0, new("86a9ba"));
        var center = new CenterContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        hud.AddChild(center); center.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        var bar = Row(5); bar.Name = "Hotbar"; hotbar = bar; center.AddChild(bar);
        for (int i = 0; i < QuickSlotCount; i++)
        {
            var view = MakeSlot(InventoryAddress.Hotbar(i)); quick.Add(view); bar.AddChild(view.Button);
        }
    }

    private void BuildPickup(Control root)
    {
        pickupPanel = new PanelContainer { Name = "ResourcePickupPrompt", MouseFilter = Control.MouseFilterEnum.Ignore };
        pickupPanel.AddThemeStyleboxOverride("panel", Surface(new Color(.045f, .08f, .09f, .94f), Teal, 7, 9));
        root.AddChild(pickupPanel);
        pickupPanel.AnchorLeft = pickupPanel.AnchorRight = .5f; pickupPanel.AnchorTop = pickupPanel.AnchorBottom = .5f;
        pickupPanel.OffsetLeft = -150; pickupPanel.OffsetRight = 150; pickupPanel.OffsetTop = 35; pickupPanel.OffsetBottom = 71;
        pickupText = Caption("", 14, Ink); pickupText.HorizontalAlignment = HorizontalAlignment.Center; pickupPanel.AddChild(pickupText);
        pickupPanel.Hide();
    }

    internal void SetPickupHint(string value)
    {
        pickupPanel.Visible = !IsOpen && value.Length > 0;
        if (pickupText.Text != value) pickupText.Text = value;
    }

    private static ProgressBar Meter(string name, int value, int maximum, Color color, float height)
    {
        var bar = new ProgressBar { Name = name, MaxValue = maximum, Value = value, ShowPercentage = false,
            CustomMinimumSize = new Vector2(0, height), MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        bar.AddThemeStyleboxOverride("background", Surface(new("26383d"), new("26383d"), 3, 0, 0));
        bar.AddThemeStyleboxOverride("fill", Surface(color, color, 3, 0, 0));
        return bar;
    }

    private static void AddVital(Control parent, string name, int value, Color color)
    {
        var row = Row(6); row.CustomMinimumSize = new Vector2(0, 20); parent.AddChild(row);
        var title = Caption(name, 9, color); title.CustomMinimumSize = new Vector2(52, 0); row.AddChild(title);
        var bar = Meter(name, value, 100, color, 7); bar.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter; row.AddChild(bar);
        var number = Caption(value.ToString(), 12, Ink); number.CustomMinimumSize = new Vector2(26, 0); number.HorizontalAlignment = HorizontalAlignment.Right; row.AddChild(number);
    }

    internal void SetOpen(bool open)
    {
        IsOpen = open; overlay.Visible = open; pickupPanel.Hide();
        foreach (var view in quick) view.Button.MouseFilter = open ? Control.MouseFilterEnum.Stop : Control.MouseFilterEnum.Ignore;
        if (!open)
        {
            drag = null; GetViewport().GuiGetFocusOwner()?.ReleaseFocus();
            SelectQuickSlot(SelectedQuickSlot);
        }
        else
        {
            Refresh();
            BeginResourceIcons();
        }
    }

    private async void BeginResourceIcons()
    {
        if(iconBakeStarted)return;
        iconBakeStarted=true;
        try
        {
            foreach(var definition in InventoryResources.All)Art(definition.Kind);
            bool ready=await ResourceInventoryIcons.Bake(this,icons);
            if(GodotObject.IsInstanceValid(this)&&IsInsideTree())ResourceIconsReady=ready;
        }
        catch(Exception error)
        {
            if(GodotObject.IsInstanceValid(this)&&IsInsideTree())GD.PushError("Resource thumbnails: "+error);
        }
    }

    internal void SelectQuickSlot(int index)
    {
        if (index < 0 || index >= QuickSlotCount) return;
        SelectedQuickSlot = index; selectedAddress = InventoryAddress.Hotbar(index); selectedResource = ResourceKind.None; selectedEquipment = -1;
        RefreshSelection(true);
    }

    internal void CycleQuickSlot(int delta) => SelectQuickSlot((SelectedQuickSlot + delta + QuickSlotCount) % QuickSlotCount);

    internal void SetResourceMode(bool enabled)
    {
        resourceMode = enabled; slotScroll.Visible = !enabled; resourceScroll.Visible = enabled;
        slotsMode.SetPressedNoSignal(!enabled); resourcesMode.SetPressedNoSignal(enabled);
        if (enabled && selectedAddress.HasValue && !Inventory.At(selectedAddress.Value).IsEmpty)
        {
            selectedResource = Inventory.At(selectedAddress.Value).Kind; selectedAddress = null;
        }
        else if (!enabled && selectedResource != ResourceKind.None)
        {
            for (int i = 0; i < Inventory.BackpackSlots; i++)
                if (Inventory.At(InventoryAddress.Backpack(i)).Kind == selectedResource)
                { selectedAddress = InventoryAddress.Backpack(i); break; }
            if (!selectedAddress.HasValue)
                for (int i = 0; i < QuickSlotCount; i++)
                    if (Inventory.At(InventoryAddress.Hotbar(i)).Kind == selectedResource)
                    { selectedAddress = InventoryAddress.Hotbar(i); break; }
            selectedResource = ResourceKind.None;
        }
        RefreshSelection(true); ApplySearch();
    }

    private void ScheduleRefresh()
    {
        if (refreshQueued || !IsInsideTree()) return;
        refreshQueued = true;
        Callable.From(Refresh).CallDeferred();
    }

    private void Refresh()
    {
        refreshQueued = false;
        while (backpack.Count < Inventory.BackpackSlots)
        {
            var view = MakeSlot(InventoryAddress.Backpack(backpack.Count));
            backpack.Add(view); grid.AddChild(view.Button);
        }
        while (backpack.Count > Inventory.BackpackSlots)
        {
            var last = backpack[^1]; backpack.RemoveAt(backpack.Count - 1);
            grid.RemoveChild(last.Button); last.Button.QueueFree();
        }
        if (selectedAddress.HasValue && !Inventory.IsAddress(selectedAddress.Value)) selectedAddress = null;
        capacity.Text = $"{Inventory.UsedSpace:N0} / {Inventory.Capacity:N0}";
        free.Text = $"{Inventory.FreeSpace:N0} space available"; meter.Value = Inventory.UsedSpace;
        meter.AddThemeStyleboxOverride("fill", Surface(Inventory.FreeSpace == 0 ? Danger : Teal, Inventory.FreeSpace == 0 ? Danger : Teal, 3, 0, 0));
        for (int i = 0; i < backpack.Count; i++) UpdateSlot(backpack[i], InventoryAddress.Backpack(i));
        for (int i = 0; i < quick.Count; i++) UpdateSlot(quick[i], InventoryAddress.Hotbar(i));
        foreach (var pair in resourceRows)
        {
            int count = Inventory.Count(pair.Key);
            pair.Value.Quantity.Text = count.ToString("N0"); pair.Value.Space.Text = (count * InventoryResources.Get(pair.Key).Space).ToString("N0");
        }
        slotsMode.SetPressedNoSignal(!resourceMode); resourcesMode.SetPressedNoSignal(resourceMode);
        ApplySearch(); RefreshSelection(false);
    }

    private void UpdateSlot(SlotView view, InventoryAddress address)
    {
        var stack = Inventory.At(address);
        view.Art.Texture = Art(stack.Kind); view.Name.Text = stack.IsEmpty || address.Quick ? "" : InventoryResources.Get(stack.Kind).Name;
        view.Quantity.Text = stack.IsEmpty ? "" : stack.Quantity.ToString("N0");
        view.Button.TooltipText = stack.IsEmpty ? (address.Quick ? "Quick slot " : "Backpack slot ") + (address.Index + 1) + " (empty)" :
            $"{InventoryResources.Get(stack.Kind).Name} × {stack.Quantity:N0}\n{stack.Space:N0} space";
    }

    private void ApplySearch()
    {
        string term = search.Text.Trim();
        bool Match(ResourceKind kind) => term.Length == 0 || (InventoryResources.IsValid(kind) &&
            InventoryResources.Get(kind).Name.Contains(term, StringComparison.OrdinalIgnoreCase));
        for (int i = 0; i < backpack.Count; i++)
        {
            var stack = Inventory.At(InventoryAddress.Backpack(i));
            // Dim unmatched stacks without changing slot addresses or hiding valid drop targets.
            backpack[i].Button.Modulate = stack.IsEmpty || Match(stack.Kind) ? Colors.White : new Color(.48f, .54f, .55f, .58f);
        }
        int visible = 0;
        foreach (var pair in resourceRows)
        {
            bool show = Inventory.Count(pair.Key) > 0 && Match(pair.Key);
            pair.Value.Button.Visible = show; if (show) visible++;
        }
        listEmpty.Visible = visible == 0;
    }

    private ItemStack SelectedStack() => selectedAddress is { } address ? Inventory.At(address) :
        selectedResource != ResourceKind.None ? new ItemStack(selectedResource, Inventory.Count(selectedResource)) : default;

    private void RefreshSelection(bool resetAmount)
    {
        for (int i = 0; i < quick.Count; i++) quick[i].Button.SetPressedNoSignal(i == SelectedQuickSlot);
        for (int i = 0; i < backpack.Count; i++) backpack[i].Button.SetPressedNoSignal(selectedAddress == InventoryAddress.Backpack(i));
        for (int i = 0; i < equipment.Count; i++) equipment[i].SetPressedNoSignal(i == selectedEquipment);
        foreach (var pair in resourceRows) pair.Value.Button.SetPressedNoSignal(selectedResource == pair.Key);
        var stack = SelectedStack();
        string location = selectedAddress is { } address ? (address.Quick ? "Quick slot " : "Backpack slot ") + (address.Index + 1) :
            selectedEquipment >= 0 ? EquipmentNames[selectedEquipment] : "Resources";
        if (stack.IsEmpty)
        {
            selection.Text = location; subtitle.Text = selectedEquipment >= 0 ? "Equipment slot" : "Storage";
            description.Text = "Nothing is stored here."; preview.Texture = null; previewText.Text = "EMPTY SLOT";
            quantityText.Text = unitText.Text = totalText.Text = "—";
        }
        else
        {
            var definition = InventoryResources.Get(stack.Kind);
            selection.Text = definition.Name; subtitle.Text = "RESOURCE  /  " + location.ToUpperInvariant();
            description.Text = definition.Description; preview.Texture = Art(stack.Kind); previewText.Text = "CRAFTING MATERIAL";
            quantityText.Text = stack.Quantity.ToString("N0"); unitText.Text = definition.Space.ToString("N0"); totalText.Text = stack.Space.ToString("N0");
        }
        int next=resetAmount?1:Math.Min(actionQuantity,Math.Max(1,stack.Quantity));
        actionMaximum=Math.Max(1,stack.Quantity);
        amountSlider.MaxValue=actionMaximum;
        SetActionQuantity(next);
    }

    private int ParseActionQuantity(string text)
    {
        if(!long.TryParse(text,System.Globalization.NumberStyles.Integer,
            System.Globalization.CultureInfo.InvariantCulture,out long parsed))return actionQuantity;
        return (int)Math.Clamp(parsed,1L,(long)actionMaximum);
    }

    private void SetActionQuantity(int value)
    {
        actionQuantity=Math.Clamp(value,1,actionMaximum);
        amountSlider.SetValueNoSignal(actionQuantity);
        amount.Text=actionQuantity.ToString(System.Globalization.CultureInfo.InvariantCulture);
        UpdateActions();
    }

    private int CommitActionQuantity()
    {
        SetActionQuantity(ParseActionQuantity(amount.Text));
        return actionQuantity;
    }

    private void CommitActionQuantityOnExit()=>CommitActionQuantity();

    private void UpdateActions()
    {
        if (dropButton is null || splitButton is null || pinButton is null) return;
        var stack = SelectedStack(); bool empty = stack.IsEmpty;
        dropButton.Disabled = empty || dropPending; amount.Editable = !empty && !dropPending; maxButton.Disabled = empty || dropPending;
        amountSlider.Editable = !empty && !dropPending && stack.Quantity > 1;
        splitButton.Disabled = empty || dropPending || !selectedAddress.HasValue || actionQuantity >= stack.Quantity;
        bool hasEmptyQuick = false;
        for (int i = 0; i < QuickSlotCount; i++) if (Inventory.At(InventoryAddress.Hotbar(i)).IsEmpty) { hasEmptyQuick = true; break; }
        pinButton.Disabled = empty || dropPending || selectedAddress is not { Quick: false } || !hasEmptyQuick;
    }

    private Variant StartDrag(InventoryDragButton source, InventoryAddress? address, ResourceKind kind)
    {
        if (!IsOpen || dropPending) return default;
        var stack = address.HasValue ? Inventory.At(address.Value) : new ItemStack(kind, Inventory.Count(kind));
        if (stack.IsEmpty) return default;
        drag = new InventoryDropRequest(address, stack.Kind, stack.Quantity, Inventory.Revision);
        var badge = new PanelContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        badge.AddThemeStyleboxOverride("panel", Surface(new("203439"), Accent, 8, 7, 2));
        var row = Row(7); badge.AddChild(row);
        var art = Picture(new Vector2(38, 38)); art.Texture = Art(stack.Kind); row.AddChild(art);
        row.AddChild(Caption($"{InventoryResources.Get(stack.Kind).Name}  ×{stack.Quantity:N0}", 15, Ink));
        source.SetDragPreview(badge);
        return "predator-inventory-stack";
    }

    private bool ValidDrag(Variant data) => IsOpen && !dropPending && drag is { } ticket && ticket.Revision == Inventory.Revision &&
        data.VariantType == Variant.Type.String && data.AsString() == "predator-inventory-stack";

    private bool CanMoveDrag(Variant data, InventoryAddress target) =>
        ValidDrag(data) && drag is { Address: { } source } ticket && Inventory.CanMove(source, target, ticket.Quantity);

    private void RequestDrop(InventoryDropRequest request)
    {
        if (dropPending || DropRequested is null) { ShowNotice("Ground drops are available in the game world.", true); return; }
        drag = null; dropPending = true; UpdateActions(); DropRequested.Invoke(request);
    }

    internal void CompleteDrop(bool accepted, string message)
    {
        dropPending = false; ShowNotice(message, !accepted); Refresh();
    }

    private void ShowNotice(string text, bool error = false)
    {
        notice.Text = text; notice.AddThemeColorOverride("font_color", error ? Danger : Teal);
    }
}

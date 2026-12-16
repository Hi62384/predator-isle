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
            await CaptureWorldResources(dir);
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
        foreach(var definition in InventoryResources.All)
        {
            var texture = hud.ResourceIcon(definition.Kind);
            Require(texture is not null && texture.ResourcePath.StartsWith("res://assets/items/icons/", StringComparison.Ordinal),
                $"{definition.Kind} is missing dedicated inventory artwork.");
            using var image=texture!.GetImage();
            int visible=0,clear=0;
            var colors=new System.Collections.Generic.HashSet<int>();
            for(int y=0;y<image.GetHeight();y+=2)for(int x=0;x<image.GetWidth();x+=2)
            {
                var pixel=image.GetPixel(x,y);
                if(pixel.A>.65f){visible++;colors.Add((pixel.R8/8<<10)|(pixel.G8/8<<5)|pixel.B8/8);}
                if(pixel.A<.05f)clear++;
            }
            Require(image.SavePng($"{directory}/Resource-{definition.Kind}-{suffix}.png")==Error.Ok,
                "Could not retain resource icon evidence.");
            Require(visible>250&&clear>250&&colors.Count>12,
                $"{definition.Kind} thumbnail at {suffix}: {visible} opaque samples, " +
                $"{clear} transparent samples, {colors.Count} distinct color bins.");
        }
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
        Require(slots.Count == SpaceInventory.Columns * SpaceInventory.MinimumRows, "Missing initial backpack rows.");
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
        Require(first.ButtonPressed && ((Label)root.FindChild("SelectionTitle", true, false)!).Text == "Wood",
            "Selected storage slot does not update the inspector.");
        var slider=(HSlider)root.FindChild("ActionAmountSlider",true,false)!;
        var number=(LineEdit)root.FindChild("ActionAmount",true,false)!;
        var split=(Button)root.FindChild("ActionSplit",true,false)!;
        var drop=(Button)root.FindChild("ActionDrop",true,false)!;
        var max=(Button)root.FindChild("ActionMax",true,false)!;
        Require(slider.Editable&&slider.MinValue==1&&slider.MaxValue==120&&
            panel.GetGlobalRect().Encloses(slider.GetGlobalRect()),"Quantity slider is missing or clipped.");
        slider.Value=27;
        Require(number.Text=="27"&&!split.Disabled,"Slider did not synchronize the split quantity.");
        number.Text="42";
        number.EmitSignal(LineEdit.SignalName.TextChanged,number.Text);
        Require(slider.Value==42,"Manual entry did not synchronize the slider.");
        number.Text="999999";
        number.EmitSignal(LineEdit.SignalName.TextChanged,number.Text);
        Require(slider.Value==120&&split.Disabled,"Out-of-range manual edit escaped the stack bounds.");
        number.Text="invalid";
        number.EmitSignal(LineEdit.SignalName.TextChanged,number.Text);
        number.EmitSignal(LineEdit.SignalName.TextSubmitted,number.Text);
        Require(number.Text=="120"&&slider.Value==120,"Invalid manual edit changed the last valid quantity.");
        max.EmitSignal(BaseButton.SignalName.Pressed);
        Require(slider.Value==120&&number.Text=="120"&&split.Disabled&&!drop.Disabled,
            "MAX must permit a full drop but not a full-stack split.");
        slider.Value=17;
        split.EmitSignal(BaseButton.SignalName.Pressed);
        await WaitDraw();
        Require(hud.Inventory.At(InventoryAddress.Backpack(0)).Quantity==103&&hud.Inventory.Count(ResourceKind.Wood)==120,
            "Slider split lost or duplicated resources.");
        Require(slider.MaxValue==103&&number.Text=="17"&&slider.Value==17,
            "Quantity controls did not clamp after a split.");
        // Restore the test cohort for the existing drag/drop checks.
        Require(hud.Inventory.Move(InventoryAddress.Backpack(7),InventoryAddress.Backpack(0),17),
            "Could not merge the test split back into the original stack.");
        await WaitDraw();
        InventoryDropRequest? amountDrop=null;
        void RecordAmountDrop(InventoryDropRequest request)
        {amountDrop=request;hud.CompleteDrop(false,"Quantity-only fixture");}
        hud.DropRequested+=RecordAmountDrop;
        slider.Value=47;
        drop.EmitSignal(BaseButton.SignalName.Pressed);
        Require(amountDrop is {Kind:ResourceKind.Wood,Quantity:47}&&hud.Inventory.Count(ResourceKind.Wood)==120,
            "Immediate slider drop did not use the selected integer.");
        amountDrop=null;
        number.Text="19";
        number.EmitSignal(LineEdit.SignalName.TextChanged,number.Text);
        drop.EmitSignal(BaseButton.SignalName.Pressed);
        Require(amountDrop is {Kind:ResourceKind.Wood,Quantity:19},"Unsubmitted manual number was not used for dropping.");
        hud.DropRequested-=RecordAmountDrop;
        slider.Value=47;
        Save(viewport, $"{directory}/Selected-{suffix}.png");
        slider.Value=1;
        var resourceMode = (Button)root.FindChild("ResourceViewMode", true, false)!;
        resourceMode.EmitSignal(BaseButton.SignalName.Pressed);
        await WaitDraw();
        Require(((Control)root.FindChild("ResourceList", true, false)!).IsVisibleInTree(), "Resource mode did not show its list.");
        Require(!((Control)root.FindChild("BackpackGrid", true, false)!).IsVisibleInTree(), "Slot mode was not hidden.");
        foreach (var resource in InventoryResources.All)
            Require(((Control)root.FindChild("Resource" + resource.Kind, true, false)!).IsVisibleInTree(),
                "Resource list omitted " + resource.Name);
        Save(viewport, $"{directory}/Resources-{suffix}.png");
        var search = (LineEdit)root.FindChild("ItemSearch", true, false)!;
        search.Text = "iron"; search.EmitSignal(LineEdit.SignalName.TextChanged, search.Text);
        await WaitDraw();
        Require(!((Control)root.FindChild("ResourceWood", true, false)!).IsVisibleInTree() &&
            ((Control)root.FindChild("ResourceIron", true, false)!).IsVisibleInTree() &&
            ((Control)root.FindChild("ResourceIronOre", true, false)!).IsVisibleInTree(), "Resource search filtering failed.");
        search.Text = ""; search.EmitSignal(LineEdit.SignalName.TextChanged, search.Text);
        ((Button)root.FindChild("SlotViewMode", true, false)!).EmitSignal(BaseButton.SignalName.Pressed);
        await WaitDraw();
        var destination = (Button)root.FindChild("Backpack18", true, false)!;
        await Drag(viewport, first.GetGlobalRect().GetCenter(), destination.GetGlobalRect().GetCenter());
        Require(hud.Inventory.At(InventoryAddress.Backpack(17)).Kind == ResourceKind.Wood &&
            hud.Inventory.BackpackSlots == 30 && hud.Inventory.UsedSpace == 680, "Native slot drag or row growth failed.");
        await WaitDraw();
        Save(viewport, $"{directory}/Expanded-{suffix}.png");
        var outside = new Vector2(18, 120);
        InventoryDropRequest? received = null;
        hud.DropRequested += request => { received = request; hud.CompleteDrop(true, "Drop request captured for UI test."); };
        await Drag(viewport, destination.GetGlobalRect().GetCenter(), outside);
        Require(received is { Kind: ResourceKind.Wood, Quantity: 120 }, "Dragging outside the inventory did not request a world drop.");
        hud.SetOpen(false);
        Require(!first.ButtonPressed && hud.SelectedQuickSlot == 0, "Closing inventory lost quick slot selection.");
        viewport.QueueFree();
        await ToSignal(GetTree(), SceneTree.SignalName.ProcessFrame);
    }

    private async Task CaptureWorldResources(string directory)
    {
        var viewport=new SubViewport{Size=new Vector2I(960,720),OwnWorld3D=true,
            RenderTargetUpdateMode=SubViewport.UpdateMode.Always};
        AddChild(viewport);
        using var env=new Godot.Environment{BackgroundMode=Godot.Environment.BGMode.Color,
            BackgroundColor=new Color(.22f,.29f,.35f),AmbientLightSource=Godot.Environment.AmbientSource.Color,
            AmbientLightColor=new Color(.88f,.94f,1),AmbientLightEnergy=.65f};
        viewport.AddChild(new WorldEnvironment{Environment=env});
        viewport.AddChild(new DirectionalLight3D{RotationDegrees=new Vector3(-48,-28,0),
            LightColor=new Color(1,.95f,.88f),LightEnergy=1.35f,ShadowEnabled=true});
        using var groundMaterial=new StandardMaterial3D{AlbedoColor=new Color(.28f,.25f,.19f),Roughness=.94f};
        using var groundMesh=new PlaneMesh{Size=new Vector2(14,14)};
        viewport.AddChild(new MeshInstance3D{Mesh=groundMesh,MaterialOverride=groundMaterial});
        var piles=new WorldResourcePiles();
        viewport.AddChild(piles);
        var inventory=SpaceInventory.WithTestResources();
        int i=0;
        foreach(var definition in InventoryResources.All)
        {
            var address=InventoryAddress.Backpack(i);
            Require(inventory.At(address).Kind==definition.Kind,"Resource fixture no longer matches starting slots.");
            Require(piles.TryDrop(inventory,new InventoryDropRequest(address,definition.Kind,1,inventory.Revision),
                new Vector3((i%3-1)*.9f,0,(i/3-1)*.9f)),"Could not render real dropped "+definition.Kind);
            i++;
        }
        Require(piles.PileCount==7,"Resource model fixture lost a resource.");
        var camera=new Camera3D{Current=true,Position=new Vector3(2.4f,3.2f,3.4f),
            Projection=Camera3D.ProjectionType.Orthogonal,Size=3.6f};
        viewport.AddChild(camera);camera.LookAt(Vector3.Zero,Vector3.Up);
        try
        {
            for(int frame=0;frame<6;frame++)await WaitDraw();
            Save(viewport,directory+"/DroppedResources.png");
        }
        finally{viewport.QueueFree();await ToSignal(GetTree(),SceneTree.SignalName.ProcessFrame);}
    }

    private async Task Drag(SubViewport viewport, Vector2 from, Vector2 to)
    {
        viewport.PushInput(new InputEventMouseMotion { Position = from, GlobalPosition = from }, true);
        viewport.PushInput(new InputEventMouseButton { Position = from, GlobalPosition = from,
            ButtonIndex = MouseButton.Left, Pressed = true, ButtonMask = MouseButtonMask.Left }, true);
        var mid = from.Lerp(to, .6f);
        viewport.PushInput(new InputEventMouseMotion { Position = mid, GlobalPosition = mid, Relative = mid - from,
            ButtonMask = MouseButtonMask.Left }, true);
        await WaitDraw();
        viewport.PushInput(new InputEventMouseMotion { Position = to, GlobalPosition = to, Relative = to - mid,
            ButtonMask = MouseButtonMask.Left }, true);
        viewport.PushInput(new InputEventMouseButton { Position = to, GlobalPosition = to, ButtonIndex = MouseButton.Left,
            Pressed = false }, true);
        await WaitDraw();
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

using Godot;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Native-property fixture: collection ownership and a deliberately invalid numeric getter.</summary>
public partial class TerrainResourceScopeFixture : Resource
{
    [Export] public Resource? direct {get;set;}
    [Export] public A nested_array {get;set;}=new();
    [Export] public D nested_dictionary {get;set;}=new();
    public bool ReturnNonnumeric {get;set;}

    public override Godot.Collections.Array<D> _GetPropertyList()=>new()
    {
        new D{["name"]="grass_probe_number",["type"]=(int)Variant.Type.Float,
            ["usage"]=(int)PropertyUsageFlags.Default}
    };

    public override Variant _Get(StringName property)=>property=="grass_probe_number"
        ?ReturnNonnumeric?Variant.From("invalid numeric getter"):Variant.From(3.125):default;
}

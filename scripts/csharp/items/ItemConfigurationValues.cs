using Godot;

namespace PredatorIsle.ItemStudio;

/// <summary>Checks the size and value types accepted by Item Studio's JSON configuration.</summary>
public partial class ItemConfigurationValues : RefCounted
{
    private const int MaximumDepth = 12;
    private const int MaximumItems = 256;

    public bool IsFinite(Variant value, int depth = 0)
    {
        if (depth > MaximumDepth)
            return false;

        switch (value.VariantType)
        {
            case Variant.Type.Nil:
            case Variant.Type.Bool:
            case Variant.Type.Int:
            case Variant.Type.String:
                return true;
            case Variant.Type.Float:
                return double.IsFinite(value.AsDouble());
            case Variant.Type.Dictionary:
            {
                using var dictionary = value.AsGodotDictionary();
                if (dictionary.Count > MaximumItems)
                    return false;
                foreach (var pair in dictionary)
                {
                    using var key = pair.Key;
                    using var item = pair.Value;
                    if (key.VariantType is not (Variant.Type.String or Variant.Type.StringName) || !IsFinite(item, depth + 1))
                        return false;
                }
                return true;
            }
            case Variant.Type.Array:
            {
                using var array = value.AsGodotArray();
                if (array.Count > MaximumItems)
                    return false;
                foreach (var element in array)
                {
                    using var item = element;
                    if (!IsFinite(item, depth + 1))
                        return false;
                }
                return true;
            }
            default:
                return false;
        }
    }
}

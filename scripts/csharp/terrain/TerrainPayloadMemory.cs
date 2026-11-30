using Godot;
using Godot.NativeInterop;
namespace PredatorIsle.Terrain;
internal static class TerrainPayloadMemory
{
    // Conservative owned numerical storage estimate, never a serialization pass.
    // Native container arguments already own their storage. These overloads
    // avoid creating an implicit owning Variant just to inspect that storage.
    internal static long Estimate(Godot.Collections.Array items,int depth=0)
        =>depth>32?1L<<40:Array(items,depth);
    internal static long Estimate(Godot.Collections.Dictionary items,int depth=0)
        =>depth>32?1L<<40:Dictionary(items,depth);
    internal static long Estimate(Variant value,int depth=0)
    {
        if(depth>32)return 1L<<40;
        return value.VariantType switch
        {
            Variant.Type.Array=>ArrayView(value,depth),
            Variant.Type.Dictionary=>DictionaryView(value,depth),
            Variant.Type.PackedByteArray or Variant.Type.PackedInt32Array or Variant.Type.PackedInt64Array or
                Variant.Type.PackedFloat32Array or Variant.Type.PackedFloat64Array or Variant.Type.PackedVector2Array or
                Variant.Type.PackedVector3Array or Variant.Type.PackedVector4Array or Variant.Type.PackedColorArray=>Packed(value),
            Variant.Type.String=>64+2L*value.AsString().Length,
            _=>64
        };
    }
    private static long ArrayView(Variant value,int depth)
    {
        // AsGodotArray/Dictionary creates a new reference-counted wrapper in
        // the 4.6 binding. Release that temporary, never the caller's Variant.
        using var items=value.AsGodotArray();
        return Array(items,depth);
    }
    private static long DictionaryView(Variant value,int depth)
    {
        using var items=value.AsGodotDictionary();
        return Dictionary(items,depth);
    }
    private static long Packed(Variant value)
    {
        // The public Godot binding owns these short-lived reference-counted
        // views. AsVector3Array()/As*Array() instead copy the entire payload to
        // managed memory, which made cache accounting allocate gigabytes during
        // remasking. Neither view writes or detaches the immutable packed data.
        using var native=value.CopyNativeVariant();
        switch(value.VariantType)
        {
            case Variant.Type.PackedByteArray:
            {using var data=NativeFuncs.godotsharp_variant_as_packed_byte_array(native);return 64L+data.Size;}
            case Variant.Type.PackedInt32Array:
            {using var data=NativeFuncs.godotsharp_variant_as_packed_int32_array(native);return 64L+4L*data.Size;}
            case Variant.Type.PackedInt64Array:
            {using var data=NativeFuncs.godotsharp_variant_as_packed_int64_array(native);return 64L+8L*data.Size;}
            case Variant.Type.PackedFloat32Array:
            {using var data=NativeFuncs.godotsharp_variant_as_packed_float32_array(native);return 64L+4L*data.Size;}
            case Variant.Type.PackedFloat64Array:
            {using var data=NativeFuncs.godotsharp_variant_as_packed_float64_array(native);return 64L+8L*data.Size;}
            case Variant.Type.PackedVector2Array:
            {using var data=NativeFuncs.godotsharp_variant_as_packed_vector2_array(native);return 64L+8L*data.Size;}
            case Variant.Type.PackedVector3Array:
            {using var data=NativeFuncs.godotsharp_variant_as_packed_vector3_array(native);return 64L+12L*data.Size;}
            case Variant.Type.PackedVector4Array:
            {using var data=NativeFuncs.godotsharp_variant_as_packed_vector4_array(native);return 64L+16L*data.Size;}
            default:
            {using var data=NativeFuncs.godotsharp_variant_as_packed_color_array(native);return 64L+16L*data.Size;}
        }
    }
    private static long Array(Godot.Collections.Array items,int depth)
    {
        long bytes=64+32L*items.Count;
        for(int i=0;i<items.Count;i++){using var item=items[i];bytes+=Estimate(item,depth+1);}
        return bytes;
    }
    private static long Dictionary(Godot.Collections.Dictionary items,int depth)
    {
        long bytes=128+64L*items.Count;
        foreach(var item in items)
        {
            using var key=item.Key;using var value=item.Value;
            bytes+=Estimate(key,depth+1)+Estimate(value,depth+1);
        }
        return bytes;
    }
}

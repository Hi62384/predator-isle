using Godot;
using System;
using System.Numerics;
using System.Runtime.InteropServices;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>
/// Entrance material units are versioned independently from geological layout.
/// Legacy canonical bakes used a 64m/32 grid and divided curvature by its 2m
/// step; current terrain uses the squared step. Geometry and other controls
/// retain their exact encoding. Only freshly decoded, privately owned cells
/// may be passed here, after the original payload hash and codec are verified.
/// </summary>
internal static class CaveEntranceMaterialEncoding
{
    internal const string Metadata="entrance_material_version";
    internal const int Legacy=1,Current=2;
    private const int Curvature=62,FullMask=(1<<CaveSurfacePayload.Texels)-1;

    internal static bool TryConvert(A cells,int version)
    {
        if(version is not (Legacy or Current))return false;
        foreach(var value in cells)
        {
            CaveJobCancellation.Checkpoint();
            if(value.VariantType!=Variant.Type.Dictionary)return false;
            var cell=value.AsGodotDictionary();
            if(!cell.TryGetValue("groups",out var groupsValue)||groupsValue.VariantType!=Variant.Type.Dictionary)return false;
            foreach(var entry in groupsValue.AsGodotDictionary().Values)
            {
                CaveJobCancellation.Checkpoint();
                if(entry.VariantType!=Variant.Type.Dictionary)return false;
                var group=entry.AsGodotDictionary();
                if(group.TryGetValue("payload",out var payloadValue))
                {
                    if(payloadValue.VariantType!=Variant.Type.PackedFloat32Array)return false;
                    var payload=payloadValue.AsFloat32Array();
                    if(payload.Length%CaveSurfacePayload.Stride!=0)return false;
                    for(int i=Curvature;i<payload.Length;i+=CaveSurfacePayload.Stride)
                    {
                        if((i/CaveSurfacePayload.Stride&255)==0)CaveJobCancellation.Checkpoint();
                        if(!float.IsFinite(payload[i]))return false;
                        if(version==Legacy)payload[i]*=.5f;
                    }
                    if(version==Legacy)group["payload"]=payload;
                }
                if(!group.TryGetValue("atlas",out var atlasValue))continue;
                if(atlasValue.VariantType!=Variant.Type.Dictionary)return false;
                var atlas=atlasValue.AsGodotDictionary();
                if(!Integer(atlas,"width",out int width)||width is <1 or >CaveSurfacePayload.Width||
                    !Integer(atlas,"height",out int height)||height<1||
                    !Integer(atlas,"vertices",out int vertices)||vertices<1||
                    !Integer(atlas,"semantic_components",out int components)||components!=67||
                    !Integer(atlas,"texels_per_vertex",out int texels)||texels is <1 or >CaveSurfacePayload.Texels||
                    !atlas.TryGetValue("bytes",out var bytesValue)||bytesValue.VariantType!=Variant.Type.PackedByteArray)return false;
                int mask=FullMask;
                if(atlas.ContainsKey("texel_mask")&&!Integer(atlas,"texel_mask",out mask))return false;
                if(mask<=0||(mask&~FullMask)!=0||BitOperations.PopCount((uint)mask)!=texels)return false;
                byte[] bytes=bytesValue.AsByteArray();
                if(bytes.Length>CaveSurfacePayload.MaxBytes||(long)width*height*16!=bytes.Length||
                    (long)vertices*texels*16>bytes.Length)return false;
                int bit=1<<(Curvature/4);
                if((mask&bit)==0)continue;
                int stride=texels*4,offset=BitOperations.PopCount((uint)(mask&(bit-1)))*4+Curvature%4;
                var floats=MemoryMarshal.Cast<byte,float>(bytes);
                for(int vertex=0;vertex<vertices;vertex++)
                {
                    if((vertex&255)==0)CaveJobCancellation.Checkpoint();
                    int index=vertex*stride+offset;
                    if(!float.IsFinite(floats[index]))return false;
                    if(version==Legacy)floats[index]*=.5f;
                }
                // AsByteArray provides a managed copy. Updating this freshly
                // decoded dictionary cannot mutate resource metadata or another
                // read's packed buffer; padding and all other lanes stay exact.
                if(version==Legacy)atlas["bytes"]=bytes;
            }
        }
        return true;
    }

    private static bool Integer(D data,string key,out int result)
    {
        result=0;
        if(!data.TryGetValue(key,out var value)||value.VariantType!=Variant.Type.Int)return false;
        long integer=value.AsInt64();if(integer<int.MinValue||integer>int.MaxValue)return false;
        result=(int)integer;return true;
    }
}

using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Threading;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CaveEntranceMaterialEncodingChecks
{
    internal static D Run(Action<bool,string> require)
    {
        using(var revisionFixture=new Resource())
        {
            require(!CaveWorkload.HasCurrentEntranceGeometry(revisionFixture),"Unversioned entrance geometry was accepted");
            revisionFixture.SetMeta("geometry_revision","invalid");
            require(!CaveWorkload.HasCurrentEntranceGeometry(revisionFixture),"Malformed entrance geometry revision was accepted");
            revisionFixture.SetMeta("geometry_revision",CaveWorkload.EntranceGeometryRevision);
            require(CaveWorkload.HasCurrentEntranceGeometry(revisionFixture),"Current entrance geometry revision was rejected");
            revisionFixture.SetMeta("geometry_revision",(long)CaveWorkload.EntranceGeometryRevision+1);
            require(!CaveWorkload.HasCurrentEntranceGeometry(revisionFixture),"Unknown future entrance geometry was accepted");
        }
        int layouts=0,malformed=0;
        foreach(bool compact in new[]{false,true})
        {
            using var original=Cells(compact,false);using var expected=Cells(compact,true);
            byte[] originalBytes=GD.VarToBytes(original),expectedBytes=GD.VarToBytes(expected);
            using var legacy=Asset(original);
            require(!legacy.HasMeta(CaveEntranceMaterialEncoding.Metadata),"Legacy fixture unexpectedly declares a material version");
            using var raw=CaveWorkload.ReadStoredEntranceCells(legacy);
            require(raw is not null&&originalBytes.AsSpan().SequenceEqual(GD.VarToBytes(raw)),
                "Raw legacy payload no longer round-trips independently of material conversion");
            using var first=CaveWorkload.ReadEntranceCells(legacy);using var second=CaveWorkload.ReadEntranceCells(legacy);
            require(first is not null&&second is not null&&expectedBytes.AsSpan().SequenceEqual(GD.VarToBytes(first))&&
                expectedBytes.AsSpan().SequenceEqual(GD.VarToBytes(second)),
                "Legacy entrance conversion changed another lane/padding/field or converted repeated reads twice");
            require(originalBytes.AsSpan().SequenceEqual(GD.VarToBytes(original))&&
                originalBytes.AsSpan().SequenceEqual(legacy.GetMeta("cells_bytes").AsByteArray()),
                "Runtime legacy conversion modified the source graph or resource bytes");
            Atlas(first!)["bytes"]=new byte[16];
            require(expectedBytes.AsSpan().SequenceEqual(GD.VarToBytes(second!))&&
                originalBytes.AsSpan().SequenceEqual(legacy.GetMeta("cells_bytes").AsByteArray()),
                "Independent entrance reads share a mutable decoded atlas");

            legacy.SetMeta(CaveEntranceMaterialEncoding.Metadata,CaveEntranceMaterialEncoding.Legacy);
            using var explicitLegacy=CaveWorkload.ReadEntranceCells(legacy);
            require(explicitLegacy is not null&&expectedBytes.AsSpan().SequenceEqual(GD.VarToBytes(explicitLegacy)),
                "Explicit legacy material version differs from absent legacy version");
            using var current=Asset(expected);current.SetMeta(CaveEntranceMaterialEncoding.Metadata,CaveEntranceMaterialEncoding.Current);
            using var untouched=CaveWorkload.ReadEntranceCells(current);
            require(untouched is not null&&expectedBytes.AsSpan().SequenceEqual(GD.VarToBytes(untouched)),
                "Current-version entrance materials were converted again");

            foreach(Variant version in new Variant[]{0,3,long.MaxValue,"2",2.0})
            {
                current.SetMeta(CaveEntranceMaterialEncoding.Metadata,version);
                require(CaveWorkload.ReadEntranceCells(current) is null,"Unknown or malformed material version was accepted");
            }
            current.SetMeta(CaveEntranceMaterialEncoding.Metadata,CaveEntranceMaterialEncoding.Current);
            string goodHash=current.GetMeta("cells_sha256").AsString();current.SetMeta("cells_sha256",new string('0',64));
            require(CaveWorkload.ReadStoredEntranceCells(current) is null&&CaveWorkload.ReadEntranceCells(current) is null,
                "Bad original payload hash reached material conversion");
            current.SetMeta("cells_sha256",goodHash);
            using(var cancellation=new CancellationTokenSource())
            {
                cancellation.Cancel();bool cancelled=false;
                using(CaveJobCancellation.Enter(cancellation.Token))
                    try{CaveWorkload.ReadEntranceCells(legacy);}catch(OperationCanceledException){cancelled=true;}
                require(cancelled&&originalBytes.AsSpan().SequenceEqual(legacy.GetMeta("cells_bytes").AsByteArray()),
                    "Cancelled legacy read completed or modified the asset");
                using var privateCopy=original.Duplicate(true);cancelled=false;
                using(CaveJobCancellation.Enter(cancellation.Token))
                    try{CaveEntranceMaterialEncoding.TryConvert(privateCopy,CaveEntranceMaterialEncoding.Legacy);}
                    catch(OperationCanceledException){cancelled=true;}
                require(cancelled&&originalBytes.AsSpan().SequenceEqual(GD.VarToBytes(privateCopy)),
                    "Cancelled material conversion ignored its worker token");
            }

            var mutations=new Dictionary<string,Action<D>>(StringComparer.Ordinal)
            {
                ["zero_width"]=atlas=>atlas["width"]=0,
                ["zero_height"]=atlas=>atlas["height"]=0,
                ["zero_vertices"]=atlas=>atlas["vertices"]=0,
                ["unbounded_vertices"]=atlas=>atlas["vertices"]=int.MaxValue,
                ["wrong_component_contract"]=atlas=>atlas["semantic_components"]=68,
                ["zero_texels"]=atlas=>atlas["texels_per_vertex"]=0,
                ["unknown_mask_lane"]=atlas=>atlas["texel_mask"]=1<<20,
                ["empty_mask"]=atlas=>atlas["texel_mask"]=0,
                ["wrong_mask_population"]=atlas=>atlas["texel_mask"]=1,
                ["nonnumeric_mask"]=atlas=>atlas["texel_mask"]="invalid",
                ["short_bytes"]=atlas=>atlas["bytes"]=new byte[12],
                ["nonbyte_payload"]=atlas=>atlas["bytes"]=new[]{1f,2f,3f,4f},
                ["nonfinite_curvature"]=atlas=>
                {
                    byte[] bytes=atlas["bytes"].AsByteArray();MemoryMarshal.Cast<byte,float>(bytes)[compact?2:62]=float.NaN;atlas["bytes"]=bytes;
                }
            };
            foreach(var mutation in mutations)
            foreach(int version in new[]{CaveEntranceMaterialEncoding.Legacy,CaveEntranceMaterialEncoding.Current})
            {
                using var changed=original.Duplicate(true);mutation.Value(Atlas(changed));
                using var asset=Asset(changed);asset.SetMeta(CaveEntranceMaterialEncoding.Metadata,version);
                using var validRaw=CaveWorkload.ReadStoredEntranceCells(asset);
                require(validRaw is not null,"Malformed-material fixture failed raw hash/codec instead: "+mutation.Key);
                require(CaveWorkload.ReadEntranceCells(asset) is null,"Malformed material layout was accepted: "+mutation.Key);
                malformed++;
            }
            layouts++;
        }
        return new D{["layouts"]=layouts,["malformed_layout_rejections"]=malformed,
            ["legacy_version"]=CaveEntranceMaterialEncoding.Legacy,["current_version"]=CaveEntranceMaterialEncoding.Current,
            ["raw_hash_and_codec_preserved"]=true,["independent_reads"]=true,["current_version_identity"]=true,
            ["cancellation_checked"]=true,["scope"]="Synthetic full/compact payloads, all other lanes/padding/metadata/collision exact; all 21 saved assets have separate whole-payload compatibility evidence."};
    }

    private static Resource Asset(A cells)
    {
        byte[] bytes=GD.VarToBytes(cells);var resource=new Resource();
        resource.SetMeta("cells_bytes",bytes);resource.SetMeta("cells_sha256",Convert.ToHexString(SHA256.HashData(bytes)));
        return resource;
    }

    private static D Atlas(A cells)=>cells[0].AsGodotDictionary()["groups"].AsGodotDictionary()["surface"].AsGodotDictionary()["atlas"].AsGodotDictionary();

    private static A Cells(bool compact,bool current)
    {
        int stride=compact?8:CaveSurfacePayload.Stride,offset=compact?2:62;
        var floats=Enumerable.Range(0,stride*2+4).Select(i=>(float)(i+1)).ToArray();
        var payload=Enumerable.Range(0,CaveSurfacePayload.Stride*2).Select(i=>(float)(i+1)).ToArray();
        if(current){floats[offset]*=.5f;floats[stride+offset]*=.5f;payload[62]*=.5f;payload[CaveSurfacePayload.Stride+62]*=.5f;}
        var atlas=new D{["width"]=floats.Length/4,["height"]=1,["vertices"]=2,["semantic_components"]=67,
            ["texels_per_vertex"]=stride/4,["bytes"]=MemoryMarshal.AsBytes(floats.AsSpan()).ToArray()};
        if(compact)atlas["texel_mask"]=(1<<15)|(1<<16);
        return new A{new D{["valid"]=true,["key"]=Vector3I.Zero,["groups"]=new D
        { ["surface"]=new D{["atlas"]=atlas,["payload"]=payload,["arrays"]=new A()} },
            ["collision_faces"]=new[]{Vector3.Zero,Vector3.Right,Vector3.Back},["water"]=new D(),["frontiers"]=new D()}};
    }
}

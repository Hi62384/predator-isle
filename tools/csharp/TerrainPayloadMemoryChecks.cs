using Godot;
using PredatorIsle.Terrain;
using System;
using System.Threading.Tasks;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class TerrainPayloadMemoryChecks
{
    internal static D Run(Action<bool,string> require)
    {
        foreach(int count in new[]{0,1,513})
        {
            var values=new (Variant Value,int Width)[]
            {
                (new byte[count],1),(new int[count],4),(new long[count],8),
                (new float[count],4),(new double[count],8),(new Vector2[count],8),
                (new Vector3[count],12),(new Vector4[count],16),(new Color[count],16)
            };
            foreach(var (value,width) in values)
            {
                using var retained=value;
                require(TerrainPayloadMemory.Estimate(value)==64L+width*(long)count,
                    "Packed payload cache accounting changed for "+value.VariantType+".");
            }
        }
        var faces=new Vector3[160*160*6];
        for(int i=0;i<faces.Length;i++)faces[i]=new Vector3(i%160,(i%31)*.125f,i/160);
        using var packed=Variant.From(faces);
        long expected=64L+faces.LongLength*12;
        require(TerrainPayloadMemory.Estimate(packed)==expected,"Actual terrain-sized packed data was miscounted.");
        // Warm the binding/JIT before testing the hot accounting operation.
        for(int i=0;i<4;i++)TerrainPayloadMemory.Estimate(packed);
        long began=GC.GetAllocatedBytesForCurrentThread();long sum=0;
        for(int i=0;i<64;i++)sum+=TerrainPayloadMemory.Estimate(packed);
        long allocated=GC.GetAllocatedBytesForCurrentThread()-began;
        require(sum==64*expected&&allocated<4096,
            $"Cache accounting copied a packed terrain payload ({allocated} managed bytes for64 reads).");
        require(packed.AsVector3Array().AsSpan().SequenceEqual(faces),"Accounting disposed or altered its caller's retained packed data.");
        long[] results=new long[4];
        Parallel.For(0,results.Length,worker=>
        {
            long total=0;for(int i=0;i<32;i++)total+=TerrainPayloadMemory.Estimate(packed);results[worker]=total;
        });
        foreach(long total in results)require(total==32*expected,"Concurrent immutable size reads disagreed.");
        using var nested=new A{packed,7L};
        using var dictionary=new D{["ground"]=nested};
        long nestedExpected=128+64+(64+2*"ground".Length)+(64+32*2+expected+64);
        for(int i=0;i<8;i++)require(TerrainPayloadMemory.Estimate(dictionary)==nestedExpected,
            "Nested cache accounting changed ownership or byte totals.");
        require(nested[0].AsVector3Array().AsSpan().SequenceEqual(faces)&&nested[1].AsInt64()==7,
            "Nested size inspection released a retained payload.");
        return new D{["packed_faces"]=faces.Length,["size_reads"]=64,["managed_allocated_bytes"]=allocated,
            ["expected_payload_bytes"]=expected,["previous_copy_bytes_per64_reads"]=faces.LongLength*12*64};
    }
}

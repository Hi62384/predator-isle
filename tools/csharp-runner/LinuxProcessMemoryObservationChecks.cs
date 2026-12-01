using System.Text;
using System.Text.Json;

// Pure deterministic parser/bound controls: no native child, procfs access,
// forced collection or game acceptance change.
internal static class LinuxProcessMemoryObservationChecks
{
    internal static int Run(string[] args)
    {
        if(args.Length!=0)throw new ArgumentException("process-memory-observation-checks takes no arguments.");
        int checks=0;
        const string valid="Name:\tGodot\nVmData:\t123 kB\nVmRSS: 45 kB\nVmSize:\t999 kB\nRssAnon: 30 kB\nRssFile: 10 kB\nRssShmem: 5 kB\nThreads:\t12\n";
        var first=Read(valid);
        Require(first.Valid&&first.Issue is null&&first.Values==new LinuxProcessMemoryObservation.Fields(125952,46080,1022976,30720,10240,5120),"Exact six-field byte conversion");
        Require(first.BytesRead==Encoding.UTF8.GetByteCount(valid),"Exact bytes read");
        Require(Read(string.Join('\n',valid.Split('\n').Reverse())).Values==first.Values,"Field order does not matter");
        Require(Read(valid.Replace("\n","\r\n",StringComparison.Ordinal)).Values==first.Values,"CRLF is accepted");
        Require(Read(valid+"Unrelated: not a number MB\n").Values==first.Values,"Unknown fields are not parsed or retained");
        Require(Read(valid.Replace("123","0",StringComparison.Ordinal)).Values?.VmData==0,"Zero value");
        Invalid(valid.Replace("VmData:\t123 kB\n","",StringComparison.Ordinal),"missing-VmData");
        Invalid(valid+"VmData:\t123 kB\n","duplicate-VmData");
        Invalid(valid+"VmData:\t124 kB\n","duplicate-VmData");
        Invalid(valid.Replace("VmData:","vmdata:",StringComparison.Ordinal),"missing-VmData");
        foreach(string replacement in new[]{"123 MB","123 KB","123 kb","123","123 kB trailing","123 \u00a0kB"})
            Invalid(valid.Replace("123 kB",replacement,StringComparison.Ordinal),"invalid-units-or-shape-VmData");
        foreach(string replacement in new[]{"-1","+1","1.5","1e2","9223372036854775808"})
            Invalid(valid.Replace("123 kB",replacement+" kB",StringComparison.Ordinal),"invalid-integer-VmData");
        long greatest=long.MaxValue/1024;
        Require(Read(valid.Replace("123 kB",greatest+" kB",StringComparison.Ordinal)).Values?.VmData==greatest*1024,"Largest non-overflowing byte value");
        Invalid(valid.Replace("123 kB",(greatest+1)+" kB",StringComparison.Ordinal),"byte-overflow-VmData");
        Invalid("","missing-VmData");
        using(var bad=new MemoryStream(new byte[]{0xff,0xfe}))
        {
            var result=LinuxProcessMemoryObservation.ReadBounded(bad);
            Require(!result.Valid&&result.Issue=="invalid-utf8"&&result.Values is null,"Invalid UTF8 cannot yield observations");
        }
        string padded=valid+new string('x',LinuxProcessMemoryObservation.MaximumStatusBytes-1-Encoding.UTF8.GetByteCount(valid));
        Require(Read(padded).Valid,"Complete input one byte below the read bound");
        using(var bounded=new MemoryStream(Encoding.UTF8.GetBytes(padded+"xx")))
        {
            var result=LinuxProcessMemoryObservation.ReadBounded(bounded);
            Require(!result.Valid&&result.Issue=="status-byte-bound-reached"&&result.Values is null,"Truncation cannot yield six apparently valid prefix fields");
            Require(result.BytesRead==LinuxProcessMemoryObservation.MaximumStatusBytes&&bounded.Position==LinuxProcessMemoryObservation.MaximumStatusBytes,"Read never exceeds64KiB");
        }
        using(var exact=new MemoryStream(Encoding.UTF8.GetBytes(padded+"x")))
            Require(LinuxProcessMemoryObservation.ReadBounded(exact).Issue=="status-byte-bound-reached","Exact-bound input is explicitly incomplete without a lookahead read");
        using(var chunked=new ChunkedStream(Encoding.UTF8.GetBytes(valid),3))
        {
            var result=LinuxProcessMemoryObservation.ReadBounded(chunked);
            Require(result.Valid&&result.Values==first.Values&&chunked.ReadCalls>2,"Short stream reads are combined correctly");
            Require(chunked.BytesRead==Encoding.UTF8.GetByteCount(valid),"Short reads preserve byte count");
        }
        using(var failing=new ChunkedStream(Encoding.UTF8.GetBytes(valid),3,fail:true))
        {
            bool failed=false;
            try{LinuxProcessMemoryObservation.ReadBounded(failing);}catch(IOException){failed=true;}
            Require(failed,"I/O failure reaches the capture wrapper rather than producing partial valid values");
        }
        Console.WriteLine("Process memory observation parser checks passed:"+checks);
        Console.WriteLine(JsonSerializer.Serialize(new{passed=true,checks,scope="Pure stream/parser controls only; no procfs read, native process, Godot run or memory-limit change."}));
        return 0;

        LinuxProcessMemoryObservation.Parsed Read(string text)
        {using var input=new MemoryStream(Encoding.UTF8.GetBytes(text));return LinuxProcessMemoryObservation.ReadBounded(input);}
        void Require(bool condition,string message)
        {checks++;if(!condition)throw new InvalidOperationException("Process memory observation check failed: "+message);}
        void Invalid(string text,string issue)
        {var result=Read(text);Require(!result.Valid&&result.Values is null&&result.Issue==issue,issue);}
    }

    private sealed class ChunkedStream(byte[] bytes,int chunk,bool fail=false):Stream
    {
        private readonly MemoryStream source=new(bytes);
        internal int ReadCalls{get;private set;}
        internal long BytesRead{get;private set;}
        public override bool CanRead=>true;
        public override bool CanSeek=>false;
        public override bool CanWrite=>false;
        public override long Length=>throw new NotSupportedException();
        public override long Position{get=>throw new NotSupportedException();set=>throw new NotSupportedException();}
        public override int Read(byte[] buffer,int offset,int count)
        {
            ReadCalls++;if(fail)throw new IOException("Synthetic bounded-read failure.");
            int read=source.Read(buffer,offset,Math.Min(count,chunk));BytesRead+=read;return read;
        }
        public override void Flush()=>throw new NotSupportedException();
        public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException();
        public override void SetLength(long value)=>throw new NotSupportedException();
        public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
        protected override void Dispose(bool disposing){if(disposing)source.Dispose();base.Dispose(disposing);}
    }
}

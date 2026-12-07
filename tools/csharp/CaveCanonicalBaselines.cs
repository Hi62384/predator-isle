using Godot;
using System;
using System.Linq;
using System.Runtime.InteropServices;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Complete traversal revision 4 payloads independently captured on each supported platform.</summary>
internal static class CaveCanonicalBaselines
{
    internal const string LayoutCommit="53bcacc32126c08368520b8ac54d4a06cc8be647";
    private const string VerifiedEngine="4.6.1-stable/official@14d19694e0c88a3f9e82d899a0400f27a24c176e";
    private const string VerifiedRuntime="8.0.34";
    private const string ProbeSha256="99FBC8CD667012FDB4C7789534A8FB935072536D64F368E8C7949DC44F1D6A5C";

    internal readonly record struct Platform(string OperatingSystem,string Architecture,string Engine,string Runtime)
    {
        public override string ToString()=>$"{OperatingSystem}|{Architecture}|Godot {Engine}|.NET {Runtime}";
    }

    internal readonly struct Payload
    {
        internal Vector2I Region { get; }
        internal int Bytes { get; }
        internal string Sha256 { get; }
        internal Payload(Vector2I region,int bytes,string sha256)
        {
            if(bytes<=0)throw new ArgumentOutOfRangeException(nameof(bytes));
            if(string.IsNullOrEmpty(sha256)||sha256.Length!=64||!sha256.All(Uri.IsHexDigit))
                throw new ArgumentException("Canonical baseline must contain one complete SHA-256",nameof(sha256));
            Region=region;Bytes=bytes;Sha256=sha256.ToUpperInvariant();
        }
        internal bool MatchesHash(string actual,int bytes)=>bytes==Bytes&&string.Equals(actual,Sha256,StringComparison.Ordinal);
    }

    internal sealed class Cohort
    {
        internal Platform Identity { get; }
        internal Payload Synthetic { get; }=new(new(-1,1),76240,
            "AA19E273A0CBC1E1879E0BF9FB266D710A83E6BCBDE01912A98199DD39116422");
        private readonly Payload[] production;
        internal ReadOnlySpan<Payload> Production=>production;
        private readonly string source,assemblySha256,moduleVersionId,reportSha256;

        internal Cohort(Platform identity,Payload[] production,string source,string assemblySha256,string moduleVersionId,string reportSha256)
        {
            Identity=identity;this.source=source;this.assemblySha256=assemblySha256;
            this.moduleVersionId=moduleVersionId;this.reportSha256=reportSha256;
            if(production.Length!=3||production.Select(value=>value.Region).Distinct().Count()!=3)
                throw new ArgumentException("Canonical production cohort must retain all three distinct fixed regions",nameof(production));
            this.production=(Payload[])production.Clone();
        }

        internal D Evidence()=>new(){["platform_key"]=Identity.ToString(),
            ["os"]=Identity.OperatingSystem,["architecture"]=Identity.Architecture,
            ["engine"]=Identity.Engine,["runtime"]=Identity.Runtime,["layout_commit"]=LayoutCommit,
            ["algorithm_revision"]=4,["capture_workflow_run"]=47718197623L,
            ["capture_assembly_sha256"]=assemblySha256,
            ["capture_module_version_id"]=moduleVersionId,["capture_report_sha256"]=reportSha256,
            ["verification_report"]=source,
            ["probe_sha256"]=ProbeSha256,["synthetic_sha256"]=Synthetic.Sha256,["synthetic_payload_bytes"]=Synthetic.Bytes};
    }

    private static Platform VerifiedPlatform(string operatingSystem)=>new(operatingSystem,"X64",VerifiedEngine,VerifiedRuntime);

    // Independent Linux and Windows jobs verify synchronous/sliced/restarted
    // and reversed-order payload identity. Both (0,0) and (-1,0) differ across
    // platforms; each exact cohort is bound to its measured runtime identity.
    // Final mesh, collision, rendered and timing acceptance remain separate.
    private static readonly Cohort Linux=new(VerifiedPlatform("Linux"),new[]{
        new Payload(new(0,0),124228,"C024337C07AAD086CF8911450163925231BEE90933164E52F25CF8932F11D0DE"),
        new Payload(new(-1,0),156576,"00FCC23C37404F239FC048DC168698522AA6DEBF933B0FAA67813D4678D3B721"),
        new Payload(new(-1,1),108288,"F9CB7A03B35F93ADAD3A279017CE20172A60E18FDA2275524FD5675E464E5589")},
        "docs/caves/evidence/overhaul/layout-capture-linux.json",
        "74428073de9f5707e293d9ae180ac6d3c896bd0376141b0c9d2525c99c337b43",
        "f87b4df6-8f6f-4bab-83bf-ed8be88d9f6b",
        "71a608478c696fc1e12ef780e6b2415a79ddb5c254e6af3426f679de7d53f67d");
    private static readonly Cohort Windows=new(VerifiedPlatform("Windows"),new[]{
        new Payload(new(0,0),124232,"5C199A48D9F15DDA84B9546BEF03438E30E41EA56C4F8AD336A9A8DE7ECF75C8"),
        new Payload(new(-1,0),156576,"E7BB80CEB11628518B7D9AACBFDFDD12DD748655F00D902102F7D89229886237"),
        new Payload(new(-1,1),108288,"F9CB7A03B35F93ADAD3A279017CE20172A60E18FDA2275524FD5675E464E5589")},
        "docs/caves/evidence/overhaul/layout-capture-windows.json",
        "2a79e62b5d351e283ccafb024b6735372c943e098af34fa27c5f43c3391cdf15",
        "ef87af42-9c95-41af-bbd4-fcf1653d3aef",
        "0ded61e84dae2df3f3b40d4e90087f8032b3c854190b2c0a29a2853b29c2e4aa");

    internal static Platform CurrentPlatform()
    {
        using var version=Engine.GetVersionInfo();
        string engine=$"{version["major"].AsInt32()}.{version["minor"].AsInt32()}.{version["patch"].AsInt32()}-"+
            $"{version["status"].AsString()}/{version["build"].AsString()}@{version["hash"].AsString()}";
        return new(OS.GetName(),RuntimeInformation.ProcessArchitecture.ToString(),engine,System.Environment.Version.ToString());
    }

    internal static Cohort Select(Platform platform)
    {
        if(platform==Linux.Identity)return Linux;
        if(platform==Windows.Identity)return Windows;
        throw new InvalidOperationException("Unsupported canonical cave baseline platform: "+platform+
            ". Independently capture layout "+LayoutCommit+" on this platform before adding an expected cohort.");
    }

    internal static D CheckSelector(Action<bool,string> require)
    {
        var linux=Select(VerifiedPlatform("Linux"));var windows=Select(VerifiedPlatform("Windows"));
        require(linux.Identity!=windows.Identity&&linux.Production.Length==3&&windows.Production.Length==3,
            "Canonical platform selection lost a measured platform or production region");
        var unsupported=new[]{
            linux.Identity with{OperatingSystem="FreeBSD"},linux.Identity with{Architecture="Arm64"},
            linux.Identity with{Engine=VerifiedEngine.Replace("4.6.1","4.6.2",StringComparison.Ordinal)},
            linux.Identity with{Engine=VerifiedEngine+"-modified"},linux.Identity with{Runtime="8.0.35"}};
        foreach(var identity in unsupported)
        {
            bool rejected=false;
            try{Select(identity);}catch(InvalidOperationException error)
            {rejected=error.Message.Contains(identity.ToString(),StringComparison.Ordinal);}
            require(rejected,"An unsupported canonical platform was accepted or omitted from its failure: "+identity);
        }
        var a=linux.Production[0];var b=windows.Production[0];
        require(a.MatchesHash(a.Sha256,a.Bytes)&&b.MatchesHash(b.Sha256,b.Bytes),"Measured canonical hashes failed their exact platform checks");
        require(!a.MatchesHash(b.Sha256,b.Bytes)&&!b.MatchesHash(a.Sha256,a.Bytes),
            "A canonical check accepted the other platform's (0,0) hash");
        require(!linux.Production[1].MatchesHash(windows.Production[1].Sha256,windows.Production[1].Bytes)&&
            !windows.Production[1].MatchesHash(linux.Production[1].Sha256,linux.Production[1].Bytes),
            "A canonical check accepted the other platform's (-1,0) hash");
        require(!a.MatchesHash(a.Sha256,a.Bytes+1),"Canonical payload byte length was not checked");
        string[] malformed={"",new string('0',63),new string('G',64)};
        foreach(string hash in malformed)
        {
            bool rejected=false;
            try{_ = new Payload(Vector2I.Zero,1,hash);}catch(ArgumentException){rejected=true;}
            require(rejected,"A malformed canonical SHA-256 was accepted");
        }
        return new D{["supported_platform_keys"]=new A{linux.Identity.ToString(),windows.Identity.ToString()},
            ["unsupported_keys_rejected"]=unsupported.Length,["malformed_hashes_rejected"]=malformed.Length,
            ["cross_platform_origin_hashes_rejected"]=true,["platform_specific_regions_checked"]=2,
            ["payload_length_mismatch_rejected"]=true};
    }
}

using Godot;
using System;
using System.Linq;
using System.Runtime.InteropServices;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Complete original-e6 payloads, independently executed on each supported platform.</summary>
internal static class CaveCanonicalBaselines
{
    internal const string OriginalCommit="e6cee6926a680ca4d77893204673d366150698a2";
    private const string VerifiedEngine="4.6.1-stable/official@14d19694e0c88a3f9e82d899a0400f27a24c176e";
    private const string VerifiedRuntime="8.0.34";
    private const string ProbeSha256="A92F70FD29E8563D4A3B8C740784B9F0EB448A5901385654EA3A264266C825AC";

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
        internal Payload Synthetic { get; }=new(new(-1,1),133812,
            "0F3465BEF1379B894B9452AFC0865B8138E5E632F0316363C3ED149991CD487F");
        private readonly Payload[] production;
        internal ReadOnlySpan<Payload> Production=>production;
        private readonly string source,assemblySha256,moduleVersionId,reportSha256;

        internal Cohort(Platform identity,string originSha256,string source,string assemblySha256,string moduleVersionId,string reportSha256)
        {
            Identity=identity;this.source=source;this.assemblySha256=assemblySha256;
            this.moduleVersionId=moduleVersionId;this.reportSha256=reportSha256;
            production=new[]{
                new Payload(new(0,0),172428,originSha256),
                new Payload(new(-1,0),266640,"10F799A658B71E53BC01661D5F6EC64F7EDBBFF8F2DDBC55D5F4A575A467AAF2"),
                new Payload(new(-1,1),154112,"6CC769CF367103ABC3AEFC7C5FD9688E8FCBFE9B82019CB5545B99DCB4E95424")};
        }

        internal D Evidence()=>new(){["platform_key"]=Identity.ToString(),
            ["os"]=Identity.OperatingSystem,["architecture"]=Identity.Architecture,
            ["engine"]=Identity.Engine,["runtime"]=Identity.Runtime,["original_commit"]=OriginalCommit,
            ["original_source"]=source,["original_assembly_sha256"]=assemblySha256,
            ["original_module_version_id"]=moduleVersionId,["original_report_sha256"]=reportSha256,
            ["verification_report"]="docs/terrain-repair/canonical-layout-platform-verification.json",
            ["probe_sha256"]=ProbeSha256,["synthetic_sha256"]=Synthetic.Sha256,["synthetic_payload_bytes"]=Synthetic.Bytes};
    }

    private static Platform VerifiedPlatform(string operatingSystem)=>new(operatingSystem,"X64",VerifiedEngine,VerifiedRuntime);

    // Both original-e6 processes passed strictly, and each candidate matched its
    // own platform's original complete bytes. Only production (0,0) differs
    // across platforms. These are not interchangeable acceptable hash values.
    private static readonly Cohort Linux=new(VerifiedPlatform("Linux"),
        "C330EC885BB63446D2B125B4BE4011814FD4853DA2CBD920D9446AC9FB877931",
        "local canonical-layout-v2/runtime/original-e6/payload/report.json",
        "096aeba35225ec014510c28561b791ad9d9dfe95c1b5357f4e08a5e79cedf05f",
        "09b71f14-b463-4fad-a49d-5e6ceccbac71",
        "fbfbcccb8b3ec978e132f992b0ea8429667d1a4c6e52755db731a566fdb66602");
    private static readonly Cohort Windows=new(VerifiedPlatform("Windows"),
        "DCB33C9744005C537A0816F1B50A04C841AEE4E5838BCE583D9B525E1FDC4A03",
        "GitHub artifact 15478797228 original-e6/payload/report.json",
        "85794459590a5ccf18927e76c3aeccc40abd2b9f73ff3a48b1b479bb4d0b622e",
        "f5205442-35e6-43b1-8d62-6bfcb6ba0116",
        "20977c38105b31831a410f05fcc2d3e81654a728b8fb69a3863b436ad684043c");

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
            ". Independently execute original "+OriginalCommit+" on this platform before adding an expected cohort.");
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
            ["cross_platform_origin_hashes_rejected"]=true,["payload_length_mismatch_rejected"]=true};
    }
}

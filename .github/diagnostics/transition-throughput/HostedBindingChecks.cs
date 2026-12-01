using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using static Program;

// Additive binding-contract controls. The recovered93-control suite remains
// byte-identical and executes separately; no game or metadata child runs here.
internal static class HostedBindingChecks
{
    internal static int Run(string output)
    {
        output = Path.GetFullPath(output);
        if (Directory.Exists(output) || File.Exists(output)) { Console.Error.WriteLine("Binding-check output must be fresh."); return 1; }
        Directory.CreateDirectory(output);
        int checks = 0; var cases = new JsonArray();
        try
        {
            Case("original-e6-main300", () => HostedBinding.ValidateOwners(new(), "main", Row(300)), true);
            Case("original-e6-main312-rejected", () => HostedBinding.ValidateOwners(new(), "main", Row(312)), false);
            Case("original-candidate312", () => HostedBinding.ValidateOwners(new(), "candidate", Row(312)), true);
            Case("explicit-d222-main300", () => HostedBinding.ValidateOwners(Plan(), "main", Row(300)), true);
            Case("explicit-d222-main312", () => HostedBinding.ValidateOwners(Plan(), "main", Row(312)), true);
            Case("explicit-af0-candidate312", () => HostedBinding.ValidateOwners(Plan(), "candidate", Row(312)), true);
            Case("counts-not-normalized-or-forced-equal", () => {
                JsonObject plan = Plan(), baseline = Row(300), candidate = Row(312);
                HostedBinding.ValidateOwners(plan, "main", baseline); HostedBinding.ValidateOwners(plan, "candidate", candidate);
                Require(Number(baseline, "initial_requested_tiles") == 300 && Number(candidate, "initial_requested_tiles") == 312, "Owner observations were normalized.");
            }, true);
            Case("repaired-baseline-undercoverage", () => HostedBinding.ValidateOwners(Plan(), "main", Row(299)), false);
            Case("repaired-candidate-undercoverage", () => HostedBinding.ValidateOwners(Plan(), "candidate", Row(299)), false);
            Case("incomplete-active-plan", () => { var row = Row(312); row["initial_active_tiles"] = 311; HostedBinding.ValidateOwners(Plan(), "main", row); }, false);
            Case("extra-active-owners", () => { var row = Row(312); row["initial_active_tiles"] = 313; HostedBinding.ValidateOwners(Plan(), "candidate", row); }, false);
            Case("changed-view-width", () => { var row = Row(312); row["render_width_metres"] = 59999; HostedBinding.ValidateOwners(Plan(), "main", row); }, false);
            Case("wrong-baseline-ref", () => { var plan = Plan(); Obj(Obj(plan, "revisions"), "main")["source_revision"] = "e6cee6926a680ca4d77893204673d366150698a2"; _ = HostedBinding.IsHosted(plan); }, false);
            Case("wrong-candidate-ref", () => { var plan = Plan(); Obj(Obj(plan, "revisions"), "candidate")["source_revision"] = HostedBinding.Baseline; _ = HostedBinding.IsHosted(plan); }, false);
            Case("wrong-candidate-tree", () => { var plan = Plan(); Obj(Obj(plan, "revisions"), "candidate")["source_tree"] = HostedBinding.BaselineTree; _ = HostedBinding.IsHosted(plan); }, false);
            Case("changed-fixed-fixture", () => { var plan = Plan(); Obj(plan, "shared_inputs_sha256")[ThroughputCapture.FixturePath] = new string('a',64); _ = HostedBinding.IsHosted(plan); }, false);
            Case("changed-fixed-quality", () => { var plan = Plan(); Obj(plan, "shared_inputs_sha256")["config/world/terrain_rings.tres"] = new string('a',64); _ = HostedBinding.IsHosted(plan); }, false);
            Case("missing-fixed-world", () => { var plan = Plan(); Obj(plan, "shared_inputs_sha256").Remove("scenes/main.tscn"); _ = HostedBinding.IsHosted(plan); }, false);
            Case("unknown-owner-contract", () => { var plan = Plan(); plan["comparison_contract"] = "arbitrary-new-baseline"; _ = HostedBinding.IsHosted(plan); }, false);
            Case("refs-alone-do-not-bypass-e6-rule", () => { var plan = Plan(); plan.Remove("comparison_contract"); HostedBinding.ValidateOwners(plan, "main", Row(312)); }, false);
            var baselineTree = new Dictionary<string,string>(StringComparer.Ordinal);
            var candidateTree = new Dictionary<string,string>(StringComparer.Ordinal);
            foreach (var delta in HostedBinding.Delta)
            {
                if (delta.Value.Before is {} before) baselineTree.Add(delta.Key,before);
                if (delta.Value.After is {} after) candidateTree.Add(delta.Key,after);
            }
            baselineTree.Add("shaders/preserved.gdshader","same"); candidateTree.Add("shaders/preserved.gdshader","same");
            Case("exact-reviewed-eight-path-delta", () => HostedBinding.ValidateDelta(baselineTree,candidateTree), true);
            Case("unrelated-shader-change", () => { var changed = new Dictionary<string,string>(candidateTree,StringComparer.Ordinal); changed["shaders/preserved.gdshader"]="other"; HostedBinding.ValidateDelta(baselineTree,changed); }, false);
            Case("missing-reviewed-runtime-change", () => { var changed = new Dictionary<string,string>(candidateTree,StringComparer.Ordinal); changed["scripts/csharp/terrain/TerrainRingTransitions.cs"]=baselineTree["scripts/csharp/terrain/TerrainRingTransitions.cs"]; HostedBinding.ValidateDelta(baselineTree,changed); }, false);
            Case("wrong-transition-blob", () => { var changed = new Dictionary<string,string>(candidateTree,StringComparer.Ordinal); changed["scripts/csharp/terrain/TerrainRingTransitions.cs"]="other"; HostedBinding.ValidateDelta(baselineTree,changed); }, false);
            string path = Path.Combine(output,"utf8-blob.txt");
            File.WriteAllText(path,"hello\n",new UTF8Encoding(false));
            Case("git-blob-ascii-known-vector", () => Require(HostedBinding.GitBlob(path)=="ce013625030ba8dba906f756967f9e9ca394464a","Git blob header/hash differs."), true);
            File.WriteAllText(path,"μ\n",new UTF8Encoding(false));
            Case("git-blob-utf8-byte-length-vector", () => Require(HostedBinding.GitBlob(path)=="af5e5a132feda6e94ba469b1ba589af2639b9617","UTF8 byte length/hash differs."), true);
            Case("original-scope-preserved", () => Require(HostedBinding.Scope(new())==HostedBinding.OriginalScope,"Original scope text changed."), true);
            Case("hosted-scope-identifies-repaired-baseline", () => Require(HostedBinding.Scope(Plan()).Contains("d222",StringComparison.Ordinal),"Hosted baseline mislabeled."), true);
            ThroughputCapture.SaveNew(Path.Combine(output,"selfchecks.json"),new {passed=true,checks,cases,scope="Pure additive binding/ownership-contract evidence only; no metadata child, game, measurement or synthetic native capture."});
            Console.WriteLine($"Hosted cohort binding checks: PASS {checks}"); return 0;
        }
        catch (Exception error)
        { ThroughputCapture.SaveNew(Path.Combine(output,"selfchecks.json"),new {passed=false,checks,cases,error=error.ToString()}); Console.Error.WriteLine(error); return 1; }

        void Case(string name,Action body,bool shouldPass)
        {
            bool passed=true;string? failure=null;
            try { body(); } catch (InvalidDataException error) { passed=false;failure=error.Message; }
            Require(passed==shouldPass,name+": unexpected contract outcome.");
            checks++;cases.Add(new JsonObject {["name"]=name,["expected_acceptance"]=shouldPass,["actual_acceptance"]=passed,["rejection"]=failure});
        }
    }

    private static JsonObject Row(int owners)=>new(){["render_width_metres"]=60000,["initial_requested_tiles"]=owners,["initial_active_tiles"]=owners,["requested_tiles"]=owners};
    private static JsonObject Plan()=>new(){
        ["comparison_contract"]=HostedBinding.Contract,
        ["revisions"]=new JsonObject{
            ["main"]=new JsonObject{["source_revision"]=HostedBinding.Baseline,["source_tree"]=HostedBinding.BaselineTree},
            ["candidate"]=new JsonObject{["source_revision"]=HostedBinding.Candidate,["source_tree"]=HostedBinding.CandidateTree}},
        ["shared_inputs_sha256"]=JsonSerializer.SerializeToNode(HostedBinding.RequiredShared)
    };
}

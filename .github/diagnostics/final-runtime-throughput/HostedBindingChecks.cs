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
            Case("explicit-dcc1-main300", () => HostedBinding.ValidateOwners(Plan(), "main", Row(300)), true);
            Case("explicit-dcc1-main312", () => HostedBinding.ValidateOwners(Plan(), "main", Row(312)), true);
            Case("explicit-61cd-candidate312", () => HostedBinding.ValidateOwners(Plan(), "candidate", Row(312)), true);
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
            foreach (var owner in HostedBinding.ProtectedOwnership)
            { baselineTree.Add(owner.Key,owner.Value); candidateTree.Add(owner.Key,owner.Value); }
            baselineTree.Add("shaders/preserved.gdshader","same"); candidateTree.Add("shaders/preserved.gdshader","same");
            Case("exact-reviewed-twenty-one-path-delta", () => HostedBinding.ValidateDelta(baselineTree,candidateTree), true);
            Case("unrelated-shader-change", () => { var changed = new Dictionary<string,string>(candidateTree,StringComparer.Ordinal); changed["shaders/preserved.gdshader"]="other"; HostedBinding.ValidateDelta(baselineTree,changed); }, false);
            Case("missing-reviewed-runtime-change", () => { var changed = new Dictionary<string,string>(candidateTree,StringComparer.Ordinal); changed[HostedBinding.RuntimePaths[0]]=baselineTree[HostedBinding.RuntimePaths[0]]; HostedBinding.ValidateDelta(baselineTree,changed); }, false);
            Case("wrong-island-blob", () => { var changed = new Dictionary<string,string>(candidateTree,StringComparer.Ordinal); changed[HostedBinding.RuntimePaths[0]]="other"; HostedBinding.ValidateDelta(baselineTree,changed); }, false);
            // Additive exact-overlay controls; the original28 case meanings
            // above/below and the separate recovered93 controls are preserved.
            var fixtures = new Dictionary<string,string>(HostedBinding.SharedFixtures,StringComparer.Ordinal);
            string fixturePath = "tools/csharp/TerrainIslandInvariantChecks.cs";
            string[] baselineChanged = HostedBinding.SharedFixtures.Keys.Where(path=>HostedBinding.Delta[path].Before!=null).ToArray();
            Case("shared-fixture-pins-accepted", () => HostedBinding.ValidateFixtureHashes(fixtures), true);
            Case("missing-shared-fixture-rejected", () => {
                var changed=new Dictionary<string,string>(fixtures,StringComparer.Ordinal);changed.Remove(fixturePath);HostedBinding.ValidateFixtureHashes(changed);
            }, false);
            Case("wrong-shared-fixture-rejected", () => {
                var changed=new Dictionary<string,string>(fixtures,StringComparer.Ordinal);changed[fixturePath]="other";HostedBinding.ValidateFixtureHashes(changed);
            }, false);
            Case("extra-shared-fixture-rejected", () => {
                var changed=new Dictionary<string,string>(fixtures,StringComparer.Ordinal);changed["tools/csharp/Unreviewed.cs"]="other";HostedBinding.ValidateFixtureHashes(changed);
            }, false);
            Case("changed-plan-fixture-pin-rejected", () => {
                var plan=Plan();Obj(plan,"shared_fixture_git_blobs")[fixturePath]="other";_ = HostedBinding.IsHosted(plan);
            }, false);
            Case("missing-plan-fixture-pin-rejected", () => {
                var plan=Plan();Obj(plan,"shared_fixture_git_blobs").Remove(fixturePath);_ = HostedBinding.IsHosted(plan);
            }, false);
            Case("exact-baseline-working-overlay", () => HostedBinding.ValidateTrackedBoundary(true,baselineChanged,System.Array.Empty<string>()), true);
            Case("clean-candidate-working-tree", () => HostedBinding.ValidateTrackedBoundary(false,System.Array.Empty<string>(),System.Array.Empty<string>()), true);
            Case("missing-baseline-working-overlay-rejected", () => HostedBinding.ValidateTrackedBoundary(true,baselineChanged.Skip(1),System.Array.Empty<string>()), false);
            Case("unrelated-tracked-asset-rejected", () => HostedBinding.ValidateTrackedBoundary(true,baselineChanged.Append("images/unreviewed.png"),System.Array.Empty<string>()), false);
            Case("candidate-tracked-overlay-rejected", () => HostedBinding.ValidateTrackedBoundary(false,new[]{"tools/csharp/MigrationChecks.cs"},System.Array.Empty<string>()), false);
            Case("staged-baseline-overlay-rejected", () => HostedBinding.ValidateTrackedBoundary(true,baselineChanged,new[]{"tools/csharp/MigrationChecks.cs"}), false);
            Case("staged-candidate-edit-rejected", () => HostedBinding.ValidateTrackedBoundary(false,System.Array.Empty<string>(),new[]{HostedBinding.RuntimePaths[0]}), false);
            Case("duplicate-working-path-rejected", () => HostedBinding.ValidateTrackedBoundary(true,baselineChanged.Concat(baselineChanged),System.Array.Empty<string>()), false);
            var effectiveBaseline=HostedBinding.EffectiveFiles(baselineTree);
            var effectiveCandidate=HostedBinding.EffectiveFiles(candidateTree);
            Case("four-effective-runtime-differences-and-no-input-mutation", () => {
                HostedBinding.ValidateEffectiveDifference(effectiveBaseline,effectiveCandidate);
                Require(!baselineTree.ContainsKey(fixturePath)&&candidateTree[fixturePath]==fixtures[fixturePath],"Effective map mutated the original Git inventory.");
                Require(baselineTree["tools/csharp/MigrationChecks.cs"]==HostedBinding.Delta["tools/csharp/MigrationChecks.cs"].Before,"Original baseline provenance was overwritten.");
            }, true);
            Case("extra-effective-runtime-difference-rejected", () => {
                var changed=new Dictionary<string,string>(effectiveCandidate,StringComparer.Ordinal);changed["shaders/preserved.gdshader"]="other";
                HostedBinding.ValidateEffectiveDifference(effectiveBaseline,changed);
            }, false);
            Case("missing-effective-island-change-rejected", () => {
                var changed=new Dictionary<string,string>(effectiveCandidate,StringComparer.Ordinal);changed[HostedBinding.RuntimePaths[0]]=effectiveBaseline[HostedBinding.RuntimePaths[0]];
                HostedBinding.ValidateEffectiveDifference(effectiveBaseline,changed);
            }, false);
            Case("effective-fixture-mismatch-rejected", () => {
                var changed=new Dictionary<string,string>(effectiveCandidate,StringComparer.Ordinal);changed[fixturePath]="other";
                HostedBinding.ValidateEffectiveDifference(effectiveBaseline,changed);
            }, false);
            Case("wrong-effective-island-blob-rejected", () => {
                var changed=new Dictionary<string,string>(effectiveCandidate,StringComparer.Ordinal);changed[HostedBinding.RuntimePaths[0]]="other";
                HostedBinding.ValidateEffectiveDifference(effectiveBaseline,changed);
            }, false);
            // Additional combined-contract controls. Every new identity path is
            // exercised independently; numerical and native acceptance stay in
            // the unchanged original validator/capture controls.
            Case("wrong-baseline-tree", () => {
                var plan=Plan();Obj(Obj(plan,"revisions"),"main")["source_tree"]=HostedBinding.CandidateTree;
                _=HostedBinding.IsHosted(plan);
            }, false, "Hosted comparison source trees changed.");
            Case("extra-plan-fixture-pin-rejected", () => {
                var plan=Plan();Obj(plan,"shared_fixture_git_blobs")["tools/csharp/Unreviewed.cs"]="other";
                _=HostedBinding.IsHosted(plan);
            }, false, "Shared fixture overlay count changed.");
            Case("baseline-working-overlay-is-exactly-three-existing-files", () => {
                Require(baselineChanged.ToHashSet(StringComparer.Ordinal).SetEquals(new[]{
                    "tools/csharp-runner/Program.cs","tools/csharp/MigrationChecks.cs","tools/csharp/TerrainMaterialShapeChecks.cs"}),
                    "Baseline tracked overlay scope changed.");
            }, true);
            Case("overlay-never-replaces-production-or-ownership", () => {
                Require(HostedBinding.SharedFixtures.Count==12&&HostedBinding.RuntimePaths.Length==4,
                    "Reviewed source grouping changed.");
                foreach(string source in HostedBinding.RuntimePaths.Concat(HostedBinding.ProtectedOwnership.Keys))
                    Require(!HostedBinding.SharedFixtures.ContainsKey(source)&&
                        baselineTree[source]==effectiveBaseline[source]&&candidateTree[source]==effectiveCandidate[source],
                        "A shared test overlay changed production provenance.");
            }, true);
            Case("fifth-production-difference-rejected", () => {
                var changed=new Dictionary<string,string>(effectiveCandidate,StringComparer.Ordinal);
                changed["scripts/csharp/terrain/Unreviewed.cs"]="other";
                HostedBinding.ValidateEffectiveDifference(effectiveBaseline,changed);
            }, false, "Effective runtime inputs differ beyond the exact four production paths.");
            Case("missing-administrative-delta-rejected", () => {
                var changed=new Dictionary<string,string>(candidateTree,StringComparer.Ordinal);
                changed.Remove("docs/terrain-repair/recovery/primary-integration/source-manifest.json");
                HostedBinding.ValidateDelta(baselineTree,changed);
            }, false, "Tracked delta is not the reviewed twenty-one-path combined checkpoint.");
            foreach(string source in HostedBinding.RuntimePaths)
            {
                string name=Path.GetFileName(source);
                Case("combined-missing-runtime-"+name, () => {
                    var changed=new Dictionary<string,string>(effectiveCandidate,StringComparer.Ordinal);
                    changed[source]=effectiveBaseline[source];
                    HostedBinding.ValidateEffectiveDifference(effectiveBaseline,changed);
                }, false, "Effective runtime inputs differ beyond the exact four production paths.");
                Case("combined-wrong-before-"+name, () => {
                    var changed=new Dictionary<string,string>(effectiveBaseline,StringComparer.Ordinal);
                    changed[source]="other";
                    HostedBinding.ValidateEffectiveDifference(changed,effectiveCandidate);
                }, false, "Effective production source differs from its reviewed before/after blobs: "+source);
                Case("combined-wrong-after-"+name, () => {
                    var changed=new Dictionary<string,string>(effectiveCandidate,StringComparer.Ordinal);
                    changed[source]="other";
                    HostedBinding.ValidateEffectiveDifference(effectiveBaseline,changed);
                }, false, "Effective production source differs from its reviewed before/after blobs: "+source);
            }
            foreach(var owner in HostedBinding.ProtectedOwnership)
            {
                string name=Path.GetFileName(owner.Key);
                Case("missing-common-owner-"+name, () => {
                    var changed=new Dictionary<string,string>(effectiveBaseline,StringComparer.Ordinal);
                    changed.Remove(owner.Key);
                    HostedBinding.ValidateEffectiveDifference(changed,effectiveCandidate);
                }, false, "Verified common ownership changed: "+owner.Key);
                Case("matching-wrong-common-owner-"+name, () => {
                    var left=new Dictionary<string,string>(effectiveBaseline,StringComparer.Ordinal);
                    var right=new Dictionary<string,string>(effectiveCandidate,StringComparer.Ordinal);
                    left[owner.Key]="old-owner";right[owner.Key]="old-owner";
                    HostedBinding.ValidateEffectiveDifference(left,right);
                }, false, "Verified common ownership changed: "+owner.Key);
            }
            string path = Path.Combine(output,"utf8-blob.txt");
            File.WriteAllText(path,"hello\n",new UTF8Encoding(false));
            Case("git-blob-ascii-known-vector", () => Require(HostedBinding.GitBlob(path)=="ce013625030ba8dba906f756967f9e9ca394464a","Git blob header/hash differs."), true);
            File.WriteAllText(path,"μ\n",new UTF8Encoding(false));
            Case("git-blob-utf8-byte-length-vector", () => Require(HostedBinding.GitBlob(path)=="af5e5a132feda6e94ba469b1ba589af2639b9617","UTF8 byte length/hash differs."), true);
            Case("original-scope-preserved", () => Require(HostedBinding.Scope(new())==HostedBinding.OriginalScope,"Original scope text changed."), true);
            Case("hosted-scope-identifies-repaired-baseline", () => Require(HostedBinding.Scope(Plan()).Contains("dcc1",StringComparison.Ordinal),"Hosted baseline mislabeled."), true);
            ThroughputCapture.SaveNew(Path.Combine(output,"selfchecks.json"),new {passed=true,checks,cases,scope="Pure additive binding/ownership-contract evidence only; no metadata child, game, measurement or synthetic native capture."});
            Console.WriteLine($"Hosted cohort binding checks: PASS {checks}"); return 0;
        }
        catch (Exception error)
        { ThroughputCapture.SaveNew(Path.Combine(output,"selfchecks.json"),new {passed=false,checks,cases,error=error.ToString()}); Console.Error.WriteLine(error); return 1; }

        void Case(string name,Action body,bool shouldPass,string? expectedRejection=null)
        {
            bool passed=true;string? failure=null;
            try { body(); } catch (InvalidDataException error) { passed=false;failure=error.Message; }
            Require(passed==shouldPass,name+": unexpected contract outcome.");
            if(expectedRejection!=null) Require(failure==expectedRejection,name+": wrong rejection reason.");
            checks++;cases.Add(new JsonObject {["name"]=name,["expected_acceptance"]=shouldPass,["actual_acceptance"]=passed,["rejection"]=failure});
        }
    }

    private static JsonObject Row(int owners)=>new(){["render_width_metres"]=60000,["initial_requested_tiles"]=owners,["initial_active_tiles"]=owners,["requested_tiles"]=owners};
    private static JsonObject Plan()=>new(){
        ["comparison_contract"]=HostedBinding.Contract,
        ["revisions"]=new JsonObject{
            ["main"]=new JsonObject{["source_revision"]=HostedBinding.Baseline,["source_tree"]=HostedBinding.BaselineTree},
            ["candidate"]=new JsonObject{["source_revision"]=HostedBinding.Candidate,["source_tree"]=HostedBinding.CandidateTree}},
        ["shared_inputs_sha256"]=JsonSerializer.SerializeToNode(HostedBinding.RequiredShared),
        ["shared_fixture_git_blobs"]=JsonSerializer.SerializeToNode(HostedBinding.SharedFixtures)
    };
}

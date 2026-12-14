using System.Text.Json;

// Pure file/parser checks: no Godot or other child process is started.
internal static class NativeCheckGuardChecks
{
    internal static int Run(string[] args)
    {
        if(args.Length!=2||args[0]!="--output")
            throw new ArgumentException("Use native-guard-checks --output PATH.");
        string output=Path.GetFullPath(args[1]);
        Directory.CreateDirectory(output);
        string root=Path.Combine(output,"native-guards-"+Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        DateTime started=DateTime.UtcNow;int assertions=0;
        var cases=new List<object>();string? failure=null;
        void Require(bool value,string message)
        {assertions++;if(!value)throw new InvalidOperationException(message);}
        void Case(string name,Action body){body();cases.Add(new{name,passed=true});}
        try
        {
            string project=MakeProject(Path.Combine(root,"project"));
            string engine=Path.Combine(root,"fake-engine");
            File.WriteAllText(engine,"private engine identity stand-in; never executed\n");
            var options=new ThroughputCapture.Options(project,"native-guards",root,engine);
            var before=NativeCheckGuards.CaptureAndSave(options,Path.Combine(root,"initial.inputs-before.json"));
            Require(before.Errors.Count==0,"Synthetic explicit compile inventory must be valid: "+string.Join("; ",before.Errors));
            string expected=before.Files[ThroughputCapture.AssemblyPath];
            var clean=new NativeCheckGuards.Observation(0,true,true,"Checks passed.\n","","Godot Engine test log\n");
            NativeCheckGuards.Validation Evaluate(ThroughputCapture.Snapshot after,NativeCheckGuards.Observation observation)=>
                NativeCheckGuards.Validate(before,after,expected,observation,before);
            ThroughputCapture.Snapshot After(string label)=>NativeCheckGuards.CaptureAndSave(options,Path.Combine(root,label+".inputs-after.json"));

            Case("clean-identical-inputs",()=>
            {
                var after=After("clean");var verdict=Evaluate(after,clean);
                Require(verdict.Passed&&verdict.InputsUnchanged&&verdict.RuntimeErrorCount==0,
                    "Clean actual input hashes and completed observation must pass.");
                ThroughputCapture.SaveNew(Path.Combine(root,"clean.guard.json"),verdict);
            });
            foreach(string warning in new[]
            {
                "WARNING: ObjectDB instances leaked at exit (run with --verbose for details).",
                "WARNING: 1 RID of type JoltShape3D was leaked.",
                "WARNING: 1 resource is still in use.",
                "WARNING: 6 RID allocations leaked at exit."
            })
            foreach(string location in new[]{"stdout","stderr","engine"})
            {
                Case("warning-only-"+location+"-"+cases.Count,()=>
                {
                    var observation=location=="stdout"?clean with{Output=warning}:
                        location=="stderr"?clean with{Errors=warning}:clean with{EngineLog=warning};
                    var verdict=Evaluate(After("warning-"+cases.Count),observation);
                    Require(!verdict.Passed&&verdict.RuntimeErrorCount==1&&verdict.InputsUnchanged,
                        "Native exit0 must not accept a warning-only leak in "+location+".");
                });
            }
            foreach(string text in new[]
            {
                "observed leaked references: 0",
                "warning=false, leaked=0",
                "OBSERVATION {\"warning\":false,\"leaked\":0}",
                "WARNING: audio device unavailable",
                "Checks passed."
            })
                Case("benign-observation-"+cases.Count,()=>
                {
                    var verdict=Evaluate(After("benign-"+cases.Count),clean with{Output=text});
                    Require(verdict.Passed&&verdict.RuntimeErrorCount==0,
                        "Benign observation text was classified as a native leak: "+text);
                });

            Case("exact-certificate-exception",()=>
            {
                var verdict=Evaluate(After("certificate"),clean with{Errors="  "+NativeCheckGuards.CertificateMessage+"\r\n"});
                Require(verdict.Passed&&verdict.EnvironmentMessages.Length==1&&verdict.RuntimeErrorCount==0,
                    "The existing exact trimmed certificate exception changed.");
            });
            Case("certificate-does-not-mask-other-error",()=>
            {
                var verdict=Evaluate(After("certificate-plus-error"),clean with
                {Errors=NativeCheckGuards.CertificateMessage+"\nERROR: actual engine failure"});
                Require(!verdict.Passed&&verdict.EnvironmentMessages.Length==1&&verdict.RuntimeErrorCount==1,
                    "A certificate message masked another actual error.");
            });
            Case("certificate-suffix-is-not-exempt",()=>
            {
                Require(!Evaluate(After("certificate-suffix"),clean with
                    {Errors=NativeCheckGuards.CertificateMessage+" Additional failure."}).Passed,
                    "A nonexact certificate diagnostic was exempted.");
            });
            foreach(string error in new[]{"ERROR: native failure","SCRIPT ERROR: bad script",
                "Assertion failed","FATAL crash","InvalidOperationException: Handle is not initialized",
                "InvalidOperationException: Disposable not registered","Segmentation fault (core dumped)"})
                Case("strong-diagnostic-"+cases.Count,()=>
                    Require(!Evaluate(After("strong-"+cases.Count),clean with{EngineLog=error}).Passed,
                        "A strong engine-log diagnostic was accepted."));

            Case("nonzero-even-with-success-text",()=>
            {
                var after=After("nonzero");var verdict=Evaluate(after,clean with{ExitCode=139});
                Require(!verdict.Passed&&verdict.InputsUnchanged&&verdict.RuntimeErrorCount==0,
                    "Actual nonzero exit was overridden by clean logs/success text.");
                Require(File.Exists(Path.Combine(root,"nonzero.inputs-after.json")),
                    "The failed observation did not preserve an after snapshot.");
                ThroughputCapture.SaveNew(Path.Combine(root,"nonzero.guard.json"),verdict);
            });
            foreach(string state in new[]{"missing-exit","unjoined","undrained","missing-engine-log","empty-engine-log"})
                Case(state,()=>
                {
                    var observation=state switch
                    {
                        "missing-exit"=>clean with{ExitCode=null},
                        "unjoined"=>clean with{Joined=false},
                        "undrained"=>clean with{PipesDrained=false},
                        "missing-engine-log"=>clean with{EngineLog=null},
                        _=>clean with{EngineLog=""}
                    };
                    Require(!Evaluate(After(state),observation).Passed,
                        "Incomplete native or engine-log evidence was accepted: "+state);
                });

            foreach(string relative in new[]
            {
                "scripts/csharp/Fake.cs","config/input.tres","scenes/main.tscn",
                "shaders/test.gdshader","data/caves/baked.res","project.godot","global.json",
                "NuGet.Config","Directory.Build.props",ThroughputCapture.AssemblyPath,
                ".godot/mono/temp/bin/Debug/PredatorIsle.pdb"
            })
                Case("same-size-same-time-mutation-"+relative,()=>
                {
                    string path=Path.Combine(project,relative);byte[] bytes=File.ReadAllBytes(path);
                    DateTime stamp=File.GetLastWriteTimeUtc(path);var changed=(byte[])bytes.Clone();changed[0]^=1;
                    try
                    {
                        File.WriteAllBytes(path,changed);File.SetLastWriteTimeUtc(path,stamp);
                        var after=After("mutation-"+cases.Count);var verdict=Evaluate(after,clean);
                        Require(!verdict.Passed&&!verdict.InputsUnchanged&&verdict.ChangedInputs.Contains(relative),
                            "Content mutation escaped the real before/after hash guard: "+relative);
                        Require(NativeCheckGuards.BeforeFailures(after,expected,before).Length>0,
                            "A changed between-mode input was eligible for native launch.");
                        if(relative==ThroughputCapture.AssemblyPath)
                            Require(NativeCheckGuards.BeforeFailures(after,expected).Length>0,
                                "A consistently replaced PE escaped the initial expected-assembly check.");
                    }
                    finally{File.WriteAllBytes(path,bytes);File.SetLastWriteTimeUtc(path,stamp);}
                    Require(ThroughputCapture.SameInputs(before,NativeCheckGuards.Capture(options)),
                        "Restoring original bytes/timestamps did not recover the exact guard.");
                });

            Case("added-compile-input",()=>
            {
                string path=Path.Combine(project,"scripts/csharp/Added.cs");
                try
                {
                    File.WriteAllText(path,"// additional input\n");
                    Require(!Evaluate(After("added"),clean).Passed,
                        "An additional compile input was accepted.");
                }
                finally{File.Delete(path);}
            });
            Case("removed-config",()=>
            {
                string path=Path.Combine(project,"config/input.tres");byte[] bytes=File.ReadAllBytes(path);
                DateTime stamp=File.GetLastWriteTimeUtc(path);
                try{File.Delete(path);Require(!Evaluate(After("removed"),clean).Passed,"A removed configuration was accepted.");}
                finally{File.WriteAllBytes(path,bytes);File.SetLastWriteTimeUtc(path,stamp);}
            });
            Case("override-added-after-invocation-baseline",()=>
            {
                string path=Path.Combine(project,"override.cfg");
                try
                {
                    File.WriteAllText(path,"[rendering]\n");
                    var snapshot=NativeCheckGuards.Capture(options);
                    Require(NativeCheckGuards.BeforeFailures(snapshot,expected,before).Length>0&&
                        !Evaluate(snapshot,clean).Passed,"An override added after the invocation baseline was eligible for a passing/native invocation.");
                }
                finally{File.Delete(path);}
            });
            Case("existing-threading-override-is-guarded",()=>
            {
                string path=Path.Combine(project,"override.cfg");
                try
                {
                    File.WriteAllText(path,"[threading]\nworker_pool/max_threads=2\n");
                    var overrideBefore=NativeCheckGuards.CaptureAndSave(options,Path.Combine(root,"threading-override.inputs-before.json"));
                    var overrideAfter=After("threading-override");
                    var verdict=NativeCheckGuards.Validate(overrideBefore,overrideAfter,expected,clean,overrideBefore);
                    Require(overrideBefore.OverridePresent&&overrideBefore.Files["override.cfg"]==ThroughputCapture.Digest(path),
                        "The actual pre-existing override bytes are missing from the inventory.");
                    Require(overrideBefore.Errors.SequenceEqual(new[]{NativeCheckGuards.BenchmarkOverrideError}),
                        "The original benchmark-only policy observation was discarded or other errors were introduced.");
                    Require(NativeCheckGuards.BeforeFailures(overrideBefore,expected).Length==0&&verdict.Passed&&
                        verdict.InputsUnchanged&&verdict.InputPolicyObservations.Length==2,
                        "An unchanged pre-existing threading override must pass generic checks with an explicit policy record.");
                    Require(!ThroughputCapture.SameInputs(overrideBefore,overrideAfter)&&
                        ThroughputCapture.CaptureInputs(options).Errors.Contains(NativeCheckGuards.BenchmarkOverrideError),
                        "Generic override compatibility weakened the standalone throughput prohibition.");
                    ThroughputCapture.SaveNew(Path.Combine(root,"threading-override.guard.json"),verdict);

                    byte[] bytes=File.ReadAllBytes(path);DateTime stamp=File.GetLastWriteTimeUtc(path);
                    try
                    {
                        File.WriteAllText(path,"[threading]\nworker_pool/max_threads=3\n");
                        File.SetLastWriteTimeUtc(path,stamp);
                        Require(File.ReadAllBytes(path).Length==bytes.Length&&File.GetLastWriteTimeUtc(path)==stamp,
                            "Override mutation control must preserve length and timestamp.");
                        var changed=After("threading-override-changed");
                        var rejected=NativeCheckGuards.Validate(overrideBefore,changed,expected,clean,overrideBefore);
                        Require(!rejected.Passed&&!rejected.InputsUnchanged&&rejected.ChangedInputs.Contains("override.cfg"),
                            "Changed override bytes escaped the after guard.");
                        Require(NativeCheckGuards.BeforeFailures(changed,expected,overrideBefore).Length>0,
                            "A changed override became a new accepted between-mode baseline.");
                    }
                    finally{File.WriteAllBytes(path,bytes);File.SetLastWriteTimeUtc(path,stamp);}
                    Require(NativeCheckGuards.SameInputs(overrideBefore,NativeCheckGuards.Capture(options)),
                        "Restoring exact override bytes did not restore generic guard equality.");
                    try
                    {
                        File.Delete(path);
                        var removed=After("threading-override-removed");
                        var rejected=NativeCheckGuards.Validate(overrideBefore,removed,expected,clean,overrideBefore);
                        Require(!rejected.Passed&&!rejected.InputsUnchanged&&rejected.ChangedInputs.Contains("override.cfg")&&
                            NativeCheckGuards.BeforeFailures(removed,expected,overrideBefore).Length>0,
                            "Removing an existing override escaped an after or between-mode guard.");
                    }
                    finally{File.WriteAllBytes(path,bytes);File.SetLastWriteTimeUtc(path,stamp);}

                    var missingHash=NativeCheckGuards.Capture(options);missingHash.Files.Remove("override.cfg");
                    Require(NativeCheckGuards.BeforeFailures(missingHash,expected).Length>0&&
                        !NativeCheckGuards.Validate(missingHash,missingHash,expected,clean).Passed&&
                        missingHash.Errors.Contains(NativeCheckGuards.BenchmarkOverrideError),
                        "An override with unavailable bytes silently exempted the original policy error.");
                    var unrelatedError=NativeCheckGuards.Capture(options);
                    unrelatedError.Errors.Add("Input config/unreadable.tres: controlled capture error.");
                    Require(NativeCheckGuards.BeforeFailures(unrelatedError,expected).Length>0&&
                        !NativeCheckGuards.Validate(overrideBefore,unrelatedError,expected,clean,overrideBefore).Passed&&
                        unrelatedError.Errors.Contains(NativeCheckGuards.BenchmarkOverrideError)&&unrelatedError.Errors.Count==2,
                        "Adapting the exact override policy discarded an unrelated capture failure.");
                }
                finally{File.Delete(path);}
            });
            Case("nonregular-override-is-not-exempt",()=>
            {
                string path=Path.Combine(project,"override.cfg");
                Directory.CreateDirectory(path);
                try
                {
                    var invalid=NativeCheckGuards.CaptureAndSave(options,Path.Combine(root,"nonregular-override.inputs-before.json"));
                    Require(invalid.Errors.Any(error=>error.Contains("override.cfg",StringComparison.Ordinal))&&
                        NativeCheckGuards.BeforeFailures(invalid,expected).Length>0&&!Evaluate(invalid,clean).Passed,
                        "A directory named override.cfg was accepted as an absent or guarded regular override.");
                }
                finally{Directory.Delete(path);}
            });
            Case("engine-identity-change",()=>
            {
                string text=File.ReadAllText(engine);
                try
                {
                    File.WriteAllText(engine,text+"changed\n");
                    var verdict=Evaluate(After("engine-change"),clean);
                    Require(!verdict.Passed&&verdict.ChangedInputs.Contains("<engine>"),"Engine replacement was accepted.");
                }
                finally{File.WriteAllText(engine,text);}
            });
            Case("unavailable-before-snapshot",()=>
            {
                var missing=NativeCheckGuards.CaptureAndSave(options with{Project=Path.Combine(root,"absent-project")},
                    Path.Combine(root,"unavailable.inputs-before.json"));
                Require(missing.Errors.Count>0&&NativeCheckGuards.BeforeFailures(missing,expected).Length>0,
                    "Unavailable input capture was eligible for native launch.");
            });
            Case("snapshot-collision-fails-without-overwrite",()=>
            {
                string path=Path.Combine(root,"collision.inputs-before.json");
                var original=NativeCheckGuards.CaptureAndSave(options,path);string digest=ThroughputCapture.Digest(path);
                Require(original.Errors.Count==0,"Initial preserved input snapshot failed.");
                var rejected=NativeCheckGuards.CaptureAndSave(options,path);
                Require(rejected.Errors.Count>0&&NativeCheckGuards.BeforeFailures(rejected,expected).Length>0,
                    "Unpreserved preflight evidence was eligible for launch.");
                Require(ThroughputCapture.Digest(path)==digest,"A collision overwrote earlier evidence.");
            });
            Require(ThroughputCapture.SameInputs(before,NativeCheckGuards.Capture(options)),
                "Pure guard cases left the controlled inputs changed.");
        }
        catch(Exception error){failure=error.ToString();}
        var receipt=new
        {
            passed=failure is null,checks=assertions,cases,started_utc=started,completed_utc=DateTime.UtcNow,
            processes_started=0,failure,controller_sha256=ThroughputCapture.Digest(typeof(NativeCheckGuardChecks).Assembly.Location),
            scope="Pure production guard/parser checks and real tiny file inventories. Native observations are synthetic; no child/engine, numerical workload, timeout or memory test is run. Actual Program launch/join/drain wiring still requires hosted native evidence."
        };
        ThroughputCapture.SaveNew(Path.Combine(root,"receipt.json"),receipt);
        Console.WriteLine("Native guard checks: "+(failure is null?"PASS":"FAIL")+"; checks="+assertions+"; receipt="+Path.Combine(root,"receipt.json"));
        if(failure is not null)Console.Error.WriteLine(failure);
        return failure is null?0:1;
    }

    private static string MakeProject(string root)
    {
        void Put(string relative,string text)
        {
            string path=Path.Combine(root,relative);Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path,text);
        }
        Put("project.godot","; synthetic input\n");Put("global.json","{}\n");
        Put("NuGet.Config","<configuration/>\n");Put("Directory.Build.props","<Project/>\n");
        Put("PredatorIsle.csproj","<Project><PropertyGroup><EnableDefaultCompileItems>false</EnableDefaultCompileItems></PropertyGroup><ItemGroup><Compile Include=\"scripts/csharp/**/*.cs\"/><Compile Include=\"tools/csharp/**/*.cs\"/></ItemGroup></Project>");
        Put("scripts/csharp/Fake.cs","// synthetic compile input\n");
        Put(ThroughputCapture.FixturePath,"// existing guard contract fixture stand-in\n");
        Put(ThroughputCapture.ScenePath,"; existing guard contract scene stand-in\n");
        Put("config/input.tres","; synthetic configuration\n");Put("scenes/main.tscn","; synthetic scene\n");
        Put("shaders/test.gdshader","// synthetic shader\n");Put("data/caves/baked.res","synthetic baked identity\n");
        Put(ThroughputCapture.AssemblyPath,"synthetic PE bytes; never loaded\n");
        Put(".godot/mono/temp/bin/Debug/PredatorIsle.pdb","synthetic PDB bytes\n");
        File.SetLastWriteTimeUtc(Path.Combine(root,ThroughputCapture.AssemblyPath),DateTime.UtcNow.AddSeconds(2));
        return root;
    }
}

param(
    [Parameter(Mandatory=$true)][string]$Engine,
    [Parameter(Mandatory=$true)][string]$Workspace,
    [Parameter(Mandatory=$true)][string]$CandidateRevision
)
$ErrorActionPreference = 'Stop'
$baselineRevision = 'e6cee6926a680ca4d77893204673d366150698a2'
$evidence = Join-Path $Workspace '.godot/canonical-layout-comparison'
New-Item -ItemType Directory -Path $evidence -Force | Out-Null
$records = [System.Collections.Generic.List[object]]::new()
$passed = $true
$baselineReady = $false
$baselineIdentity = $null
$baselineRuntime = $null
$script:diagnosticCleanupIncomplete = $false

function Save-Json($Value, [string]$Path) {
    $Value | ConvertTo-Json -Depth 30 | Set-Content -LiteralPath $Path -Encoding utf8
}
function Source-Identity([string]$Root) {
    $files = [System.Collections.Generic.List[string]]::new()
    foreach ($folder in @('scripts/csharp','tools/csharp','config')) {
        Get-ChildItem -LiteralPath (Join-Path $Root $folder) -Recurse -File |
            Where-Object { $_.Extension -in @('.cs','.tres','.res') } |
            ForEach-Object { $files.Add($_.FullName) }
    }
    foreach ($name in @('PredatorIsle.csproj','project.godot','tools/csharp/cave_canonical_layout_probe.tscn')) { $files.Add((Join-Path $Root $name)) }
    $identity = [ordered]@{}
    foreach ($file in ($files | Sort-Object -Unique)) {
        $relative = [System.IO.Path]::GetRelativePath($Root,$file).Replace('\','/')
        $identity[$relative] = (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash.ToLowerInvariant()
    }
    return $identity
}
function Run-Godot([string]$Root,[string[]]$Arguments,[string]$Prefix,[int]$DeadlineSeconds,[int]$MemoryLimitMiB) {
    $stdout = $Prefix + '.out.log'; $stderr = $Prefix + '.err.log'; $engineLog = $Prefix + '.engine.log'
    $argumentsWithLog = @('--log-file',('"' + $engineLog + '"')) + $Arguments
    $record = [ordered]@{ phase=$Prefix; passed=$false; started_utc=[DateTime]::UtcNow.ToString('O');
        exit_code=$null; deadline_seconds=$DeadlineSeconds; memory_limit_mib=$MemoryLimitMiB; sampled_peak_private_bytes=0;
        deadline_exceeded=$false; memory_limit_exceeded=$false; limit_kind=$null; cleanup_wait_seconds=10 }
    $process = $null
    try {
        $timer = [System.Diagnostics.Stopwatch]::StartNew()
        $process = Start-Process -FilePath $Engine -WorkingDirectory $Root -ArgumentList $argumentsWithLog -PassThru -RedirectStandardOutput $stdout -RedirectStandardError $stderr
        $record.process_id = $process.Id
        while (-not $process.WaitForExit(200)) {
            $privateBytes = 0
            try { $process.Refresh(); if (-not $process.HasExited) { $privateBytes = $process.PrivateMemorySize64 } }
            catch [System.InvalidOperationException] { if (-not $process.HasExited) { throw } }
            $record.sampled_peak_private_bytes = [Math]::Max($record.sampled_peak_private_bytes,$privateBytes)
            $record.deadline_exceeded = $timer.Elapsed.TotalSeconds -gt $DeadlineSeconds
            $record.memory_limit_exceeded = $MemoryLimitMiB -gt 0 -and $privateBytes -gt $MemoryLimitMiB*1MB
            if ($record.deadline_exceeded -or $record.memory_limit_exceeded) {
                $record.limit_kind = if ($record.deadline_exceeded) { 'deadline' } else { 'private_memory' }
                # The finally block kills/waits this owned process tree and
                # records its actual exit; a limit is never a successful run.
                throw 'Owned diagnostic process exceeded its unchanged runtime deadline or memory bound.'
            }
        }
        $process.WaitForExit();$process.Refresh();$record.exit_code = $process.ExitCode
        if (-not (Test-Path -LiteralPath $engineLog -PathType Leaf) -or (Get-Item -LiteralPath $engineLog).Length -eq 0) {
            throw 'Diagnostic process produced no nonempty engine log.'
        }
        $lines = @(Get-Content -LiteralPath @($stdout,$stderr,$engineLog))
        # This isolated diagnosis preserves every actual engine error; even an
        # environment error prevents a clean capture. Ordinary gates are unchanged.
        $errors = @($lines | Where-Object { $_ -match 'ERROR:|SCRIPT ERROR|Assertion failed|Parse Error|FATAL|Unhandled exception|Disposable not registered|leaked at exit|ObjectDB instances leaked|resources still in use|RID allocations' })
        $record.runtime_errors = $errors
        if ($process.ExitCode -ne 0) { throw "Owned diagnostic Godot process exited $($process.ExitCode)." }
        if ($errors.Count -gt 0) { throw ('Diagnostic runtime errors: ' + ($errors -join "`n")) }
        $record.passed = $true
    } catch {
        $record.error = $_.ToString()
        throw
    } finally {
        $cleanupFailure = $null
        if ($null -ne $process) {
            try {
                if (-not $process.HasExited) {
                    try { $process.Kill($true) }
                    catch [System.InvalidOperationException] { if (-not $process.HasExited) { throw } }
                }
                if (-not $process.WaitForExit(10000)) { throw 'Owned diagnostic process did not exit within the bounded cleanup wait.' }
                $process.Refresh();$record.exit_code = $process.ExitCode
            } catch {
                $cleanupFailure = $_.ToString()
                $record.cleanup_error = $cleanupFailure
                $record.passed = $false
            } finally { $process.Dispose() }
        }
        $record.completed_utc = [DateTime]::UtcNow.ToString('O')
        $records.Add($record)
        Save-Json $record ($Prefix + '.receipt.json')
        if ($null -ne $cleanupFailure) {
            $script:diagnosticCleanupIncomplete = $true
            throw ('Owned process cleanup was incomplete: ' + $cleanupFailure)
        }
    }
}

try {
    $provenance = [ordered]@{
        baseline_revision=$baselineRevision; candidate_revision=$CandidateRevision;
        godot_executable_sha256=(Get-FileHash -LiteralPath $Engine -Algorithm SHA256).Hash.ToLowerInvariant();
        probe_sha256=(Get-FileHash -LiteralPath (Join-Path $Workspace '.github/diagnostics/CaveCanonicalLayoutProbe.cs') -Algorithm SHA256).Hash.ToLowerInvariant();
        dotnet_info=(& dotnet --info | Out-String)
    }
    Save-Json $provenance (Join-Path $evidence 'provenance.json')
    $nuget = Join-Path $evidence 'NuGet.Config'
    @'
<?xml version="1.0" encoding="utf-8"?>
<configuration><packageSources><clear /><add key="nuget.org" value="https://api.nuget.org/v3/index.json" /></packageSources></configuration>
'@ | Set-Content -LiteralPath $nuget -Encoding utf8
    foreach ($label in @('original-e6','candidate')) {
        if ($script:diagnosticCleanupIncomplete) { throw 'Refusing another process after incomplete owned-process cleanup.' }
        $root = Join-Path $Workspace $label
        $destination = Join-Path $evidence $label
        New-Item -ItemType Directory -Path $destination -Force | Out-Null
        $revision = if ($label -eq 'original-e6') { $baselineRevision } else { $CandidateRevision }
        $before = $null
        $assemblyHash = $null
        $assembly = Join-Path $root '.godot/mono/temp/bin/Debug/PredatorIsle.dll'
        try {
            $actual = (& git -C $root rev-parse HEAD).Trim()
            if ($LASTEXITCODE -ne 0 -or $actual -cne $revision) { throw 'Checkout revision does not match its fixed requested commit.' }
            foreach ($name in @('CaveCanonicalLayoutProbe.cs','cave_canonical_layout_probe.tscn')) {
                Copy-Item -LiteralPath (Join-Path $Workspace ('.github/diagnostics/' + $name)) -Destination (Join-Path $root ('tools/csharp/' + $name))
            }
            $before = Source-Identity $root
            Save-Json $before (Join-Path $destination 'source-before.json')
            if ($label -eq 'original-e6') { $baselineIdentity = $before }
            else {
                if ($null -eq $baselineIdentity) { throw 'Original configuration identity is unavailable.' }
                $inputKeys = @($before.Keys | Where-Object { $_.StartsWith('config/') -or $_ -in @('PredatorIsle.csproj','project.godot','tools/csharp/CaveCanonicalLayoutProbe.cs','tools/csharp/cave_canonical_layout_probe.tscn') })
                $originalKeys = @($baselineIdentity.Keys | Where-Object { $_.StartsWith('config/') -or $_ -in @('PredatorIsle.csproj','project.godot','tools/csharp/CaveCanonicalLayoutProbe.cs','tools/csharp/cave_canonical_layout_probe.tscn') })
                if (($inputKeys -join "`n") -cne ($originalKeys -join "`n")) { throw 'Original/candidate configuration or fixture inventory differs.' }
                foreach ($key in $inputKeys) { if ($before[$key] -cne $baselineIdentity[$key]) { throw ('Original/candidate input changed: ' + $key) } }
            }
            Push-Location $root
            try {
                & dotnet restore PredatorIsle.csproj --configfile $nuget --nologo 2>&1 | Tee-Object -FilePath (Join-Path $destination 'build.log')
                if ($LASTEXITCODE -ne 0) { throw 'Diagnostic restore failed.' }
                & dotnet build PredatorIsle.csproj --no-restore --configuration Debug --nologo -warnaserror 2>&1 | Tee-Object -FilePath (Join-Path $destination 'build.log') -Append
                if ($LASTEXITCODE -ne 0) { throw 'Diagnostic build failed.' }
            } finally { Pop-Location }

            $project = Join-Path $root 'project.godot'
            $projectBytes = [System.IO.File]::ReadAllBytes($project)
            try {
                # Same bounded authoring import used by the existing Windows
                # gate; restore exact settings before any runtime measurement.
                $setting = [System.Text.Encoding]::UTF8.GetBytes("`n[filesystem]`nimport/blender/enabled=false`n")
                [System.IO.File]::WriteAllBytes($project,[byte[]]($projectBytes + $setting))
                Run-Godot $root @('--headless','--editor','--path',('"'+$root+'"'),'--audio-driver','Dummy','--import','--quit') (Join-Path $destination 'import') 300 0
            } finally { [System.IO.File]::WriteAllBytes($project,$projectBytes) }
            if (Test-Path -LiteralPath (Join-Path $root 'override.cfg')) { throw 'Unexpected runtime project override.' }
            $assemblyHash = (Get-FileHash -LiteralPath $assembly -Algorithm SHA256).Hash.ToLowerInvariant()
            Save-Json ([ordered]@{ revision=$revision; sha256=$assemblyHash; bytes=(Get-Item -LiteralPath $assembly).Length }) (Join-Path $destination 'assembly-before.json')
            $payload = Join-Path $destination 'payload'
            if (Test-Path -LiteralPath $payload) {
                if (-not (Test-Path -LiteralPath $payload -PathType Container) -or @(Get-ChildItem -LiteralPath $payload -Force).Count -gt 0) {
                    throw 'Diagnostic payload output must be new or empty before launching its process.'
                }
            }
            $arguments = @('--headless','--path',('"'+$root+'"'),'--audio-driver','Dummy','res://tools/csharp/cave_canonical_layout_probe.tscn','--',('"layout-output='+$payload+'"'),('layout-revision='+$revision))
            if ($label -eq 'candidate' -and $baselineReady) {
                $arguments += '"layout-reference=' + (Join-Path $evidence 'original-e6/payload') + '"'
            }
            Run-Godot $root $arguments (Join-Path $destination 'runtime') 360 2048
            $semantic = Get-Content -LiteralPath (Join-Path $payload 'report.json') -Raw | ConvertFrom-Json
            if (-not $semantic.passed -or $semantic.assembly_sha256.ToLowerInvariant() -cne $assemblyHash -or $semantic.revision -cne $revision) { throw 'Fresh diagnostic report or executed assembly identity is invalid.' }
            $expectedIds = @('synthetic_17_-1_1','production_73921_0_0','production_73921_-1_0','production_73921_-1_1')
            $payloadRows = @($semantic.regions)
            if ($payloadRows.Count -ne $expectedIds.Count -or (($payloadRows | ForEach-Object { $_.id }) -join "`n") -cne ($expectedIds -join "`n")) {
                throw 'Fresh diagnostic payload inventory or order is incomplete.'
            }
            foreach ($row in $payloadRows) {
                $binary = Join-Path $payload ($row.id + '.bin')
                if (-not $row.valid -or -not $row.codec_roundtrip_exact -or
                    (Get-Item -LiteralPath $binary).Length -ne $row.bytes -or
                    (Get-FileHash -LiteralPath $binary -Algorithm SHA256).Hash.ToLowerInvariant() -cne $row.sha256.ToLowerInvariant()) {
                    throw ('Fresh diagnostic payload bytes/identity are invalid: ' + $row.id)
                }
                if ($label -eq 'candidate' -and $baselineReady -and -not $row.reference_bytes_equal) {
                    throw ('Complete original/candidate payload byte comparison failed: ' + $row.id)
                }
            }
            if ((Get-FileHash -LiteralPath $assembly -Algorithm SHA256).Hash.ToLowerInvariant() -cne $assemblyHash) { throw 'Assembly changed during the diagnostic process.' }
            if ($semantic.probe_sha256.ToLowerInvariant() -cne $provenance.probe_sha256) { throw 'Executed probe source identity differs from the controller fixture.' }
            if ($label -eq 'original-e6') { $baselineReady = $true; $baselineRuntime = $semantic.runtime_version }
            elseif (-not $baselineReady -or -not $semantic.comparison_requested -or $semantic.runtime_version -cne $baselineRuntime) { throw 'Original Windows baseline or matching .NET runtime was unavailable for an exact candidate comparison.' }
        } catch {
            $passed = $false
            $_.ToString() | Set-Content -LiteralPath (Join-Path $destination 'failure.txt') -Encoding utf8
            Write-Host ($label + ': ' + $_.ToString())
        } finally {
            if (Test-Path -LiteralPath $assembly) {
                $afterAssemblyHash = (Get-FileHash -LiteralPath $assembly -Algorithm SHA256).Hash.ToLowerInvariant()
                Save-Json ([ordered]@{ revision=$revision; sha256=$afterAssemblyHash; bytes=(Get-Item -LiteralPath $assembly).Length }) (Join-Path $destination 'assembly-after.json')
                if ($null -ne $assemblyHash -and $afterAssemblyHash -cne $assemblyHash) { $passed = $false; if ($label -eq 'original-e6') { $baselineReady = $false } }
            }
            $after = Source-Identity $root
            Save-Json $after (Join-Path $destination 'source-after.json')
            if ($null -eq $before -or ($before | ConvertTo-Json -Depth 5 -Compress) -cne ($after | ConvertTo-Json -Depth 5 -Compress)) {
                $passed = $false
                if ($label -eq 'original-e6') { $baselineReady = $false }
                'Tracked numerical sources/configuration changed during the diagnostic.' | Add-Content -LiteralPath (Join-Path $destination 'failure.txt')
            }
        }
    }
} catch {
    $passed = $false
    $_.ToString() | Set-Content -LiteralPath (Join-Path $evidence 'failure.txt') -Encoding utf8
} finally {
    Save-Json ([ordered]@{ passed=$passed; records=$records; baseline_ready=$baselineReady;
        scope='Test-only probe injected identically into fixed original/candidate checkouts. No expected regional hash is changed. Exact full payload comparison remains required; this is not the ordinary full-suite gate.' }) (Join-Path $evidence 'receipt.json')
}
if (-not $passed) { exit 1 }

using Godot;
using System;
using System.Collections.Generic;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Terrain;

public partial class ChunkTerrain
{
    // Diagnostic objects exist only with the existing terrain-thread-cpu flag.
    // The ordinary path allocates no buffers and never enumerates these records.
    private sealed class PreviewDiagnosticFrame
    {
        public ulong Started;
        public long Serial;
        public readonly Dictionary<string,PreviewDiagnosticPhase> Phases=new();
        public PreviewDiagnosticSeams? Seams;
    }
    private sealed class PreviewDiagnosticSeams
    {
        public RingTimingStamp Started,Last;
        public ulong Completed;
        public bool CoverageUpload,FineChanged,MiddleChanged,CaveChanged;
        public int VisibleMiddleCount,ExpandedCellCandidates,UniqueCells;
        public int FallbackDecodes,FallbackVertices,RepeatedFallbackDecodes;
        public readonly HashSet<TerrainRingMeshGeometry.Data> DecodedSources=new(ReferenceEqualityComparer.Instance);
        public bool DecodedSourceLimit;
        public int CaveNodes,CaveBorders,BorderReadbacks;
        // Historical receipt fields remain comparable. Canonical entrances
        // perform no display-only fitting, so these counts are exactly zero.
        public readonly int Profiles=0,ProfileUpdates=0,ProfileUnchanged=0,ProfileResets=0;
        public readonly int FitSurfaces=0,FitGroundSurfaces=0,FitVertices=0,FitVerticesAvailable=0,ChangedFitVertices=0;
        public readonly int NativeFittedMeshes=0,ZeroChangeFittedMeshes=0;
        public int OrdinaryVertices,CaveVertices,TotalVertices;
        public bool SeamMeshUploaded,SeamMeshReused,SeamHidden;
        public readonly Dictionary<string,PreviewDiagnosticPhase> Phases=new();
    }
    private readonly record struct PreviewDiagnosticPhase(long Calls,double Wall,long Allocated,double Pause,
        long CpuLower,long CpuUpper,long CpuSamples,ulong First,ulong Last,double Worst,ulong WorstStart,ulong WorstEnd);
    private PreviewDiagnosticFrame? previewDiagnosticFrame;
    private int previewDiagnosticRecords;
    private bool previewDiagnosticLimitReported;
    private double previewDiagnosticStationaryFrameMax,previewDiagnosticMovingFrameMax;
    private double previewDiagnosticStationarySeamMax,previewDiagnosticMovingSeamMax;
    private const int PreviewDiagnosticRecordLimit=64;

    private void BeginPreviewDiagnosticFrame(ulong started)
        =>previewDiagnosticFrame=new PreviewDiagnosticFrame{Started=started,Serial=ringStreamingFrames+1};

    private static void AccumulatePreviewDiagnostic(Dictionary<string,PreviewDiagnosticPhase> phases,
        string phase,RingTimingStamp began,RingTimingStamp ended)
    {
        var prior=phases.GetValueOrDefault(phase);
        double elapsed=(ended.Ticks-began.Ticks)/1000.0;
        bool sampled=began.CpuBefore>=0&&began.CpuAfter>=began.CpuBefore&&
            ended.CpuBefore>=began.CpuAfter&&ended.CpuAfter>=ended.CpuBefore;
        long lower=sampled?ended.CpuBefore-began.CpuAfter:0,upper=sampled?ended.CpuAfter-began.CpuBefore:0;
        bool worst=elapsed>=prior.Worst;
        phases[phase]=new(prior.Calls+1,prior.Wall+elapsed,prior.Allocated+ended.Allocated-began.Allocated,
            prior.Pause+(ended.PauseTicks-began.PauseTicks)/(double)TimeSpan.TicksPerMillisecond,
            prior.CpuLower+lower,prior.CpuUpper+upper,prior.CpuSamples+(sampled?1:0),
            prior.Calls==0?began.Ticks:prior.First,ended.Ticks,Math.Max(prior.Worst,elapsed),
            worst?began.Ticks:prior.WorstStart,worst?ended.Ticks:prior.WorstEnd);
    }
    private void CapturePreviewDiagnosticFramePhase(string phase,RingTimingStamp began,RingTimingStamp ended)
    {
        if(previewDiagnosticFrame is {} frame)AccumulatePreviewDiagnostic(frame.Phases,phase,began,ended);
    }
    private void BeginPreviewSeamDiagnostic(RingTimingStamp began,bool coverage,bool fine,bool middle,bool cave)
    {
        if(previewDiagnosticFrame is not {} frame)return;
        frame.Seams=new PreviewDiagnosticSeams{Started=began,Last=began,CoverageUpload=coverage,
            FineChanged=fine,MiddleChanged=middle,CaveChanged=cave};
    }
    private void CapturePreviewSeamDiagnosticPhase(string phase)
    {
        if(previewDiagnosticFrame?.Seams is not {} seam)return;
        // These optional summaries also appear in the unchanged throughput
        // fixture's main_stage_timings. The per-frame record gives association.
        var now=RecordRingTiming("seam_detail_"+phase,seam.Last);
        AccumulatePreviewDiagnostic(seam.Phases,phase,seam.Last,now);
        seam.Last=now;seam.Completed=now.Ticks;
    }
    private void CapturePreviewFallbackDecode(TerrainRingMeshGeometry.Data data,int vertices)
    {
        if(previewDiagnosticFrame?.Seams is not {} seam)return;
        seam.FallbackDecodes++;seam.FallbackVertices+=vertices;
        if(seam.DecodedSources.Contains(data)){seam.RepeatedFallbackDecodes++;return;}
        if(seam.DecodedSources.Count<2048)seam.DecodedSources.Add(data);else seam.DecodedSourceLimit=true;
    }
    private static D PreviewDiagnosticPhases(Dictionary<string,PreviewDiagnosticPhase> phases)
    {
        var result=new D();
        foreach(var (name,value) in phases)result[name]=new D
        {
            ["calls"]=value.Calls,["wall_ms"]=value.Wall,["main_allocated_bytes"]=value.Allocated,
            ["observed_gc_pause_counter_delta_ms"]=value.Pause,
            ["thread_cpu_lower_ms"]=value.CpuSamples==0?-1:value.CpuLower/(double)TimeSpan.TicksPerMillisecond,
            ["thread_cpu_upper_ms"]=value.CpuSamples==0?-1:value.CpuUpper/(double)TimeSpan.TicksPerMillisecond,
            ["thread_cpu_samples"]=value.CpuSamples,["first_begin_usec"]=(long)value.First,["last_end_usec"]=(long)value.Last,
            ["worst_call_ms"]=value.Worst,["worst_call_begin_usec"]=(long)value.WorstStart,["worst_call_end_usec"]=(long)value.WorstEnd
        };
        return result;
    }
    private void FinishPreviewDiagnosticFrame(Vector3 point,double milliseconds)
    {
        var frame=previewDiagnosticFrame;previewDiagnosticFrame=null;
        if(frame is null)return;
        var seam=frame.Seams;
        double seamMilliseconds=seam is null||seam.Completed==0?0:(seam.Completed-seam.Started.Ticks)/1000.0;
        bool moving=ringFlightVelocity.LengthSquared()>25*25;
        double frameMaximum=moving?previewDiagnosticMovingFrameMax:previewDiagnosticStationaryFrameMax;
        double seamMaximum=moving?previewDiagnosticMovingSeamMax:previewDiagnosticStationarySeamMax;
        bool frameRecord=milliseconds>frameMaximum,seamRecord=seamMilliseconds>seamMaximum;
        if(moving){previewDiagnosticMovingFrameMax=Math.Max(frameMaximum,milliseconds);previewDiagnosticMovingSeamMax=Math.Max(seamMaximum,seamMilliseconds);}
        else{previewDiagnosticStationaryFrameMax=Math.Max(frameMaximum,milliseconds);previewDiagnosticStationarySeamMax=Math.Max(seamMaximum,seamMilliseconds);}
        if(!frameRecord&&!seamRecord)return;
        if(previewDiagnosticRecords>=PreviewDiagnosticRecordLimit)
        {
            if(!previewDiagnosticLimitReported)
            {
                previewDiagnosticLimitReported=true;
                GD.Print("TERRAIN_PREVIEW_DIAGNOSTIC_LIMIT "+PreviewDiagnosticRecordLimit+" records; later maxima omitted");
            }
            return;
        }
        var record=new D
        {
            ["record"]=++previewDiagnosticRecords,["record_limit"]=PreviewDiagnosticRecordLimit,
            ["selection"]="New streaming-frame or broad preview_seams maximum, separately for motion above/below25m/s",
            ["frame_serial"]=frame.Serial,["frame_start_usec"]=(long)frame.Started,
            ["frame_end_usec"]=(long)frame.Started+(long)Math.Round(milliseconds*1000),["frame_ms"]=milliseconds,
            ["position"]=point,["velocity"]=ringFlightVelocity,["motion_above_25mps"]=moving,
            ["new_frame_maximum"]=frameRecord,["new_seam_maximum"]=seamRecord,
            ["generation"]=ringStream?.Generation??-1,["published_owners"]=_active_chunks.Count,
            ["frame_phases"]=PreviewDiagnosticPhases(frame.Phases),["broad_preview_stage_executed"]=seam is not null,
            ["scope"]="Default-off diagnostic. Timings include instrumentation and scheduling/native waits; nested phases overlap. A clean diagnostic is not a comparative cohort run."
        };
        if(seam is not null)record["seams"]=new D
        {
            ["begin_usec"]=(long)seam.Started.Ticks,["end_usec"]=(long)seam.Completed,["wall_ms"]=seamMilliseconds,
            ["coverage_texture_updated"]=seam.CoverageUpload,["fine_changed"]=seam.FineChanged,
            ["middle_changed"]=seam.MiddleChanged,["cave_changed"]=seam.CaveChanged,
            ["seam_rebuild_requested"]=seam.FineChanged||seam.MiddleChanged||seam.CaveChanged,
            ["visible_middle_count"]=seam.VisibleMiddleCount,["expanded_cell_candidates"]=seam.ExpandedCellCandidates,
            ["unique_preview_cells"]=seam.UniqueCells,["fallback_surface_decodes"]=seam.FallbackDecodes,
            ["fallback_decoded_vertices"]=seam.FallbackVertices,["fallback_unique_sources"]=seam.DecodedSources.Count,
            ["fallback_repeated_source_decodes"]=seam.RepeatedFallbackDecodes,["fallback_source_count_truncated"]=seam.DecodedSourceLimit,
            ["cave_nodes"]=seam.CaveNodes,["cave_border_segments"]=seam.CaveBorders,["cave_border_native_readbacks"]=seam.BorderReadbacks,
            ["cave_profiles"]=seam.Profiles,["profile_updates"]=seam.ProfileUpdates,["profile_unchanged"]=seam.ProfileUnchanged,
            ["profile_resets"]=seam.ProfileResets,["fit_surfaces"]=seam.FitSurfaces,["fit_ground_surfaces"]=seam.FitGroundSurfaces,
            ["fit_vertices_examined"]=seam.FitVertices,["fit_vertices_available"]=seam.FitVerticesAvailable,
            ["fit_vertices_bitwise_changed_from_raw_original"]=seam.ChangedFitVertices,
            ["native_fitted_meshes_created"]=seam.NativeFittedMeshes,["raw_original_unchanged_native_fitted_meshes"]=seam.ZeroChangeFittedMeshes,
            ["fit_comparison_scope"]="Canonical cave and terrain boundary; no post-upload vertex fitting or corrective cave seam geometry.",
            ["ordinary_seam_vertices"]=seam.OrdinaryVertices,["cave_seam_vertices"]=seam.CaveVertices,
            ["total_seam_vertices"]=seam.TotalVertices,["seam_mesh_uploaded"]=seam.SeamMeshUploaded,
            ["seam_mesh_reused"]=seam.SeamMeshReused,["seam_hidden"]=seam.SeamHidden,
            ["phases"]=PreviewDiagnosticPhases(seam.Phases)
        };
        GD.Print("TERRAIN_PREVIEW_SEAM_DETAIL "+Json.Stringify(record));
    }
}

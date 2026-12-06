using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

public partial class CaveStreamer
{
    // Selection runs in the host's existing surface service, after collection
    // and region handoff and before the same frame's worker dispatch. There is
    // no additional process loop or independent native/upload budget.
    private long localPublicationBatch=-1;
    private long localPublicationBundle=-1;
    private long localPublicationGeneration=-1;
    private HashSet<Vector2I>? localPublicationSection;
    private bool localPublicationStrictRim;
    private WeakReference<EntranceUpload>? localPublicationUpload;
    private readonly Dictionary<long,HashSet<Vector2I>> localPublicationFootprints=new();
    private readonly HashSet<Vector2I> localRimCells=new();
    private Vector2I? localRimColumn;
    private D? localRimPredecessor;
    private float localRimSize;
    internal long LocalRimRevision {get;private set;}
    internal IReadOnlyCollection<Vector2I> LocalRimCells=>localRimCells;
    internal bool NeedsLocalRimCell(Vector2I cell)=>localRimCells.Contains(cell);

    private void RequestLocalRim(ChunkTerrain terrain,Vector2I column)
    {
        float size=(float)terrain.chunk_size;
        if(localRimColumn==column&&ReferenceEquals(localRimPredecessor,_surface_columns)&&localRimSize==size)return;
        localRimColumn=column;localRimPredecessor=_surface_columns;localRimSize=size;
        using var proposed=_surface_columns.Duplicate();proposed[column]=true;
        var next=ChunkTerrain.LocalCaveRimCells(proposed,new[]{column},size);
        if(localRimCells.SetEquals(next))return;
        localRimCells.Clear();localRimCells.UnionWith(next);LocalRimRevision++;
    }

    private void ClearLocalRim()
    {
        localRimColumn=null;localRimPredecessor=null;
        if(localRimCells.Count==0)return;
        localRimCells.Clear();LocalRimRevision++;
    }

    private void ReleaseLocalPublicationReferences()
    {
        ClearLocalRim();
        localPublicationBatch=localPublicationBundle=localPublicationGeneration=-1;
        localPublicationSection=null;localPublicationStrictRim=false;localPublicationUpload=null;
        localPublicationFootprints.Clear();
    }

    // Called when the batch is configured, before its first dispatch. A
    // mouth can be on the far side of the camera's nearest approach column.
    private void PrimeLocalPublication(SurfaceBatch batch)
    {
        if(host is not ChunkTerrain {nested_rings:true,authority_only:false} terrain||
            Teleport||localPublicationBatch>=0||!Flag("seal_stream_frontiers")||
            !CanUseLocalBatch(batch,out var target,out var source))return;
        var mouth=LocalMouth(target,source);
        if(!mouth.IsFinite())return;
        var column=new Vector2I(Mathf.FloorToInt(mouth.X/64),Mathf.FloorToInt(mouth.Z/64));
        if(!source.ContainsKey(column)||_surface_columns.ContainsKey(column))return;
        batch.PrioritizePendingColumn(column);
        RequestLocalRim(terrain,column);
    }

    private static HashSet<Vector2I> LocalColumnSet(D columns)=>
        columns.Keys.Select(key=>key.AsVector2I()).ToHashSet();

    private bool LocalUploadCurrent()=>localPublicationSection is {} section&&initialUpload is {} upload&&
        localPublicationUpload is not null&&localPublicationUpload.TryGetTarget(out var owner)&&ReferenceEquals(owner,upload)&&
        upload.NewColumns.Count==section.Count&&section.All(key=>upload.NewColumns.ContainsKey(key));

    private bool LocalPublicationContextCurrent()=>!stopped&&!Teleport&&
        _generation==localPublicationGeneration&&
        Get(_bundle,CaveCompiledFields.BundleId,-1L).AsInt64()==localPublicationBundle;

    // Captured only for the hidden successor associated with this section.
    // The regular transaction checks this immediately before changing any
    // parent mask, collider or patch, including after a multi-frame upload.
    internal Func<bool>? CaptureLocalPublicationFence(D requestedColumns)
    {
        if(!LocalUploadCurrent()||initialUpload is not {} upload||
            !requestedColumns.RecursiveEqual(upload.Columns)||host is not ChunkTerrain terrain)return null;
        var expected=LocalColumnSet(requestedColumns);
        var added=localPublicationSection!.ToArray();
        bool strict=localPublicationStrictRim;
        long generation=localPublicationGeneration,bundle=localPublicationBundle,batch=localPublicationBatch;
        return ()=>LocalPublicationContextCurrent()&&localPublicationBatch==batch&&
            _generation==generation&&localPublicationBundle==bundle&&LocalUploadCurrent()&&
            initialUpload is {} active&&active.Columns.Count==expected.Count&&expected.All(key=>active.Columns.ContainsKey(key))&&
            (!strict||terrain.HasLocalCaveRimCoverage(active.Columns,added));
    }

    private void UpdateLocalPublicationGuards()
    {
        // A cancelled extraction can leave an already-published section.
        // Keep its frontier seals until the remaining columns really publish
        // or that entire footprint retires. Do not treat cancelled work as
        // evidence that an ordinary underground neighbour is the portal.
        foreach(var pair in localPublicationFootprints.ToArray())
        {
            bool active=pair.Key==localPublicationBatch;
            bool any=pair.Value.Any(key=>_surface_columns.ContainsKey(key));
            if((!active&&!any)||pair.Value.All(key=>_surface_columns.ContainsKey(key)))
                localPublicationFootprints.Remove(pair.Key);
        }
        var missing=new HashSet<Vector2I>();
        foreach(var footprint in localPublicationFootprints.Values)
            foreach(var column in footprint)
                if(!_surface_columns.ContainsKey(column))missing.Add(column);
        if(_frontiers.SetPendingPortalColumns(missing,_surface_owned))
        {_frontiers_dirty=true;refresh_frontiers();}
    }

    private void EndLocalPublication(bool fallback)
    {
        long id=localPublicationBatch;
        if(LocalUploadCurrent())CancelInitialUpload();
        if(parallelEntrance is {} batch&&batch.id==id)
        {
            // Only this batch's outstanding work is obsolete. Never cancel
            // terrain, ordinary traversal or unrelated forecast workers.
            foreach(var pair in jobCancellation)
                if(_jobs.TryGetValue(pair.Key,out var raw)&&raw.AsGodotDictionary()["kind"].AsString()=="entrance-part"&&
                    Get(raw.AsGodotDictionary(),"batch_id",-1L).AsInt64()==id)pair.Value.Cancel();
            parallelEntrance=null;previewPending=false;attemptedColumns=null;
            if(fallback)parallelEntranceDisabled=true;
        }
        localPublicationBatch=localPublicationBundle=localPublicationGeneration=-1;
        localPublicationSection=null;localPublicationStrictRim=false;localPublicationUpload=null;
        ClearLocalRim();
        UpdateLocalPublicationGuards();
    }

    private bool CanUseLocalBatch(SurfaceBatch batch,out D target,out D source)
    {
        target=Get(batch.request,"columns",new D()).AsGodotDictionary();
        source=Get(batch.request,"source_columns",new D()).AsGodotDictionary();
        if(batch.generation!=_generation||source.Count==0||target.Count<=1||
            !batch.request.ContainsKey("max_parts")||Get(batch.request,"provisional",false).AsBool()||
            Get(Get(batch.request,"bundle",new D()).AsGodotDictionary(),CaveCompiledFields.BundleId,-2L).AsInt64()!=
                Get(_bundle,CaveCompiledFields.BundleId,-1L).AsInt64())return false;
        // Only monotone additions: never retire a live cut to make an early
        // section fit. A successor forecast must wait for its predecessor.
        if(!_surface_columns.Keys.All(target.ContainsKey)||!PreservesRetainedSurface(target)||
            !LocalTargetCovered(target,source,_surface_columns))return false;
        return _surface_columns.Count==0||_surface_transaction?.committed==true;
    }

    internal static bool LocalTargetCovered(D target,D source,D published)=>
        target.Keys.All(key=>source.ContainsKey(key)||published.ContainsKey(key));

    private Vector3 LocalMouth(D target,D source)
    {
        Vector3 selected=Vector3.Inf;double nearest=double.PositiveInfinity;
        if(!_surface_interest.IsFinite())return selected;
        foreach(var item in Get(_bundle,"entrances",new A()).AsGodotArray())
        {
            var entrance=item.AsGodotDictionary();var mouth=entrance["point"].AsVector3();
            if(!mouth.IsFinite()||!entrance_needed(entrance,_surface_interest))continue;
            var footprint=MouthColumns(entrance);
            if(!footprint.Keys.All(target.ContainsKey)||!footprint.Keys.Any(source.ContainsKey))continue;
            double distance=new Vector2(mouth.X-_surface_interest.X,mouth.Z-_surface_interest.Z).LengthSquared();
            if(distance<nearest){selected=mouth;nearest=distance;}
        }
        return selected;
    }

    private void QueueLocalSection(ChunkTerrain terrain,SurfaceBatch batch,D target,D added,A cells,Vector3 mouth,bool strict)
    {
        if(localPublicationBatch<0)
        {
            if(!batch.BeginSectionPublication())return;
            localPublicationBatch=batch.id;localPublicationBundle=Get(_bundle,CaveCompiledFields.BundleId,-1L).AsInt64();
            localPublicationGeneration=_generation;
            localPublicationFootprints[batch.id]=LocalColumnSet(batch.request["source_columns"].AsGodotDictionary());
        }
        var sources=new D();var material=(ShaderMaterial)terrain._terrain_material.Duplicate();
        material.SetShaderParameter("chunk_size_metres",64.0);
        // Keep the full extraction context for material groups clipped at
        // column boundaries, but cut only this section plus published ground.
        foreach(var raw in batch.request["columns"].AsGodotDictionary().Keys)
        {
            var column=raw.AsVector2I();
            sources[column.ToString()]=new D{["origin"]=new Vector3(column.X*64,0,column.Y*64),["material"]=material};
        }
        localPublicationSection=LocalColumnSet(added);localPublicationStrictRim=strict;
        initialUpload=new EntranceUpload(target,added,sources,cells,mouth,_surface_transaction?.committed==true){RequireRim=true};
        localPublicationUpload=new WeakReference<EntranceUpload>(initialUpload);
        for(int index=_pending.Count-1;index>=0;index--)
            if(initialUpload.CellKeys.Contains(_pending[index].AsVector3I()))_pending.RemoveAt(index);
        UpdateLocalPublicationGuards();
        surface_status="preparing local entrance section";
        if(OS.GetCmdlineUserArgs().Contains("trace"))
            GD.Print($"CAVE_LOCAL_SECTION_QUEUED id={batch.id} columns={added.Count} total={target.Count} cells={cells.Count} extracted_parts={batch.received.Count}/{batch.groups.Count} strict_rim={strict} time_ms={Time.GetTicksMsec()}");
        // The existing surface service admits this upload using its shared
        // worker and frame budget; never upload directly from selection.
    }

    // A complete successor removes the temporary internal rim entirely.
    internal static bool PromoteCompleteLocalBatch(bool strict,bool complete,bool rimReady)
        =>strict&&complete&&!rimReady;

    private void ServiceLocalPublication()
    {
        if(stopped||host is not ChunkTerrain {nested_rings:true,authority_only:false} terrain||configuration is null)return;
        if(localPublicationBatch<0&&parallelEntrance is null&&localPublicationFootprints.Count==0)
        {ClearLocalRim();return;}
        if(localPublicationBatch>=0)
        {
            if(!LocalPublicationContextCurrent()||parallelEntrance?.id!=localPublicationBatch)
            {EndLocalPublication(false);return;}
            if(localPublicationSection is {} section)
            {
                if(LocalUploadCurrent())
                {
                    if(initialUpload?.Transaction?.NativePreparation is {Complete:true,Ready:false})
                    {EndLocalPublication(true);return;}
                    if(localPublicationStrictRim&&parallelEntrance is {ExtractionComplete:true}&&
                        initialUpload is {} active&&
                        PromoteCompleteLocalBatch(true,true,terrain.HasLocalCaveRimCoverage(active.Columns,section)))
                    {
                        // Proximity is not a certificate that a fine preview
                        // can be installed. All extraction is ready; the full
                        // successor eliminates this temporary boundary.
                        if(OS.GetCmdlineUserArgs().Contains("trace"))
                            GD.Print($"CAVE_LOCAL_SECTION_PROMOTE id={localPublicationBatch} columns={section.Count} time_ms={Time.GetTicksMsec()}");
                        CancelInitialUpload();localPublicationSection=null;
                        localPublicationStrictRim=false;localPublicationUpload=null;ClearLocalRim();
                    }
                    else return;
                }
                if(localPublicationSection is not null)
                {
                    bool published=section.All(key=>_surface_columns.ContainsKey(key));
                    localPublicationSection=null;localPublicationStrictRim=false;localPublicationUpload=null;
                    if(!published){EndLocalPublication(true);return;}
                    if(OS.GetCmdlineUserArgs().Contains("trace"))
                        GD.Print($"CAVE_LOCAL_SECTION_COMMITTED id={localPublicationBatch} columns={section.Count} published={_surface_columns.Count} time_ms={Time.GetTicksMsec()}");
                }
            }
        }
        UpdateLocalPublicationGuards();
        if(parallelEntrance is null&&localPublicationBatch<0)ClearLocalRim();
        if(Teleport||!Flag("seal_stream_frontiers")||initialUpload is not null||generatedSurface is not null||
            _surface_batch is not null||_surface_build_pending||_surface_request.Count!=0||_surface_staging.Count!=0||
            _surface_prepared is not null||parallelEntrance is not {} batch||!previewPending)return;
        if(!CanUseLocalBatch(batch,out var target,out var source))
        {if(localPublicationBatch>=0)EndLocalPublication(false);else ClearLocalRim();return;}
        var remaining=new D();foreach(var raw in source.Keys)if(!_surface_columns.ContainsKey(raw))remaining[raw]=true;
        if(remaining.Count==0)
        {
            if(localPublicationBatch>=0)
            {
                RecordEntranceCache(new D{["cache_hit"]=false,["cache_miss"]="no canonical bake signature",["cache_read_ms"]=0.0});
                EndLocalPublication(false);
            }
            else ClearLocalRim();
            return;
        }
        var mouth=LocalMouth(target,source);
        if(!mouth.IsFinite()){if(localPublicationBatch>=0)EndLocalPublication(false);else ClearLocalRim();return;}
        var mouthColumn=new Vector2I(Mathf.FloorToInt(mouth.X/64),Mathf.FloorToInt(mouth.Z/64));
        // The extraction scheduler originally sorted by camera position, which
        // can favor a solid approach column over the actual entrance. Advance
        // the mouth's undispatched part without invalidating running jobs.
        if(localPublicationBatch<0&&remaining.ContainsKey(mouthColumn))
            batch.PrioritizePendingColumn(mouthColumn);
        // Request the temporary exposed edges even before the product arrives.
        // Otherwise the full-mouth reservation suppresses the fine terrain
        // between this section and its still-unfinished neighbours.
        var ordered=LocalColumnSet(remaining).OrderBy(column=>column==mouthColumn?0:1)
            .ThenBy(column=>((Vector2)column*64+Vector2.One*32).DistanceSquaredTo(new Vector2(mouth.X,mouth.Z)))
            .ThenBy(column=>column.X).ThenBy(column=>column.Y).ToArray();
        var requested=localRimColumn is {} prior&&remaining.ContainsKey(prior)&&localPublicationBatch>=0?prior:ordered[0];
        RequestLocalRim(terrain,requested);
        if(batch.received.Count==0)return;
        if(localPublicationBatch>=0&&batch.ExtractionComplete)
        {
            // All remaining products are already available. Reuse them in
            // one final successor; the existing full-rim and collision gates
            // still apply, and no completed column is extracted again.
            if(batch.TrySection(remaining,out var cells))
            {
                ClearLocalRim();
                QueueLocalSection(terrain,batch,target.Duplicate(),remaining,cells,mouth,false);
            }
            else EndLocalPublication(true);
            return;
        }
        foreach(var column in ordered)
        {
            // The first partial must actually contain the selected mouth,
            // not merely replace a remote column of solid ground.
            if(localPublicationBatch<0&&remaining.ContainsKey(mouthColumn)&&column!=mouthColumn)return;
            using var added=new D{[column]=true};
            if(!batch.TrySection(added,out var cells))continue;
            var proposed=_surface_columns.Duplicate();proposed[column]=true;
            // Begin hidden mesh and native collision work while the exact
            // rim is still streaming. The commit fence, not this selection,
            // certifies fine support immediately before any visible cut.
            bool rimReady=terrain.HasLocalCaveRimCoverage(proposed,new[]{column});
            // Only the first actual mouth may prepare before its temporary
            // rim is ready. Later partials need actual support; otherwise
            // the final extracted union completes without that boundary.
            if(!rimReady&&(localPublicationBatch>=0||
                !terrain.CanPrepareLocalCaveRim(proposed,new[]{column},_surface_interest)))continue;
            RequestLocalRim(terrain,column);
            QueueLocalSection(terrain,batch,proposed,added.Duplicate(),cells,mouth,true);
            return;
        }
    }
}

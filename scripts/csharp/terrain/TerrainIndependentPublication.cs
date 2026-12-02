using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using Data=PredatorIsle.Terrain.TerrainRingMeshGeometry.Data;
using Patch=PredatorIsle.Terrain.TerrainRingLayout.Patch;
using Plan=PredatorIsle.Terrain.TerrainRingLayout.Plan;
using Cut=PredatorIsle.Terrain.TerrainRingTransitions.Result;
using Cache=PredatorIsle.Terrain.TerrainRingTransitions.Cache;

namespace PredatorIsle.Terrain;

/// <summary>
/// A blocked cave transaction keeps its actual staged node identities. Admit
/// an unrelated cut only when the two resulting ownership/seam deltas can
/// commute exactly. No cave geometry or collision validation is bypassed.
/// </summary>
internal static class TerrainIndependentPublication
{
    internal sealed record Transaction(Plan PublishedPlan,Data[] PublishedSources,Cut PublishedCut,Cache PublishedCache,
        Plan MergedPlan,Data[] MergedSources,Cut MergedCut,Cache MergedCache);

    private static bool Touches(Patch a,Patch b)=>a.Key==b.Key||
        a.OriginX<=b.OriginX+b.Size&&a.OriginX+a.Size>=b.OriginX&&
        a.OriginZ<=b.OriginZ+b.Size&&a.OriginZ+a.Size>=b.OriginZ;

    private static HashSet<Vector3I> Changed(Cut before,Cut after)
    {
        var old=before.Meshes.ToDictionary(d=>d.Patch.Key);
        var changed=new HashSet<Vector3I>();
        foreach(var data in after.Meshes)
        {
            if(!old.Remove(data.Patch.Key,out var prior)||prior.Patch!=data.Patch||
                prior.GeometryFingerprint!=data.GeometryFingerprint)changed.Add(data.Patch.Key);
        }
        changed.UnionWith(old.Keys);return changed;
    }

    internal static Transaction? Prepare(Plan desired,Patch[] ranked,Data[] ready,
        Plan active,Data[] activeSources,Cut activeCut,Cache activeCache,
        Plan parked,Data[] parkedSources,Cut parkedCut,Cache parkedCache,
        IReadOnlyList<HashSet<Patch>> entranceGroups,HashSet<Patch> protectedOwners,
        bool gpuPages,Func<bool>? cancelled=null)
    {
        var parkedChanges=Changed(activeCut,parkedCut);
        var blocked=active.Patches.Concat(parked.Patches).Where(p=>parkedChanges.Contains(p.Key)).Distinct().ToArray();
        // Include every possible local seam neighbor of the blocked change.
        // Actual result identity is checked below as a second, stronger guard.
        var forbidden=ranked.Concat(active.Patches).Concat(parked.Patches)
            .Where(p=>protectedOwners.Contains(p)||blocked.Any(b=>Touches(p,b))).ToHashSet();
        var products=ready.ToDictionary(d=>d.Patch);
        var candidates=products.Keys.Where(p=>!forbidden.Contains(p)).ToHashSet();
        var selected=TerrainLocalPublication.Select(active.Patches,ranked,candidates,cancelled,2,
            entranceGroups:entranceGroups,forbiddenOwners:forbidden);
        if(selected is null)return null;
        var activeRaw=activeSources.ToDictionary(d=>d.Patch);
        var selectedSource=selected.Select(p=>products.TryGetValue(p,out var product)?product:activeRaw[p]).ToArray();
        var selectedPlan=desired with{Patches=selected,Residency=active.Residency};
        var selectedCut=TerrainRingTransitions.Stitch(selectedPlan,selectedSource,cancelled,activeCache,gpuPages);
        var changed=Changed(activeCut,selectedCut);
        if(changed.Count==0||changed.Count>8||changed.Overlaps(parkedChanges)||
            active.Patches.Concat(selected).Any(p=>changed.Contains(p.Key)&&forbidden.Contains(p)))return null;

        // Apply the raw local delta to the parked cut. The actual merged
        // stitch must reproduce every existing staged/visible mesh identity.
        // Import only the independent changed mesh certificates and check
        // the resulting complete cut; never trust the bounding-box proof alone.
        var selectedByKey=selectedSource.ToDictionary(d=>d.Patch.Key);
        var originalByKey=activeSources.ToDictionary(d=>d.Patch.Key);
        var merged=parkedSources.ToDictionary(d=>d.Patch.Key);
        foreach(var old in originalByKey)
            if(!selectedByKey.ContainsKey(old.Key))merged.Remove(old.Key);
        foreach(var item in selectedByKey)
            if(!originalByKey.TryGetValue(item.Key,out var old)||old.Patch!=item.Value.Patch)
                merged[item.Key]=item.Value;
        var mergedSources=merged.Values.OrderBy(d=>d.Patch.Key.Z).ThenBy(d=>d.Patch.Key.Y).ThenBy(d=>d.Patch.Key.X).ToArray();
        var mergedPlan=desired with{Patches=mergedSources.Select(d=>d.Patch).ToArray(),Residency=active.Residency};
        parkedCache.Import(activeCache,changed);
        var mergedCut=TerrainRingTransitions.Stitch(mergedPlan,mergedSources,cancelled,parkedCache,gpuPages);
        var expected=parkedCut.Meshes.ToDictionary(d=>d.Patch.Key);
        foreach(var key in changed)expected.Remove(key);
        foreach(var data in selectedCut.Meshes)
            if(changed.Contains(data.Patch.Key))expected[data.Patch.Key]=data;
        if(mergedCut.Meshes.Length!=expected.Count||mergedCut.Meshes.Any(d=>
            !expected.TryGetValue(d.Patch.Key,out var old)||old.Patch!=d.Patch||
            old.GeometryFingerprint!=d.GeometryFingerprint))return null;
        return new(selectedPlan,selectedSource,selectedCut,activeCache,mergedPlan,mergedSources,mergedCut,parkedCache);
    }
}

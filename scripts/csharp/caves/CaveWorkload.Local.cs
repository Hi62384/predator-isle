using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

public partial class CaveWorkload
{
    internal string LocalOperation {get;private set;}="idle";
    /// <summary>
    /// Compiles the complete finite-influence owners of the immediate movement
    /// neighbourhood. Every retained feature is canonical; no provisional
    /// shape is published while an unrelated geological halo is unfinished.
    /// </summary>
    internal static Vector2I[] AuthoritativeLocalOwners(Vector3I focus,int marginCells)
    {
        if(marginCells is <0 or >2)throw new ArgumentOutOfRangeException(nameof(marginCells));
        var owners=new HashSet<Vector2I>();
        foreach(int z in new[]{-marginCells,0,marginCells})foreach(int x in new[]{-marginCells,0,marginCells})
            foreach(var owner in CaveTraversalPlan.LocalAffectedRegions(focus+new Vector3I(x,0,z)))owners.Add(owner);
        return owners.OrderBy(p=>p.Y).ThenBy(p=>p.X).ToArray();
    }

    internal D BuildAuthoritativeLocalMap(Vector3I focus,int marginCells=2)
    {
        var began=System.Diagnostics.Stopwatch.GetTimestamp();
        var ordered=AuthoritativeLocalOwners(focus,marginCells);var owners=ordered.ToHashSet();
        var regions=new A();var connections=new A();var mouths=new A();var ownerMap=new D();
        foreach(var owner in ordered)
        {
            CaveJobCancellation.Checkpoint();
            LocalOperation="regional plan "+owner;
            var region=network.region(owner);
            // Inactive regions are authoritative solid space. A valid legacy
            // region has no finite-influence proof and must use the full path.
            if(Get(region,"valid",false).AsBool()&&!Get(region,"traversability_first",false).AsBool())
                return new D{["error"]="Local streaming requires a bounded traversable regional plan"};
            ownerMap[owner]=true;regions.Add(region);AppendEntrances(region,mouths);
        }
        LocalOperation="canonical connections";
        foreach(var owner in ordered)
            foreach(var direction in new[]{Vector2I.Right,Vector2I.Down})
                if(owners.Contains(owner+direction))connections.AddRange(network.connections(owner,owner+direction));
        var regionId=new Vector2I(Mathf.FloorToInt(focus.X/24f),Mathf.FloorToInt(focus.Z/24f));
        var map=Stamp(new D{["cell"]=regionId,["regions"]=regions,["connections"]=connections,["entrances"]=new A(),
            ["authoritative_local"]=true,["authoritative_regions"]=ownerMap,["local_focus"]=focus,
            ["local_margin_cells"]=marginCells,
            ["algorithm_revision"]=CaveTraversalPlan.AlgorithmRevision});
        LocalOperation="canonical biome and density compilation";
        if(Registry.Get("enabled").AsBool())map["cave_biome_regions"]=Regions.combine(regions,connections,Registry.Get("fallback_biome_id").AsString());
        if(!use_bundle(map))return new D{["error"]="Authoritative local field compilation failed"};
        LocalOperation="finite cell membership";
        var cells=new A();
        foreach(var raw in field.Get("chunks").AsGodotDictionary().Keys)
        {
            var cell=raw.AsVector3I();
            if(CaveTraversalPlan.LocalAffectedRegions(cell).All(owners.Contains))cells.Add(cell);
        }
        map["cells"]=cells;
        LocalOperation="complete entrance footprints";
        var entrances=map["entrances"].AsGodotArray();
        foreach(var raw in mouths)
        {
            CaveJobCancellation.Checkpoint();
            var entrance=raw.AsGodotDictionary();var columns=exposed_columns(entrance);
            // A complete portal owns every affected column. Never expose the
            // near half of a mouth whose far half needs an unloaded owner.
            bool covered=true;
            foreach(var columnValue in columns.Keys)
            {
                var column=columnValue.AsVector2I();
                if(CaveTraversalPlan.LocalAffectedRegions(new Vector3I(column.X,0,column.Y)).Any(owner=>!owners.Contains(owner)))
                {covered=false;break;}
            }
            if(!covered)continue;
            entrance["columns"]=columns;entrances.Add(entrance);
        }
        map["local_build_ms"]=System.Diagnostics.Stopwatch.GetElapsedTime(began).TotalMilliseconds;
        LocalOperation="complete";
        DiscoveryBytes=TerrainPayloadMemory.Estimate(map);return map;
    }
}

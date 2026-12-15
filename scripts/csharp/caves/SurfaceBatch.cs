using Godot;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using A = Godot.Collections.Array;
using D = Godot.Collections.Dictionary;

namespace PredatorIsle.Caves;

/// <summary>Owns immutable extraction products until a full batch or a locally complete section is consumed.</summary>
public partial class SurfaceBatch : RefCounted
{
    // Batch-scoped immutable numerical terrain records. Active jobs retain the
    // owner through their closures even if this batch is superseded.
    internal CaveEntranceParentSnapshot ParentSnapshot {get;private set;}=new();
    public long id { get; set; }
    public long generation { get; set; }
    public D request { get; set; } = new();
    public A groups { get; set; } = new();
    public int cursor { get; set; }
    public D received { get; set; } = new();
    public string failure { get; set; } = "";
    // Only the live canonical coordinator can take section ownership. Legacy
    // consumers must continue to use the complete batch contract.
    internal bool SectionPublicationOwned {get;private set;}
    internal bool LiveSectionMode {get;private set;}
    internal bool RequiresGroundPreparation=>!LiveSectionMode;
    internal bool ExtractionComplete => failure.Length == 0 && groups.Count > 0 && received.Count == groups.Count;
    private bool trace;
    private long configuredAt;
    private long[] dispatchedAt=System.Array.Empty<long>();
    public bool configure(long batch_id, long revision, D source)
    {
        var columns = source.TryGetValue("columns", out var value) ? value.AsGodotDictionary() : new();
        if (columns.Count == 0 || columns.Count > 64) return false;
        var owned=source.TryGetValue("source_columns",out var subset)?subset.AsGodotDictionary():columns;
        if(owned.Count==0||owned.Count>columns.Count||!owned.Keys.All(columns.ContainsKey))return false;
        id = batch_id; generation = revision; request = source; groups = new(); cursor = 0; received = new(); failure = "";ParentSnapshot=new();SectionPublicationOwned=false;
        var ordered = owned.Keys.Select(key => key.AsVector2I()).OrderBy(key => key.X).ThenBy(key => key.Y).ToArray();
        // For a live canonical upload, the real terrain transaction will
        // clip its current parents. Do not make the closest column wait for
        // unrelated extraction or a redundant all-column ground cut.
        // All other callers retain their original batch and ground contract.
        LiveSectionMode=source.TryGetValue("live_sections",out var live)&&live.AsBool()&&
            source.ContainsKey("bundle")&&source.ContainsKey("source_columns")&&source.ContainsKey("max_parts")&&
            !(source.TryGetValue("provisional",out var forecast)&&forecast.AsBool());
        int maxParts=LiveSectionMode?ordered.Length:source.TryGetValue("max_parts",out var partLimit)
            ?System.Math.Clamp(partLimit.AsInt32(),1,8):4;
        // Live batches are dispatched in group order. Start with columns near
        // the player, while retaining the legacy order for callers that do not
        // opt into granular streaming. Measure distance to each column's
        // footprint, so a player inside a column always gives it priority.
        bool prioritized=source.ContainsKey("max_parts") && source.TryGetValue("focus",out var focusValue) &&
            focusValue.VariantType==Variant.Type.Vector3 && focusValue.AsVector3().IsFinite();
        if(prioritized)
        {
            var focus=source["focus"].AsVector3();
            double Distance(Vector2I column)
            {
                double x=System.Math.Clamp((double)focus.X,(double)column.X*64,((double)column.X+1)*64);
                double z=System.Math.Clamp((double)focus.Z,(double)column.Y*64,((double)column.Y+1)*64);
                return (focus.X-x)*(focus.X-x)+(focus.Z-z)*(focus.Z-z);
            }
            ordered=ordered.OrderBy(Distance).ThenBy(key=>key.X).ThenBy(key=>key.Y).ToArray();
        }
        for (int i = 0; i < System.Math.Min(maxParts, ordered.Length); i++) groups.Add(new D());
        for (int i = 0; i < ordered.Length; i++)
        {
            // Keep extra distant columns out of the first, nearest group.
            int group=prioritized&&i>=groups.Count?groups.Count-1-(i-groups.Count)%groups.Count:i%groups.Count;
            groups[group].AsGodotDictionary()[ordered[i]] = true;
        }
        trace=System.Array.IndexOf(OS.GetCmdlineUserArgs(),"trace")>=0;
        configuredAt=Stopwatch.GetTimestamp();dispatchedAt=new long[groups.Count];
        if(trace)GD.Print($"CAVE_BATCH_CONFIG id={id} generation={generation} columns={columns.Count} owned={owned.Count} parts={groups.Count}");
        return true;
    }
    public bool pending() => failure.Length == 0 && cursor < groups.Count;
    // Only undispatched part indices may move. Once a job owns an index,
    // accept() must keep comparing its result to the original ownership mask.
    internal bool PrioritizePendingColumn(Vector2I column)
    {
        if(!pending())return false;
        for(int i=cursor;i<groups.Count;i++)
        {
            if(!groups[i].AsGodotDictionary().ContainsKey(column))continue;
            if(i!=cursor)
            {
                var next=groups[cursor];groups[cursor]=groups[i];groups[i]=next;
            }
            return true;
        }
        return false;
    }
    public D take()
    {
        if (!pending()) return new();
        int part = cursor++;
        dispatchedAt[part]=Stopwatch.GetTimestamp();
        if(trace)GD.Print($"CAVE_BATCH_DISPATCH id={id} part={part} owned={groups[part].AsGodotDictionary().Count} queue_ms={Stopwatch.GetElapsedTime(configuredAt,dispatchedAt[part]).TotalMilliseconds:F2}");
        return new D { ["batch_id"] = id, ["generation"] = generation, ["part"] = part, ["columns"] = groups[part] };
    }
    public bool accept(long batch_id, long revision, int part, D data)
    {
        if (batch_id != id || revision != generation || part < 0 || part >= groups.Count || received.ContainsKey(part)) return false;
        if (!data.TryGetValue("valid", out var valid) || !valid.AsBool()) { failure = data.TryGetValue("reason", out var reason) ? reason.AsString() : "Surface column extraction failed"; return false; }
        var owned = data.TryGetValue("owned_columns", out var oc) ? oc.AsGodotDictionary() : new();
        var columns = data.TryGetValue("columns", out var c) ? c.AsGodotDictionary() : new();
        if (!owned.RecursiveEqual(groups[part].AsGodotDictionary()) || !columns.RecursiveEqual(request["columns"].AsGodotDictionary())) { failure = "Surface column ownership mismatch"; return false; }
        // Production jobs carry a bundle. In addition to the echoed mask,
        // validate actual returned cell ownership before any terrain cut can
        // consume it. Legacy migration adapters use synthetic cell keys.
        if(request.ContainsKey("bundle"))
        {
            if(part>=cursor||!data.TryGetValue("cells",out var rawCells)||rawCells.VariantType!=Variant.Type.Array)
            {failure="Invalid or undispatched surface column product";return false;}
            var seen=new HashSet<Vector3I>();
            foreach(var rawCell in rawCells.AsGodotArray())
            {
                if(rawCell.VariantType!=Variant.Type.Dictionary)
                {failure="Invalid extracted surface cell";return false;}
                var cell=rawCell.AsGodotDictionary();
                if(!cell.TryGetValue("key",out var rawKey)||rawKey.VariantType!=Variant.Type.Vector3I)
                {failure="Missing extracted surface cell key";return false;}
                var key=rawKey.AsVector3I();
                if(!owned.ContainsKey(new Vector2I(key.X,key.Z))||!seen.Add(key))
                {failure="Extracted cell outside its owned column or duplicate cell";return false;}
            }
        }
        received[part] = data;
        if(trace)
        {
            long now=Stopwatch.GetTimestamp();
            double duration=dispatchedAt[part]==0?0:Stopwatch.GetElapsedTime(dispatchedAt[part],now).TotalMilliseconds;
            GD.Print($"CAVE_BATCH_RECEIVE id={id} part={part} completed={received.Count}/{groups.Count} dispatch_to_collect_ms={duration:F2} total_ms={Stopwatch.GetElapsedTime(configuredAt,now).TotalMilliseconds:F2}");
        }
        return true;
    }
    internal bool BeginSectionPublication()
    {
        if(failure.Length!=0||ExtractionComplete||SectionPublicationOwned||
            !request.ContainsKey("bundle")||!request.ContainsKey("source_columns")||!request.ContainsKey("max_parts")||
            (request.TryGetValue("provisional",out var provisional)&&provisional.AsBool()))return false;
        SectionPublicationOwned=true;return true;
    }

    // A section can contain any complete subset of the immutable owned
    // columns. Never cut on the basis of an echoed mask alone: require each
    // requested column's complete vertical product, material and collision
    // payload, water and frontier records. No full-batch ground cut is used;
    // the live transaction clips the exact current terrain parents instead.
    internal bool TrySection(D selected,out A cells)
    {
        cells=new A();
        if(failure.Length!=0||selected.Count==0||!request.TryGetValue("source_columns",out var source)||
            !selected.Keys.All(source.AsGodotDictionary().ContainsKey))return false;
        var ordered=new List<D>();var covered=new HashSet<Vector2I>();
        var ys=new Dictionary<Vector2I,List<int>>();var ranges=new Dictionary<Vector2I,Vector2I>();var hasGround=new HashSet<Vector2I>();
        foreach(var raw in received.Values)
        {
            var part=raw.AsGodotDictionary();var owned=part["owned_columns"].AsGodotDictionary();
            if(!selected.Keys.Any(owned.ContainsKey))continue;
            if(!part.TryGetValue("surface_y_ranges",out var rawRanges)||rawRanges.VariantType!=Variant.Type.Dictionary)return false;
            var measured=rawRanges.AsGodotDictionary();
            foreach(var rawColumn in selected.Keys)
            {
                if(!owned.ContainsKey(rawColumn))continue;
                if(!measured.TryGetValue(rawColumn,out var range)||range.VariantType!=Variant.Type.Vector2I||
                    !ranges.TryAdd(rawColumn.AsVector2I(),range.AsVector2I()))return false;
            }
            foreach(var item in part["cells"].AsGodotArray())
            {
                var cell=item.AsGodotDictionary();var key=cell["key"].AsVector3I();var column=new Vector2I(key.X,key.Z);
                if(!selected.ContainsKey(column))continue;
                if(!cell.TryGetValue("valid",out var valid)||!valid.AsBool()||
                    !cell.TryGetValue("groups",out var mesh)||mesh.VariantType!=Variant.Type.Dictionary||
                    !cell.TryGetValue("collision_faces",out var faces)||faces.VariantType!=Variant.Type.PackedVector3Array||
                    !cell.TryGetValue("water",out var water)||water.VariantType!=Variant.Type.Dictionary||
                    !cell.TryGetValue("frontiers",out var frontiers)||frontiers.VariantType!=Variant.Type.Dictionary)return false;
                if(!ys.TryGetValue(column,out var levels))ys[column]=levels=new();
                levels.Add(key.Y);covered.Add(column);ordered.Add(cell);
                if(mesh.AsGodotDictionary().Count>0)hasGround.Add(column);
            }
        }
        if(covered.Count!=selected.Count||hasGround.Count!=selected.Count||ranges.Count!=selected.Count)return false;
        foreach(var (column,levels) in ys)
        {
            levels.Sort();var range=ranges[column];
            if(range.X>range.Y||levels[0]!=range.X||levels[^1]!=range.Y||
                (long)levels.Count!=(long)range.Y-range.X+1)return false;
            for(int i=1;i<levels.Count;i++)if((long)levels[i]!=((long)levels[i-1]+1))return false;
        }
        foreach(var cell in ordered.OrderBy(value=>value["key"].AsVector3I().X)
            .ThenBy(value=>value["key"].AsVector3I().Y).ThenBy(value=>value["key"].AsVector3I().Z))cells.Add(cell);
        return true;
    }
    public bool complete() => ExtractionComplete && !SectionPublicationOwned;
    public D assemble()
    {
        D Invalid(string reason) => new() { ["valid"] = false, ["reason"] = reason };
        if (!complete()) return Invalid(failure.Length > 0 ? failure : "Incomplete surface batch");
        long assemblyStart=Stopwatch.GetTimestamp();
        var cells = new List<D>(); var keys = new HashSet<Vector3I>(); var ground = new D();
        for (int i = 0; i < groups.Count; i++)
        {
            var part = received[i].AsGodotDictionary();
            var source = part.TryGetValue("cells", out var value) ? value.AsGodotArray() : new();
            foreach (var item in source)
            {
                var data = item.AsGodotDictionary();
                if (!keys.Add(data["key"].AsVector3I())) return Invalid("Duplicate extracted surface cell");
                cells.Add(data);
            }
            if (i == 0) ground = part.TryGetValue("ground", out var g) ? g.AsGodotDictionary() : new();
        }
        if (RequiresGroundPreparation&&ground.Count == 0) return Invalid("Missing complete original-ground subtraction");
        cells.Sort((a, b) =>
        {
            var ka = a["key"].AsVector3I(); var kb = b["key"].AsVector3I();
            int result = ka.X.CompareTo(kb.X); if (result == 0) result = ka.Y.CompareTo(kb.Y); return result == 0 ? ka.Z.CompareTo(kb.Z) : result;
        });
        var packed = new A(); foreach (var cell in cells) packed.Add(cell);
        if(trace)GD.Print($"CAVE_BATCH_ASSEMBLED id={id} cells={packed.Count} assembly_ms={Stopwatch.GetElapsedTime(assemblyStart).TotalMilliseconds:F2} total_ms={Stopwatch.GetElapsedTime(configuredAt).TotalMilliseconds:F2}");
        return new D { ["valid"] = true, ["cells"] = packed, ["ground"] = ground, ["columns"] = request["columns"].AsGodotDictionary().Duplicate() };
    }
}

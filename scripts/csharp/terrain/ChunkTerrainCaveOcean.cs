using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Terrain;

public partial class ChunkTerrain
{
    // Samples are immutable for a configured world. Keep the previous mask
    // bound while a replacement is sampled, so adding an entrance never clears
    // the already-published exclusions.
    private readonly Dictionary<Vector2I,float[]> oceanCaveSamples=new();
    private HashSet<Vector2I> oceanPublishedCells=new();
    private Dictionary<Vector2I,int> oceanCaveSlots=new();
    internal int LastCaveOceanTilesWritten {get;private set;}
    private bool oceanCaveNeedsRefresh;
    private long oceanCaveRevision;
    internal long CaveOceanRevision=>oceanCaveRevision;
    private D oceanCavePending=new();
    private bool oceanCavePendingReady;
    // Scratch set for the per-frame reconciliation; never transfer it to the
    // published set. Explicit publication keeps its own transactional set.
    private readonly HashSet<Vector2I> oceanReconcileColumns=new();
    private ulong oceanMaskMaterialId;
    private int oceanMaskLookupSize;
    private Image? oceanLand;
    private ImageTexture? oceanLandTexture;
    private Image? oceanLookup;
    private ImageTexture? oceanLookupTexture;

    internal bool CaveCellTouchesOcean(Vector3I key)
        =>(double)key.Y*64<=water_level&&((double)key.Y+1)*64>=water_level;

    internal bool PrepareCaveOceanCellMask(Vector3I key)
        =>!CaveCellTouchesOcean(key)||PrepareCaveOceanMask(new D{[new Vector2I(key.X,key.Z)]=true});

    internal bool HasPublishedCaveOceanCell(Vector3I key)
        =>!CaveCellTouchesOcean(key)||oceanLookupTexture is not null&&
            oceanPublishedCells.Contains(new Vector2I(key.X,key.Z));

    // This data comes from the same configured terrain snapshot as the cave
    // worker. Validate it before sharing it with the main-thread atlas; a
    // rejected payload falls back to the existing synchronous sampler.
    internal bool AcceptCaveOceanSamples(Vector3I key,float[] values,long revision)
    {
        if(!CaveCellTouchesOcean(key))return false;
        return AcceptCaveOceanColumnSamples(new Vector2I(key.X,key.Z),values,revision);
    }

    internal bool AcceptCaveOceanColumnSamples(Vector2I column,float[] values,long revision)
    {
        if(revision!=oceanCaveRevision||values.Length!=64||values.Any(value=>!float.IsFinite(value)))return false;
        if(!oceanCaveSamples.ContainsKey(column))oceanCaveSamples[column]=values;
        return true;
    }

    private void AddLiveCaveOceanColumns(HashSet<Vector2I> cells)
    {
        if(_cave_streamer is null)return;
        using var surfaceKeys=(Godot.Collections.Array)_cave_streamer._surface_columns.Keys;
        foreach(var key in surfaceKeys)cells.Add(key.AsVector2I());
        using var interiorKeys=(Godot.Collections.Array)_cave_streamer._cells.Keys;
        foreach(var raw in interiorKeys)
        {
            var cell=raw.AsVector3I();
            if(CaveCellTouchesOcean(cell))cells.Add(new Vector2I(cell.X,cell.Z));
        }
    }

    private void BindCaveOceanMask(ShaderMaterial material)
    {
        if(oceanLookupTexture is not null&&oceanLandTexture is not null)
        {
            material.SetShaderParameter("cave_ground_height",oceanLandTexture);
            material.SetShaderParameter("cave_ground_lookup",oceanLookupTexture);
        }
        material.SetShaderParameter("cave_ground_lookup_size",oceanMaskLookupSize);
        oceanMaskMaterialId=material.GetInstanceId();
    }

    private void ClearCaveOceanMask(ShaderMaterial material)
    {
        oceanPublishedCells.Clear();oceanCaveSlots.Clear();LastCaveOceanTilesWritten=0;
        oceanLand=null;oceanLandTexture=null;oceanLookup=null;oceanLookupTexture=null;
        oceanMaskLookupSize=0;oceanCaveNeedsRefresh=false;
        // Drop the material's references too, after disabling the lookup.
        material.SetShaderParameter("cave_ground_lookup_size",0);
        material.SetShaderParameter("cave_ground_height",default(Variant));
        material.SetShaderParameter("cave_ground_lookup",default(Variant));
        oceanMaskMaterialId=material.GetInstanceId();
    }

    // Match the shader's unsigned arithmetic exactly, including negative
    // world-cell coordinates. The table contains immutable 64m columns, not
    // a rectangle whose cost grows with the distance between entrances.
    internal static uint CaveOceanHash(Vector2I cell)=>unchecked((uint)cell.X*2376512323u^(uint)cell.Y*2891336453u);
    internal static int[] CaveOceanTable(IReadOnlyList<Vector2I> cells)
    {
        int size=1;while(size<Math.Max(2,cells.Count*2))size*=2;
        while(size<=16384)
        {
            var table=Enumerable.Repeat(-1,size).ToArray();bool fits=true;
            for(int i=0;i<cells.Count&&fits;i++)
            {
                uint hash=CaveOceanHash(cells[i]);int probe=0;
                while(probe<16&&table[(int)((hash+(uint)probe)&(uint)(size-1))]>=0)probe++;
                if(probe==16){fits=false;break;}
                table[(int)((hash+(uint)probe)&(uint)(size-1))]=i;
            }
            if(fits)return table;
            size*=2;
        }
        return Array.Empty<int>();
    }

    private static void SetOceanExclusion(ShaderMaterial material,ImageTexture? height,
        ImageTexture? lookup,int size)
    {
        if(size>0&&height is not null&&lookup is not null)
        {
            material.SetShaderParameter("cave_ground_height",height);
            material.SetShaderParameter("cave_ground_lookup",lookup);
            material.SetShaderParameter("cave_ground_lookup_size",size);
        }
        else
        {
            material.SetShaderParameter("cave_ground_lookup_size",0);
            material.SetShaderParameter("cave_ground_height",default(Variant));
            material.SetShaderParameter("cave_ground_lookup",default(Variant));
        }
    }
    private void PublishOceanExclusion(ShaderMaterial current,ImageTexture? height,ImageTexture? lookup,int size)
    {
        SetOceanExclusion(current,height,lookup,size);
        // Both variants own the same current atlas. The inactive shader
        // must not retain an older, potentially large native texture.
        if(oceanBaseMaterial is not null&&oceanBaseMaterial!=current)
            SetOceanExclusion(oceanBaseMaterial,height,lookup,size);
        if(oceanRefractedMaterial is not null&&oceanRefractedMaterial!=current)
            SetOceanExclusion(oceanRefractedMaterial,height,lookup,size);
        if(oceanFarMaterial is not null&&oceanFarMaterial!=current)
            SetOceanExclusion(oceanFarMaterial,height,lookup,size);
    }

    internal bool PrepareCaveOceanMask(D requested)=>PrepareCaveOceanMask(requested,true);

    // Worker-owned entrance sampling can finish off the main thread while
    // solid terrain is still visible. Actual commit retains its one-column
    // synchronous fallback for missing or invalid samples.
    internal bool TryPublishSampledCaveOceanMask(D requested)=>PrepareCaveOceanMask(requested,false);

    private bool PrepareCaveOceanMask(D requested,bool allowSampling)
    {
        if(authority_only || (_water?.MaterialOverride ?? (_water?.Mesh as PlaneMesh)?.Material) is not ShaderMaterial material)
            return true;
        using var requestedKeys=(Godot.Collections.Array)requested.Keys;
        var cells=new HashSet<Vector2I>(requestedKeys.Select(key=>key.AsVector2I()));
        AddLiveCaveOceanColumns(cells);
        // Retain already-warmed, still-requested masks across interleaved
        // interior publications, without making a local cell wait for an
        // unrelated unsampled entrance or a previous configuration revision.
        using var pendingKeys=(Godot.Collections.Array)oceanCavePending.Keys;
        foreach(var raw in pendingKeys)
        {
            var column=raw.AsVector2I();
            if(oceanPublishedCells.Contains(column)&&oceanCaveSamples.ContainsKey(column))cells.Add(column);
        }
        return PublishCaveOceanMask(cells,material,allowSampling);
    }

    private bool PublishCaveOceanMask(HashSet<Vector2I> cells,ShaderMaterial material,bool allowSampling=true)
    {
        if(cells.Count==0)
        {
            if(oceanPublishedCells.Count>0||oceanMaskLookupSize!=0||oceanMaskMaterialId!=material.GetInstanceId())ClearCaveOceanMask(material);
            return true;
        }
        if(!oceanCaveNeedsRefresh&&oceanPublishedCells.SetEquals(cells)&&oceanLookupTexture is not null&&oceanLandTexture is not null)
        {
            if(oceanMaskMaterialId!=material.GetInstanceId())BindCaveOceanMask(material);
            return true;
        }
        if(oceanMaskMaterialId!=material.GetInstanceId()&&oceanLookupTexture is not null&&oceanLandTexture is not null)
            BindCaveOceanMask(material);
        foreach(var cell in cells.OrderBy(p=>p.X).ThenBy(p=>p.Y))
        {
            if(oceanCaveSamples.ContainsKey(cell))continue;
            if(!allowSampling)return false;
            var values=new float[64];
            for(int z=0;z<8;z++)for(int x=0;x<8;x++)
            {
                double height=_get_height(cell.X*64.0+x*8+4,cell.Y*64.0+z*8+4);
                if(!double.IsFinite(height))return false;
                values[x+z*8]=(float)height;
            }
            oceanCaveSamples[cell]=values;
            // Sample one column per call to avoid an unbounded publication stall.
            return false;
        }
        var ordered=cells.OrderBy(p=>p.X).ThenBy(p=>p.Y).ToArray();
        var table=CaveOceanTable(ordered);
        const int columnsPerRow=32;
        // Retain existing slots so a new or retired column does not force
        // every unaffected height tile to be rewritten. The old bound images
        // remain untouched until both replacement textures are ready.
        var slots=new Dictionary<Vector2I,int>();var used=new HashSet<int>();
        foreach(var cell in ordered)
            if(oceanCaveSlots.TryGetValue(cell,out int existing))
            {slots[cell]=existing;used.Add(existing);}
        int free=0;
        foreach(var cell in ordered)
        {
            if(slots.ContainsKey(cell))continue;
            while(used.Contains(free))free++;
            slots[cell]=free;used.Add(free++);
        }
        int requiredRows=(used.Max()+columnsPerRow)/columnsPerRow;
        int previousRows=oceanLand is null?0:oceanLand.GetHeight()/8;
        int atlasHeight=Math.Max(requiredRows,previousRows)*8;
        if(table.Length==0||atlasHeight>16384)return false;
        // Retirement-only updates change the sparse lookup, not the retained
        // height pixels. Reuse the immutable height texture in that case.
        bool rewriteHeights=oceanCaveNeedsRefresh||oceanLand is null||oceanLandTexture is null||
            ordered.Any(cell=>!oceanPublishedCells.Contains(cell));
        var next=rewriteHeights?Image.CreateEmpty(columnsPerRow*8,atlasHeight,false,Image.Format.Rf):oceanLand!;
        if(rewriteHeights&&oceanLand is not null)
            next.BlitRect(oceanLand,new Rect2I(0,0,oceanLand.GetWidth(),oceanLand.GetHeight()),Vector2I.Zero);
        int written=0;
        foreach(var cell in ordered)
        {
            if(!oceanCaveNeedsRefresh&&oceanLand is not null&&oceanLandTexture is not null&&oceanPublishedCells.Contains(cell))continue;
            int index=slots[cell];var offset=new Vector2I(index%columnsPerRow,index/columnsPerRow)*8;var values=oceanCaveSamples[cell];
            for(int z=0;z<8;z++)for(int x=0;x<8;x++)next.SetPixel(offset.X+x,offset.Y+z,new Color(values[x+z*8],0,0));
            written++;
        }
        var lookup=Image.CreateEmpty(table.Length,1,false,Image.Format.Rgbaf);
        lookup.Fill(Colors.Transparent);
        for(int slot=0;slot<table.Length;slot++)if(table[slot]>=0)
        {
            int index=table[slot];var cell=ordered[index];
            lookup.SetPixel(slot,0,new Color(cell.X,cell.Y,slots[cell],1));
        }
        var texture=rewriteHeights?ImageTexture.CreateFromImage(next):oceanLandTexture!;
        var lookupTexture=ImageTexture.CreateFromImage(lookup);
        // Retire nearby breaker/spray overlays before a new cave mouth
        // can be exposed. The next bounded contour scan excludes its cells.
        InvalidateOceanShoreEffects();
        PublishOceanExclusion(material,texture,lookupTexture,table.Length);
        // Publish all uniforms in this main-thread call before the matching
        // entrance transaction can expose its cut. Do not hand the reusable
        // reconciliation scratch set to the published state.
        oceanLand=next;oceanLandTexture=texture;oceanLookup=lookup;oceanLookupTexture=lookupTexture;
        oceanMaskLookupSize=table.Length;
        BindCaveOceanMask(material);
        oceanPublishedCells=new HashSet<Vector2I>(cells);oceanCaveSlots=slots;LastCaveOceanTilesWritten=written;oceanCaveNeedsRefresh=false;
        foreach(var old in oceanCaveSamples.Keys.Where(key=>!cells.Contains(key)).Take(Math.Max(0,oceanCaveSamples.Count-256)).ToArray())
            oceanCaveSamples.Remove(old);
        return true;
    }

    internal void RequestCaveOceanMask(D columns)
    {
        if(oceanCavePending.RecursiveEqual(columns))return;
        oceanCavePending=columns.Duplicate();oceanCavePendingReady=false;
    }

    internal void UpdateCaveOceanMask()
    {
        if(_cave_streamer is null||authority_only||(_water?.MaterialOverride ?? (_water?.Mesh as PlaneMesh)?.Material) is not ShaderMaterial material)return;
        // The previous ready flag only described the last requested mask.
        // It did not detect cells retired while other mouths stayed resident,
        // or masks replaced by an interleaved interior publication.
        var cells=oceanReconcileColumns;cells.Clear();
        AddLiveCaveOceanColumns(cells);
        using var pendingKeys=(Godot.Collections.Array)oceanCavePending.Keys;
        foreach(var key in pendingKeys)cells.Add(key.AsVector2I());
        if(oceanCavePendingReady&&!oceanCaveNeedsRefresh&&oceanMaskMaterialId==material.GetInstanceId()&&
            oceanPublishedCells.SetEquals(cells)&&(cells.Count>0?oceanLookupTexture is not null&&oceanLandTexture is not null:oceanMaskLookupSize==0))return;
        // Prewarm one missing sample column per call, preserving the previous
        // bound mask until the whole requested replacement is actually ready.
        oceanCavePendingReady=PublishCaveOceanMask(cells,material,
            allowSampling:!_cave_streamer.PreparingEntranceOceanSamples(oceanCavePending));
    }
}

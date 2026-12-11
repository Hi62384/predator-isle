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

    private bool HasPublishedOceanCaveCells()
    {
        if(_cave_streamer is null)return false;
        foreach(var key in _cave_streamer._cells.Keys)
            if(CaveCellTouchesOcean(key.AsVector3I()))return true;
        return false;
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
        if(authority_only || _water?.Mesh is not PlaneMesh plane || plane.Material is not ShaderMaterial material)
            return true;
        var cells=new HashSet<Vector2I>(requested.Keys.Select(key=>key.AsVector2I()));
        // Keep exclusions for existing mouths until their replacement has
        // actually committed, even for disjoint publication transactions.
        if(_cave_streamer is not null)
        {
            foreach(var key in _cave_streamer._surface_columns.Keys)cells.Add(key.AsVector2I());
            // An ordinary cave cell can expose the global ocean far from any
            // entrance. Retain each already-published sea-level column while
            // preparing the new cell's exclusion.
            foreach(var key in _cave_streamer._cells.Keys)
            {
                var cell=key.AsVector3I();
                if(CaveCellTouchesOcean(cell))cells.Add(new Vector2I(cell.X,cell.Z));
            }
        }
        if(cells.Count==0)return true;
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
        if(!oceanCaveNeedsRefresh&&oceanPublishedCells.SetEquals(cells))return true;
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
        var next=Image.CreateEmpty(columnsPerRow*8,atlasHeight,false,Image.Format.Rf);
        if(oceanLand is not null)
            next.BlitRect(oceanLand,new Rect2I(0,0,oceanLand.GetWidth(),oceanLand.GetHeight()),Vector2I.Zero);
        int written=0;
        foreach(var cell in ordered)
        {
            if(!oceanCaveNeedsRefresh&&oceanPublishedCells.Contains(cell))continue;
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
        var texture=ImageTexture.CreateFromImage(next);
        var lookupTexture=ImageTexture.CreateFromImage(lookup);
        // Retire nearby breaker/spray overlays before a new cave mouth
        // can be exposed. The next bounded contour scan excludes its cells.
        InvalidateOceanShoreEffects();
        PublishOceanExclusion(material,texture,lookupTexture,table.Length);
        // Publish all uniforms in this main-thread call before the matching
        // entrance transaction can expose its cut.
        oceanLand=next;oceanLandTexture=texture;oceanLookup=lookup;oceanLookupTexture=lookupTexture;
        oceanPublishedCells=cells;oceanCaveSlots=slots;LastCaveOceanTilesWritten=written;oceanCaveNeedsRefresh=false;
        foreach(var old in oceanCaveSamples.Keys.Where(key=>!cells.Contains(key)).Take(Math.Max(0,oceanCaveSamples.Count-256)).ToArray())
            oceanCaveSamples.Remove(old);
        return true;
    }

    internal void RequestCaveOceanMask(D columns)
    {
        if(oceanCavePending.RecursiveEqual(columns))return;
        oceanCavePending=columns.Duplicate();oceanCavePendingReady=false;
    }

    private void UpdateCaveOceanMask()
    {
        if(_cave_streamer is null)return;
        if(oceanCavePending.Count>0&&!oceanCavePendingReady)
            oceanCavePendingReady=_cave_streamer.PreparingEntranceOceanSamples(oceanCavePending)
                ?TryPublishSampledCaveOceanMask(oceanCavePending)
                :PrepareCaveOceanMask(oceanCavePending);
        if(_cave_streamer._surface_columns.Count!=0||HasPublishedOceanCaveCells())
        {
            if(oceanCaveNeedsRefresh)PrepareCaveOceanMask(_cave_streamer._surface_columns);
            return;
        }
        if(oceanCavePending.Count>0||oceanPublishedCells.Count==0)return;
        if(_water?.Mesh is PlaneMesh plane&&plane.Material is ShaderMaterial material)
            PublishOceanExclusion(material,null,null,0);
        InvalidateOceanShoreEffects();
        oceanPublishedCells.Clear();oceanCaveSlots.Clear();LastCaveOceanTilesWritten=0;oceanLand=null;oceanLandTexture=null;oceanLookup=null;oceanLookupTexture=null;
    }
}

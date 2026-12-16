using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using A=Godot.Collections.Array;

namespace PredatorIsle.Terrain;

public partial class ChunkTerrain
{
    // Ready finest meshes can be displayed while the wider collision/LOD transaction
    // is still assembling. The shared mask clips only their footprints from coarse ground.
    private sealed class FlightTile(MeshInstance3D node,TerrainRingMeshGeometry.Data source)
    {
        public MeshInstance3D Node {get;}=node;
        public TerrainRingMeshGeometry.Data Source {get;}=source;
        public Vector3[] DrawVertices {get;set;}=Array.Empty<Vector3>();
        public TerrainRingMeshGeometry.Data?[] Neighbors {get;}=new TerrainRingMeshGeometry.Data?[4];
    }
    private readonly Dictionary<Vector2I,FlightTile> flightNodes=new();
    private const int FineCoverageSize=8;
    internal const int FineRimRadius=4;
    // Generate a little farther ahead than the 8x8 display mask permits.
    // The existing alias checks still limit what can actually be drawn.
    internal const int FineRimPrefetchRadius=6;
    private Dictionary<Vector3I,TerrainRingMeshGeometry.Data> committedRender=new();
    private Image? flightMask;
    private ImageTexture? flightTexture;
    private long flightRevision=-1;
    private void InitializeFlightMask()
    {
        if(flightMask!=null)return;
        flightMask=Image.CreateEmpty(FineCoverageSize,FineCoverageSize,false,Image.Format.Rgbaf);
        flightMask.Fill(Colors.Transparent);
        middleMask=Image.CreateEmpty(MiddleMaskSize,MiddleMaskSize,false,Image.Format.Rgbaf);
        middleMask.Fill(Colors.Transparent);middleTexture=ImageTexture.CreateFromImage(middleMask);
        flightTexture=ImageTexture.CreateFromImage(flightMask);
        if(_swamp_water_material is not null)
        {
            _swamp_water_material.SetShaderParameter("flight_cell_size",chunk_size);
            _swamp_water_material.SetShaderParameter("flight_coverage",flightTexture);
            _swamp_water_material.SetShaderParameter("middle_coverage",middleTexture);
        }
    }
    private bool CaveOwnsTerrainCell(Vector2I cell,bool requireDraw=false)
    {
        if(_cave_streamer?._surface_transaction is not { committed:true } cut || ringLayout is null)
            return false;
        double size=ringLayout.BaseSize;
        if(size>64 || 64%size!=0)return false;
        var column=new Vector2I((int)Math.Floor((cell.X+.5)*size/64),
            (int)Math.Floor((cell.Y+.5)*size/64));
        return cut.columns.ContainsKey(column) && (!requireDraw || drawnCaveColumns.Contains(column));
    }

    internal bool HasVisibleNearDetail(Vector2I cell) =>
        CaveOwnsTerrainCell(cell,requireDraw:true) || HasVisibleFineCell(cell);

    internal bool HasCavePreviewOverlap =>
        flightNodes.Keys.Any(cell => CaveOwnsTerrainCell(cell));

    // A portal can be published against temporary flight/middle coverage
    // before the complete surrounding partition is ready. Do not retire the
    // last displayed terrain alongside an exposed portal edge merely because
    // the camera crossed a preview interest boundary.
    private bool CaveRimNeedsFallback(Vector2I cell)
    {
        if(_cave_streamer is not {} stream || ringLayout is null)return false;
        // Ordinary flight with no published cave or requested rim cannot
        // need this fallback. Avoid all owner and native dictionary probes.
        var prepared=stream.PreparedEntranceRimColumns??stream._detail_columns;
        if(stream._surface_transaction is not {committed:true}&&stream.PendingRimColumns.Count==0&&prepared.Count==0)return false;
        if(CaveOwnsTerrainCell(cell))return false;
        // A coarse committed owner is coverage, but it is not equivalent to
        // the fine preview at a portal edge. Retire that preview only after a
        // level-zero owner replaces it; otherwise the cave can suddenly be
        // fitted to an 800 m surface while the player crosses the opening.
        var owner=CommittedSurface(cell);
        if(owner is not null&&owner.Patch.Key.Z==0)return false;
        if(stream.NeedsLocalRimCell(cell)||foregroundEntranceRimPreviews.Contains(cell))return true;
        bool BordersColumns(Godot.Collections.Dictionary columns)
        {
            double size=ringLayout.BaseSize;
            if(columns.Count==0||size>64||64%size!=0)return false;
            Vector2I Column(Vector2I candidate)=>new((int)Math.Floor((candidate.X+.5)*size/64),
                (int)Math.Floor((candidate.Y+.5)*size/64));
            if(columns.ContainsKey(Column(cell)))return false;
            foreach(var side in FlightSides)if(columns.ContainsKey(Column(cell+side)))return true;
            return false;
        }
        foreach(var side in FlightSides)if(CaveOwnsTerrainCell(cell+side))return true;
        return BordersColumns(prepared)||BordersColumns(stream.PendingRimColumns);
    }
    private bool CaveRimNeedsMiddleFallback(Vector3I key,int span)
    {
        if(_cave_streamer?._surface_transaction is not { committed:true })return false;
        for(int z=0;z<span;z++)for(int x=0;x<span;x++)
            if(CaveRimNeedsFallback(new Vector2I(key.X*span+x,key.Y*span+z)))return true;
        return false;
    }

    // Ready flight tiles can extend beyond the immediate 3x3 camera window
    // during a sprint. Use those already-built tiles at an exposed cave rim
    // before falling back to a much coarser committed surface. The existing
    // wrapped-mask alias check still decides whether each tile can be drawn.
    internal static IEnumerable<Vector2I> NearbyCaveRimCells(Godot.Collections.Dictionary columns,
        float size,Vector2I center,Vector2I ahead)
    {
        if(size<=0||size>64||64%size!=0)yield break;
        int span=(int)(64/size);
        var cells=new HashSet<Vector2I>();
        foreach(var raw in columns.Keys)
        {
            var column=raw.AsVector2I();
            foreach(var side in FlightSides)
            {
                if(columns.ContainsKey(column+side))continue;
                for(int i=0;i<span;i++)
                {
                    var cell=new Vector2I(column.X*span+(side.X<0?-1:side.X>0?span:i),
                        column.Y*span+(side.Y<0?-1:side.Y>0?span:i));
                    int cameraDistance=Math.Max(Math.Abs(cell.X-center.X),Math.Abs(cell.Y-center.Y));
                    int aheadDistance=Math.Max(Math.Abs(cell.X-ahead.X),Math.Abs(cell.Y-ahead.Y));
                    if(Math.Min(cameraDistance,aheadDistance)<=FineRimRadius)cells.Add(cell);
                }
            }
        }
        foreach(var cell in cells.OrderBy(cell=>Math.Min(
            Math.Max(Math.Abs(cell.X-center.X),Math.Abs(cell.Y-center.Y)),
            Math.Max(Math.Abs(cell.X-ahead.X),Math.Abs(cell.Y-ahead.Y))))
            .ThenBy(cell=>cell.Y).ThenBy(cell=>cell.X))yield return cell;
    }

    internal bool HasVisibleFineCell(Vector2I cell)
    {
        if(_active_chunks.TryGetValue(new Vector3I(cell.X,cell.Y,0),out var value))
        {
            var owner=value.As<MeshInstance3D>();
            var draw=owner.GetNodeOrNull<MeshInstance3D>("TerrainGrid");
            if(draw?.Mesh!=null && draw.IsVisibleInTree() || owner.Layers!=0 && owner.Mesh!=null && owner.IsVisibleInTree())return true;
        }
        return flightNodes.TryGetValue(cell,out var tile)&&tile.Node.Mesh!=null&&tile.Node.IsVisibleInTree();
    }
    private (Vector2I Center,Vector2I Ahead,long Product,long Revision,object Render,bool Teleport,
        object? CaveCut,object? CaveDetail,bool Awaiting,bool CollisionEnabled,long LocalRimRevision)? lastPreviewState;
    private bool previewNeedsRetry;
    private long previewIdleSkips,previewRebuilds;
    private TerrainFlightPhysics? flightPhysics;
    private bool HasPendingFlightPreview=>previewNeedsRetry||
        ringStream is not null&&lastPreviewState?.Product!=ringStream.FlightProductRevision;
    private void UpdateFlightSurface(Vector3 point,bool allowAdditions=true)
    {
        if(flightMask is null || ringStream is null)return;
        var center=world_to_chunk(point);
        var ahead=ringStream.FlightFocus;
        bool settled=ringStream.IsCoverageComplete&&!ringStream.HasFlightInterest;
        bool CanonicalSatisfies(Vector2I cell)=>settled&&CommittedCell(cell.X,cell.Y)&&
            (!terrain_collision_enabled||CommittedPhysicalGround(cell));
        var state=(center,ahead,ringStream.FlightProductRevision,ringSourceRevision,(object)committedRender,_teleport_pending,
            (object?)_cave_streamer?._surface_transaction,(object?)_cave_streamer?._detail_columns,_cave_streamer?.AwaitingLocalMap==true,terrain_collision_enabled,_cave_streamer?.LocalRimRevision??0L);
        if(lastPreviewState==state&&!previewNeedsRetry){previewIdleSkips++;return;}
        var phaseStarted=BeginRingTiming();
        bool caveSeamChanged=lastPreviewState?.CaveCut!=state.Item7 ||
            state.Item7!=null && !ReferenceEquals(lastPreviewState?.Render,state.Item5);
        lastPreviewState=state;previewNeedsRetry=false;
        var caves=CaveStreams().ToArray();
        bool changed=false,coverageChanged=false;
        foreach(var cell in flightNodes.Keys.ToArray())
        {
            var key=new Vector3I(cell.X,cell.Y,0);
            if((!CanonicalSatisfies(cell)||CaveRimNeedsFallback(cell))&&flightRevision==ringSourceRevision && !_teleport_pending && !_active_chunks.ContainsKey(key) &&
               !CaveOwnsTerrainCell(cell) &&
               (CaveRimNeedsFallback(cell) ||
                ((Math.Max(Math.Abs(cell.X-center.X),Math.Abs(cell.Y-center.Y))<=1 ||
                 Math.Max(Math.Abs(cell.X-ahead.X),Math.Abs(cell.Y-ahead.Y))<=1 ||
                 Math.Max(Math.Abs(cell.X-center.X),Math.Abs(cell.Y-center.Y))<=2 && !CommittedCell(cell.X,cell.Y)) &&
                 !caves.Any(c=>c.DeferFinePreview(key)))))continue;
            var node=flightNodes[cell].Node;TerrainCollision.DetachFlightGround(node);
            node.Hide();node.QueueFree();flightNodes.Remove(cell);
            SetFlightCell(cell,false);changed=coverageChanged=true;
        }
        flightRevision=ringSourceRevision;
        flightPhysics??=new TerrainFlightPhysics(this);
        flightPhysics.Update(center,ahead,ringSourceRevision,terrain_collision_enabled&&!_teleport_pending,
            cell=>!CommittedPhysicalGround(cell)&&!CaveOwnsTerrainCell(cell)&&
                !caves.Any(c=>c.DeferFinePreview(new Vector3I(cell.X,cell.Y,0))),
            cell=>ringStream.ReadyFine(cell) is {PreparedGroundShape:{} shape} data
                ?new TerrainFlightPhysics.Ground(new Vector3((float)data.Patch.OriginX,0,(float)data.Patch.OriginZ),shape,data.GroundRevision):null);
        int addedFine=0;
        if(!_teleport_pending)
        {
            // Upload the tile under the camera and one ahead before side
            // tiles, so ready detail is visible before the next crossing.
            var candidates=new List<Vector2I>{center,ahead};
            candidates.AddRange(foregroundEntranceRimPreviews.OrderBy(cell=>cell.DistanceSquaredTo(center))
                .ThenBy(cell=>cell.Y).ThenBy(cell=>cell.X));
            // A coarse owner can differ sharply from an already-visible cave
            // border. Publish its ready fine rim before unrelated side tiles;
            // the immediate player footprint above remains first.
            if(_cave_streamer?._surface_transaction is {committed:true} caveCut)
                candidates.AddRange(NearbyCaveRimCells(caveCut.columns,(float)ringLayout!.BaseSize,center,ahead));
            if(_cave_streamer?.PendingRimColumns is {Count:>0} pendingColumns)
                candidates.AddRange(NearbyCaveRimCells(pendingColumns,(float)ringLayout!.BaseSize,center,ahead));
            if(_cave_streamer is {} localStream)
                candidates.AddRange(localStream.LocalRimCells.Where(cell=>Math.Min(
                    Math.Max(Math.Abs(cell.X-center.X),Math.Abs(cell.Y-center.Y)),
                    Math.Max(Math.Abs(cell.X-ahead.X),Math.Abs(cell.Y-ahead.Y)))<=FineRimRadius)
                    .OrderBy(cell=>(cell-center).LengthSquared()));
            for(int dz=-1;dz<=1;dz++)
            for(int dx=-1;dx<=1;dx++)
                if(dx!=0 || dz!=0)candidates.Add(center+new Vector2I(dx,dz));
            for(int dz=-1;dz<=1;dz++)
            for(int dx=-1;dx<=1;dx++)
                if(dx!=0 || dz!=0)candidates.Add(ahead+new Vector2I(dx,dz));
            foreach(var cell in candidates.Distinct())
            {
                var key=new Vector3I(cell.X,cell.Y,0);
                if(flightNodes.ContainsKey(cell)||_active_chunks.ContainsKey(key)||CaveOwnsTerrainCell(cell)||
                   (CanonicalSatisfies(cell)&&!CaveRimNeedsFallback(cell)))continue;
                // Existing coarse terrain normally supplies collision until the
                // stitched cut commits. Under sustained fast travel a preview
                // can overtake that physical footprint; its already prepared
                // exact ground supplies only the otherwise uncovered cells.
                if (CommittedPhysicalGround(cell) &&
                    ringStream.Requested?.Owner((cell.X + .5) * chunk_size, (cell.Y + .5) * chunk_size)?.Key != key &&
                    !CaveRimNeedsFallback(cell))continue;
                // Retained rim support can be outside the regular fine window;
                // never alias its wrapped coverage-mask texel with a new tile.
                if(flightNodes.Keys.Any(other=>(other.X&(FineCoverageSize-1))==(cell.X&(FineCoverageSize-1))&&
                    (other.Y&(FineCoverageSize-1))==(cell.Y&(FineCoverageSize-1))))continue;
                var data=ringStream.ReadyFine(cell);
                // A future cave reservation is not yet the published owner.
                // If this cell borders the current cut, retain exact ground
                // until that future cut actually takes ownership. Deferring it
                // here left a ready fine rim hidden behind a morphed coarse
                // terrain edge for the duration of entrance streaming.
                if(data is null||(!CaveRimNeedsFallback(cell)&&caves.Any(c=>c.DeferFinePreview(key))))continue;
                if(!allowAdditions){previewNeedsRetry=true;break;}
                var node=new MeshInstance3D{Position=new Vector3((float)data.Patch.OriginX,0,(float)data.Patch.OriginZ),
                    CastShadow=terrain_shadows?GeometryInstance3D.ShadowCastingSetting.On:GeometryInstance3D.ShadowCastingSetting.Off};
                node.SetMeta("terrain_streaming_role","fine_preview");AddChild(node);AddFlightWater(node,data);flightNodes.Add(cell,new FlightTile(node,data));SetFlightCell(cell,true);
                changed=coverageChanged=true;
                if(++addedFine>=1){previewNeedsRetry=true;break;}
            }
        }
        phaseStarted=RecordRingTiming("preview_fine_interest",phaseStarted);
        bool middleChanged=UpdateMiddleSurface(center,allowAdditions);
        phaseStarted=RecordRingTiming("preview_middle",phaseStarted);
        foreach(var pair in flightNodes)
        {
            var tileStage=BeginRingTiming();
            var cell=pair.Key;
            var tile=pair.Value;
            var node=tile.Node;
            var data=tile.Source;
            TerrainCollision.SetFlightGround(node,data.PreparedGroundShape,
                terrain_collision_enabled&&!CommittedPhysicalGround(cell)&&!flightPhysics.Contains(cell));
            tileStage=RecordRingTiming("preview_ground_toggle",tileStage);
            bool rebuild=node.Mesh is null;
            // This classification is identical for all four sides. Evaluate
            // it once per tile; cave ownership crosses a Godot dictionary and
            // this loop runs while the player is streaming terrain.
            bool nearCave=_cave_streamer?.NeedsLocalRimCell(cell)==true||CaveOwnsTerrainCell(cell)||FlightSides.Any(side=>CaveOwnsTerrainCell(cell+side));
            for(int side=0;side<4;side++)
            {
                var neighbor=cell+FlightSides[side];
                // Use the surface actually drawn on this side. At a coarse tile
                // corner each edge can have a different neighbor.
                // Cave rims use canonical ground heights. Morphing a nearby
                // fine preview onto a distant coarse owner can drag that rim
                // by tens of metres; the preview seam mesh already bridges
                // the boundary to the coarse owner without changing its rim.
                var ground=nearCave||flightNodes.ContainsKey(neighbor)?null:SurfaceAt(neighbor)?.Data;
                if(!ReferenceEquals(tile.Neighbors[side],ground))rebuild=true;
                tile.Neighbors[side]=ground;
            }
            tileStage=RecordRingTiming("preview_neighbor_search",tileStage);
            if(!rebuild)continue;
            using var arrays=data.Arrays.Duplicate();
            var fittedVertices=data.Products is {} products?(Vector3[])products.Vertices.Clone():arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var fittedNormals=data.Products is {} normals?(Vector3[])normals.Normals.Clone():arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            for(int side=0;side<4;side++)
                if(tile.Neighbors[side] is {} ground)MatchFlightEdges(fittedVertices,fittedNormals,data,ground,side);
            arrays[(int)Mesh.ArrayType.Vertex]=fittedVertices;arrays[(int)Mesh.ArrayType.Normal]=fittedNormals;
            tileStage=RecordRingTiming("preview_edge_fit",tileStage);
            if(node.Mesh is null)
            {
                node.Mesh=UploadRing(data,arrays,groundOnly:true);
            }
            else
            {
                // The biome textures are immutable. An exposed edge changing height
                // only requires a replacement vertex buffer and the existing material.
                var mesh=new ArrayMesh();
                mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays,flags:TerrainGpuGrids.ControlFlags);
                mesh.SurfaceSetMaterial(0,node.Mesh.SurfaceGetMaterial(0));
                node.Mesh=mesh;
            }
            tile.DrawVertices=fittedVertices;
            RecordRingTiming("preview_mesh_upload",tileStage);
            changed=true;

        }
        phaseStarted=RecordRingTiming("preview_fine_mesh_collision",phaseStarted);
        if(ringMeasureThreadCpu)BeginPreviewSeamDiagnostic(phaseStarted,coverageChanged,changed,middleChanged,caveSeamChanged);
        if(coverageChanged)flightTexture!.Update(flightMask);
        if(ringMeasureThreadCpu)CapturePreviewSeamDiagnosticPhase("coverage_texture");
        if(changed || middleChanged || caveSeamChanged){previewRebuilds++;UpdatePreviewSeams();}
        if(ringMeasureThreadCpu)CapturePreviewSeamDiagnosticPhase("cleanup");
        RecordRingTiming("preview_seams",phaseStarted);
    }
    private Image? middleMask;
    // Five retained ring-3 tiles span at most 125 fine cells per axis.
    private const int MiddleMaskSize=128;
    private readonly Color[] middleCoverage=new Color[MiddleMaskSize*MiddleMaskSize];
    private readonly Color[] uploadedMiddleCoverage=new Color[MiddleMaskSize*MiddleMaskSize];
    private static int MiddleIndex(int x,int z)=>(x&(MiddleMaskSize-1))+(z&(MiddleMaskSize-1))*MiddleMaskSize;
    private Color MiddlePixel(int x,int z)=>middleCoverage[MiddleIndex(x,z)];
    private ImageTexture? middleTexture;
    private readonly Dictionary<Vector3I,MeshInstance3D> middleNodes=new();
    internal readonly HashSet<Vector3I> VisibleMiddle=new();
    private (Vector2I Near,Vector2I Middle,long Revision,object Render,bool Teleport,object? CaveCut,bool Settled)? middleState;

    private readonly Dictionary<Vector2I,TerrainRingMeshGeometry.Data?> committedCellOwners=new();
    private object? committedCellOwnerRevision;
    private TerrainRingMeshGeometry.Data? CommittedSurface(Vector2I cell)
    {
        // Middle coverage, fitted edges and cave seams repeatedly ask who
        // owns the same base cell. A published cut is immutable; invalidate
        // on replacement, and cap memory even during prolonged flight.
        if(!ReferenceEquals(committedCellOwnerRevision,committedRender))
        {
            committedCellOwnerRevision=committedRender;
            committedCellOwners.Clear();
        }
        if(committedCellOwners.TryGetValue(cell,out var owner))return owner;
        double baseSize=ringLayout!.BaseSize;
        double x=(cell.X+.5)*baseSize,z=(cell.Y+.5)*baseSize,span=baseSize;
        for(int level=0;level<=ringLayout.OuterRings;level++,span*=TerrainRingLayout.Nesting)
        {
            var key=new Vector3I((int)Math.Floor(x/span),(int)Math.Floor(z/span),level);
            if(committedRender.TryGetValue(key,out var data)&&data.Patch.Contains(x,z)){owner=data;break;}
        }
        if(committedCellOwners.Count>=4096)committedCellOwners.Clear();
        committedCellOwners[cell]=owner;
        return owner;
    }
    private bool CommittedCell(int x,int z)
    {
        return CommittedSurface(new Vector2I(x,z)) is not null;
    }
    private bool CommittedPhysicalGround(Vector2I cell)
    {
        var source=CommittedSurface(cell);
        if(source is null||source.Patch.Key.Z>1||!_active_chunks.TryGetValue(source.Patch.Key,out var value))return false;
        var owner=value.As<MeshInstance3D>();
        var body=owner.GetNodeOrNull<StaticBody3D>("NearTerrainCollision");
        var ground=body?.GetNodeOrNull<CollisionShape3D>("Heightfield");
        return body is not null&&(body.CollisionLayer&1)!=0&&ground is not null&&!ground.Disabled&&ground.Shape is not null;
    }
    private void ReleaseFlightReferences()
    {
        flightPhysics?.Dispose();flightPhysics=null;
        ReleaseCaveBorderReferences();
        foreach(var tile in flightNodes.Values)
        {
            if(!GodotObject.IsInstanceValid(tile.Node))continue;
            TerrainCollision.DetachFlightGround(tile.Node);
        }
        flightNodes.Clear();middleNodes.Clear();middleSources.Clear();middleDraw.Clear();middleNeighbors.Clear();middleMasks.Clear();middleIndices.Clear();
        committedCellOwners.Clear();committedCellOwnerRevision=null;committedRender.Clear();
        ringCollisionNodes=Array.Empty<MeshInstance3D>();ringUploading=null;ringIndependent=null;
        ringIndependentStaged.Clear();ringIndependentNext=new();ringIndependentIndex=0;
        lastPreviewState=null;middleState=null;
    }
    internal Godot.Collections.Dictionary GroundPublicationState(Vector2I cell)
    {
        var source=CommittedSurface(cell);
        flightNodes.TryGetValue(cell,out var preview);
        var body=preview?.Node.GetNodeOrNull<StaticBody3D>("FlightGroundCollision");
        return new()
        {
            ["committed_level"]=source?.Patch.Key.Z??-1,["committed_physical"]=CommittedPhysicalGround(cell),
            ["fine_preview"]=preview is not null,["fine_ready"]=ringStream?.ReadyFine(cell) is not null,
            ["fine_work"]=ringStream?.FineWorkState(cell)??new Godot.Collections.Dictionary(),
            ["preview_layer"]=body?.CollisionLayer??0,["cave_owns"]=CaveOwnsTerrainCell(cell),
            ["rim_needed"]=CaveRimNeedsFallback(cell),["local_rim_needed"]=_cave_streamer?.NeedsLocalRimCell(cell)==true,["preview_retry"]=previewNeedsRetry,
            ["mask_alias"]=flightNodes.Keys.Any(other=>(other.X&(FineCoverageSize-1))==(cell.X&(FineCoverageSize-1))&&
                (other.Y&(FineCoverageSize-1))==(cell.Y&(FineCoverageSize-1))),
            ["flight_center"]=lastPreviewState?.Center??Vector2I.Zero,
            ["flight_ahead"]=lastPreviewState?.Ahead??Vector2I.Zero,
            ["ready_physical_support"]=flightPhysics?.Contains(cell)==true,
            ["cave_deferred"]=CaveStreams().Any(stream=>stream.DeferFinePreview(new Vector3I(cell.X,cell.Y,0)))
        };
    }
    private bool NeedsMiddleFallback(Vector3I key,int span)
    {
        for(int z=0;z<span;z++)
        for(int x=0;x<span;x++)
        {
            var owner=CommittedSurface(new Vector2I(key.X*span+x,key.Y*span+z));
            if(owner is null||owner.Patch.Key.Z>key.Z)return true;
        }
        return false;
    }

    // No draw contribution remains when canonical or cave terrain already
    // owns every base cell at equal or higher detail.
    private bool MiddlePreviewHasOwnedCell(Vector3I key,int span)
    {
        for(int z=0;z<span;z++)for(int x=0;x<span;x++)
        {
            var cell=new Vector2I(key.X*span+x,key.Y*span+z);
            if(CaveOwnsTerrainCell(cell))continue;
            var owner=CommittedSurface(cell);
            if(owner is null||owner.Patch.Key.Z>key.Z)return true;
        }
        return false;
    }

    private bool UpdateMiddleSurface(Vector2I center,bool allowAdditions)
    {
        var middleStage=BeginRingTiming();
        var near=(Vector2I)(((Vector2)center)/5).Floor();
        var middle=(Vector2I)(((Vector2)center)/25).Floor();
        bool settled=ringStream is {IsCoverageComplete:true,HasFlightInterest:false};
        var state=(near,middle,ringSourceRevision,(object)committedRender,_teleport_pending,(object?)_cave_streamer?._surface_transaction,settled);
        bool changed=middleState is not {} prior || prior.Revision!=ringSourceRevision ||
            !ReferenceEquals(prior.Render,committedRender) || prior.Teleport!=_teleport_pending ||
            !ReferenceEquals(prior.CaveCut,state.Item6)||prior.Settled!=settled;
        if(middleState!=state)foreach(var (key,node) in middleNodes.ToArray())
        {
            int factor=key.Z==1?5:25;
            var pivot=key.Z==1?near:middle;
            if(!_teleport_pending && middleState?.Revision==ringSourceRevision &&
               (CaveRimNeedsMiddleFallback(key,factor) ||
                Math.Max(Math.Abs(key.X-pivot.X),Math.Abs(key.Y-pivot.Y))<=2 &&
                MiddlePreviewHasOwnedCell(key,factor)&&
                (!settled&&(Math.Abs(key.X-pivot.X)<=1 && Math.Abs(key.Y-pivot.Y)<=1) || NeedsMiddleFallback(key,factor))))continue;
            node.Hide();node.QueueFree();middleNodes.Remove(key);middleSources.Remove(key);middleDraw.Remove(key);middleNeighbors.Remove(key);middleMasks.Remove(key);middleIndices.Remove(key);changed=true;
        }
        bool added=false;
        for(int radius=0;radius<=1&&!added&&!_teleport_pending;radius++)
        for(int level=1;level<=Math.Min(2,ringLayout!.OuterRings)&&!added;level++)
        {
            var pivot=level==1?near:middle;
            for(int z=-radius;z<=radius&&!added;z++)
            for(int x=-radius;x<=radius&&!added;x++)
            {
                if(Math.Max(Math.Abs(x),Math.Abs(z))!=radius)continue;
                var key=new Vector3I(pivot.X+x,pivot.Y+z,level);
                if(middleNodes.ContainsKey(key) || committedRender.TryGetValue(key,out var existing)&&existing.Patch.Hole.Empty)continue;
                var data=ringStream!.ReadyFlight(key);
                if(data is null)continue;
                int span=level==1?5:25;
                if(!MiddlePreviewHasOwnedCell(key,span))continue;
                if(middleNodes.Keys.Any(other=>
                {
                    int otherSpan=other.Z==1?5:25;
                    return TerrainPreviewIndexCoverage.Aliases(key.X*span,key.Y*span,span,
                        other.X*otherSpan,other.Y*otherSpan,otherSpan,MiddleMaskSize);
                }))continue;
                if(settled&&!NeedsMiddleFallback(key,span)&&!CaveRimNeedsMiddleFallback(key,span))continue;
                // A ready, unmasked requested tile can replace the coarser draw
                // while the canonical cut waits for its neighboring owners.
                if(!ringStream.WantsFlightTile(data) && !NeedsMiddleFallback(key,span) &&
                    !CaveRimNeedsMiddleFallback(key,span))continue;
                if(!allowAdditions){previewNeedsRetry=true;continue;}
                var mesh=UploadRing(data,data.Arrays,groundOnly:true);
                var material=(ShaderMaterial)mesh.SurfaceGetMaterial(0).Duplicate();
                material.SetShaderParameter("middle_preview",true);
                mesh.SurfaceSetMaterial(0,material);
                var node=new MeshInstance3D{Position=new Vector3((float)data.Patch.OriginX,0,(float)data.Patch.OriginZ),Mesh=mesh,
                    CastShadow=terrain_shadows&&key.Z<=1?GeometryInstance3D.ShadowCastingSetting.On:GeometryInstance3D.ShadowCastingSetting.Off};
                node.SetMeta("terrain_streaming_role","middle_preview");AddChild(node);AddFlightWater(node,data);middleNodes.Add(key,node);middleSources.Add(key,data);added=changed=true;previewNeedsRetry=true;
            }
        }
        middleState=state;
        middleStage=RecordRingTiming("middle_preview_interest_upload",middleStage);
        if(!changed)return false;
        // The blank mask is already resident. An ordinary cut update with
        // no temporary middle tiles has no mask or middle seams to rebuild.
        if(middleNodes.Count==0&&VisibleMiddle.Count==0)return false;
        Array.Clear(middleCoverage);VisibleMiddle.Clear();
        var caveColumns=_cave_streamer?._surface_columns;
        var cutColumns=caveColumns is {Count:>0}
            ?caveColumns.Keys.Select(key=>key.AsVector2I()).ToHashSet():null;
        // Each base cell belongs to the finest available draw. Canonical terrain wins ties.
        foreach(var key in middleNodes.Keys.OrderByDescending(k=>k.Z))
        {
            int span=key.Z==1?5:25;
            for(int dz=0;dz<span;dz++)
            for(int dx=0;dx<span;dx++)
            {
                int x=key.X*span+dx,z=key.Y*span+dz;
                // The entrance owns both the draw and the collider in these columns.
                double size=ringLayout!.BaseSize;
                if(cutColumns is not null && size<=64 && 64%size==0 &&
                    cutColumns.Contains(new Vector2I((int)Math.Floor((x+.5)*size/64),(int)Math.Floor((z+.5)*size/64))))continue;
                var owner=CommittedSurface(new Vector2I(x,z))?.Patch;
                if(owner.HasValue && owner.Value.Key.Z<=key.Z)continue;
                middleCoverage[MiddleIndex(x,z)]=new Color(x,z,key.Z,1);
            }
        }
        middleStage=RecordRingTiming("middle_preview_ownership",middleStage);
        foreach(var (key,node) in middleNodes)
        {
            int span=key.Z==1?5:25;
            bool visible=false;
            for(int dz=0;dz<span&&!visible;dz++)
            for(int dx=0;dx<span&&!visible;dx++)
            {
                int x=key.X*span+dx,z=key.Y*span+dz;
                var pixel=MiddlePixel(x,z);
                visible=pixel.A>0 && pixel.R==x && pixel.G==z && pixel.B==key.Z;
            }
            node.Visible=visible;if(visible)VisibleMiddle.Add(key);
        }
        foreach(var key in VisibleMiddle.OrderByDescending(k=>k.Z))
            FitMiddleEdges(key);
        middleStage=RecordRingTiming("middle_preview_edge_fit",middleStage);
        // Image is RGBA float; the managed array retains the same four lanes.
        var pixels=System.Runtime.InteropServices.MemoryMarshal.AsBytes(middleCoverage.AsSpan());
        var uploaded=System.Runtime.InteropServices.MemoryMarshal.AsBytes(uploadedMiddleCoverage.AsSpan());
        if(!pixels.SequenceEqual(uploaded))
        {
            middleMask!.SetData(MiddleMaskSize,MiddleMaskSize,false,Image.Format.Rgbaf,pixels.ToArray());
            middleTexture!.Update(middleMask);
            pixels.CopyTo(uploaded);
        }
        RecordRingTiming("middle_preview_texture",middleStage);
        return true;
    }
    private readonly Dictionary<Vector3I,TerrainRingMeshGeometry.Data> middleDraw=new();
    private readonly Dictionary<Vector3I,TerrainRingMeshGeometry.Data?[]> middleNeighbors=new();
    private readonly Dictionary<Vector3I,bool[]> middleMasks=new();
    private readonly Dictionary<Vector3I,int[]?> middleIndices=new();
    private long middleIndexUploads;
    private long MiddlePrunedTriangles=>middleIndices.Sum(pair=>pair.Value is {} indices&&middleSources.TryGetValue(pair.Key,out var data)?(data.Topology.Indices.Length-indices.Length)/3L:0L);
    private bool MiddleTouchesCave(Vector3I key,int span)
    {
        if(_cave_streamer?._surface_transaction is not {committed:true} cut)return false;
        return MiddleTouchesCave(key,span,(float)ringLayout!.BaseSize,cut.columns);
    }
    internal static bool MiddleTouchesCave(Vector3I key,int span,float size,Godot.Collections.Dictionary columns)
    {
        var bounds=new Rect2(new Vector2(key.X*span,key.Y*span)*size,Vector2.One*(span*size)).Grow(size);
        foreach(var raw in columns.Keys)
            if(bounds.Intersects(new Rect2((Vector2)raw.AsVector2I()*64,Vector2.One*64)))return true;
        return false;
    }
    private void FitMiddleEdges(Vector3I key)
    {
        var source=middleSources[key];
        int span=key.Z==1?5:25;
        var neighbors=new TerrainRingMeshGeometry.Data?[span*4];
        bool nearCave=MiddleTouchesCave(key,span);
        for(int side=0;side<4;side++)
        for(int part=0;part<span;part++)
        {
            // Matching this edge to a distant coarse tile can move a cave
            // rim by tens of metres. The explicit preview seam bridges the
            // remaining boundary without deforming the entrance support.
            if(nearCave)continue;
            int x=side<2?(side==0?-1:span):part;
            int z=side>=2?(side==2?-1:span):part;
            var surface=SurfaceAt(new Vector2I(key.X*span+x,key.Y*span+z));
            if(surface is {} other && (other.Data.Patch.Key.Z>key.Z ||
                other.Data.Patch.Key.Z==key.Z && !other.Preview))
                neighbors[side*span+part]=other.Data;
        }
        bool previouslyFitted=middleNeighbors.TryGetValue(key,out var old);
        bool seamChanged=previouslyFitted?!old!.SequenceEqual(neighbors):!Array.TrueForAll(neighbors,ground=>ground is null);
        middleNeighbors[key]=neighbors;
        var owns=new bool[span*span];
        for(int z=0;z<span;z++)for(int x=0;x<span;x++)
        {
            int wx=key.X*span+x,wz=key.Y*span+z;
            var pixel=MiddlePixel(wx,wz);
            owns[z*span+x]=pixel.A>0&&pixel.R==wx&&pixel.G==wz&&pixel.B==key.Z;
        }
        bool maskChanged=!middleMasks.TryGetValue(key,out var priorMask)||!priorMask.AsSpan().SequenceEqual(owns);
        middleIndices.TryGetValue(key,out var oldIndices);
        var clipped=maskChanged?TerrainPreviewIndexCoverage.Clip(source.Topology,span,owns):oldIndices;
        bool indexChanged=maskChanged&&(oldIndices is null?clipped is not null:
            clipped is null||!oldIndices.AsSpan().SequenceEqual(clipped));
        if(maskChanged){middleMasks[key]=owns;middleIndices[key]=clipped;}
        if(!seamChanged&&!indexChanged)return;
        // Retain a full fitted numerical lattice for seam/cave sampling.
        // Only the ArrayMesh's index buffer is clipped; the shader still
        // handles partially covered boundary triangles and the fine mask.
        var draw=middleDraw.GetValueOrDefault(key)??source;
        if(seamChanged)
        {
            var fittedVertices=source.Products is {} products?(Vector3[])products.Vertices.Clone():
                source.Arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var fittedNormals=source.Products is {} normals?(Vector3[])normals.Normals.Clone():
                source.Arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            for(int i=0;i<neighbors.Length;i++)
                if(neighbors[i] is {} ground)
                    MatchFlightEdges(fittedVertices,fittedNormals,source,ground,i/span,i%span,span);
            draw=source with{Arrays=null!,Products=source.Products! with{Vertices=fittedVertices,Normals=fittedNormals}};
            middleDraw[key]=draw;
        }
        using var arrays=draw.Arrays.Duplicate();
        if(clipped is not null)arrays[(int)Mesh.ArrayType.Index]=clipped;
        var mesh=new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays,flags:TerrainGpuGrids.ControlFlags);
        var node=middleNodes[key];
        mesh.SurfaceSetMaterial(0,node.Mesh.SurfaceGetMaterial(0));node.Mesh=mesh;
        if(indexChanged)middleIndexUploads++;
    }
    private static readonly Vector2I[] FlightSides={Vector2I.Left,Vector2I.Right,Vector2I.Up,Vector2I.Down};
    private void SetFlightCell(Vector2I cell,bool covered)
    {
        flightMask!.SetPixel(cell.X&(FineCoverageSize-1),cell.Y&(FineCoverageSize-1),covered?new Color(cell.X,cell.Y,1):Colors.Transparent);
    }
    // Walk only the selected edge, not the entire two-dimensional grid.
    // Both vertex arrays are decoded and written once per mesh, not per edge.
    private static void MatchFlightEdges(Vector3[] verts,Vector3[] normals,TerrainRingMeshGeometry.Data fine,TerrainRingMeshGeometry.Data coarse,int side,int part=0,int parts=1)
    {
        var coarseNormals=coarse.Products?.Normals??coarse.Arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var surface=coarse.Products?.Vertices??coarse.Arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var axis=coarse.Topology.Axis.Span;int row=fine.Topology.Axis.Length,n=axis.Length;
        for(int station=0;station<row;station++)
        {
            int x=side==0?0:side==1?row-1:station;
            int z=side==2?0:side==3?row-1:station;
            ref var v=ref verts[z*row+x];
            double along=side<2?v.Z:v.X;
            if(along<fine.Patch.Size*part/parts || along>fine.Patch.Size*(part+1)/parts)continue;
            double scale=coarse.Topology.Denominator/coarse.Patch.Size;
            double u=(fine.Patch.OriginX+v.X-coarse.Patch.OriginX)*scale,w=(fine.Patch.OriginZ+v.Z-coarse.Patch.OriginZ)*scale;
            int i=Segment(axis,u),j=Segment(axis,w),a=j*n+i;
            double fx=(u-axis[i])/(axis[i+1]-axis[i]),fz=(w-axis[j])/(axis[j+1]-axis[j]);
            bool lower=fx+fz<=1;
            int first=lower?a:a+n+1;
            float w0=(float)(lower?1-fx-fz:fx+fz-1);
            float wx=(float)(lower?fx:1-fz), wz=(float)(lower?fz:1-fx);
            v.Y=surface[first].Y*w0+surface[a+1].Y*wx+surface[a+n].Y*wz;
            normals[z*row+x]=(coarseNormals[first]*w0+coarseNormals[a+1]*wx+coarseNormals[a+n]*wz).Normalized();
        }
    }
    private static int Segment(ReadOnlySpan<int> axis,double coordinate)
    {
        int i=axis.BinarySearch((int)Math.Floor(coordinate));
        return Math.Clamp(i<0?~i-1:i,0,axis.Length-2);
    }
}


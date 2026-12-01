using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using A=Godot.Collections.Array;

namespace PredatorIsle.Terrain;

public partial class ChunkTerrain
{
    private readonly Dictionary<Vector3I,TerrainRingMeshGeometry.Data> middleSources=new();
    private MeshInstance3D? previewSeams;
    private Vector3[] uploadedSeamVertices=Array.Empty<Vector3>();
    // Private main-thread scratch only. Published mesh arrays never alias it.
    private readonly HashSet<Vector2I> previewSeamCells=new();
    private readonly Dictionary<Vector2I,DrawSurface?> previewSeamSamples=new();
    private readonly List<Vector3> previewSeamVertices=new();
    private readonly List<double> previewSeamKnots=new(128);
    private StandardMaterial3D? seamMaterial;
    private readonly record struct DrawSurface(TerrainRingMeshGeometry.Data Data,Vector3[] Vertices,bool Preview);

    internal bool HasVisibleGround(Vector2I cell) => CaveOwnsTerrainCell(cell,requireDraw:true) || flightNodes.ContainsKey(cell) || (middleMask != null && SurfaceAt(cell) != null) || (ringLayout != null && CommittedSurface(cell) != null);
    private DrawSurface? SurfaceAt(Vector2I cell)
    {
        if(flightNodes.TryGetValue(cell,out var fine))
            return new(fine.Source,fine.DrawVertices,true);
        var pixel=MiddlePixel(cell.X,cell.Y);
        if(pixel.A>0 && pixel.R==cell.X && pixel.G==cell.Y)
        {
            int level=(int)pixel.B;
            var parent=(Vector2I)(((Vector2)cell)/(level==1?5:25)).Floor();
            var key=new Vector3I(parent.X,parent.Y,level);
            var middle=middleDraw.GetValueOrDefault(key)??middleSources[key];
            return new(middle,middle.Products!.Vertices,true);
        }
        var ground=CommittedSurface(cell);
        if(ground is null)return null;
        var vertices=ground.Products?.Vertices??ground.Arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        if(ringMeasureThreadCpu&&ground.Products is null)CapturePreviewFallbackDecode(ground,vertices.Length);
        return new(ground,vertices,false);
    }

    private void UpdatePreviewSeams()
    {
        var cells=previewSeamCells;var sampled=previewSeamSamples;var vertices=previewSeamVertices;
        try
        {
        if(ringMeasureThreadCpu&&previewDiagnosticFrame?.Seams is {} cellDiagnostic)cellDiagnostic.VisibleMiddleCount=VisibleMiddle.Count;
        cells.UnionWith(flightNodes.Keys);
        foreach(var key in VisibleMiddle)
        {
            int span=key.Z==1?5:25;
            if(ringMeasureThreadCpu&&previewDiagnosticFrame?.Seams is {} expandedDiagnostic)expandedDiagnostic.ExpandedCellCandidates+=span*span;
            for(int z=0;z<span;z++)
            for(int x=0;x<span;x++)cells.Add(new(key.X*span+x,key.Y*span+z));
        }
        if(ringMeasureThreadCpu&&previewDiagnosticFrame?.Seams is {} uniqueDiagnostic)uniqueDiagnostic.UniqueCells=cells.Count;
        DrawSurface? Read(Vector2I cell)
        {
            if(!sampled.TryGetValue(cell,out var value))sampled[cell]=value=SurfaceAt(cell);
            return value;
        }
        foreach(var cell in cells)
        {
            if(Read(cell) is not {} a)continue;
            foreach(var side in FlightSides)
            {
                var neighbor=cell+side;
                if((side.X<0 || side.Y<0) && cells.Contains(neighbor))continue;
                if(Read(neighbor) is not {} b || ReferenceEquals(a.Data,b.Data) || !a.Preview&&!b.Preview)continue;
                // A middle tile contains hundreds of cells with no seam at
                // all. Reject those managed identities before crossing the
                // native cave mask for each interior edge during fast travel.
                // The fitted cave mesh still owns every exposed portal edge.
                if(CaveOwnsTerrainCell(cell) || CaveOwnsTerrainCell(neighbor))continue;
                double size=ringLayout!.BaseSize;
                bool alongZ=side.X!=0;
                double line=alongZ?Math.Max(cell.X,neighbor.X)*size:Math.Max(cell.Y,neighbor.Y)*size;
                double start=(alongZ?cell.Y:cell.X)*size;
                AddSeam(vertices,a,b,alongZ,line,start,start+size,previewSeamKnots);
            }
        }
        if(ringMeasureThreadCpu)
        {
            if(previewDiagnosticFrame?.Seams is {} ordinaryDiagnostic)ordinaryDiagnostic.OrdinaryVertices=vertices.Count;
            CapturePreviewSeamDiagnosticPhase("ordinary_geometry");
        }
        AddCaveTerrainSeams(vertices);
        if(ringMeasureThreadCpu)
        {
            if(previewDiagnosticFrame?.Seams is {} caveDiagnostic)
            {caveDiagnostic.CaveVertices=vertices.Count-caveDiagnostic.OrdinaryVertices;caveDiagnostic.TotalVertices=vertices.Count;}
            CapturePreviewSeamDiagnosticPhase("cave_completion");
        }
        if(vertices.Count==0)
        {
            if(ringMeasureThreadCpu&&previewDiagnosticFrame?.Seams is {} hiddenDiagnostic)hiddenDiagnostic.SeamHidden=true;
            previewSeams?.Hide();return;
        }
        if(previewSeams is not null &&
            System.Runtime.InteropServices.CollectionsMarshal.AsSpan(vertices).SequenceEqual(uploadedSeamVertices))
        {
            if(ringMeasureThreadCpu&&previewDiagnosticFrame?.Seams is {} reuseDiagnostic)reuseDiagnostic.SeamMeshReused=true;
            previewSeams.Show();
            return;
        }
        if(previewSeams is null)
        {
            seamMaterial=new StandardMaterial3D{CullMode=BaseMaterial3D.CullModeEnum.Disabled,AlbedoColor=new Color(.43f,.40f,.32f),Roughness=1};
            previewSeams=new MeshInstance3D{MaterialOverride=seamMaterial,CastShadow=GeometryInstance3D.ShadowCastingSetting.Off};
            AddChild(previewSeams);
        }
        using var arrays=new Godot.Collections.Array();arrays.Resize((int)Mesh.ArrayType.Max);
        var packedVertices=vertices.ToArray();
        arrays[(int)Mesh.ArrayType.Vertex]=packedVertices;
        var normals=new Vector3[vertices.Count];Array.Fill(normals,Vector3.Up);
        arrays[(int)Mesh.ArrayType.Normal]=normals;
        var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        previewSeams.Mesh=mesh;uploadedSeamVertices=packedVertices;previewSeams.Show();
        if(ringMeasureThreadCpu&&previewDiagnosticFrame?.Seams is {} uploadDiagnostic)uploadDiagnostic.SeamMeshUploaded=true;
        }
        finally
        {
            if(ringMeasureThreadCpu)CapturePreviewSeamDiagnosticPhase("mesh_upload");
            // Release references even when a publication is rejected. Keep
            // only bounded backing storage and never retain an old surface.
            cells.Clear();sampled.Clear();vertices.Clear();previewSeamKnots.Clear();
            if(cells.EnsureCapacity(0)>32768)cells.TrimExcess();
            if(sampled.EnsureCapacity(0)>65536)sampled.TrimExcess();
            if(vertices.Capacity>262144)vertices.Capacity=0;
            if(previewSeamKnots.Capacity>4096)previewSeamKnots.Capacity=128;
        }
    }

    // A new entrance replaces entire 64m columns, but its fitted ground
    // terminates on terrain outside those columns. Preloaded geometry alone
    // does not provide coverage for that rim.
    internal bool HasCaveRimCoverage(Godot.Collections.Dictionary columns)
    {
        if(ringLayout is null||columns.Count==0)return false;
        double size=ringLayout.BaseSize;
        if(size>64||64%size!=0)return false;
        int span=(int)(64/size);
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
                    if(SurfaceAt(cell) is null)return false;
                }
            }
        }
        return true;
    }

    // On-demand explanation of the same exact rim predicate. Trace fixtures
    // can distinguish a late request from numerical or publication latency
    // without logging every terrain frame or changing the coverage gate.
    internal Godot.Collections.Dictionary CaveRimDiagnostics(Godot.Collections.Dictionary columns)
    {
        var missing=new A();var seen=new HashSet<Vector2I>();
        var result=new Godot.Collections.Dictionary
        {
            ["columns"]=new A(columns.Keys),["generation"]=ringStream?.Generation??-1,
            ["ready"]=false,["missing_cells"]=missing
        };
        if(ringLayout is null||columns.Count==0)return result;
        double size=ringLayout.BaseSize;
        if(size>64||64%size!=0)return result;
        int span=(int)(64/size);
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
                    if(!seen.Add(cell)||SurfaceAt(cell) is not null)continue;
                    var row=new Godot.Collections.Dictionary{["cell"]=cell};
                    if(ringStream?.Requested?.Owner((cell.X+.5)*size,(cell.Y+.5)*size) is {} owner)
                    {
                        row["requested_owner"]=owner.Key;
                        row["owner_size_metres"]=owner.Size;
                        row["owner_hole_bits"]=(long)owner.Hole.CoveredBits;
                    }
                    missing.Add(row);
                }
            }
        }
        result["rim_cells"]=seen.Count;result["covered_cells"]=seen.Count-missing.Count;
        result["ready"]=missing.Count==0;
        return result;
    }

    internal sealed record CaveBorder(MeshInstance3D Node,int Side,bool AlongZ, double Line, Vector2I Neighbor, Vector3 Start, Vector3 End);
    private readonly List<MeshInstance3D> caveBorderNodes = new();
    private readonly HashSet<Vector2I> drawnCaveColumns = new();
    private readonly List<CaveBorder> caveBorders = new();
    private const int CaveBorderSamples = 65;
    internal sealed class CaveBorderMesh
    {
        private readonly record struct LocalBorder(int Side,Vector3 Start,Vector3 End);
        private readonly bool[] groundSurfaces;
        private LocalBorder[]? localBorders;
        private int[]?[]? fittingVertices;
        internal int[]? FittingVertices(int surface)=>fittingVertices?[surface];
        internal bool Prepared=>!HasGround||localBorders is not null;
        internal long FittingIndexBytes
        {
            get
            {
                long bytes=0;if(fittingVertices is not null)foreach(var indices in fittingVertices)
                    if(indices is not null)bytes+=(long)indices.Length*sizeof(int);
                return bytes;
            }
        }
        public ArrayMesh Original { get; }
        public ArrayMesh Displayed { get; set; }
        public bool HasGround { get; }
        public float[] Profile { get; set; } = Array.Empty<float>();
        internal int SurfaceReadbacks { get; private set; }

        public CaveBorderMesh(ArrayMesh original)
        {
            Original=Displayed=original;
            groundSurfaces=new bool[original.GetSurfaceCount()];
            for(int surface=0;surface<groundSurfaces.Length;surface++)
                if(original.SurfaceGetMaterial(surface) is ShaderMaterial material &&
                    material.GetShaderParameter("cave_surface_payload").VariantType!=Variant.Type.Nil)
                    groundSurfaces[surface]=HasGround=true;
        }

        // Uploaded cave sources are immutable. Only the displayed fitted mesh
        // changes; a replacement source gets a new cache record. Cache ordered
        // local edges, never sampled neighbouring terrain or the exposed mask.
        internal void PrepareLocalBorders()
        {
            if(localBorders is not null||!HasGround)return;
            var edges=new List<LocalBorder>();
            fittingVertices=new int[groundSurfaces.Length][];
            for(int surface=0;surface<groundSurfaces.Length;surface++)
            {
                if(!groundSurfaces[surface])continue;
                using var arrays=Original.SurfaceGetArrays(surface);
                SurfaceReadbacks++;
                var points=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var indices=arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                var normals=arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                // Every triangle edge asks the same four immutable vertex
                // membership questions. Classify once, retaining exact
                // tolerance/NaN comparison and side traversal semantics.
                var sides=new byte[points.Length];
                List<int>? fit=normals.Length>=points.Length?new():null;
                for(int index=0;index<points.Length;index++)
                {
                    var point=points[index];
                    for(int side=0;side<FlightSides.Length;side++)
                    {
                        bool alongZ=FlightSides[side].X!=0;
                        float coordinate=FlightSides[side].X+FlightSides[side].Y>0?64:0;
                        if(!(Math.Abs((alongZ?point.X:point.Z)-coordinate)>.002))sides[index]|=(byte)(1<<side);
                    }
                    // FitCaveVertex cannot change a vertex if all four
                    // side distances exceed6m. Cache only integer indices;
                    // native point/normal arrays remain per-read temporaries.
                    if(fit is not null&&!(normals[index].Y<=.35f)&&
                        !(point.X>6&&64-point.X>6&&point.Z>6&&64-point.Z>6))fit.Add(index);
                }
                if(fit is not null)fittingVertices[surface]=fit.ToArray();
                int count=indices.Length==0?points.Length:indices.Length;
                for(int i=0;i+2<count;i+=3)
                for(int edge=0;edge<3;edge++)
                {
                    int a=indices.Length==0?i+edge:indices[i+edge];
                    int b=indices.Length==0?i+(edge+1)%3:indices[i+(edge+1)%3];
                    if(normals.Length>0&&normals[a].Y+normals[b].Y<.4f)continue;
                    int shared=sides[a]&sides[b];
                    for(int side=0;side<FlightSides.Length;side++)
                        if((shared&(1<<side))!=0)edges.Add(new(side,points[a],points[b]));
                }
            }
            localBorders=edges.ToArray();
        }

        internal void AppendBorders(MeshInstance3D node,int exposedSides,float size,List<CaveBorder> output)
        {
            if(exposedSides==0||!HasGround)return;
            PrepareLocalBorders();
            var origin=node.GlobalPosition;
            foreach(var edge in localBorders!)
            {
                if((exposedSides&(1<<edge.Side))==0)continue;
                var side=FlightSides[edge.Side];bool alongZ=side.X!=0;
                float coordinate=side.X+side.Y>0?64:0;
                var p=edge.Start+origin;var q=edge.End+origin;
                float from=alongZ?p.Z:p.X,to=alongZ?q.Z:q.X;
                // Keep these tests after world translation: large-coordinate
                // float rounding must match the original triangle traversal.
                if(Math.Abs(to-from)<.001)continue;
                if(to<from)(p,q,from,to)=(q,p,to,from);
                float line=(alongZ?origin.X:origin.Z)+coordinate;
                for(int cell=Mathf.FloorToInt(from/size);cell*size<to;cell++)
                {
                    float left=Math.Max(from,cell*size),right=Math.Min(to,(cell+1)*size);
                    int opposite=Mathf.FloorToInt(line/size)+(side.X+side.Y<0?-1:0);
                    output.Add(new CaveBorder(node,edge.Side,alongZ,line,alongZ?new(opposite,cell):new(cell,opposite),
                        p.Lerp(q,(left-from)/(to-from)),p.Lerp(q,(right-from)/(to-from))));
                }
            }
        }
    }
    private readonly Dictionary<MeshInstance3D,CaveBorderMesh> caveBorderMeshes = new();
    internal int CaveBorderSegments => caveBorders.Count;
    internal int UncoveredCaveBorderSegments { get; private set; }
    internal Vector2I? FirstUncoveredCaveBorderCell {get;private set;}
    private Godot.Collections.Dictionary? caveBorderColumns;
    private float caveBorderCellSize;
    internal IReadOnlyList<CaveBorder> CachedCaveBorders=>caveBorders;
    internal IReadOnlyDictionary<MeshInstance3D,CaveBorderMesh> CachedCaveBorderSources=>caveBorderMeshes;
    internal bool CaveBorderDrawsColumn(Vector2I column)=>drawnCaveColumns.Contains(column);
    private void ReleaseCaveBorderReferences()
    {
        caveBorders.Clear();caveBorderNodes.Clear();drawnCaveColumns.Clear();
        caveBorderMeshes.Clear();caveBorderColumns=null;caveBorderCellSize=0;
    }
    internal bool CanPrewarmCaveBorders
    {
        get
        {
            if(!nested_rings||authority_only||ringLayout is null)return false;
            float size=(float)ringLayout.BaseSize;
            return size<=64&&64%size==0;
        }
    }
    internal static int ExposedCaveSides(Godot.Collections.Dictionary columns,Vector2I column)
    {
        int exposed=0;
        for(int side=0;side<FlightSides.Length;side++)
            if(!columns.ContainsKey(column+FlightSides[side]))exposed|=1<<side;
        return exposed;
    }
    internal bool AdoptPreparedCaveBorder(MeshInstance3D node,CaveBorderMesh source)
    {
        if(!GodotObject.IsInstanceValid(node)||node.IsQueuedForDeletion()||node.Mesh!=source.Original||
            source.Displayed!=source.Original||!source.Prepared)return false;
        if(caveBorderMeshes.TryGetValue(node,out var current)&&
            current.Original==source.Original&&current.Prepared)return false;
        caveBorderMeshes[node]=source;
        // A replacement can retain the same node and cut. Rebuild the ordered
        // world segments next time even when those outer identities match.
        caveBorderColumns=null;
        return true;
    }
    internal void RefreshCaveBorders(PredatorIsle.Caves.CaveSurfaceTransaction cut,float size)
    {
        bool changed=caveBorderColumns==null||caveBorderCellSize!=size||!caveBorderColumns.RecursiveEqual(cut.columns)||
            cut.patches.Count!=caveBorderNodes.Count;
        if(!changed)
            for(int i=0;i<cut.patches.Count;i++)
            {
                var node=cut.patches[i].As<MeshInstance3D>();
                if(node!=caveBorderNodes[i] || caveBorderMeshes.TryGetValue(node,out var source)&&node.Mesh!=source.Displayed)
                {changed=true;break;}
            }
        if(changed)
        {
            caveBorderColumns=cut.columns.Duplicate();
            caveBorderCellSize=size;
            caveBorderNodes.Clear();
            drawnCaveColumns.Clear();
            foreach(var old in caveBorderMeshes.Keys.ToArray())
                if(!GodotObject.IsInstanceValid(old) || !cut.patches.Contains(old))caveBorderMeshes.Remove(old);
            caveBorders.Clear();
            foreach (var raw in cut.patches)
            {
                var node=raw.As<MeshInstance3D>();
                caveBorderNodes.Add(node);
                var key=node.GetMeta("cave_cell").AsVector3I();
                var column=new Vector2I(key.X,key.Z);
                if (!cut.columns.ContainsKey(column)) continue;
                if(!caveBorderMeshes.TryGetValue(node,out var borderMesh)||node.Mesh!=borderMesh.Displayed)
                    caveBorderMeshes[node]=borderMesh=new CaveBorderMesh((ArrayMesh)node.Mesh);
                if(borderMesh.HasGround)drawnCaveColumns.Add(column);
                int exposed=ExposedCaveSides(cut.columns,column);
                int beforeReadbacks=ringMeasureThreadCpu?borderMesh.SurfaceReadbacks:0;
                borderMesh.AppendBorders(node,exposed,size,caveBorders);
                if(ringMeasureThreadCpu&&previewDiagnosticFrame?.Seams is {} readbackDiagnostic)
                    readbackDiagnostic.BorderReadbacks+=borderMesh.SurfaceReadbacks-beforeReadbacks;
            }
        }
    }
    private void AddCaveTerrainSeams(List<Vector3> vertices)
    {
        UncoveredCaveBorderSegments=0;FirstUncoveredCaveBorderCell=null;
        var cut = _cave_streamer?._surface_transaction;
        if(cut is null||!cut.committed){ReleaseCaveBorderReferences();return;}
        float size=(float)ringLayout!.BaseSize;
        if(size>64||64%size!=0)return;
        RefreshCaveBorders(cut,size);
        if(ringMeasureThreadCpu)
        {
            if(previewDiagnosticFrame?.Seams is {} borderDiagnostic)
            {borderDiagnostic.CaveNodes=caveBorderMeshes.Count;borderDiagnostic.CaveBorders=caveBorders.Count;}
            CapturePreviewSeamDiagnosticPhase("cave_border_refresh");
        }
        // Sample the actual displayed grid, including its temporary flight
        // edge morph. Reuse the fitted mesh until its border heights change.
        const int samples=CaveBorderSamples;
        var profiles=new Dictionary<MeshInstance3D,float[]>();
        var surfaces=new Dictionary<Vector2I,DrawSurface?>();
        foreach(var edge in caveBorders)
        {
            if(!surfaces.TryGetValue(edge.Neighbor,out var visible))
                surfaces[edge.Neighbor]=visible=SurfaceAt(edge.Neighbor);
            if(visible is not {} terrain)
            {
                UncoveredCaveBorderSegments++;
                FirstUncoveredCaveBorderCell??=edge.Neighbor;
                continue;
            }
            double start=edge.AlongZ?edge.Start.Z:edge.Start.X,end=edge.AlongZ?edge.End.Z:edge.End.X;
            var offset=edge.Node.GlobalPosition;
            double origin=edge.AlongZ?offset.Z:offset.X;
            if(!profiles.TryGetValue(edge.Node,out var profile))
                profiles[edge.Node]=profile=new float[samples*4*4];
            int first=Math.Clamp((int)Math.Ceiling(start-origin-.002),0,64);
            int last=Math.Clamp((int)Math.Floor(end-origin+.002),0,64);
            for(int station=first;station<=last;station++)
            {
                double t=origin+station;
                float target=SurfacePoint(terrain,edge.AlongZ,edge.Line,t).Y-offset.Y;
                float original=Mathf.Lerp(edge.Start.Y,edge.End.Y,(float)Math.Clamp((t-start)/(end-start),0,1))-offset.Y;
                int index=(edge.Side*samples+station)*4;
                profile[index]=target;
                profile[index+1]=target-original;
                profile[index+2]=1;
            }
        }
        if(ringMeasureThreadCpu)
        {
            if(previewDiagnosticFrame?.Seams is {} profileDiagnostic)profileDiagnostic.Profiles=profiles.Count;
            CapturePreviewSeamDiagnosticPhase("cave_profiles");
        }
        foreach (var edge in caveBorders)
        {
            if (surfaces[edge.Neighbor] is not {} terrain || !profiles.TryGetValue(edge.Node, out var profile))
                continue;
            double start = edge.AlongZ ? edge.Start.Z : edge.Start.X;
            double end = edge.AlongZ ? edge.End.Z : edge.End.X;
            var knots=previewSeamKnots;knots.Clear();knots.Add(start);knots.Add(end);
            AddKnots(knots,terrain,edge.AlongZ,edge.Line,start,end);
            SortPreviewKnots(knots);
            // Use the actual fitted cave line. Assuming it reaches the exact
            // terrain sample leaves slivers at fractional crossings and at corners
            // whose two neighbour profiles have different heights.
            var offset = edge.Node.GlobalPosition;
            var startPoint = edge.Start - offset;
            var endPoint = edge.End - offset;
            FitCaveVertex(ref startPoint, profile);
            FitCaveVertex(ref endPoint, profile);
            startPoint += offset;
            endPoint += offset;
            var previous=startPoint;
            var previousGround=SurfacePoint(terrain,edge.AlongZ,edge.Line,start);
            foreach(double position in knots)
            {
                if(position<=start)continue;
                var next=startPoint.Lerp(endPoint,(float)((position-start)/(end-start)));
                var nextGround=SurfacePoint(terrain,edge.AlongZ,edge.Line,position);
                AppendSeam(vertices,previous,previousGround,next,nextGround);
                previous=next;
                previousGround=nextGround;
            }
        }
        if(ringMeasureThreadCpu)CapturePreviewSeamDiagnosticPhase("cave_bridge_geometry");
        foreach(var (node,border) in caveBorderMeshes)
        {
            if(!profiles.TryGetValue(node,out var profile))
            {
                if(border.Profile.Length==0)continue;
                border.Profile=Array.Empty<float>();
                if(ringMeasureThreadCpu&&previewDiagnosticFrame?.Seams is {} resetDiagnostic)resetDiagnostic.ProfileResets++;
                node.Mesh=border.Displayed=border.Original;
                continue;
            }
            if(border.Profile.AsSpan().SequenceEqual(profile))
            {
                if(ringMeasureThreadCpu&&previewDiagnosticFrame?.Seams is {} unchangedDiagnostic)unchangedDiagnostic.ProfileUnchanged++;
                continue;
            }
            if(ringMeasureThreadCpu)
            {
                if(previewDiagnosticFrame?.Seams is {} updateDiagnostic){updateDiagnostic.ProfileUpdates++;updateDiagnostic.NativeFittedMeshes++;}
                CapturePreviewSeamDiagnosticPhase("cave_profile_selection");
            }
            border.Profile=profile;
            int changedForNode=0;
            var fitted=new ArrayMesh();
            for(int surface=0;surface<border.Original.GetSurfaceCount();surface++)
            {
                var material=border.Original.SurfaceGetMaterial(surface);
                using var arrays=border.Original.SurfaceGetArrays(surface);
                if(ringMeasureThreadCpu&&previewDiagnosticFrame?.Seams is {} surfaceDiagnostic)surfaceDiagnostic.FitSurfaces++;
                if(material is ShaderMaterial ground &&
                    ground.GetShaderParameter("cave_surface_payload").VariantType!=Variant.Type.Nil)
                {
                    var points=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                    var candidates=border.FittingVertices(surface);
                    // The cached indices already checked immutable native
                    // normals. Missing/malformed source normals retain the
                    // former full-scan path and its validation behavior.
                    var normals=candidates is null?arrays[(int)Mesh.ArrayType.Normal].AsVector3Array():Array.Empty<Vector3>();
                    if(ringMeasureThreadCpu&&previewDiagnosticFrame?.Seams is {} groundDiagnostic)
                    {groundDiagnostic.FitGroundSurfaces++;groundDiagnostic.FitVerticesAvailable+=points.Length;groundDiagnostic.FitVertices+=candidates?.Length??points.Length;}
                    changedForNode+=ApplyCaveVertexFit(points,normals,profile,candidates,ringMeasureThreadCpu);
                    arrays[(int)Mesh.ArrayType.Vertex]=points;
                }
                if(ringMeasureThreadCpu)CapturePreviewSeamDiagnosticPhase("cave_fit_readback_and_vertices");
                fitted.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
                fitted.SurfaceSetMaterial(surface,material);
                if(ringMeasureThreadCpu)CapturePreviewSeamDiagnosticPhase("cave_fit_native_surface");
            }
            node.Mesh=border.Displayed=fitted;
            if(ringMeasureThreadCpu)
            {
                if(previewDiagnosticFrame?.Seams is {} fitDiagnostic)
                {fitDiagnostic.ChangedFitVertices+=changedForNode;if(changedForNode==0)fitDiagnostic.ZeroChangeFittedMeshes++;}
                CapturePreviewSeamDiagnosticPhase("cave_fit_assignment");
            }
        }
        if(ringMeasureThreadCpu)CapturePreviewSeamDiagnosticPhase("cave_profile_selection");
    }

    internal static int ApplyCaveVertexFit(Vector3[] points,Vector3[] normals,float[] profile,int[]? candidates,bool countChanges=false)
    {
        int changed=0;
        if(candidates is not null)
        {
            if(countChanges)foreach(int index in candidates)
            {
                int before=BitConverter.SingleToInt32Bits(points[index].Y);
                FitCaveVertex(ref points[index],profile);
                if(before!=BitConverter.SingleToInt32Bits(points[index].Y))changed++;
            }
            else foreach(int index in candidates)FitCaveVertex(ref points[index],profile);
        }
        else
        {
            if(countChanges)for(int index=0;index<points.Length;index++)
            {
                if(normals[index].Y<=.35f)continue;
                int before=BitConverter.SingleToInt32Bits(points[index].Y);
                FitCaveVertex(ref points[index],profile);
                if(before!=BitConverter.SingleToInt32Bits(points[index].Y))changed++;
            }
            else for(int index=0;index<points.Length;index++)
            {
                if(normals[index].Y<=.35f)continue;
                FitCaveVertex(ref points[index],profile);
            }
        }
        return changed;
    }

    private static void FitCaveVertex(ref Vector3 point,float[] profile)
    {
        float correction=0,weights=0,fade=0;
        for(int side=0;side<4;side++)
        {
            float distance=side switch{0=>point.X,1=>64-point.X,2=>point.Z,_=>64-point.Z};
            if(distance>6)continue;
            float along=Mathf.Clamp(side<2?point.Z:point.X,0,64);
            int station=(int)Math.Floor(along);
            int first=(side*CaveBorderSamples+station)*4;
            int second=station==64?first:first+4;
            float fraction=along-station;
            if(profile[first+2]==0 || profile[second+2]==0)continue;
            float target=Mathf.Lerp(profile[first],profile[second],fraction);
            float delta=Mathf.Lerp(profile[first+1],profile[second+1],fraction);
            if(Math.Abs(point.Y-(target-delta))>3)continue;
            float blend=1-Mathf.SmoothStep(0,6,distance);
            float weight=blend/Math.Max(distance,.04f);
            correction+=weight*Mathf.Lerp(delta,target-point.Y,1-Mathf.SmoothStep(0,1,distance));
            weights+=weight;
            fade=Math.Max(fade,blend);
        }
        if(weights>0)point.Y+=correction/weights*fade;
    }

    // Include the intersections with both meshes' grid lines and diagonals.
    private static void AddKnots(ICollection<double> knots,DrawSurface surface,bool alongZ,double line,double start,double end)
    {
        var data=surface.Data;var axis=data.Topology.Axis.Span;
        double unit=data.Patch.Size/data.Topology.Denominator;
        double origin=alongZ?data.Patch.OriginZ:data.Patch.OriginX;
        double fixedAxis=(line-(alongZ?data.Patch.OriginX:data.Patch.OriginZ))/unit;
        AddPreviewKnots(knots,axis,unit,origin,fixedAxis,start,end);
    }

    internal static void AddPreviewKnots(ICollection<double> knots,ReadOnlySpan<int> axis,
        double unit,double origin,double fixedAxis,double start,double end)
    {
        int k=Segment(axis,fixedAxis);
        double fraction=Math.Clamp((fixedAxis-axis[k])/(axis[k+1]-axis[k]),0,1);
        // A seam covers one base cell, not an entire distant ring tile.
        // Start at the interval intersecting its left edge, allowing one
        // extra interval for floating-point boundary roundoff.
        double local=Math.Clamp((start-origin)/unit,axis[0],axis[^1]);
        int first=Math.Max(0,Segment(axis,local)-1);
        for(int i=first;i<axis.Length-1;i++)
        {
            double edge=origin+axis[i]*unit;
            if(edge>=end)break;
            double diagonal=edge+(1-fraction)*(axis[i+1]-axis[i])*unit;
            if(edge>start && edge<end)knots.Add(edge);
            if(diagonal>start && diagonal<end)knots.Add(diagonal);
        }
    }

    private static Vector3 SurfacePoint(DrawSurface surface,bool alongZ,double line,double coordinate)
    {
        var data=surface.Data;double x=alongZ?line:coordinate,z=alongZ?coordinate:line;
        var axis=data.Topology.Axis.Span;double scale=data.Topology.Denominator/data.Patch.Size;
        double u=Math.Clamp((x-data.Patch.OriginX)*scale,axis[0],axis[^1]);
        double v=Math.Clamp((z-data.Patch.OriginZ)*scale,axis[0],axis[^1]);
        int i=Segment(axis,u),j=Segment(axis,v),n=axis.Length,k=j*n+i;
        double fx=(u-axis[i])/(axis[i+1]-axis[i]),fz=(v-axis[j])/(axis[j+1]-axis[j]);
        var p=surface.Vertices;
        double h=fx+fz<=1?p[k].Y*(1-fx-fz)+p[k+1].Y*fx+p[k+n].Y*fz:
            p[k+n+1].Y*(fx+fz-1)+p[k+1].Y*(1-fz)+p[k+n].Y*(1-fx);
        return new((float)x,(float)h,(float)z);
    }

    private static void AppendSeam(List<Vector3> output,Vector3 a,Vector3 b,Vector3 nextA,Vector3 nextB)
    {
        if (a.IsEqualApprox(b) && nextA.IsEqualApprox(nextB)) return;
        output.Add(a);output.Add(b);output.Add(nextA);
        output.Add(nextA);output.Add(b);output.Add(nextB);
    }

    // Same exact ordered unique values as the former SortedSet, without
    // allocating a tree node for each grid or diagonal intersection.
    internal static void SortPreviewKnots(List<double> knots)
    {
        knots.Sort();int count=0;
        for(int i=0;i<knots.Count;i++)
            if(count==0||knots[i].CompareTo(knots[count-1])!=0)knots[count++]=knots[i];
        if(count<knots.Count)knots.RemoveRange(count,knots.Count-count);
    }
    private static void AddSeam(List<Vector3> output,DrawSurface a,DrawSurface b,bool alongZ,double line,double start,double end,List<double> knots)
    {
        knots.Clear();knots.Add(start);knots.Add(end);
        AddKnots(knots,a,alongZ,line,start,end);AddKnots(knots,b,alongZ,line,start,end);
        SortPreviewKnots(knots);
        Vector3 At(DrawSurface surface,double t)=>SurfacePoint(surface,alongZ,line,t);
        Vector3 prevA=At(a,start),prevB=At(b,start);
        foreach(double t in knots)
        {
            if(t==start)continue;
            Vector3 nextA=At(a,t),nextB=At(b,t);
            AppendSeam(output,prevA,prevB,nextA,nextB);
            prevA=nextA;prevB=nextB;
        }
    }
}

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
    internal static bool MiddleBoundaryCell(int x,int z,Func<int,int,bool> owns)=>owns(x,z)&&
        !(owns(x-1,z)&&owns(x+1,z)&&owns(x,z-1)&&owns(x,z+1));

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
            int minX=key.X*span,minZ=key.Y*span;
            bool Owns(int x,int z)
            {
                if(x<minX||x>=minX+span||z<minZ||z>=minZ+span)return false;
                var pixel=MiddlePixel(x,z);
                return pixel.A>0&&pixel.R==x&&pixel.G==z&&pixel.B==key.Z;
            }
            Func<int,int,bool> owns=Owns;
            for(int z=0;z<span;z++)
            for(int x=0;x<span;x++)
            {
                int cx=minX+x,cz=minZ+z;
                // Interior cells share one immutable mesh on every side.
                // Flight previews are added separately above; only the
                // middle mask's ownership boundary can form another seam.
                if(MiddleBoundaryCell(cx,cz,owns))cells.Add(new(cx,cz));
            }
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
                    if(!HasExactCaveRim(cell))return false;
                }
            }
        }
        return true;
    }

    // Canonical rim support remains resident independently of camera motion.
    // Both the admission gate and nearby diagnostics use that same contract.
    internal bool HasNearbyFineCaveRim(Godot.Collections.Dictionary columns,Vector3 point)
    {
        if(ringLayout is null||columns.Count==0||!point.IsFinite())return true;
        float size=(float)ringLayout.BaseSize;
        if(size<=0||size>64||64%size!=0)return true;
        var center=new Vector2I(Mathf.FloorToInt(point.X/size),Mathf.FloorToInt(point.Z/size));
        foreach(var cell in NearbyCaveRimCells(columns,size,center,center))
            if(!HasExactCaveRim(cell))return false;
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
                    if(!seen.Add(cell)||HasExactCaveRim(cell))continue;
                    var row=new Godot.Collections.Dictionary
                    {
                        ["cell"]=cell,["required"]=canonicalCaveRims.Contains(cell),
                        ["numerical_ready"]=ringStream?.ReadyFine(cell) is not null,
                        ["preview_present"]=flightNodes.ContainsKey(cell),
                        ["work"]=ringStream?.FineWorkState(cell)??new Godot.Collections.Dictionary()
                    };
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

    internal sealed record CaveBorder(MeshInstance3D Node,int Side,bool AlongZ, double Line, Vector2I Neighbor, Vector3 Start, Vector3 End,
        Vector3 SourceStart,Vector3 SourceEnd,bool FitStart,bool FitEnd,float StartFraction,float EndFraction);
    private readonly List<MeshInstance3D> caveBorderNodes = new();
    private readonly HashSet<Vector2I> drawnCaveColumns = new();
    private readonly List<CaveBorder> caveBorders = new();
    private const int CaveBorderSamples = 65;
    internal sealed class CaveBorderMesh
    {
        private readonly record struct LocalBorder(int Side,Vector3 Start,Vector3 End,bool FitStart,bool FitEnd);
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
        private float[] scratchProfile=Array.Empty<float>();
        internal float[] BeginProfile(int length)
        {
            if(scratchProfile.Length!=length)scratchProfile=new float[length];
            else Array.Clear(scratchProfile);
            return scratchProfile;
        }
        internal void CommitProfile(float[] profile)
        {
            var prior=Profile;Profile=profile;
            scratchProfile=prior;
        }
        internal void ResetProfile()
        {
            if(Profile.Length>0)scratchProfile=Profile;
            Profile=Array.Empty<float>();
        }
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

        private static int[]? Classify(Vector3[] points,int[] indices,Vector3[] normals,byte[] buried,List<LocalBorder> edges,List<LocalBorder>? steep)
        {
            var sides=new byte[points.Length];
            bool hasDepth=buried.Length==(points.Length+7)/8;
            bool IsBuried(int index)=>hasDepth&&(buried[index>>3]&(1<<(index&7)))!=0;
            List<int>? fit=normals.Length>=points.Length?new():null;
            for(int index=0;index<points.Length;index++)
            {
                var point=points[index];
                // Most vertices cannot be on any column boundary. Keep the
                // exact slow comparisons for the narrow border and for NaN.
                if(!(point.X>.002f&&point.X<63.998f&&point.Z>.002f&&point.Z<63.998f))
                for(int side=0;side<FlightSides.Length;side++)
                {
                    bool alongZ=FlightSides[side].X!=0;
                    float coordinate=FlightSides[side].X+FlightSides[side].Y>0?64:0;
                    if(!(Math.Abs((alongZ?point.X:point.Z)-coordinate)>.002))sides[index]|=(byte)(1<<side);
                }
                if(fit is not null&&!IsBuried(index)&&!(normals[index].Y<=.35f)&&
                    !(point.X>6&&64-point.X>6&&point.Z>6&&64-point.Z>6))fit.Add(index);
            }
            int count=indices.Length==0?points.Length:indices.Length;
            for(int i=0;i+2<count;i+=3)for(int edge=0;edge<3;edge++)
            {
                int a=indices.Length==0?i+edge:indices[i+edge];
                int b=indices.Length==0?i+(edge+1)%3:indices[i+(edge+1)%3];
                int shared=sides[a]&sides[b];
                if(shared==0)continue;
                // Terrain material extends below the surface for blending.
                // Those buried cave-wall edges do not border the heightfield
                // and must not be fitted or bridged up to it.
                if(IsBuried(a)&&IsBuried(b))continue;
                if(normals.Length>0&&normals[a].Y+normals[b].Y<.4f)
                {
                    if(steep is not null)for(int side=0;side<FlightSides.Length;side++)
                        if((shared&(1<<side))!=0)steep.Add(new(side,points[a],points[b],false,false));
                    continue;
                }
                for(int side=0;side<FlightSides.Length;side++)
                    if((shared&(1<<side))!=0)edges.Add(new(side,points[a],points[b],
                        !IsBuried(a)&&(normals.Length==0||normals[a].Y>.35f),
                        !IsBuried(b)&&(normals.Length==0||normals[b].Y>.35f)));
            }
            return fit?.ToArray();
        }

        // Uploaded cave sources are immutable. Only the displayed fitted mesh
        // changes; a replacement source gets a new cache record. Cache ordered
        // local edges, never sampled neighbouring terrain or the exposed mask.
        internal void PrepareLocalBorders(Godot.Collections.Dictionary? sourceArrays=null)
        {
            if(localBorders is not null||!HasGround)return;
            var edges=new List<LocalBorder>();
            fittingVertices=new int[groundSurfaces.Length][];
            for(int surface=0;surface<groundSurfaces.Length;surface++)
            {
                if(!groundSurfaces[surface])continue;
                bool trace=OS.GetCmdlineUserArgs().Contains("trace");
                ulong started=trace?Time.GetTicksUsec():0;
                bool supplied=sourceArrays is not null&&sourceArrays.ContainsKey(surface);
                using var arrays=supplied?sourceArrays![surface].AsGodotArray():Original.SurfaceGetArrays(surface);
                if(!supplied)SurfaceReadbacks++;
                var points=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var indices=arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
                var normals=arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                var depthKey=$"cave_buried_vertices_{surface}";
                var buried=Original.HasMeta(depthKey)?Original.GetMeta(depthKey).AsByteArray():Array.Empty<byte>();
                ulong decoded=trace?Time.GetTicksUsec():0;
                fittingVertices[surface]=Classify(points,indices,normals,buried,edges,null);
                if(trace)
                {
                    ulong ended=Time.GetTicksUsec();
                    if(ended-started>12000)GD.Print($"Cave border classify vertices={points.Length} decode_ms={(decoded-started)/1000.0:F1} classify_ms={(ended-decoded)/1000.0:F1}");
                }
            }
            localBorders=edges.ToArray();
        }

        internal void AppendBorders(MeshInstance3D node,int exposedSides,float size,List<CaveBorder> output)
        {
            if(exposedSides==0||!HasGround)return;
            PrepareLocalBorders();
            var origin=node.GlobalPosition;
            foreach(var edge in localBorders!)Append(edge);
            void Append(LocalBorder edge)
            {
                if((exposedSides&(1<<edge.Side))==0)return;
                var side=FlightSides[edge.Side];bool alongZ=side.X!=0;
                float coordinate=side.X+side.Y>0?64:0;
                var p=edge.Start+origin;var q=edge.End+origin;
                float from=alongZ?p.Z:p.X,to=alongZ?q.Z:q.X;
                // Keep these tests after world translation: large-coordinate
                // float rounding must match the original triangle traversal.
                if(Math.Abs(to-from)<.001)return;
                bool fitP=edge.FitStart,fitQ=edge.FitEnd;
                if(to<from){(p,q,from,to)=(q,p,to,from);(fitP,fitQ)=(fitQ,fitP);}
                float line=(alongZ?origin.X:origin.Z)+coordinate;
                for(int cell=Mathf.FloorToInt(from/size);cell*size<to;cell++)
                {
                    float left=Math.Max(from,cell*size),right=Math.Min(to,(cell+1)*size);
                    int opposite=Mathf.FloorToInt(line/size)+(side.X+side.Y<0?-1:0);
                    float first=(left-from)/(to-from),last=(right-from)/(to-from);
                    output.Add(new CaveBorder(node,edge.Side,alongZ,line,alongZ?new(opposite,cell):new(cell,opposite),
                        p.Lerp(q,first),p.Lerp(q,last),p,q,fitP,fitQ,first,last));
                }
            }
        }
    }
    private readonly Dictionary<MeshInstance3D,CaveBorderMesh> caveBorderMeshes = new();
    internal int CaveBorderSegments => caveBorders.Count;
    internal int UncoveredCaveBorderSegments { get; private set; }
    // Optional geometry diagnostics compare the immutable boundary; they
    // never fit, upload or bridge a replacement surface.
    internal float MaximumCaveBorderCorrection { get; private set; }
    internal string MaximumCaveBorderCorrectionLocation { get; private set; } = "";
    internal float MaximumCavePreviewSourceError { get; private set; }
    internal Vector2I? FirstUncoveredCaveBorderCell {get;private set;}
    private Godot.Collections.Dictionary? caveBorderColumns;
    private float caveBorderCellSize;
    private bool caveBorderGeometryInspected;
    internal bool CaveBoundaryGeometryInspected=>caveBorderGeometryInspected;
    internal IReadOnlyList<CaveBorder> CachedCaveBorders=>caveBorders;
    internal IReadOnlyDictionary<MeshInstance3D,CaveBorderMesh> CachedCaveBorderSources=>caveBorderMeshes;
    internal bool CaveBorderDrawsColumn(Vector2I column)=>drawnCaveColumns.Contains(column);
    private void ReleaseCaveBorderReferences()
    {
        caveBorders.Clear();caveBorderNodes.Clear();drawnCaveColumns.Clear();
        caveBorderMeshes.Clear();caveBorderColumns=null;caveBorderCellSize=0;caveBorderGeometryInspected=false;
    }
    internal bool CanPrewarmCaveBorders
    {
        get
        {
            if(!nested_rings||authority_only||ringLayout is null||!OS.GetCmdlineUserArgs().Contains("trace-seam"))return false;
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
    internal void RefreshCaveBorders(PredatorIsle.Caves.CaveSurfaceTransaction cut,float size,bool inspectGeometry=true)
    {
        bool changed=caveBorderColumns==null||caveBorderCellSize!=size||!caveBorderColumns.RecursiveEqual(cut.columns)||
            cut.patches.Count!=caveBorderNodes.Count||inspectGeometry&&!caveBorderGeometryInspected;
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
            caveBorderGeometryInspected=inspectGeometry;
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
                if(!inspectGeometry)continue;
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
        MaximumCaveBorderCorrection=0;MaximumCaveBorderCorrectionLocation="";MaximumCavePreviewSourceError=0;
        var cut=_cave_streamer?._surface_transaction;
        if(cut is null||!cut.committed){ReleaseCaveBorderReferences();return;}
        float size=(float)ringLayout!.BaseSize;
        if(size>64||64%size!=0)return;
        bool inspect=OS.GetCmdlineUserArgs().Contains("trace-seam");
        RefreshCaveBorders(cut,size,inspect);
        // The replacement and its retained terrain rim were extracted from
        // the same one-metre triangle surface. Do not move an already uploaded
        // cave toward a temporary LOD or append vertical corrective triangles:
        // either operation creates geometry absent from physical collision.
        // Boundary records remain useful for diagnostics and ownership checks.
        if(!inspect)
        {
            foreach(var cell in CanonicalCaveRimCells(cut.columns,size))if(!HasExactCaveRim(cell))
            {UncoveredCaveBorderSegments++;FirstUncoveredCaveBorderCell??=cell;}
            return;
        }
        foreach(var edge in caveBorders)
        {
            if(!HasExactCaveRim(edge.Neighbor))
            {
                UncoveredCaveBorderSegments++;FirstUncoveredCaveBorderCell??=edge.Neighbor;
                continue;
            }
            if(!inspect||SurfaceAt(edge.Neighbor) is not {} surface)continue;
            double from=edge.AlongZ?edge.Start.Z:edge.Start.X;
            double to=edge.AlongZ?edge.End.Z:edge.End.X;
            foreach(double t in new[]{from,(from+to)*.5,to})
            {
                var ground=SurfacePoint(surface,edge.AlongZ,edge.Line,t);
                var cave=edge.Start.Lerp(edge.End,(float)((t-from)/(to-from)));
                float difference=Math.Abs(ground.Y-cave.Y);
                if(difference<=MaximumCaveBorderCorrection)continue;
                MaximumCaveBorderCorrection=difference;
                MaximumCaveBorderCorrectionLocation=$"cell={edge.Node.GetMeta("cave_cell")} rim={edge.Neighbor} terrain={ground} cave={cave}";
            }
        }
        if(ringMeasureThreadCpu&&previewDiagnosticFrame?.Seams is {} diagnostic)
        {diagnostic.CaveNodes=caveBorderMeshes.Count;diagnostic.CaveBorders=caveBorders.Count;}
    }

    // Retained as a numerical compatibility oracle for historic diagnostic
    // receipts. Production never applies this render-only fitting algorithm.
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

    internal static (Vector3 Start,Vector3 End) FittedCaveBorderEndpoints(CaveBorder edge,float[] profile,Vector3 offset)
    {
        var start=edge.SourceStart-offset;var end=edge.SourceEnd-offset;
        if(edge.FitStart)FitCaveVertex(ref start,profile);
        if(edge.FitEnd)FitCaveVertex(ref end,profile);
        return(start.Lerp(end,edge.StartFraction)+offset,start.Lerp(end,edge.EndFraction)+offset);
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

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
    private Vector3[] uploadedSeamNormals=Array.Empty<Vector3>();
    private readonly List<Vector3> previewSeamNormals=new();
    // Private main-thread scratch only. Published mesh arrays never alias it.
    private readonly HashSet<Vector2I> previewSeamCells=new();
    private readonly Dictionary<Vector2I,DrawSurface?> previewSeamSamples=new();
    private readonly List<Vector3> previewSeamVertices=new();
    private readonly List<double> previewSeamKnots=new(128);
    private StandardMaterial3D? seamMaterial;
    internal readonly record struct DrawSurface(TerrainRingMeshGeometry.Data Data,Vector3[] Vertices,bool Preview);
    // Only the currently displayed cave's bordering surfaces and bridge
    // vertices are retained. Unrelated horizon publications cannot invalidate
    // these immutable inputs, while a changed draw lattice always does.
    private Dictionary<Vector2I,DrawSurface?> cachedCaveSeamInputs=new(),nextCaveSeamInputs=new();
    private readonly List<Vector3> cachedCaveSeamVertices=new();
    private readonly Dictionary<MeshInstance3D,Vector3> caveBorderOrigins=new();
    private bool caveSeamCacheReady;
    internal static bool SameCaveSeamInputs(IReadOnlyDictionary<Vector2I,DrawSurface?> previous,
        IReadOnlyDictionary<Vector2I,DrawSurface?> next)
    {
        if(previous.Count!=next.Count)return false;
        foreach(var pair in previous)
        {
            if(!next.TryGetValue(pair.Key,out var candidate))return false;
            if(pair.Value is {} a)
            {
                if(candidate is not {} b||!ReferenceEquals(a.Data,b.Data)||
                    !ReferenceEquals(a.Vertices,b.Vertices)||a.Preview!=b.Preview)return false;
            }
            else if(candidate is not null)return false;
        }
        return true;
    }
    private void InvalidateCaveSeamGeometry()
    {
        caveSeamCacheReady=false;cachedCaveSeamInputs.Clear();nextCaveSeamInputs.Clear();cachedCaveSeamVertices.Clear();
    }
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
        var cells=previewSeamCells;var sampled=previewSeamSamples;var vertices=previewSeamVertices;var surfaceNormals=previewSeamNormals;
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
                AddSeam(vertices,surfaceNormals,a,b,alongZ,line,start,start+size,previewSeamKnots);
            }
        }
        if(ringMeasureThreadCpu)
        {
            if(previewDiagnosticFrame?.Seams is {} ordinaryDiagnostic)ordinaryDiagnostic.OrdinaryVertices=vertices.Count;
            CapturePreviewSeamDiagnosticPhase("ordinary_geometry");
        }
        AddCaveTerrainSeams(vertices);
        while(surfaceNormals.Count<vertices.Count)surfaceNormals.Add(Vector3.Up);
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
            System.Runtime.InteropServices.CollectionsMarshal.AsSpan(vertices).SequenceEqual(uploadedSeamVertices) &&
            System.Runtime.InteropServices.CollectionsMarshal.AsSpan(surfaceNormals).SequenceEqual(uploadedSeamNormals))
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
        var normals=surfaceNormals.ToArray();
        arrays[(int)Mesh.ArrayType.Normal]=normals;
        var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        previewSeams.Mesh=mesh;uploadedSeamVertices=packedVertices;uploadedSeamNormals=normals;previewSeams.Show();
        if(ringMeasureThreadCpu&&previewDiagnosticFrame?.Seams is {} uploadDiagnostic)uploadDiagnostic.SeamMeshUploaded=true;
        }
        finally
        {
            if(ringMeasureThreadCpu)CapturePreviewSeamDiagnosticPhase("mesh_upload");
            // Release references even when a publication is rejected. Keep
            // only bounded backing storage and never retain an old surface.
            cells.Clear();sampled.Clear();vertices.Clear();surfaceNormals.Clear();previewSeamKnots.Clear();
            if(cells.EnsureCapacity(0)>32768)cells.TrimExcess();
            if(sampled.EnsureCapacity(0)>65536)sampled.TrimExcess();
            if(vertices.Capacity>262144)vertices.Capacity=0;
            if(surfaceNormals.Capacity>262144)surfaceNormals.Capacity=0;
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
        foreach(var cell in CaveRimCells(columns,(int)(64/size)))
            if(SurfaceAt(cell) is null)return false;
        return true;
    }

    private static IEnumerable<Vector2I> CaveRimCells(Godot.Collections.Dictionary columns,int span)
    {
        foreach(var raw in columns.Keys)
        {
            var column=raw.AsVector2I();
            foreach(var side in FlightSides)
            {
                if(columns.ContainsKey(column+side))continue;
                for(int i=0;i<span;i++)
                    yield return new Vector2I(column.X*span+(side.X<0?-1:side.X>0?span:i),
                        column.Y*span+(side.Y<0?-1:side.Y>0?span:i));
            }
        }
    }

    // The publication gate uses displayed coverage, not merely a generated
    // mesh. Resolve just the missing external cells to their canonical owner
    // in the current request; neither the interior nor already-drawn rim
    // requires an additional urgent terrain product.
    internal void CollectMissingEntranceRimOwners(Godot.Collections.Dictionary columns,
        TerrainRingLayout.Plan requested,HashSet<Vector3I> owners,
        Vector2I previewCenter=default,HashSet<Vector2I>? previews=null)
    {
        double size=requested.BaseSize;
        if(size<=0||size>64||64%size!=0)return;
        foreach(var cell in CaveRimCells(columns,(int)(64/size)))
        {
            if(SurfaceAt(cell) is not null)continue;
            if(requested.Owner((cell.X+.5)*size,(cell.Y+.5)*size) is not {} owner)continue;
            owners.Add(owner.Key);
            // Cover this exact 32 m rim cell while its much larger owner is
            // still assembling. The normal preview owns visual and physical
            // ground until terrain can replace it without exposing a gap.
            if(previews is not null&&owner.Key.Z>0&&
                Math.Max(Math.Abs(cell.X-previewCenter.X),Math.Abs(cell.Y-previewCenter.Y))<=FineRimRadius)
                previews.Add(cell);
        }
    }

    // Coarse ground is sufficient to keep a mouth covered during loading,
    // but near the camera it can diverge greatly from the cave's sampled
    // terrain. Request fine support separately without turning it into an
    // entrance-publication barrier.
    internal bool HasNearbyFineCaveRim(Godot.Collections.Dictionary columns,Vector3 point)
    {
        if(ringLayout is null||columns.Count==0||!point.IsFinite())return true;
        float size=(float)ringLayout.BaseSize;
        if(size<=0||size>64||64%size!=0)return true;
        var center=new Vector2I(Mathf.FloorToInt(point.X/size),Mathf.FloorToInt(point.Z/size));
        foreach(var cell in NearbyCaveRimCells(columns,size,center,center))
            if(SurfaceAt(cell) is not {} surface||surface.Data.Patch.Key.Z!=0)return false;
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
    // Largest pre-fit vertical difference is useful when coverage exists but
    // a mismatched surface would require an extreme, visibly stretched seam.
    internal float MaximumCaveBorderCorrection { get; private set; }
    internal string MaximumCaveBorderCorrectionLocation { get; private set; } = "";
    internal float MaximumCavePreviewSourceError { get; private set; }
    internal Vector2I? FirstUncoveredCaveBorderCell {get;private set;}
    private Godot.Collections.Dictionary? caveBorderColumns;
    private float caveBorderCellSize;
    internal IReadOnlyList<CaveBorder> CachedCaveBorders=>caveBorders;
    internal IReadOnlyDictionary<MeshInstance3D,CaveBorderMesh> CachedCaveBorderSources=>caveBorderMeshes;
    internal bool CaveBorderDrawsColumn(Vector2I column)=>drawnCaveColumns.Contains(column);
    private void ReleaseCaveBorderReferences()
    {
        caveBorders.Clear();caveBorderNodes.Clear();drawnCaveColumns.Clear();
        caveBorderOrigins.Clear();InvalidateCaveSeamGeometry();
        caveBorderMeshes.Clear();caveBorderColumns?.Dispose();caveBorderColumns=null;caveBorderCellSize=0;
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
        caveBorderColumns?.Dispose();caveBorderColumns=null;InvalidateCaveSeamGeometry();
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
                if(node!=caveBorderNodes[i]||!caveBorderOrigins.TryGetValue(node,out var origin)||origin!=node.GlobalPosition||
                    caveBorderMeshes.TryGetValue(node,out var source)&&node.Mesh!=source.Displayed)
                {changed=true;break;}
            }
        if(changed)
        {
            InvalidateCaveSeamGeometry();
            caveBorderColumns?.Dispose();caveBorderColumns=cut.columns.Duplicate();
            caveBorderCellSize=size;
            caveBorderNodes.Clear();caveBorderOrigins.Clear();
            drawnCaveColumns.Clear();
            foreach(var old in caveBorderMeshes.Keys.ToArray())
                if(!GodotObject.IsInstanceValid(old) || !cut.patches.Contains(old))caveBorderMeshes.Remove(old);
            caveBorders.Clear();
            foreach (var raw in cut.patches)
            {
                var node=raw.As<MeshInstance3D>();
                caveBorderNodes.Add(node);caveBorderOrigins[node]=node.GlobalPosition;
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
        void ResetMetrics()
        {
            UncoveredCaveBorderSegments=0;FirstUncoveredCaveBorderCell=null;MaximumCaveBorderCorrection=0;
            MaximumCaveBorderCorrectionLocation="";MaximumCavePreviewSourceError=0;
        }
        var cut = _cave_streamer?._surface_transaction;
        if(cut is null||!cut.committed){ResetMetrics();ringStream?.RequireUrgentCaveRims(Array.Empty<Vector2I>());ReleaseCaveBorderReferences();return;}
        float size=(float)ringLayout!.BaseSize;
        if(size>64||64%size!=0){ResetMetrics();InvalidateCaveSeamGeometry();return;}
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
        // The detailed worst-edge report samples terrain and formats a large
        // diagnostic string repeatedly as the maximum changes. Keep it out of
        // ordinary timing runs so profiling does not manufacture frame stalls.
        bool traceBorder=OS.GetCmdlineUserArgs().Contains("trace")||OS.GetCmdlineUserArgs().Contains("trace-seam");
        var surfaces=nextCaveSeamInputs;surfaces.Clear();
        foreach(var edge in caveBorders)
            if(!surfaces.ContainsKey(edge.Neighbor))surfaces[edge.Neighbor]=SurfaceAt(edge.Neighbor);
        if(!traceBorder&&caveSeamCacheReady&&SameCaveSeamInputs(cachedCaveSeamInputs,surfaces))
        {
            // Keep the existing fitting profiles, urgent-rim request and
            // diagnostics: they describe precisely these same inputs.
            vertices.AddRange(cachedCaveSeamVertices);surfaces.Clear();return;
        }
        caveSeamCacheReady=false;cachedCaveSeamInputs.Clear();cachedCaveSeamVertices.Clear();
        ResetMetrics();int bridgeStart=vertices.Count;
        var profiles=new Dictionary<MeshInstance3D,float[]>();
        var urgentRims=new HashSet<Vector2I>();
        foreach(var edge in caveBorders)
        {
            var visible=surfaces[edge.Neighbor];
            if(visible is not {} terrain)
            {
                UncoveredCaveBorderSegments++;
                FirstUncoveredCaveBorderCell??=edge.Neighbor;
                continue;
            }
            double start=edge.AlongZ?edge.Start.Z:edge.Start.X,end=edge.AlongZ?edge.End.Z:edge.End.X;
            var offset=caveBorderOrigins[edge.Node];
            double origin=edge.AlongZ?offset.Z:offset.X;
            if(!profiles.TryGetValue(edge.Node,out var profile))
                profiles[edge.Node]=profile=caveBorderMeshes[edge.Node].BeginProfile(samples*4*4);
            int first=Math.Clamp((int)Math.Ceiling(start-origin-.002),0,64);
            int last=Math.Clamp((int)Math.Floor(end-origin+.002),0,64);
            for(int station=first;station<=last;station++)
            {
                double t=origin+station;
                float target=SurfacePoint(terrain,edge.AlongZ,edge.Line,t).Y-offset.Y;
                float original=Mathf.Lerp(edge.Start.Y,edge.End.Y,(float)Math.Clamp((t-start)/(end-start),0,1))-offset.Y;
                var originalData=terrain.Preview&&terrain.Data.Patch.Key.Z>0
                    ?middleSources.GetValueOrDefault(terrain.Data.Patch.Key)??terrain.Data:terrain.Data;
                if(traceBorder&&terrain.Preview&&originalData.Products is {} sourceProducts)
                {
                    float sourceY=SurfacePoint(new DrawSurface(terrain.Data,sourceProducts.Vertices,false),edge.AlongZ,edge.Line,t).Y;
                    MaximumCavePreviewSourceError=Math.Max(MaximumCavePreviewSourceError,Math.Abs(sourceY-(target+offset.Y)));
                }
                float correction=Math.Abs(target-original);
                // Bridges on steep or mixed-normal edges can also span a
                // large gap even when neither endpoint is eligible for vertex
                // fitting. Request the same fine terrain for those edges.
                if(correction>4)urgentRims.Add(edge.Neighbor);
                if(correction>MaximumCaveBorderCorrection)
                {
                    MaximumCaveBorderCorrection=correction;
                    if(traceBorder)
                    {
                        var samplePoint=edge.AlongZ?new Vector3((float)edge.Line,0,(float)t):new Vector3((float)t,0,(float)edge.Line);
                        double canonicalHeight=get_height_at(samplePoint),sourceHeight=double.NaN;
                        if(originalData.Products is {} products)
                            sourceHeight=SurfacePoint(new DrawSurface(originalData,products.Vertices,false),edge.AlongZ,edge.Line,t).Y;
                        var data=terrain.Data;var axis=data.Topology.Axis.Span;double scale=data.Topology.Denominator/data.Patch.Size;
                        int ix=Segment(axis,Math.Clamp((samplePoint.X-data.Patch.OriginX)*scale,axis[0],axis[^1]));
                        int iz=Segment(axis,Math.Clamp((samplePoint.Z-data.Patch.OriginZ)*scale,axis[0],axis[^1]));
                        int vertex=iz*axis.Length+ix;double unit=data.Patch.Size/data.Topology.Denominator;
                        double vx=data.Patch.OriginX+axis[ix]*unit,vz=data.Patch.OriginZ+axis[iz]*unit;
                        double vertexCanonical=get_height_at(new Vector3((float)vx,0,(float)vz));
                        double vx1=data.Patch.OriginX+axis[ix+1]*unit,vz1=data.Patch.OriginZ+axis[iz+1]*unit;
                        string cornerHeights=string.Join(",",new[]{(vertex,vx,vz),(vertex+1,vx1,vz),
                            (vertex+axis.Length,vx,vz1),(vertex+axis.Length+1,vx1,vz1)}.Select(corner=>
                            $"{terrain.Vertices[corner.Item1].Y:F2}/{get_height_at(new Vector3((float)corner.Item2,0,(float)corner.Item3)):F2}/{_get_height(corner.Item2,corner.Item3):F2}@{corner.Item2:R},{corner.Item3:R}"));
                        MaximumCaveBorderCorrectionLocation=$"cave={edge.Node.GetMeta("cave_cell")} neighbor={edge.Neighbor} side={edge.Side} line={edge.Line:F1} station={t:F1} cave_y={original+offset.Y:F2} terrain_y={target+offset.Y:F2} source_y={sourceHeight:F2} canonical_y={canonicalHeight:F2} terrain_patch={data.Patch.Key} preview={terrain.Preview} edge={edge.SourceStart}->{edge.SourceEnd} edge_ground={get_height_at(edge.SourceStart):F2}/{get_height_at(edge.SourceEnd):F2} fit={edge.FitStart}/{edge.FitEnd} vertex=({vx:F1},{vz:F1}) vertex_y={terrain.Vertices[vertex].Y:F2} vertex_canonical={vertexCanonical:F2} spacing={unit*(axis[ix+1]-axis[ix]):F2} corners={cornerHeights} ground={Json.Stringify(GroundPublicationState(edge.Neighbor))}";
                    }
                }
                int index=(edge.Side*samples+station)*4;
                profile[index]=target;
                profile[index+1]=target-original;
                profile[index+2]=1;
            }
        }
        ringStream?.RequireUrgentCaveRims(urgentRims);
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
            var offset = caveBorderOrigins[edge.Node];
            var (startPoint,endPoint)=FittedCaveBorderEndpoints(edge,profile,offset);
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
                border.ResetProfile();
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
            border.CommitProfile(profile);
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
        for(int i=bridgeStart;i<vertices.Count;i++)cachedCaveSeamVertices.Add(vertices[i]);
        (cachedCaveSeamInputs,nextCaveSeamInputs)=(nextCaveSeamInputs,cachedCaveSeamInputs);
        caveSeamCacheReady=true;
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
    private static Vector3 SurfaceNormal(DrawSurface surface,Vector3[] normals,Vector3 at)
    {
        var data=surface.Data;
        var axis=data.Topology.Axis.Span;
        double scale=data.Topology.Denominator/data.Patch.Size;
        double u=Math.Clamp((at.X-data.Patch.OriginX)*scale,axis[0],axis[^1]);
        double v=Math.Clamp((at.Z-data.Patch.OriginZ)*scale,axis[0],axis[^1]);
        int i=Segment(axis,u),j=Segment(axis,v),n=axis.Length,k=j*n+i;
        float x=(float)((u-axis[i])/(axis[i+1]-axis[i]));
        float z=(float)((v-axis[j])/(axis[j+1]-axis[j]));
        return (x+z<=1
            ? normals[k]*(1-x-z)+normals[k+1]*x+normals[k+n]*z
            : normals[k+n+1]*(x+z-1)+normals[k+1]*(1-z)+normals[k+n]*(1-x)).Normalized();
    }

    private static void AddSeam(List<Vector3> output,List<Vector3> normals,DrawSurface a,DrawSurface b,bool alongZ,double line,double start,double end,List<double> knots)
    {
        knots.Clear();knots.Add(start);knots.Add(end);
        AddKnots(knots,a,alongZ,line,start,end);AddKnots(knots,b,alongZ,line,start,end);
        SortPreviewKnots(knots);
        Vector3 At(DrawSurface surface,double t)=>SurfacePoint(surface,alongZ,line,t);
        Vector3 prevA=At(a,start),prevB=At(b,start);
        var aNormals=a.Data.Products?.Normals??a.Data.Arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        var bNormals=b.Data.Products?.Normals??b.Data.Arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        Vector3 normalA=SurfaceNormal(a,aNormals,prevA),normalB=SurfaceNormal(b,bNormals,prevB);
        foreach(double t in knots)
        {
            if(t==start)continue;
            Vector3 nextA=At(a,t),nextB=At(b,t);
            int first=output.Count;
            AppendSeam(output,prevA,prevB,nextA,nextB);
            Vector3 nextNormalA=SurfaceNormal(a,aNormals,nextA),nextNormalB=SurfaceNormal(b,bNormals,nextB);
            if(output.Count>first)
            {
                normals.Add(normalA);normals.Add(normalB);normals.Add(nextNormalA);
                normals.Add(nextNormalA);normals.Add(normalB);normals.Add(nextNormalB);
            }
            prevA=nextA;prevB=nextB;normalA=nextNormalA;normalB=nextNormalB;
        }
    }
}

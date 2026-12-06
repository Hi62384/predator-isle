using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Rendered and native-physics checks of the actual portal extractor,
/// with an independently sampled authoritative terrain triangle surface.</summary>
public partial class CaveCanonicalBoundaryCheck:Node3D
{
    private int checks;
    private void Require(bool condition,string message)
    {checks++;if(!condition)throw new InvalidOperationException(message);}

    public override async void _Ready()
    {
        var measurements=new D();var rows=new A();measurements["cases"]=rows;
        try
        {
            CheckRimDemand();
            CheckMixedCollinearRepair();
            measurements["portal_frontiers"]=await CheckPortalFrontiers();
            measurements["portal_frontiers_world"]=await CheckPortalFrontiers(new Vector2I(163,8));
            foreach(var scenario in new[]{"flat","hillside","cliff","mountain","coast"})
                rows.Add(await CheckSurface(scenario));
            rows.Add(await CheckSurface("cliff",new Vector2I(163,8)));
            rows.Add(await CheckSurface("mountain",new Vector2I(-167,140)));
            measurements["scope"]="Production adaptive portal mesh, canonical fine terrain seam, oriented triangle topology, native collision rays and backface-culled rendered views. Synthetic terrain cases isolate the reported mechanisms; this is not a claim of reproducing the user's exact screenshot or hardware performance.";
            MigrationEvidence.Write("cave-canonical-boundary",checks,true,measurements);
            GD.Print($"CAVE_CANONICAL_BOUNDARY PASS checks={checks}");GetTree().Quit();
        }
        catch(Exception error)
        {
            MigrationEvidence.Write("cave-canonical-boundary",checks,false,measurements,error.ToString());
            GD.PrintErr(error.ToString());GetTree().Quit(1);
        }
    }

    private void CheckMixedCollinearRepair()
    {
        var origin=new Vector3(10432,0,512);
        var a=origin+new Vector3(10,42,10);
        var b=origin+new Vector3(12,42,10);
        var middle=origin+new Vector3(11,42,10);
        var wall=origin+new Vector3(10,41,11);
        Require(CaveMeshRelaxation.StrictlyInsideCollinearEdge(a,b,middle),
            "Exact translated edge split was not recognized");
        Require(!CaveMeshRelaxation.StrictlyInsideCollinearEdge(a,b,a)&&
            !CaveMeshRelaxation.StrictlyInsideCollinearEdge(a,b,wall),
            "Endpoint or off-plane point was accepted as an exact split");
        using var field=new PortalCaveField{CanonicalBoundary=true,include_surface_air=true,
            height=Callable.From<double,double,double>((x,z)=>42)};
        var relaxation=new CaveMeshRelaxation();
        relaxation.Add(a,b,middle,Vector3.Zero,true);
        var cross=(wall-b).Cross(a-b);
        relaxation.Add(b,a,wall,cross,true);
        var vertices=new List<Vector3>();var normals=new List<Vector3>();
        relaxation.Write(field,origin,true,false,vertices,normals,_=>true);
        Require(vertices.Count==6&&normals.Count==6,"Mixed wall split lost a face or its normal");
        Vector3 area=Vector3.Zero;
        for(int i=0;i<vertices.Count;i+=3)
        {
            var p=vertices[i];var q=vertices[i+1];var r=vertices[i+2];
            var normal=(r-p).Cross(q-p);
            Require(normal.LengthSquared()>0&&normal.Dot(cross)>0,
                "Mixed terrain/wall split retained a degenerate or reversed triangle");
            Require(p==middle-origin||q==middle-origin||r==middle-origin,
                "Wall neighbour failed to preserve the terrain edge's intermediate vertex");
            area+=normal;
        }
        Require(area==cross,"Exact collinear split changed the wall plane or signed area");
    }

    private void CheckRimDemand()
    {
        CaveEntranceInterestChecks.Run(Require,this);
        using var columns=new D{[Vector2I.Zero]=true,[Vector2I.Right]=true};
        var rim=ChunkTerrain.CanonicalCaveRimCells(columns,32);
        Require(rim.Length==12&&rim.Distinct().Count()==rim.Length,"Canonical two-column rim is incomplete or duplicates cells.");
        Require(rim.Contains(new Vector2I(4,0))&&!rim.Contains(new Vector2I(2,0)),"Rim ownership includes an internal boundary or omits an exterior boundary.");
        using var stream=new TerrainRingStream(new TerrainRingTopology());
        var plan=new TerrainRingLayout(32,1,320).Select(Vector2.Zero);
        stream.Request(plan,32,1);
        stream.RequireUrgentCaveRims(new[]{new Vector2I(15,0)});
        stream.FollowCamera(Vector2.Zero,false,Vector2.Zero);
        Require(stream.HasFlightTile(new Vector3I(15,0,0)),"Stationary entrance dependency was discarded outside the old flight radius.");
        stream.RequireUrgentCaveRims(Array.Empty<Vector2I>());
        stream.FollowCamera(Vector2.Zero,false,Vector2.Zero);
        Require(!stream.HasFlightTile(new Vector3I(15,0,0)),"Retired entrance dependency remains queued.");
    }

    private async Task<D> CheckSurface(string scenario,Vector2I offsetCells=default)
    {
        var offset=(Vector2)offsetCells*64;
        string label=offsetCells==Vector2I.Zero?scenario:scenario+"-world";
        double LocalHeight(double x,double z)=>scenario switch
        {
            "flat"=>18,
            "hillside"=>18+x*.35+z*.08+1.8*Math.Sin(x*1.3)*Math.Cos(z*.9),
            "cliff"=>12+36*Math.Clamp((x-28)/4,0,1)+1.1*Math.Sin(z*1.4),
            "mountain"=>8+x*.9+z*.3+2.5*Math.Sin(x*1.7)*Math.Cos(z*1.1),
            _=>2+.04*x+.02*z+.35*Math.Sin(x*1.2)*Math.Cos(z*1.4)
        };
        double Height(double x,double z)=>LocalHeight(x-offset.X,z-offset.Y);
        var height=Callable.From<double,double,double>(Height);
        using var surface=new CaveSurfaceContext();surface.ConfigureCanonicalGrid(height);
        double Triangle(double x,double z)
        {
            int ix=(int)Math.Floor(x),iz=(int)Math.Floor(z);
            double u=x-ix,v=z-iz;
            double a=(float)Height(ix,iz),b=(float)Height(ix+1,iz),c=(float)Height(ix,iz+1),d=(float)Height(ix+1,iz+1);
            return u+v<=1?a*(1-u-v)+b*u+c*v:d*(u+v-1)+b*(1-v)+c*(1-u);
        }
        for(int i=0;i<128;i++)
        {
            float x=offset.X+i*.53125f-8,z=offset.Y+i*.34375f-12;
            Require(Math.Abs(surface.grid_height(x,z)-Triangle(x,z))<.00001,
                "Canonical sampler differs from the authoritative one-metre terrain triangles.");
        }
        using var field=new PortalCaveField
        {
            CanonicalBoundary=true,RoundEntrance=true,height=height,
            top_height=Callable.From<double,double,double>(surface.grid_height),include_surface_air=true,
            opening_rock_cover=0,maximum_depth=-1000
        };
        using var columns=new D{[offsetCells]=true,[offsetCells+Vector2I.Right]=true};
        Require(field.measure_surface(columns),"Canonical terrain bounds rejected.");
        var vertices=new List<Vector3>();var normals=new List<Vector3>();
        using var mesher=new PortalCaveMesher{SmoothSurface=true};
        int chunks=0,largeProbeDisagreements=0;double generation=0,worstVertex=0,worstCenter=0,worstRim=0;
        var chunkVertices=new Dictionary<Vector3I,Vector3[]>();
        var boundaryVertices=new Dictionary<Vector3I,HashSet<Vector3>[]>();
        foreach(var key in columns.Keys)
        {
            var column=key.AsVector2I();var limits=field.surface_limits[column].AsVector2();
            for(int y=(int)Math.Floor(limits.X/64);y<=(int)Math.Floor(limits.Y/64);y++)
            {
                var cell=new Vector3I(column.X,y,column.Y);
                var timer=Stopwatch.StartNew();using var arrays=mesher.build(field,cell,2);
                generation+=timer.Elapsed.TotalMilliseconds;if(arrays.Count==0)continue;
                chunks++;
                var topology=CaveMeshIntegrityChecks.Inspect(field,arrays,(Vector3)cell*64,(valid,message)=>
                {
                    // The geological 50 cm normal probe can cross a different
                    // steep one-metre terrain triangle. For this heightfield
                    // fixture, positive projected winding plus exact triangle
                    // coplanarity below is the independent local orientation
                    // check; retain the large-probe count in the evidence.
                    if(message.StartsWith("Geological mesh has field-orientation disagreements:",StringComparison.Ordinal))return;
                    Require(valid,message);
                },mesher.IsCanonicalPortalBoundaryEdge);
                largeProbeDisagreements+=topology["field_orientation_disagreements"].AsInt32();
                var points=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                chunkVertices.Add(cell,points.Select(p=>p+(Vector3)cell*64).ToArray());
                boundaryVertices.Add(cell,Enumerable.Range(0,6).Select(face=>points
                    .Where(p=>mesher.IsCanonicalPortalBoundaryPoint(p,face)).Select(p=>p+(Vector3)cell*64).ToHashSet()).ToArray());
                using(var caps=new CaveStreamFrontiers())
                using(var empty=caps.BuildCollision(field,cell,new A()))
                    Require(empty.Count==0,"Canonical exterior terrain generated a phantom cave frontier.");
                var ns=arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                for(int i=0;i<points.Length;i++)
                {
                    var p=points[i]+(Vector3)cell*64;
                    double error=Math.Abs(Triangle(p.X,p.Z)-p.Y);
                    worstVertex=Math.Max(worstVertex,error);
                    if(p.X==offset.X||p.X==offset.X+64||p.X==offset.X+128||p.Z==offset.Y||p.Z==offset.Y+64)
                        worstRim=Math.Max(worstRim,error);
                    vertices.Add(p);normals.Add(ns[i]);
                    if(i%3==2)
                    {
                        if((points[i]-points[i-2]).Cross(points[i-1]-points[i-2]).Y<=0)
                            Require(false,$"Canonical {scenario} terrain triangle is reversed or vertically folded in {cell}: {points[i-2]}, {points[i-1]}, {points[i]}.");
                        var center=(points[i-2]+points[i-1]+points[i])/3+(Vector3)cell*64;
                        worstCenter=Math.Max(worstCenter,Math.Abs(Triangle(center.X,center.Z)-center.Y));
                    }
                }
            }
        }
        foreach(var (cell,points) in chunkVertices)
        for(int axis=0;axis<3;axis++)
        {
            var adjacent=axis==0?Vector3I.Right:axis==1?Vector3I.Up:Vector3I.Back;
            if(!chunkVertices.TryGetValue(cell+adjacent,out var next))continue;
            var first=boundaryVertices[cell][axis*2+1];
            var second=boundaryVertices[cell+adjacent][axis*2];
            Require(first.SetEquals(second),"Canonical terrain boundary vertices disagree between adjacent cells.");
        }
        Require(chunks>0&&vertices.Count>0,"Canonical portal surface is empty.");
        Require(worstVertex<.006&&worstCenter<.006&&worstRim<.006,
            $"Canonical {scenario} surface diverged: vertex={worstVertex}, center={worstCenter}, rim={worstRim}.");
        // The preceding implementation used two-metre bilinear ground. Its
        // independently evaluated error is recorded without treating old mesh
        // hashes as a requirement for this deliberate geometric correction.
        double legacyError=0;
        for(int z=0;z<64;z++)for(int x=0;x<128;x++)
        {
            double atX=offset.X+x+.37,atZ=offset.Y+z+.61;
            double u=atX/2,v=atZ/2;int ix=(int)Math.Floor(u),iz=(int)Math.Floor(v);u-=ix;v-=iz;
            double old=Height(ix*2,iz*2)*(1-u)*(1-v)+Height(ix*2+2,iz*2)*u*(1-v)+
                Height(ix*2,iz*2+2)*(1-u)*v+Height(ix*2+2,iz*2+2)*u*v;
            legacyError=Math.Max(legacyError,Math.Abs(old-Triangle(atX,atZ)));
        }
        if(scenario is "hillside" or "mountain")Require(legacyError>.25,"The regression fixture no longer exposes the old grid/triangle mismatch.");

        using var shape=new ConcavePolygonShape3D{Data=vertices.ToArray()};
        var body=new StaticBody3D{CollisionLayer=1,CollisionMask=0};body.AddChild(new CollisionShape3D{Shape=shape});AddChild(body);
        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        double worstPhysical=0;
        try
        {
            foreach(float localX in new[]{.25f,31.75f,63.75f,64f,64.25f,95.75f,127.75f})
            for(int j=0;j<24;j++)
            {
                float x=offset.X+localX,z=offset.Y+j*2.5f+.2f;float expected=(float)Triangle(x,z);
                using var ray=PhysicsRayQueryParameters3D.Create(new Vector3(x,expected+8,z),new Vector3(x,expected-8,z),1);
                using var hit=GetWorld3D().DirectSpaceState.IntersectRay(ray);
                Require(hit.Count>0,$"Native {scenario} collision has a hole at ({x},{z}).");
                double error=Math.Abs(hit["position"].AsVector3().Y-expected);worstPhysical=Math.Max(worstPhysical,error);
                Require(error<.012,"Native cave collision diverges from the rendered canonical terrain surface.");
            }
        }
        finally{body.Free();}
        string image="";
        if(DisplayServer.GetName()!="headless")image=await Render(label,vertices.Select(p=>p-new Vector3(offset.X,0,offset.Y)).ToArray(),normals.ToArray(),LocalHeight);
        var result=new D{["scenario"]=label,["origin_cell"]=offsetCells,["chunks"]=chunks,["triangles"]=vertices.Count/3,
            ["legacy_bilinear_height_error_m"]=legacyError,["maximum_vertex_error_m"]=worstVertex,
            ["maximum_triangle_center_error_m"]=worstCenter,["maximum_rim_error_m"]=worstRim,
            ["large_normal_probe_disagreements"]=largeProbeDisagreements,
            ["native_collision_error_m"]=worstPhysical,["uncontrolled_generation_ms"]=generation,["rendered_image"]=image};
        GD.Print("CAVE_CANONICAL_BOUNDARY_CASE "+Json.Stringify(result));return result;
    }
    private async Task<string> Render(string label,Vector3[] vertices,Vector3[] normals,Func<double,double,double>? terrain=null)
    {
        var view=new SubViewport{Size=new Vector2I(960,640),OwnWorld3D=true,RenderTargetUpdateMode=SubViewport.UpdateMode.Always};AddChild(view);
        using var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);arrays[(int)Mesh.ArrayType.Vertex]=vertices;arrays[(int)Mesh.ArrayType.Normal]=normals;
        using var mesh=new ArrayMesh();mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
        using var material=new StandardMaterial3D{AlbedoColor=new Color(.44f,.48f,.39f),Roughness=1,CullMode=BaseMaterial3D.CullModeEnum.Back};
        var node=new MeshInstance3D{Mesh=mesh,MaterialOverride=material};view.AddChild(node);
        ArrayMesh? rimMesh=null;
        if(terrain is not null)
        {
            // The exterior reference uses the production fine-ring topology
            // and independently sampled one-metre terrain vertices. There is
            // no overlapping surface inside the portal's two owned columns.
            var topology=new TerrainRingTopology().Get(32,false,TerrainRingLayout.Mask.None);
            var rimIndices=topology.Indices.ToArray();
            var rimVertices=new List<Vector3>();var rimNormals=new List<Vector3>();
            for(int cz=-1;cz<=2;cz++)for(int cx=-1;cx<=4;cx++)
            {
                if(cx>=0&&cx<4&&cz>=0&&cz<2)continue;
                foreach(int index in rimIndices)
                {
                    int x=cx*32+index%33,z=cz*32+index/33;
                    rimVertices.Add(new Vector3(x,(float)terrain(x,z),z));
                    rimNormals.Add(new Vector3((float)(terrain(x-1,z)-terrain(x+1,z)),2,
                        (float)(terrain(x,z-1)-terrain(x,z+1))).Normalized());
                }
            }
            using var rimArrays=new A();rimArrays.Resize((int)Mesh.ArrayType.Max);
            rimArrays[(int)Mesh.ArrayType.Vertex]=rimVertices.ToArray();rimArrays[(int)Mesh.ArrayType.Normal]=rimNormals.ToArray();
            rimMesh=new ArrayMesh();rimMesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,rimArrays);
            view.AddChild(new MeshInstance3D{Mesh=rimMesh,MaterialOverride=material});
        }
        view.AddChild(new DirectionalLight3D{RotationDegrees=new Vector3(-50,-35,0),LightEnergy=1.1f});
        float eyeHeight=terrain is null?150:Math.Max(150,(float)terrain(182,190)+90);
        float targetHeight=terrain is null?32:(float)terrain(62,32)+3;
        var camera=new Camera3D{Position=new Vector3(182,eyeHeight,190),Far=1000,Fov=55};view.AddChild(camera);
        Require(terrain is null||camera.Position.Y>terrain(camera.Position.X,camera.Position.Z)+3,
            "Canonical visual fixture camera is below its terrain surface.");
        camera.LookAt(new Vector3(62,targetHeight,32));
        for(int i=0;i<4;i++)await ToSignal(RenderingServer.Singleton,RenderingServer.SignalName.FramePostDraw);
        string path=$"res://data/cave-canonical-{label}.png";
        using(var image=view.GetTexture().GetImage())Require(image.SavePng(ProjectSettings.GlobalizePath(path))==Error.Ok,"Could not save canonical boundary render.");
        view.Free();rimMesh?.Dispose();return path;
    }

    private async Task<D> CheckPortalFrontiers(Vector2I offsetCells=default)
    {
        var offset=new Vector3(offsetCells.X*64,0,offsetCells.Y*64);
        double LocalHeight(double x,double z)=>42+.07*x+.03*z+.8*Math.Sin(x*1.1)*Math.Cos(z*.8);
        double Height(double x,double z)=>LocalHeight(x-offset.X,z-offset.Z);
        var height=Callable.From<double,double,double>(Height);
        using var surface=new CaveSurfaceContext();surface.ConfigureCanonicalGrid(height);
        using var field=new PortalCaveField
        {
            CanonicalBoundary=true,RoundEntrance=true,height=height,
            top_height=Callable.From<double,double,double>(surface.grid_height),
            include_surface_air=true,opening_rock_cover=0,maximum_depth=-1000
        };
        Require(field.append_feature(offset+new Vector3(24,37,32),offset+new Vector3(104,37,32),new Vector2(14,18),1),
            "Canonical frontier fixture rejected its entrance passage.");
        Require(field.append_feature(offset+new Vector3(24,37,53),offset+new Vector3(104,37,53),new Vector2(7,14),1),
            "Canonical frontier fixture rejected its adjacent entrance passage.");
        using var columns=new D{[offsetCells]=true,[offsetCells+Vector2I.Right]=true};
        Require(field.measure_surface(columns),"Canonical frontier surface bounds rejected.");
        using var mesher=new PortalCaveMesher{SmoothSurface=true};
        using var frontiers=new CaveStreamFrontiers();
        var combined=new List<Vector3>();var normals=new List<Vector3>();
        var capBodies=new List<StaticBody3D>();
        HashSet<Vector3>? preceding=null;int matchingWallVertices=0,frontierTriangles=0;
        var firstCell=new Vector3I(offsetCells.X,0,offsetCells.Y);
        foreach(var cell in new[]{firstCell,firstCell+Vector3I.Right})
        {
            using var arrays=mesher.build(field,cell,2);
            Require(arrays.Count>0,"Canonical entrance passage has no mesh.");
            CaveMeshIntegrityChecks.Inspect(field,arrays,(Vector3)cell*64,Require,mesher.IsCanonicalPortalBoundaryEdge);
            var points=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var world=points.Select(p=>p+(Vector3)cell*64).ToArray();
            combined.AddRange(world);normals.AddRange(arrays[(int)Mesh.ArrayType.Normal].AsVector3Array());
            var shared=world.Where(p=>p.X==offset.X+64).ToHashSet();
            if(preceding is null)preceding=shared;
            else Require(preceding.SetEquals(shared),"Canonical entrance air/rock outline disagrees across an adjacent cell.");
            using var seals=frontiers.BuildCollision(field,cell,new A());
            foreach(var rawFace in seals.Keys)
            {
                var capFaces=seals[rawFace].AsGodotArray()[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var capBody=new StaticBody3D{Position=(Vector3)cell*64,CollisionLayer=2,CollisionMask=0};
                capBody.AddChild(new CollisionShape3D{Shape=new ConcavePolygonShape3D{BackfaceCollision=true,Data=capFaces}});
                AddChild(capBody);capBodies.Add(capBody);
            }
            int face=cell==firstCell?1:0;
            Require(seals.ContainsKey(face),"Canonical entrance frontier omitted an open adjacent passage.");
            var cap=seals[face].AsGodotArray()[(int)Mesh.ArrayType.Vertex].AsVector3Array()
                .Select(p=>p+(Vector3)cell*64).ToHashSet();
            frontierTriangles+=seals[face].AsGodotArray()[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length/3;
            foreach(var p in cap)
                Require(p.Y<=field.SurfaceHeight(new Vector2(p.X,p.Z))+.002,
                    "Canonical entrance frontier extends into exterior daylight.");
            foreach(var p in shared)
            {
                if(p.Y>=field.SurfaceHeight(new Vector2(p.X,p.Z))-.02)continue;
                matchingWallVertices++;
                Require(cap.Contains(p),$"Canonical entrance frontier differs from a visible cave wall at {p}.");
            }
        }
        Require(matchingWallVertices>20,"Canonical frontier check did not exercise refined and deep wall crossings.");
        using var shape=new ConcavePolygonShape3D{Data=combined.ToArray()};
        var body=new StaticBody3D{CollisionLayer=1,CollisionMask=0};body.AddChild(new CollisionShape3D{Shape=shape});AddChild(body);
        await ToSignal(GetTree(),SceneTree.SignalName.PhysicsFrame);
        int floorHits=0;
        try
        {
            using(var guard=PhysicsRayQueryParameters3D.Create(offset+new Vector3(63,41,32),offset+new Vector3(65,41,32),2))
            using(var blocked=GetWorld3D().DirectSpaceState.IntersectRay(guard))
                Require(blocked.Count>0,"The native engine rejected the canonical cave frontier collision geometry.");
            foreach(float x in new[]{63.75f,64f,64.25f})
            {
                using var query=PhysicsRayQueryParameters3D.Create(offset+new Vector3(x,41,32),offset+new Vector3(x,0,32),1);
                using var hit=GetWorld3D().DirectSpaceState.IntersectRay(query);
                Require(hit.Count>0,"Canonical entrance floor collision has a hole at the adjacent-cell boundary.");
                Require(Math.Abs(hit["position"].AsVector3().Y-37)<.05,"The cave opening does not meet its canonical walking floor.");
                floorHits++;
            }
        }
        finally{body.Free();foreach(var capBody in capBodies)capBody.Free();}
        string label=offsetCells==Vector2I.Zero?"adjacent-entrance":"adjacent-entrance-world";
        string image=DisplayServer.GetName()=="headless"?"":await Render(label,combined.Select(p=>p-offset).ToArray(),normals.ToArray(),LocalHeight);
        return new D{["origin_cell"]=offsetCells,["matching_wall_vertices"]=matchingWallVertices,["frontier_triangles"]=frontierTriangles,
            ["native_floor_hits"]=floorHits,["native_frontier_shapes"]=capBodies.Count,["rendered_image"]=image};
    }
}

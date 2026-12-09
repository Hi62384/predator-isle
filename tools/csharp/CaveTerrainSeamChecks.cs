using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using PredatorIsle.Caves;
using PredatorIsle.Terrain;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CaveTerrainSeamChecks
{
    private static readonly Vector2I[] Sides={Vector2I.Left,Vector2I.Right,Vector2I.Up,Vector2I.Down};

    internal static void Run(Node parent,Action<bool,string> require)
    {
        foreach(int sign in new[]{-1,1})
        {
            var column=new Vector2I(sign*10,sign*8);
            var columns=new D{[column]=true,[column+Vector2I.Right]=true};
            var center=column*2;
            var rim=ChunkTerrain.NearbyCaveRimCells(columns,32,center,center).ToArray();
            require(rim.Length==rim.Distinct().Count(),"Cave rim flight candidates contain duplicate cells");
            require(rim.Contains(center+Vector2I.Left),"A nearby exposed cave rim was omitted from ready fine candidates");
            require(!rim.Contains(center+new Vector2I(2,0)),"An internal cave column edge was treated as an exposed rim");
            require(rim.All(cell=>Math.Max(Math.Abs(cell.X-center.X),Math.Abs(cell.Y-center.Y))<=ChunkTerrain.FineRimRadius),
                "Cave rim candidates exceeded the bounded flight window");
        }
        foreach(int sign in new[]{-1,1})
        {
            var key=new Vector3I(sign*3,sign*2,1);var inside=new Vector2I((int)Math.Floor((key.X*160+80)/64.0),(int)Math.Floor((key.Y*160+80)/64.0));
            require(ChunkTerrain.MiddleTouchesCave(key,5,32,new D{[inside]=true}),"Middle preview missed a nearby cave cut");
            require(!ChunkTerrain.MiddleTouchesCave(key,5,32,new D{[inside+new Vector2I(20,20)]=true}),"A distant cave suppressed unrelated middle-edge fitting");
        }
        foreach(int span in new[]{5,25})
        {
            bool Owns(int x,int z)=>x>=0&&z>=0&&x<span&&z<span&&!(x==span/2&&z==span/2);
            for(int z=0;z<span;z++)for(int x=0;x<span;x++)
            {
                bool exposed=Owns(x,z)&&Sides.Any(side=>!Owns(x+side.X,z+side.Y));
                require(ChunkTerrain.MiddleBoundaryCell(x,z,Owns)==exposed,
                    "Middle preview boundary pruning missed a mask or tile edge");
            }
        }
        // Reuse is tied to the actual displayed vertex array, not a ring
        // transaction or equal-valued replacement mesh. Missing coverage
        // becoming visible also invalidates the previous bridge result.
        var patch=new TerrainRingLayout.Patch(Vector3I.Zero,32,TerrainRingLayout.Mask.None);
        var topology=new TerrainRingTopology().Get(32,false,patch.Hole);
        var data=new TerrainRingMeshGeometry.Data(patch,topology,new A(),Array.Empty<byte>(),0,0,-1,Array.Empty<byte>(),0);
        var lattice=new[]{Vector3.Zero,Vector3.One};
        var draw=new ChunkTerrain.DrawSurface(data,lattice,true);
        var inputs=new Dictionary<Vector2I,ChunkTerrain.DrawSurface?>{[Vector2I.Zero]=draw,[Vector2I.One]=null};
        var same=new Dictionary<Vector2I,ChunkTerrain.DrawSurface?>(inputs);
        require(ChunkTerrain.SameCaveSeamInputs(inputs,same),"Unrelated publication invalidated identical cave rim inputs");
        same[Vector2I.Zero]=draw with{Vertices=(Vector3[])lattice.Clone()};
        require(!ChunkTerrain.SameCaveSeamInputs(inputs,same),"A replacement fitted vertex lattice reused stale bridge geometry");
        same[Vector2I.Zero]=draw with{Data=data with{}};
        require(!ChunkTerrain.SameCaveSeamInputs(inputs,same),"A replacement terrain product reused stale bridge geometry");
        same[Vector2I.Zero]=draw with{Preview=false};
        require(!ChunkTerrain.SameCaveSeamInputs(inputs,same),"A changed preview owner reused stale bridge geometry");
        same[Vector2I.Zero]=draw;same[Vector2I.One]=draw;
        require(!ChunkTerrain.SameCaveSeamInputs(inputs,same),"Newly visible cave rim reused missing-coverage diagnostics");
        // A bridge endpoint clipped halfway along an edge must interpolate
        // the two actual mesh vertices after each vertex's normal-based fit.
        // Fitting the clipped point directly invents a different edge.
        var profile=new float[65*4*4];
        for(int station=0;station<65;station++){int i=station*4;profile[i]=10;profile[i+1]=10;profile[i+2]=1;}
        var bridgeNode=new MeshInstance3D();
        var sourceStart=new Vector3(0,0,0);var sourceEnd=new Vector3(0,0,64);
        var clipped=new ChunkTerrain.CaveBorder(bridgeNode,0,true,0,Vector2I.Left,
            sourceStart.Lerp(sourceEnd,.25f),sourceStart.Lerp(sourceEnd,.75f),sourceStart,sourceEnd,false,true,.25f,.75f);
        var bridgeEndpoints=ChunkTerrain.FittedCaveBorderEndpoints(clipped,profile,Vector3.Zero);
        require(Math.Abs(bridgeEndpoints.Start.Y-2.5f)<.001f&&Math.Abs(bridgeEndpoints.End.Y-7.5f)<.001f,
            "Clipped bridge did not follow the same normal-qualified fitted mesh edge");
        bridgeNode.Free();
        using var shader=new Shader{Code="shader_type spatial; uniform sampler2D cave_surface_payload; void fragment(){ALBEDO=vec3(0.5);}"};
        using var image=Image.CreateEmpty(1,1,false,Image.Format.Rgba8);
        using var payload=ImageTexture.CreateFromImage(image);
        using var material=new ShaderMaterial{Shader=shader};
        material.SetShaderParameter("cave_surface_payload",payload);
        using var interior=new StandardMaterial3D();
        using(var buried=BuildMesh(material,interior,0))
        {
            for(int surface=0;surface<2;surface++)
            {
                using var arrays=buried.SurfaceGetArrays(surface);
                int count=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array().Length;
                buried.SetMeta($"cave_buried_vertices_{surface}",Enumerable.Repeat((byte)255,(count+7)/8).ToArray());
            }
            var border=new ChunkTerrain.CaveBorderMesh(buried);
            var node=new MeshInstance3D{Mesh=buried};parent.AddChild(node);
            var edges=new List<ChunkTerrain.CaveBorder>();
            border.AppendBorders(node,15,32,edges);
            require(edges.Count==0&&border.FittingVertices(0)?.Length==0,
                "Buried cave walls were treated as terrain-facing rim edges or fitting vertices");
            node.Free();
        }
        var ownedMeshes=new List<ArrayMesh>();
        var owner=new Node3D();parent.AddChild(owner);
        // This terrain stays detached: the check exercises the actual border
        // cache without starting world generation or changing a published cut.
        var terrain=new ChunkTerrain();
        using var cut=new CaveSurfaceTransaction();
        int comparisons=0;
        try
        {
            foreach(var cell in new[]{new Vector3I(0,0,0),new Vector3I(-121,2,57),new Vector3I(4096,-2,-8192)})
            {
                var original=BuildMesh(material,interior,0);ownedMeshes.Add(original);
                var node=new MeshInstance3D{Mesh=original,Position=(Vector3)cell*64};
                node.SetMeta("cave_cell",cell);owner.AddChild(node);
                var column=new Vector2I(cell.X,cell.Z);
                cut.patches=new A{node};cut.columns=Columns(column,0);
                terrain.RefreshCaveBorders(cut,32);
                require(terrain.CaveBorderDrawsColumn(column)&&terrain.CachedCaveBorders.Count==0,
                    "Interior cave column lost drawn-ground ownership or acquired an exposed seam");
                var cached=terrain.CachedCaveBorderSources[node];
                require(cached.HasGround&&cached.SurfaceReadbacks==0,
                    "Interior cave column read back surface arrays before any side was exposed");
                foreach(float size in new[]{1f,2f,8f,16f,32f,64f})
                foreach(int mask in Enumerable.Range(0,16))
                {
                    cut.columns=Columns(column,mask);
                    terrain.RefreshCaveBorders(cut,size);
                    var expected=ReferenceBorders(node,original,cut.columns,size);
                    require(expected.SequenceEqual(terrain.CachedCaveBorders),
                        $"Cached cave border order/geometry differs: cell={cell}, size={size}, exposed={mask}");
                    require(terrain.CaveBorderDrawsColumn(column)&&node.Mesh==original,
                        "Border extraction changed displayed cave geometry or ground ownership");
                    comparisons++;
                }
                require(cached.SurfaceReadbacks==2,
                    "Retained cave border extraction reread immutable surfaces after a side or base-size change");

                var stable=terrain.CachedCaveBorders.ToArray();
                terrain.RefreshCaveBorders(cut,64);
                require(stable.Length==terrain.CachedCaveBorders.Count&&
                    stable.Where((border,index)=>!ReferenceEquals(border,terrain.CachedCaveBorders[index])).Count()==0,
                    "An unchanged cut rebuilt its cached border records");

                var oldOrigin=node.GlobalPosition;
                node.GlobalPosition+=Vector3.Up*2;
                terrain.RefreshCaveBorders(cut,64);
                require(ReferenceBorders(node,original,cut.columns,64).SequenceEqual(terrain.CachedCaveBorders),
                    "Moved cave node reused stale world-space rim geometry");
                node.GlobalPosition=oldOrigin;terrain.RefreshCaveBorders(cut,64);

                // Our fitted display mesh must not become the next source.
                // A later cut changes exposed sides but still uses the raw mesh.
                var fitted=BuildMesh(material,interior,8);ownedMeshes.Add(fitted);
                node.Mesh=cached.Displayed=fitted;cached.Profile=new float[]{1,2,3};
                cut.columns=Columns(column,5);terrain.RefreshCaveBorders(cut,32);
                require(ReferenceEquals(terrain.CachedCaveBorderSources[node],cached)&&cached.Original==original&&
                    ReferenceBorders(node,original,cut.columns,32).SequenceEqual(terrain.CachedCaveBorders),
                    "Changing exposed sides rebased cave borders on the fitted display mesh");
                require(cached.SurfaceReadbacks==2,"Fitted display replacement reread original border arrays");

                // A different mesh supplied by the owner must invalidate both
                // the source boundary cache and the previous fitting profile.
                var replacement=BuildMesh(material,interior,3);ownedMeshes.Add(replacement);
                node.Mesh=replacement;terrain.RefreshCaveBorders(cut,32);
                var changed=terrain.CachedCaveBorderSources[node];
                require(!ReferenceEquals(changed,cached)&&changed.Original==replacement&&changed.Profile.Length==0&&
                    ReferenceBorders(node,replacement,cut.columns,32).SequenceEqual(terrain.CachedCaveBorders),
                    "Replacement cave mesh retained source edges or an obsolete fitting profile");
                var firstProfile=changed.BeginProfile(4);firstProfile[0]=1;
                changed.CommitProfile(firstProfile);
                var nextProfile=changed.BeginProfile(4);
                require(!ReferenceEquals(firstProfile,nextProfile)&&changed.Profile[0]==1,
                    "Building the next seam profile mutated the displayed profile");
                nextProfile[0]=2;changed.CommitProfile(nextProfile);
                var reusedProfile=changed.BeginProfile(4);
                require(ReferenceEquals(reusedProfile,firstProfile)&&reusedProfile[0]==0&&changed.Profile[0]==2,
                    "Seam profile reuse retained stale samples or changed the displayed profile");
                changed.ResetProfile();

                var successor=new MeshInstance3D{Mesh=replacement,Position=node.Position};
                successor.SetMeta("cave_cell",cell);owner.AddChild(successor);
                cut.patches=new A{successor};terrain.RefreshCaveBorders(cut,32);
                require(terrain.CachedCaveBorderSources.Count==1&&!terrain.CachedCaveBorderSources.ContainsKey(node)&&
                    ReferenceBorders(successor,replacement,cut.columns,32).SequenceEqual(terrain.CachedCaveBorders),
                    "Replacement cave node retained an old source or published stale border ownership");

                // Append/reorder retained patches must preserve the original
                // patch and triangle order, including duplicated corner edges.
                cut.patches=new A{node,successor};terrain.RefreshCaveBorders(cut,16);
                var both=ReferenceBorders(node,replacement,cut.columns,16);
                both.AddRange(ReferenceBorders(successor,replacement,cut.columns,16));
                require(both.SequenceEqual(terrain.CachedCaveBorders),"Appended cave border traversal changed patch order");
                cut.patches=new A{successor,node};terrain.RefreshCaveBorders(cut,16);
                both=ReferenceBorders(successor,replacement,cut.columns,16);
                both.AddRange(ReferenceBorders(node,replacement,cut.columns,16));
                require(both.SequenceEqual(terrain.CachedCaveBorders),"Reordered cave patches retained the previous edge order");
                cut.patches=new A();cut.columns=new D();terrain.RefreshCaveBorders(cut,16);
                require(terrain.CachedCaveBorderSources.Count==0&&terrain.CachedCaveBorders.Count==0&&
                    !terrain.CaveBorderDrawsColumn(column),"Retired cave cut retained cached meshes, edges or drawn columns");
                node.Free();successor.Free();
            }
        }
        finally
        {
            owner.Free();terrain.Free();
            foreach(var mesh in ownedMeshes)mesh.Dispose();
        }
        CaveBorderPreparationChecks.Run(parent,require);
        GD.Print($"Cave border cache parity: {comparisons} exact geometry comparisons; interior readback, retained source, exposure, replacement and retirement checks passed");
    }

    internal static D Columns(Vector2I column,int exposed)
    {
        var result=new D{[column]=true};
        for(int side=0;side<Sides.Length;side++)if((exposed&(1<<side))==0)result[column+Sides[side]]=true;
        return result;
    }

    internal static ArrayMesh BuildMesh(ShaderMaterial ground,Material interior,float height)
    {
        var mesh=new ArrayMesh();
        for(int surface=0;surface<3;surface++)
        {
            var points=new List<Vector3>();var normals=new List<Vector3>();var indices=new List<int>();
            for(int side=0;side<Sides.Length;side++)
            foreach(var range in new[]{(0f,64f),(11.25f,33.125f),(48.25f,15.875f),(31.999f,32.001f),(8f,8.0005f)})
            foreach(float tolerance in new[]{0f,.00175f,.00225f})
            {
                bool alongZ=Sides[side].X!=0;
                float fixedCoordinate=(Sides[side].X+Sides[side].Y>0?64:0)+tolerance;
                var a=alongZ?new Vector3(fixedCoordinate,height+range.Item1*.03f,range.Item1):new Vector3(range.Item1,height+range.Item1*.03f,fixedCoordinate);
                var b=alongZ?new Vector3(fixedCoordinate,height+range.Item2*.02f,range.Item2):new Vector3(range.Item2,height+range.Item2*.02f,fixedCoordinate);
                int begin=points.Count;
                points.Add(a);points.Add(b);points.Add(new Vector3(32,height+.5f,32));
                float y=range.Item1==11.25f?.05f:range.Item1==48.25f?.2f:1f;
                var normal=new Vector3(Mathf.Sqrt(1-y*y),y,0);
                normals.Add(normal);normals.Add(normal);normals.Add(Vector3.Up);
                indices.Add(begin+1);indices.Add(begin);indices.Add(begin+2);
            }
            using var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex]=points.ToArray();
            if(surface!=1)arrays[(int)Mesh.ArrayType.Normal]=normals.ToArray();
            if(surface!=1)arrays[(int)Mesh.ArrayType.Index]=indices.ToArray();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,arrays);
            mesh.SurfaceSetMaterial(surface,surface==2?interior:ground);
        }
        return mesh;
    }

    // Independent copy of the former direct triangle traversal. Read the
    // uploaded mesh, including native normal packing, just as production did.
    internal static List<ChunkTerrain.CaveBorder> ReferenceBorders(MeshInstance3D node,ArrayMesh original,D columns,float size)
    {
        var result=new List<ChunkTerrain.CaveBorder>();
        var key=node.GetMeta("cave_cell").AsVector3I();var column=new Vector2I(key.X,key.Z);
        for(int surface=0;surface<original.GetSurfaceCount();surface++)
        {
            if(original.SurfaceGetMaterial(surface) is not ShaderMaterial material||
                material.GetShaderParameter("cave_surface_payload").VariantType==Variant.Type.Nil)continue;
            using var arrays=original.SurfaceGetArrays(surface);
            var points=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var indices=arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
            var normals=arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
            int count=indices.Length==0?points.Length:indices.Length;
            var borderSides=Sides.Where(side=>!columns.ContainsKey(column+side)).ToArray();
            for(int i=0;i+2<count;i+=3)
            for(int edge=0;edge<3;edge++)
            {
                int a=indices.Length==0?i+edge:indices[i+edge];
                int b=indices.Length==0?i+(edge+1)%3:indices[i+(edge+1)%3];
                if(normals.Length>0&&normals[a].Y+normals[b].Y<.4f)continue;
                foreach(var side in borderSides)
                {
                    bool alongZ=side.X!=0;float coordinate=side.X+side.Y>0?64:0;
                    if(Math.Abs((alongZ?points[a].X:points[a].Z)-coordinate)>.002||
                        Math.Abs((alongZ?points[b].X:points[b].Z)-coordinate)>.002)continue;
                    var p=points[a]+node.GlobalPosition;var q=points[b]+node.GlobalPosition;
                    float from=alongZ?p.Z:p.X,to=alongZ?q.Z:q.X;
                    if(Math.Abs(to-from)<.001)continue;
                    bool fitP=normals.Length==0||normals[a].Y>.35f,fitQ=normals.Length==0||normals[b].Y>.35f;
                    if(to<from){(p,q,from,to)=(q,p,to,from);(fitP,fitQ)=(fitQ,fitP);}
                    float line=(alongZ?node.GlobalPosition.X:node.GlobalPosition.Z)+coordinate;
                    for(int cell=Mathf.FloorToInt(from/size);cell*size<to;cell++)
                    {
                        float left=Math.Max(from,cell*size),right=Math.Min(to,(cell+1)*size);
                        int opposite=Mathf.FloorToInt(line/size)+(side.X+side.Y<0?-1:0);
                        result.Add(new ChunkTerrain.CaveBorder(node,Array.IndexOf(Sides,side),alongZ,line,
                            alongZ?new(opposite,cell):new(cell,opposite),
                            p.Lerp(q,(left-from)/(to-from)),p.Lerp(q,(right-from)/(to-from)),p,q,fitP,fitQ,
                            (left-from)/(to-from),(right-from)/(to-from)));
                    }
                }
            }
        }
        return result;
    }
}

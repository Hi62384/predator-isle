using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using PredatorIsle.Blobs;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Checks the published connective mesh and support geometry, not just authored counts.</summary>
internal static class BlobNetworkChecks
{
    private sealed record Support(Vector3[] Vertices,int[] Indices,Aabb Bounds);
    private static bool Flag(D feature,string name)=>feature.TryGetValue(name,out var value)&&value.AsBool();
    private static Support Capture(D mesh)
    {
        var vertices=mesh["vertices"].AsVector3Array();var box=new Aabb(vertices[0],Vector3.Zero);
        foreach(var vertex in vertices)box=box.Expand(vertex);
        return new Support(vertices,mesh["indices"].AsInt32Array(),box);
    }

    internal static void Check(D data,Action<bool,string> require)
    {
        var parts=data["appendages"].AsGodotArray().Select(value=>value.AsGodotDictionary()).ToArray();
        var networks=parts.Where(part=>Flag(part["feature"].AsGodotDictionary(),"surface_network")).ToArray();
        if(networks.Length==0)return;
        var dna=data["dna"].AsGodotDictionary();float size=dna["size"].AsSingle(),epsilon=Math.Max(1e-5f,size*.00004f);
        var body=data["body"].AsGodotDictionary();var surfaces=new List<Support>{Capture(body)};
        var networkSupports=new Dictionary<int,Support>();
        var networkMeshes=new Dictionary<int,D>();
        foreach(var part in parts)
        {
            var feature=part["feature"].AsGodotDictionary();var mesh=part["mesh"].AsGodotDictionary();
            if(Flag(feature,"surface_network"))
            {
                networkSupports.Add(feature["id"].AsInt32(),Capture(mesh));networkMeshes.Add(feature["id"].AsInt32(),mesh);
            }
            else if(feature.TryGetValue("module_kind",out var kind)&&kind.AsString() is "face" or "nest" or "cavity")surfaces.Add(Capture(mesh));
        }
        using var closest=new BlobSurfaceAttachments();
        bool OnSurface(Support support,Vector3 point)
        {
            if(!support.Bounds.Grow(epsilon).HasPoint(point))return false;
            var vertices=support.Vertices;var indices=support.Indices;float tolerance=epsilon*epsilon;
            for(int i=0;i<indices.Length;i+=3)
            {
                var a=vertices[indices[i]];var b=vertices[indices[i+1]];var c=vertices[indices[i+2]];
                var outside=(a.Min(b).Min(c)-point).Max(point-a.Max(b).Max(c)).Max(Vector3.Zero);
                if(outside.LengthSquared()>tolerance)continue;
                if(closest._closest_triangle(point,a,b,c).DistanceSquaredTo(point)<=tolerance)return true;
            }
            return false;
        }
        bool OnPublishedSupport(D seat)
        {
            var point=seat["point"].AsVector3();int owner=seat["owner"].AsInt32();
            return networkSupports.TryGetValue(owner,out var support)?OnSurface(support,point):surfaces.Any(surface=>OnSurface(surface,point));
        }
        bool InsideSupport(Support support,Vector3 point)
        {
            if(OnSurface(support,point))return true;
            if(!support.Bounds.Grow(epsilon).HasPoint(point))return false;
            var ray=new Vector3(1,.219f,.381f).Normalized();var hits=new List<float>();
            for(int i=0;i<support.Indices.Length;i+=3)
            {
                var a=support.Vertices[support.Indices[i]];var b=support.Vertices[support.Indices[i+1]];var c=support.Vertices[support.Indices[i+2]];
                var ab=b-a;var ac=c-a;var cross=ray.Cross(ac);float determinant=ab.Dot(cross);
                if(Math.Abs(determinant)<1e-10f)continue;
                float inverse=1/determinant;var delta=point-a;float u=delta.Dot(cross)*inverse;
                if(u<0||u>1)continue;var q=delta.Cross(ab);float v=ray.Dot(q)*inverse;
                if(v<0||u+v>1)continue;float t=ac.Dot(q)*inverse;
                if(t>epsilon&&!hits.Any(previous=>Math.Abs(previous-t)<epsilon))hits.Add(t);
            }
            return hits.Count%2==1;
        }
        int quality=dna["quality"].AsInt32();
        require(networks.Count(part=>Flag(part["feature"].AsGodotDictionary(),"network_micro_lace"))<=
            (quality==0?BlobOrganismPipeline.DraftLaceLimit:BlobOrganismPipeline.DetailedLaceLimit),
            "Fine lace exceeded its per-organism piece reservation");
        require(networks.Count(part=>Flag(part["feature"].AsGodotDictionary(),"surface_liquid_fringe"))<=
            (quality==0?BlobOrganismPipeline.DraftFringeLimit:BlobOrganismPipeline.DetailedFringeLimit),
            "Liquid fringe exceeded its per-organism piece reservation");
        require(networks.Count(part=>Flag(part["feature"].AsGodotDictionary(),"network_canopy_arch"))<=4,
            "Large connective slings exceeded their two-family allocation");
        require(networks.Count(part=>Flag(part["feature"].AsGodotDictionary(),"network_canopy_arch")&&
            part["feature"].AsGodotDictionary()["network_canopy_style"].AsString()=="overhead")<=2,
            "A specimen repeated its occasional overhead opening");
        using var solver=new BlobSurfaceCirculation();solver.configure(dna,data["rig"].AsGodotDictionary(),body);
        solver.compression=.13;solver.idle_shear=new Vector3(.008f,-.005f,.006f);
        solver.pose_frame=new Basis(new Quaternion(new Vector3(.6f,0,.8f),.17f));
        foreach(var part in networks)
        {
            var feature=part["feature"].AsGodotDictionary();var mesh=part["mesh"].AsGodotDictionary();
            string label=$"Connective feature {feature["id"]}";
            if(mesh.ContainsKey("centerline")&&mesh.ContainsKey("sides"))
            {
                var tube=mesh["vertices"].AsVector3Array();var line=mesh["centerline"].AsVector3Array();
                int sides=mesh["sides"].AsInt32();
                foreach(bool ending in new[]{false,true})
                {
                    if(!feature.TryGetValue(ending?"end_attachment":"surface_attachment",out var authoredSeat))continue;
                    using var seat=authoredSeat.AsGodotDictionary();
                    var p=seat["point"].AsVector3();var n=seat["normal"].AsVector3().Normalized();
                    float depth=(p-(ending?line[^1]:line[0])).Dot(n);
                    int first=ending?(line.Length-1)*sides:0;
                    require(depth>0&&Enumerable.Range(first,sides).All(i=>(tube[i]-p).Dot(n)<=-depth*.34f+epsilon),
                        $"{label} exposes a flat tube cap beyond its supporting tangent plane");
                }
            }
            if(feature.TryGetValue("network_topology",out var topology))
            {
                string layout=topology.AsString();
                require(layout is "rounded_openwork_v2" or "rounded_openwork_v3" or "rounded_openwork_v4" or "rounded_openwork_v5" or "rounded_openwork_v6",
                    $"{label} has an unrecognized connective topology");
                bool curved=layout=="rounded_openwork_v6",refined=curved||layout=="rounded_openwork_v5",tiled=refined||layout=="rounded_openwork_v4";
                var vertices=mesh["vertices"].AsVector3Array();var indices=mesh["indices"].AsInt32Array();
                int holes=feature["network_aperture_count"].AsInt32();
                var used=new HashSet<int>(indices);var edges=new Dictionary<long,(int Count,int Direction)>();var parent=Enumerable.Range(0,vertices.Length).ToArray();
                int Root(int id){while(parent[id]!=id){parent[id]=parent[parent[id]];id=parent[id];}return id;}
                void Edge(int a,int b)
                {
                    long key=((long)Math.Min(a,b)<<32)|(uint)Math.Max(a,b);edges.TryGetValue(key,out var previous);
                    edges[key]=(previous.Count+1,previous.Direction+(a<b?1:-1));parent[Root(b)]=Root(a);
                }
                for(int i=0;i<indices.Length;i+=3){Edge(indices[i],indices[i+1]);Edge(indices[i+1],indices[i+2]);Edge(indices[i+2],indices[i]);}
                require(edges.Values.All(edge=>edge.Count==2&&edge.Direction==0),$"{label} is not an oriented closed membrane surface");
                require(used.Select(Root).Distinct().Count()==1,$"{label} is disconnected membrane geometry");
                require(used.Count-edges.Count+indices.Length/3==2-2*holes,$"{label} does not contain its reported through-openings");
                var centers=feature["network_aperture_centers"].AsVector3Array();var radii=feature["network_aperture_radii"].AsFloat32Array();
                var rings=feature["network_aperture_rings"].AsGodotArray();
                int apertureSides=feature.TryGetValue("network_aperture_sides",out var sidesValue)?sidesValue.AsInt32():8;
                require(tiled?apertureSides==(refined&&Flag(feature,"network_broad_sheet")?10:8):apertureSides is 8 or 10 or 12 or 14,$"{label} has an unsupported physical aperture resolution");
                require(layout=="rounded_openwork_v2"||feature.ContainsKey("network_aperture_sides"),
                    $"{label} omitted the resolution of its rounded aperture geometry");
                require((tiled?holes is 5 or 6:holes is 3 or 4)&&centers.Length==holes&&radii.Length==holes&&rings.Count==holes,$"{label} has invalid aperture measurements");
                if(tiled)
                {
                    bool broad=Flag(feature,"network_broad_sheet");
                    require(feature.ContainsKey("network_broad_sheet")&&holes==(broad?6:5)&&
                        feature["network_triangle_limit"].AsInt32()==(broad?(curved?BlobOrganismPipeline.NetworkBroadSheetLimit:refined?328:296):curved?BlobOrganismPipeline.NetworkSmallSheetLimit:240)&&
                        feature["network_ligament_bulges"].AsInt32()==(broad?(refined?2:6):1),
                        $"{label} does not describe its bounded mixed-size aperture layout");
                }
                int half=vertices.Length/2;
                require(vertices.Length%2==0,$"{label} lost its paired thin layers");
                var middle=Enumerable.Range(0,half).Select(i=>(vertices[i]+vertices[i+half])*.5f).ToArray();
                if(curved)
                {
                    int rows=feature["network_sheet_rows"].AsInt32(),columns=feature["network_sheet_columns"].AsInt32(),stride=columns+1,grid=(rows+1)*stride;
                    var splits=feature["network_edge_splits"].AsInt32Array();
                    require(splits.Length%3==0&&splits.Length<=(Flag(feature,"network_broad_sheet")?12:6),
                        $"{label} exceeds its free-edge refinement reservation");
                    var newVertices=new HashSet<int>();
                    bool HasEdge(int a,int b)=>edges.ContainsKey(((long)Math.Min(a,b)<<32)|(uint)Math.Max(a,b));
                    for(int i=0;i<splits.Length;i+=3)
                    {
                        int a=splits[i],b=splits[i+1],m=splits[i+2];
                        require(a>=0&&a<grid&&b>=0&&b<grid&&m>=grid&&m<half&&newVertices.Add(m)&&
                            a/stride==b/stride&&(a/stride==0||a/stride==rows)&&Math.Abs(a-b)==1,
                            $"{label} moved a rail or pore instead of splitting a free boundary edge");
                        require(middle[m].DistanceTo((middle[a]+middle[b])*.5f)<=
                            Math.Min(size*.020f,middle[a].DistanceTo(middle[b])*.18f)+epsilon&&
                            !HasEdge(a,b)&&HasEdge(a,m)&&HasEdge(m,b)&&
                            !HasEdge(a+half,b+half)&&HasEdge(a+half,m+half)&&HasEdge(m+half,b+half),
                            $"{label} did not publish a bounded closed free-edge split");
                    }
                    var shortest=Enumerable.Repeat(float.PositiveInfinity,half).ToArray();
                    foreach(long key in edges.Keys)
                    {
                        int a=(int)(key>>32),b=(int)(key&0xffffffffL);
                        if(a>=half||b>=half)continue;
                        float length=middle[a].DistanceTo(middle[b]);
                        shortest[a]=Math.Min(shortest[a],length);shortest[b]=Math.Min(shortest[b],length);
                    }
                    require(feature["network_tapered_vertices"].AsInt32()>=0&&
                        feature["network_tapered_vertices"].AsInt32()<=half-grid&&
                        Enumerable.Range(grid,half-grid).All(i=>vertices[i].DistanceTo(vertices[i+half])<=
                            2*Math.Max(size*.0006f,shortest[i]*.27f)+epsilon),
                        $"{label} has a membrane thickness wider than its local narrow ligament");
                }
                for(int aperture=0;aperture<rings.Count;aperture++)
                {
                    var ring=rings[aperture].AsVector3Array();
                    require(ring.Length==apertureSides&&ring.All(p=>p.IsFinite()&&middle.Any(q=>p.DistanceSquaredTo(q)<=epsilon*epsilon)),
                        $"{label} aperture rim is not present in the published mesh");
                    require(radii[aperture]>epsilon&&Math.Abs(ring.Max(p=>p.DistanceTo(centers[aperture]))-radii[aperture])<=epsilon,
                        $"{label} aperture radius disagrees with the actual ring");
                }
                var uv=mesh["uvs"].AsVector2Array();
                require(uv.All(value=>value.X==5&&value.Y>=.17f&&value.Y<=.97f)&&uv.Max(value=>value.Y)-uv.Min(value=>value.Y)>.10f,
                    $"{label} lost variable membrane thickness attributes");
                require(BlobOrganism.IsNearDetail(feature),$"{label} lost distance culling");
                if(Flag(feature,"network_canopy_web"))
                {
                    var plane=feature["network_canopy_plane"].AsVector4();var direction=new Vector3(plane.X,plane.Y,plane.Z);
                    float bodyLimit=surfaces.Max(surface=>surface.Vertices.Max(point=>point.Dot(direction)));
                    require(Math.Abs(direction.LengthSquared()-1)<.001f&&Math.Abs(plane.W-bodyLimit)<epsilon,
                        $"{label} uses an exposure plane unrelated to the final solid body");
                    int exposed=0;
                    foreach(var value in rings)
                    {
                        var ring=value.AsVector3Array();bool open=true;
                        foreach(var p in ring)
                        {
                            int vertex=Array.FindIndex(middle,q=>q.DistanceSquaredTo(p)<=epsilon*epsilon);
                            if(vertex<0||Math.Min(vertices[vertex].Dot(direction),vertices[vertex+half].Dot(direction))<=bodyLimit+size*.025f){open=false;break;}
                        }
                        if(open)exposed++;
                    }
                    require(exposed>0,$"{label} has no actual aperture beyond the final solid body silhouette");
                    var supports=feature["network_supports"].AsGodotArray();
                    int rows=feature["network_sheet_rows"].AsInt32(),columns=feature["network_sheet_columns"].AsInt32(),stride=columns+1;
                    require(supports.Count==2&&supports.All(value=>networkSupports.ContainsKey(value.AsInt32())),
                        $"{label} lost a real arch support");
                    var firstPath=networkMeshes[supports[0].AsInt32()]["centerline"].AsVector3Array();
                    var secondPath=networkMeshes[supports[1].AsInt32()]["centerline"].AsVector3Array();
                    require(firstPath[0].DistanceTo(secondPath[0])>size*.13f&&firstPath[^1].DistanceTo(secondPath[^1])>size*.13f,
                        $"{label} collapsed its four body seats into a repeated two-root handle");
                    for(int side=0;side<2;side++)for(int row=0;row<=rows;row++)for(int layer=0;layer<2;layer++)
                    {
                        int vertex=layer*half+row*stride+(side==0?0:columns);
                        require(InsideSupport(networkSupports[supports[side].AsInt32()],vertices[vertex]),
                            $"{label} has a membrane rail outside its actual closed tube support");
                    }
                    require(mesh["binds"].AsFloat32Array().Where((_,i)=>i%4==2).All(value=>value<.7f)&&
                        mesh["chain_binds"].AsFloat32Array().All(value=>value==0),$"{label} detached its arch band with independent motion");
                }
                if(Flag(feature,"network_mass_span"))
                {
                    int rows=feature["network_sheet_rows"].AsInt32(),columns=feature["network_sheet_columns"].AsInt32(),stride=columns+1;
                    var direction=feature["network_projection_normal"].AsVector3();float bow=0;
                    for(int row=1;row<rows;row++)for(int col=1;col<columns;col++)
                    {
                        var line=vertices[row*stride].Lerp(vertices[row*stride+columns],(float)col/columns);
                        bow=Math.Max(bow,(vertices[row*stride+col]-line).Dot(direction));
                    }
                    require(direction.IsFinite()&&Math.Abs(direction.LengthSquared()-1)<.001f&&bow>=size*.09f,
                        $"{label} collapsed back onto its supporting rails instead of spanning the masses");
                }
            }
            if(Flag(feature,"surface_liquid_fringe"))
            {
                var root=feature["surface_attachment"].AsGodotDictionary();
                int owner=root["owner"].AsInt32();
                require(networkMeshes.ContainsKey(owner)&&OnPublishedSupport(root),$"{label} has no real liquid fringe support");
                var point=root["point"].AsVector3();var fringePath=mesh["centerline"].AsVector3Array();
                var expectedRoot=point-root["normal"].AsVector3()*root["burial"].AsSingle();
                require(fringePath[0].DistanceTo(expectedRoot)<=epsilon&&fringePath[^1].Y<point.Y,$"{label} lost its buried root or gravity-draped shape");
                require(Flag(feature,"transparent_veil")&&BlobOrganism.IsNearDetail(feature)&&mesh["uvs"].AsVector2Array().All(q=>q.X==3),$"{label} is not bounded translucent mucus geometry");
                var parent=networkMeshes[owner];
                var pb=parent["binds"].AsFloat32Array();var pa=parent["anchors"].AsFloat32Array();
                var cb=mesh["binds"].AsFloat32Array();var ca=mesh["anchors"].AsFloat32Array();
                var parentBind=new Vector4(pb[0],pb[1],pb[2],pb[3]);var parentAnchor=new Vector4(pa[0],pa[1],pa[2],pa[3]);
                var childBind=new Vector4(cb[0],cb[1],cb[2],cb[3]);var childAnchor=new Vector4(ca[0],ca[1],ca[2],ca[3]);
                require(parentBind==childBind&&parentAnchor==childAnchor,$"{label} does not inherit the complete motion field of its actual support");
                foreach(double time in new[]{0.0,.7,2.3})
                {
                    solver.phase=time;
                    require(solver.MapSurfacePoint(point,parentBind,parentAnchor).DistanceTo(solver.MapSurfacePoint(point,childBind,childAnchor))<=epsilon,
                        $"{label} slides off its real support during deformation");
                }
            }
            if(Flag(feature,"network_micro_lace"))
            {
                require(Flag(feature,"network_crosslink")&&Flag(feature,"network_bridge")&&
                    mesh["indices"].AsInt32Array().Length/3<=108,
                    $"{label} exceeds the fine two-ended lace allocation");
                var supports=feature["network_supports"].AsGodotArray();
                require(supports.Count==2&&supports[0].AsInt32()!=supports[1].AsInt32()&&supports.All(v=>networkMeshes.ContainsKey(v.AsInt32())),
                    $"{label} does not connect two distinct published tissue supports");
            }
            bool canopyArch=Flag(feature,"network_canopy_arch");
            bool layered=Flag(feature,"network_membrane_rib")||Flag(feature,"network_surface_branch")||Flag(feature,"network_canopy_drop")||canopyArch,
                mucus=Flag(feature,"persistent_tether"),crosslink=Flag(feature,"network_crosslink");
            if(!layered&&!mucus&&!crosslink)continue;
            require(Flag(feature,"network_bridge")&&feature.ContainsKey("end_attachment")&&feature["flexibility"].AsSingle()==0,
                $"{label} can detach from its two supports");
            var start=feature["surface_attachment"].AsGodotDictionary();var end=feature["end_attachment"].AsGodotDictionary();
            require(OnPublishedSupport(start)&&OnPublishedSupport(end),$"{label} has a support outside the actual published mesh");
            var path=mesh["centerline"].AsVector3Array();
            if(canopyArch)
            {
                var plane=feature["network_canopy_plane"].AsVector4();var direction=new Vector3(plane.X,plane.Y,plane.Z);
                require(path.Max(p=>p.Dot(direction))>plane.W+size*.14f,$"{label} does not form an exposed connective span");
                if(feature["network_canopy_style"].AsString()=="overhead")
                    require(path.Max(p=>p.Y)<plane.W+size*.58f,$"{label} regrew a tall overhead handle");
                var controls=dna["controls"].AsGodotDictionary();
                require(controls["membranes"].AsSingle()>.15f&&controls["branches"].AsSingle()>.15f&&controls["tentacles"].AsSingle()>.15f,
                    $"{label} ignored disabled anatomy controls");
            }
            var expectedStart=start["point"].AsVector3()-start["normal"].AsVector3()*start["burial"].AsSingle();
            var expectedEnd=end["point"].AsVector3()-end["normal"].AsVector3()*end["burial"].AsSingle();
            require(path[0].DistanceTo(expectedStart)<=epsilon&&path[^1].DistanceTo(expectedEnd)<=epsilon,
                $"{label} ({feature["feature_type"]}) does not bury both published tube ends into its supports: start={path[0].DistanceTo(expectedStart):G5}, end={path[^1].DistanceTo(expectedEnd):G5}, tolerance={epsilon:G5}");
            var binds=mesh["binds"].AsFloat32Array();var anchors=mesh["anchors"].AsFloat32Array();var chains=mesh["chain_binds"].AsFloat32Array();
            require(chains.All(value=>value==0),$"{label} received an independent skeletal chain");
            if(!crosslink)require(Enumerable.Range(0,binds.Length/4).All(i=>binds[i*4+2]<.7f),
                $"{label} received independent tip motion");
            var bind=new Vector4(binds[0],binds[1],binds[2],binds[3]);var anchor=new Vector4(anchors[0],anchors[1],anchors[2],anchors[3]);
            foreach(double time in new[]{0.0,.7,2.3})
            {
                solver.phase=time;
                foreach(var seat in new[]{start,end})
                {
                    var point=seat["point"].AsVector3();
                    var expected=solver.map_point(point);
                    if(crosslink)
                    {
                        int owner=seat["owner"].AsInt32();require(networkMeshes.ContainsKey(owner),$"{label} lost one of its tube supports");
                        var source=networkMeshes[owner];var sourceBind=source["binds"].AsFloat32Array();var sourceAnchor=source["anchors"].AsFloat32Array();
                        expected=solver.MapSurfacePoint(point,new Vector4(sourceBind[0],sourceBind[1],sourceBind[2],sourceBind[3]),
                            new Vector4(sourceAnchor[0],sourceAnchor[1],sourceAnchor[2],sourceAnchor[3]));
                    }
                    require(solver.MapSurfacePoint(point,bind,anchor).DistanceTo(expected)<=epsilon,
                        $"{label} changes deformation at an attached end");
                }
            }
            require(canopyArch?!BlobOrganism.IsNearDetail(feature):BlobOrganism.IsNearDetail(feature),
                $"{label} has an incorrect structural/detail culling assignment");
            if(mucus)require(Flag(feature,"transparent_veil")&&mesh["uvs"].AsVector2Array().All(value=>value.X==3),
                $"{label} no longer uses persistent liquid geometry");
        }
    }
}

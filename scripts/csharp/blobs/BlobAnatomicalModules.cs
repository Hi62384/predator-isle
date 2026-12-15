using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Blobs;

public partial class BlobOrganismPipeline
{
    private readonly record struct Aperture(Vector2 Center,Vector2 Radius,int EyeSide,float Curve=0,float Slope=0,Vector2 Distortion=default,bool Organic=false)
    {
        private float Offset(float x)=>Curve*Math.Clamp(x*x/(Radius.X*Radius.X),0,1)+x*Slope;
        private float Contour(float angle)=>Organic?1+.14f*MathF.Sin(angle*2+Distortion.X*5)+.09f*MathF.Sin(angle*3+Distortion.Y*4)+.045f*MathF.Cos(angle*5-Distortion.X*3):1;
        internal Vector2 Coordinates(Vector2 p)
        {
            var d=p-Center;var uv=new Vector2(d.X/Radius.X,(d.Y-Offset(d.X))/Radius.Y);return uv/Contour(MathF.Atan2(uv.Y,uv.X));
        }
        internal Vector2 Point(Vector2 q)
        {
            var d=q*Contour(MathF.Atan2(q.Y,q.X))*Radius;return Center+new Vector2(d.X,d.Y+Offset(d.X));
        }
    }
    private readonly record struct ApertureSeat(Aperture Shape,float Rim,float Floor);
    private static float Smooth01(float a,float b,float v)
    {float t=Math.Clamp((v-a)/(b-a),0,1);return t*t*(3-2*t);}
    private static float Mix(float a,float b,float t)=>a+(b-a)*t;

    private void BuildLocalModules(D body,A output,bool materials,BlobPassageClearance clearance)
    {
        var source=new BlobModuleProjection.Source(body);int quality=dna["quality"].AsInt32(),holes=0,nests=0;
        int nestLimit=B(dna,"reference_growth")?3:2;
        foreach(var raw in features)
        {
            if(Cancelled())return;var host=raw.AsGodotDictionary();string kind=S(host,"feature_type");
            bool face=kind=="embedded_face"&&B(host,"face_relief");
            bool hole=Is(kind,"recess","lattice_opening")&&holes<12&&!B(host,"nest_seated");
            bool graft=B(host,"surface_graft");bool nest=kind=="porous_mantle"&&nests<nestLimit;
            if(!face&&!hole&&!graft&&!nest)continue;
            var radii=V(host,"radii");if(radii.X<.025f||radii.Y<.025f||radii.Z<.025f)continue;
            var frame=host.TryGetValue("inverse_basis",out var basis)?basis.AsBasis().Transposed():Frame(V(host,"direction"));
            var projection=new BlobModuleProjection(source,V(host,"center"),radii,frame);
            D? mesh=face?FaceModule(host,projection,quality,materials,clearance):graft?TissueGraft(host,projection,quality,materials,clearance):nest?CavityNest(host,projection,quality,materials,clearance):HoleModule(host,projection,quality,materials,clearance);
            if(mesh is null&&graft&&host.ContainsKey("module_clearance_conflict"))
            {
                // A decorative graft can follow a smaller area of the same
                // actual host. Do not resize a facial organ or move a cavity
                // away from its authored opening just to pass a clearance test.
                foreach(float scale in new[]{.80f,.64f})
                {
                    if(Cancelled())return;
                    var smaller=new BlobModuleProjection(source,V(host,"center"),radii*new Vector3(scale,scale,1),frame);
                    mesh=TissueGraft(host,smaller,quality,materials,clearance);
                    if(mesh is not null){host["module_footprint_scale"]=scale;break;}
                }
            }
            if(mesh is null)
            {
                if(!host.ContainsKey("module_omission"))host["module_omission"]="No valid visible seating pocket or closed local geometry";
                if(face)foreach(var value in features)
                {
                    var child=value.AsGodotDictionary();if(B(child,"surface_organ")&&child["parent"].AsInt32()==host["id"].AsInt32()){child["omitted"]=true;child["omission_reason"]="Parent local face is occluded";}
                }
                continue;
            }
            host["module_kind"]=face?"face":graft?"graft":nest?"nest":"cavity";
            output.Add(new D{["feature"]=host,["mesh"]=mesh});
            if(hole)holes++;if(nest)nests++;
        }
    }
    private static Vector2 Disk(float u,float v)=>new(u*MathF.Sqrt(Math.Max(0,1-v*v*.5f)),v*MathF.Sqrt(Math.Max(0,1-u*u*.5f)));
    /// <summary>Close a tissue patch with an exact, thin conforming backing.
    /// Each back triangle duplicates its front/rim/floor triangle at a positive
    /// local-Z depth. These projected surfaces remain disjoint even when the
    /// module spans an opening in the body. Only the collar needs body burial.</summary>
    private bool CloseModuleBack(MeshBuffer mesh,BlobModuleProjection projection,int[] outside,D host,bool materials)
    {
        int[] front=mesh.Indices.ToArray();int faceCount=front.Length/3;
        if(outside.Length<3||faceCount>8192)return false;
        float thickness=Math.Clamp((float)Size*.008f/projection.Radii.Z,.012f,.055f);
        var collarDepth=new Dictionary<int,float>();
        foreach(int index in outside)
        {
            var q=projection.Local(mesh.Vertices[index]);var xy=new Vector2(q.X,q.Y);
            if(!projection.Interior(xy,out var seat,out float rear))continue;
            float margin=Math.Min(.012f,(seat.Z-rear)*.12f);
            q.Z=Math.Clamp(q.Z,rear+margin,seat.Z-margin);
            float available=q.Z-rear;
            if(available<=1e-7f)return false;
            // No fixed minimum depth: even a very thin supporting interval
            // must contain both sides of the collar without crossing its rear.
            collarDepth[index]=Math.Min(thickness,available*.45f);
            mesh.Vertices[index]=projection.World(q);
        }
        var mapped=new Dictionary<int,int>();
        foreach(int index in front.Distinct())
        {
            var q=projection.Local(mesh.Vertices[index]);
            q.Z-=collarDepth.TryGetValue(index,out float buriedDepth)?buriedDepth:thickness;
            int added=mesh.Vertices.Count;
            AppendVertex(mesh,projection.World(q),-mesh.Normals[index],host,1,materials);
            mesh.Colors[^1]=mesh.Colors[index];mesh.Uvs[^1]=mesh.Uvs[index];mesh.Uvs2[^1]=mesh.Uvs2[index];
            mesh.Mechanics[^1]=0;mapped[index]=added;
        }
        host["module_back_start"]=mesh.Indices.Count/3;
        for(int i=0;i<front.Length;i+=3)mesh.Tri(mapped[front[i]],mapped[front[i+2]],mapped[front[i+1]]);
        for(int i=0;i<outside.Length;i++)
        {
            int a=outside[i],b=outside[(i+1)%outside.Length];
            mesh.Tri(a,b,mapped[a],b,mapped[b],mapped[a]);
        }
        host["module_back_triangles"]=faceCount+outside.Length*2;
        host["module_back_samples"]=collarDepth.Count;
        host["module_back_kind"]="conforming_tissue";
        host["module_back_thickness"]=thickness*projection.Radii.Z;
        return true;
    }
    private static Vector2[] RoundApertureBoundaries(Vector2[] xy,int[] triangles,List<(int[] Loop,int Aperture)> loops,List<Aperture> openings)
    {
        // The cut-cell topology is already closed. Move its existing boundary
        // onto a rounded organic contour without changing connectivity or
        // accepting a reversed/sliver triangle in the surrounding septa.
        for(int pass=0;pass<3;pass++)
        {
            var target=(Vector2[])xy.Clone();
            foreach(var boundary in loops)
            {
                if(boundary.Aperture<0)continue;
                var ring=boundary.Loop;var opening=openings[boundary.Aperture];
                for(int j=0;j<ring.Length;j++)
                {
                    int at=ring[j];var q=opening.Coordinates(xy[at]);
                    if(q.LengthSquared()<.001f)continue;
                    var rounded=opening.Point(q.Normalized());
                    var average=(xy[ring[(j+ring.Length-1)%ring.Length]]+xy[ring[(j+1)%ring.Length]])*.5f;
                    target[at]=rounded.Lerp(average,.18f);
                }
            }
            bool accepted=false;
            foreach(float amount in new[]{.55f,.28f,.14f})
            {
                var candidate=new Vector2[xy.Length];
                for(int i=0;i<xy.Length;i++)candidate[i]=xy[i].Lerp(target[i],amount);
                bool valid=true;
                for(int i=0;i<triangles.Length;i+=3)
                {
                    int a=triangles[i],b=triangles[i+1],c=triangles[i+2];
                    float before=(xy[b]-xy[a]).Cross(xy[c]-xy[a]);
                    float after=(candidate[b]-candidate[a]).Cross(candidate[c]-candidate[a]);
                    if(before*after<=0||Math.Abs(after)<Math.Abs(before)*.18f){valid=false;break;}
                }
                if(!valid)continue;
                xy=candidate;accepted=true;break;
            }
            if(!accepted)break;
        }
        return xy;
    }
    // Build a front patch with actual cutouts. Every boundary is traced and
    // subsequently joined to explicit concentric rim/wall/floor triangles.
    // The outside loop is closed on a buried backside.
    private static bool FaceTopology(int n,List<Aperture> apertures,float shrink,out Vector2[] xy,out int[] front,out List<(int[] Loop,int Aperture)> loops)
    {
        int row=n+1;xy=new Vector2[row*row];var tris=new List<int>(n*n*6);loops=new();
        for(int j=0;j<=n;j++)for(int i=0;i<=n;i++)xy[j*row+i]=Disk(2f*i/n-1,2f*j/n-1)*.985f;
        for(int j=0;j<n;j++)for(int i=0;i<n;i++)
        {
            int a=j*row+i,b=a+1,c=a+row,d=c+1;var q=(xy[a]+xy[b]+xy[c]+xy[d])*.25f;
            bool cut=false;
            if(q.LengthSquared()<.82f*.82f)foreach(var opening in apertures)
            {
                var p=opening.Coordinates(q);
                if(p.LengthSquared()<shrink*shrink){cut=true;break;}
            }
            if(cut)continue;tris.AddRange(new[]{a,c,b,b,c,d});
        }
        front=tris.ToArray();
        var edges=new Dictionary<long,(int A,int B,int Count)>();
        void Edge(int a,int b)
        {
            long key=((long)Math.Min(a,b)<<32)|(uint)Math.Max(a,b);
            if(edges.TryGetValue(key,out var edge))edges[key]=(edge.A,edge.B,edge.Count+1);
            else edges[key]=(a,b,1);
        }
        for(int i=0;i<front.Length;i+=3){Edge(front[i],front[i+1]);Edge(front[i+1],front[i+2]);Edge(front[i+2],front[i]);}
        var next=new Dictionary<int,int>();var incoming=new HashSet<int>();
        foreach(var edge in edges.Values)if(edge.Count==1)
        {if(!next.TryAdd(edge.A,edge.B)||!incoming.Add(edge.B))return false;}
        var seen=new HashSet<int>();var usedApertures=new HashSet<int>();int outer=0;
        foreach(int start in next.Keys)
        {
            if(seen.Contains(start))continue;
            var loop=new List<int>();int cursor=start;bool exterior=false;Vector2 centroid=Vector2.Zero;
            while(seen.Add(cursor))
            {
                loop.Add(cursor);centroid+=xy[cursor];int x=cursor%row,y=cursor/row;
                exterior|=x==0||x==n||y==0||y==n;
                if(!next.TryGetValue(cursor,out cursor))return false;
            }
            if(cursor!=start||loop.Count<4)return false;
            int aperture=-1;
            if(exterior)outer++;
            else
            {
                centroid/=loop.Count;float best=float.PositiveInfinity;
                for(int k=0;k<apertures.Count;k++){float d=apertures[k].Coordinates(centroid).LengthSquared();if(d<best){aperture=k;best=d;}}
                if(aperture<0||best>1||!usedApertures.Add(aperture))return false;
            }
            loops.Add((loop.ToArray(),aperture));
        }
        return outer==1&&usedApertures.Count==apertures.Count;
    }

    private D? FaceModule(D host,BlobModuleProjection projection,int quality,bool materials,BlobPassageClearance clearance)
    {
        var shape=BlobFaceShape.Read(host);
        var apertures=new List<Aperture>();
        foreach(int side in new[]{-1,1})if(shape.HasEye(side))
        {
            var eye=shape.EyeSite(side);apertures.Add(new Aperture(new Vector2(eye.X,eye.Y),new Vector2(shape.Proportions.Y*1.12f,shape.EyeHeight*1.38f),side));
        }
        apertures.Add(new Aperture(new Vector2(0,shape.Traits.Y),new Vector2(shape.Proportions.W*.95f,Math.Max(.13f,shape.MouthHeight*.95f)),0,shape.MouthCurve,shape.MouthSlope,shape.Distortion,shape.IsMaw));
        int n=quality==0?34:quality==1?44:54;
        // Fit the actual apertures rather than using a hidden shrink factor that
        // later gives the seating routine the wrong opening dimensions.
        var authored=apertures.ToArray();Vector2[] xy=Array.Empty<Vector2>();int[] front=Array.Empty<int>();var loops=new List<(int[] Loop,int Aperture)>();
        bool fitted=false;
        foreach(float factor in new[]{1f,.88f,.76f,.65f})
        {
            apertures=authored.Select(a=>a with{Radius=a.Radius*factor}).ToList();
            if(FaceTopology(n,apertures,1,out xy,out front,out loops)){fitted=true;break;}
        }
        if(!fitted)return null;
        xy=RoundApertureBoundaries(xy,front,loops,apertures);
        var mesh=new MeshBuffer();var local=new List<Vector3>();var faceColor=TissueColor("face");
        int missing=0;float lowest=float.PositiveInfinity;
        int Put(Vector3 q,int tissue,Color color,float collar,BlobModuleProjection.Seat seat)
        {
            int i=mesh.Vertices.Count;local.Add(q);lowest=Math.Min(lowest,q.Z);
            AppendVertex(mesh,projection.World(q),projection.Frame.Z,host,1,materials);
            mesh.Colors[^1]=materials?color.Lerp(seat.Color,collar):new Color(.36f,.32f,.26f);
            mesh.Uvs[^1]=new Vector2(tissue,(float)N(dna,"wetness"));
            mesh.Uvs2[^1]=new Vector2(collar>.001f?seat.Tissue:tissue,collar);
            mesh.Mechanics[^1]=collar;return i;
        }
        BlobModuleProjection.Seat Sample(Vector2 q)
        {
            if(projection.Sample(q,out var seat))return seat;
            return new BlobModuleProjection.Seat(MathF.Sqrt(Math.Max(.003f,1-q.LengthSquared()))-.32f,projection.Frame.Z,faceColor,4,host["id"].AsInt32(),-1);
        }
        // A single conservative interior floor per socket prevents separate
        // wall vertices being forced forward into sawtooth triangles by
        // the underlying coarse shell. Sample the real cutout footprint.
        var floors=new float[apertures.Count];var rimOwner=Enumerable.Repeat(-1,xy.Length).ToArray();
        foreach(var boundary in loops.Where(l=>l.Aperture>=0))
        {
            var opening=apertures[boundary.Aperture];
            float floor=Sample(opening.Center).Z+.035f;
            foreach(int i in boundary.Loop)
            {
                rimOwner[i]=boundary.Aperture;
                var delta=opening.Coordinates(xy[i]);
                foreach(float scale in new[]{.18f,.40f,.63f,.83f})
                    floor=Math.Max(floor,Sample(opening.Point(delta*scale)).Z+.035f);
            }
            floors[boundary.Aperture]=floor;
        }
        int hostId=host["id"].AsInt32();
        for(int i=0;i<xy.Length;i++)
        {
            var q=xy[i];float radial=q.Length();var seat=Sample(q);
            if(radial>.93f&&seat.Triangle<0)missing++;
            float angle=MathF.Atan2(q.Y,q.X);
            // Uneven skin overlap rather than a perfectly oval mask border.
            float onset=.36f+.09f*MathF.Sin(3*angle+hostId*.71f)+.055f*MathF.Sin(7*angle-hostId*.23f);
            float collar=Smooth01(onset,.975f,radial);
            float baseZ=MathF.Sqrt(Math.Max(.006f,1-q.LengthSquared()));
            float relief=shape.Relief(new Vector3(q.X,q.Y,baseZ));
            // Local anatomical elevation instead of an entire raised ellipsoid mask.
            // The face can extend above the shell only at the anatomical core,
            // and converges into it with a zero-slope irregular outer collar.
            float landmark=shape.LandmarkWeight(new Vector3(q.X,q.Y,baseZ));
            float crest=Math.Max(0,relief)*.93f;
            float structural=.065f+.14f*landmark+crest;
            if(shape.IsMaw)
            {
                var mouth=apertures[^1];var v=mouth.Coordinates(q);float d=v.Length();
                float hood=(1-Smooth01(1.05f,1.8f,d))*Smooth01(.15f,.72f,v.Y);
                float jaw=(1-Smooth01(1.02f,1.65f,d))*Smooth01(.10f,.67f,-v.Y);
                float sideFold=(1-Smooth01(.78f,1.65f,d))*MathF.Abs(v.X)*.11f;
                structural+=hood*.21f+jaw*.18f+sideFold;
            }
            float broad=Math.Max(0,baseZ-seat.Z)*.26f;
            float raised=seat.Z+structural+broad;
            float z=Mix(raised,seat.Z-.042f,collar);
            for(int k=0;k<apertures.Count;k++)
            {
                float d=apertures[k].Coordinates(q).Length();
                float influence=rimOwner[i]==k?1:1-Smooth01(.95f,1.65f,d);
                float rimHeight=floors[k]+(apertures[k].EyeSide==0?(shape.IsMaw?.48f:.24f):.20f);
                z+=Math.Max(0,rimHeight-z)*influence*(1-Smooth01(.84f,.98f,radial));
            }
            // Preserve the host pigment even through the inner face; avoid
            // a conspicuous material change where the two meshes meet.
            var color=faceColor.Lerp(seat.Color,.70f);
            Put(new Vector3(q.X,q.Y,z),4,color,collar,seat);
        }
        if(missing>n/2)return null;
        mesh.Indices.AddRange(front);
        var sockets=new List<ApertureSeat>();
        void Join(int[] from,int[] to)
        {
            for(int i=0;i<from.Length;i++)
            {int j=(i+1)%from.Length;mesh.Tri(from[j],from[i],to[i]);mesh.Tri(from[j],to[i],to[j]);}
        }
        void Cap(int[] ring,int center){for(int i=0;i<ring.Length;i++)mesh.Tri(ring[(i+1)%ring.Length],ring[i],center);}
        foreach(var boundary in loops.Where(l=>l.Aperture>=0))
        {
            var opening=apertures[boundary.Aperture];int[] ring=boundary.Loop;
            float rim=ring.Average(i=>local[i].Z);
            float depth=opening.EyeSide==0?(shape.IsMaw?.71f:.37f):.25f;
            var floorSeat=Sample(opening.Center);
            float floor=Math.Max(floors[boundary.Aperture],rim-depth);
            // Nonplanar but coherent rims: interpolate from the actual cutout
            // boundary, then progressively narrow toward the cavity floor.
            var original=ring.Select(i=>local[i]).ToArray();
            for(int stage=0;stage<4;stage++)
            {
                var next=new int[ring.Length];float scale=stage==0?.90f:stage==1?.82f:stage==2?.61f:.20f;
                float descent=stage==0?-.025f:stage==1?.36f:stage==2?.78f:1;
                for(int i=0;i<next.Length;i++)
                {
                    var p=original[i];var delta=opening.Coordinates(new Vector2(p.X,p.Y));
                    var q=opening.Point(delta*scale);
                    var seat=Sample(q);
                    // Concentric rings share their direction and a coherent
                    // bowl floor. Do not independently clamp wall heights.
                    float z=stage==0?p.Z+.026f:Mix(Math.Max(p.Z,floor+.075f),floor,descent);
                    int category=stage==0?4:opening.EyeSide==0?12:8;
                    var color=stage==0?faceColor.Lerp(new Color(.085f,.038f,.062f),.46f):TissueColor(category==12?"mouth":"cavity").Lerp(faceColor,stage==1?.24f:.06f);
                    next[i]=Put(new Vector3(q.X,q.Y,z),category,color,0,seat);
                }
                Join(ring,next);ring=next;
            }
            int center=Put(new Vector3(opening.Center.X,opening.Center.Y,floor),opening.EyeSide==0?12:8,TissueColor("cavity"),0,floorSeat);
            Cap(ring,center);sockets.Add(new ApertureSeat(opening,rim,floor));
        }
        var outer=loops.Single(l=>l.Aperture<0).Loop;
        if(!CloseModuleBack(mesh,projection,outer,host,materials))return null;
        var result=CompleteModule(mesh,projection,materials,host,clearance);
        if(result is null)return null;
        host["module_apertures"]=sockets.Count;
        host["module_depth"]=sockets.Max(s=>Math.Max(0,(s.Rim-s.Floor)*projection.Radii.Z));
        host["module_triangles"]=result["indices"].AsInt32Array().Length/3;
        SeatFacialOrgans(host,result,projection,sockets);
        return result;
    }
    private void SeatFacialOrgans(D host,D module,BlobModuleProjection original,List<ApertureSeat> sockets)
    {
        var projection=new BlobModuleProjection(new BlobModuleProjection.Source(module),original.Center,original.Radii,original.Frame);
        foreach(var raw in features)
        {
            var f=raw.AsGodotDictionary();if(f["parent"].AsInt32()!=host["id"].AsInt32())continue;
            if(B(f,"module_root")){SeatModuleFringe(host,f,projection,sockets);continue;}
            if(!B(f,"surface_organ"))continue;
            var q=projection.Local(V(f,"center"));bool eye=S(f,"feature_type")=="embedded_eye";
            int side=eye?(q.X<0?-1:1):0;
            var found=sockets.FindIndex(a=>a.Shape.EyeSide==side);
            if(found<0){f["omitted"]=true;f["omission_reason"]="No valid local organ aperture";continue;}
            var socket=sockets[found];var r=V(f,"radii");var location=socket.Shape.Center;
            float z;
            if(eye)
            {
                r.X=Math.Min(r.X,socket.Shape.Radius.X*projection.Radii.X*.78f);r.Y=Math.Min(r.Y,socket.Shape.Radius.Y*projection.Radii.Y*.79f);r.Z=Math.Min(r.Z,Math.Min(r.X,r.Y)*.92f);
                f["radii"]=r;f["radii_profile"]=new A{r.X,r.X*.6f};
                float lens=r.Z/projection.Radii.Z;
                z=Math.Min(socket.Rim-.035f-lens*.65f,Math.Max(socket.Floor+.045f,socket.Rim-.15f));
            }
            else
            {
                var d=socket.Shape.Coordinates(new Vector2(q.X,q.Y));
                if(d.LengthSquared()<.001f)d=Vector2.Up;
                location=socket.Shape.Point(d.Normalized()*.87f);
                z=projection.Sample(location,out var lip)?lip.Z-r.Z/projection.Radii.Z*.40f:socket.Rim-.10f;
            }
            var point=projection.World(new Vector3(location.X,location.Y,z));
            var points=f["points"].AsGodotArray();var orientation=f["surface_basis"].AsBasis();
            f["center"]=point;points[0]=point;points[1]=point+orientation.Z*r.Z;
            f["module_seated"]=true;f["root_color"]=TissueColor(eye?"eye":"mouth");f["root_tissue"]=eye?11:12;
            f["surface_attachment"]=new D{["point"]=point,["normal"]=orientation.Z,["burial"]=r.Z*.35f,["module"]=host["id"]};
        }
    }
    private void SeatModuleFringe(D host,D feature,BlobModuleProjection projection,List<ApertureSeat> sockets)
    {
        var q=projection.Local(V(feature,"center"));var xy=new Vector2(q.X,q.Y);
        // Avoid putting a wide strip through the mouth or eye opening.
        foreach(var socket in sockets)
        {
            var uv=socket.Shape.Coordinates(xy);
            if(uv.LengthSquared()>=1.35f)continue;
            if(uv.LengthSquared()<.001f)uv=Vector2.Down;
            xy=socket.Shape.Point(uv.Normalized()*1.18f);
        }
        if(xy.LengthSquared()>.91f*.91f)xy=xy.Normalized()*.91f;
        if(!projection.Sample(xy,out var seat)||seat.Normal.Dot(projection.Frame.Z)<.10f)return;
        var points=feature["points"].AsGodotArray();float radius=V(feature,"radii").X;
        var surface=projection.World(new Vector3(xy.X,xy.Y,seat.Z));
        float burial=radius*.78f;var root=surface-seat.Normal*burial;var delta=root-points[0].AsVector3();
        if(delta.Length()>Size*.45)return;
        for(int i=0;i<points.Count;i++)
        {
            float t=(float)i/Math.Max(points.Count-1,1);points[i]=points[i].AsVector3()+delta*(1-t)*(1-t);
        }
        feature["center"]=root;feature["module_seated"]=true;feature["root_color"]=seat.Color;feature["root_tissue"]=seat.Tissue;
        feature["surface_attachment"]=new D{["point"]=surface,["normal"]=seat.Normal,["triangle"]=seat.Triangle,["burial"]=burial,["module"]=host["id"]};
    }
    /// <summary>Closed surface-following strips: large folded muscles,
    /// torn skin bands and tendinous sheaths. The visible front follows real
    /// body triangles; tapered edges converge below the body with matching
    /// tissue normals. Unlike an SDF noise bump, direction and cross-section
    /// are explicit and independent of the global mesh resolution.</summary>
    private D? TissueGraft(D host,BlobModuleProjection projection,int quality,bool materials,BlobPassageClearance clearance)
    {
        int rows=quality==0?18:quality==1?25:32,columns=quality==0?10:14;
        int id=host["id"].AsInt32(),style=host["graft_style"].AsInt32();
        var mesh=new MeshBuffer();var edge=new List<int>();
        var color=TissueColor(S(host,"tissue"));
        for(int row=0;row<=rows;row++)
        {
            float t=(float)row/rows;float y=Mix(-.94f,.94f,t);
            float arch=MathF.Sin(MathF.PI*t);float width=(.16f+.66f*MathF.Pow(Math.Max(0,arch),.58f))*(style==2?.72f:1);
            float center=.18f*MathF.Sin(t*5.6f+id*.73f)+.13f*MathF.Sin(t*9.4f+id*.3f);
            for(int col=0;col<=columns;col++)
            {
                float u=(float)col/columns*2-1;var q=new Vector2(center+u*width,y+.035f*MathF.Sin(u*4+id)*arch);
                if(!projection.Sample(q,out var seat)||seat.Normal.Dot(projection.Frame.Z)<.05f||seat.Z>2.2f)return null;
                float collar=1-(1-Smooth01(.48f,1,Math.Abs(u)))*Smooth01(0,.20f,t)*(1-Smooth01(.80f,1,t));
                float fiber=.5f+.5f*MathF.Sin(u*(style==0?11:17)+MathF.Sin(t*5+id)*1.65f);
                float wave=MathF.Sin(t*(style==1?24:13)+u*2+id);
                float ridge=(style==0?.20f:style==1?.15f:.13f)*MathF.Pow(fiber,2)*(.75f+wave*.24f);
                float profile=(.065f+ridge)*arch;
                float z=seat.Z+Mix(profile,-.045f,collar);
                var local=new Vector3(q.X,q.Y,z);
                AppendVertex(mesh,projection.World(local),seat.Normal,host,1,materials);
                mesh.Colors[^1]=materials?color.Lerp(seat.Color,.27f+collar*.73f):new Color(.36f,.32f,.26f);
                mesh.Uvs2[^1]=new Vector2(seat.Tissue,collar);mesh.Mechanics[^1]=collar;
            }
        }
        int stride=columns+1;
        for(int i=0;i<rows;i++)for(int j=0;j<columns;j++)
        {int a=i*stride+j,b=a+1,c=a+stride,d=c+1;mesh.Tri(a,c,b,b,c,d);}
        for(int j=0;j<columns;j++)edge.Add(j);
        for(int i=0;i<rows;i++)edge.Add(i*stride+columns);
        for(int j=columns;j>0;j--)edge.Add(rows*stride+j);
        for(int i=rows;i>0;i--)edge.Add(i*stride);
        // A fixed offset below the supporting front could cross the back of
        // a thin host. Use the same conforming tissue closure and occupied
        // interval collar seating as cavities and faces.
        if(!CloseModuleBack(mesh,projection,edge.ToArray(),host,materials))return null;
        var result=CompleteModule(mesh,projection,materials,host,clearance);
        if(result is not null)host["module_triangles"]=result["indices"].AsInt32Array().Length/3;
        return result;
    }
    /// <summary>One connected region with several irregular, individually
    /// deep cavities. The walls form local closed mesh topology over the
    /// actual carved body, rather than a collection of overlapping toruses.</summary>
    private D? CavityNest(D host,BlobModuleProjection projection,int quality,bool materials,BlobPassageClearance clearance)
    {
        int owner=host["id"].AsInt32();
        var candidates=new List<(D? Feature,Aperture Opening)>();
        foreach(var value in features)
        {
            var child=value.AsGodotDictionary();
            if(S(child,"feature_type")!="lattice_opening"||child["parent"].AsInt32()!=owner)continue;
            var p=projection.Local(V(child,"center"));var r=V(child,"radii");
            var xy=new Vector2(p.X,p.Y);
            var aperture=new Aperture(xy,new Vector2(r.X/projection.Radii.X,r.Y/projection.Radii.Y)*.95f,0,0,0,new Vector2(MathF.Sin(child["id"].AsInt32()*.71f)*.3f,MathF.Cos(child["id"].AsInt32()*.37f)*.4f),true);
            if(xy.Length()+Math.Max(aperture.Radius.X,aperture.Radius.Y)*1.12f>.84f)continue;
            if(!projection.Sample(xy,out var floor))continue;
            int supported=0;float rim=0;
            for(int k=0;k<12;k++)
            {
                float angle=MathF.Tau*k/12;var q=aperture.Point(new Vector2(MathF.Cos(angle),MathF.Sin(angle))*1.24f);
                if(projection.Sample(q,out var seat)){rim+=seat.Z;supported++;}
            }
            if(supported<10||floor.Z>rim/supported+.18f)continue;
            candidates.Add((child,aperture));if(candidates.Count>=8)break;
        }
        if(B(dna,"reference_growth")&&candidates.Count<8)
        {
            // Split a few oversized excavations into unequal oblique
            // chambers. Their septum belongs to this same continuous patch;
            // a large central hole no longer becomes a conventional mouth
            // surrounded by two similarly sized "eye" openings.
            var divided=new List<(D? Feature,Aperture Opening)>();int splits=0;
            foreach(var candidate in candidates)
            {
                var a=candidate.Opening;var radius=a.Radius;
                bool alongX=radius.X>=radius.Y;
                if(splits<2&&candidates.Count+splits<8&&Math.Max(radius.X,radius.Y)>.205f)
                {
                    float turn=.23f*MathF.Sin(owner*.63f+splits*2.17f);
                    var axis=alongX?new Vector2(MathF.Cos(turn),MathF.Sin(turn)):new Vector2(-MathF.Sin(turn),MathF.Cos(turn));
                    var across=new Vector2(-axis.Y,axis.X);
                    var first=alongX?new Vector2(.43f,.70f):new Vector2(.70f,.43f);
                    var second=alongX?new Vector2(.36f,.79f):new Vector2(.79f,.36f);
                    divided.Add((candidate.Feature,a with{Center=a.Center+(-axis*.48f+across*.055f)*radius,Radius=radius*first,Slope=.16f*MathF.Sin(owner+splits),Distortion=a.Distortion+new Vector2(.17f,-.11f)}));
                    divided.Add((candidate.Feature,a with{Center=a.Center+(axis*.53f-across*.035f)*radius,Radius=radius*second,Slope=-.13f*MathF.Cos(owner+splits),Distortion=a.Distortion+new Vector2(-.13f,.16f)}));
                    splits++;
                }
                else divided.Add(candidate);
            }
            candidates=divided;
            host["divided_chambers"]=splits;
        }
        // Local meshing is intentionally independent of the coarse SDF
        // grid. Supply additional physically modelled bowls when a tiny
        // subtractive opening was not resolved by that grid. They occupy
        // only an existing porous host with supported, exposed surface.
        if(candidates.Count<8)
        {
            int wanted=7+owner%2;
            float clusterAngle=owner*.63f;
            var clusterAxis=new Vector2(MathF.Cos(clusterAngle),MathF.Sin(clusterAngle));
            var clusterSide=new Vector2(-clusterAxis.Y,clusterAxis.X);
            for(int attempt=0;attempt<72&&candidates.Count<wanted;attempt++)
            {
                float angle=attempt*2.399963f+owner*.71f;
                float distance=attempt==0?.18f:.64f*MathF.Sqrt(((attempt*37+owner*11)%73+.5f)/73f);
                var spread=new Vector2(MathF.Cos(angle),MathF.Sin(angle))*distance;
                var xy=clusterAxis*(spread.X*.96f+.08f)+clusterSide*(spread.Y*.76f-.045f);
                // A dense patch mixes small chambers around the few larger
                // carved openings. A regular trio of similarly sized bowls
                // reads as a skull; these secondary pores have their own
                // varied depth, aspect, rim and shared connecting septa.
                float radius=.09f+.09f*((attempt*11+owner*3)%17)/16f;
                var aperture=new Aperture(xy,new Vector2(radius,radius*(.95f+.17f*MathF.Sin(angle+owner))),0,0,0,
                    new Vector2(MathF.Sin(angle*2)*.28f,MathF.Cos(angle*3)*.34f),true);
                float extent=Math.Max(aperture.Radius.X,aperture.Radius.Y);
                if(xy.Length()+extent*1.22f>.79f)continue;
                if(candidates.Any(c=>c.Opening.Center.DistanceTo(xy)<(Math.Max(c.Opening.Radius.X,c.Opening.Radius.Y)+extent)*1.10f))continue;
                if(!projection.Sample(xy,out var floor)||floor.Z>1.9f||floor.Normal.Dot(projection.Frame.Z)<.16f)continue;
                int supported=0;
                for(int k=0;k<12;k++)
                {
                    float a=MathF.Tau*k/12;var q=aperture.Point(new Vector2(MathF.Cos(a),MathF.Sin(a))*1.25f);
                    if(projection.Sample(q,out var seat)&&seat.Z>-.65f&&Math.Abs(seat.Z-floor.Z)<.53f&&seat.Normal.Dot(projection.Frame.Z)>.04f)supported++;
                }
                if(supported>=11)candidates.Add((null,aperture));
            }
        }
        if(candidates.Count<3)return null;
        int n=quality==0?32:quality==1?44:52;
        var apertures=candidates.Select(x=>x.Opening).ToList();Vector2[] xyGrid=Array.Empty<Vector2>();int[] front=Array.Empty<int>();var loops=new List<(int[] Loop,int Aperture)>();
        bool fitted=false;
        while(candidates.Count>=3&&!fitted)
        {
            foreach(float scale in new[]{1f,.88f,.76f})
            {
                apertures=candidates.Select(x=>x.Opening with{Radius=x.Opening.Radius*scale}).ToList();
                if(FaceTopology(n,apertures,1,out xyGrid,out front,out loops)){fitted=true;break;}
            }
            if(!fitted)candidates.RemoveAt(candidates.Count-1);
        }
        if(!fitted)return null;
        xyGrid=RoundApertureBoundaries(xyGrid,front,loops,apertures);
        var mesh=new MeshBuffer();var local=new List<Vector3>();var floors=new float[apertures.Count];var depth=new float[apertures.Count];var rimHeights=new float[apertures.Count];
        var tissue=TissueColor("sponge");float minimum=float.PositiveInfinity;
        foreach(var loop in loops.Where(x=>x.Aperture>=0))
        {
            var aperture=apertures[loop.Aperture];
            if(!projection.Sample(aperture.Center,out var floor))return null;
            float z=floor.Z+.024f;
            foreach(int index in loop.Loop)
            {
                var d=aperture.Coordinates(xyGrid[index]);
                // The final floor only occupies the narrow throat. Sampling
                // the outer wall here filled a deep opening up to its lip.
                // Wall rings are constrained separately below.
                foreach(float scale in new[]{.10f,.22f,.32f})
                {
                    if(!projection.Sample(aperture.Point(d*scale),out var seat))return null;
                    z=Math.Max(z,seat.Z+.024f);
                }
            }
            floors[loop.Aperture]=z;
            float worldRadius=Math.Min(aperture.Radius.X*projection.Radii.X,aperture.Radius.Y*projection.Radii.Y);
            float depthRatio=.88f+.68f*(.5f+.5f*MathF.Sin(owner*1.37f+loop.Aperture*2.43f));
            rimHeights[loop.Aperture]=Math.Clamp(worldRadius*depthRatio/projection.Radii.Z,.16f,.43f);
        }
        // Connect the chambers through shared, raised tissue. These septa are
        // part of the same closed patch as the cavity walls; they do not add
        // floating rings or another layer of intersecting tube meshes.
        var septa=new List<(int A,int B,float Width)>();
        for(int i=1;i<apertures.Count;i++)
        {
            int nearest=0;float distance=float.PositiveInfinity;
            for(int j=0;j<i;j++)
            {
                float d=apertures[i].Center.DistanceSquaredTo(apertures[j].Center);
                if(d<distance){distance=d;nearest=j;}
            }
            septa.Add((i,nearest,.040f+.020f*(.5f+.5f*MathF.Sin(owner+i*1.71f))));
        }
        int Add(Vector3 p,int category,Color pigment,float collar,BlobModuleProjection.Seat seat)
        {
            minimum=Math.Min(minimum,p.Z);int index=local.Count;local.Add(p);
            AppendVertex(mesh,projection.World(p),projection.Frame.Z,host,1,materials);
            mesh.Colors[^1]=materials?pigment.Lerp(seat.Color,collar):new Color(.36f,.32f,.26f);
            mesh.Uvs[^1]=new Vector2(category,category==8?.97f:(float)N(dna,"wetness"));
            mesh.Uvs2[^1]=new Vector2(collar>.001f?seat.Tissue:category,collar);mesh.Mechanics[^1]=collar;return index;
        }
        foreach(var q in xyGrid)
        {
            if(!projection.Sample(q,out var seat)||seat.Z>2.5f)return null;
            float angle=MathF.Atan2(q.Y,q.X);
            float radial=q.Length();
            float collar=Smooth01(.46f+.085f*MathF.Sin(angle*3+owner)+.055f*MathF.Sin(angle*5-owner*.43f),.965f,radial);
            float rise=.006f+.012f*MathF.Sin(q.X*9+MathF.Sin(q.Y*5+owner)*1.3f)*MathF.Cos(q.Y*12+owner*.4f);
            float lip=0,footprint=0;
            for(int index=0;index<apertures.Count;index++)
            {
                var aperture=apertures[index];float d=aperture.Coordinates(q).Length();
                float rim=1-Smooth01(1.05f,1.65f,d);
                float a=MathF.Atan2(q.Y-aperture.Center.Y,q.X-aperture.Center.X);
                float uneven=.94f+.12f*MathF.Sin(a*2+owner+index)+.055f*MathF.Sin(a*5-index*1.7f);
                rise=Math.Max(rise,Math.Max(0,floors[index]+rimHeights[index]*uneven-seat.Z)*rim);
                lip=Math.Max(lip,1-Smooth01(.11f,.42f,Math.Abs(d-1)));
                footprint=Math.Max(footprint,1-Smooth01(1.18f,1.70f,d));
            }
            foreach(var septum in septa)
            {
                var a=apertures[septum.A].Center;var b=apertures[septum.B].Center;var delta=b-a;
                float t=Math.Clamp((q-a).Dot(delta)/Math.Max(delta.LengthSquared(),.0001f),0,1);
                var axis=delta.Normalized();var side=new Vector2(-axis.Y,axis.X);
                var path=a.Lerp(b,t)+side*(MathF.Sin(t*MathF.PI)*.035f*MathF.Sin(owner+septum.A));
                float d=q.DistanceTo(path)/septum.Width;
                float strength=MathF.Exp(-d*d*1.65f);
                float ridge=Mix(floors[septum.A]+rimHeights[septum.A],floors[septum.B]+rimHeights[septum.B],t)-.055f*MathF.Sin(t*MathF.PI);
                rise=Math.Max(rise,Math.Max(0,ridge-seat.Z)*strength);
                lip=Math.Max(lip,strength*.48f);
            }
            // The blend follows the connected pore cluster, not a circular
            // raised plate. Local lips keep their depth while the surrounding
            // broad field merges earlier into the supporting body.
            collar*=1-footprint*.97f*(1-Smooth01(.86f,.975f,radial));
            float z=seat.Z+Mix(rise,-.044f,collar);
            var pigment=tissue.Lerp(seat.Color,.68f).Lerp(new Color(.066f,.036f,.050f),lip*.40f);
            int vertex=Add(new Vector3(q.X,q.Y,z),2,pigment,collar,seat);
            if(lip>.05f)mesh.Uvs[vertex]=new Vector2(2,Mathf.Lerp((float)N(dna,"wetness"),.94f,lip*(1-collar)));
        }
        mesh.Indices.AddRange(front);
        void Join(int[] a,int[] b){for(int i=0;i<a.Length;i++){int j=(i+1)%a.Length;mesh.Tri(a[j],a[i],b[i]);mesh.Tri(a[j],b[i],b[j]);}}
        void Cap(int[] ring,int center){for(int i=0;i<ring.Length;i++)mesh.Tri(ring[(i+1)%ring.Length],ring[i],center);}
        foreach(var loop in loops.Where(x=>x.Aperture>=0))
        {
            int k=loop.Aperture;var aperture=apertures[k];var ring=loop.Loop;
            var original=ring.Select(i=>local[i]).ToArray();float rim=original.Average(x=>x.Z),floor=floors[k];
            if(rim-floor<.11f)return null;
            depth[k]=(rim-floor)*projection.Radii.Z;
            for(int stage=0;stage<4;stage++)
            {
                float factor=stage==0?.93f:stage==1?.84f:stage==2?.63f:.20f;
                float descent=stage==0?0:stage==1?.43f:stage==2?.89f:1;
                var next=new int[ring.Length];
                for(int i=0;i<ring.Length;i++)
                {
                    var p=original[i];var d=aperture.Coordinates(new Vector2(p.X,p.Y));
                    var q=aperture.Point(d*factor);if(!projection.Sample(q,out var seat))return null;
                    float z=stage==0?p.Z+.023f:Mix(Math.Max(p.Z,floor+.055f),floor,descent);
                    if(stage>0)z=Math.Max(z,seat.Z+.018f);
                    int category=stage==0?2:8;
                    next[i]=Add(new Vector3(q.X,q.Y,z),category,stage==0?tissue.Lerp(seat.Color,.47f).Lerp(new Color(.068f,.038f,.050f),.40f):TissueColor("cavity").Lerp(tissue,stage==1?.13f:.025f),0,seat);
                    if(stage==0)mesh.Uvs[next[i]]=new Vector2(2,.96f);
                }
                Join(ring,next);ring=next;
            }
            projection.Sample(aperture.Center,out var middle);
            Cap(ring,Add(new Vector3(aperture.Center.X,aperture.Center.Y,floor),8,TissueColor("cavity"),0,middle));
        }
        var exterior=loops.Single(x=>x.Aperture<0).Loop;
        if(!CloseModuleBack(mesh,projection,exterior,host,materials))return null;
        var result=CompleteModule(mesh,projection,materials,host,clearance);
        if(result is null)return null;
        foreach(var child in candidates)if(child.Feature is D authored)authored["nest_seated"]=true;
        host["local_only_apertures"]=candidates.Count(x=>x.Feature is null);
        host["aperture_depths"]=depth;host["aperture_diameters"]=apertures.Select(x=>2*Math.Min(x.Radius.X*projection.Radii.X,x.Radius.Y*projection.Radii.Y)).ToArray();
        host["module_apertures"]=apertures.Count;host["cavity_septa"]=septa.Count;host["module_depth"]=depth.Max();host["module_triangles"]=result["indices"].AsInt32Array().Length/3;
        return result;
    }
    private D? HoleModule(D host,BlobModuleProjection projection,int quality,bool materials,BlobPassageClearance clearance)
    {
        int sides=quality==0?24:quality==1?32:40,id=host["id"].AsInt32();
        var mesh=new MeshBuffer();var outside=new int[sides];var ring=new int[sides];
        var rim=new float[sides];float mean=0,lowest=float.PositiveInfinity;
        Vector2 Q(int i,float r)
        {
            float a=MathF.Tau*i/sides,k=1+.10f*MathF.Sin(a*3+id)+.055f*MathF.Cos(a*5-id*.4f);
            return new Vector2(MathF.Cos(a),MathF.Sin(a))*r*k;
        }
        var fallback=new BlobModuleProjection.Seat(0,projection.Frame.Z,TissueColor("flesh"),0,0,-1);
        for(int i=0;i<sides;i++)
        {
            if(!projection.Sample(Q(i,1.24f),out var seat)||!projection.Sample(Q(i,1.42f),out _))return null;
            rim[i]=seat.Z;mean+=seat.Z/sides;
        }
        if(!projection.Sample(Vector2.Zero,out var centerSeat))return null;
        float floor=centerSeat.Z+.027f;
        for(int i=0;i<sides;i++)if(projection.Sample(Q(i,.28f),out var inner))floor=Math.Max(floor,inner.Z+.027f);
        if(mean-floor<.13f||mean>2.4f)return null;
        // Smooth the angular rim before building the nested wall rings.
        var originalRim=(float[])rim.Clone();
        for(int i=0;i<sides;i++)rim[i]=originalRim[i]*.58f+(originalRim[(i+1)%sides]+originalRim[(i+sides-1)%sides])*.21f;
        int Put(Vector2 q,float z,int tissue,Color color,float collar,BlobModuleProjection.Seat seat)
        {
            lowest=Math.Min(lowest,z);int i=mesh.Vertices.Count;
            AppendVertex(mesh,projection.World(new Vector3(q.X,q.Y,z)),projection.Frame.Z,host,1,materials);
            mesh.Colors[^1]=materials?color.Lerp(seat.Color,collar):new Color(.36f,.32f,.26f);
            mesh.Uvs[^1]=new Vector2(tissue,(float)N(dna,"wetness"));mesh.Uvs2[^1]=new Vector2(collar>.001f?seat.Tissue:tissue,collar);mesh.Mechanics[^1]=collar;
            return i;
        }
        float[] radii={1.42f,1.20f,1.0f,.82f,.60f,.34f,.13f};
        for(int stage=0;stage<radii.Length;stage++)
        {
            var next=new int[sides];
            for(int i=0;i<sides;i++)
            {
                var q=Q(i,radii[stage]);bool seated=projection.Sample(q,out var seat);if(!seated)seat=fallback;
                float z=stage==0?seat.Z-.045f:stage==1?seat.Z+.012f:stage==2?rim[i]+.075f:Mix(rim[i],floor,(stage-2)/4f);
                if(stage>=2&&seated){float difference=seat.Z+.018f-z;z+=Math.Max(0,difference);}
                float collar=stage==0?1:stage==1?.83f:stage==2?.33f:0;
                int tissue=stage<3?0:8;var color=stage<3?TissueColor("flesh").Lerp(seat.Color,.50f):TissueColor("cavity");
                next[i]=Put(q,z,tissue,color,collar,seat);
            }
            if(stage==0)outside=next;
            else for(int i=0;i<sides;i++){int j=(i+1)%sides;mesh.Tri(ring[i],ring[j],next[i]);mesh.Tri(ring[j],next[j],next[i]);}
            ring=next;
        }
        int cap=Put(Vector2.Zero,floor,8,TissueColor("cavity"),0,centerSeat);
        for(int i=0;i<sides;i++){int j=(i+1)%sides;mesh.Tri(ring[i],ring[j],cap);}
        if(!CloseModuleBack(mesh,projection,outside,host,materials))return null;
        var result=CompleteModule(mesh,projection,materials,host,clearance);
        if(result is not null){host["module_apertures"]=1;host["module_depth"]=(mean-floor)*projection.Radii.Z;host["module_triangles"]=result["indices"].AsInt32Array().Length/3;}
        return result;
    }
    private D? CompleteModule(MeshBuffer mesh,BlobModuleProjection projection,bool materials,D host,BlobPassageClearance clearance)
    {
        var result=mesh.Finish();
        Integrity._compact(result);Integrity.orient(result);Integrity.recompute_normals(result);
        var vertices=result["vertices"].AsVector3Array();var normals=result["normals"].AsVector3Array();var indices=result["indices"].AsInt32Array();
        if(!BlobLocalRefinement.ValidateClosed(vertices,indices,normals)){result.Dispose();return null;}
        // Test the complete closed mesh BEFORE publishing dependent face
        // seats or marking child cavities as covered by a connected nest.
        if(!clearance.TryAccept(vertices,indices,out int conflict))
        {
            host["module_clearance_conflict"]=conflict;
            host["module_omission"]="Opaque local tissue would close the last reserved architectural opening";
            foreach(string key in new[]{"module_back_start","module_back_triangles","module_back_samples","module_back_kind","module_back_thickness","divided_chambers"})
                host.Remove(key);
            result.Dispose();return null;
        }
        host.Remove("module_clearance_conflict");host.Remove("module_omission");
        var mechanics=result["mechanics"].AsFloat32Array();
        var uv=result["uvs"].AsVector2Array();var uv2=result["uvs2"].AsVector2Array();var colors=result["colors"].AsColorArray();
        for(int i=0;i<vertices.Length;i++)
        {
            float collar=mechanics[i*4+3];if(collar<.36f)continue;
            var q=projection.Local(vertices[i]);
            if(projection.Sample(new Vector2(q.X,q.Y),out var seat))
            {
                float gain=Smooth01(.36f,.94f,collar);
                var normal=normals[i].Lerp(seat.Normal,gain).Normalized();
                if(normal.IsFinite()&&normal.LengthSquared()>.1f)normals[i]=normal;
                if(materials)
                {
                    var blend=BlobMaterialMix.Blend(uv[i],uv2[i],seat.MaterialUv,seat.MaterialUv2,gain);
                    uv[i]=blend.Primary;uv2[i]=blend.Secondary;
                    colors[i]=colors[i].Lerp(seat.Color,gain*.75f);
                }
            }
        }
        result["normals"]=normals;
        if(materials){result["uvs"]=uv;result["uvs2"]=uv2;result["colors"]=colors;}
        result["module_seated"]=true;
        return result;
    }
}

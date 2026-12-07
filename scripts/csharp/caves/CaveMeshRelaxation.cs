using Godot;
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace PredatorIsle.Caves;

internal sealed partial class CaveMeshRelaxation
{
    private struct Corner
    {
        public Vector3 Point, Adjusted, Normal, Offset;
        public float Area, MinimumAltitude;
        public bool Fixed;
    }

    private readonly record struct Face(int A, int B, int C, Vector3 Cross);
    private readonly Dictionary<Vector3, int> _byPosition = new();
    private readonly List<Corner> _corners = new();
    private readonly List<Face> _faces = new();
    private readonly Dictionary<(int, int, int), int> _flatFaces = new();
    private readonly HashSet<int> _discardedFaces = new();

    public void Clear()
    {
        _byPosition.Clear();
        _corners.Clear();
        _faces.Clear();
        _flatFaces.Clear();
        _discardedFaces.Clear();
    }

    private int Index(Vector3 point)
    {
        ref int index = ref CollectionsMarshal.GetValueRefOrAddDefault(_byPosition, point, out bool exists);
        if (!exists)
        {
            index = _corners.Count;
            _corners.Add(new Corner { Point = point, Adjusted = point, MinimumAltitude = float.PositiveInfinity });
        }
        return index;
    }

    public void Add(Vector3 a, Vector3 b, Vector3 c, Vector3 cross,bool canonicalPortal=false)
    {
        int first = Index(a), second = Index(b), third = Index(c);
        // Zeros on a lattice face can emit the same triangle from both sides.
        // Opposite winding here encloses no rock, so discard both copies.
        // Canonical terrain cuts can also collapse onto the XZ diagonal at
        // distant float coordinates. Their Y rounding leaves an exact pair
        // of opposite vertical faces even though projected area is zero;
        // these need the same pairing before local topology is repaired.
        if ((canonicalPortal&&cross.Y==0)||
            (a.X == b.X && b.X == c.X && a.X % 2 == 0) ||
            (a.Y == b.Y && b.Y == c.Y && a.Y % 2 == 0) ||
            (a.Z == b.Z && b.Z == c.Z && a.Z % 2 == 0))
        {
            int low = Math.Min(first, Math.Min(second, third));
            int high = Math.Max(first, Math.Max(second, third));
            var key = (low, first + second + third - low - high, high);
            if (!_flatFaces.TryAdd(key, _faces.Count))
            {
                int prior = _flatFaces[key];
                // Index orientation also works when both crossings became
                // exactly collinear and their cross products are zero.
                if (DirectedEdge(_faces[prior],first,third,out _)) _discardedFaces.Add(prior);
                return;
            }
        }
        _faces.Add(new Face(first, second, third, cross));
    }

    public void Write(ICaveField field, Vector3 origin, bool portal, bool preciseShore,
        List<Vector3> vertices, List<Vector3> normals,Func<Vector3,bool>? fixedBoundary=null,
        Func<Vector3,Vector3,bool>? boundaryEdge=null)
    {
        var corners = CollectionsMarshal.AsSpan(_corners);
        var faces = CollectionsMarshal.AsSpan(_faces);
        bool hasDiscarded=_discardedFaces.Count>0;
        bool protectedFloors=field is CaveField native&&native.Kinds.Contains(6);
        // A portal can have tens of thousands of vertices, while most bins
        // contain no walking-support features. Resolve that immutable subset
        // once per bin for this mesh instead of scanning every feature for
        // every corner. The cache is local to this field and this write.
        Dictionary<Vector3I,int[]>? supportBins=protectedFloors?new():null;
        bool stratified=field is CaveField { StratigraphyEnabled:true };
        float worldMagnitude=Math.Max(Math.Abs(origin.X)+64,Math.Max(Math.Abs(origin.Y)+64,Math.Abs(origin.Z)+64));
        bool guardedSurface=stratified||MathF.BitIncrement(worldMagnitude)-worldMagnitude>=1f/64;
        float absoluteBed=float.NegativeInfinity;
        if(field is CaveField depthField&&depthField.maximum_depth<0)
        {
            absoluteBed=(float)depthField.maximum_depth;
            if(absoluteBed<depthField.maximum_depth)absoluteBed=MathF.BitIncrement(absoluteBed);
        }
        for (int i = 0; i < faces.Length; i++)
        {
            if (hasDiscarded&&_discardedFaces.Contains(i)) continue;
            var face = faces[i];
            ref var a = ref corners[face.A];
            ref var b = ref corners[face.B];
            ref var c = ref corners[face.C];
            float area = face.Cross.Length();
            var center = (a.Point + b.Point + c.Point) / 3;
            Accumulate(ref a, center, face.Cross, area);
            Accumulate(ref b, center, face.Cross, area);
            Accumulate(ref c, center, face.Cross, area);
            if(guardedSurface)
            {
                a.MinimumAltitude=Math.Min(a.MinimumAltitude,area/Math.Max(.00001f,b.Point.DistanceTo(c.Point)));
                b.MinimumAltitude=Math.Min(b.MinimumAltitude,area/Math.Max(.00001f,a.Point.DistanceTo(c.Point)));
                c.MinimumAltitude=Math.Min(c.MinimumAltitude,area/Math.Max(.00001f,a.Point.DistanceTo(b.Point)));
            }
        }
        foreach (ref var corner in corners)
        {
            if (corner.Area == 0) continue;
            var local = corner.Point - origin;
            corner.Fixed = local.X is 0 or 64 || local.Y is 0 or 64 || local.Z is 0 or 64||fixedBoundary?.Invoke(corner.Point)==true;
            // Fixed borders and precise shores never move. Avoid expensive
            // terrain sampling and normal normalization for those corners.
            if(corner.Fixed || preciseShore)continue;
            var normal = corner.Normal.Normalized();
            bool canonicalTerrain=false;
            if(field is PortalCaveField {CanonicalBoundary:true,include_surface_air:true} canonical)
            {
                double ground=canonical.SurfaceHeight(new Vector2(corner.Point.X,corner.Point.Z));
                canonical.SampleWithSurfaceHeight(corner.Point,ground,out int controller);
                // World-coordinate float spacing multiplied by a steep
                // slope can exceed a fixed millimetre proximity tolerance.
                // The actual controlling surface is the stable certificate.
                canonicalTerrain=controller==-4;
            }
            bool terrain = canonicalTerrain || portal && normal.Y > .25f &&
                Math.Abs(field.SurfaceHeight(new Vector2(corner.Point.X, corner.Point.Z)) - corner.Point.Y) < 1.25;
            // The narrow admitted support tops already satisfy the walking
            // grade. Relaxing them with neighbouring wall/underside faces can
            // create a steep collision facet even when average route samples
            // remain flat. Preserve only these existing tops; natural floors,
            // walls and ceilings retain ordinary geometric relaxation.
            if (terrain || protectedFloors&&OnProtectedFloor(field,corner.Point,.012,supportBins)) continue;
            float offset = (corner.Offset / corner.Area).Dot(normal);
            // A 40cm normal move is tiny on a broad wall but enormous on
            // a narrow CSG sliver. Bound it by the smallest incident altitude
            // rather than allowing relaxation to manufacture a sawtooth.
            float cap=guardedSurface?Math.Min(.40f,corner.MinimumAltitude*.22f):.40f;
            corner.Adjusted += normal * Mathf.Clamp(offset * .92f, -cap, cap);
            // Relaxation cannot move an exact hard-bed vertex, or a nearby
            // natural face, through the specified absolute world floor.
            corner.Adjusted.Y=Math.Max(corner.Adjusted.Y,absoluteBed);
        }
        // Moving a corner shared by several faces must preserve every face's winding.
        // Reset corners of any face that would fold and recheck its neighbours.
        bool changed;
        do
        {
            changed = false;
            for (int i = 0; i < faces.Length; i++)
            {
                if (hasDiscarded&&_discardedFaces.Contains(i)) continue;
                var face = faces[i];
                ref var a = ref corners[face.A];
                ref var b = ref corners[face.B];
                ref var c = ref corners[face.C];
                // A face whose three corners are already at their original
                // positions cannot trigger another reset. Later passes often
                // consist mostly of these settled faces.
                if(a.Adjusted==a.Point&&b.Adjusted==b.Point&&c.Adjusted==c.Point)continue;
                var cross = (c.Adjusted - a.Adjusted).Cross(b.Adjusted - a.Adjusted);
                // A projected-area bound alone allows a tiny sliver to grow
                // while turning almost ninety degrees. Its winding stays the
                // same algebraically but its face can point into the rock.
                // Bound angular rotation as well as projected area.
                float alignment = cross.Dot(face.Cross);
                float originalLengthSquared=face.Cross.LengthSquared();
                float minimumAlignment = Math.Max(.12f * originalLengthSquared,
                    .75f * MathF.Sqrt(cross.LengthSquared() * originalLengthSquared));
                if (alignment >= minimumAlignment) continue;
                a.Adjusted = a.Point;
                b.Adjusted = b.Point;
                c.Adjusted = c.Point;
                changed = true;
            }
        } while (changed);

        if(field is PortalCaveField {CanonicalBoundary:true,include_surface_air:true} canonicalPortal)
            RepairCanonicalTerrainProjection(canonicalPortal,origin,corners,faces,boundaryEdge);

        // Exact edge roots do not by themselves resolve a subcell CSG
        // crease. Repair a folded two-face patch only when an alternative
        // internal diagonal is supported by the canonical scalar on both
        // sides. The patch boundary, all vertices and winding stay intact.
        if(guardedSurface&&!preciseShore)
        {
            // Collect genuinely field-reversed slivers once. Earlier
            // repair passes sampled the same thousands of unaffected faces
            // repeatedly, even when no local repair was necessary.
            var reversed=new List<int>();
            for(int i=0;i<faces.Length;i++)
            {
                if(hasDiscarded&&_discardedFaces.Contains(i))continue;
                var f=faces[i];
                if(ReversedSliver(field,corners[f.A].Adjusted,corners[f.B].Adjusted,corners[f.C].Adjusted,origin))
                    reversed.Add(i);
            }
            if(reversed.Count>0)
            {
                RepairSurfaceFolds(field,origin,portal,protectedFloors,corners,faces,reversed);
                RelaxReversedStars(field,origin,portal,protectedFloors,corners,faces,reversed);
                ContractReversedEdges(field,origin,portal,protectedFloors,corners,faces,reversed);
            }
        }

        // A thin upward floor facet can cross two exact support roots at
        // a cap transition even when the actual scalar floor is nearly flat.
        // Repair the shared diagonal, never the individual vertex heights.
        // Canonical portal bakes retain their existing version and mesh.
        // Repair only ordinary interior cells, never their shared edges.
        if(stratified&&protectedFloors&&!preciseShore&&!portal)
        {
            RepairProtectedFloorFacets(field,origin,false,corners,faces,supportBins,boundaryEdge);
            ContractProtectedFloorSlivers(field,origin,corners,faces,supportBins);
        }

        // Edge contraction above can discard additional faces.
        hasDiscarded=_discardedFaces.Count>0;
        foreach (ref var corner in corners) corner.Normal = Vector3.Zero;
        for (int i = 0; i < faces.Length; i++)
        {
            if (hasDiscarded&&_discardedFaces.Contains(i)) continue;
            var face = faces[i];
            ref var a = ref corners[face.A];
            ref var b = ref corners[face.B];
            ref var c = ref corners[face.C];
            var cross = (c.Adjusted - a.Adjusted).Cross(b.Adjusted - a.Adjusted);
            a.Normal += cross;
            b.Normal += cross;
            c.Normal += cross;
        }
        foreach (ref var corner in corners)
            corner.Normal = corner.Fixed ? field.Normal(corner.Point) : corner.Normal.Normalized();
        for (int i = 0; i < faces.Length; i++)
        {
            if (_discardedFaces.Contains(i)) continue;
            var face = faces[i];
            var a = corners[face.A];
            var b = corners[face.B];
            var c = corners[face.C];
            var normal = (c.Adjusted - a.Adjusted).Cross(b.Adjusted - a.Adjusted).Normalized();
            WriteCorner(a, normal);
            WriteCorner(b, normal);
            WriteCorner(c, normal);
        }

        void WriteCorner(Corner corner, Vector3 faceNormal)
        {
            vertices.Add(corner.Adjusted - origin);
            var normal = corner.Normal;
            float alignment = normal.Dot(faceNormal);
            // Keep the shared normals for smooth walls but keep them in the
            // front hemisphere on tight folds and at floor-wall junctions.
            normals.Add(alignment < .15f ? (normal + faceNormal * (.35f - alignment)).Normalized() : normal);
        }
    }

    private static bool OnBoundary(Vector3 a,Vector3 b,Vector3 origin)
    {
        a-=origin;b-=origin;
        for(int axis=0;axis<3;axis++)
            if(a[axis]==b[axis]&&(a[axis]==0||a[axis]==64))return true;
        return false;
    }

    private static bool DirectedEdge(Face face,int u,int v,out int third)
    {
        if(face.A==u&&face.B==v){third=face.C;return true;}
        if(face.B==u&&face.C==v){third=face.A;return true;}
        if(face.C==u&&face.A==v){third=face.B;return true;}
        third=-1;return false;
    }

    private static bool ContainsEdge(Face face,int a,int b)
        => DirectedEdge(face,a,b,out _)||DirectedEdge(face,b,a,out _);

    private static Vector3 FaceCross(Vector3 a,Vector3 b,Vector3 c)=>(c-a).Cross(b-a);

    private static bool FieldAligned(ICaveField field,Vector3 a,Vector3 b,Vector3 c,Vector3 patchNormal,Vector3 origin)
    {
        var cross=FaceCross(a,b,c);
        if(cross.LengthSquared()<.000001f||cross.Dot(patchNormal)<=0)return false;
        var center=PreciseCenter(a,b,c,origin);var normal=cross.Normalized();
        double front=field.Sample(center+normal*.5f),back=field.Sample(center-normal*.5f);
        if(front>=-.015||back<=.015||Math.Abs(field.Sample(center))>.45)return false;
        return field.Sample(center+normal*.25f)<field.Sample(center-normal*.25f);
    }

    private void RepairSurfaceFolds(ICaveField field,Vector3 origin,bool portal,bool protectedFloors,
        Span<Corner> corners,Span<Face> faces,List<int> reversed)
    {
        // Ordinary well-conditioned faces require no scalar resampling.
        // A local under-resolved crease generally appears as a thin triangle;
        // bounded search is only performed after an actual field reversal.
        int repairs=0;
        Span<int> ids=stackalloc int[3];
        for(int pass=0;pass<2&&repairs<64;pass++)
        {
            int before=repairs;
            foreach(int i in reversed)
            {
                if(repairs>=64)break;
                if(_discardedFaces.Contains(i))continue;
                var face=faces[i];
                var a=corners[face.A].Adjusted;var b=corners[face.B].Adjusted;var c=corners[face.C].Adjusted;
                var cross=FaceCross(a,b,c);float area=cross.LengthSquared();
                float longest=Math.Max(a.DistanceSquaredTo(b),Math.Max(b.DistanceSquaredTo(c),c.DistanceSquaredTo(a)));
                if(area<=0||longest<=0||area/longest>.64f)continue;
                if(!Reversed(field,a,b,c,origin))continue;
                ids[0]=face.A;ids[1]=face.B;ids[2]=face.C;
                for(int edge=0;edge<3;edge++)
                {
                    int u=ids[edge],v=ids[(edge+1)%3],w=ids[(edge+2)%3];
                    var pu=corners[u].Adjusted;var pv=corners[v].Adjusted;var pw=corners[w].Adjusted;
                    if(OnBoundary(pu,pv,origin))continue;
                    int adjacent=-1,d=-1,incidence=0;
                    for(int j=0;j<faces.Length;j++)
                    {
                        if(_discardedFaces.Contains(j)||!ContainsEdge(faces[j],u,v))continue;
                        incidence++;
                        if(j!=i&&DirectedEdge(faces[j],v,u,out int other)){adjacent=j;d=other;}
                    }
                    if(incidence!=2||adjacent<0||d<0||d==w||d==u||d==v)continue;
                    var pd=corners[d].Adjusted;
                    if(OnBoundary(pw,pd,origin)||pw.DistanceSquaredTo(pd)>16f)continue;
                    // Neither collision benches nor the terrain/portal seam
                    // may be retriangulated by this natural-wall repair.
                    if(protectedFloors&&(OnProtectedFloor(field,pu,1)||OnProtectedFloor(field,pv,1)||
                        OnProtectedFloor(field,pw,1)||OnProtectedFloor(field,pd,1)))continue;
                    if(portal&&(NearTerrain(field,pu)||NearTerrain(field,pv)||NearTerrain(field,pw)||NearTerrain(field,pd)))continue;
                    bool diagonalExists=false;
                    for(int j=0;j<faces.Length&&!diagonalExists;j++)
                        if(!_discardedFaces.Contains(j)&&ContainsEdge(faces[j],w,d))diagonalExists=true;
                    if(diagonalExists)continue;
                    var oldOther=FaceCross(pv,pu,pd);
                    var patchNormal=(cross+oldOther).Normalized();
                    if(patchNormal.LengthSquared()<.5f)continue;
                    if(!FieldAligned(field,pw,pu,pd,patchNormal,origin)||!FieldAligned(field,pw,pd,pv,patchNormal,origin))continue;
                    // The new diagonal must stay within the sampled surface
                    // envelope, not form a bridge across the dissolved space.
                    bool close=true;
                    for(int k=1;k<=3;k++)
                        if(Math.Abs(field.Sample(pw.Lerp(pd,k*.25f)))>.45){close=false;break;}
                    if(!close)continue;
                    faces[i]=new Face(w,u,d,FaceCross(pw,pu,pd));
                    faces[adjacent]=new Face(w,d,v,FaceCross(pw,pd,pv));
                    repairs++;break;
                }
            }
            if(repairs==before)break;
        }
    }

    private static Vector3 PreciseCenter(Vector3 a,Vector3 b,Vector3 c,Vector3 origin)
        => ((a-origin)+(b-origin)+(c-origin))/3+origin;

    private static bool Reversed(ICaveField field,Vector3 a,Vector3 b,Vector3 c,Vector3 origin)
    {
        var cross=FaceCross(a,b,c);
        if(cross.LengthSquared()<1e-12f)return false;
        var normal=cross.Normalized();var center=PreciseCenter(a,b,c,origin);
        return field.Sample(center+normal*.5f)>.1&&field.Sample(center-normal*.5f)<-.1;
    }

    private static bool ReversedSliver(ICaveField field,Vector3 a,Vector3 b,Vector3 c,Vector3 origin)
    {
        float longest=Math.Max(a.DistanceSquaredTo(b),Math.Max(b.DistanceSquaredTo(c),c.DistanceSquaredTo(a)));
        return longest>0&&FaceCross(a,b,c).LengthSquared()/longest<=.64f&&Reversed(field,a,b,c,origin);
    }

    // An edge swap cannot repair every under-resolved CSG junction. A
    // continuous local vertex-star move can re-approximate the same scalar
    // surface without changing the patch boundary or its oriented topology.
    // Search only actual reversed slivers and accept only a strictly better
    // entire incident fan, never a flipped/deleted individual triangle.
    private void RelaxReversedStars(ICaveField field,Vector3 origin,bool portal,bool protectedFloors,
        Span<Corner> corners,Span<Face> faces,List<int> reversed)
    {
        int repaired=0;
        var incident=new List<int>(24);
        var neighbors=new List<int>(24);
        var oldReversed=new List<bool>(24);
        Span<int> ids=stackalloc int[3];
        foreach(int i in reversed)
        {
            if(repaired>=16)break;
            if(_discardedFaces.Contains(i))continue;
            var f=faces[i];var a=corners[f.A].Adjusted;var b=corners[f.B].Adjusted;var c=corners[f.C].Adjusted;
            float longest=Math.Max(a.DistanceSquaredTo(b),Math.Max(b.DistanceSquaredTo(c),c.DistanceSquaredTo(a)));
            if(longest<=0||FaceCross(a,b,c).LengthSquared()/longest>.64f||!Reversed(field,a,b,c,origin))continue;
            ids[0]=f.A;ids[1]=f.B;ids[2]=f.C;
            bool done=false;
            for(int vertex=0;vertex<3&&!done;vertex++)
            {
                int id=ids[vertex];var start=corners[id].Adjusted;
                if(corners[id].Fixed||portal&&NearTerrain(field,start)||
                    protectedFloors&&OnProtectedFloor(field,start,1))continue;
                incident.Clear();neighbors.Clear();oldReversed.Clear();
                Vector3 average=Vector3.Zero;
                bool unsafeFan=false;
                for(int j=0;j<faces.Length;j++)
                {
                    if(_discardedFaces.Contains(j))continue;
                    var other=faces[j];
                    if(other.A!=id&&other.B!=id&&other.C!=id)continue;
                    var x=corners[other.A].Adjusted;var y=corners[other.B].Adjusted;var z=corners[other.C].Adjusted;
                    if(portal&&(NearTerrain(field,x)||NearTerrain(field,y)||NearTerrain(field,z))||
                        protectedFloors&&(OnProtectedFloor(field,x,1)||OnProtectedFloor(field,y,1)||OnProtectedFloor(field,z,1)))
                    {unsafeFan=true;break;}
                    incident.Add(j);oldReversed.Add(Reversed(field,x,y,z,origin));
                    average+=FaceCross(x,y,z);
                    if(other.A!=id&&!neighbors.Contains(other.A))neighbors.Add(other.A);
                    if(other.B!=id&&!neighbors.Contains(other.B))neighbors.Add(other.B);
                    if(other.C!=id&&!neighbors.Contains(other.C))neighbors.Add(other.C);
                }
                if(unsafeFan||incident.Count<3||incident.Count>32||neighbors.Count<3||
                    average.LengthSquared()<1e-8f)continue;
                var normal=field.Normal(start);
                if(normal.LengthSquared()<.5f)continue;
                // Tangential directions are anchored to the actual surface,
                // with a field projection (not an arbitrary normal offset).
                var tangent=normal.Cross(Math.Abs(normal.Y)<.85f?Vector3.Up:Vector3.Right).Normalized();
                var bitangent=normal.Cross(tangent).Normalized();
                float cap=.65f;
                double startResidual=Math.Abs(field.Sample(start));
                Vector3 best=start;double bestScore=double.PositiveInfinity;
                for(int ring=0;ring<4;ring++)
                for(int direction=0;direction<16;direction++)
                {
                    float angle=direction*MathF.Tau/16;
                    var candidate=start+(tangent*MathF.Cos(angle)+bitangent*MathF.Sin(angle))*(.13f*(ring+1));
                    // Find a nearby canonical zero, without crossing the fixed
                    // world bed or permitting a nonlocal excursion.
                    for(int iteration=0;iteration<4;iteration++)
                    {
                        double value=field.Sample(candidate);
                        if(Math.Abs(value)<.006)break;
                        var gradient=field.Normal(candidate);
                        if(gradient.LengthSquared()<.5f)break;
                        double slope=(field.Sample(candidate-gradient*.06f)-field.Sample(candidate+gradient*.06f))/.12;
                        if(slope<=.02)break;
                        candidate+=gradient*(float)Math.Clamp(value/slope,-.15,.15);
                        if(candidate.DistanceSquaredTo(start)>cap*cap)break;
                    }
                    if(!candidate.IsFinite()||candidate.DistanceSquaredTo(start)>cap*cap||
                        (candidate-origin).X<=0||(candidate-origin).X>=64||
                        (candidate-origin).Y<=0||(candidate-origin).Y>=64||
                        (candidate-origin).Z<=0||(candidate-origin).Z>=64)continue;
                    if(field is CaveField native&&native.maximum_depth<0&&candidate.Y<native.maximum_depth)continue;
                    if(protectedFloors&&OnProtectedFloor(field,candidate,1)||portal&&NearTerrain(field,candidate))continue;
                    double residual=Math.Abs(field.Sample(candidate));
                    if(residual>Math.Max(.045,startResidual+.01))continue;
                    bool valid=true;double score=candidate.DistanceSquaredTo(start)+residual*residual*8;
                    for(int k=0;k<incident.Count;k++)
                    {
                        var face=faces[incident[k]];
                        var oldA=corners[face.A].Adjusted;var oldB=corners[face.B].Adjusted;var oldC=corners[face.C].Adjusted;
                        var x=face.A==id?candidate:oldA;var y=face.B==id?candidate:oldB;var z=face.C==id?candidate:oldC;
                        var cross=FaceCross(x,y,z);var oldCross=FaceCross(oldA,oldB,oldC);
                        if(cross.LengthSquared()<1e-8f||
                            (!oldReversed[k]&&cross.Dot(oldCross)<=.15f*MathF.Sqrt(cross.LengthSquared()*oldCross.LengthSquared())))
                        {valid=false;break;}
                        var n=cross.Normalized();var center=PreciseCenter(x,y,z,origin);
                        double front=field.Sample(center+n*.5f),back=field.Sample(center-n*.5f);
                        if(front>.1&&back<-.1||oldReversed[k]&&(front>=-.015||back<=.015)||
                            Math.Abs(field.Sample(center))>Math.Max(.65,Math.Abs(field.Sample(PreciseCenter(oldA,oldB,oldC,origin)))+.05))
                        {valid=false;break;}
                        score+=.01*Math.Abs(field.Sample(center));
                    }
                    if(valid&&score<bestScore){best=candidate;bestScore=score;}
                }
                if(double.IsFinite(bestScore))
                {
                    corners[id].Adjusted=best;repaired++;done=true;
                }
            }
        }
    }

    // A feature narrower than the tetrahedral sampling interval can
    // produce a fold that no single-vertex move can resolve. Contract only
    // a short internal edge with the manifold link condition: its two
    // endpoints share exactly the two opposite vertices of its incident
    // faces. The entire oriented perimeter stays unchanged. This is local
    // topology-preserving remeshing, not dropping a bad face in isolation.
    private void ContractReversedEdges(ICaveField field,Vector3 origin,bool portal,bool protectedFloors,
        Span<Corner> corners,Span<Face> faces,List<int> reversed)
    {
        var incident=new List<int>(32);
        var linkA=new HashSet<int>();var linkB=new HashSet<int>();
        var opposite=new HashSet<int>();
        var candidates=new List<Vector3>(24);
        var proposed=new List<(int Index,Face Face)>(32);
        var patchEdges=new Dictionary<(int,int),(int Count,int Balance)>();
        Span<int> ids=stackalloc int[3];
        bool Protected(Vector3 p)=>portal&&NearTerrain(field,p)||
            protectedFloors&&OnProtectedFloor(field,p,1);
        void Edge(int a,int b)
        {
            var key=(Math.Min(a,b),Math.Max(a,b));
            var value=patchEdges.GetValueOrDefault(key);
            patchEdges[key]=(value.Count+1,value.Balance+(a<b?1:-1));
        }
        int repairs=0;
        foreach(int i in reversed)
        {
            if(repairs>=16||_discardedFaces.Contains(i))continue;
            var face=faces[i];
            if(!Reversed(field,corners[face.A].Adjusted,corners[face.B].Adjusted,corners[face.C].Adjusted,origin))continue;
            ids[0]=face.A;ids[1]=face.B;ids[2]=face.C;
            for(int e=0;e<3;e++)
            {
                int keep=ids[e],drop=ids[(e+1)%3];
                var a=corners[keep].Adjusted;var b=corners[drop].Adjusted;
                if(corners[keep].Fixed||corners[drop].Fixed||
                    a.DistanceSquaredTo(b)>1f||Protected(a)||Protected(b))continue;
                incident.Clear();linkA.Clear();linkB.Clear();opposite.Clear();
                patchEdges.Clear();int forward=0,backward=0;bool safe=true;
                for(int j=0;j<faces.Length;j++)
                {
                    if(_discardedFaces.Contains(j))continue;
                    var f=faces[j];bool hasA=f.A==keep||f.B==keep||f.C==keep;
                    bool hasB=f.A==drop||f.B==drop||f.C==drop;
                    if(!hasA&&!hasB)continue;
                    if(Protected(corners[f.A].Adjusted)||Protected(corners[f.B].Adjusted)||Protected(corners[f.C].Adjusted))
                    {safe=false;break;}
                    incident.Add(j);Edge(f.A,f.B);Edge(f.B,f.C);Edge(f.C,f.A);
                    if(hasA)
                    {
                        if(f.A!=keep)linkA.Add(f.A);if(f.B!=keep)linkA.Add(f.B);if(f.C!=keep)linkA.Add(f.C);
                    }
                    if(hasB)
                    {
                        if(f.A!=drop)linkB.Add(f.A);if(f.B!=drop)linkB.Add(f.B);if(f.C!=drop)linkB.Add(f.C);
                    }
                    if(hasA&&hasB)
                    {
                        if(DirectedEdge(f,keep,drop,out int third)){forward++;opposite.Add(third);}
                        else if(DirectedEdge(f,drop,keep,out third)){backward++;opposite.Add(third);}
                        else{safe=false;break;}
                    }
                }
                if(!safe||incident.Count<4||incident.Count>48||forward!=1||backward!=1||opposite.Count!=2)continue;
                linkA.IntersectWith(linkB);
                if(!linkA.SetEquals(opposite))continue;
                // Every incident edge touching either contracted endpoint
                // must already be an oriented manifold edge. Retain the
                // exact remaining perimeter for the post-contraction check.
                foreach(var pair in patchEdges)
                {
                    var (u,v)=pair.Key;
                    if((u==keep||u==drop||v==keep||v==drop)&&
                        (pair.Value.Count!=2||pair.Value.Balance!=0)){safe=false;break;}
                    if(pair.Value.Count>2||pair.Value.Count==2&&pair.Value.Balance!=0){safe=false;break;}
                }
                if(!safe)continue;
                var perimeter=new Dictionary<(int,int),int>();
                foreach(var pair in patchEdges)
                    if(pair.Value.Count==1)perimeter[pair.Key]=pair.Value.Balance;
                // Try the original endpoints and several points on the
                // short edge, projected toward the actual field zero.
                candidates.Clear();
                for(int k=0;k<=8;k++)
                {
                    var point=a.Lerp(b,k/8f);
                    candidates.Add(point);
                    for(int step=0;step<5;step++)
                    {
                        double value=field.Sample(point);
                        if(Math.Abs(value)<.004)break;
                        var normal=field.Normal(point);
                        if(normal.LengthSquared()<.5f)break;
                        double slope=(field.Sample(point-normal*.06f)-field.Sample(point+normal*.06f))/.12;
                        if(slope<.02)break;
                        point+=normal*(float)Math.Clamp(value/slope,-.12,.12);
                    }
                    if(!candidates.Contains(point))candidates.Add(point);
                }
                bool found=false;var best=Vector3.Zero;double bestScore=double.PositiveInfinity;
                foreach(var point in candidates)
                {
                    var local=point-origin;
                    if(!point.IsFinite()||local.X<=0||local.X>=64||local.Y<=0||local.Y>=64||local.Z<=0||local.Z>=64||
                        point.DistanceSquaredTo(a)>1f||point.DistanceSquaredTo(b)>1f||Protected(point)||
                        field is CaveField native&&native.maximum_depth<0&&point.Y<native.maximum_depth)continue;
                    double residual=Math.Abs(field.Sample(point));
                    if(residual>Math.Max(.08,Math.Min(Math.Abs(field.Sample(a)),Math.Abs(field.Sample(b)))+.02))continue;
                    bool good=true;double score=point.DistanceSquaredTo(a)+point.DistanceSquaredTo(b)+8*residual*residual;
                    foreach(int j in incident)
                    {
                        var f=faces[j];
                        if(ContainsEdge(f,keep,drop))continue;
                        var x=corners[f.A].Adjusted;var y=corners[f.B].Adjusted;var z=corners[f.C].Adjusted;
                        var oldCross=FaceCross(x,y,z);
                        var oldCenter=PreciseCenter(x,y,z,origin);
                        bool oldBad=Reversed(field,x,y,z,origin);
                        if(f.A==keep||f.A==drop)x=point;
                        if(f.B==keep||f.B==drop)y=point;
                        if(f.C==keep||f.C==drop)z=point;
                        var cross=FaceCross(x,y,z);
                        if(cross.LengthSquared()<1e-8f||
                            !oldBad&&cross.Dot(oldCross)<=.1f*MathF.Sqrt(cross.LengthSquared()*oldCross.LengthSquared()))
                        {good=false;break;}
                        var normal=cross.Normalized();var center=PreciseCenter(x,y,z,origin);
                        double front=field.Sample(center+normal*.5f),back=field.Sample(center-normal*.5f);
                        if(front>.1&&back<-.1||oldBad&&(front>=-.015||back<=.015)||
                            Math.Abs(field.Sample(center))>Math.Max(.65,Math.Abs(field.Sample(oldCenter))+.05))
                        {good=false;break;}
                        score+=.02*Math.Abs(field.Sample(center));
                    }
                    if(good&&score<bestScore){bestScore=score;best=point;found=true;}
                }
                if(!found)continue;
                proposed.Clear();patchEdges.Clear();
                foreach(int j in incident)
                {
                    var f=faces[j];if(ContainsEdge(f,keep,drop))continue;
                    int x=f.A==drop?keep:f.A,y=f.B==drop?keep:f.B,z=f.C==drop?keep:f.C;
                    proposed.Add((j,new Face(x,y,z,FaceCross(x==keep?best:corners[x].Adjusted,
                        y==keep?best:corners[y].Adjusted,z==keep?best:corners[z].Adjusted))));
                    Edge(x,y);Edge(y,z);Edge(z,x);
                }
                int boundary=0;
                foreach(var pair in patchEdges)
                {
                    if(pair.Value.Count==1)
                    {boundary++;if(!perimeter.TryGetValue(pair.Key,out int direction)||direction!=pair.Value.Balance){safe=false;break;}}
                    else if(pair.Value.Count!=2||pair.Value.Balance!=0){safe=false;break;}
                }
                if(!safe||boundary!=perimeter.Count||proposed.Count!=incident.Count-2)continue;
                // Replace the complete incident fan in one operation.
                foreach(int j in incident)if(ContainsEdge(faces[j],keep,drop))_discardedFaces.Add(j);
                foreach(var item in proposed)faces[item.Index]=item.Face;
                corners[keep].Adjusted=best;repairs++;break;
            }
        }
    }

    // Squared horizontal grade of an oriented upward surface. Use double
    // arithmetic for ratios of narrow triangles at distant coordinates.
    private static double FloorGradeSquared(Vector3 cross)
        =>cross.Y>0?((double)cross.X*cross.X+(double)cross.Z*cross.Z)/((double)cross.Y*cross.Y):double.PositiveInfinity;

    private static double ProjectedAltitudeSquared(Vector3 a,Vector3 b,Vector3 c,Vector3 cross)
    {
        static double Run(Vector3 p,Vector3 q)
        {
            double x=(double)p.X-q.X,z=(double)p.Z-q.Z;return x*x+z*z;
        }
        double longest=Math.Max(Run(a,b),Math.Max(Run(b,c),Run(c,a)));
        return longest>0?(double)cross.Y*cross.Y/longest:0;
    }

    private static bool MatchesProtectedFloorPatch(ICaveField field,Vector3 a,Vector3 b,Vector3 c)
    {
        // A valid replacement stays on the same scalar floor. Check the
        // interior and its edges, rather than trusting a pleasing normal.
        // A centimetre-scale cap transition is tolerable; walls and a real
        // raised ledge must never be bridged by this numerical repair.
        foreach(var weights in new[]{new Vector2(1f/3,1f/3),new Vector2(.5f,0),new Vector2(0,.5f),
            new Vector2(.5f,.5f),new Vector2(.25f,.25f)})
        {
            var p=a+(b-a)*weights.X+(c-a)*weights.Y;
            if(Math.Abs(field.Sample(p))>.04||
                field.Sample(p+Vector3.Up*.06f)>=0||field.Sample(p-Vector3.Up*.06f)<=0)return false;
        }
        return true;
    }

    private void RepairProtectedFloorFacets(ICaveField field,Vector3 origin,bool portal,
        Span<Corner> corners,Span<Face> faces,Dictionary<Vector3I,int[]>? supportBins,
        Func<Vector3,Vector3,bool>? boundaryEdge)
    {
        // Ordinary floor triangles and all wall/ceiling geometry take the
        // original path. Restrict topology changes to badly conditioned
        // upward slivers whose four corners belong to existing support tops.
        const double GradeThresholdSquared=.22*.22;
        const double AllowedGradeSquared=.25*.25;
        const double ThinAltitudeSquared=.30*.30;
        var support=new Dictionary<int,bool>();
        bool Supported(int index,Vector3 p)
        {
            if(support.TryGetValue(index,out bool result))return result;
            result=(!portal||!NearTerrain(field,p))&&IsProtectedFloorRoot(field,p,supportBins);
            support.Add(index,result);return result;
        }
        var candidates=new List<int>();
        for(int i=0;i<faces.Length;i++)
        {
            if(_discardedFaces.Contains(i))continue;
            var f=faces[i];var a=corners[f.A].Adjusted;var b=corners[f.B].Adjusted;var c=corners[f.C].Adjusted;
            var cross=FaceCross(a,b,c);
            if(cross.Y<=0||FloorGradeSquared(cross)<=GradeThresholdSquared||
                ProjectedAltitudeSquared(a,b,c,cross)>=ThinAltitudeSquared)continue;
            if(Supported(f.A,a)&&Supported(f.B,b)&&Supported(f.C,c))candidates.Add(i);
        }
        if(candidates.Count==0)return;
        static (int,int) Edge(int a,int b)=>a<b?(a,b):(b,a);
        var adjacent=new Dictionary<(int,int),HashSet<int>>();
        foreach(int i in candidates)
        {
            var f=faces[i];adjacent.TryAdd(Edge(f.A,f.B),new());
            adjacent.TryAdd(Edge(f.B,f.C),new());adjacent.TryAdd(Edge(f.C,f.A),new());
        }
        void Link(int a,int b,int index,bool add)
        {
            if(!adjacent.TryGetValue(Edge(a,b),out var set))return;
            if(add)set.Add(index);else set.Remove(index);
        }
        void Links(Face f,int index,bool add)
        {Link(f.A,f.B,index,add);Link(f.B,f.C,index,add);Link(f.C,f.A,index,add);}
        for(int i=0;i<faces.Length;i++)if(!_discardedFaces.Contains(i))Links(faces[i],i,true);
        bool Boundary(Vector3 a,Vector3 b)=>OnBoundary(a,b,origin)||boundaryEdge?.Invoke(a,b)==true;
        Span<int> ids=stackalloc int[3];
        foreach(int i in candidates)
        {
            var f=faces[i];var a=corners[f.A].Adjusted;var b=corners[f.B].Adjusted;var c=corners[f.C].Adjusted;
            var cross=FaceCross(a,b,c);
            double oldGrade=FloorGradeSquared(cross),oldAltitude=ProjectedAltitudeSquared(a,b,c,cross);
            if(cross.Y<=0||oldGrade<=GradeThresholdSquared||oldAltitude>=ThinAltitudeSquared)continue;
            ids[0]=f.A;ids[1]=f.B;ids[2]=f.C;
            for(int e=0;e<3;e++)
            {
                int u=ids[e],v=ids[(e+1)%3],w=ids[(e+2)%3];
                var pu=corners[u].Adjusted;var pv=corners[v].Adjusted;var pw=corners[w].Adjusted;
                if(Boundary(pu,pv)||!adjacent.TryGetValue(Edge(u,v),out var incidence)||incidence.Count!=2||
                    !incidence.Contains(i))continue;
                int other=-1;foreach(int index in incidence)if(index!=i)other=index;
                if(other<0||_discardedFaces.Contains(other)||!DirectedEdge(faces[other],v,u,out int d)||d==w)continue;
                var pd=corners[d].Adjusted;
                if(!Supported(u,pu)||!Supported(v,pv)||!Supported(w,pw)||!Supported(d,pd)||
                    Boundary(pw,pd)||pw.DistanceSquaredTo(pd)>16f)continue;
                var oldOther=FaceCross(pv,pu,pd);
                if(oldOther.Y<=0||FloorGradeSquared(oldOther)>AllowedGradeSquared)continue;
                var first=FaceCross(pv,pw,pd);var second=FaceCross(pw,pu,pd);
                // Positive projected area on both replacement triangles
                // proves the internal diagonal stays inside the same
                // projected quadrilateral (no inverted or overlapping face).
                if(first.Y<=0||second.Y<=0)continue;
                double newGrade=Math.Max(FloorGradeSquared(first),FloorGradeSquared(second));
                double newAltitude=Math.Min(ProjectedAltitudeSquared(pv,pw,pd,first),
                    ProjectedAltitudeSquared(pw,pu,pd,second));
                if(newGrade>AllowedGradeSquared||newGrade>=oldGrade*.75||
                    newAltitude<=Math.Min(oldAltitude,ProjectedAltitudeSquared(pv,pu,pd,oldOther))*1.1)continue;
                bool existing=false;
                for(int j=0;j<faces.Length&&!existing;j++)
                    if(j!=i&&j!=other&&!_discardedFaces.Contains(j)&&ContainsEdge(faces[j],w,d))existing=true;
                if(existing||!MatchesProtectedFloorPatch(field,pv,pw,pd)||!MatchesProtectedFloorPatch(field,pw,pu,pd))continue;
                Links(f,i,false);Links(faces[other],other,false);
                faces[i]=new Face(v,w,d,first);faces[other]=new Face(w,u,d,second);
                Links(faces[i],i,true);Links(faces[other],other,true);
                break;
            }
        }
    }

    private static bool IsProtectedFloorRoot(ICaveField field,Vector3 point,Dictionary<Vector3I,int[]>? bins)
    {
        if(OnProtectedFloor(field,point,.035,bins))return true;
        // A root on an overlapping capsule cap need not be on its
        // analytic top plane. Verify actual kind-6 and vertical crossing.
        if(field is not CaveField native)return false;
        double value=native.SampleWithController(point,out int controller);
        return controller>=0&&controller/2<native.Kinds.Count&&native.Kinds[controller/2]==6&&
            Math.Abs(value)<=.02&&field.Sample(point+Vector3.Up*.06f)<0&&
            field.Sample(point-Vector3.Up*.06f)>0;
    }

    // Resolve a poorly conditioned protected floor fan that cannot be
    // repaired by changing a single diagonal. Contract only a short edge
    // strictly inside the cell, preserving its manifold link and perimeter.
    private void ContractProtectedFloorSlivers(ICaveField field,Vector3 origin,
        Span<Corner> corners,Span<Face> faces,Dictionary<Vector3I,int[]>? bins)
    {
        const double gradeLimit=.25*.25;
        var candidates=new List<int>();
        for(int i=0;i<faces.Length;i++)
        {
            if(_discardedFaces.Contains(i))continue;
            var f=faces[i];var a=corners[f.A].Adjusted;var b=corners[f.B].Adjusted;var c=corners[f.C].Adjusted;
            var cross=FaceCross(a,b,c);
            if(cross.Y<=0||FloorGradeSquared(cross)<=gradeLimit||
                ProjectedAltitudeSquared(a,b,c,cross)>=.25*.25||
                Math.Min(a.DistanceSquaredTo(b),Math.Min(b.DistanceSquaredTo(c),c.DistanceSquaredTo(a)))>.25*.25)continue;
            if(IsProtectedFloorRoot(field,a,bins)&&IsProtectedFloorRoot(field,b,bins)&&
                IsProtectedFloorRoot(field,c,bins))candidates.Add(i);
        }
        if(candidates.Count==0)return;
        var incident=new List<int>(32);
        var firstLink=new HashSet<int>();var secondLink=new HashSet<int>();var opposites=new HashSet<int>();
        var edges=new Dictionary<(int,int),(int Count,int Balance)>();
        var perimeter=new Dictionary<(int,int),int>();
        var replacements=new List<(int Index,Face Face)>();
        void Edge(int a,int b)
        {
            var key=(Math.Min(a,b),Math.Max(a,b));var value=edges.GetValueOrDefault(key);
            edges[key]=(value.Count+1,value.Balance+(a<b?1:-1));
        }
        bool Interior(Vector3 p)
        {var q=p-origin;return q.X>0&&q.X<64&&q.Y>0&&q.Y<64&&q.Z>0&&q.Z<64;}
        int repairs=0;
        Span<int> ids=stackalloc int[3];
        foreach(int index in candidates)
        {
            if(repairs>=32||_discardedFaces.Contains(index))continue;
            var face=faces[index];
            var faceCross=FaceCross(corners[face.A].Adjusted,corners[face.B].Adjusted,corners[face.C].Adjusted);
            if(faceCross.Y<=0||FloorGradeSquared(faceCross)<=gradeLimit)continue;
            ids[0]=face.A;ids[1]=face.B;ids[2]=face.C;
            for(int edge=0;edge<3;edge++)
            {
                int keep=ids[edge],drop=ids[(edge+1)%3];
                var a=corners[keep].Adjusted;var b=corners[drop].Adjusted;
                if(corners[keep].Fixed||corners[drop].Fixed||!Interior(a)||!Interior(b)||
                    a.DistanceSquaredTo(b)>.25*.25)continue;
                incident.Clear();firstLink.Clear();secondLink.Clear();opposites.Clear();edges.Clear();
                int forward=0,backward=0;bool safe=true;
                for(int j=0;j<faces.Length;j++)
                {
                    if(_discardedFaces.Contains(j))continue;
                    var f=faces[j];bool first=f.A==keep||f.B==keep||f.C==keep;
                    bool second=f.A==drop||f.B==drop||f.C==drop;
                    if(!first&&!second)continue;
                    var x=corners[f.A].Adjusted;var y=corners[f.B].Adjusted;var z=corners[f.C].Adjusted;
                    if(FaceCross(x,y,z).Y<=0||!IsProtectedFloorRoot(field,x,bins)||
                        !IsProtectedFloorRoot(field,y,bins)||!IsProtectedFloorRoot(field,z,bins))
                    {safe=false;break;}
                    incident.Add(j);Edge(f.A,f.B);Edge(f.B,f.C);Edge(f.C,f.A);
                    if(first){if(f.A!=keep)firstLink.Add(f.A);if(f.B!=keep)firstLink.Add(f.B);if(f.C!=keep)firstLink.Add(f.C);}
                    if(second){if(f.A!=drop)secondLink.Add(f.A);if(f.B!=drop)secondLink.Add(f.B);if(f.C!=drop)secondLink.Add(f.C);}
                    if(first&&second)
                    {
                        if(DirectedEdge(f,keep,drop,out int opposite)){forward++;opposites.Add(opposite);}
                        else if(DirectedEdge(f,drop,keep,out opposite)){backward++;opposites.Add(opposite);}
                        else{safe=false;break;}
                    }
                }
                if(!safe||incident.Count<4||incident.Count>48||forward!=1||backward!=1||opposites.Count!=2)continue;
                firstLink.IntersectWith(secondLink);
                if(!firstLink.SetEquals(opposites))continue;
                perimeter.Clear();
                foreach(var pair in edges)
                {
                    var (u,v)=pair.Key;
                    bool internalEdge=u==keep||u==drop||v==keep||v==drop;
                    if(pair.Value.Count==1&&!internalEdge)perimeter[pair.Key]=pair.Value.Balance;
                    else if(pair.Value.Count!=2||pair.Value.Balance!=0){safe=false;break;}
                }
                if(!safe||perimeter.Count<3)continue;
                var best=Vector3.Zero;double bestScore=double.PositiveInfinity;
                for(int trial=0;trial<9;trial++)
                {
                    var point=a.Lerp(b,trial/8f);
                    if(trial>0&&trial<8)
                    {
                        var low=point-Vector3.Up*.04f;var high=point+Vector3.Up*.04f;
                        if(field.Sample(low)<=0||field.Sample(high)>=0)continue;
                        for(int step=0;step<10;step++)
                        {
                            var middle=(low+high)*.5f;
                            if(field.Sample(middle)<0)high=middle;else low=middle;
                        }
                        point=(low+high)*.5f;
                    }
                    if(!Interior(point)||!IsProtectedFloorRoot(field,point,bins))continue;
                    if(field is CaveField native&&native.maximum_depth<0&&point.Y<native.maximum_depth)continue;
                    double score=point.DistanceSquaredTo(a)+point.DistanceSquaredTo(b);bool good=true;
                    foreach(int j in incident)
                    {
                        var f=faces[j];if(ContainsEdge(f,keep,drop))continue;
                        var x=f.A==keep||f.A==drop?point:corners[f.A].Adjusted;
                        var y=f.B==keep||f.B==drop?point:corners[f.B].Adjusted;
                        var z=f.C==keep||f.C==drop?point:corners[f.C].Adjusted;
                        var cross=FaceCross(x,y,z);double grade=FloorGradeSquared(cross);
                        if(cross.Y<=1e-6f||grade>gradeLimit||!MatchesProtectedFloorPatch(field,x,y,z))
                        {good=false;break;}
                        score+=grade*.01;
                    }
                    if(good&&score<bestScore){bestScore=score;best=point;}
                }
                if(!double.IsFinite(bestScore))continue;
                replacements.Clear();edges.Clear();
                foreach(int j in incident)
                {
                    var f=faces[j];if(ContainsEdge(f,keep,drop))continue;
                    int x=f.A==drop?keep:f.A,y=f.B==drop?keep:f.B,z=f.C==drop?keep:f.C;
                    replacements.Add((j,new Face(x,y,z,FaceCross(x==keep?best:corners[x].Adjusted,
                        y==keep?best:corners[y].Adjusted,z==keep?best:corners[z].Adjusted))));
                    Edge(x,y);Edge(y,z);Edge(z,x);
                }
                int boundary=0;
                foreach(var pair in edges)
                {
                    if(pair.Value.Count==1)
                    {boundary++;if(!perimeter.TryGetValue(pair.Key,out int direction)||direction!=pair.Value.Balance){safe=false;break;}}
                    else if(pair.Value.Count!=2||pair.Value.Balance!=0){safe=false;break;}
                }
                if(!safe||boundary!=perimeter.Count||replacements.Count!=incident.Count-2)continue;
                foreach(int j in incident)if(ContainsEdge(faces[j],keep,drop))_discardedFaces.Add(j);
                foreach(var replacement in replacements)faces[replacement.Index]=replacement.Face;
                corners[keep].Adjusted=best;repairs++;break;
            }
        }
    }

    private static bool NearTerrain(ICaveField field,Vector3 p)
        => Math.Abs(field.SurfaceHeight(new Vector2(p.X,p.Z))-p.Y)<3;

    private static bool OnProtectedFloor(ICaveField source,Vector3 point,double tolerance=.012,
        Dictionary<Vector3I,int[]>? supportBins=null)
    {
        if(source is not CaveField field)return false;
        var bin=field.bin_cell(point);
        if(supportBins is not null)
        {
            if(!supportBins.TryGetValue(bin,out var support))
            {
                var filtered=new List<int>();
                if(field.TryGetBin(bin,out var candidates))
                    foreach(int feature in candidates)if(field.Kinds[feature]==6)filtered.Add(feature);
                support=filtered.ToArray();supportBins[bin]=support;
            }
            return Matches(field,point,tolerance,support);
        }
        return field.TryGetBin(bin,out var features)&&Matches(field,point,tolerance,CollectionsMarshal.AsSpan(features));
    }
    private static bool Matches(CaveField field,Vector3 point,double tolerance,ReadOnlySpan<int> features)
    {
        foreach(int feature in features)
        {
            if(field.Kinds[feature]!=6)continue;
            var a=field.Begins[feature];var b=field.Ends[feature];
            var q=new Vector2(point.X-a.X,point.Z-a.Z);var direction=field.Directions[feature];
            double along=q.Dot(direction)/field.SpanSquared[feature];
            double floor=CaveField.Lerp(a.Y,b.Y,along);
            if(field.continuous_route_floors)
            {
                if(along<0&&double.IsFinite(field.EndpointGrades[feature*2]))
                    floor=a.Y+along*field.SpanLength[feature]*field.EndpointGrades[feature*2];
                else if(along>1&&double.IsFinite(field.EndpointGrades[feature*2+1]))
                    floor=b.Y+(along-1)*field.SpanLength[feature]*field.EndpointGrades[feature*2+1];
            }
            if(Math.Abs(point.Y-floor)>tolerance)continue;
            double radiusSquared=(q-direction*(float)Math.Clamp(along,0,1)).LengthSquared();
            double width=field.Dimensions[feature].X;
            if(radiusSquared<=width*width+.002)return true;
        }
        return false;
    }

    private static void Accumulate(ref Corner corner, Vector3 center, Vector3 cross, float area)
    {
        corner.Normal += cross;
        corner.Offset += (center - corner.Point) * area;
        corner.Area += area;
    }
}

using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Frozen, actual geological CSG regression: source seed 1895931209,
/// region (-7,5), chunk (-167,-9,140). These seventeen intersecting dissolved
/// volumes and retained-rock features exposed interpolation and smoothing
/// failures independently of subsequent changes to the growth algorithm.</summary>
internal static class CaveMeshIntegrityChecks
{
    internal static D Measurements {get;private set;}=new();
    private readonly record struct Primitive(Vector3 A,Vector3 B,Vector2 Size,int Kind);
    private static readonly Primitive[] Primitives=
    {
        new(new(-10705.4013671875f,-629.288513183594f,8951.255859375f), new(-10743.0263671875f,-672.468933105469f,8914.7568359375f), new(57.0299415588379f,48.0606536865234f), 4),
        new(new(-10715.1572265625f,-608.561889648438f,8921.708984375f), new(-10752.5849609375f,-553.144958496094f,8949.6513671875f), new(37.7597007751465f,39.7264213562012f), 4),
        new(new(-10684.810546875f,-654.684509277344f,8938.2255859375f), new(-10631.087890625f,-617.269226074219f,8937.1474609375f), new(44.1047248840332f,37.8466491699219f), 4),
        new(new(-10718.0234375f,-604.334411621094f,8955.1357421875f), new(-10728.6103515625f,-571.363464355469f,9017.3173828125f), new(37.023250579834f,39.5584297180176f), 4),
        new(new(-10668.13671875f,-619.366638183594f,8922.2841796875f), new(-10651.794921875f,-558.59765625f,8943.6650390625f), new(33.6703147888184f,33.5359077453613f), 4),
        new(new(-10702.91796875f,-661.087890625f,9029.1640625f), new(-10735.853515625f,-612.807189941406f,9065.591796875f), new(38.9628105163574f,39.1181297302246f), 4),
        new(new(-10655.7333984375f,-582.30322265625f,8972.609375f), new(-10670.912109375f,-584.83544921875f,9024.1240234375f), new(29.5428066253662f,27.9830551147461f), 4),
        new(new(-10583.10546875f,-605.579162597656f,8924.7392578125f), new(-10635.810546875f,-572.540466308594f,8936.7197265625f), new(29.8634548187256f,31.5031623840332f), 4),
        new(new(-10736.19140625f,-584.740356445312f,9040.3408203125f), new(-10685.54296875f,-580.177124023438f,9071.4296875f), new(27.104959487915f,29.839225769043f), 4),
        new(new(-10602.0556640625f,-592.879150390625f,8968.0244140625f), new(-10618.6796875f,-556.500915527344f,9007.5703125f), new(27.6482620239258f,26.8770618438721f), 4),
        new(new(-10665.4296875f,-603.771667480469f,9038.1611328125f), new(-10694.65625f,-570.250122070312f,9071.498046875f), new(25.6469860076904f,25.7478370666504f), 4),
        new(new(-10554.0751953125f,-617.001647949219f,8933.419921875f), new(-10549.4052734375f,-546.821655273438f,8929.6728515625f), new(28.3427810668945f,33.7051200866699f), 4),
        new(new(-10729.4287109375f,-638.705444335938f,9044.0390625f), new(-10703.3212890625f,-529.629150390625f,9060.064453125f), new(16.6436634063721f,17.8346557617188f), 5),
        new(new(-10664.1728515625f,-650.226989746094f,8927.888671875f), new(-10658.1181640625f,-543.661926269531f,8935.810546875f), new(15.4178199768066f,17.8525562286377f), 5),
        new(new(-10661.546875f,-639.126586914062f,8992.4599609375f), new(-10661.716796875f,-528.737548828125f,8993.0400390625f), new(16.4369316101074f,21.493350982666f), 5),
        new(new(-10607.892578125f,-633.104858398438f,8981.57421875f), new(-10609.451171875f,-526.486572265625f,8985.283203125f), new(15.5964040756226f,20.2092323303223f), 5),
        new(new(-10669.2392578125f,-646.929138183594f,9043.8916015625f), new(-10682.5283203125f,-535.627624511719f,9059.0498046875f), new(16.7760829925537f,18.3315734863281f), 5),
    };
    internal static CaveField Fixture()
    {
        var field=new CaveField{maximum_depth=-1000,minimum_roof=10,
            height=Callable.From<double,double,double>((x,z)=>1000)};
        field.GeologicalSeed=105784;
        foreach(var p in Primitives)
            if(!field.append_feature(p.A,p.B,p.Size,p.Kind,12))throw new InvalidOperationException("Geological mesh fixture exceeded field limits");
        return field;
    }
    internal static void Run(Action<bool,string> require)
    {
        CheckEndpointWeld(require);
        // The fixed full-cohort survey exposed subcell CSG folds in these
        // two generated chunks. Independently check topology as well as the
        // canonical field orientation, rather than flipping individual faces.
        foreach(var item in new[]{(132837763L,new Vector2I(-3,-2),new Vector3I(-54,1,-27)),
            (308136598L,new Vector2I(3,-2),new Vector3I(82,-9,-47))})
        {
            var surface=Callable.From<double,double,double>((x,z)=>120);
            var water=Callable.From<double,double,double>((x,z)=>-2000);
            using var generated=new CaveNetwork{activity=.82,EntrancesPerRegion=3,geological_morphology=true,chamber_variety=true};
            generated.configure(surface,water,item.Item1,-1000);
            var region=generated.region(item.Item2);
            using var source=new CaveField{maximum_depth=-1000,minimum_roof=generated.minimum_roof};
            require(source.compile(new A{region},surface),"Generated fold regression compilation failed");
            using var extractor=new CaveMesher{SmoothSurface=true};
            using var patch=extractor.build(source,item.Item3,2);
            require(patch.Count>0,"Generated fold regression has no mesh");
            Inspect(source,patch,(Vector3)item.Item3*64,require);
        }
        // Quad split must avoid an ill-conditioned diagonal without changing
        // the four canonical boundary cuts. A perfect square keeps the old tie.
        require(CaveMesher.BetterQuadDiagonal(new Vector3(0,0,0),new Vector3(1,0,0),
            new Vector3(2,0,.01f),new Vector3(0,0,1)),"Geological quad split retained a nearly collinear sliver");
        require(!CaveMesher.BetterQuadDiagonal(Vector3.Zero,Vector3.Right,Vector3.Right+Vector3.Back,Vector3.Back),
            "Canonical quad diagonal tie is unstable");
        CaveSupportClearanceChecks.Run(require);
        var support=CaveTraversalMeshChecks.CheckFiniteSupportRegression(require);
        var generatedSupport=CaveProtectedFloorChecks.Run(require);
        var supportCrossing=CaveSupportCrossingChecks.Run(require);
        var supportDepth=CaveSupportDepthChecks.Run(require);
        using var field=Fixture();var key=new Vector3I(-167,-9,140);
        using var mesher=new CaveMesher{SmoothSurface=true,capture_boundary_values=true};
        using var neighbour=new CaveMesher{SmoothSurface=true,capture_boundary_values=true};
        using var frontiers=new CaveStreamFrontiers();
        var arrays=mesher.build(field,key,2);
        require(arrays.Count>0,"Geological mesh regression fixture is empty");
        var stats=Inspect(field,arrays,(Vector3)key*64,require);
        var originalBytes=GD.VarToBytes(arrays);
        var seals=frontiers.BuildCollision(field,key,mesher.boundary_values);
        var vertices=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        int matchedFaces=0;
        var offsets=new[]{Vector3I.Right,Vector3I.Up,Vector3I.Back};
        for(int axis=0;axis<3;axis++)
        {
            var next=key+offsets[axis];var other=neighbour.build(field,next,2);
            var av=vertices.Where(p=>p[axis]==64).Select(p=>p+(Vector3)key*64).ToHashSet();
            var bv=other.Count==0?new HashSet<Vector3>():other[(int)Mesh.ArrayType.Vertex].AsVector3Array()
                .Where(p=>p[axis]==0).Select(p=>p+(Vector3)next*64).ToHashSet();
            require(av.SetEquals(bv),"Canonical refined geological cuts disagree across axis "+axis);
            if(av.Count==0)continue;
            require(mesher.boundary_values[axis*2+1].AsFloat32Array().AsSpan().SequenceEqual(
                neighbour.boundary_values[axis*2].AsFloat32Array()),"Geological frontier scalar changed across axis "+axis);
            int face=axis*2+1;
            require(seals.ContainsKey(face),"Missing geological frontier collision seal");
            var cap=seals[face].AsGodotArray()[(int)Mesh.ArrayType.Vertex].AsVector3Array().Select(p=>p+(Vector3)key*64).ToHashSet();
            require(av.All(cap.Contains),"Frontier collision uses obsolete interpolated cave outline on axis "+axis);
            matchedFaces++;
        }
        require(matchedFaces>0,"Geological mesh fixture did not exercise a shared crossing face");
        var rebuilt=neighbour.build(field,key,2);
        require(originalBytes.AsSpan().SequenceEqual(GD.VarToBytes(rebuilt)),"Recycled mesher changed canonical geological mesh");
        using var legacy=new CaveMesher{SmoothSurface=true,RefineGeologicalCrossings=false};
        var before=legacy.build(field,key,2);
        var prior=Inspect(field,before,(Vector3)key*64,(_,_)=>{});
        stats["linear_interpolation_reference"]=prior;stats["verified_shared_faces"]=matchedFaces;
        stats["source_seed"]=1895931209;stats["source_region"]=new A{-7,5};stats["chunk"]=new A{-167,-9,140};
        stats["geological_refined_edges"]=mesher.GeologicalRefinedEdges;
        stats["geological_refinement_evaluations"]=mesher.GeologicalRefinementEvaluations;
        stats["finite_support_collision_regression"]=support;
        stats["generated_support_collision_regression"]=generatedSupport;
        stats["support_air_owner_collision_regression"]=supportCrossing;
        stats["support_depth_collision_regression"]=supportDepth;
        Measurements=stats;
        GD.Print("Geological mesh integrity: "+Json.Stringify(stats));
    }
    private static void CheckEndpointWeld(Action<bool,string> require)
    {
        // A linear plane almost touching this ordinary world lattice corner
        // previously produced two different boundary Y coordinates after X/Z
        // rounded onto the shared chunk face. Values are exact plane samples;
        // a single native formation supplies the canonical geological mode.
        using var field=new CaveField{maximum_depth=-1000,height=Callable.From<double,double,double>((x,z)=>1000)};
        var end=new Vector3(10880,-90,-4338);
        require(field.append_feature(end,end,new Vector2(32,32),4,8),"Endpoint weld fixture rejected");
        using var mesher=new CaveMesher();mesher.PrepareCrossings(field);
        var diagonal=end-new Vector3(2,2,0);var vertical=end-Vector3.Up*2;
        double Plane(Vector3 p)=>.00015+.3*(p.Y-end.Y)+.25*(p.X-end.X);
        var a=mesher.crossing(diagonal,end,Plane(diagonal),Plane(end));
        var b=mesher.crossing(vertical,end,Plane(vertical),Plane(end));
        require(a==end&&b==end,"Canonical geological crossings retain a sub-precision boundary T-junction");
        require(mesher.crossing(end,diagonal,Plane(end),Plane(diagonal))==a,
            "Reversing a near-endpoint crossing changed its canonical weld");
    }
    private static int Compare(Vector3 a,Vector3 b)
    {int c=a.X.CompareTo(b.X);if(c!=0)return c;c=a.Y.CompareTo(b.Y);return c!=0?c:a.Z.CompareTo(b.Z);}
    internal static D Inspect(ICaveField field,A arrays,Vector3 origin,Action<bool,string> require,
        Func<Vector3,Vector3,bool>? boundaryEdge=null)
    {
        var vertices=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var normals=arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
        require(vertices.Length%3==0&&normals.Length==vertices.Length,"Malformed geological mesh arrays");
        var edges=new Dictionary<(Vector3,Vector3),(int Count,int Direction)>();
        int reversed=0,uncertain=0,nonmanifold=0,inconsistent=0,holes=0;var residuals=new List<double>();
        void Edge(Vector3 a,Vector3 b)
        {
            int sign=1;if(Compare(a,b)>0){(a,b)=(b,a);sign=-1;}
            edges.TryGetValue((a,b),out var prior);edges[(a,b)]=(prior.Count+1,prior.Direction+sign);
        }
        for(int i=0;i<vertices.Length;i+=3)
        {
            var a=vertices[i];var b=vertices[i+1];var c=vertices[i+2];
            var normal=(c-a).Cross(b-a).Normalized();
            bool validFace=a.IsFinite()&&b.IsFinite()&&c.IsFinite()&&normal.LengthSquared()>.5f;
            if(!validFace)
            {
                GD.Print($"MESH_DEGENERATE_FACE origin={origin} face={i/3} a={a} b={b} c={c} cross={(c-a).Cross(b-a)}");
                if(field is PortalCaveField portal)
                    foreach(var point in new[]{a+origin,b+origin,c+origin})
                    {
                        double height=portal.SurfaceHeight(new Vector2(point.X,point.Z));
                        double scalar=portal.SampleWithSurfaceHeight(point,height,out int controller);
                        GD.Print($"MESH_DEGENERATE_POINT point={point} terrain_y={height:R} scalar={scalar:R} controller={controller}");
                    }
                int incident=0;
                for(int at=0;at<vertices.Length&&incident<32;at+=3)
                {
                    bool touches=false;
                    for(int j=0;j<3;j++)touches|=vertices[at+j]==a||vertices[at+j]==b||vertices[at+j]==c;
                    if(!touches)continue;
                    incident++;
                    GD.Print($"MESH_DEGENERATE_INCIDENT face={at/3} a={vertices[at]} b={vertices[at+1]} c={vertices[at+2]}");
                }
            }
            require(validFace,"Non-finite or degenerate geological mesh face");
            for(int j=i;j<i+3;j++)require(normals[j].IsFinite()&&normals[j].Dot(normal)>0,"Geological vertex normal points through its rendered face");
            Edge(a,b);Edge(b,c);Edge(c,a);
            var center=(a+b+c)/3+origin;
            double f=field.Sample(center+normal*.5f),r=field.Sample(center-normal*.5f);
            if(f>.1&&r<-.1)reversed++;
            else if(!(f<-.1&&r>.1))uncertain++;
            residuals.Add(Math.Abs(field.Sample(center)));
        }
        foreach(var pair in edges)
        {
            var (a,b)=pair.Key;var incidence=pair.Value;
            bool boundary=boundaryEdge?.Invoke(a,b)==true;
            for(int axis=0;axis<3;axis++)boundary|=a[axis]==b[axis]&&(a[axis]==0||a[axis]==64);
            if(incidence.Count>2)
            {
                nonmanifold++;
                if(boundaryEdge is not null&&nonmanifold<=4)
                {
                    GD.Print($"CANONICAL_MULTIPLE_EDGE origin={origin} a={a} b={b} count={incidence.Count}");
                    for(int at=0;at<vertices.Length;at+=3)
                    {
                        bool hasA=false,hasB=false;
                        for(int k=0;k<3;k++){hasA|=vertices[at+k]==a;hasB|=vertices[at+k]==b;}
                        if(hasA&&hasB)GD.Print($"CANONICAL_MULTIPLE_FACE a={vertices[at]} b={vertices[at+1]} c={vertices[at+2]}");
                    }
                }
            }
            else if(incidence.Count==2&&incidence.Direction!=0)inconsistent++;
            else if(incidence.Count==1&&!boundary)
            {
                holes++;
                if(boundaryEdge is not null&&holes<=8)
                    GD.Print($"CANONICAL_UNPAIRED_EDGE origin={origin} a={a} b={b}");
            }
        }
        require(nonmanifold==0,"Geological mesh has non-manifold edges: "+nonmanifold);
        require(inconsistent==0,"Geological mesh has inconsistent face winding: "+inconsistent);
        require(holes==0,"Geological mesh has unpaired edges inside chunk: "+holes);
        // This is intentionally stricter than manifold orientation. A valid
        // oriented mesh can still approximate a subcell CSG feature poorly;
        // retain that independent failure rather than claiming it is fixed.
        require(reversed==0,"Geological mesh has field-orientation disagreements: "+reversed);
        return new D{["triangles"]=vertices.Length/3,["nonmanifold_edges"]=nonmanifold,
            ["inconsistent_winding_edges"]=inconsistent,["interior_unpaired_edges"]=holes,
            ["field_orientation_disagreements"]=reversed,["orientation_uncertain_triangles"]=uncertain,
            ["absolute_center_scalar_residual"]=CaveGeometryMetrics.Distribution(residuals),
            ["scope"]="Production 2m mesh and collision-source triangles; oriented-manifold topology, field approximation, exact seam cuts and frontier collision outlines. This does not exercise the live physics server."};
    }
}

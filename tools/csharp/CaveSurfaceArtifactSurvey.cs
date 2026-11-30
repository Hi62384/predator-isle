using Godot;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Attributes a recorded visible wall defect without changing the
/// production field, resolution, collision or lighting. The one-metre mesh is
/// an explicitly labelled diagnostic reference, never a gameplay setting.</summary>
public partial class CaveSurfaceArtifactSurvey:Node
{
    private readonly record struct Face(Vector3 A,Vector3 B,Vector3 C,Vector3 Center,
        Vector3 Normal,Vector3 CanonicalNormal);
    public override void _Ready()
    {
        int checks=0,failures=0;var messages=new A();var evidence=new D();
        void Require(bool ok,string message){checks++;if(ok)return;failures++;if(messages.Count<64)messages.Add(message);}
        try
        {
            long seed=132837763;var region=new Vector2I(-3,-2);
            var eye=new Vector3(-4166.503f,-574.584f,-2263.313f);
            var direction=new Vector3(-.943866f,-.330329f,0).Normalized();
            string folder=ProjectSettings.GlobalizePath("res://data/cave_surface_artifact");
            bool reference=true;
            foreach(string argument in OS.GetCmdlineUserArgs())
            {
                if(argument.StartsWith("output="))folder=ProjectSettings.GlobalizePath(argument[7..]);
                else if(argument.StartsWith("seed="))seed=long.Parse(argument[5..],CultureInfo.InvariantCulture);
                else if(argument.StartsWith("region=")){var v=argument[7..].Split(',');region=new(int.Parse(v[0]),int.Parse(v[1]));}
                else if(argument.StartsWith("eye="))eye=Vector(argument[4..]);
                else if(argument.StartsWith("direction="))direction=Vector(argument[10..]).Normalized();
                else if(argument=="no-reference")reference=false;
            }
            Directory.CreateDirectory(folder);
            using var keep=new TerrainBenchmarkResources();
            var terrain=keep.Retain(GD.Load<Resource>("res://config/world/terrain_settings.tres"));
            var settings=keep.Retain(GD.Load<Resource>("res://config/caves/cave_settings.tres"));
            using var work=new CaveWorkload();
            if(!work.configure(terrain,settings,seed,0))throw new InvalidOperationException("Artifact source configuration rejected");
            using var bundle=work.BuildLocalMap(region);
            if(!work.use_bundle(bundle)||work.field is not CaveField field)
                throw new InvalidOperationException("Artifact source field rejected");
            if(field is PortalCaveField portal)portal.include_surface_air=false;
            Require(field.sample(eye)<-.25,"Recorded artifact eye is no longer in canonical air; no substitute camera was chosen");
            byte[] frozen=GD.VarToBytes(bundle);File.WriteAllBytes(Path.Combine(folder,"source-map.bin"),frozen);
            evidence["source_map_sha256"]=Convert.ToHexString(SHA256.HashData(frozen)).ToLowerInvariant();
            evidence["seed"]=seed;evidence["region"]=new A{region.X,region.Y};
            evidence["eye"]=Vec(eye);evidence["direction"]=Vec(direction);evidence["eye_scalar"]=field.sample(eye);
            var low=(Vector3I)((eye-Vector3.One*32)/64).Floor();
            var high=(Vector3I)((eye+Vector3.One*32)/64).Floor();var keys=new List<Vector3I>();
            for(int z=low.Z;z<=high.Z;z++)for(int y=low.Y;y<=high.Y;y++)for(int x=low.X;x<=high.X;x++)
                if(field.HasChunk(new Vector3I(x,y,z)))keys.Add(new(x,y,z));
            Require(keys.Count>0&&keys.Count<=8,"Artifact capture lost its bounded fixed camera neighbourhood");
            evidence["cells"]=new A(keys.Select(k=>(Variant)new A{k.X,k.Y,k.Z}));
            var variants=new A();
            variants.Add(Measure(field,keys,eye,direction,folder,"production-2m",2,true,Require));
            variants.Add(Measure(field,keys,eye,direction,folder,"unrelaxed-2m",2,false,(_,_)=>{}));
            if(reference)variants.Add(Measure(field,keys,eye,direction,folder,"diagnostic-1m",1,true,(_,_)=>{}));
            evidence["variants"]=variants;
            evidence["scope"]="Fixed recorded camera and production field. Production 2m integrity is asserted; unrelaxed 2m and diagnostic 1m meshes attribute a visible artifact. Offline two-sided flat diagnostic shading is not live culling, collision or appearance acceptance. Canonical-normal panels isolate shading only and do not replace geometry.";
        }
        catch(Exception error){failures++;messages.Add(error.ToString());GD.PrintErr(error.ToString());}
        evidence["failures"]=messages;evidence["failure_count"]=failures;
        MigrationEvidence.Write("cave-surface-artifact",checks,failures==0,evidence);
        GD.Print($"CAVE_SURFACE_ARTIFACT checks={checks} failures={failures}");GetTree().Quit(failures==0?0:1);
    }

    private static D Measure(CaveField field,List<Vector3I> keys,Vector3 eye,Vector3 direction,string folder,
        string name,int step,bool smooth,Action<bool,string> require)
    {
        using var mesher=new CaveMesher{SmoothSurface=smooth};var faces=new List<Face>();
        var vertexResiduals=new List<double>();var normalErrors=new List<double>();var unique=new HashSet<Vector3>();
        var edges=new Dictionary<(Vector3,Vector3),List<int>>();var chunks=new A();
        var render=new CaveMeshEvidencePerspective(eye,direction,name,800,600);
        var canonicalRender=new CaveMeshEvidencePerspective(eye,direction,name+"-canonical-normal",800,600);
        long refined=0,evaluated=0;int triangles=0;
        var clock=System.Diagnostics.Stopwatch.StartNew();
        foreach(var key in keys)
        {
            using var arrays=mesher.build(field,key,step);if(arrays.Count==0)continue;
            var origin=(Vector3)key*64;
            if(name=="production-2m")chunks.Add(CaveMeshIntegrityChecks.Inspect(field,arrays,origin,require));
            var vertices=arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var normals=arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();triangles+=vertices.Length/3;
            refined+=mesher.GeologicalRefinedEdges;evaluated+=mesher.GeologicalRefinementEvaluations;
            for(int i=0;i<vertices.Length;i+=3)
            {
                var a=vertices[i]+origin;var b=vertices[i+1]+origin;var c=vertices[i+2]+origin;
                var center=(a+b+c)/3;var toward=center-eye;
                render.Triangle(a,b,c,normals[i]+normals[i+1]+normals[i+2]);
                // Only the visible forward neighbourhood contributes artifact
                // metrics; the selected chunks and production integrity stay
                // fixed, including walls outside this camera's field of view.
                if(toward.LengthSquared()>48*48||toward.Dot(direction)<.15f)continue;
                var normal=(c-a).Cross(b-a).Normalized();var canonical=field.Normal(center);
                canonicalRender.Triangle(a,b,c,canonical);
                normalErrors.Add(Angle(normal,canonical));int face=faces.Count;
                faces.Add(new(a,b,c,center,normal,canonical));
                Edge(a,b,face);Edge(b,c,face);Edge(c,a,face);
                foreach(var p in new[]{a,b,c})if(unique.Add(p))vertexResiduals.Add(Math.Abs(field.sample(p)));
            }
        }
        var dihedral=new List<double>();var excess=new List<double>();var examples=new List<(double Excess,D Data)>();
        foreach(var item in edges)
        {
            if(item.Value.Count!=2)continue;var a=faces[item.Value[0]];var b=faces[item.Value[1]];
            double actual=Angle(a.Normal,b.Normal),expected=Angle(a.CanonicalNormal,b.CanonicalNormal);
            double extra=Math.Max(0,actual-expected);dihedral.Add(actual);excess.Add(extra);
            if(extra<25)continue;
            field.SampleWithController(a.Center,out int first);field.SampleWithController(b.Center,out int second);
            examples.Add((extra,new D{["edge_a"]=Vec(item.Key.Item1),["edge_b"]=Vec(item.Key.Item2),
                ["face_a"]=new A{Vec(a.A),Vec(a.B),Vec(a.C)},["face_b"]=new A{Vec(b.A),Vec(b.B),Vec(b.C)},
                ["mesh_dihedral_degrees"]=actual,["canonical_normal_change_degrees"]=expected,
                ["controller_a"]=first,["controller_b"]=second}));
        }
        var result=new D{["variant"]=name,["resolution_m"]=step,["relaxation"]=smooth,["triangles"]=triangles,
            ["forward_metric_triangles"]=faces.Count,["forward_unique_vertices"]=unique.Count,
            ["vertex_scalar_residual_m"]=CaveGeometryMetrics.Distribution(vertexResiduals),
            ["face_to_canonical_normal_degrees"]=CaveGeometryMetrics.Distribution(normalErrors),
            ["adjacent_face_angle_degrees"]=CaveGeometryMetrics.Distribution(dihedral),
            ["angle_above_canonical_change_degrees"]=CaveGeometryMetrics.Distribution(excess),
            ["excess_angle_over_25_degrees_edges"]=examples.Count,
            ["largest_excess_examples"]=new A(examples.OrderByDescending(p=>p.Excess).Take(16).Select(p=>(Variant)p.Data)),
            ["refined_edges"]=refined,["refinement_evaluations"]=evaluated,["production_integrity"]=chunks,
            ["elapsed_ms_uncontrolled"]=clock.Elapsed.TotalMilliseconds,
            ["image"]=render.Save(Path.Combine(folder,name+".png")),
            ["canonical_normal_image"]=canonicalRender.Save(Path.Combine(folder,name+"-canonical-normal.png"))};
        GD.Print($"CAVE_SURFACE_ARTIFACT_VARIANT {name} triangles={triangles} excess_edges={examples.Count}");return result;

        void Edge(Vector3 a,Vector3 b,int face)
        {
            if(a.X>b.X||a.X==b.X&&(a.Y>b.Y||a.Y==b.Y&&a.Z>b.Z))(a,b)=(b,a);
            if(!edges.TryGetValue((a,b),out var list))edges[(a,b)]=list=new();list.Add(face);
        }
    }
    private static double Angle(Vector3 a,Vector3 b)=>Math.Acos(Math.Clamp(a.Dot(b),-1,1))*180/Math.PI;
    private static A Vec(Vector3 p)=>new(){p.X,p.Y,p.Z};
    private static Vector3 Vector(string text)
    {var v=text.Split(',');return new(float.Parse(v[0],CultureInfo.InvariantCulture),float.Parse(v[1],CultureInfo.InvariantCulture),float.Parse(v[2],CultureInfo.InvariantCulture));}
}

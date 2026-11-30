using Godot;
using System;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Frozen actual entrance supports from seed112501078, region(8,1).
/// The same air-arch controller owned both lattice endpoints, while another
/// finite support owned the zero between them. Skipping refinement displaced
/// that crossing 0.327m into air and produced a 52.4% walking-floor facet.</summary>
internal static class CaveSupportCrossingChecks
{
    private readonly record struct Primitive(Vector3 A,Vector3 B,Vector2 Size,int Kind,double FirstGrade,double LastGrade);
    private static readonly Primitive[] Primitives=
    {
        new(new(12850.6943f,1799.98584f,2295.56665f),new(12846.9619f,1798.99609f,2298.81641f),new(4f,8f),1,-0.20000121344251601,-0.20000051579949099),
        new(new(12850.6943f,1799.98584f,2295.56665f),new(12846.9619f,1798.99609f,2298.81641f),new(4f,8f),6,-0.20000121344251601,-0.20000051579949099),
        new(new(12846.9619f,1798.99609f,2298.81641f),new(12843.0576f,1797.96069f,2302.21606f),new(4f,8f),1,-0.199992022086872,-0.20000895571979499),
        new(new(12846.9619f,1798.99609f,2298.81641f),new(12843.0576f,1797.96069f,2302.21606f),new(4f,8f),6,-0.199992022086872,-0.20000895571979499),
        new(new(12843.0576f,1797.96069f,2302.21606f),new(12838.9834f,1796.88086f,2305.75854f),new(4f,8f),1,-0.20000051579949099,-0.199994623946778),
        new(new(12843.0576f,1797.96069f,2302.21606f),new(12838.9834f,1796.88086f,2305.75854f),new(4f,8f),6,-0.20000051579949099,-0.199994623946778),
        new(new(12838.9834f,1796.88086f,2305.75854f),new(12834.7559f,1795.75977f,2309.4397f),new(4f,8f),1,-0.20000895571979499,-0.19998870268757801),
        new(new(12838.9834f,1796.88086f,2305.75854f),new(12834.7559f,1795.75977f,2309.4397f),new(4f,8f),6,-0.20000895571979499,-0.19998870268757801),
        new(new(12834.7559f,1795.75977f,2309.4397f),new(12830.375f,1794.59827f,2313.25269f),new(4f,8f),1,-0.199994623946778,-0.20000265426673799),
        new(new(12834.7559f,1795.75977f,2309.4397f),new(12830.375f,1794.59827f,2313.25269f),new(4f,8f),6,-0.199994623946778,-0.20000265426673799),
        new(new(12830.375f,1794.59827f,2313.25269f),new(12825.8486f,1793.39819f,2317.19165f),new(4f,8f),1,-0.19998870268757801,-0.19999924412863401),
        new(new(12830.375f,1794.59827f,2313.25269f),new(12825.8486f,1793.39819f,2317.19165f),new(4f,8f),6,-0.19998870268757801,-0.19999924412863401),
        new(new(12825.8486f,1793.39819f,2317.19165f),new(12821.1855f,1792.16174f,2321.25073f),new(4f,8f),1,-0.20000265426673799,-0.199997464626476),
        new(new(12825.8486f,1793.39819f,2317.19165f),new(12821.1855f,1792.16174f,2321.25073f),new(4f,8f),6,-0.20000265426673799,-0.199997464626476),
        new(new(12821.1855f,1792.16174f,2321.25073f),new(12816.3906f,1790.89038f,2325.42432f),new(4f,8f),1,-0.19999924412863401,-0.200011899622735),
        new(new(12821.1855f,1792.16174f,2321.25073f),new(12816.3906f,1790.89038f,2325.42432f),new(4f,8f),6,-0.19999924412863401,-0.200011899622735),
        new(new(12816.3906f,1790.89038f,2325.42432f),new(12811.4688f,1789.58557f,2329.70605f),new(4f,8f),1,-0.199997464626476,-0.19999968584403199),
        new(new(12816.3906f,1790.89038f,2325.42432f),new(12811.4688f,1789.58557f,2329.70605f),new(4f,8f),6,-0.199997464626476,-0.19999968584403199),
        new(new(12811.4688f,1789.58557f,2329.70605f),new(12806.4307f,1788.24988f,2334.09009f),new(4f,8f),1,-0.200011899622735,-0.111441407769497),
        new(new(12811.4688f,1789.58557f,2329.70605f),new(12806.4307f,1788.24988f,2334.09009f),new(4f,8f),6,-0.200011899622735,-0.111441407769497),
        new(new(12806.4307f,1788.24988f,2334.09009f),new(12801.2842f,1787.48938f,2338.57153f),new(4f,8f),1,-0.19999968584403199,0),
        new(new(12806.4307f,1788.24988f,2334.09009f),new(12801.2842f,1787.48938f,2338.57153f),new(4f,8f),6,-0.19999968584403199,0),
        new(new(12801.2842f,1787.48938f,2338.57153f),new(12796.0293f,1787.48938f,2343.14331f),new(4f,8f),1,-0.111441407769497,0),
        new(new(12801.2842f,1787.48938f,2338.57153f),new(12796.0293f,1787.48938f,2343.14331f),new(4f,8f),6,-0.111441407769497,0),
        new(new(12796.0293f,1787.48938f,2343.14331f),new(12790.6777f,1787.48938f,2347.7998f),new(4f,8f),1,0,0),
        new(new(12796.0293f,1787.48938f,2343.14331f),new(12790.6777f,1787.48938f,2347.7998f),new(4f,8f),6,0,0),
    };
    internal static D Run(Action<bool,string> require)
    {
        using var field=new CaveField{maximum_depth=-1000,minimum_roof=10,
            height=Callable.From<double,double,double>((x,z)=>1750+180*Math.Sin(x*.0011)+140*Math.Cos(z*.0016))};
        field.GeologicalSeed=11837776u;
        // A distant geological formation enables the live geological mesher
        // without changing this entrance's local scalar field or topology.
        require(field.append_feature(new Vector3(0,-40,0),new Vector3(0,-40,32),new Vector2(10,10),4,8),
            "Frozen support crossing geological context rejected");
        foreach(var p in Primitives)
        {
            require(field.append_feature(p.A,p.B,p.Size,p.Kind,0),"Frozen support crossing primitive rejected");
            int index=field.Begins.Count-1;
            field.EndpointGrades[index*2]=p.FirstGrade;field.EndpointGrades[index*2+1]=p.LastGrade;
        }
        // With the production four-metre support, this nearby lattice edge
        // still has one even air owner at both ends and a different interior
        // controller. The original two-metre failure is retained in the
        // captured entrance evidence; its endpoint owner changes at 4m.
        var a=new Vector3(12844,1800,2308);var b=new Vector3(12842,1798,2306);
        double va=field.SampleWithController(a,out int first),vb=field.SampleWithController(b,out int last);
        require(va>0&&vb<0&&first==last&&first>=0&&(first&1)==0&&field.Kinds[first/2]==6,
            "Frozen support crossing no longer exercises the same even support owner at both endpoints");
        using var old=new CaveMesher{RefineGeologicalCrossings=false};old.PrepareCrossings(field);
        var linear=old.crossing(a,b,va,vb);
        require(Math.Abs(field.sample(linear))>.25,"Frozen support crossing does not reproduce the old field displacement");
        using var mesher=new CaveMesher();mesher.PrepareCrossings(field);
        var cut=mesher.crossing(a,b,va,vb);
        require(Math.Abs(field.sample(cut))<.002,"Same-owner support crossing still misses canonical zero");
        require(mesher.GeologicalRefinementEvaluations>0,"Finite support air owner bypassed canonical refinement");
        require(mesher.crossing(b,a,vb,va)==cut,"Reversed support edge changed canonical crossing");
        var points=new Vector3[]
        {
            new(12840.3418f,1797.24084f,2304.57764f),
            new(12838.9834f,1796.88086f,2305.75854f),
            new(12837.5742f,1796.5072f,2306.9856f),
            new(12836.165f,1796.13342f,2308.21265f),
            new(12834.7559f,1795.75977f,2309.4397f),
            new(12833.2959f,1795.37256f,2310.71069f),
            new(12831.835f,1794.98547f,2311.98169f),
            new(12830.375f,1794.59827f,2313.25269f),
            new(12829.2432f,1794.29822f,2314.2373f),
            new(12828.1113f,1793.99829f,2315.22217f),
            new(12826.9805f,1793.69824f,2316.20703f),
            new(12825.8486f,1793.39819f,2317.19165f),
            new(12824.6826f,1793.08911f,2318.20654f),
            new(12823.5176f,1792.78003f,2319.22119f),
        };
        var edge=new D{["from"]="frozen-air-owner-entrance",["to"]="frozen-air-owner-landmark",
            ["points"]=points,["half_width"]=4,["headroom"]=8,["entrance"]=true};
        var result=CaveTraversalMeshChecks.Run(field,new[]{edge},.2,require);
        result["source_seed"]=112501078;result["source_region"]=new A{8,1};
        result["source_features"]=Primitives.Length;result["linear_crossing_scalar_residual"]=Math.Abs(field.sample(linear));
        result["refined_crossing_scalar_residual"]=Math.Abs(field.sample(cut));
        return result;
    }
}

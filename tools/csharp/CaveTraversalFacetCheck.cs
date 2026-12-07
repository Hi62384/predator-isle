using Godot;
using System;
using System.Linq;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Exact full-cohort case2/3 facet regressions. Records both production
/// and unrelaxed triangles and the independently bracketed scalar floor.</summary>
public partial class CaveTraversalFacetCheck : Node
{
    public override void _Ready()
    {
        int checks=0,failed=0;var errors=new A();var evidence=new D();
        void Check(bool value,string message){checks++;if(value)return;failed++;if(errors.Count<128)errors.Add(message);}
        try
        {
            bool second=OS.GetCmdlineUserArgs().Contains("case2"),third=OS.GetCmdlineUserArgs().Contains("case3");
            long seed=third?1684811667:second?112501078:1747082241;var cell=third?new Vector2I(-8,-7):second?new Vector2I(8,1):new Vector2I(-5,6);
            var witness=third?new Vector3(-12043.118f,-153.9315f,-10249.997f):second?new Vector3(13167.722f,991.95624f,2374.8137f):new Vector3(-6652.511f,-339.58282f,10069.142f);
            string from=third?"-8:-7:channel:31":second?"8:1:channel:41":"-5:6:channel:60",to=third?"-8:-7:channel:32":second?"8:1:channel:42":"-5:6:channel:61";
            var height=Callable.From<double,double,double>((x,z)=>second?
                1750+180*Math.Sin(x*.0011)+140*Math.Cos(z*.0016):750+220*Math.Sin(x*.003)+180*Math.Cos(z*.0032));
            using var network=new CaveNetwork{activity=.82,EntrancesPerRegion=3,geological_morphology=true,chamber_variety=true};
            network.configure(height,Callable.From<double,double,double>((x,z)=>-2000),seed,-1000);
            var region=network.region(cell);
            if(!region["valid"].AsBool())throw new InvalidOperationException("Fixed traversal regression plan disappeared");
            var edges=region["edges"].AsGodotArray().Select(v=>v.AsGodotDictionary()).ToArray();
            var selected=edges.Where(e=>e["from"].AsString()==from&&e["to"].AsString()==to).ToArray();
            if(selected.Length!=1)throw new InvalidOperationException("Fixed traversal regression edge disappeared");
            using var field=new CaveField{maximum_depth=-1000,minimum_roof=10};
            if(!field.compile(new A{region},height))throw new InvalidOperationException("Regression field did not compile");
            var neighbors=new A();
            foreach(var edge in edges)
            {
                var p=edge["points"].AsVector3Array();
                if(p.Any(v=>new Vector2(v.X-witness.X,v.Z-witness.Z).Length()<24&&Math.Abs(v.Y-witness.Y)<20))neighbors.Add(edge);
            }
            var supports=new A();
            if(field.TryGetBin(field.bin_cell(witness),out var features))foreach(int f in features)
                if(field.Kinds[f]==6)supports.Add(new D{["feature"]=f,["a"]=field.Begins[f],["b"]=field.Ends[f],["size"]=field.Dimensions[f]});
            using var surface=new CaveTraversalSurface(field,edges,Check);
            using var decorations=new CaveDecoratedTraversalProducts(surface.Field,new A{region},seed,GD.Load<Resource>("res://config/caves/cave_settings.tres"),Check);
            evidence=new D{["seed"]=seed,["region"]=cell,["witness"]=witness,
                ["neighboring_routes"]=neighbors,["nearby_support_features"]=supports,
                ["collision"]=CaveTraversalMeshChecks.Run(surface.Field,selected,network.maximum_grade,Check,diagnoseFacets:true,decorationFaces:third?decorations.Build:null)};
        }
        catch(Exception e){failed++;errors.Add(e.ToString());}
        evidence["failures"]=errors;evidence["failure_count"]=failed;
        MigrationEvidence.Write("cave-hybrid-facet-regression",checks,failed==0,evidence);
        GD.Print($"HYBRID_FACET_REGRESSION checks={checks} failures={failed}");
        GD.Print("FACET_EVIDENCE "+Json.Stringify(evidence));
        GetTree().Quit(failed==0?0:1);
    }
}

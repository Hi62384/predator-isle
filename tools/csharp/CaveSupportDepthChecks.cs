using Godot;
using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

internal static class CaveSupportDepthChecks
{
    internal static D Run(Action<bool,string> require)
    {
        string shader=Godot.FileAccess.GetFileAsString("res://shaders/cave_lattice_gpu.gdshader");
        var match=Regex.Match(shader,@"const\s+float\s+SUPPORT_THICKNESS\s*=\s*([0-9.]+)");
        require(match.Success&&double.Parse(match.Groups[1].Value,CultureInfo.InvariantCulture)==CaveField.SupportThickness,
            "GPU support thickness differs from the canonical CPU geometry");
        int probes=0,certified=0;
        foreach(float floor in new[]{-12f,4f,20f})
        foreach(float width in new[]{2f,4f,16f})
        foreach(float grade in new[]{0f,.2f,.5f})
        {
            using var field=new CaveField{maximum_depth=-1000,minimum_roof=10,
                height=Callable.From<double,double,double>((x,z)=>1000)};
            field.GeologicalSeed=105784;
            require(field.append_feature(new Vector3(0,8,0),new Vector3(0,8,0),new Vector2(120,100),4,8),
                "Support depth fixture void rejected");
            require(field.append_feature(new Vector3(-24,floor-24*grade,0),new Vector3(24,floor+24*grade,0),new Vector2(width,8),6),
                "Support depth fixture strip rejected");
            var all=Enumerable.Range(0,field.Begins.Count).ToArray();
            var underneath=new Vector3(0,floor-3.5f,0);
            require(field.sample(underneath)>0,"Protected support is too thin for the production lattice");
            require(field.sample(new Vector3(0,floor-(float)CaveField.SupportThickness-.25f,0))<0,
                "Finite support flattened the natural void below its bounded depth");
            for(int z=-20;z<=20;z+=4)for(int x=-40;x<=40;x+=4)for(int y=-13;y<=2;y++)
            {
                var point=new Vector3(x,floor+y,z);double actual=field.sample(point);probes++;
                require(actual==field.evaluate(point,all),"Support index omitted its underside, scalar band or endpoint extrapolation at "+point);
                bool? sign=CaveFieldEvaluation.CertifySign(field,point,1000);
                if(sign.HasValue){certified++;require(sign.Value==(actual<0),"Support sign proof disagrees with canonical geometry");}
            }
        }
        var maximumGrade=CaveTraversalMeshChecks.CheckMaximumGradeSupport(require);
        // The actual failed ordinary depth cohort used this material seed and
        // chunk. A broad formation freezes the basal contact independently of
        // later growth changes; the geological basal field remains unchanged.
        using var bed=new CaveField{maximum_depth=-1000,minimum_roof=10,
            height=Callable.From<double,double,double>((x,z)=>1000)};
        bed.GeologicalSeed=CaveGeologicalSurface.FoldSeed(1248515735);
        require(bed.append_feature(new Vector3(7260,-990,740),new Vector3(7260,-990,740),new Vector2(120,80),4,8),
            "Absolute-bed relaxation fixture rejected");
        var depth=CaveTraversalMeshChecks.InspectAbsoluteBed(bed,new Vector3I(113,-16,11),new Vector3(7260,-999,740),require);
        require(depth["bed_vertices"].AsInt32()>0,"Absolute-bed fixture contains no contact with the specified floor");
        return new D{["support_thickness_m"]=CaveField.SupportThickness,["indexed_full_samples"]=probes,
            ["certified_sign_samples"]=certified,["maximum_grade_collision"]=maximumGrade,["absolute_bed_regression"]=depth};
    }
}

using Godot;
using System;
using PredatorIsle.Caves;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Frozen actual geological/entrance field around chunk (-158,8,122),
/// seed 1895931209, region (-7,5). Relaxation previously tilted one protected
/// floor facet to 28.6% despite a 20% admitted route and a 20.1% raw mesh.
/// Keeping source primitives freezes this failure independently of later
/// geological growth changes; complete generated-route checks run separately.</summary>
internal static class CaveProtectedFloorChecks
{
    private readonly record struct Primitive(Vector3 A,Vector3 B,Vector2 Size,int Kind,int Style,
        double FirstGrade,double LastGrade,CaveErosionPlan.CrossSection Section);
    private static readonly Primitive[] Primitives=
    {
        new(new(-10167.5791f,536.079346f,7750.74512f),new(-10108.7236f,550.353333f,7811.83154f),new(9.2859726f,15.3457499f),4,12,double.PositiveInfinity,double.PositiveInfinity,new(new(0.0493245162f,0.997085154f,-0.0582093485f),new(0.0486891009f,-0.702032328f,-0.710478783f),new(0.948266089f,0.732096374f,0.964195549f,0.966393828f))),
        new(new(-10167.5166f,535.106812f,7814.23096f),new(-10094.8076f,464.251648f,7871.54541f),new(9.17311859f,16.1188145f),4,12,double.PositiveInfinity,double.PositiveInfinity,new(new(0.07109759f,0.190830067f,-0.979044914f),new(-0.567149401f,-0.811530411f,-0.140569299f),new(1.05122554f,0.824231148f,0.882646441f,1.04708946f))),
        new(new(-10110.1016f,550.019104f,7810.40137f),new(-10058.9951f,582.453613f,7801.26855f),new(8.84430504f,14.3191862f),4,12,double.PositiveInfinity,double.PositiveInfinity,new(new(-0.184147701f,0.981238127f,0.0571078025f),new(0.757334709f,-0.185293451f,-0.626187146f),new(1.02068138f,0.698314488f,1.05137575f,0.99979037f))),
        new(new(-10167.5166f,535.106812f,7814.23096f),new(-10107.1816f,542.870667f,7862.05322f),new(8.38545799f,10.0420513f),4,12,double.PositiveInfinity,double.PositiveInfinity,new(new(0.013551902f,0.996020436f,-0.0880889148f),new(0.332187831f,-0.800210953f,-0.499313176f),new(0.907306552f,0.786207795f,1.06515086f,0.959148765f))),
        new(new(-10177.4531f,538.621399f,7876.30664f),new(-10110.4678f,471.6828f,7921.93896f),new(8.5699749f,14.8056068f),4,12,double.PositiveInfinity,double.PositiveInfinity,new(new(-0.021922309f,0.759932756f,-0.649631977f),new(-0.647348881f,-0.743045509f,0.169772625f),new(1.07985687f,0.836113989f,1.0510484f,1.11934376f))),
        new(new(-10110.1016f,550.019104f,7810.40137f),new(-10112.3389f,598.865417f,7810.96191f),new(8.26219654f,9.68848896f),4,12,double.PositiveInfinity,double.PositiveInfinity,new(new(-0.0306451619f,0.995174348f,0.0932133868f),new(0.00538022444f,-0.682256341f,-0.731093168f),new(0.94402808f,0.724755645f,0.970466375f,0.934860289f))),
        new(new(-10020.0166f,584.937256f,7883.29541f),new(-10026.167f,583.641724f,7881.26221f),new(4f,8f),1,0,-0.19999841652384301,-0.19999949139864301,default),
        new(new(-10020.0166f,584.937256f,7883.29541f),new(-10026.167f,583.641724f,7881.26221f),new(4f,8f),6,0,-0.19999841652384301,-0.19999949139864301,default),
        new(new(-10026.167f,583.641724f,7881.26221f),new(-10032.3975f,582.329163f,7879.2002f),new(4f,8f),1,0,-0.199997320539055,-0.20000678809316799,default),
        new(new(-10026.167f,583.641724f,7881.26221f),new(-10032.3975f,582.329163f,7879.2002f),new(4f,8f),6,0,-0.199997320539055,-0.20000678809316799,default),
        new(new(-10032.3975f,582.329163f,7879.2002f),new(-10038.707f,581.000061f,7877.11475f),new(4f,8f),1,0,-0.19999949139864301,-0.19999919093259699,default),
        new(new(-10032.3975f,582.329163f,7879.2002f),new(-10038.707f,581.000061f,7877.11475f),new(4f,8f),6,0,-0.19999949139864301,-0.19999919093259699,default),
        new(new(-10038.707f,581.000061f,7877.11475f),new(-10045.0859f,579.656311f,7875.00488f),new(4f,8f),1,0,-0.20000678809316799,-0.19999263906616199,default),
        new(new(-10038.707f,581.000061f,7877.11475f),new(-10045.0859f,579.656311f,7875.00488f),new(4f,8f),6,0,-0.20000678809316799,-0.19999263906616199,default),
        new(new(-10045.0859f,579.656311f,7875.00488f),new(-10051.5322f,578.298584f,7872.87549f),new(4f,8f),1,0,-0.19999919093259699,-0.19999974928717501,default),
        new(new(-10045.0859f,579.656311f,7875.00488f),new(-10051.5322f,578.298584f,7872.87549f),new(4f,8f),6,0,-0.19999919093259699,-0.19999974928717501,default),
        new(new(-10051.5322f,578.298584f,7872.87549f),new(-10058.0322f,576.929199f,7870.72363f),new(4f,8f),1,0,-0.19999263906616199,-0.20000201668405501,default),
        new(new(-10051.5322f,578.298584f,7872.87549f),new(-10058.0322f,576.929199f,7870.72363f),new(4f,8f),6,0,-0.19999263906616199,-0.20000201668405501,default),
        new(new(-10058.0322f,576.929199f,7870.72363f),new(-10064.5879f,575.54834f,7868.55762f),new(4f,8f),1,0,-0.19999974928717501,-0.19999906716853,default),
        new(new(-10058.0322f,576.929199f,7870.72363f),new(-10064.5879f,575.54834f,7868.55762f),new(4f,8f),6,0,-0.19999974928717501,-0.19999906716853,default),
        new(new(-10064.5879f,575.54834f,7868.55762f),new(-10071.1885f,574.157959f,7866.37549f),new(4f,8f),1,0,-0.20000201668405501,-0.200002631929381,default),
        new(new(-10064.5879f,575.54834f,7868.55762f),new(-10071.1885f,574.157959f,7866.37549f),new(4f,8f),6,0,-0.20000201668405501,-0.200002631929381,default),
        new(new(-10071.1885f,574.157959f,7866.37549f),new(-10077.8281f,572.759277f,7864.17969f),new(4f,8f),1,0,-0.19999906716853,-0.19999986429573199,default),
        new(new(-10071.1885f,574.157959f,7866.37549f),new(-10077.8281f,572.759277f,7864.17969f),new(4f,8f),6,0,-0.19999906716853,-0.19999986429573199,default),
        new(new(-10077.8281f,572.759277f,7864.17969f),new(-10084.5f,571.35376f,7861.97217f),new(4f,8f),1,0,-0.200002631929381,-0.199997986854974,default),
        new(new(-10077.8281f,572.759277f,7864.17969f),new(-10084.5f,571.35376f,7861.97217f),new(4f,8f),6,0,-0.200002631929381,-0.199997986854974,default),
        new(new(-10084.5f,571.35376f,7861.97217f),new(-10091.2021f,569.942078f,7859.75781f),new(4f,8f),1,0,-0.19999986429573199,-0.19999967671072599,default),
        new(new(-10084.5f,571.35376f,7861.97217f),new(-10091.2021f,569.942078f,7859.75781f),new(4f,8f),6,0,-0.19999986429573199,-0.19999967671072599,default),
        new(new(-10091.2021f,569.942078f,7859.75781f),new(-10097.9238f,568.526123f,7857.53467f),new(4f,8f),1,0,-0.199997986854974,-0.200002526370334,default),
        new(new(-10091.2021f,569.942078f,7859.75781f),new(-10097.9238f,568.526123f,7857.53467f),new(4f,8f),6,0,-0.199997986854974,-0.200002526370334,default),
        new(new(-10097.9238f,568.526123f,7857.53467f),new(-10104.6621f,567.10675f,7855.30762f),new(4f,8f),1,0,-0.19999967671072599,-0.20000467190224,default),
        new(new(-10097.9238f,568.526123f,7857.53467f),new(-10104.6621f,567.10675f,7855.30762f),new(4f,8f),6,0,-0.19999967671072599,-0.20000467190224,default),
        new(new(-10104.6621f,567.10675f,7855.30762f),new(-10111.4062f,565.685974f,7853.07617f),new(4f,8f),1,0,-0.200002526370334,-0.19999480700962499,default),
        new(new(-10104.6621f,567.10675f,7855.30762f),new(-10111.4062f,565.685974f,7853.07617f),new(4f,8f),6,0,-0.200002526370334,-0.19999480700962499,default),
        new(new(-10111.4062f,565.685974f,7853.07617f),new(-10118.1543f,564.264587f,7850.8457f),new(4f,8f),1,0,-0.20000467190224,-0.20000438959376299,default),
        new(new(-10111.4062f,565.685974f,7853.07617f),new(-10118.1543f,564.264587f,7850.8457f),new(4f,8f),6,0,-0.20000467190224,-0.20000438959376299,default),
        new(new(-10118.1543f,564.264587f,7850.8457f),new(-10124.8994f,562.843689f,7848.61523f),new(4f,8f),1,0,-0.19999480700962499,-0.19999857534024201,default),
        new(new(-10118.1543f,564.264587f,7850.8457f),new(-10124.8994f,562.843689f,7848.61523f),new(4f,8f),6,0,-0.19999480700962499,-0.19999857534024201,default),
    };
    internal static D Run(Action<bool,string> require)
    {
        using var field=new CaveField{maximum_depth=-1000,minimum_roof=10,
            height=Callable.From<double,double,double>((x,z)=>650+110*Math.Sin(x*.0017)+100*Math.Cos(z*.0012))};
        field.GeologicalSeed=105784u;
        foreach(var p in Primitives)
        {
            require(field.append_feature(p.A,p.B,p.Size,p.Kind,p.Style),"Frozen protected-floor source rejected");
            int index=field.Begins.Count-1;
            field.EndpointGrades[index*2]=p.FirstGrade;field.EndpointGrades[index*2+1]=p.LastGrade;
            if(p.Section.Enabled)require(field.SetGeologicalSection(index,p.Section),"Frozen protected-floor material section rejected");
        }
        var points=new Vector3[]
        {
            new(-10102.9775f,567.461609f,7855.86426f),
            new(-10104.6621f,567.10675f,7855.30762f),
            new(-10106.3477f,566.751587f,7854.75f),
            new(-10108.0342f,566.396362f,7854.19189f),
            new(-10109.7207f,566.041138f,7853.63379f),
            new(-10111.4062f,565.685974f,7853.07617f),
        };
        var edge=new D{["from"]="frozen-generated-entrance",["to"]="frozen-generated-landmark",
            ["points"]=points,["half_width"]=4,["headroom"]=8,["entrance"]=true};
        var result=CaveTraversalMeshChecks.Run(field,new[]{edge},.2,require);
        result["source_seed"]=1895931209;result["source_region"]=new Godot.Collections.Array{-7,5};
        result["source_features"]=Primitives.Length;
        return result;
    }
}

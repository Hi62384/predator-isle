using Godot;
using System;
using System.Linq;
using PredatorIsle.Caves;

namespace PredatorIsle.Checks;

/// <summary>Canonical-field regressions for deriving traversal from several
/// real levels and from a bed that rises between equal-height endpoints.</summary>
internal static class CaveGeologicalNavigationChecks
{
    internal static void Run(Action<bool,string> require)
    {
        using var levels=new CaveField{height=Callable.From<double,double,double>((x,z)=>200),
            maximum_depth=-1000,minimum_roof=6};
        foreach(float y in new[]{0f,40f})
            require(levels.append_feature(new Vector3(0,y,0),new Vector3(0,y,0),new Vector2(80,20),2,0),
                "Navigation level fixture rejected an actual cavity");
        var envelope=new CaveErosionPlan.Volume(new Vector3(0,30,0),new Vector3(0,30,0),80,70,
            Vector3I.Zero,1);
        var floors=CaveGeologicalNavigation.Floors(levels,Vector2.Zero,-60,120,8);
        require(floors.Length==2&&Math.Abs(floors[0].Y)<.001&&Math.Abs(floors[1].Y-40)<.001,
            "A broad geological volume hides one of its actual floor levels");
        var anchors=CaveGeologicalNavigation.Anchors(levels,envelope,4,8,2);
        require(anchors.Length==2&&Math.Abs(anchors[0].Y-anchors[1].Y)>30,
            "Distinct natural levels were replaced by duplicate horizontal offsets");
        require(anchors.SequenceEqual(CaveGeologicalNavigation.Anchors(levels,envelope,4,8,2)),
            "Multi-level anchor selection is not deterministic");
        require(CaveGeologicalNavigation.Anchor(levels,envelope,4,8,out var single)&&single==anchors[0]&&
            CaveGeologicalNavigation.Anchors(levels,envelope,4,8,1).Length==1,
            "Single-anchor compatibility or the explicit landmark bound changed");
        foreach(var point in anchors)
        foreach(var side in new[]{Vector3.Zero,Vector3.Right*4,Vector3.Left*4,Vector3.Forward*4,Vector3.Back*4})
        {
            require(levels.sample(point+side-Vector3.Up*1.85f)>=0,
                "A multi-level landing has no natural supporting rock");
            require(levels.sample(point+side+Vector3.Up*.12f)<0&&
                levels.sample(point+side+Vector3.Up*7.92f)<0,
                "A multi-level landing lacks its actual body clearance");
        }
        require(CaveGeologicalNavigation.Floor(levels,Vector2.Zero,5,18,8,8,out var extended)&&
            Math.Abs(extended.Y)<.001,
            "A source contained in a merged void no longer finds its enclosing floor");
        require(!CaveGeologicalNavigation.Floor(levels,Vector2.Zero,5,18,8,8,out _,extendLower:false),
            "A strict reachable-elevation search escaped its lower bound");

        using var crest=new CaveField{height=Callable.From<double,double,double>((x,z)=>200),
            maximum_depth=-1000,minimum_roof=6,continuous_route_floors=true};
        const float rise=23.3f,run=120;
        require(crest.append_feature(new Vector3(-run,0,0),new Vector3(0,rise,0),new Vector2(30,16),0,0)&&
            crest.append_feature(new Vector3(0,rise,0),new Vector3(run,0,0),new Vector2(30,16),0,0),
            "Supported natural bed-crest fixture could not compile");
        crest.EndpointGrades[1]=-rise/run;crest.EndpointGrades[2]=rise/run;
        var probes=Enumerable.Range(0,81).Select(i=>new Vector3(i*3-run,i%9,0)).ToArray();
        var before=probes.Select(crest.sample).ToArray();
        var first=new Vector3(-run,.08f,0);var last=new Vector3(run,.08f,0);
        var path=CaveGeologicalNavigation.Path(crest,first,last,4,8,.2);
        require(path.Length>2&&path[0]==first&&path[^1]==last&&path.Max(p=>p.Y)>23,
            "A reachable natural bed crest is still limited to the interpolated-height search band");
        require(CaveSupportClearance.Compatible(path,4,8,.2),
            "The crest route bypassed finite-support compatibility");
        for(int i=0;i<path.Length;i++)
        {
            if(i>0)
            {
                var delta=path[i]-path[i-1];
                require(Math.Abs(delta.Y)<=new Vector2(delta.X,delta.Z).Length()*.20001,
                    "The derived natural-bed route exceeds the required grade");
            }
            foreach(float lateral in new[]{-4f,0f,4f})
            {
                var point=path[i]+Vector3.Back*lateral;
                require(crest.sample(point-Vector3.Up*1.85f)>=0&&
                    crest.sample(point+Vector3.Up*.12f)<0&&crest.sample(point+Vector3.Up*7.92f)<0,
                    "The derived crest route has a natural support or body-clearance defect");
            }
        }
        require(before.SequenceEqual(probes.Select(crest.sample)),
            "Navigation changed the geological field to make its route fit");

        using var gap=new CaveField{height=levels.height,maximum_depth=-1000,minimum_roof=6};
        foreach(float x in new[]{-40f,40f})
            require(gap.append_feature(new Vector3(x,0,0),new Vector3(x,0,0),new Vector2(12,16),2,0),
                "Separated natural cavity fixture failed");
        require(CaveGeologicalNavigation.Path(gap,new Vector3(-40,.08f,0),new Vector3(40,.08f,0),4,8,.2).Length==0,
            "Multi-level route derivation bridges an unsupported gap or drills solid rock");
        using var daylight=new CaveField{height=Callable.From<double,double,double>((x,z)=>200),maximum_depth=-1000};
        require(!CaveGeologicalNavigation.Floor(daylight,Vector2.Zero,190,210,8,200,out _)&&
            CaveGeologicalNavigation.Floor(daylight,Vector2.Zero,190,210,8,200,out var surface,surfaceAir:true)&&
            Math.Abs(surface.Y-200)<.001,
            "Composite surface-air floor behavior changed near a natural opening");
        var mouth=new Vector3(-30,198,0);var rim=new Vector3(30,198,0);
        require(CaveGeologicalNavigation.Path(daylight,mouth,rim,4,8,.2).Length==0&&
            CaveGeologicalNavigation.Path(daylight,mouth,rim,4,8,.2,surfaceAir:true).Length==0,
            "Default or uncut surface navigation excavated a bench implicitly");
        var bench=CaveGeologicalNavigation.Path(daylight,mouth,rim,4,8,.2,surfaceAir:true,benchCut:3);
        require(bench.Length>2&&bench[0]==mouth&&bench[^1]==rim,
            "A bounded supported weathered-rim bench could not follow actual daylight air");
        require(bench.Length>0&&bench[bench.Length/2].Y>199.9f,
            "The permitted bench depth was excavated along an already reachable natural surface");
        require(CaveSupportClearance.Compatible(bench,4,8,.2),
            "The natural-floor bench fit bypassed its finite support envelope");
        var shortStrips=Enumerable.Range(0,17).Select(i=>new Vector3(-30+i*3.75f,
            Math.Min(200.08f,198+Math.Min(i,16-i)*3.75f*.196f),0)).ToArray();
        require(!CaveSupportClearance.Compatible(shortStrips,4,8,.2),
            "Overlapping short ramp strips no longer expose their real grade-transition riser");
        foreach(var point in bench)
            require(CaveGeologicalEntrance.SupportedBody(daylight,point,Vector2.Down,4,8,3)&&
                daylight.ground_height(point)-point.Y<=3.001,
                "A surface bench lost natural footing or exceeded its local material cut");
        require(CaveGeologicalNavigation.Path(daylight,mouth-Vector3.Up*3,rim-Vector3.Up*3,4,8,.2,
                surfaceAir:true,benchCut:3).Length==0&&
            CaveGeologicalNavigation.Path(daylight,mouth+Vector3.Up*5,rim+Vector3.Up*5,4,8,.2,
                surfaceAir:true,benchCut:3).Length==0&&
            CaveGeologicalNavigation.Path(daylight,mouth,rim,4,8,.2,surfaceAir:true,benchCut:3.51f).Length==0,
            "Surface navigation admits a wall tunnel, unsupported floating route or excessive bench cut");
        require(daylight.sample(mouth+Vector3.Up)==CaveField.Far,
            "Deriving the bench changed the original geological field");
        require(CaveGeologicalNavigation.Anchors(levels,envelope,float.NaN,8,2).Length==0&&
            CaveGeologicalNavigation.Floors(levels,Vector2.Zero,-60,120,float.NaN).Length==0&&
            CaveGeologicalNavigation.Floors(levels,Vector2.Zero,1e9f,1e9f+512,8).Length==0&&
            !CaveGeologicalNavigation.Floor(levels,Vector2.Zero,1e9f,1e9f+512,8,1e9f,out _)&&
            CaveGeologicalNavigation.Path(crest,Vector3.Inf,last,4,8,.2).Length==0,
            "Non-finite navigation input was accepted");
    }
}

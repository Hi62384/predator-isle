using Godot;
using System;
using System.Linq;
using PredatorIsle.Caves;

namespace PredatorIsle.Checks;

internal static class CaveSupportClearanceChecks
{
    // Exact pre-fix generated path: seed 1747082241, region (-5,6),
    // rock:-122:0:179 -> rock:-122:-1:179. Its own overlapping supports
    // raised the descending arm by 0.46m, despite nominal grades <=19.6%.
    internal static readonly Vector3[] Hairpin=
    {
        new(-6836.54883f,-113.718811f,10078.2109f),
        new(-6837.53076f,-113.150757f,10081.5059f),
        new(-6838.5127f,-112.609261f,10084.7998f),
        new(-6839.49414f,-111.935417f,10088.0947f),
        new(-6840.47607f,-111.494011f,10091.3896f),
        new(-6841.45801f,-110.951889f,10094.6836f),
        new(-6842.43994f,-110.480087f,10097.9785f),
        new(-6840.0127f,-111.1539f,10095.5439f),
        new(-6837.58545f,-111.827713f,10093.1094f),
        new(-6835.1582f,-112.481056f,10090.6748f),
        new(-6832.73145f,-113.1548f,10088.2402f),
        new(-6830.3042f,-113.828613f,10085.8057f),
        new(-6827.87695f,-114.33255f,10083.3711f),
    };
    internal static void Run(Action<bool,string> require)
    {
        require(!CaveSupportClearance.Compatible(Hairpin,4,8,.2),"Generated hairpin still admits its own support step");
        require(!CaveSupportClearance.Compatible(Hairpin.Reverse().ToArray(),4,8,.2),"Reversed generated hairpin evades support admission");
        require(!CaveSupportClearance.Compatible(Hairpin.Select(p=>new Vector3(p.X,p.Y*.5f,p.Z)).ToArray(),4,8,.2),
            "A smaller discontinuous support step evades capsule-boundary checks");
        require(!CaveSupportClearance.Compatible(Hairpin.Select(p=>p+new Vector3(4096,256,-8192)).ToArray(),4,8,.2),
            "Support admission depends on the original fixture location");
        var flat=Hairpin.Select(p=>new Vector3(p.X,0,p.Z)).ToArray();
        require(CaveSupportClearance.Compatible(flat,4,8,.2),"Safe flat hairpin was rejected merely for its shape");
        var straight=new[]{new Vector3(0,0,0),new Vector3(20,4,0),new Vector3(40,8,0)};
        require(CaveSupportClearance.Compatible(straight,4,8,.2),"Safe graded straight route was rejected");
        require(CaveSupportClearance.Compatible(straight.Reverse().ToArray(),4,8,.2),"Support admission changes on reversed safe routes");
        var levelLoop=new[]{new Vector3(0,0,0),new Vector3(0,0,40),new Vector3(40,0,40),new Vector3(40,0,0),new Vector3(0,0,0)};
        require(CaveSupportClearance.Compatible(levelLoop,4,8,.2),"Safe closed route loop was rejected");
        require(!CaveSupportClearance.Compatible(new[]{Vector3.Zero,Vector3.Up},4,8,.2),"Vertical support route admitted");
        require(!CaveSupportClearance.Compatible(straight,float.NaN,8,.2),"Non-finite support width admitted");
        var across=new[]{new Vector3(-12,0,0),new Vector3(12,0,0)};
        var crossing=new[]{new Vector3(0,0,-10),new Vector3(0,0,10)};
        var raised=crossing.Select(p=>p+Vector3.Up*.15f).ToArray();
        require(CaveSupportClearance.CompatibleJoin(across,4,8,crossing,4,8,.2),"Coplanar route junction rejected");
        require(!CaveSupportClearance.CompatibleJoin(across,4,8,raised,4,8,.2),"Small cross-route support step admitted");
        require(!CaveSupportClearance.CompatibleJoin(raised.Reverse().ToArray(),4,8,across,4,8,.2),
            "Small support step depends on admission or traversal order");
        var beside=new[]{new Vector3(0,.12f,5.5f),new Vector3(12,.12f,5.5f)};
        require(!CaveSupportClearance.CompatibleJoin(across,4,8,beside,4,8,.2),
            "A support step inside the collision lattice halo escaped admission");
        var parallel=new[]{new Vector3(-20,1,6),new Vector3(60,1,6)};
        var lower=new[]{Vector3.Zero,new Vector3(40,0,0)};
        require(!CaveSupportClearance.CompatibleJoin(lower,4,8,parallel,4,8,.2,
            PredatorIsle.Player.PlayerTraversalProfile.GeneratedStep),
            "Raised parallel support contaminated the protected collision lattice halo");
        var beyondEnd=new[]{new Vector3(45,2,-20),new Vector3(45,2,20)};
        require(!CaveSupportClearance.CompatibleJoin(lower,4,8,beyondEnd,4,8,.2,
            PredatorIsle.Player.PlayerTraversalProfile.GeneratedStep),
            "Elevated support beyond a terminal cap contaminated the endpoint collision triangles");
        require(!CaveSupportClearance.CompatibleJoin(lower.Reverse().ToArray(),4,8,beyondEnd,4,8,.2,
            PredatorIsle.Player.PlayerTraversalProfile.GeneratedStep),
            "Terminal-cap protection changes when a route is traversed in reverse");
        var upper=crossing.Select(p=>p+Vector3.Up*13).ToArray();
        require(CaveSupportClearance.CompatibleJoin(across,4,8,upper,4,8,.2),"Separated traversable levels rejected");
        var end=new[]{new Vector3(16,.15f,0),new Vector3(24,.15f,0)};
        require(!CaveSupportClearance.CompatibleJoin(across,4,8,end,4,8,.2),
            "Capsule tangency at a trace endpoint escaped one-sided admission");
        // The incremental planner optimization is valid only for already
        // admitted traces. Compare it with the complete independent guard,
        // including crossings, nearby lattice influence and different levels.
        foreach(var first in new[]{flat,straight,levelLoop,across,crossing,raised,beside,upper,end})
            foreach(var second in new[]{flat,straight,levelLoop,across,crossing,raised,beside,upper,end})
                foreach(double step in new[]{0d,PredatorIsle.Player.PlayerTraversalProfile.GeneratedStep})
                {
                    var a=CaveSupportClearance.Admit(first,4,8,.2,step);
                    var b=CaveSupportClearance.Admit(second,4,8,.2,step);
                    require((a is not null)==CaveSupportClearance.Compatible(first,4,8,.2,step,exhaustive:true),
                        "Analytical self-support proof differs from exhaustive admission");
                    require((b is not null)==CaveSupportClearance.Compatible(second,4,8,.2,step,exhaustive:true),
                        "Analytical reverse self-support proof differs from exhaustive admission");
                    if(a is null||b is null)continue;
                    require(CaveSupportClearance.CompatibleAdmittedJoin(a,b)==
                        CaveSupportClearance.CompatibleJoin(first,4,8,second,4,8,.2,step,exhaustive:true),
                        "Incremental support admission differs from the complete envelope guard");
                }
        require(CaveSupportClearance.Admit(Hairpin,4,8,.2) is null,
            "Incremental support cache trusted an unadmitted hairpin");
    }
}

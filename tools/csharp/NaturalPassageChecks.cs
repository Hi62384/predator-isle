using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Actual scalar and two-metre mesh regression for the exact train
/// tunnel complaint. The isolated passage has no big rooms to inflate its
/// width/height statistics and cannot pass with a fixed symmetric profile.</summary>
internal static class NaturalPassageChecks
{
    internal static D Run(Action<bool,string> require)
    {
        using var field=new CaveField{maximum_depth=-1000,minimum_roof=10,
            height=Callable.From<double,double,double>((x,z)=>120),
            GeologicalSeed=CaveGeologicalSurface.FoldSeed(73921)};
        var start=new Vector3(11304,-16.125f,-3960);
        var finish=start+new Vector3(150,0,52);
        var delta=finish-start;
        var points=Enumerable.Range(0,28).Select(i=>start.Lerp(finish,i/27f)).ToArray();
        var size=new Vector2(3.15f,3.8f);
        for(int i=1;i<points.Length;i++)
            require(field.append_feature(points[i-1],points[i],size,6,CavePassageProfile.Style),
                "Low passage scalar feature rejected");
        var side=new Vector3(-delta.Z,0,delta.X).Normalized();
        var widths=new List<double>();var heights=new List<double>();int asymmetric=0,boundChecks=0;
        int tapered=0;
        for(int i=2;i<points.Length-2;i++)
        {
            var p=points[i];
            double Side(float sign)
            {
                for(int m=1;m<=60;m++)
                    if(field.sample(p+Vector3.Up*1.8f+side*(sign*m*.2f))>=0)return m*.2;
                return 12;
            }
            double left=Side(-1),right=Side(1),ceiling=8;
            for(int m=8;m<=32;m++)
                if(field.sample(p+Vector3.Up*(m*.25f))>=0){ceiling=m*.25;break;}
            widths.Add(left+right);heights.Add(ceiling);
            // Test the actual side-wall geometry at two elevations. A
            // rounded rectangle with a horizontal roof cannot pass merely
            // by varying its width from one station to the next.
            if(field.sample(p+side*(float)(right*.72)+Vector3.Up*(float)(ceiling*.88))>=0&&
                field.sample(p+side*(float)(right*.72)+Vector3.Up*1.8f)<0)tapered++;
            if(Math.Abs(left-right)>=.4)asymmetric++;
            require(field.sample(p+Vector3.Up*.6f)<0&&field.sample(p+Vector3.Up*1.9f)<0&&
                field.sample(p-Vector3.Up*.75f)>=0,"Low natural passage lost player capsule or floor");
            foreach(float y in new[]{-.5f,.6f,1.9f,3f,4f,5f,6f})
            foreach(float r in new[]{0,1,3,4,5,6})
            {
                var q=p+side*r+Vector3.Up*y;
                var noise=CavePassageProfile.At(q,field.GeologicalSeed);
                double exact=CavePassageProfile.Distance(r,y,size,noise);
                CavePassageProfile.Bounds(r,y,size,out var low,out var high);
                require(exact>=low&&exact<=high,"Natural passage escaped conservative GPU sign bounds");
                // Check the larger independent chamber profile as well,
                // including all extreme combinations of bounded noise.
                var chamberSize=new Vector2(19,12);
                double chamber=CavePassageProfile.Distance(r,y,chamberSize,noise,true);
                CavePassageProfile.Bounds(r,y,chamberSize,out var roomLow,out var roomHigh,true);
                require(chamber>=roomLow&&chamber<=roomHigh,"Weathered chamber escaped conservative sign bounds");
                boundChecks+=2;
            }
        }
        require(widths.Max()-widths.Min()>=1.0,"Actual passage width remains effectively constant");
        require(heights.Max()-heights.Min()>=.50&&heights.Max()<6.5,
            "Ordinary passage ceiling is uniform or still train-tunnel height");
        require(asymmetric>=widths.Count*.20,"Passage walls still mirror each other");
        require(tapered>=widths.Count*.35,"Ordinary passages still have rectangular roof sections");
        // Width/height choices must not quietly revert to room-sized
        // connectors. Probe distinct deterministic world positions on flat
        // and graded routes; keep the level-path majority compact while
        // retaining wider reaches and enough clearance for the player.
        int lowNominal=0,graded=0,roomSized=0;
        for(int i=0;i<128;i++)
        {
            var a=new Vector3(500+i*23, -80, -1700+i*17);
            var b=a+new Vector3(140, i%4==0?12:0, 65);
            var passage=CaveNaturalRouting.PassageSize(a,b,73921,6,9);
            require(passage.X>=1.39f&&passage.Y>=2.49f,
                "Natural passage lost its physical capsule envelope");
            if(passage.Y<=3.65f)lowNominal++;
            if(passage.Y>=4.55f)roomSized++;
            if(i%4==0)graded++;
        }
        require(lowNominal>=48&&roomSized<=30,
            $"Natural passage geometry reverted to uniformly tall corridors: {lowNominal} compact, {roomSized} broad");
        var edge=new D{["from"]="natural-profile-a",["to"]="natural-profile-b",["points"]=points,
            ["half_width"]=size.X,["headroom"]=size.Y,["entrance"]=false};
        var mesh=CaveTraversalMeshChecks.Run(field,new[]{edge},.2,require);
        // Prove the level-bend/straight-ramp design independently of the
        // terrain lottery. Nothing here relaxes the actual support test.
        var plan=CaveNaturalRouting.Create(new Vector2(100,150),new Vector2(380,210),20,8,3.15,.14,26,73921);
        require(plan is not null,"Curved-ramp plan missing on a feasible flat landscape");
        using var solver=new RouteSolver();
        var solved=solver.SolveWalking(plan!.Stations,field.height,3.15,3.8,10,-1000,.14,20,8,
            Array.Empty<float>(),plan.FlatStart,plan.FlatEnd);
        require(solved["valid"].AsBool(),"Curved-ramp plan failed slope and rock envelope");
        var trace=solved["points"].AsVector3Array();
        require(CaveNaturalRouting.LateralDeparture(trace)>=4&&
            CaveSupportClearance.Compatible(trace,3.15f,3.8f,.2),
            "Curved-ramp plan fell back to a line or broke actual support geometry");
        var fault=CaveNaturalRouting.FaultChain(solver,new Vector2(100,150),new Vector2(620,210),20,0,
            size,10,-1000,.14,26,73921,field.height);
        require(fault is not null,"Feasible fault chain lost every intermediate bend");
        var faultTrace=fault!["points"].AsVector3Array();
        var local=CaveNaturalRouting.LocalStraightness(faultTrace);
        require(local.Measured>0&&local.Straight<local.Measured*.80&&
            CaveSupportClearance.Compatible(faultTrace,size.X,size.Y,.2),"Fault chain is still effectively straight or breaks protected floor");
        return new D{["cross_sections"]=widths.Count,["tapered_sections"]=tapered,
            ["fault_chain_local_straight_fraction"]=local.Straight/local.Measured,
            ["min_width_m"]=widths.Min(),["max_width_m"]=widths.Max(),
            ["min_ceiling_m"]=heights.Min(),["max_ceiling_m"]=heights.Max(),["asymmetric_sections"]=asymmetric,
            ["interval_probes"]=boundChecks,["curved_ramp_departure_m"]=CaveNaturalRouting.LateralDeparture(trace),
            ["collision_mesh"]=mesh,["adaptive_narrow_passage"]=AdaptivePassageChecks.Run(require)};
    }
}

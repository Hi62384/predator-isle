using Godot;
using System;
using System.Diagnostics;
using PredatorIsle.Terrain;

namespace PredatorIsle.Checks;

/// <summary>Exercises the live coast field, its streaming/barrier rules and
/// bounded numerical work, independently of a screenshot's appearance.</summary>
internal static class ShorelineFieldChecks
{
    internal static double Run(Action<bool,string> require)
    {
        var field=new OceanShoreField();
        static float? Beach(Vector2 p)=>p.X*.12f;
        float Channel(Vector2 p,int channel)
        {
            Vector2 c=(p-field.Origin)/OceanShoreField.Step;
            return field.Values[((int)c.X+(int)c.Y*OceanShoreField.Side)*4+channel];
        }
        field.Rebuild(Vector2.Zero,0,2,.5f,Beach,_=>false);
        require(field.Samples==OceanShoreField.Side*OceanShoreField.Side&&field.Bytes.Length<110000,
            "Shore field exceeded its fixed published-height sample or texture budget.");
        require(Channel(new Vector2(-4,0),0)>.4f&&Channel(new Vector2(-4,0),1)<-3f&&
            Channel(new Vector2(2,0),1)<=OceanShoreField.MaximumRunupDistance&&
            Channel(new Vector2(10,0),1)>OceanShoreField.MaximumRunupDistance,
            "Coast field did not distinguish sea, connected runup and dry beach.");
        for(int i=0;i<=1000;i++)
        {
            float depth=i*.01f,fade=OceanShoreField.WaveFade(depth);
            require(float.IsFinite(fade)&&fade>=0&&fade<=1,
                "Nearshore wave attenuation produced a non-finite/unbounded amplitude.");
            if(i>0)require(fade>=OceanShoreField.WaveFade(depth-.01f),
                "Wave attenuation reverses while approaching deep water.");
        }
        require(OceanShoreField.WaveFade(-.3f)==0&&OceanShoreField.WaveFade(0)==0&&
            OceanShoreField.WaveFade(8)==1,
            "Wave displacement remains active below dry land or is suppressed offshore.");

        // A low pocket behind a high berm cannot be reached by the swash.
        static float? Berm(Vector2 p)=>p.X<0?-.35f:p.X<2?1.3f:.2f;
        field.Rebuild(Vector2.Zero,0,2,.5f,Berm,_=>false);
        require(Channel(new Vector2(2,0),1)==64&&Channel(new Vector2(2,0),2)==0,
            "Foam/wetness jumped a dry berm into a disconnected land pocket.");
        static float? TrappedPit(Vector2 p)=>p.X<0?-.35f:
            p.DistanceSquaredTo(new Vector2(6,0))<10?-.45f:1.3f;
        field.Rebuild(Vector2.Zero,0,2,.5f,TrappedPit,_=>false);
        require(Channel(new Vector2(6,0),0)>.4f&&Channel(new Vector2(6,0),1)==64&&
            Channel(new Vector2(6,0),2)==0,
            "An isolated below-sea pit behind a berm was incorrectly seeded as ocean.");
        field.Rebuild(Vector2.Zero,0,2,.5f,p=>p.X>=0&&p.X<2?null:Beach(p),_=>false);
        require(Channel(new Vector2(0,0),3)==0&&Channel(new Vector2(2,0),1)==64,
            "Runup crossed unavailable published terrain.");
        field.Rebuild(Vector2.Zero,0,2,.5f,Beach,p=>p.X>=0&&p.X<2);
        require(Channel(new Vector2(0,0),3)==0&&Channel(new Vector2(2,0),1)==64,
            "Runup crossed an excluded cave column.");
        field.Rebuild(Vector2.Zero,0,2,.5f,_=>null,_=>false);
        require(field.ConnectedLand==0&&Channel(Vector2.Zero,3)==0,
            "Absent published ground invented a connected shoreline.");

        field.Rebuild(Vector2.Zero,0,2,.5f,Beach,_=>false);
        float before=Channel(new Vector2(2,0),2);
        field.Rebuild(new Vector2(4,0),0,6,.5f,Beach,_=>false);
        float retained=Channel(new Vector2(2,0),2);
        require(before>.65f&&retained>=before*.96f&&retained<=before+.001f,
            "Wet sand immediately dried or moved with the camera when a wave receded.");
        field.Rebuild(new Vector2(4,0),0,6,18,Beach,_=>false);
        require(Channel(new Vector2(2,0),2)<retained*.40f,
            "Retained beach wetness did not decay after the drying interval.");
        field.SetEnabled(false);
        require(field.Values[3]==0,"Invalidated coast field left cloned chunk materials enabled.");
        field.SetEnabled(true);
        require(field.Values[0]==field.Origin.X&&field.Values[1]==field.Origin.Y&&field.Values[3]==1,
            "Unfiltered field metadata did not publish the recentered origin and validity.");

        // The analytic field must produce coherent shoreward motion on coasts
        // of arbitrary orientation, including oblique approaches up to 45 degrees.
        float minAngle=90f,maxAngle=0f;
        for(int heading=0;heading<360;heading+=15)
        {
            Vector2 normal=Vector2.Right.Rotated(Mathf.DegToRad(heading));
            for(int z=-160;z<=160;z+=8)for(int x=-160;x<=160;x+=8)
            {
                var direction=OceanShoreField.Approach(new Vector2(x,z),normal);
                float angle=Mathf.RadToDeg(Mathf.Acos(Math.Clamp(direction.Dot(normal),-1,1)));
                require(angle<=45.01f&&direction.Dot(normal)>.70f,"Wave travels sideways, backwards, or exceeds the approach bound.");
                minAngle=Math.Min(minAngle,angle);maxAngle=Math.Max(maxAngle,angle);
            }
        }
        require(minAngle<3f&&maxAngle>30f,"Wave approach does not vary across the coastline.");
        float min=float.MaxValue,max=float.MinValue;
        for(int z=-36;z<=36;z+=4)
        {float reach=OceanShoreField.RunupReach(new Vector2(0,z),2);min=Math.Min(min,reach);max=Math.Max(max,reach);}
        require(max-min>1.2f,"A whole coastline received synchronized runup.");

        // Measure the actual binary-search triangle sampler, not a cheap
        // stand-in callback. This is 81^2 O(log axis) reads, never a triangle
        // scan or a native packed-array conversion per water sample.
        var topology=new TerrainRingTopology();
        var grid=topology.Get(64,false,TerrainRingLayout.Mask.None);
        int rows=grid.Axis.Length;var vertices=new Vector3[rows*rows];
        var axis=grid.Axis.Span;
        for(int z=0;z<rows;z++)for(int x=0;x<rows;x++)
        {
            float px=axis[x]/(float)grid.Denominator*192,pz=axis[z]/(float)grid.Denominator*192;
            vertices[x+z*rows]=new Vector3(px,(px-96)*.12f,pz);
        }
        using var arrays=new Godot.Collections.Array();
        var data=new TerrainRingMeshGeometry.Data(new TerrainRingLayout.Patch(new Vector3I(0,0,0),192,
            TerrainRingLayout.Mask.None),grid,arrays,Array.Empty<byte>(),0,0,0,Array.Empty<byte>(),0)
        {
            Products=new TerrainVertexProducts(vertices,Array.Empty<Vector3>(),Array.Empty<Color>(),
                Array.Empty<Vector2>(),Array.Empty<Vector2>(),Array.Empty<float>(),Array.Empty<float>(),
                Array.Empty<float>(),Array.Empty<float>())
        };
        float? Published(Vector2 p)=>OceanShorePlan.TryHeight(data,p,out float h)?h:null;
        field.Rebuild(new Vector2(96,96),0,2,.5f,Published,_=>false);
        double worst=0;
        for(int i=0;i<4;i++)
        {
            long start=Stopwatch.GetTimestamp();
            field.Rebuild(new Vector2(96,96),0,2+i*.5f,.5f,Published,_=>false);
            worst=Math.Max(worst,Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        require(field.Samples==OceanShoreField.Side*OceanShoreField.Side,
            "Published triangle field fixture did not evaluate the entire bounded map.");
        require(worst<100,$"Bounded coast scan unexpectedly exceeded 100ms ({worst:F3}ms).");
        GD.Print($"Shore field: {field.Samples} published triangle samples, {field.Bytes.Length} bytes, worst {worst:F3}ms.");
        return worst;
    }
}

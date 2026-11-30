using Godot;
using System;
using System.Linq;
using PredatorIsle.Caves;
using A=Godot.Collections.Array;

namespace PredatorIsle.Checks;

internal static class CaveFastPathChecks
{
    internal static void Run(Action<bool,string> require)
    {
        CheckSharedGeometry(require);
        CheckCompiledWeights(require);
        CheckParentBoundary(require);
        int tested=0;
        foreach(int style in Enumerable.Range(0,16))
        {
            using var field=new CaveField{maximum_depth=1200};
            field.height=Callable.From<double,double,double>((x,z)=>130);
            for(int i=0;i<12;i++)
            {
                var a=new Vector3(4+i*4,-55+(i%3)*3,8+i%4*6);
                var b=a+new Vector3(12,2,5);
                require(field.append_feature(a,b,new Vector2(4+i%3,8+i%5),i%3==0?1:0,style),"Fast-path tunnel fixture rejected");
            }
            require(field.append_feature(new Vector3(32,-55,30),new Vector3(32,-55,30),new Vector2(17,18),2,style),"Fast-path chamber fixture rejected");
            for(int i=0;i<1800;i++)
            {
                var p=new Vector3((i*17%631)*.125f-5,-70+(i*29%281)*.125f,(i*43%631)*.125f-5);
                field.PruneDistantFeatures=false;double expected=field.sample(p);
                field.PruneDistantFeatures=true;double actual=field.sample(p);
                require(expected==actual,"Conservative cave feature rejection changed a scalar");
                tested++;
            }
            if(style==0||style==7)
            {
                using var mesher=new CaveMesher{SmoothSurface=true};
                var arrays=mesher.build(field,new Vector3I(0,-1,0),2);
                require(arrays.Count>0,"Indexed cave fixture has no triangles");
                var indexed=CaveRenderIndex.Weld(arrays,out var faces);
                require(!ReferenceEquals(indexed,arrays),"Cave fixture failed to share render corners");
                var indices=indexed[(int)Mesh.ArrayType.Index].AsInt32Array();
                var vertices=indexed[(int)Mesh.ArrayType.Vertex].AsVector3Array();
                var normals=indexed[(int)Mesh.ArrayType.Normal].AsVector3Array();
                var colors=indexed[(int)Mesh.ArrayType.Color].AsColorArray();
                var originalNormals=arrays[(int)Mesh.ArrayType.Normal].AsVector3Array();
                var originalColors=arrays[(int)Mesh.ArrayType.Color].AsColorArray();
                require(indices.Length==faces.Length&&vertices.Length<faces.Length,"Index weld lost triangles or did not reduce vertices");
                for(int i=0;i<indices.Length;i++)
                    require(vertices[indices[i]]==faces[i]&&normals[indices[i]]==originalNormals[i]&&
                        colors[indices[i]]==originalColors[i],"Index weld changed a render attribute or triangle");
                GD.Print($"Cave indexed render style={style}: {faces.Length} -> {vertices.Length} vertices, {indices.Length/3} triangles");
            }
        }
        GD.Print($"Cave scalar pruning parity: {tested} exact comparisons");
    }
    private static void CheckParentBoundary(Action<bool,string> require)
    {
        using var context=new CaveSurfaceContext();
        var arrays=new A();arrays.Resize((int)Mesh.ArrayType.Max);
        arrays[(int)Mesh.ArrayType.Vertex]=new[]{new Vector3(0,0,0),new Vector3(32,0,0),new Vector3(0,0,32),new Vector3(32,0,32)};
        arrays[(int)Mesh.ArrayType.Normal]=Enumerable.Repeat(Vector3.Up,4).ToArray();
        arrays[(int)Mesh.ArrayType.Color]=Enumerable.Repeat(Colors.White,4).ToArray();
        arrays[(int)Mesh.ArrayType.TexUV]=new Vector2[4];arrays[(int)Mesh.ArrayType.TexUV2]=new Vector2[4];
        for(int slot=(int)Mesh.ArrayType.Custom0;slot<=(int)Mesh.ArrayType.Custom3;slot++)arrays[slot]=new float[16];
        var records=new A();
        for(int i=0;i<2;i++)records.Add(new Godot.Collections.Dictionary{["id"]="parent"+i,["origin"]=new Vector3(i*32,0,0),["span"]=32d,["resolution"]=1,["arrays"]=arrays,["canonical_surface"]=true});
        require(context.configure(records,Callable.From<double,double,double>((x,z)=>0)),"Adjacent portal parents rejected");
        var mesh=new A();mesh.Resize((int)Mesh.ArrayType.Max);
        var faces=new[]{new Vector3(31,0,10),new Vector3(33,0,10),new Vector3(31,0,12)};
        mesh[(int)Mesh.ArrayType.Vertex]=faces;mesh[(int)Mesh.ArrayType.Normal]=Enumerable.Repeat(Vector3.Up,3).ToArray();
        foreach(bool indexed in new[]{false,true})
        {
            var output=indexed?context.surfaces_indexed(mesh,Vector3.Zero,true):context.surfaces(mesh,Vector3.Zero);
            require(output["valid"].AsBool(),"Portal triangle crossing adjacent parent boundary rejected");
            require(output["collision_faces"].AsVector3Array().SequenceEqual(faces),"Portal boundary split changed collision");
            var groups=output["groups"].AsGodotDictionary();
            require(groups.Count==2,"Crossing surface was not divided across both parents");
            float area=0;
            foreach(var entry in groups)
            {
                var group=entry.Value.AsGodotDictionary();var points=group["vertices"].AsVector3Array();
                int[] indices=indexed?group["indices"].AsInt32Array():Enumerable.Range(0,points.Length).ToArray();
                for(int i=0;i<indices.Length;i+=3)area+=(points[indices[i+1]]-points[indices[i]]).Cross(points[indices[i+2]]-points[indices[i]]).Length()*.5f;
                require(points.All(point=>entry.Key.AsString()=="parent0"?point.X<=32:point.X>=32),"Split triangle escaped its owner");
            }
            require(Math.Abs(area-2)<.00001,"Portal boundary split lost or duplicated surface area");
        }
    }
    private static void CheckCompiledWeights(Action<bool,string> require)
    {
        var assignment=new Godot.Collections.Dictionary{["fallback"]="default"};
        var candidates=new A();
        for(int i=0;i<12;i++)candidates.Add(new Godot.Collections.Dictionary{
            ["biome_id"]=i%3==0?"frozen":i%3==1?"crystal":"fungal",["id"]="zone-"+(12-i),
            ["reach_m"]=100d+i*17,["transition_m"]=25d+i*3,
            ["distances"]=new Godot.Collections.Dictionary{["a"]=i*8d,["b"]=(12-i)*11d,["c"]=i*2d}});
        assignment["candidates"]=candidates;
        var sampler=new CaveBiomeSelection.WeightSampler(assignment);
        foreach(var pair in new[]{("a","b"),("b","a"),("c","c"),("missing","b"),("missing","missing")})
        foreach(double length in new[]{0d,79d,240d})
        for(int i=-1;i<=101;i++)
        {
            double station=i*length/100;
            var expected=CaveBiomeSelection.AlongEdge(assignment,pair.Item1,pair.Item2,station,length)["weights"].AsGodotDictionary();
            var actual=sampler.Sample(pair.Item1,pair.Item2,station,length);
            require(expected.Count==actual.Count,"Compiled biome weight count differs");
            foreach(var entry in expected)require(actual.TryGetValue(entry.Key.AsString(),out var v)&&v==entry.Value.AsDouble(),
                "Compiled biome weights differ from canonical graph blending");
            require(ReferenceEquals(actual,sampler.Sample(pair.Item1,pair.Item2,station,length)),"Repeated station was recomputed");
        }
    }
    private static void CheckSharedGeometry(Action<bool,string> require)
    {
        var cache=new CaveCompiledFields();
        var surface=Callable.From<double,double,double>((x,z)=>130);
        using var first=new CaveField{maximum_depth=1200};
        using var second=new CaveField{maximum_depth=1200};
        require(cache.Use(1,first,surface,()=>{
            first.height=surface;
            return first.append_feature(new Vector3(12,-48,12),new Vector3(48,-48,36),new Vector2(6,10),0,7);
        }),"Initial shared cave field compilation failed");
        require(cache.Use(1,second,surface,()=>throw new InvalidOperationException("Repeated field compilation")),"Shared geometry could not be adopted");
        var probe=new Vector3(28,-44,23);
        double original=second.sample(probe);
        require(original<0&&first.sample(probe)==original&&cache.Compiles==1&&cache.Hits==1,"Shared scalar geometry changed");
        // Portal options and height callbacks must remain worker local.
        first.opening_rock_cover=300;
        require(second.opening_rock_cover==0,"Shared field leaked worker-specific settings");
        first.clear();
        require(first.Begins.Count==0&&second.Begins.Count==1&&second.sample(probe)==original,"Clearing a worker corrupted shared cave geometry");
        require(second.append_feature(new Vector3(22,-50,22),new Vector3(22,-50,22),new Vector2(8,12),2),"Copy-on-write append failed");
        using var third=new CaveField{maximum_depth=1200};
        require(cache.Use(1,third,surface,()=>false)&&third.Begins.Count==1&&third.sample(probe)==original,"Appending to an adopted field mutated the cached geometry");
        GD.Print($"Compiled cave geometry cache: builds={cache.Compiles}, hits={cache.Hits}, worker-local mutation parity passed");
    }
}

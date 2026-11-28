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
        int tested=0;
        foreach(int style in Enumerable.Range(0,8))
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
}

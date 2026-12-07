using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Caves;

internal sealed partial class CaveMeshRelaxation
{
    // At distant world coordinates, X/Z rounding can collapse a microscopic
    // terrain triangle onto a line. Its independently rounded Y coordinates
    // may still enclose a tiny vertical face. Retriangulate the same planar
    // patch through its existing intermediate vertex; never move vertices,
    // flip a face in isolation or change its collision/source positions.
    private void RepairCanonicalTerrainProjection(PortalCaveField field,Vector3 origin,
        Span<Corner> corners,Span<Face> faces,Func<Vector3,Vector3,bool>? boundaryEdge)
    {
        var terrain=new Dictionary<int,bool>();
        var candidates=new List<int>();
        bool IsTerrain(int index,Vector3 point)
        {
            if(terrain.TryGetValue(index,out bool known))return known;
            double height=field.SurfaceHeight(new Vector2(point.X,point.Z));
            bool result=false;
            if((float)height==point.Y)
            {
                field.SampleWithSurfaceHeight(point,height,out int controller);
                result=controller==-4;
            }
            terrain.Add(index,result);return result;
        }
        for(int i=0;i<faces.Length;i++)
        {
            if(_discardedFaces.Contains(i))continue;
            var face=faces[i];var a=corners[face.A].Adjusted;var b=corners[face.B].Adjusted;var c=corners[face.C].Adjusted;
            if(FaceCross(a,b,c).Y>0)continue;
            if(IsTerrain(face.A,a)&&IsTerrain(face.B,b)&&IsTerrain(face.C,c))candidates.Add(i);
        }
        if(candidates.Count==0)return;
        static (int,int) Edge(int a,int b)=>a<b?(a,b):(b,a);
        // Only candidate edges need adjacency. A single complete traversal
        // fills this small map; unaffected portal faces allocate no entries.
        var adjacent=new Dictionary<(int,int),HashSet<int>>();
        foreach(int i in candidates)
        {
            var face=faces[i];adjacent.TryAdd(Edge(face.A,face.B),new());
            adjacent.TryAdd(Edge(face.B,face.C),new());adjacent.TryAdd(Edge(face.C,face.A),new());
        }
        void Link(int a,int b,int index,bool add)
        {
            var key=Edge(a,b);if(!adjacent.TryGetValue(key,out var incidence))return;
            if(add)incidence.Add(index);else incidence.Remove(index);
        }
        void Links(Face face,int index,bool add)
        {Link(face.A,face.B,index,add);Link(face.B,face.C,index,add);Link(face.C,face.A,index,add);}
        for(int i=0;i<faces.Length;i++)if(!_discardedFaces.Contains(i))Links(faces[i],i,true);
        Span<int> ids=stackalloc int[3];bool changed;
        do
        {
            changed=false;
            foreach(int i in candidates)
            {
                if(_discardedFaces.Contains(i))continue;
                var face=faces[i];var a=corners[face.A].Adjusted;var b=corners[face.B].Adjusted;var c=corners[face.C].Adjusted;
                if(FaceCross(a,b,c).Y>0)continue;
                if(!IsTerrain(face.A,a)||!IsTerrain(face.B,b)||!IsTerrain(face.C,c))continue;
                ids[0]=face.A;ids[1]=face.B;ids[2]=face.C;
                for(int edge=0;edge<3;edge++)
                {
                    int u=ids[edge],v=ids[(edge+1)%3],w=ids[(edge+2)%3];
                    // A previous flip can leave either incident face first in
                    // the set. Keep the actual incidence, including transient
                    // collapsed-edge multiplicity, instead of overwriting a
                    // two-slot pair and later mistaking its empty slot for a
                    // missing neighbour.
                    var incidence=adjacent[Edge(u,v)];int other=-1;
                    if(incidence.Count!=2||!incidence.Contains(i))continue;
                    foreach(int index in incidence)if(index!=i)other=index;
                    if(other<0||_discardedFaces.Contains(other)||!DirectedEdge(faces[other],v,u,out int d)||d==w)continue;
                    var pu=corners[u].Adjusted;var pv=corners[v].Adjusted;var pw=corners[w].Adjusted;var pd=corners[d].Adjusted;
                    var first=FaceCross(pv,pw,pd);var second=FaceCross(pw,pu,pd);
                    if(!IsTerrain(d,pd))
                    {
                        if(FaceCross(pu,pv,pw).LengthSquared()!=0)continue;
                        // A collinear ground triplet can adjoin the cave wall
                        // at the opening. Splitting that existing wall face
                        // at its intermediate ground vertex preserves the
                        // exact same geometric patch, including its winding;
                        // the opposite corner need not itself be terrain.
                        var previous=FaceCross(pv,pu,pd);
                        if(first.Dot(previous)<=0||second.Dot(previous)<=0)continue;
                    }
                    else if(first.Y<=0||second.Y<=0)continue;
                    bool existing=false;
                    for(int j=0;j<faces.Length&&!existing;j++)
                        if(j!=i&&j!=other&&!_discardedFaces.Contains(j)&&ContainsEdge(faces[j],w,d))existing=true;
                    if(existing)continue;
                    Links(face,i,false);Links(faces[other],other,false);
                    faces[i]=new Face(v,w,d,first);faces[other]=new Face(w,u,d,second);
                    Links(faces[i],i,true);Links(faces[other],other,true);changed=true;break;
                }
            }
        }while(changed);
        // Zero projected area on an outer face represents only a boundary
        // polyline. Dropping that zero-area face leaves all incident edges on
        // the same exposed boundary, without removing any terrain coverage.
        foreach(int i in candidates)
        {
            var face=faces[i];var a=corners[face.A].Adjusted;var b=corners[face.B].Adjusted;var c=corners[face.C].Adjusted;
            // A collinear repair may have replaced this candidate with a
            // real cave-wall face. Only terrain polylines are discardable.
            if(!IsTerrain(face.A,a)||!IsTerrain(face.B,b)||!IsTerrain(face.C,c))continue;
            bool OnCut(Vector3 p,Vector3 q)=>OnBoundary(p,q,origin)||boundaryEdge?.Invoke(p,q)==true;
            if(FaceCross(a,b,c).Y==0&&OnCut(a,b)&&OnCut(b,c)&&OnCut(c,a))
                _discardedFaces.Add(i);
        }
    }
}

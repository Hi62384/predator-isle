using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Caves;

/// <summary>
/// Local conforming refinement of the canonical two-metre tetrahedral grid.
/// A face uses only its own world-coordinate edges; a neighbour, a portal
/// extractor and a temporary frontier independently make the same cuts.
/// No camera-dependent resolution, no chunk-wide eightfold lattice growth.
/// </summary>
internal sealed class CaveAdaptiveRefinement
{
    private readonly CaveField field;
    private readonly Dictionary<Vector3,bool> split=new(), fineSplit=new();
    private readonly Dictionary<Vector3I,(int[] All,int[] Narrow)> passageBins=new();
    internal bool Enabled {get;}
    internal CaveAdaptiveRefinement(CaveField field)
    {
        this.field=field;
        for(int i=0;i<field.Kinds.Count;i++)
            if(NeedsFineFeature(field,i)){Enabled=true;break;}
    }
    private static bool NeedsFineFeature(CaveField f,int i)=>
        CavePassageProfile.Applies(f.Kinds[i],f.Styles[i]);

    // Narrow apertures need subcell resolution throughout. Wide passages
    // also need it around the protected walking floor: a coarse tetra can
    // otherwise borrow a vertex from a sloping room margin and tilt a
    // collision facet across an otherwise grade-safe support.

    private bool Near(Vector3 p,double margin,bool narrowFloorOnly=false)
    {
        if(!Enabled)return false;
        var key=field.bin_cell(p);
        if(!passageBins.TryGetValue(key,out var bin))
        {
            var all=new List<int>();var narrowFeatures=new List<int>();
            if(field.TryGetBin(key,out var features))
                foreach(int feature in features)
                {
                    if(!NeedsFineFeature(field,feature))continue;
                    all.Add(feature);
                    var dimensions=field.Dimensions[feature];
                    if(dimensions.X<2.55f||dimensions.Y<3.5f)narrowFeatures.Add(feature);
                }
            bin=(all.ToArray(),narrowFeatures.ToArray());
            // A field is immutable for this extraction. Cache only the local
            // feature indices, not new geometry or global terrain resources.
            if(passageBins.Count<512)passageBins[key]=bin;
        }
        foreach(int i in narrowFloorOnly?bin.Narrow:bin.All)
        {
            var a=field.Begins[i];var b=field.Ends[i];var size=field.Dimensions[i];
            var direction=field.Directions[i];
            var q=new Vector2(p.X-a.X,p.Z-a.Z);
            double along=q.Dot(direction)/field.SpanSquared[i];
            double radius=(q-direction*(float)Math.Clamp(along,0,1)).Length();
            bool narrow=size.X<2.55f||size.Y<3.5f;
            double horizontal=narrowFloorOnly?size.X+.25f:narrow?size.X+CavePassageProfile.MaximumWidthExpansion:
                Math.Min(size.X+.15f,2.65f);
            if(radius>horizontal+margin)continue;
            double floor=a.Y+((double)b.Y-a.Y)*along;
            if(field.continuous_route_floors)
            {
                if(along<0&&double.IsFinite(field.EndpointGrades[i*2]))
                    floor=a.Y+along*field.SpanLength[i]*field.EndpointGrades[i*2];
                else if(along>1&&double.IsFinite(field.EndpointGrades[i*2+1]))
                    floor=b.Y+(along-1)*field.SpanLength[i]*field.EndpointGrades[i*2+1];
            }
            double y=p.Y-floor;
            if(narrowFloorOnly)
            {
                if(y>=-.65-margin&&y<=.75+margin)return true;
            }
            else if(narrow)
            {
                if(y>=-margin&&y<=size.Y+CavePassageProfile.MaximumHeightExpansion+margin)return true;
            }
            else if(y>=-.65-margin&&y<=.75+margin)return true;
        }
        return false;
    }

    // A cube centre is within sqrt(3) metres of any of its edges. The
    // extra vertical margin also covers the admitted maximum .5 grade.
    internal bool NearCube(Vector3 center)=>Near(center,4.8);
    internal bool SplitAt(Vector3 midpoint)
    {
        if(split.TryGetValue(midpoint,out bool result))return result;
        // Preserve the coarse surface terrain triangulation and daylight
        // join. All independently generated narrow paths are closed CSG.
        result=Near(midpoint,1.5)&&field.ground_height(midpoint)-midpoint.Y>=8;
        if(split.Count<65536)split[midpoint]=result;
        return result;
    }
    internal bool SplitEdge(Vector3 a,Vector3 b)=>SplitAt((a+b)*.5f);

    // At the measured narrow-floor failure the exact scalar was level,
    // but a first-level tetrahedron still joined the floor to its shelf.
    // Refine only the small floor band of narrow apertures one more time.
    // FineSplitAt implies SplitAt: an unsplit coarse boundary can never
    // gain an independent second-level edge. The same rule is used for
    // independently generated neighbouring cells and collision frontiers.
    internal bool FineSplitAt(Vector3 midpoint)
    {
        if(fineSplit.TryGetValue(midpoint,out bool result))return result;
        result=Near(midpoint,1.05,true)&&SplitAt(midpoint);
        if(fineSplit.Count<65536)fineSplit[midpoint]=result;
        return result;
    }
    internal bool FineSplitEdge(Vector3 a,Vector3 b)=>FineSplitAt((a+b)*.5f);

    private static bool After(Vector3 a,Vector3 b)=>a.X>b.X||
        a.X==b.X&&(a.Y>b.Y||a.Y==b.Y&&a.Z>b.Z);

    // Returns triangle count, with vertices written in groups of three.
    // The ordering is canonical even if the caller reverses the face.
    internal int Face(Vector3 a,Vector3 b,Vector3 c,Span<Vector3> triangles,bool fine=false)
    {
        if(After(a,b))(a,b)=(b,a);if(After(b,c))(b,c)=(c,b);if(After(a,b))(a,b)=(b,a);
        var ab=(a+b)*.5f;var bc=(b+c)*.5f;var ca=(c+a)*.5f;
        int mask=fine?
            (FineSplitAt(ab)?1:0)|(FineSplitAt(bc)?2:0)|(FineSplitAt(ca)?4:0):
            (SplitAt(ab)?1:0)|(SplitAt(bc)?2:0)|(SplitAt(ca)?4:0);
        return Subdivide(a,b,c,mask,triangles);
    }

    // All eight cases triangulate the original face exactly. The two-edge
    // transition chooses a diagonal using the sorted input, not orientation
    // or discovery order. Exposed for independent area and incidence tests.
    internal static int Subdivide(Vector3 a,Vector3 b,Vector3 c,int mask,Span<Vector3> output)
    {
        var ab=(a+b)*.5f;var bc=(b+c)*.5f;var ca=(c+a)*.5f;
        switch(mask)
        {
            case 0: Put(output,0,a,b,c);return 1;
            case 1: Put(output,0,a,ab,c);Put(output,1,ab,b,c);return 2;
            case 2: Put(output,0,b,bc,a);Put(output,1,bc,c,a);return 2;
            case 4: Put(output,0,c,ca,b);Put(output,1,ca,a,b);return 2;
            case 3: Put(output,0,b,bc,ab);Put(output,1,a,ab,bc);Put(output,2,a,bc,c);return 3;
            case 5: Put(output,0,a,ab,ca);Put(output,1,ab,b,c);Put(output,2,ab,c,ca);return 3;
            case 6: Put(output,0,c,ca,bc);Put(output,1,a,b,bc);Put(output,2,a,bc,ca);return 3;
            case 7: Put(output,0,a,ab,ca);Put(output,1,b,bc,ab);Put(output,2,c,ca,bc);Put(output,3,ab,bc,ca);return 4;
            default: throw new ArgumentOutOfRangeException(nameof(mask));
        }
    }
    private static void Put(Span<Vector3> output,int i,Vector3 a,Vector3 b,Vector3 c)
    {output[i*3]=a;output[i*3+1]=b;output[i*3+2]=c;}
}

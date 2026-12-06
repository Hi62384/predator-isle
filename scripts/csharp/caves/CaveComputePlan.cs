using Godot;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PredatorIsle.Caves;

/// <summary>Immutable, cell-local compute input. Features are packed once and
/// spatial bins contain indices, rather than repeating every feature per bin.
/// CPU boundary scalars and edge roots remain the shared seam contract.</summary>
internal sealed class CaveComputePlan
{
    internal const int HeaderVectors=16, BinsPerAxis=6, BinCount=216;
    internal const int MaximumInputBytes=4*1024*1024;
    internal required Vector3 Origin;
    internal required int Row;
    internal required float Step;
    internal required byte[] Inputs;
    internal required float[] BoundaryLattice;
    internal required int FeatureCount;
    internal required int ReferenceCount;
    internal required int CanonicalSamples;
    internal required double PreparationMilliseconds;
    internal bool ComputeNormals;
    internal int Priority{get;set;}
    internal int Cells=>Row-1;
    internal int LatticeCount=>Row*Row*Row;

    private static CaveComputePlan? Reject(string why,out string reason){reason=why;return null;}

    internal static CaveComputePlan? Create(CaveField field,Vector3 origin,int row,float step,out string reason,bool computeNormals=true,bool refineCrossings=true)
    {
        reason="";long started=Stopwatch.GetTimestamp();
        // Surface ownership, exact lake shores, custom callbacks and legacy
        // bridge vaults keep their existing canonical implementation. These
        // are reported per request, never hidden by disabling all cave GPU work.
        if(field.GetType()!=typeof(CaveField)&&field.GetType()!=typeof(PortalCaveField))
            return Reject("Custom cave field requires canonical CPU extraction",out reason);
        if(field is PortalCaveField {include_surface_air:true})
            return Reject("Surface boundary uses canonical portal extraction",out reason);
        if(!CaveField.SafePoint(origin)||!CaveField.SafePoint(origin+Vector3.One*64))
            return Reject("Non-finite or unrepresentable cave coordinates",out reason);
        if(step is not (2 or 4)||row!=(int)(64/step)+1)
            return Reject("Compute extraction supports the canonical 2 m and 4 m interior lattices",out reason);
        if(!field.cache_height_samples)
            return Reject("Uncached custom terrain callback requires CPU extraction",out reason);

        var first=field.bin_cell(origin)-Vector3I.One;
        var packed=new List<Vector4>(HeaderVectors+BinCount+1024);
        for(int i=0;i<HeaderVectors+BinCount;i++)packed.Add(Vector4.Zero);
        var unique=new List<int>();var remap=new Dictionary<int,int>();var references=new List<int>();
        bool localRelief=false,refine=false;
        if(refineCrossings)
            for(int i=0;i<field.Kinds.Count;i++)
                if(field.Kinds[i] is 4 or 5 or 7&&field.Styles[i]>=8){refine=true;break;}
        for(int z=0;z<BinsPerAxis;z++)for(int y=0;y<BinsPerAxis;y++)for(int x=0;x<BinsPerAxis;x++)
        {
            CaveJobCancellation.Checkpoint();
            int begin=references.Count;
            if(field.TryGetBin(first+new Vector3I(x,y,z),out var features))
                foreach(int index in features)
                {
                    if(!remap.TryGetValue(index,out int id))
                    {
                        id=unique.Count;remap.Add(index,id);unique.Add(index);
                        if(field.Kinds[index]==3)return Reject("Legacy bridge vault requires canonical CPU extraction",out reason);
                        if(field.Kinds[index]==2)
                        {
                            if(field.RegionalFloorRelief.TryGetValue(index,out var regional))
                            {foreach(var relief in regional)localRelief|=relief.Value>0;}
                            else localRelief|=field.floor_relief.Count>0;
                        }
                    }
                    references.Add(id);
                    if((references.Count&255)==0)CaveJobCancellation.Checkpoint();
                    if((long)(HeaderVectors+BinCount+row*row)*16+unique.Count*96L+references.Count*4L>MaximumInputBytes)
                        return Reject("Cell spatial input exceeds the bounded compute memory budget",out reason);
                }
            packed[HeaderVectors+x+BinsPerAxis*(y+BinsPerAxis*z)]=new Vector4(begin,references.Count-begin,0,0);
        }
        if(localRelief)
            return Reject("Biome chamber floor relief requires canonical CPU extraction",out reason);
        foreach(var raw in field.precise_shores)
        {
            var shore=raw.AsGodotDictionary();var center=shore["center"].AsVector3();float radius=shore["radius"].AsSingle()+6;
            var closest=new Vector3(Math.Clamp(center.X,origin.X,origin.X+64),Math.Clamp(center.Y,origin.Y,origin.Y+64),Math.Clamp(center.Z,origin.Z,origin.Z+64));
            if(Math.Abs(center.Y-closest.Y)<=8&&new Vector2(center.X-closest.X,center.Z-closest.Z).Length()<=radius)
                return Reject("Exact lake shore intersects this cell",out reason);
        }
        if(checked((long)(packed.Count+unique.Count*6+(references.Count+3)/4+row*row)*16)>MaximumInputBytes)
            return Reject("Cell spatial input exceeds the bounded compute memory budget",out reason);
        int featureStart=packed.Count;
        foreach(int i in unique)
        {
            var a=field.Begins[i]-origin;var b=field.Ends[i]-origin;var size=field.Dimensions[i];
            if(!a.IsFinite()||!b.IsFinite()||!size.IsFinite()||size.X<=0||size.Y<=0)
                return Reject("Invalid cave feature dimensions",out reason);
            packed.Add(new Vector4(a.X,a.Y,a.Z,field.Kinds[i]));
            packed.Add(new Vector4(b.X,b.Y,b.Z,field.Styles[i]));
            if(field.Kinds[i] is 4 or 5 or 7&&field.Styles[i]>=8)
            {
                var section=field.GeologicalSections[i];
                packed.Add(new Vector4(size.X,size.Y,section.BedNormal.X,section.BedNormal.Y));
                packed.Add(new Vector4(section.BedNormal.Z,section.FaultNormal.X,section.FaultNormal.Y,section.FaultNormal.Z));
                packed.Add(section.Limits);packed.Add(new Vector4(section.Aperture.X,section.Aperture.Y,0,0));
            }
            else
            {
                var direction=field.Directions[i];double before=double.NaN,after=double.NaN;
                if(field.continuous_route_floors&&field.EndpointGrades.Count>i*2+1)
                {before=field.EndpointGrades[i*2];after=field.EndpointGrades[i*2+1];}
                packed.Add(new Vector4(size.X,(float)field.ArchHeight[i],(float)field.ArchCenter[i],(float)field.ArchScale[i]));
                packed.Add(new Vector4(direction.X,direction.Y,(float)field.SpanSquared[i],(float)field.SpanLength[i]));
                packed.Add(new Vector4(double.IsFinite(before)?(float)before:0,double.IsFinite(after)?(float)after:0,
                    double.IsFinite(before)?1:0,double.IsFinite(after)?1:0));packed.Add(Vector4.Zero);
            }
        }
        int indexStart=packed.Count;
        for(int i=0;i<references.Count;i+=4)
            packed.Add(new Vector4(references[i],i+1<references.Count?references[i+1]:0,i+2<references.Count?references[i+2]:0,i+3<references.Count?references[i+3]:0));
        int groundStart=packed.Count;
        double lowestGround=double.PositiveInfinity;
        for(int z=0;z<row;z++)for(int x=0;x<row;x++)
        {
            if(x==0)CaveJobCancellation.Checkpoint();
            double ground=field.ground_height(origin+new Vector3(x,0,z)*step);
            if(!double.IsFinite(ground))return Reject("Non-finite terrain height in cave cell",out reason);
            lowestGround=Math.Min(lowestGround,ground);
            packed.Add(new Vector4((float)(ground-origin.Y),0,0,0));
        }
        // Roof and relative-depth intersections require the exact arbitrary
        // terrain callback at refined roots. Interior cells below this wide
        // guard have no terrain-controlled zeros, so interpolated heights are
        // used only for clamped signs, never to invent a roof surface.
        if(lowestGround-origin.Y-64<field.minimum_roof+24)
            return Reject("Near-surface roof requires exact canonical terrain samples",out reason);
        if(field.maximum_depth>=0)
            return Reject("Surface-relative depth boundary requires canonical CPU extraction",out reason);
        int flags=(field.StratigraphyEnabled?1:0)+(refine?2:0)+(computeNormals?4:0);
        packed[0]=new Vector4(origin.X,origin.Y,origin.Z,step);
        packed[1]=new Vector4(row,(float)field.maximum_depth,(float)field.minimum_roof,(float)field.opening_rock_cover);
        packed[2]=new Vector4(HeaderVectors,featureStart,indexStart,groundStart);
        packed[3]=new Vector4(BitConverter.UInt32BitsToSingle(field.GeologicalSeed),flags,BinsPerAxis,unique.Count);
        // Trigonometric phases are reduced in double precision before upload.
        // A distant cell therefore never silently loses its wall relief merely
        // because float(world * frequency) no longer retains the phase.
        static float Phase(double x)=>(float)Math.IEEERemainder(x,Math.Tau);
        packed[4]=new Vector4(Phase(origin.X*.71),Phase(origin.Y*.23),Phase(origin.Z*.53+origin.Y*.41),Phase(origin.Y*.61+origin.X*.013+origin.Z*.017));
        packed[5]=new Vector4(Phase(origin.Y*.19+origin.X*.013+origin.Z*.017),Phase(origin.X*.08+origin.Z*.11),Phase(origin.Y*.13),Phase(origin.X*.071+origin.Y*.037));
        packed[6]=new Vector4(Phase(origin.Z*.029),Phase(origin.Z*.057-origin.Y*.041),Phase(origin.X*.021),Phase(origin.X*.21-origin.Z*.13+origin.Y*.17));
        packed[7]=new Vector4(Phase(origin.Z*.19+origin.Y*.11),0,0,0);
        var boundary=new float[row*row*row];int canonical=0;
        for(int z=0;z<row;z++)for(int y=0;y<row;y++)for(int x=0;x<row;x++)
        {
            if(x!=0&&y!=0&&z!=0&&x!=row-1&&y!=row-1&&z!=row-1)continue;
            if(x==0)CaveJobCancellation.Checkpoint();
            float value=(float)field.sample(origin+new Vector3(x,y,z)*step);
            if(!float.IsFinite(value))return Reject("Non-finite canonical boundary scalar",out reason);
            boundary[x+row*(y+row*z)]=value;canonical++;
        }
        return new CaveComputePlan{Origin=origin,Row=row,Step=step,Inputs=MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(packed)).ToArray(),
            BoundaryLattice=boundary,FeatureCount=unique.Count,ReferenceCount=references.Count,CanonicalSamples=canonical,
            PreparationMilliseconds=Stopwatch.GetElapsedTime(started).TotalMilliseconds,ComputeNormals=computeNormals};
    }
}

internal sealed record CaveComputeProduct(byte[] Vertices,int VertexCount,double QueueMilliseconds,
    double DispatchMilliseconds,double ReadbackMilliseconds,long TransferBytes,double GpuMilliseconds=double.NaN,
    double DispatchCpuMilliseconds=double.NaN,long DispatchAllocatedBytes=0);

internal sealed record CaveComputeResponse(CaveComputeProduct? Product,string FallbackReason);

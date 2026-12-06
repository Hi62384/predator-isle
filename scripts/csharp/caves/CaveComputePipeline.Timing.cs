using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Caves;

public partial class CaveComputePipeline
{
    // Optional GPU markers share Godot's frame timestamp pool. Two markers
    // per admitted cell remain bounded and are disabled in ordinary play.
    private readonly Dictionary<long,Request> timingRequests=new();
    private ulong lastTimestampFrame=ulong.MaxValue;
    private string TimestampName(Request request,bool start)=>"cave/"+GetInstanceId()+"/"+request.Sequence+(start?"/begin":"/end");
    private void BeginGpuTiming(Request request)
    {
        timingRequests[request.Sequence]=request;
        device!.CaptureTimestamp(TimestampName(request,true));
    }
    private void CollectGpuTimings()
    {
        if(timingRequests.Count==0||device is null)return;
        ulong frame=device.GetCapturedTimestampsFrame();if(frame==lastTimestampFrame)return;lastTimestampFrame=frame;
        string prefix="cave/"+GetInstanceId()+"/";
        uint count=device.GetCapturedTimestampsCount();
        for(uint i=0;i<count;i++)
        {
            string name=device.GetCapturedTimestampName(i);
            if(!name.StartsWith(prefix,StringComparison.Ordinal))continue;
            int split=name.LastIndexOf('/');
            if(split<=prefix.Length||!long.TryParse(name.AsSpan(prefix.Length,split-prefix.Length),out long sequence)||
                !timingRequests.TryGetValue(sequence,out var request))continue;
            ulong time=device.GetCapturedTimestampGpuTime(i);
            if(name.EndsWith("/begin",StringComparison.Ordinal))request.GpuStarted=time;
            else if(request.GpuStarted!=0&&time>=request.GpuStarted)
            {
                // Godot 4.6's Vulkan/D3D12/Metal drivers return nanoseconds.
                // This is distinct from the CPU timestamp API's microseconds.
                request.GpuMilliseconds=(time-request.GpuStarted)/1_000_000.0;
            }
        }
    }
}

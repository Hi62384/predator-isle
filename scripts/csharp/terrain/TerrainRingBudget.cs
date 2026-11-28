using System;

namespace PredatorIsle.Terrain;

/// <summary>Frame-first adaptive scheduling. Numerical quality and collision
/// resolution do not change; only how quickly background jobs are admitted.</summary>
public sealed class TerrainRingBudget
{
    private double averageFrame=1.0/60,pressureTime,healthyTime;
    private readonly int processorLimit;
    public int WorkerAllowance{get;private set;}
    public double UploadMilliseconds{get;private set;}
    public TerrainRingBudget(TerrainRingSettings settings):this(settings,Environment.ProcessorCount){}
    internal TerrainRingBudget(TerrainRingSettings settings,int processors)
    {
        processorLimit=Math.Max(1,processors-2);
        WorkerAllowance=Limit(settings);
        UploadMilliseconds=settings.upload_budget_ms;
    }
    private int Limit(TerrainRingSettings settings)=>settings.adaptive_budgets
        ?Math.Max(1,Math.Min(settings.maximum_workers,processorLimit)):Math.Max(1,settings.maximum_workers);
    public void Observe(double frameSeconds,double previousUploadMilliseconds,TerrainRingSettings settings,bool initialCoverage=false)
    {
        if(!double.IsFinite(frameSeconds)||frameSeconds<=0)return;
        frameSeconds=Math.Min(frameSeconds,.5);
        int limit=Limit(settings);
        if(!settings.adaptive_budgets){WorkerAllowance=limit;UploadMilliseconds=settings.upload_budget_ms;return;}
        int workerFloor=initialCoverage?Math.Min(2,limit):1;
        double weight=1-Math.Exp(-frameSeconds/.5);
        averageFrame+=(frameSeconds-averageFrame)*weight;
        bool pressure=averageFrame>1.0/48||previousUploadMilliseconds>settings.upload_budget_ms*1.5||frameSeconds>.075;
        pressureTime=pressure?pressureTime+frameSeconds:Math.Max(0,pressureTime-frameSeconds);
        healthyTime=!pressure&&averageFrame<1.0/57?healthyTime+frameSeconds:0;
        // Fast attack, slow recovery. Do not spend three seconds stalling before
        // reacting; retain at least one lane so generation always progresses.
        if(pressureTime>=.35||frameSeconds>.12)
        {WorkerAllowance=Math.Max(workerFloor,WorkerAllowance-1);UploadMilliseconds=Math.Max(.25,UploadMilliseconds*.7);pressureTime=0;healthyTime=0;}
        else if(healthyTime>=4)
        {WorkerAllowance=Math.Min(limit,WorkerAllowance+1);UploadMilliseconds=Math.Min(settings.upload_budget_ms,UploadMilliseconds+.15);healthyTime=0;}
        WorkerAllowance=Math.Clamp(WorkerAllowance,workerFloor,limit);
        UploadMilliseconds=Math.Clamp(UploadMilliseconds,.25,Math.Max(.25,settings.upload_budget_ms));
    }
}

using System;

namespace PredatorIsle.Terrain;

/// <summary>Configured throughput is independent of rendering speed.
/// Adaptive GPU backend selection measures numerical job latency separately.
/// A slow graphics frame must not starve either terrain or cave workers.</summary>
public sealed class TerrainRingBudget
{
    public int WorkerAllowance{get;private set;}
    public double UploadMilliseconds{get;private set;}
    public TerrainRingBudget(TerrainRingSettings settings)=>Update(settings);
    private void Update(TerrainRingSettings settings)
    {
        WorkerAllowance=Math.Max(1,settings.maximum_workers);
        UploadMilliseconds=settings.upload_budget_ms;
    }
    public void Observe(double frameSeconds,double previousUploadMilliseconds,TerrainRingSettings settings,bool initialCoverage=false)
        =>Update(settings);
}

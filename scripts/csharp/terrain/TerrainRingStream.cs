using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace PredatorIsle.Terrain;

/// <summary>
/// Numerical ring streaming. The host supplies the shared terrain/cave worker allowance and
/// publishes a complete hidden GPU/collision cut only after its own safety checks succeed.
/// </summary>
public sealed class TerrainRingStream : IDisposable
{
    private const int PriorityLayerCount=3;
    private const int FlightBackdropResolution=12;
    private readonly record struct Key(TerrainRingLayout.Patch Patch,int Resolution,long SourceRevision);
    private sealed class BuildProgress
    {
        public string Stage="queued";
        public readonly Dictionary<string,double> Milliseconds=new();
        public readonly Dictionary<string,long> Allocations=new();
        private ulong start;
        private long allocationStart;
        private long stageAllocationStart;
        public long AllocatedBytes;
        public long CanonicalEvaluations;
        public long GpuSampleHits;
        public int GpuSamples;
        public bool GpuRejected;
        public bool ReusedNumericalProducts;
        public double GpuPreparationMilliseconds;
        public double GpuMaximumHeightError;
        public Vector3[] GroundFaces=Array.Empty<Vector3>();
        public bool GroundFacesCaptured;
        public void CaptureGroundFaces(Vector3[] faces){GroundFaces=faces;GroundFacesCaptured=true;}
        public double PhysicsMainAssignmentMilliseconds;
        public ConcavePolygonShape3D? UnpublishedShape;
        public TerrainPhysicsPreparation? PhysicsPreparation;
        public void Mark(string next)
        {
            ulong now=Time.GetTicksUsec();long allocated=GC.GetAllocatedBytesForCurrentThread();
            if(start!=0)
            {
                Milliseconds[Stage]=Milliseconds.GetValueOrDefault(Stage)+(now-start)/1000.0;
                Allocations[Stage]=Allocations.GetValueOrDefault(Stage)+allocated-stageAllocationStart;
            }
            else allocationStart=allocated;
            start=now;stageAllocationStart=allocated;Volatile.Write(ref Stage,next);
        }
        public void Finish(){Mark("complete");AllocatedBytes=GC.GetAllocatedBytesForCurrentThread()-allocationStart;}
    }
    private readonly Dictionary<string,double> stageMilliseconds=new();
    private readonly Dictionary<string,long> stageAllocations=new();
    private long allocatedWorkerBytes,completedJobs,gpuSamples,gpuSampleHits,gpuRejected,reusedNumericalProducts;
    private double gpuPreparationMilliseconds,gpuMaximumHeightError,physicsMainAssignmentMilliseconds;
    private double workerRegistrationMilliseconds,builderSetupMilliseconds;
    private readonly Queue<double> completionLatencyMilliseconds=new();
    private readonly List<TerrainPhysicsPreparation> physicsPreparations=new();
    public Godot.Collections.Dictionary Profile
    {
        get
        {
            var stages=new Godot.Collections.Dictionary();
            foreach(var pair in stageMilliseconds)stages[pair.Key]=pair.Value;
            var allocations=new Godot.Collections.Dictionary();
            foreach(var pair in stageAllocations)allocations[pair.Key]=pair.Value;
            return new Godot.Collections.Dictionary
            {
                ["worker_stage_ms"]=stages,["worker_stage_allocated_bytes"]=allocations,
                ["managed_worker_allocated_bytes"]=allocatedWorkerBytes,
                ["completed_jobs"]=completedJobs,["fresh_surface_builds"]=completedJobs-reusedNumericalProducts,
                ["reused_surface_builds"]=reusedNumericalProducts,["cancelled_jobs"]=CancelledJobs,
                ["gpu_generated_samples"]=gpuSamples,["gpu_sample_cache_hits"]=gpuSampleHits,
                ["gpu_rejected_batches"]=gpuRejected,["gpu_preparation_ms"]=gpuPreparationMilliseconds,
                ["gpu_maximum_checked_height_error"]=gpuMaximumHeightError,
                ["main_worker_registration_ms"]=workerRegistrationMilliseconds,
                ["main_builder_setup_ms"]=builderSetupMilliseconds,
                ["physics_main_assignment_ms"]=physicsMainAssignmentMilliseconds,
                ["physics_native_build_ms"]=physicsPreparations.Sum(p=>p.Milliseconds),
                ["physics_native_builds"]=physicsPreparations.Sum(p=>p.Completed),
                ["physics_native_active"]=physicsPreparations.Count(p=>p.IsPreparing),
                ["physics_preparation_spaces"]=physicsPreparations.Count,
                ["recent_completion_latency_ms"]=completionLatencyMilliseconds.ToArray()
            };
        }
    }
    private sealed record Job(Key Key,TerrainMeshBuilder Builder,CancellationTokenSource Cancellation,Task<TerrainRingMeshGeometry.Data> Task,ulong Started,BuildProgress Progress,bool NativePrepared=false);
    private sealed record Cached(TerrainRingMeshGeometry.Data Data,long Bytes,LinkedListNode<Key> Order);
    private readonly TerrainRingMeshGeometry geometry;
    internal TerrainGpuPreparation? GpuPreparation{get;set;}
    private readonly TerrainRingTransitions.Cache transitionCache=new();
    private TerrainSharedSamples sharedSamples=new();
    private TerrainRingGround.Cache groundCells=new();
    internal long GroundCellCacheHits=>groundCells.Hits;
    internal long GroundCellCacheMisses=>groundCells.Misses;
    internal long GroundCellCacheBytes=>groundCells.Bytes;
    public bool ShareSamples {get;set;}=true;
    public bool GpuGrids{get;set;}
    public bool GenerateShapeRefinement
    {
        get=>geometry.GenerateShapeRefinement;
        set=>geometry.GenerateShapeRefinement=value;
    }
    public long SharedSampleHits=>sharedSamples.Hits;
    public long SharedSampleMisses=>sharedSamples.Misses;
    private long canonicalEvaluations;
    public long CanonicalEvaluations=>canonicalEvaluations;
    private readonly Dictionary<Key,Job> jobs=new();
    private readonly Dictionary<Key,TerrainRingMeshGeometry.Data> ready=new();
    private readonly Dictionary<Key,Cached> cache=new();
    private readonly LinkedList<Key> lru=new();
    private readonly Queue<(long Revision,TerrainMeshBuilder Builder)> idle=new();
    private readonly HashSet<Key> wanted=new();
    private readonly HashSet<Key> prefetch=new();
    private readonly HashSet<Key> prefetched=new();
    public int PrefetchPatches=>prefetch.Count;
    public long PrefetchCompletions{get;private set;}
    public long PrefetchHits{get;private set;}
    public double NearBuildSeconds{get;private set;}=.15;
    private readonly List<Key> pending=new();
    private TerrainRingLayout.Plan? requested,committed;
    private long generation,revision,cacheBytes;
    private long preparedGeneration=-1;
    private TerrainRingTransitions.Result? preparedCut;
    private sealed record Prepared(long Generation,TerrainRingLayout.Plan Plan,TerrainRingTransitions.Result? Cut,bool Complete,TerrainRingMeshGeometry.Data[] Source);
    private Task<Prepared>? preparation;
    private TerrainRingMeshGeometry.Data[] committedSources=Array.Empty<TerrainRingMeshGeometry.Data>(),preparedSources=Array.Empty<TerrainRingMeshGeometry.Data>();
    private long committedSourceRevision=-1;
    private (long Generation,int Ready,int Published,bool AllowLocal,long EntranceVersion)? lastPreparationAttempt;
    public long LocalPublications{get;private set;}
    public bool AllowLocalPublication{get;set;}=true;
    public bool IsNearbyPublished
    {
        get
        {
            if(requested is null||committed is null||committedSourceRevision!=revision)return false;
            int x=(int)Math.Floor(requested.Camera.X/requested.BaseSize),z=(int)Math.Floor(requested.Camera.Y/requested.BaseSize);
            for(int dz=-1;dz<=1;dz++)for(int dx=-1;dx<=1;dx++)if(!committed.Patches.Contains(new TerrainRingLayout.Patch(new Godot.Vector3I(x+dx,z+dz,0),requested.BaseSize,TerrainRingLayout.Mask.None)))return false;
            return true;
        }
    }
    private TerrainRingLayout.Plan? preparedPlan;
    private bool preparedComplete,completeEver;
    private int publishedCount;
    private CancellationTokenSource? preparationCancellation;
    private long preparationGeneration=-1;
    private int resolution;
    private Key KeyFor(TerrainRingLayout.Patch patch)=>new(patch,patch.VisualResolution(resolution),revision);
    private bool disposed;
    public long CacheBudgetBytes{get;set;}=128L*1024*1024;
    public int MaximumWorkers{get;set;}=4;
    public string LastError{get;private set;}="";
    internal readonly long[] RingCacheHits=new long[4],RingCacheMisses=new long[4],RingFreshBuilds=new long[4],RingRemasks=new long[4];
    internal int RingJobs(int level)=>jobs.Keys.Count(k=>k.Patch.Key.Z==level);
    public long CacheHits{get;private set;}
    public long CacheMisses{get;private set;}
    public long CancelledJobs{get;private set;}
    public string LastRetiredWorkerError{get;private set;}="";
    internal bool WantsFlightTile(TerrainRingMeshGeometry.Data data) => wanted.Contains(KeyFor(data.Patch));
    internal TerrainRingMeshGeometry.Data? ReadyFine(Vector2I cell)
    {
        return ReadyFlight(new Vector3I(cell.X,cell.Y,0));
    }
    internal TerrainRingMeshGeometry.Data? ReadyFlight(Vector3I tile)
    {
        if(requested is null)return null;
        var patch=new TerrainRingLayout.Patch(tile,requested.BaseSize*Math.Pow(TerrainRingLayout.Nesting,tile.Z),default);
        var key=KeyFor(patch);
        if(!wanted.Contains(key)&&!flightQueue.Contains(key))return null;
        var data=ready.GetValueOrDefault(key)??flightReady.GetValueOrDefault(key)??cache.GetValueOrDefault(key)?.Data;
        if(data is not null || tile.Z!=2)return data;
        var preview=key with{Resolution=FlightBackdropResolution};
        return flightReady.GetValueOrDefault(preview)??cache.GetValueOrDefault(preview)?.Data;
    }
    private readonly List<Key> flightQueue=new();
    private readonly Dictionary<Key,TerrainRingMeshGeometry.Data> flightReady=new();
    private (Vector2I Cell,long Revision,int Resolution)? flightWindow;
    private bool sprinting;
    internal Vector2I FlightFocus { get; private set; }
    internal void FollowCamera(Vector2 position,bool enabled,Vector2 velocity=default)
    {
        sprinting=enabled && velocity.LengthSquared()>60*60;
        if(!enabled || requested is null)
        {
            flightWindow=null;flightReady.Clear();flightQueue.Clear();return;
        }
        var size=(float)requested.BaseSize;
        var cell=(Vector2I)(position/size).Floor();
        FlightFocus=(Vector2I)((position+(velocity*.55f).LimitLength(size*2))/size).Floor();
        var window=(cell,revision,resolution);
        if(flightWindow==window)return;
        flightWindow=window;
        flightQueue.Clear();
        var velocityLead=(velocity*.7f).LimitLength(size*2.5f);
        var lead = position + velocityLead;
        var nearby = new HashSet<Vector2I>();
        for(int z=-1;z<=1;z++)
        for(int x=-1;x<=1;x++)nearby.Add(cell+new Vector2I(x,z));
        if(sprinting)
        {
            for(int step=1;step<=3;step++)
            {
                var ahead=(Vector2I)((position+velocityLead*(step/3f))/size).Floor();
                // Support the approaching physical footprint before it enters
                // the visible near window, including both sides of the path.
                // A center-only lead left those cells waiting an entire build
                // after they were already drawn by a distant, nonphysical ring.
                for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)nearby.Add(ahead+new Vector2I(x,z));
            }
        }
        foreach(var nextCell in nearby.OrderBy(p=>((Vector2)p*size+Vector2.One*size*.5f).DistanceSquaredTo(lead)))
        {
            var patch=new TerrainRingLayout.Patch(new Vector3I(nextCell.X,nextCell.Y,0),size,default);
            flightQueue.Add(KeyFor(patch));
        }
        for(int radius=0;radius<=1;radius++)
        for(int level=1;level<=Math.Min(2,requested.OuterRings);level++)
        {
            double span=size*Math.Pow(TerrainRingLayout.Nesting,level);
            var middle=(Vector2I)(position/(float)span).Floor();
            for(int z=-radius;z<=radius;z++)
            for(int x=-radius;x<=radius;x++)
            {
                if(Math.Max(Math.Abs(x),Math.Abs(z))!=radius)continue;
                var patch=new TerrainRingLayout.Patch(new Vector3I(middle.X+x,middle.Y+z,level),span,default);
                flightQueue.Add(KeyFor(patch));
            }
        }
        // One cheap coarse tile covers the next stretch when sprinting
        // outside the terrain already published around the camera.
        if(velocity.LengthSquared()>25*25 && resolution>FlightBackdropResolution)
        {
            double span=size*TerrainRingLayout.Nesting*TerrainRingLayout.Nesting;
            var ahead=(Vector2I)((position+(velocity*.65f).LimitLength(size*2))/(float)span).Floor();
            var patch=new TerrainRingLayout.Patch(new Vector3I(ahead.X,ahead.Y,2),span,default);
            double centerX=patch.OriginX+span*.5,centerZ=patch.OriginZ+span*.5;
            if(committed?.Owner(centerX,centerZ) is null)
                flightQueue.Add(new Key(patch,FlightBackdropResolution,revision));
        }
        foreach(var key in flightReady.Keys.ToArray())if(!flightQueue.Contains(key))flightReady.Remove(key);
        if(flightQueue.Any(key=>!FlightFinished(key)&&!jobs.ContainsKey(key)) && jobs.Count>0 &&
            jobs.Values.All(job=>!flightQueue.Contains(job.Key)&&!job.Cancellation.IsCancellationRequested))
        {
            var farthest=jobs.Values.Where(job=>!ReusableJob(job.Key)).MaxBy(job=>DistanceTo(job.Key.Patch,position));
            if(farthest is not null){farthest.Cancellation.Cancel();CancelledJobs++;}
        }
    }
    private static bool SameLattice(Key a,Key b)=>a.Patch.Key==b.Patch.Key && a.Patch.Size==b.Patch.Size &&
        a.Resolution==b.Resolution && a.SourceRevision==b.SourceRevision;
    private bool ReusableJob(Key key)=>key.Patch.Key.Z>0 && wanted.Any(candidate=>SameLattice(candidate,key));
    private bool FlightFinished(Key key)=>flightReady.ContainsKey(key)||ready.ContainsKey(key)||cache.ContainsKey(key);
    private bool LatticeJobPending(Key key)=>jobs.ContainsKey(key)||
        (key.Patch.Key.Z>0&&jobs.Keys.Any(other=>SameLattice(other,key)));
    private static readonly int[] MovingRingOrder={0,1,0,2};
    private int nextPriorityLevel;
    private bool NextBuild(out Key key)
    {
        bool stationaryStartup = !completeEver && requested is not null &&
            (flightWindow is null || flightWindow.Value.Cell == (Vector2I)(requested.Camera/(float)requested.BaseSize).Floor());
        if (stationaryStartup)
        {
            // Reserve one worker for the first fixed-size distant owner.
            if (AllowLocalPublication && CentralReady() && !jobs.Keys.Any(k=>k.Patch.Key.Z==3)
                && !ready.Keys.Any(k=>k.Patch.Key.Z==3))
            {
                int index=pending.FindIndex(k=>wanted.Contains(k) && k.Patch.Key.Z==3 && !jobs.ContainsKey(k));
                if(index>=0){key=pending[index];pending.RemoveAt(index);return true;}
            }
            // Dispatch nearest layers first, but start the next layer whenever a
            // worker is free. Visibility is ordered by the publication code.
            return TryDequeueAvailable(pending,
                candidate=>wanted.Contains(candidate)&&!ready.ContainsKey(candidate),
                candidate=>LatticeJobPending(candidate),out key);
        }
        // Keep one worker on the next fine tile during fast travel; farther
        // rings can use the other workers without exhausting all near capacity.
        if (sprinting && flightQueue.Count>0 && !jobs.Keys.Any(k=>k.Patch.Key.Z==0 && flightQueue.Contains(k)))
        {
            foreach(var nextFine in flightQueue)
            {
                if(nextFine.Patch.Key.Z!=0)break;
                if(FlightFinished(nextFine) || jobs.ContainsKey(nextFine))continue;
                var cell=new Vector2I(nextFine.Patch.Key.X,nextFine.Patch.Key.Y);
                bool unsupported=committed?.Owner((cell.X+.5)*requested!.BaseSize,
                    (cell.Y+.5)*requested.BaseSize)?.Key.Z is not (0 or 1);
                bool footprint=Math.Max(Math.Abs(cell.X-FlightFocus.X),Math.Abs(cell.Y-FlightFocus.Y))<=1 ||
                    flightWindow is {} window&&Math.Max(Math.Abs(cell.X-window.Cell.X),Math.Abs(cell.Y-window.Cell.Y))<=1;
                if(cell!=FlightFocus && cell!=flightWindow?.Cell && !(unsupported&&footprint))continue;
                key=nextFine;
                return true;
            }
        }
        if (EntranceSupport is {} supports)
        {
            int index = pending.FindIndex(k => wanted.Contains(k) && !ready.ContainsKey(k) && !jobs.ContainsKey(k) && supports(k.Patch));
            if (index >= 0)
            {
                key = pending[index];
                pending.RemoveAt(index);
                return true;
            }
        }
        foreach(var preview in flightQueue)
        {
            if(preview.Resolution==resolution || FlightFinished(preview) || LatticeJobPending(preview))continue;
            key=preview;
            return true;
        }
        // Give every near ring a turn even while preview tiles are streaming.
        for (int turn = 0; turn < MovingRingOrder.Length; turn++)
        {
            int level = MovingRingOrder[nextPriorityLevel];
            nextPriorityLevel = (nextPriorityLevel + 1) % MovingRingOrder.Length;
            foreach (var candidate in flightQueue)
            {
                if (candidate.Patch.Key.Z != level || FlightFinished(candidate) || LatticeJobPending(candidate)) continue;
                key = candidate;
                return true;
            }
            int index = pending.FindIndex(candidate => candidate.Patch.Key.Z == level &&
                wanted.Contains(candidate) && !ready.ContainsKey(candidate) && !jobs.ContainsKey(candidate) &&
                !(level>0 && jobs.Keys.Any(job => SameLattice(job, candidate))));
            if (index < 0) continue;
            key = pending[index];
            pending.RemoveAt(index);
            return true;
        }
        return TryDequeueAvailable(pending,candidate=>(wanted.Contains(candidate)||prefetch.Contains(candidate))&&!ready.ContainsKey(candidate),
            candidate=>jobs.ContainsKey(candidate) || (candidate.Patch.Key.Z>0 && jobs.Keys.Any(k=>SameLattice(k,candidate))),out key);
    }
    public int RunningJobs=>jobs.Count+(preparation is not null?1:0);
    internal int NumericalJobs=>ConcurrentPublication?jobs.Count:RunningJobs;
    public int PendingPatches=>pending.Count(key=>wanted.Contains(key));
    internal bool NeedsWorker=>requested is not null&&
        (!IsCoverageComplete||pending.Count>0||flightQueue.Any(key=>!FlightFinished(key)&&!jobs.ContainsKey(key)));
    public int ReadyPatches=>ready.Count;
    public Godot.Collections.Array JobStages{get{var result=new Godot.Collections.Array();foreach(var job in jobs.Values)result.Add(new Godot.Collections.Dictionary{["level"]=job.Key.Patch.Key.Z,["seconds"]=(Time.GetTicksUsec()-job.Started)/1000000.0,["stage"]=Volatile.Read(ref job.Progress.Stage)});return result;}}
    public long ResidentCacheBytes=>cacheBytes;
    public long Generation=>generation;
    internal long FlightProductRevision{get;private set;}
    internal int MaxStartsPerTick{get;set;}=int.MaxValue;
    internal bool ConcurrentPublication{get;set;}
    public TerrainRingLayout.Plan? Requested=>requested;
    public TerrainRingLayout.Plan? Committed=>committed;
    public bool IsCoverageComplete=>requested is not null&&ReferenceEquals(requested,committed)&&committedSourceRevision==revision;
    public bool HasCompletedCoverage=>completeEver;
    public TerrainRingStream(TerrainRingTopology topology,bool filterDistant=true){geometry=new TerrainRingMeshGeometry(topology,filterDistant);}
    public bool Request(TerrainRingLayout.Plan plan,int subdivisions,long sourceRevision)
    {
        ObjectDisposedException.ThrowIf(disposed,this);if(subdivisions<1||subdivisions>256)throw new ArgumentOutOfRangeException(nameof(subdivisions));
        if(requested is not null&&sourceRevision==revision&&subdivisions==resolution&&requested.BaseSize==plan.BaseSize&&requested.Patches.SequenceEqual(plan.Patches)){bool fullyPublished=IsCoverageComplete;requested=plan;if(fullyPublished)committed=plan;return false;}
        FlightProductRevision++;bool newSource=sourceRevision!=revision;if(newSource)prefetch.Clear();requested=plan;revision=sourceRevision;resolution=subdivisions;generation++;preparationCancellation?.Cancel();preparedGeneration=-1;preparedCut=null;preparedPlan=null;publishedCount=0;LastError="";wanted.Clear();pending.Clear();foreach(var patch in plan.Patches)wanted.Add(KeyFor(patch));
        preparedSources=Array.Empty<TerrainRingMeshGeometry.Data>();
        foreach(var job in jobs.Values)if(!wanted.Contains(job.Key)&&!prefetch.Contains(job.Key)&&!flightQueue.Contains(job.Key)&&!ReusableJob(job.Key)&&!job.Cancellation.IsCancellationRequested){job.Cancellation.Cancel();CancelledJobs++;}
        foreach(var key in ready.Keys.ToArray())if(!wanted.Contains(key))
        {
            // Active tiles can outlive their LRU entries. Keep the most recently retired
            // exact products available for a return trip, within the same cache budget.
            if(key.SourceRevision==sourceRevision){Store(key,ready[key]);Trim();}
            ready.Remove(key);
        }
        if(newSource){sharedSamples=new();groundCells=new();foreach(var item in idle)item.Builder.Dispose();idle.Clear();foreach(var key in cache.Keys.Where(k=>k.SourceRevision!=sourceRevision).ToArray())RemoveCache(key);}
        sharedSamples.Protect(plan.Camera.X,plan.Camera.Y,plan.BaseSize*2+2);
        foreach(var key in wanted)
        {
            if(ready.ContainsKey(key)||jobs.TryGetValue(key,out var job)&&!job.Cancellation.IsCancellationRequested)continue;
            if(cache.TryGetValue(key,out var entry)){ready[key]=entry.Data;Touch(entry);CacheHits++;RingCacheHits[Math.Clamp(key.Patch.Key.Z,0,3)]++;if(prefetched.Remove(key))PrefetchHits++;}else{pending.Add(key);CacheMisses++;RingCacheMisses[Math.Clamp(key.Patch.Key.Z,0,3)]++;}
        }
        SortPending();
        if (AllowLocalPublication && committed is not null && pending.Count > 0)
        {
            int nextTier = PriorityTier(pending[0].Patch, plan, committed);
            foreach (var job in jobs.Values)
            {
                if (job.Cancellation.IsCancellationRequested || flightQueue.Contains(job.Key) || ReusableJob(job.Key) ||
                    (wanted.Contains(job.Key) && PriorityTier(job.Key.Patch, plan, committed) <= nextTier))
                    continue;
                job.Cancellation.Cancel();
                CancelledJobs++;
            }
        }
        Trim();
        return true;
    }

    private void SortPending()
    {
        if (requested is not { } plan) return;
        if(pending.Count<2)return;
        var publishedByKey=committed?.Patches.ToDictionary(p=>p.Key);
        var tiers = pending.Distinct().ToDictionary(key => key, Tier);
        var distances = tiers.Keys.ToDictionary(key=>key,key=>Distance(key.Patch,plan));
        pending.Sort((a, b) =>
        {
            int tier = tiers[a].CompareTo(tiers[b]);
            if (tier != 0) return tier;
            if((!completeEver || tiers[a]==0) && a.Patch.Key.Z!=b.Patch.Key.Z)return a.Patch.Key.Z.CompareTo(b.Patch.Key.Z);
            int distance = distances[a].CompareTo(distances[b]);
            if (distance != 0) return distance;
            int level = a.Patch.Key.Z.CompareTo(b.Patch.Key.Z);
            if (level != 0) return level;
            int row = a.Patch.Key.Y.CompareTo(b.Patch.Key.Y);
            return row != 0 ? row : a.Patch.Key.X.CompareTo(b.Patch.Key.X);
        });

        int Tier(Key key)
        {
            if(!wanted.Contains(key))return 3;
            if(key.Patch.Key.Z<PriorityLayerCount)return 0;
            if(publishedByKey is not null&&publishedByKey.TryGetValue(key.Patch.Key,out var prior)&&
                (prior.Hole.Empty||prior.Hole==key.Patch.Hole))return 2;
            return PriorityTier(key.Patch,plan,committed);
        }
    }

    internal static int PriorityTier(TerrainRingLayout.Patch patch, TerrainRingLayout.Plan desired,
        TerrainRingLayout.Plan? published)
    {
        if (patch.Key.Z < PriorityLayerCount) return 0;
        if (published is null) return 1;
        foreach (var local in patch.OwnedRegions())
        {
            var region = new Rect2(local.Position + new Vector2((float)patch.OriginX, (float)patch.OriginZ), local.Size);
            double uncovered = (double)region.Size.X * region.Size.Y;
            foreach (var owner in published.Patches)
            {
                if (owner.OriginX >= region.End.X || owner.OriginX + owner.Size <= region.Position.X ||
                    owner.OriginZ >= region.End.Y || owner.OriginZ + owner.Size <= region.Position.Y)
                    continue;
                foreach (var owned in owner.OwnedRegions())
                {
                    var intersection = region.Intersection(new Rect2(
                        owned.Position + new Vector2((float)owner.OriginX, (float)owner.OriginZ), owned.Size));
                    uncovered -= (double)intersection.Size.X * intersection.Size.Y;
                }
                if (uncovered <= .01) break;
            }
            if (uncovered > .01) return 1;
        }
        return 2;
    }

    private static double Distance(TerrainRingLayout.Patch patch, TerrainRingLayout.Plan plan)
    {
        return plan.CollisionInterests.Length == 0
            ? DistanceTo(patch, plan.Camera)
            : plan.CollisionInterests.Min(point => DistanceTo(patch, point));
    }

    private static double DistanceTo(TerrainRingLayout.Patch patch, Vector2 focus)
    {
        if(patch.Hole.Empty)
        {
            double dx=Math.Max(0,Math.Max(patch.OriginX-focus.X,focus.X-patch.OriginX-patch.Size));
            double dz=Math.Max(0,Math.Max(patch.OriginZ-focus.Y,focus.Y-patch.OriginZ-patch.Size));
            return dx*dx+dz*dz;
        }
        double nearest = double.PositiveInfinity;
        foreach (var region in patch.OwnedRegions())
        {
            double dx = Math.Max(0, Math.Max(patch.OriginX + region.Position.X - focus.X, focus.X - patch.OriginX - region.End.X));
            double dz = Math.Max(0, Math.Max(patch.OriginZ + region.Position.Y - focus.Y, focus.Y - patch.OriginZ - region.End.Y));
            nearest = Math.Min(nearest, dx * dx + dz * dz);
        }
        return nearest;
    }

    /// <summary>Bounded incoming rows; speculative work uses only spare terrain slots after current requests.</summary>
    public void Prefetch(Vector2 focus,Vector2 velocity)
    {
        if(!completeEver||requested is null||CacheBudgetBytes<=0)return;
        var candidates=TerrainPrefetch.Select(focus,velocity,NearBuildSeconds,requested.BaseSize);
        prefetch.Clear();foreach(var patch in candidates){var key=KeyFor(patch);if(!wanted.Contains(key))prefetch.Add(key);}
        pending.RemoveAll(key=>!wanted.Contains(key));
        foreach(var job in jobs.Values)if(!wanted.Contains(job.Key)&&!prefetch.Contains(job.Key)&&!flightQueue.Contains(job.Key)&&!ReusableJob(job.Key)&&!job.Cancellation.IsCancellationRequested){job.Cancellation.Cancel();CancelledJobs++;}
        foreach(var key in prefetch)if(!cache.ContainsKey(key)&&!jobs.ContainsKey(key))pending.Add(key);
    }
    // An in-flight cancelled job may still own a key. Examine the bounded queue
    // rather than blocking runnable work behind that key.
    internal static bool TryDequeueAvailable<T>(List<T> queue,Func<T,bool> eligible,Func<T,bool> busy,out T item)
    {
        for(int index=0;index<queue.Count;)
        {
            T candidate=queue[index];
            if(!eligible(candidate)){queue.RemoveAt(index);continue;}
            if(busy(candidate)){index++;continue;}
            queue.RemoveAt(index);
            item=candidate;
            return true;
        }
        item=default!;return false;
    }
    public void Tick(int availableSharedWorkers,Func<TerrainMeshBuilder> createBuilder)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(IsCoverageComplete&&jobs.Count==0&&pending.Count==0&&preparation is null&&flightQueue.Count==0){Trim();return;}
        ulong registrationStart=Time.GetTicksUsec();
        TerrainWorkerScripts.Prepare();
        workerRegistrationMilliseconds+=(Time.GetTicksUsec()-registrationStart)/1000.0;
        foreach(var job in jobs.Values.ToArray())
        {
            if(!job.Task.IsCompleted)continue;
            bool continuing=false;
            try
            {
                var data=job.Task.GetAwaiter().GetResult();
                job.Cancellation.Token.ThrowIfCancellationRequested();
                if(!job.NativePrepared&&BeginPhysicsPreparation(job,data))
                {continuing=true;continue;}
                completedJobs++;
                if(job.Progress.ReusedNumericalProducts){reusedNumericalProducts++;RingRemasks[Math.Clamp(job.Key.Patch.Key.Z,0,3)]++;}
                else RingFreshBuilds[Math.Clamp(job.Key.Patch.Key.Z,0,3)]++;
                double latency=(Time.GetTicksUsec()-job.Started)/1000.0;
                if(completionLatencyMilliseconds.Count==256)completionLatencyMilliseconds.Dequeue();
                completionLatencyMilliseconds.Enqueue(latency);
                if(job.Key.Patch.Key.Z==0)NearBuildSeconds=NearBuildSeconds*.8+Math.Clamp(latency/1000,.001,2)*.2;
                canonicalEvaluations+=job.Progress.CanonicalEvaluations;allocatedWorkerBytes+=job.Progress.AllocatedBytes;
                gpuSamples+=job.Progress.GpuSamples;gpuSampleHits+=job.Progress.GpuSampleHits;
                if(job.Progress.GpuRejected)gpuRejected++;
                gpuPreparationMilliseconds+=job.Progress.GpuPreparationMilliseconds;
                gpuMaximumHeightError=Math.Max(gpuMaximumHeightError,job.Progress.GpuMaximumHeightError);
                physicsMainAssignmentMilliseconds+=job.Progress.PhysicsMainAssignmentMilliseconds;
                foreach(var pair in job.Progress.Milliseconds)stageMilliseconds[pair.Key]=stageMilliseconds.GetValueOrDefault(pair.Key)+pair.Value;
                foreach(var pair in job.Progress.Allocations)stageAllocations[pair.Key]=stageAllocations.GetValueOrDefault(pair.Key)+pair.Value;
                if(job.Key.SourceRevision==revision)
                {
                    Store(job.Key,data);if(job.Key.Patch.Key.Z<=2)FlightProductRevision++;
                    if(flightQueue.Contains(job.Key))flightReady[job.Key]=data;
                    if(wanted.Contains(job.Key))ready[job.Key]=data;
                    else{PrefetchCompletions++;if(cache.ContainsKey(job.Key))prefetched.Add(job.Key);}
                    // A ready/cache record owns the shape only after admission.
                    // Cancelled, stale or over-budget speculative results must
                    // release their newly allocated native resource immediately.
                    if(ready.ContainsKey(job.Key)||flightReady.ContainsKey(job.Key)||cache.ContainsKey(job.Key))
                        job.Progress.UnpublishedShape=null;
                }
            }
            catch(OperationCanceledException){if(wanted.Contains(job.Key)&&!pending.Contains(job.Key)){pending.Add(job.Key);SortPending();}}
            catch(Exception error){if(wanted.Contains(job.Key))LastError=error.ToString();else LastRetiredWorkerError=error.ToString();}
            finally
            {
                if(!continuing)
                {
                    job.Progress.UnpublishedShape?.Dispose();job.Progress.UnpublishedShape=null;
                    job.Progress.PhysicsPreparation=null;
                    jobs.Remove(job.Key);job.Cancellation.Dispose();
                    if(job.Key.SourceRevision==revision&&idle.Count<Math.Max(Math.Max(availableSharedWorkers,MaximumWorkers),1))idle.Enqueue((revision,job.Builder));
                    else job.Builder.Dispose();
                }
            }
        }
        if(preparation is not null&&preparation.IsCompleted)
        {
            try{var result=preparation.GetAwaiter().GetResult();if(result.Generation==generation&&result.Cut is not null){preparedCut=result.Cut;preparedGeneration=result.Generation;preparedPlan=result.Plan;preparedComplete=result.Complete;preparedSources=result.Source;}}
            catch(OperationCanceledException){}
            catch(Exception error){if(preparationGeneration==generation)LastError=error.ToString();else LastRetiredWorkerError=error.ToString();}
            finally{preparation=null;preparationCancellation?.Dispose();preparationCancellation=null;preparationGeneration=-1;}
        }
        Trim();if(LastError.Length>0)return;int allowance=Math.Max(0,Math.Min(MaximumWorkers,availableSharedWorkers));
        TryStartPreparation(allowance);
        // Near terrain changes priority, not numerical concurrency. Live
        // multi-worker streams can stitch on a separate publication lane.
        int startedJobs=0;
        while((ConcurrentPublication?jobs.Count:RunningJobs)<allowance && startedJobs<MaxStartsPerTick && NextBuild(out var key))
        {
            startedJobs++;
            TerrainMeshBuilder builder;ulong builderStart=Time.GetTicksUsec();
            try{builder=idle.Count>0?idle.Dequeue().Builder:createBuilder();}
            catch(Exception error){LastError=error.ToString();pending.Insert(0,key);return;}
            finally{builderSetupMilliseconds+=(Time.GetTicksUsec()-builderStart)/1000.0;}
            var cancellation=new CancellationTokenSource();var token=cancellation.Token;
            var progress=new BuildProgress();TerrainSharedSamples? samples=ShareSamples&&key.Patch.Key.Z<=1?sharedSamples:null;ulong started=Time.GetTicksUsec();var sameTile=key.Patch.Key.Z>0
                ? ready.FirstOrDefault(pair=>SameLattice(pair.Key,key)).Value
                    ??flightReady.FirstOrDefault(pair=>SameLattice(pair.Key,key)).Value
                    ??cache.FirstOrDefault(pair=>SameLattice(pair.Key,key)).Value?.Data : null;
            // Committed products are already resident even if their LRU entry
            // was evicted. Every ring uses the same vertex lattice for all
            // ownership masks; changing a hole never needs new field samples.
            if(sameTile is null&&key.Patch.Key.Z>0&&committedSourceRevision==key.SourceRevision)
                sameTile=committedSources.FirstOrDefault(data=>data.Patch.Key==key.Patch.Key&&
                    data.Patch.Size==key.Patch.Size&&data.Topology.Denominator==key.Resolution*TerrainRingLayout.Nesting);
            TerrainRingMeshGeometry.Data? sameWorldTile=null;
            if(sameTile is null&&key.Patch.Key.Z==3)
            {
                bool Matches(Key other)=>other.SourceRevision==key.SourceRevision&&other.Patch.Key==key.Patch.Key&&other.Patch.Size==key.Patch.Size;
                sameWorldTile=ready.FirstOrDefault(pair=>Matches(pair.Key)&&pair.Value.Sidecars is not null).Value
                    ??cache.FirstOrDefault(pair=>Matches(pair.Key)&&pair.Value.Data.Sidecars is not null).Value?.Data;
                if(sameWorldTile is null&&committedSourceRevision==key.SourceRevision)
                    sameWorldTile=committedSources.FirstOrDefault(data=>data.Patch.Key==key.Patch.Key&&data.Patch.Size==key.Patch.Size&&data.Sidecars is not null);
            }
            bool prepareFlightWater=key.Patch.Key.Z<=2 && key.Patch.Hole.Empty;
            bool backdrop=key.Resolution!=key.Patch.VisualResolution(resolution);
            var gpuPreparation=sameTile is null&&!backdrop?GpuPreparation:null;
            var groundCache=groundCells;
            bool prepareNativePhysics=TerrainPhysicsPreparation.IsSupported;
            try
            {
                var task=Task.Run(async ()=>
                {
                    long evaluations=builder._native_height.CanonicalEvaluations,hits=builder._native_grass.GpuSampleHits;
                    using var attempt=gpuPreparation?.Begin(builder,key.Patch,key.Resolution,key.SourceRevision);
                    TerrainBiomeNoiseCache? biomeNoise=null;
                    Godot.Collections.Array? prebuiltGround=null;
                    try
                    {
                    if(gpuPreparation is not null&&attempt is {UseGpu:true})
                    {
                        // The shared collision-cell cache contains only CPU-canonical samples.
                        // GPU approximations are limited to the visual/feature products.
                        if(key.Patch.LocalGround)
                            prebuiltGround=TerrainRingMeshGeometry.BuildLocalGround(builder,key.Patch,groundCache,()=>token.IsCancellationRequested);
                        Volatile.Write(ref progress.Stage,"GPU heightmap");ulong gpuStart=Time.GetTicksUsec();
                        var result=await gpuPreparation.PrepareAsync(builder,key.Patch,key.Resolution,token).ConfigureAwait(false);
                        biomeNoise=await gpuPreparation.PrepareBiomeNoiseAsync(builder,key.Patch,key.Resolution,token).ConfigureAwait(false);
                        progress.GpuPreparationMilliseconds=(Time.GetTicksUsec()-gpuStart)/1000.0;
                        progress.GpuSamples=result.Samples;progress.GpuRejected=result.Rejected;progress.GpuMaximumHeightError=result.MaximumHeightError;
                        if(result.Samples>0||biomeNoise is {Count:>0})
                        {builder._native_height.ClearSampleCaches();geometry.InvalidateHeightFilter(builder);}
                        // Never populate the shared exact CPU cache with GPU approximations.
                        samples=null;
                    }
                    token.ThrowIfCancellationRequested();
                    // Allocation measurement begins after the await, on the same thread
                    // that performs the numerical build; thread-local counters cannot span awaits.
                    using var biomeScope=biomeNoise?.Activate();
                    var data=geometry.Build(builder,key.Patch,key.Resolution,()=>token.IsCancellationRequested,progress.Mark,samples,sameTile,surfaceOnly:backdrop,sameWorldTile:sameWorldTile,groundCache:groundCache,prebuiltGround:prebuiltGround,captureGroundFaces:progress.CaptureGroundFaces);
                    if(!backdrop&&data.AuthoritativeGround.Count>0&&data.PreparedGroundShape is null)
                    {
                        progress.Mark("physics faces");
                        // Geometry already owns the exact expanded triangles.
                        // Keep that temporary array through native preparation
                        // instead of copying it back out of the packed payload.
                        var faces=progress.GroundFacesCaptured?progress.GroundFaces:data.Collision["ground_faces"].AsVector3Array();
                        if(prepareNativePhysics)progress.GroundFaces=faces;
                        else if(faces.Length>0)
                        {
                            // Preserve the established exact-shape path on
                            // engines/thread modes without safe private queries.
                            token.ThrowIfCancellationRequested();
                            var shape=TerrainCollision.CreateRingGroundShape(faces);
                            progress.UnpublishedShape=shape;
                            long bytes=faces.LongLength*48+4096;
                            data=data with{PreparedGroundShape=shape,PreparedGroundShapeBytes=bytes,
                                AdditionalBytes=data.AdditionalBytes+bytes};
                            progress.GroundFaces=Array.Empty<Vector3>();
                        }
                    }
                    progress.ReusedNumericalProducts=sameTile?.Products is not null&&ReferenceEquals(data.Products,sameTile.Products);
                    if(prepareFlightWater)
                    {
                        var water=TerrainRingWater.Build(data,data.WaterLevel,data.BeachesEnabled,data.WaterEnabled);
                        data=data with{LocalWater=water,AdditionalBytes=data.AdditionalBytes+TerrainPayloadMemory.Estimate(water)};
                    }
                    progress.CanonicalEvaluations=builder._native_height.CanonicalEvaluations-evaluations;
                    progress.GpuSampleHits=builder._native_grass.GpuSampleHits-hits;progress.Finish();attempt?.Complete();return data;
                    }
                    finally
                    {
                        if(attempt is {UseGpu:true})
                        {
                            // Purge derived heights too: the next job may use
                            // the authoritative CPU path or shared CPU cache.
                            builder._native_grass.DiscardGpuSamples();
                            builder._native_height.ClearSampleCaches();
                            geometry.InvalidateHeightFilter(builder);
                        }
                    }
                },token);
                jobs[key]=new Job(key,builder,cancellation,task,started,progress);
            }
            catch(Exception error){builder.Dispose();cancellation.Dispose();LastError=error.ToString();pending.Insert(0,key);return;}
        }
        TryStartPreparation(allowance);
    }

    private bool BeginPhysicsPreparation(Job job,TerrainRingMeshGeometry.Data data)
    {
        var faces=job.Progress.GroundFaces;
        if(data.PreparedGroundShape is not null||faces.Length==0)return false;
        ulong began=Time.GetTicksUsec();
        // A private space is exclusively leased to one existing worker slot.
        // Independent native BVHs must not serialize behind a global lock, but
        // their concurrency and resident spaces stay within the stream's jobs.
        var service=physicsPreparations.FirstOrDefault(candidate=>
            !jobs.Values.Any(active=>ReferenceEquals(active.Progress.PhysicsPreparation,candidate)));
        if(service is null){service=new TerrainPhysicsPreparation();physicsPreparations.Add(service);}
        job.Progress.PhysicsPreparation=service;
        var shape=TerrainCollision.CreateRingGroundShape(faces);
        try{TerrainPhysicsPreparation.InitializeShape(shape);}
        catch{shape.Dispose();throw;}
        job.Progress.UnpublishedShape=shape;
        job.Progress.PhysicsMainAssignmentMilliseconds=(Time.GetTicksUsec()-began)/1000.0;
        long shapeBytes=faces.LongLength*48+4096;
        job.Progress.GroundFaces=Array.Empty<Vector3>();
        Volatile.Write(ref job.Progress.Stage,"native collision preparation");
        var token=job.Cancellation.Token;
        // Deliberately do not pass token to Task.Run: the body must execute its
        // cleanup even if the request is cancelled before scheduling begins.
        var task=Task.Run(()=>
        {
            ulong start=Time.GetTicksUsec();long allocation=GC.GetAllocatedBytesForCurrentThread();
            try
            {
                service.Prepare(shape,token);
                return data with{PreparedGroundShape=shape,PreparedGroundShapeBytes=shapeBytes,
                    AdditionalBytes=data.AdditionalBytes+shapeBytes};
            }
            catch{shape.Dispose();job.Progress.UnpublishedShape=null;throw;}
            finally
            {
                job.Progress.Milliseconds["native collision preparation"]=(Time.GetTicksUsec()-start)/1000.0;
                long allocated=GC.GetAllocatedBytesForCurrentThread()-allocation;
                job.Progress.AllocatedBytes+=allocated;
                job.Progress.Allocations["native collision preparation"]=allocated;
                Volatile.Write(ref job.Progress.Stage,"complete");
            }
        });
        jobs[job.Key]=job with{Task=task,NativePrepared=true};
        return true;
    }

    internal Func<TerrainRingLayout.Patch,bool>? EntranceSupport { get; set; }
    internal long EntranceSupportVersion{get;set;}
    private void TryStartPreparation(int allowance)
    {
        if(preparation is not null||preparedCut is not null||requested is null||IsCoverageComplete||allowance<=0)return;
        int available=ready.Count;
        bool complete=available==wanted.Count,startup=!completeEver&&(committed is null||(committedSourceRevision==revision && committed.Patches.All(p=>wanted.Contains(KeyFor(p))))||!AllowLocalPublication||committedSourceRevision!=revision||requested.BaseSize!=committed.BaseSize);
        // A cache hit for the whole request still publishes nearby replacements first.
        bool local=AllowLocalPublication&&!startup&&committed is not null&&committedSourceRevision==revision&&requested.BaseSize==committed.BaseSize;
        if(!complete&&!local&&(!startup||available<=publishedCount||!CentralReady()))return;
        // Let a ready nearby grid reach publication even when distant jobs occupy
        // the worker slots. Other stitching stays within the normal budget.
        // Once all requested meshes are ready, speculative workers must not delay their swap.
        if(RunningJobs>=allowance&&(!ConcurrentPublication||!complete&&!local&&!startup))return;
        var stamp=(generation,available,publishedCount,AllowLocalPublication,EntranceSupportVersion);
        if(lastPreparationAttempt==stamp)return;
        lastPreparationAttempt=stamp;
        {
            var ordered = requested.Patches;
            // A slow tile must not hold up completed neighbors on the same ring.
            var candidates = ordered.AsEnumerable();
            if (startup && AllowLocalPublication)
            {
                var visible = committed?.Patches.ToHashSet();
                int firstMissingLevel = ordered.Where(p => visible?.Contains(p)!=true)
                    .Select(p => p.Key.Z).DefaultIfEmpty(int.MaxValue).Min();
                // Do not restitch the whole horizon for each individual far tile.
                // Nearby and entrance publications remain immediately eligible.
                if(firstMissingLevel==3&&!complete&&available-publishedCount<12)return;
                int lastLevel=firstMissingLevel;
                if (firstMissingLevel is >=2 and <=3)
                {
                    // Publish ready distant owners with the final middle-ring batch.
                    bool thirdReady=ordered.Where(p=>p.Key.Z==2).All(IsReady);
                    if(thirdReady)
                    {
                        if(ordered.Any(p=>p.Key.Z==3) && !ordered.Any(p=>p.Key.Z==3 && IsReady(p)))
                            return;
                        lastLevel=3;
                    }
                    else lastLevel=2;
                }
                candidates = ordered.Where(p => p.Key.Z <= lastLevel);
                if(ordered.Any(p=>p.Key.Z>lastLevel))complete=false;
                if (EntranceSupport is {} support && ordered.Any(p => support(p) && !ready.ContainsKey(KeyFor(p))))
                    candidates = candidates.Where(p => !support(p));
            }
            var source=candidates.Select(p=>KeyFor(p)).Where(key=>ready.ContainsKey(key)).Select(key=>ready[key]).ToArray();if(startup && !complete && source.Length<=publishedCount)return;var plan=complete?requested:requested with{Patches=source.Select(data=>data.Patch).ToArray(),Residency=committed?.Residency};var desired=requested;var prior=committed;var originals=committedSources;long requestedGeneration=generation;preparationGeneration=generation;preparationCancellation=new CancellationTokenSource();var token=preparationCancellation.Token;
            var entranceGroup = local && EntranceSupport is {} includes ? ordered.Where(includes).ToHashSet() : null;
            preparation=Task.Run(()=>
            {
                if(local)
                {
                    var next=source.ToDictionary(d=>d.Patch);
                    var retained=prior!.Patches.ToHashSet();
                    // Rank only changed ready owners. Keep all requested owners
                    // in the closure so unready dependencies still block a swap.
                    var ranked=ordered.Where(p=>!retained.Contains(p)&&next.ContainsKey(p))
                        .OrderBy(p=>PriorityTier(p,desired,prior)).ThenBy(p=>Math.Min(p.Key.Z,PriorityLayerCount))
                        .ThenBy(p=>Distance(p,desired)).ThenBy(p=>p.Key.Z)
                        .Concat(ordered.Where(p=>retained.Contains(p)||!next.ContainsKey(p))).ToArray();
                    var readyPatches=next.Keys.ToHashSet();
                    var patches=TerrainLocalPublication.Select(prior.Patches,ranked,readyPatches,()=>token.IsCancellationRequested,1,entranceGroup);
                    if(patches is null && !complete)
                        return new Prepared(requestedGeneration,plan,null,false,Array.Empty<TerrainRingMeshGeometry.Data>());
                    if(patches is not null && (!complete || !readyPatches.SetEquals(patches)))
                    {
                        var old=originals.ToDictionary(d=>d.Patch);
                        source=patches.Select(p=>next.TryGetValue(p,out var data)?data:old[p]).ToArray();
                        plan=prior with{Patches=patches,Camera=desired.Camera,CollisionInterests=desired.CollisionInterests};
                        complete=false;
                    }
                }
                var cut=TerrainRingTransitions.Stitch(plan,source,()=>token.IsCancellationRequested,transitionCache,GpuGrids);return new Prepared(requestedGeneration,plan,cut,complete,source);
            },token);
        }
    }
    private bool IsReady(TerrainRingLayout.Patch patch) => ready.ContainsKey(KeyFor(patch));
    private bool CentralReady()
    {
        if (requested?.Owner(requested.Camera.X, requested.Camera.Y) is not { } center) return false;
        return ready.ContainsKey(KeyFor(center));
    }
    public bool TryPrepare(out long preparedGeneration,out TerrainRingTransitions.Result? cut)
    {
        preparedGeneration=generation;cut=null;if(requested is null||IsCoverageComplete||LastError.Length>0)return false;
        if(this.preparedGeneration==generation&&preparedCut is not null){cut=preparedCut;return true;}
        return false;
    }
    public bool IsCurrent(long preparedGeneration)=>!disposed&&preparedGeneration==generation;
    public void RejectPrepared(long preparedGeneration,Exception error)
    {
        if(!IsCurrent(preparedGeneration))return;LastError=error.ToString();preparedCut=null;preparedPlan=null;preparedSources=Array.Empty<TerrainRingMeshGeometry.Data>();this.preparedGeneration=-1;
    }
    public bool Acknowledge(long preparedGeneration)
    {
        if(!IsCurrent(preparedGeneration)||this.preparedGeneration!=preparedGeneration||preparedCut is null||preparedPlan is null||requested is null)return false;if(completeEver&&!preparedComplete)LocalPublications++;committed=preparedComplete?requested:preparedPlan;committedSources=preparedSources;committedSourceRevision=revision;lastPreparationAttempt=null;preparedSources=Array.Empty<TerrainRingMeshGeometry.Data>();completeEver|=preparedComplete;publishedCount=preparedCut.Meshes.Length;preparedCut=null;preparedPlan=null;this.preparedGeneration=-1;return true;
    }
    private void Store(Key key,TerrainRingMeshGeometry.Data data)
    {
        if(cache.TryGetValue(key,out var prior)){Touch(prior);return;}long bytes=Estimate(data);if(bytes>Math.Max(CacheBudgetBytes,0))return;var node=lru.AddLast(key);cache[key]=new Cached(data,bytes,node);cacheBytes+=bytes;
    }
    private static long Estimate(TerrainRingMeshGeometry.Data data)
    {
        // This builder always emits position, normal, color, two UVs and four RGBA float controls.
        // Use the owned layout lengths instead of copying packed arrays just to count their bytes.
        return data.ExtensionData.LongLength+data.AlienFlow.LongLength+data.AdditionalBytes+256+(long)data.Topology.VertexCount*120+(long)data.Topology.Indices.Length*sizeof(int);
    }
    private void Touch(Cached entry){lru.Remove(entry.Order);lru.AddLast(entry.Order);}
    private void RemoveCache(Key key){if(!cache.Remove(key,out var entry))return;prefetched.Remove(key);lru.Remove(entry.Order);cacheBytes-=entry.Bytes;}
    private void Trim(){while(cacheBytes>Math.Max(CacheBudgetBytes-(ShareSamples?TerrainSharedSamples.BudgetBytes:0)-groundCells.Bytes,0)&&lru.First is not null)RemoveCache(lru.First.Value);}
    public void Dispose()
    {
        if(disposed)return;
        disposed=true;
        preparationCancellation?.Cancel();
        foreach(var job in jobs.Values)job.Cancellation.Cancel();
        foreach(var job in jobs.Values)
        {
            try{job.Task.GetAwaiter().GetResult();}
            catch(OperationCanceledException){}
            catch(Exception error){LastError=error.ToString();}
            finally
            {
                job.Progress.UnpublishedShape?.Dispose();job.Progress.UnpublishedShape=null;
                job.Cancellation.Dispose();job.Builder.Dispose();
            }
        }
        jobs.Clear();
        if(preparation is not null)
        {
            try{preparation.GetAwaiter().GetResult();}
            catch(OperationCanceledException){}
            catch(Exception error){LastError=error.ToString();}
            preparation=null;
        }
        preparationCancellation?.Dispose();preparationCancellation=null;
        foreach(var service in physicsPreparations)service.Dispose();
        physicsPreparations.Clear();
        foreach(var entry in idle)entry.Builder.Dispose();
        idle.Clear();ready.Clear();cache.Clear();lru.Clear();wanted.Clear();
        prefetch.Clear();prefetched.Clear();pending.Clear();transitionCache.Clear();
        // Flight products own prepared native shapes too. A disposed stream
        // must not retain the last speculative window until the host is GC'd.
        flightReady.Clear();flightQueue.Clear();flightWindow=null;
        committedSources=preparedSources=Array.Empty<TerrainRingMeshGeometry.Data>();
        preparedCut=null;committed=preparedPlan=requested=null;cacheBytes=0;
    }
}

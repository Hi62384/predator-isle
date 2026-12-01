using Godot;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using PredatorIsle.Biomes;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Terrain;

/// <summary>Small ring meshes from the canonical field, retaining every existing terrain material bank.</summary>
public sealed class TerrainRingMeshGeometry
{
    public sealed record Data(TerrainRingLayout.Patch Patch,TerrainRingTopology.Grid Topology,A Arrays,byte[] ExtensionData,int ExtensionRows,int ExtensionMask,int BadlandsSlot,byte[] AlienFlow,int AlienFlowRows)
    {
        private A? materializedArrays=Arrays;
        public A Arrays{get=>materializedArrays??=Products!.ToArrays(Topology);init=>materializedArrays=value;}
        public TerrainVertexProducts? Products{get;init;}
        public bool CpuArraysMaterialized=>materializedArrays is not null;
        // One identity covers all immutable products, including material-only and collision changes.
        private static long nextRevision;
        public long ProductRevision{get;init;}=NewRevision();
        internal static long NewRevision()=>System.Threading.Interlocked.Increment(ref nextRevision);
        public TerrainGpuGridPage? GpuPage{get;init;}
        public bool HasMountain{get;init;}
        internal TerrainRingSidecars? Sidecars{get;init;}
        public A Structures{get;init;}=new();
        public D Features{get;init;}=new();
        public D StructureFlow{get;init;}=new();
        public long AdditionalBytes{get;init;}
        public bool WaterEnabled{get;init;}
        public bool BeachesEnabled{get;init;}
        public double WaterLevel{get;init;}
        public D Collision{get;init;}=new();
        internal long GroundRevision{get;init;}=NewRevision();
        internal ConcavePolygonShape3D? PreparedGroundShape{get;init;}
        internal long PreparedGroundShapeBytes{get;init;}
        internal bool HasStructureCollision{get;init;}
        // A fixed one-metre CPU grid, independent of the client's visual profile and edge morphs.
        public A AuthoritativeGround{get;init;}=new();
        public A LocalWater{get;init;}=new();
        public string GeometryFingerprint{get;init;}="";
        public Rect2[] RefinementRegions{get;init;}=Array.Empty<Rect2>();
    }
    private readonly TerrainRingTopology topology;
    private readonly bool filterDistant;
    // Source-agnostic geometry probes can add 180 expensive canonical biome
    // samples per middle ring, even when the user explicitly disables
    // refinement. Do not execute those probes in that configuration.
    internal bool GenerateShapeRefinement {get;set;}=true;
    private static readonly double[] SupportSteps=CreateSupportSteps();
    private static double[] CreateSupportSteps()
    {
        // All visual quality bands participate in the same deterministic
        // structure foundation. Ownership or graphics changes cannot move roots.
        var steps=new SortedSet<double>{1};
        for(int level=0;level<4;level++)
        foreach(int baseResolution in new[]{16,32,64})
        foreach(int divisor in level==3?new[]{1,2,4}:new[]{1})
        {
            int size=TerrainRingResidency.Size(level);
            var patch=new TerrainRingLayout.Patch(new Vector3I(0,0,level),size,TerrainRingLayout.Mask.None){DetailDivisor=divisor};
            steps.Add(size/(double)patch.VisualResolution(baseResolution));
        }
        return steps.ToArray();
    }
    private readonly ConditionalWeakTable<TerrainMeshBuilder,TerrainRingHeightFilter> filters=new();
    public TerrainRingMeshGeometry(TerrainRingTopology sharedTopology,bool filteredDistantHeights=true){topology=sharedTopology;filterDistant=filteredDistantHeights;}
    internal void InvalidateHeightFilter(TerrainMeshBuilder builder)=>filters.Remove(builder);
    internal readonly record struct Sample(float Height,Vector4 Weights,Vector2 Surface,Vector3 Geology,float Jungle,Vector4 Forest,Vector4 Savanna,Vector4 Swamp,Vector4 Mountain,Vector4 Coast,Vector3 Tropical,Vector3 Badlands,Vector4 Palette,Vector4 E0,Vector4 E1,Vector4 E2,Vector4 E3,Vector4 E4,Vector4 E5,Vector4 E6,Vector4 E7,float Water)
    {
        public Vector4 Extra(int family)=>family switch{0=>E0,1=>E1,2=>E2,3=>E3,4=>E4,5=>E5,6=>E6,_=>E7};
    }
    private static Vector4 Four(float[] values)=>new(values[0],values[1],values[2],values[3]);
    private static int Round(double x)=>(int)Math.Round(x,MidpointRounding.AwayFromZero);
    private static byte Byte(double x)=>(byte)Round(Math.Clamp(x,0,1)*255);
    private static Sample Capture(TerrainMeshBuilder builder,double x,double z,out double canonicalHeight)
    {
        var f=builder._native_height;canonicalHeight=f.grid_height(x,z);float h=(float)canonicalHeight;var e=f.last_extras;
        // Published canonical land heights already resolved biome ownership.
        // Zero primary weights are legitimate in pure specialized biomes.
        // Submerged heights can return before resolving their region.
        var weights=f.last_weights;
        if(weights==Vector4.Zero&&f.last_island<=0)weights=builder._native_regions.weights(x,z);
        return new Sample(h,weights,f.last_surface,f.last_geology,(float)f.last_jungle,Four(f.last_forest),Four(f.last_savanna),Four(f.last_swamp),Four(f.last_mountain),f.last_coast,f.last_tropical,f.last_badlands,f.last_badlands_palette,e[0],e[1],e[2],e[3],e[4],e[5],e[6],e[7],(float)f.last_water);
    }
    internal Data Build(TerrainMeshBuilder builder,TerrainRingLayout.Patch patch,int resolution,Func<bool>? cancelled=null,Action<string>? stage=null,TerrainSharedSamples? shared=null,Data? sameTile=null,bool surfaceOnly=false,Data? sameWorldTile=null,TerrainRingGround.Cache? groundCache=null,A? prebuiltGround=null,Action<Vector3[]>? captureGroundFaces=null)
    {
        // A coverage-only change must not resample an identical world lattice.
        if(sameTile is not null&&(sameTile.Patch.Key!=patch.Key||sameTile.Patch.Size!=patch.Size||
            sameTile.Products is null||sameTile.Topology.Denominator!=resolution*TerrainRingLayout.Nesting))sameTile=null;
        if(!surfaceOnly&&sameTile is {Sidecars:{} retainedSidecars}&&!GenerateShapeRefinement&&
            retainedSidecars.SameStructureOwnership(sameTile.Patch,patch)&&retainedSidecars.SameFeatureOwnership(sameTile.Patch,patch))
        {
            if(cancelled?.Invoke()==true)throw new OperationCanceledException();
            stage?.Invoke("coverage remask");
            var grid=topology.Get(resolution,patch.Key.Z>0,patch.Hole);
            var ground=patch.LocalGround?(sameTile.AuthoritativeGround.Count>0&&sameTile.Patch.LocalGround&&sameTile.Patch.Hole==patch.Hole&&sameTile.Patch.ExactGroundCells==patch.ExactGroundCells
                ?sameTile.AuthoritativeGround:prebuiltGround??BuildLocalGround(builder,patch,groundCache,cancelled)):
                sameTile.AuthoritativeGround.Count>0?RemaskGround(sameTile.AuthoritativeGround,patch):sameTile.AuthoritativeGround;
            // A visual remask can retain precisely the same immutable ground
            // array. Its feature ownership was already proved equal above, so
            // clipping, the native BVH and its cache identity remain valid.
            bool retainedGround=ReferenceEquals(ground,sameTile.AuthoritativeGround);
            var collisionData=sameTile.Collision;
            if(ground.Count>0&&!retainedGround)
            {
                using var collision=new TerrainCollision();
                collisionData=collision.remask_ground(ground,sameTile.Collision,sameTile.Features,captureGroundFaces);
            }
            long bytes=retainedSidecars.Bytes+TerrainPayloadMemory.Estimate(sameTile.Structures)+TerrainPayloadMemory.Estimate(sameTile.Features)+
                TerrainPayloadMemory.Estimate(sameTile.StructureFlow)+TerrainPayloadMemory.Estimate(ground)+TerrainPayloadMemory.Estimate(collisionData)+
                (retainedGround?sameTile.PreparedGroundShapeBytes:0);
            return sameTile with{Patch=patch,Topology=grid,Arrays=null!,ProductRevision=Data.NewRevision(),GpuPage=null,
                AuthoritativeGround=ground,Collision=collisionData,GroundRevision=retainedGround?sameTile.GroundRevision:Data.NewRevision(),
                PreparedGroundShape=retainedGround?sameTile.PreparedGroundShape:null,
                PreparedGroundShapeBytes=retainedGround?sameTile.PreparedGroundShapeBytes:0,
                AdditionalBytes=bytes,LocalWater=new A(),GeometryFingerprint=""};
        }
        builder.RingOwns=p=>patch.Contains(p.X,p.Y);
        try
        {
            stage?.Invoke("surface samples");
            builder.chunk_size=patch.Size;builder.PrepareRing();builder._native_height.select_normal_cache_capacity(patch.Size);
            if(patch.Key.Z<=1&&!surfaceOnly&&!patch.LocalGround)
            {
                int groundRow=(int)Math.Ceiling(patch.Size)+3;
                builder._native_height.RetainRingCollisionSamples(groundRow*groundRow);
            }
            // The hole changes triangle ownership, not the world-space sample lattice.
            var data=sameTile is null?BuildSurface(builder,patch,resolution,cancelled,stage,shared):
                new Data(patch,topology.Get(resolution,true,patch.Hole),null!,sameTile.ExtensionData,sameTile.ExtensionRows,
                    sameTile.ExtensionMask,sameTile.BadlandsSlot,sameTile.AlienFlow,sameTile.AlienFlowRows)
                    {Products=sameTile.Products,HasMountain=sameTile.HasMountain};
            if(surfaceOnly)return data with
            {
                WaterEnabled = builder.RingWaterEnabled,
                BeachesEnabled = builder.RingBeachesEnabled,
                WaterLevel = builder.water_level
            };
            if(cancelled?.Invoke()==true)throw new OperationCanceledException();
            var sidecarSource=sameTile?.Sidecars is not null?sameTile:sameWorldTile;
            var sidecars=sidecarSource?.Sidecars;
            if(sidecars is null)
            {
                // Build each complete root once, including initially masked roots.
                // The same canonical catalogue is reused when coverage changes.
                var full=patch with{Hole=TerrainRingLayout.Mask.None};
                builder.RingOwns=p=>full.Contains(p.X,p.Y);
                stage?.Invoke("feature geometry");
                using var featuresBuilder=new TerrainFeatureMeshes();
                var fullFeatures=builder.RingFeaturesEnabled?featuresBuilder.build(builder,new Vector2I(patch.Key.X,patch.Key.Y)):new D();
                if(cancelled?.Invoke()==true)throw new OperationCanceledException();
                stage?.Invoke("structure geometry");
                using var structuresBuilder=new LodBiomeStructureGeometry();
                var fullStructures=builder._extras_enabled?structuresBuilder.build(builder,new Vector2I(patch.Key.X,patch.Key.Y),SupportSteps,new Callable(featuresBuilder,"portal_sites")):new A();
                sidecars=new TerrainRingSidecars(fullStructures,fullFeatures,structuresBuilder.RootRanges,featuresBuilder.RootRanges);
                builder.RingOwns=p=>patch.Contains(p.X,p.Y);
            }
            stage?.Invoke("feature ownership");
            bool sameStructures=sidecarSource?.Sidecars is not null&&sidecars.SameStructureOwnership(sidecarSource.Patch,patch);
            bool sameFeatures=sidecarSource?.Sidecars is not null&&sidecars.SameFeatureOwnership(sidecarSource.Patch,patch);
            var structures=sameStructures?sidecarSource!.Structures:sidecars.Structures(patch);
            var features=sameFeatures?sidecarSource!.Features:sidecars.Features(patch);
            var flow=sameStructures?sidecarSource!.StructureFlow:new D();
            if(!sameStructures&&structures.Count>2&&structures[2].VariantType!=Variant.Type.Nil&&structures[2].AsGodotArray().Count>0)
            {
                using var coordinates=new AlienTissueCoordinates();
                flow=coordinates.structure_atlas(builder,structures[2].AsGodotArray(),new Vector2((float)patch.OriginX,(float)patch.OriginZ));
            }
            var detail=sidecars.StructureDetail(patch).ToList();if(features.TryGetValue("waterfalls",out var falls))foreach(var value in falls.AsGodotArray()){var fall=value.AsGodotDictionary();if(fall.TryGetValue("position",out var p))detail.Add(new Rect2(p.AsVector2()-Vector2.One*160,Vector2.One*320));}
            if(GenerateShapeRefinement)detail.AddRange(ShapeRefinement(builder,data,cancelled));
            stage?.Invoke("collision");var ground=patch.LocalGround?
                (sameTile is not null&&sameTile.AuthoritativeGround.Count>0&&sameTile.Patch.LocalGround&&sameTile.Patch.Hole==patch.Hole&&sameTile.Patch.ExactGroundCells==patch.ExactGroundCells
                    ?sameTile.AuthoritativeGround:prebuiltGround??BuildLocalGround(builder,patch,groundCache,cancelled)):
                sameTile is not null && sameTile.AuthoritativeGround.Count>0
                    ?RemaskGround(sameTile.AuthoritativeGround,patch):BuildAuthoritativeGround(builder,patch,cancelled,shared,data);
            using var collision=new TerrainCollision();var collisionData=sameStructures&&sameFeatures&&sameTile is not null
                ?(ground.Count>0?collision.remask_ground(ground,sameTile.Collision,features,captureGroundFaces):sameTile.Collision)
                :collision.PrepareIrregular(ground,ground.Count>0,structures,features,true,captureGroundFaces);
            long bytes=sidecars.Bytes+TerrainPayloadMemory.Estimate(structures)+TerrainPayloadMemory.Estimate(features)+TerrainPayloadMemory.Estimate(flow)+detail.Count*16L+TerrainPayloadMemory.Estimate(ground)+TerrainPayloadMemory.Estimate(collisionData);return data with{Structures=structures,Features=features,StructureFlow=flow,AuthoritativeGround=ground,Collision=collisionData,AdditionalBytes=bytes,WaterEnabled=builder.RingWaterEnabled,BeachesEnabled=builder.RingBeachesEnabled,WaterLevel=builder.water_level,RefinementRegions=detail.ToArray(),Sidecars=sidecars,HasStructureCollision=collisionData.ContainsKey("structure_index")||collisionData["cavity_faces"].AsVector3Array().Length>0};
        }
        finally{builder.RingOwns=null;}
    }
    internal static A BuildLocalGround(TerrainMeshBuilder builder,TerrainRingLayout.Patch patch,TerrainRingGround.Cache? cache,Func<bool>? cancelled)
    {
        builder.PrepareRing();
        return TerrainRingGround.Build(patch,cache??new TerrainRingGround.Cache(),(x,z)=>(float)builder._native_height.CollisionLatticeHeight(x,z,false),cancelled);
    }
    private A RemaskGround(A original,TerrainRingLayout.Patch patch)
    {
        var arrays=original.Duplicate();
        arrays[(int)Mesh.ArrayType.Index]=topology.Get((int)Math.Ceiling(patch.Size),true,patch.Hole).Indices.ToArray();
        return arrays;
    }
    private A BuildAuthoritativeGround(TerrainMeshBuilder builder,TerrainRingLayout.Patch patch,Func<bool>? cancelled,TerrainSharedSamples? shared,Data data)
    {
        var arrays=new A();if(patch.Key.Z>1)return arrays;
        int resolution=checked((int)Math.Ceiling(patch.Size));var grid=topology.Get(resolution,patch.Key.Z>0,patch.Hole);var axis=grid.Axis.Span;int row=axis.Length;
        // Only the identical unfiltered lattice is eligible. A higher or
        // lower visual profile still uses the fixed metre collision grid.
        if(ReferenceEquals(grid,data.Topology)&&data.Products is not null)
        {
            arrays.Resize((int)Mesh.ArrayType.Max);
            arrays[(int)Mesh.ArrayType.Vertex]=data.Products.Vertices;
            arrays[(int)Mesh.ArrayType.Index]=grid.Indices.ToArray();
            return arrays;
        }
        var vertices=new Vector3[grid.VertexCount];
        for(int z=0;z<row;z++)
        {
            if(cancelled?.Invoke()==true)throw new OperationCanceledException();
            for(int x=0;x<row;x++)
            {
                double lx=patch.Size*axis[x]/grid.Denominator,lz=patch.Size*axis[z]/grid.Denominator,wx=patch.OriginX+lx,wz=patch.OriginZ+lz;
                double h=shared is null?builder._native_height.CollisionLatticeHeight(wx,wz,x==0||z==0||x==row-1||z==row-1):shared.GetHeight(wx,wz,()=>builder._native_height.normal_height(wx,wz));
                vertices[z*row+x]=new Vector3((float)lx,(float)h,(float)lz);
            }
        }
        arrays.Resize((int)Mesh.ArrayType.Max);arrays[(int)Mesh.ArrayType.Vertex]=vertices;arrays[(int)Mesh.ArrayType.Index]=grid.Indices.ToArray();return arrays;
    }
    private static IEnumerable<Rect2> ShapeRefinement(TerrainMeshBuilder builder,Data data,Func<bool>? cancelled)
    {
        // Only near/middle terrain can request local geometry. Never refine the horizon for noise.
        if(data.Patch.Key.Z is <1 or >2)return Array.Empty<Rect2>();
        var patch=data.Patch;var regions=new HashSet<Vector2I>();const int cells=6;double step=patch.Size/cells;
        for(int z=0;z<cells;z++)
        {
            if(cancelled?.Invoke()==true)throw new OperationCanceledException();
            for(int x=0;x<cells;x++)
            {
                double wx=patch.OriginX+(x+.5)*step,wz=patch.OriginZ+(z+.5)*step;if(!patch.Contains(wx,wz))continue;var field=builder._native_height;
                double a=field.normal_height(wx-step*.5,wz-step*.5),b=field.normal_height(wx+step*.5,wz-step*.5),c=field.normal_height(wx-step*.5,wz+step*.5),d=field.normal_height(wx+step*.5,wz+step*.5),center=field.normal_height(wx,wz);
                double error=Math.Abs(center-(a+b+c+d)*.25),rise=Math.Max(Math.Max(a,b),Math.Max(c,d))-Math.Min(Math.Min(a,b),Math.Min(c,d));
                if(error>Math.Max(.75,step*.08)||rise>step*2)regions.Add(new Vector2I((int)Math.Floor(wx/32),(int)Math.Floor(wz/32)));
            }
        }
        return regions.Select(cell=>new Rect2((Vector2)cell*32,Vector2.One*32));
    }
    private Data BuildSurface(TerrainMeshBuilder builder,TerrainRingLayout.Patch patch,int resolution,Func<bool>? cancelled,Action<string>? stage,TerrainSharedSamples? shared)
    {
        var filter=filterDistant&&patch.Key.Z>=2?filters.GetValue(builder,key=>new TerrainRingHeightFilter(key._native_height)):null;double footprint=patch.Size/resolution;
        var grid=topology.Get(resolution,patch.Key.Z>0,patch.Hole);var axis=grid.Axis.Span;int row=axis.Length,count=grid.VertexCount;var samples=new Sample[count];var vertices=new Vector3[count];var normals=new Vector3[count];var colors=new Color[count];var uv=new Vector2[count];var surface=new Vector2[count];var geology=new float[count*4];var forest=new float[count*4];var savanna=new float[count*4];var swamp=new float[count*4];bool mountain=false,badlands=false;var field=builder._native_height;
        for(int z=0;z<row;z++)
        {
            if(cancelled?.Invoke()==true)throw new OperationCanceledException();for(int x=0;x<row;x++){int i=z*row+x;double lx=patch.Size*axis[x]/grid.Denominator,lz=patch.Size*axis[z]/grid.Denominator;double wx=patch.OriginX+lx,wz=patch.OriginZ+lz;var captured=shared?.GetSurface(wx,wz,()=>{var controls=Capture(builder,wx,wz,out double height);return new TerrainSharedSamples.Surface(height,controls);});double canonicalHeight;Sample sample;if(captured is not null){canonicalHeight=captured.Height;sample=captured.Controls;}else sample=Capture(builder,wx,wz,out canonicalHeight);samples[i]=sample;float visualHeight=filter is null?sample.Height:(float)filter.Sample(wx,wz,footprint,builder.water_level,canonicalHeight);vertices[i]=new Vector3((float)lx,visualHeight,(float)lz);mountain|=sample.Mountain.X>=65536;badlands|=sample.Badlands.X>0;}
        }
        stage?.Invoke("filtered normals");
        // Distant normals describe the emitted mesh, not additional unrendered
        // noise samples. Near terrain retains the existing canonical probes.
        var distantStencils=patch.Key.Z>=2?TerrainDistantNormals.Create(axis,patch.Size/grid.Denominator):null;
        double derivative=Math.Max(1,footprint);
        for(int z=0;z<row;z++)
        {
            if(cancelled?.Invoke()==true)throw new OperationCanceledException();for(int x=0;x<row;x++)
            {
                int i=z*row+x;double curvature;float materialNormalY;
                if(distantStencils is not null)
                {
                    var shape=TerrainDistantNormals.At(vertices,distantStencils,x,z);
                    normals[i]=shape.Normal;
                    // Material curvature describes the canonical surface, not
                    // the distant visual smoothing. Keep metres as its unit:
                    // multiplying by the current LOD footprint changed the
                    // rock/soil classifier when the camera changed rings.
                    var materialShape=TerrainMaterialShape.At(samples,distantStencils,x,z);
                    curvature=materialShape.Curvature;materialNormalY=materialShape.NormalY;
                }
                else
                {
                    var v=vertices[i];double wx=patch.OriginX+v.X,wz=patch.OriginZ+v.Z;
                    double Height(double px,double pz)=>shared?.GetHeight(px,pz,()=>field.normal_height(px,pz))??field.normal_height(px,pz);
                    double left=Height(wx-derivative,wz),right=Height(wx+derivative,wz),back=Height(wx,wz-derivative),front=Height(wx,wz+derivative);
                    curvature=(left+right+back+front-4*samples[i].Height)/(derivative*derivative);
                    normals[i]=new Vector3((float)(left-right),(float)(2*derivative),(float)(back-front)).Normalized();
                    materialNormalY=normals[i].Y;
                }
                var s=samples[i];colors[i]=new Color(s.Weights.X,s.Weights.Y,s.Weights.Z,s.Weights.W);uv[i]=new Vector2(s.Water,(float)curvature);surface[i]=s.Surface;int at=i*4;geology[at]=s.Geology.X;geology[at+1]=s.Geology.Y;geology[at+2]=s.Geology.Z;geology[at+3]=s.Jungle;Store(forest,at,s.Forest);Store(savanna,at,s.Savanna);Store(swamp,at,s.Swamp);
                if(s.Mountain.X>=65536){var m=s.Mountain;geology[at]=(float)(-field.pack(s.Geology.X,s.Geology.Y,s.Geology.Z)-1);geology[at+1]=m.X;geology[at+2]=m.Y;int q=(int)m.Z;surface[i]=new Vector2((float)field.pack(surface[i].X,surface[i].Y,(q&255)/255.0),(float)field.pack(((q>>8)&255)/255.0,((q>>16)&255)/255.0,m.W));}
                else surface[i]=new Vector2(surface[i].X,TerrainMaterialShape.Encode(surface[i].Y,materialNormalY));
                if(s.Coast.X>0 || s.Coast.W<0){var c=s.Coast;double forestWater=forest[at+3];forest[at+2]=(float)(-field.pack(forest[at+2],c.X,c.Y)-1);forest[at+3]=(float)field.pack(forest[at+3],c.Z,c.W);if(c.W<0){int sand=(int)(-c.W-1);forest[at+3]=(float)(-field.pack(forestWater,(sand&255)/255.0,((sand>>8)&255)/255.0)-1);}}
                if(s.Tropical.X>0){var t=s.Tropical;forest[at]=(float)(-(((int)forest[at]&65535)+Round(t.Z*255.0)*65536.0)-1);savanna[at]=(float)(-(((int)savanna[at]&65535)+Round(t.X*255.0)*65536.0)-1);swamp[at]=(float)(-(((int)swamp[at]&65535)+Round(t.Y*255.0)*65536.0)-1);}
                if(s.Badlands.X>0){int curvatureByte=Round(Math.Clamp(curvature,-.5,.5)*254)+127;uv[i]=new Vector2(uv[i].X,(float)(Round(s.Badlands.X*255.0)+Round(s.Badlands.Z*255.0)*256+curvatureByte*65536));geology[at+3]=-(s.Jungle)-1;}
            }
        }
        // Uniform-resolution atlas points are the only points sampled by the
        // GPU material. First discover active family strips from their exact
        // quantized weights, so empty biome strips are never allocated/uploaded.
        // This is shared across all eight extension biomes and mixed regions.
        int atlasRow=resolution+1,mask=0;
        bool extras=builder._extras_enabled;
        var palette=badlands?new byte[atlasRow*atlasRow*4]:Array.Empty<byte>();
        var mapping=new int[atlasRow];
        for(int k=0;k<atlasRow;k++)mapping[k]=axis.BinarySearch(k*TerrainRingLayout.Nesting);
        if(extras)
        {
            for(int z=0;z<atlasRow;z++)
            for(int x=0;x<atlasRow;x++)
            {
                var sample=samples[mapping[z]*row+mapping[x]];
                for(int family=0;family<8;family++)
                    if(Byte(sample.Extra(family).X)>0)mask|=1<<family;
            }
        }
        var layout=TerrainExtensionAtlasLayout.FromMask(mask);
        var slots=layout.FamilySlots;
        int activeFamilies=layout.FamilyCount;
        // Packed weights preserve the four-channel half-family arrangement.
        int extensionStrips=layout.ExtensionStrips;
        var extension=extensionStrips>0?
            new byte[checked(atlasRow*atlasRow*extensionStrips*4)]:Array.Empty<byte>();
        for(int z=0;z<atlasRow;z++)
        for(int x=0;x<atlasRow;x++)
        {
            var sample=samples[mapping[z]*row+mapping[x]];
            for(int family=0;family<8;family++)
            {
                int controlSlot=slots[family];if(controlSlot<0)continue;
                var e=sample.Extra(family);
                int offset=(z*atlasRow*extensionStrips+controlSlot*atlasRow+x)*4;
                byte weight=Byte(e.X);
                extension[offset]=weight;
                extension[offset+1]=Byte((double)e.Z*e.X);
                extension[offset+2]=Byte((double)e.Y*e.X);
                extension[offset+3]=Byte((double)e.W*e.X);
                extension[(z*atlasRow*extensionStrips+
                    layout.PackedWeightSlot(family)*atlasRow+x)*4+family%4]=weight;
            }
            if(badlands)
            {
                var p=sample.Badlands.X>0?sample.Palette:builder._badlands!.material_palette(
                    new Vector2((float)(patch.OriginX+patch.Size*x/resolution),
                        (float)(patch.OriginZ+patch.Size*z/resolution)));
                for(int channel=0;channel<4;channel++)
                    palette[(z*atlasRow+x)*4+channel]=Byte(p[channel]);
            }
        }
        int rows=extensionStrips>0?atlasRow:0,slot=-1;
        if(badlands)
        {
            if(extensionStrips==0){extension=palette;rows=atlasRow;slot=0;}
            else
            {
                var combined=new byte[checked(atlasRow*atlasRow*(extensionStrips+1)*4)];
                for(int z=0;z<atlasRow;z++)
                {
                    Array.Copy(extension,z*atlasRow*extensionStrips*4,
                        combined,z*atlasRow*(extensionStrips+1)*4,
                        atlasRow*extensionStrips*4);
                    Array.Copy(palette,z*atlasRow*4,combined,
                        (z*atlasRow*(extensionStrips+1)+atlasRow*extensionStrips)*4,
                        atlasRow*4);
                }
                extension=combined;slot=extensionStrips;
            }
        }
        byte[] flow=Array.Empty<byte>();int flowRows=0;if((mask&128)!=0&&builder.settings.Get("alien_infected").AsGodotObject().Get("nerve_flow_texturing").AsBool()){using var tissue=new AlienTissueCoordinates();var payload=tissue.atlas(builder._extras[7].AsGodotObject(),new Vector2((float)patch.OriginX,(float)patch.OriginZ),patch.Size,resolution);flow=payload["data"].AsByteArray();flowRows=payload["rows"].AsInt32();}
        return new Data(patch,grid,null!,extension,rows,mask,slot,flow,flowRows){HasMountain=mountain,Products=new(vertices,normals,colors,uv,surface,geology,forest,savanna,swamp)};
    }
    private static void Store(float[] target,int at,Vector4 value){target[at]=value.X;target[at+1]=value.Y;target[at+2]=value.Z;target[at+3]=value.W;}
}

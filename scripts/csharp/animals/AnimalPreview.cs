using Godot;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace PredatorIsle.Animals;

/// <summary>One disposable lab preview; original resources are retained as read-only
/// snapshots and each edit starts from the original rather than accumulating distortions.</summary>
public partial class AnimalPreview : Node3D
{
    private sealed record MeshSource(MeshInstance3D Node,Mesh Original,Transform3D ToModel,Material?[] Materials,string Name);
    private sealed record Clip(AnimationPlayer Player,string Name);
    private readonly List<MeshSource> sources=new();
    private readonly List<AnimationPlayer> players=new();
    private readonly List<Clip> clips=new();
    private Node3D? imported;
    private AnimalRigPreview? rig;
    private AnimalSpecies? species;
    private AnimalRecipe recipe;
    private AnimalRecipe previous;
    private bool applied;
    private float time;
    private int activeClip=-1;
    private AnimalMotion motion;
    private float motionRate=1,motionIntensity=1;
    public bool SupportsMotion(AnimalMotion value)=>value==AnimalMotion.Rest||
        (species!=null&&rig?.Supports(species,value)==true);
    public Animation? BakeMotion(int fps=30)=>activeClip<0&&species!=null&&imported!=null?
        rig?.Bake(imported,species,recipe,motion,motionRate,motionIntensity,fps):null;
    public void SetMotionParameters(float rate,float intensity)
    {
        motionRate=float.IsFinite(rate)?Math.Clamp(rate,.25f,3):1;
        motionIntensity=float.IsFinite(intensity)?Math.Clamp(intensity,0,1.5f):1;
        if(species!=null&&activeClip<0)rig?.Apply(species,recipe,motion,time,motionRate,motionIntensity);
    }
    public Aabb SourceBounds {get;private set;}
    public Aabb PreviewBounds {get;private set;}
    public int MeshCount=>sources.Count;
    public int LimbBones=>rig?.LimbCount??0;
    public int HornBones=>rig?.HornCount??0;
    public int AnimationBones=>rig?.AnimatedCount??0;
    public int HornMeshes {get;private set;}
    public int ModifiedMeshes {get;private set;}
    public int SkippedShapeMeshes {get;private set;}
    public int TintedSurfaces {get;private set;}
    public int PatternSurfaces {get;private set;}
    public int ClipCount=>clips.Count;
    public string ClipLabel(int i)=>clips[i].Name;
    public string Warning {get;private set;}="";
    public string AssetDiagnostics()=>string.Join(" | ",sources.Select(s=>
        s.Name+" ("+s.Original.GetType().Name+") ["+
        string.Join(", ",s.Materials.Select(m=>m is BaseMaterial3D b?
            b.ResourceName+":"+b.AlbedoTexture?.ResourceName+":"+b.AlbedoTexture?.ResourcePath:m?.ResourceName??"none"))+"]"));
    private static readonly Regex Lod=new(@"lod[_ .-]?(\d+)(?!\d)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant);

    private static IEnumerable<Node> Descendants(Node root)
    {
        yield return root;
        foreach(var child in root.GetChildren())foreach(var n in Descendants(child))yield return n;
    }
    private static int LodLevel(string name)
    {var match=Lod.Match(name);return match.Success&&int.TryParse(match.Groups[1].Value,out int level)?level:-1;}
    private static int ScaleGroup(string name)
    {
        string s=Regex.Replace(name,"([a-z0-9])([A-Z])","$1_$2").ToLowerInvariant();
        if(Regex.IsMatch(s,@"(?:^|[/_. -])(giant|large|oversized)(?:$|[/_. -])"))return 1;
        if(Regex.IsMatch(s,@"(?:^|[/_. -])(small|normal|realistic|standard|regular|life[_ -]?size)(?:$|[/_. -])"))return 0;
        return -1;
    }
    public bool Load(AnimalSpecies target,out string message)
    {
        // An exported GLB with the same basename can be supplied by the asset pipeline.
        // Otherwise use the committed Blender scene (requires Godot Blender import).
        string glb=target.ModelPath.Replace(".blend",".glb",StringComparison.Ordinal);
        string path=ResourceLoader.Exists(glb,"PackedScene")?glb:target.ModelPath;
        if(!ResourceLoader.Exists(path,"PackedScene"))
        {message="Animal scene is not imported. Install Blender, enable Blender import in Godot, and reimport the model.";return false;}
        var packed=ResourceLoader.Load<PackedScene>(path);
        if(packed==null){message="Could not load the imported animal scene: "+path;return false;}
        var root=packed.Instantiate();
        if(root is not Node3D model){root.Free();message="Animal scene has no 3D root.";return false;}
        return Attach(target,model,out message);
    }
    public bool Attach(AnimalSpecies target,Node3D model,out string message)
    {
        if(imported!=null)throw new InvalidOperationException("Use a fresh preview for each imported model.");
        imported=model;species=target;
        AddChild(model);
        var nodes=Descendants(model).ToArray();
        foreach(var n in nodes)
        {
            if(n is Camera3D camera)camera.Current=false;
            if(n is Light3D light)light.Visible=false;
            if(n is AnimationPlayer player)
            {
                player.Stop();players.Add(player);
                foreach(var clip in player.GetAnimationList())
                {
                    string name=clip.ToString();
                    if(!name.Equals("RESET",StringComparison.OrdinalIgnoreCase))clips.Add(new(player,name));
                }
            }
        }
        var candidates=nodes.OfType<MeshInstance3D>().Where(x=>x.Mesh!=null&&x.IsVisibleInTree())
            .Select(x=>(Node:x,Name:model.GetPathTo(x).ToString())).ToArray();
        bool multipleScales=candidates.Any(x=>ScaleGroup(x.Name)==0)&&candidates.Any(x=>ScaleGroup(x.Name)==1);
        int best=candidates.Where(x=>!multipleScales||ScaleGroup(x.Name)!=0)
            .Select(x=>LodLevel(x.Name)).Where(x=>x>=0).DefaultIfEmpty(-1).Min();
        var inverse=GlobalTransform.AffineInverse();
        foreach(var (node,name) in candidates)
        {
            int level=LodLevel(name);
            if((best>=0&&level>best)||(multipleScales&&ScaleGroup(name)==0))
            {node.Visible=false;continue;}
            var mesh=node.Mesh;
            if(mesh==null||mesh.GetSurfaceCount()==0)continue;
            var toModel=inverse*node.GlobalTransform;
            var bounds=AnimalMeshVariation.TransformBounds(mesh.GetAabb(),toModel);
            if(!bounds.Position.IsFinite()||!bounds.Size.IsFinite())continue;
            var materials=new Material?[mesh.GetSurfaceCount()];
            for(int i=0;i<materials.Length;i++)materials[i]=node.GetActiveMaterial(i);
            node.MaterialOverride=null;
            for(int i=0;i<materials.Length;i++)node.SetSurfaceOverrideMaterial(i,materials[i]);
            SourceBounds=sources.Count==0?bounds:SourceBounds.Merge(bounds);
            sources.Add(new(node,mesh,toModel,materials,name));
        }
        if(sources.Count==0||SourceBounds.Size.Length()<.00001f)
        {message="No visible renderable animal geometry was found.";return false;}
        var morph=new AnimalMorph(SourceBounds,target.Body,1,1);
        // Only drive rigs bound to the selected mesh set, not a hidden alternate LOD/size rig.
        var bound=sources.Where(s=>s.Node.Skin!=null&&!s.Node.Skeleton.IsEmpty).Select(s=>s.Node.GetNodeOrNull<Skeleton3D>(s.Node.Skeleton))
            .Where(s=>s!=null).OfType<Skeleton3D>().Distinct().ToArray();
        var activeRigs=bound.Length>0?bound:nodes.OfType<Skeleton3D>().Where(s=>s.IsVisibleInTree()).ToArray();
        rig=new AnimalRigPreview(this,activeRigs,morph);
        HornMeshes=sources.Count(s=>AnimalAppearance.IsAppendage(s.Name));
        recipe=AnimalRecipe.Default(target);
        message="";return true;
    }

    public void Apply(AnimalRecipe next)
    {
        if(species==null||sources.Count==0)return;
        recipe=next.Constrained(species);
        var morph=new AnimalMorph(SourceBounds,species.Body,recipe.Condition,LimbBones>0?1:recipe.Limbs);
        var selectedPattern=species.Patterns[recipe.Pattern];
        var region=selectedPattern.Region;
        var oldRegion=applied?species.Patterns[previous.Pattern].Region:AnimalRegionPattern.None;
        bool reshape=!applied||previous.Condition!=recipe.Condition||previous.Limbs!=recipe.Limbs||
            previous.Horns!=recipe.Horns||oldRegion!=region;
        if(reshape)
        {
            ModifiedMeshes=0;SkippedShapeMeshes=0;
            foreach(var s in sources)
            {
                bool horn=species.Horns&&AnimalAppearance.IsAppendage(s.Name);
                // A recognized horn bone already scales its attached skinned geometry.
                bool hornMorph=horn&&MathF.Abs(recipe.Horns-1)>.00001f&&(HornBones==0||s.Node.Skin==null);
                bool bodyMorph=!horn&&morph.HasShape;
                bool CanShade(int i)=>s.Materials[i] is BaseMaterial3D m&&AnimalAppearance.IsCoat(species,s.Name,m,out _);
                bool hasRegion=region!=AnimalRegionPattern.None&&!horn&&Enumerable.Range(0,s.Materials.Length).Any(CanShade);
                Mesh? changed=null;
                if(hornMorph||bodyMorph||hasRegion)
                {
                    if(s.Original is ArrayMesh array)
                    {
                        var mapping=horn?new AnimalMorph(SourceBounds,species.Body,1,1):morph;
                        changed=AnimalMeshVariation.Deform(array,s.ToModel,mapping,hornMorph,recipe.Horns,
                            s.Name.Contains("tusk",StringComparison.OrdinalIgnoreCase),hasRegion?region:AnimalRegionPattern.None,
                            CanShade,i=>s.Materials[i] is BaseMaterial3D m&&m.VertexColorUseAsAlbedo);
                    }
                    if(changed==null)SkippedShapeMeshes++;else ModifiedMeshes++;
                }
                var targetMesh=changed??s.Original;
                if(s.Node.Mesh!=targetMesh)
                {
                    int count=s.Node.GetBlendShapeCount();
                    var weights=new float[count];
                    for(int k=0;k<count;k++)weights[k]=s.Node.GetBlendShapeValue(k);
                    s.Node.Mesh=targetMesh;
                    for(int k=0;k<Math.Min(count,s.Node.GetBlendShapeCount());k++)s.Node.SetBlendShapeValue(k,weights[k]);
                }
            }
        }
        if(reshape||!applied||previous.Pattern!=recipe.Pattern||previous.Tone!=recipe.Tone)
        {
            TintedSurfaces=0;PatternSurfaces=0;Texture2D? pattern=null;
            if(recipe.Pattern>0&&selectedPattern.File.Length>0)
            {
                string path=species.TexturePath(recipe.Pattern);
                if(ResourceLoader.Exists(path,"Texture2D"))pattern=ResourceLoader.Load<Texture2D>(path);
            }
            var tint=recipe.Tint(species);
            foreach(var s in sources)
            for(int i=0;i<s.Materials.Length;i++)
            {
                var original=s.Materials[i];
                if(original is BaseMaterial3D material&&AnimalAppearance.IsCoat(species,s.Name,material,out bool compatible))
                {
                    var replacement=compatible?pattern:null;
                    bool regional=region!=AnimalRegionPattern.None&&s.Node.Mesh!=s.Original&&
                        !AnimalAppearance.IsAppendage(s.Name);
                    if(replacement!=null||regional)PatternSurfaces++;
                    TintedSurfaces++;
                    s.Node.SetSurfaceOverrideMaterial(i,replacement==null&&!regional&&tint==Colors.White?
                        original:AnimalAppearance.Variant(material,tint,replacement,regional));
                }
                else s.Node.SetSurfaceOverrideMaterial(i,original);
            }
        }
        // Normalize the authored asset's units to the selected longest dimension.
        // Ground from the actual deformed mesh bounds rather than assuming the pivot is a foot.
        Aabb bounds=default;bool first=true;
        foreach(var s in sources)
        {
            var b=AnimalMeshVariation.TransformBounds(s.Node.Mesh!.GetAabb(),s.ToModel);
            bounds=first?b:bounds.Merge(b);first=false;
        }
        // Keep the reference size authoritative; body variations alter proportions,
        // not the meaning of the size slider.
        float max=Math.Max(SourceBounds.Size.X,Math.Max(SourceBounds.Size.Y,SourceBounds.Size.Z));
        float scale=recipe.Size/Math.Max(max,.00001f);
        Scale=Vector3.One*scale;
        var c=bounds.GetCenter();
        float groundOffset=0;
        if(activeClip<0&&rig!=null)
        {
            rig.Apply(species,recipe,AnimalMotion.Rest,0);
            groundOffset=rig.RestGroundOffset();
            groundOffset=Math.Clamp(groundOffset,-SourceBounds.Size.Y*.2f,SourceBounds.Size.Y*.2f);
        }
        Position=new Vector3(-c.X*scale,(-bounds.Position.Y+groundOffset)*scale,-c.Z*scale);
        PreviewBounds=new Aabb(bounds.Position*scale+Position,bounds.Size*scale);
        previous=recipe;applied=true;
        var warnings=new List<string>();
        if(SkippedShapeMeshes>0)warnings.Add($"{SkippedShapeMeshes} mesh(es) retained (unsupported or invalid geometry).");
        if(recipe.Pattern>0&&PatternSurfaces==0)warnings.Add("No compatible coat surface for the selected pattern; original texture retained.");
        if(species.Horns&&HornMeshes==0&&HornBones==0)warnings.Add("No independent horn/tusk part or bone found.");
        if(species.Body==AnimalBody.Serpent&&Math.Max(SourceBounds.Size.X,SourceBounds.Size.Z)<2.5f*Math.Min(SourceBounds.Size.X,SourceBounds.Size.Z))
            warnings.Add("Coiled rest shape retained; cross-section mapping is unsafe.");
        if(LimbBones==0&&species.Body==AnimalBody.Arthropod)
            warnings.Add("No named limb rig available; limb-scale edits are unavailable.");
        Warning=string.Join(" ",warnings);
        if(activeClip<0)rig?.Apply(species,recipe,motion,time,motionRate,motionIntensity);
    }

    public void SetMotion(AnimalMotion next)
    {
        foreach(var player in players)player.Stop();
        activeClip=-1;motion=SupportsMotion(next)?next:AnimalMotion.Rest;time=0;rig?.Restore();
        if(species!=null)Apply(recipe);
    }
    public void PlayClip(int index)
    {
        if(index<0||index>=clips.Count)return;
        foreach(var player in players)player.Stop();
        rig?.Restore();activeClip=index;
        var clip=clips[index];clip.Player.Play(clip.Name);
    }
    public override void _Process(double delta)
    {
        if(species==null||activeClip>=0)return;
        if(motion==AnimalMotion.Rest)return; // No per-frame bone writes for a still animal.
        float cycleLength=1/AnimalRigPreview.CycleRate(species,recipe,motion,motionRate);
        time=(time+(float)Math.Max(0,delta))%cycleLength;
        rig?.Apply(species,recipe,motion,time,motionRate,motionIntensity);
    }
}

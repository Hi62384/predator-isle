using Godot;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace PredatorIsle.Animals;

public enum AnimalMotion { Rest, Idle, Walk, Run, Flight }
public sealed class AnimalRigPreview
{
    private enum Role { None, Limb, Horn, Spine, Tail, Wing }
    private sealed record Bone(Skeleton3D Skeleton,int Index,Quaternion Rotation,Vector3 Scale,
        Role Kind,bool Proximal,bool Hind,bool Right,float Phase,Vector3 Swing,Vector3 Yaw,Vector3 Flap,int Sequence);
    private sealed record Pose(Skeleton3D Skeleton,int Index,Vector3 Position,Quaternion Rotation,Vector3 Scale);
    private readonly List<Pose> restPoses=new();
    private readonly List<(Skeleton3D Skeleton,int Index,float Y)> feet=new();
    private readonly Node3D frame;
    private readonly List<Bone> bones=new();
    public int LimbCount {get;private set;}
    public int HornCount {get;private set;}
    public int AnimatedCount {get;private set;}

    private static string Normalize(string name)=>Regex.Replace(Regex.Replace(name,"([a-z0-9])([A-Z])","$1_$2")
        .ToLowerInvariant(),"[^a-z0-9]+","_");
    private static bool Has(string name,params string[] words)
    {foreach(var word in words)if(name.Contains(word,StringComparison.Ordinal))return true;return false;}
    private static Role Classify(string name,AnimalBody body)
    {
        if(Has(name,"target","pole","control","ctrl","socket","_ik","ik_","_end","_tip","helper"))return Role.None;
        if(Has(name,"antler","horn","tusk"))return Role.Horn;
        if(Has(name,"wing"))return Role.Wing;
        if(Has(name,"tail"))return Role.Tail;
        if(Has(name,"spine","chest","thorax","abdomen")||
            (body==AnimalBody.Serpent&&Has(name,"body","segment","vertebra","snake")))return Role.Spine;
        if(Has(name,"leg","thigh","femur","humerus","upper_arm","upperarm","forearm","fore_arm","shoulder","shin","tibia","coxa","metatars","calf","ankle","paw","foot","knee","elbow"))
            return Role.Limb;
        return Role.None;
    }

    public AnimalRigPreview(Node3D modelFrame,IEnumerable<Skeleton3D> skeletons,AnimalMorph morph)
    {
        frame=modelFrame;
        var inv=modelFrame.GlobalTransform.AffineInverse();
        foreach(var skeleton in skeletons)
        {
            var relative=inv*skeleton.GlobalTransform;
            var roles=new Role[skeleton.GetBoneCount()];
            for(int i=0;i<roles.Length;i++)
            {
                roles[i]=Classify(Normalize(skeleton.GetBoneName(i).ToString()),morph.Body);
                restPoses.Add(new(skeleton,i,skeleton.GetBonePosePosition(i),skeleton.GetBonePoseRotation(i),skeleton.GetBonePoseScale(i)));
            }
            int sequence=0;
            for(int i=0;i<roles.Length;i++)
            {
                Role kind=roles[i];if(kind==Role.None)continue;
                var name=Normalize(skeleton.GetBoneName(i).ToString());
                bool proximal=true;
                for(int parent=skeleton.GetBoneParent(i);parent>=0;parent=skeleton.GetBoneParent(parent))
                    if(roles[parent]==kind){proximal=false;break;}
                var rest=relative*skeleton.GetBoneGlobalRest(i);
                if(MathF.Abs(rest.Basis.Determinant())<1e-10f)continue;
                var invBasis=rest.Basis.Inverse();
                Vector3 cross=morph.LongZ?Vector3.Right:Vector3.Back;
                Vector3 longitudinal=morph.LongZ?Vector3.Back:Vector3.Right;
                float side=morph.LongZ?rest.Origin.X-morph.Bounds.GetCenter().X:rest.Origin.Z-morph.Bounds.GetCenter().Z;
                if(Has(name,"left","_l_")||name.EndsWith("_l",StringComparison.Ordinal)||name.StartsWith("l_",StringComparison.Ordinal))side=-1;
                if(Has(name,"right","_r_")||name.EndsWith("_r",StringComparison.Ordinal)||name.StartsWith("r_",StringComparison.Ordinal))side=1;
                bool hind=Has(name,"hind","back","rear","thigh","femur");
                if(!hind&&!Has(name,"front","fore","arm","shoulder"))
                    hind=(morph.LongZ?rest.Origin.Z-morph.Bounds.GetCenter().Z:rest.Origin.X-morph.Bounds.GetCenter().X)>0;
                float phase=side>0?MathF.PI:0;
                if(morph.Body==AnimalBody.Arthropod)
                {
                    float axial=morph.LongZ?rest.Origin.Z:rest.Origin.X;
                    float min=morph.LongZ?morph.Bounds.Position.Z:morph.Bounds.Position.X;
                    float length=morph.LongZ?morph.Bounds.Size.Z:morph.Bounds.Size.X;
                    phase+=(int)Math.Clamp((axial-min)/Math.Max(length,.001f)*6,0,5)%2*MathF.PI;
                }
                if(kind==Role.Limb&&proximal)LimbCount++;
                if(kind==Role.Horn&&proximal)HornCount++;
                if(kind!=Role.Horn)AnimatedCount++;
                bones.Add(new(skeleton,i,skeleton.GetBonePoseRotation(i),skeleton.GetBonePoseScale(i),
                    kind,proximal,hind,side>0,phase,(invBasis*cross).Normalized(),(invBasis*Vector3.Up).Normalized(),
                    (invBasis*longitudinal).Normalized(),sequence++));
                if(kind==Role.Limb&&Has(name,"paw","foot","ankle","toe","hoof"))
                    feet.Add((skeleton,i,(relative*skeleton.GetBoneGlobalPose(i)).Origin.Y));
            }
        }
    }
    public void Restore()
    {
        foreach(var b in restPoses)
        {
            b.Skeleton.SetBonePosePosition(b.Index,b.Position);
            b.Skeleton.SetBonePoseRotation(b.Index,b.Rotation);
            b.Skeleton.SetBonePoseScale(b.Index,b.Scale);
        }
    }
    public float RestGroundOffset()
    {
        if(feet.Count==0)return 0;
        float before=float.PositiveInfinity,after=float.PositiveInfinity;
        var inverse=frame.GlobalTransform.AffineInverse();
        foreach(var foot in feet)
        {
            before=Math.Min(before,foot.Y);
            after=Math.Min(after,(inverse*foot.Skeleton.GlobalTransform*foot.Skeleton.GetBoneGlobalPose(foot.Index)).Origin.Y);
        }
        return float.IsFinite(before)&&float.IsFinite(after)?before-after:0;
    }
    public bool Supports(AnimalSpecies species,AnimalMotion motion)
    {
        if(motion==AnimalMotion.Rest)return true;
        foreach(var b in bones)
        {
            if(motion==AnimalMotion.Idle&&(b.Kind is Role.Spine or Role.Tail))return true;
            if(motion==AnimalMotion.Flight&&b.Kind==Role.Wing&&b.Proximal)return true;
            if(motion is AnimalMotion.Walk or AnimalMotion.Run &&
                (b.Kind==Role.Limb||(species.Body==AnimalBody.Serpent&&b.Kind==Role.Spine)))return true;
        }
        return false;
    }
    public static float CycleRate(AnimalSpecies species,AnimalRecipe recipe,AnimalMotion motion,float rateMultiplier)
    {
        float sizeRate=Math.Clamp(MathF.Pow(recipe.Size/species.ReferenceSize,-.35f),.7f,1.4f);
        float natural=motion switch{AnimalMotion.Idle=>.45f,AnimalMotion.Run=>2.7f,AnimalMotion.Flight=>4.5f,_=>1.25f};
        return natural*sizeRate*Bound(rateMultiplier,1,.25f,3);
    }
    private static float Bound(float x,float fallback,float min,float max)=>
        float.IsFinite(x)?Math.Clamp(x,min,max):fallback;
    private static (Quaternion Rotation,Vector3 Scale) Sample(Bone b,AnimalSpecies species,AnimalRecipe recipe,
        AnimalMotion motion,float cycle,float intensity)
    {
            var scale=b.Scale;var rotation=b.Rotation;
            if(b.Kind==Role.Limb&&b.Proximal)scale*=recipe.Limbs;
            if(b.Kind==Role.Horn&&b.Proximal)scale*=recipe.Horns;
            if(motion!=AnimalMotion.Rest)
            {
                float angle=0;Vector3 axis=b.Swing;
                if(b.Kind==Role.Spine&&b.Proximal&&motion==AnimalMotion.Idle)
                {
                    float breath=1+.012f*intensity*MathF.Sin(cycle);
                    scale*=new Vector3(breath,breath,1);
                }
                else if(b.Kind==Role.Spine&&species.Body==AnimalBody.Serpent&&motion is AnimalMotion.Walk or AnimalMotion.Run)
                {axis=b.Yaw;angle=.12f*MathF.Sin(cycle-b.Sequence*.42f);}
                else if(b.Kind==Role.Limb&&motion is AnimalMotion.Walk or AnimalMotion.Run)
                {
                    float amplitude=motion==AnimalMotion.Run?.42f:.23f;
                    float phase=b.Phase+(b.Hind&&species.Body==AnimalBody.Quadruped?(motion==AnimalMotion.Run?MathF.PI:MathF.PI*.5f):0);
                    angle=b.Proximal?amplitude*MathF.Sin(cycle+phase):
                        .09f*MathF.Max(0,MathF.Sin(cycle+phase-.7f));
                }
                else if(b.Kind==Role.Tail)
                {axis=b.Yaw;angle=.07f*MathF.Sin(cycle-b.Sequence*.25f);}
                else if(b.Kind==Role.Wing&&b.Proximal&&motion==AnimalMotion.Flight)
                {axis=b.Flap;angle=(b.Right?-1:1)*.65f*MathF.Sin(cycle);}
                angle*=intensity;
                if(MathF.Abs(angle)>1e-6f&&axis.LengthSquared()>.5f)
                    rotation=(rotation*new Quaternion(axis,angle)).Normalized();
            }
        return (rotation,scale);
    }

    public void Apply(AnimalSpecies species,AnimalRecipe recipe,AnimalMotion motion,float seconds,
        float rateMultiplier=1,float intensity=1)
    {
        float cycle=seconds*CycleRate(species,recipe,motion,rateMultiplier)*MathF.Tau;
        intensity=Bound(intensity,1,0,1.5f);
        foreach(var b in bones)
        {
            var pose=Sample(b,species,recipe,motion,cycle,intensity);
            b.Skeleton.SetBonePoseScale(b.Index,pose.Scale);
            b.Skeleton.SetBonePoseRotation(b.Index,pose.Rotation);
        }
    }

    /// <summary>Bake exactly one seamless in-place cycle. Paths are relative to the
    /// imported model root, so the resulting resource can be used by its AnimationPlayer.</summary>
    public Animation? Bake(Node3D importedRoot,AnimalSpecies species,AnimalRecipe recipe,AnimalMotion motion,
        float rateMultiplier,float intensity,int fps=30)
    {
        if(motion==AnimalMotion.Rest||!Supports(species,motion))return null;
        float length=1/CycleRate(species,recipe,motion,rateMultiplier);
        int steps=Math.Clamp((int)MathF.Ceiling(length*Math.Clamp(fps,12,120)),8,240);
        var animation=new Animation{ResourceName=species.Name+" "+motion,Length=length,
            LoopMode=Animation.LoopModeEnum.Linear,Step=length/steps};
        intensity=Bound(intensity,1,0,1.5f);
        foreach(var b in bones)
        {
            if(b.Kind==Role.Horn)continue;
            string target=importedRoot.GetPathTo(b.Skeleton).ToString()+":"+b.Skeleton.GetBoneName(b.Index);
            var path=new NodePath(target);
            int rotation=animation.AddTrack(Animation.TrackType.Rotation3D);
            animation.TrackSetPath(rotation,path);
            // Keep procedural motion separate from the individual recipe's static
            // limb/horn scales. The imported model/recipe remains the base pose.
            bool breath=motion==AnimalMotion.Idle&&b.Kind==Role.Spine&&b.Proximal;
            int scale=breath?animation.AddTrack(Animation.TrackType.Scale3D):-1;
            if(breath)animation.TrackSetPath(scale,path);
            var first=Sample(b,species,recipe,motion,0,intensity);
            for(int i=0;i<=steps;i++)
            {
                float t=length*i/steps;
                var pose=i==steps?first:Sample(b,species,recipe,motion,MathF.Tau*i/steps,intensity);
                animation.RotationTrackInsertKey(rotation,t,pose.Rotation);
                if(breath)animation.ScaleTrackInsertKey(scale,t,pose.Scale);
            }
        }
        return animation.GetTrackCount()>0?animation:null;
    }
}

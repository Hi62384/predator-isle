using Godot;
using System;

namespace PredatorIsle.Animals;

/// <summary>Continuous regional rest-shape deformation in the animal's model coordinate frame.
/// No stochastic vertex offsets. Rigs retain their bind arrays and longitudinal joint lengths;
/// named limb bones handle length/proportion changes independently.</summary>
public readonly struct AnimalMorph
{
    public readonly Aabb Bounds;
    public readonly AnimalBody Body;
    public readonly bool LongZ;
    public readonly float Condition;
    public readonly float LimbWidth;
    public AnimalMorph(Aabb bounds,AnimalBody body,float condition,float limbWidth)
    {
        Bounds=bounds;Body=body;LongZ=bounds.Size.Z>=bounds.Size.X;
        Condition=condition;LimbWidth=limbWidth;
    }
    private static float Smooth(float lo,float hi,float value)
    {
        float t=Math.Clamp((value-lo)/(hi-lo),0,1);return t*t*(3-2*t);
    }
    public bool HasShape => Math.Abs(Condition-1)>.00001f||Math.Abs(LimbWidth-1)>.00001f;
    public Vector3 Map(Vector3 p)
    {
        if(!HasShape)return p;
        Vector3 c=Bounds.GetCenter(),d=Bounds.Size;
        float h=Math.Max(d.Y,.00001f),wide=Math.Max(LongZ?d.X:d.Z,.00001f);
        float length=Math.Max(LongZ?d.Z:d.X,.00001f);
        float y=(p.Y-Bounds.Position.Y)/h;
        float side=LongZ?p.X-c.X:p.Z-c.Z;
        float axial=LongZ?p.Z-c.Z:p.X-c.X;
        float s=side/(wide*.5f), a=axial/(length*.5f);
        // Preserve head, tail and extremities; condition changes the central body cross-section.
        float axialMask=1-Smooth(.48f,.95f,Math.Abs(a));
        float bodyMask=Smooth(.28f,.53f,y)*(1-Smooth(.87f,1.02f,y))*axialMask;
        if(Body is AnimalBody.Primate or AnimalBody.Bird)
        {
            bodyMask=Smooth(.25f,.46f,y)*(1-Smooth(.72f,.91f,y))*(1-Smooth(.66f,1.0f,Math.Abs(s)));
        }
        else if(Body==AnimalBody.Serpent)
        {
            // A coiled animal does not have a reliable single cross-section. Keep its authored shape.
            if(length<wide*2.5f)return p;
            bodyMask=1-Smooth(.70f,1.0f,Math.Abs(a));
        }
        else if(Body is AnimalBody.Turtle or AnimalBody.Arthropod)
            bodyMask=Smooth(.18f,.43f,y)*axialMask*(1-Smooth(.55f,1f,Math.Abs(s)));
        float delta=(Condition-1)*bodyMask;
        side*=1+delta;
        float centerY=Bounds.Position.Y+h*(Body==AnimalBody.Serpent?.5f:.61f);
        float outY=p.Y+(p.Y-centerY)*delta*.72f;
        // Widen/thin lower limb columns around their own side/fore-aft center,
        // not the entire animal. Fade to the original feet and upper torso.
        if(Body is AnimalBody.Quadruped or AnimalBody.Primate or AnimalBody.Bird)
        {
            float mask=Smooth(.015f,.12f,y)*(1-Smooth(.30f,.54f,y))*Smooth(.15f,.38f,Math.Abs(s))*(1-Smooth(.75f,1f,Math.Abs(a)));
            float limbDelta=(LimbWidth-1)*mask;
            float column=MathF.Sign(s)*wide*.27f;
            side+=(side-column)*limbDelta;
            if(Body==AnimalBody.Quadruped)
            {
                float foreHind=MathF.Sign(a)*length*.28f;
                axial+=(axial-foreHind)*limbDelta*Smooth(.12f,.38f,Math.Abs(a));
            }
        }
        return LongZ?new(c.X+side,outY,c.Z+axial):new(c.X+axial,outY,c.Z+side);
    }

    public static Vector3 Appendage(Vector3 p,Vector3 anchor,float scale) => anchor+(p-anchor)*scale;
}

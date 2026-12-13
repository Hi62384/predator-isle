using Godot;
using System;
using System.Collections.Generic;

namespace PredatorIsle.Blobs;

/// <summary>Small deterministic synthesized biological clips, played only at
/// real mouth/body/contact locations. No external assets, continuous stream
/// synthesis, or more than eight concurrent organism audio players.</summary>
internal sealed class BlobBiologicalAudio
{
    internal enum Kind { Breath,Gurgle,WetStep,Drag,Splash }
    private const int SampleRate=22050,GlobalLimit=8;
    private static int live;
    private static readonly Lazy<byte[][]> Pcm=new(()=>new[]{Make(Kind.Breath),Make(Kind.Gurgle),Make(Kind.WetStep),Make(Kind.Drag),Make(Kind.Splash)});
    private readonly BlobOrganism actor;
    private readonly List<BlobLivingEffects.Anchor> anchors;
    private readonly Random random;
    private AudioStreamPlayer3D? player;
    private AudioStreamWav[]? clips;
    private double nextBreath,lastPhase=-1;
    internal BlobBiologicalAudio(BlobOrganism owner,List<BlobLivingEffects.Anchor> sites)
    {
        actor=owner;anchors=sites;random=new Random(unchecked((int)owner.anatomy["dna"].AsGodotDictionary()["seed"].AsInt64()*991+73));
    }
    internal static byte[] Make(Kind kind)
    {
        double duration=kind switch{Kind.Breath=>.93,Kind.Gurgle=>.72,Kind.WetStep=>.32,Kind.Drag=>.62,_=>.49};
        int count=(int)(duration*SampleRate);var bytes=new byte[count*2];var rng=new Random(193+(int)kind*919);
        double low=0,fast=0,osc=0;
        for(int i=0;i<count;i++)
        {
            double t=(double)i/SampleRate,u=t/duration,white=rng.NextDouble()*2-1;
            low+=(white-low)*.018;fast+=(white-fast)*.17;
            double f=kind switch{Kind.Breath=>48+14*Math.Sin(u*Math.PI),Kind.Gurgle=>68+43*Math.Sin(t*31)+21*Math.Sin(t*79),Kind.WetStep=>120-66*u,Kind.Drag=>46+17*Math.Sin(t*28),_=>92-38*u};
            osc+=Math.Tau*f/SampleRate;
            double tone=Math.Sin(osc)+.22*Math.Sin(osc*2.02),noise=fast*.9+low*.8;
            double envelope=Math.Min(1,u*(kind is Kind.WetStep or Kind.Splash?35:9))*Math.Pow(Math.Max(0,1-u),kind is Kind.WetStep or Kind.Splash?2.6:1.2);
            double sample=kind switch
            {
                Kind.Breath=>noise*(.5+.22*Math.Sin(t*15))+.12*tone,
                Kind.Gurgle=>tone*(.22+.17*Math.Sin(t*37))+.35*noise,
                Kind.WetStep=>tone*.42+noise*.76,
                Kind.Drag=>noise*(.64+.28*Math.Sin(t*57))+.12*tone,
                _=>white*.13+fast*.85+tone*.10
            };
            short value=(short)(Math.Clamp(sample*envelope*.72,-1,1)*32767);
            bytes[i*2]=(byte)value;bytes[i*2+1]=(byte)(value>>8);
        }
        return bytes;
    }
    private void Allocate()
    {
        clips=new AudioStreamWav[Pcm.Value.Length];
        for(int i=0;i<clips.Length;i++)clips[i]=new AudioStreamWav{Format=AudioStreamWav.FormatEnum.Format16Bits,MixRate=SampleRate,Data=Pcm.Value[i],Stereo=false};
        player=new AudioStreamPlayer3D{Name="BiologicalVoice",MaxDistance=28,UnitSize=3,VolumeDb=-16};
        actor.AddChild(player);player.TopLevel=true;live++;
    }
    internal void Update(float distance,BlobContactFeedback.Contact? contact)
    {
        if(DisplayServer.GetName()=="headless")return;
        if(!actor.biological_audio_enabled||!actor.Visible||distance>(player is null?21:29)){Release();return;}
        if(!actor.simulation_enabled||actor.rest_pose_enabled||actor.playback_rate<=0){Stop();return;}
        if(player is null&&live<GlobalLimit)Allocate();
        if(player is null)return;
        double phase=actor.solver.phase;
        if(lastPhase<0||phase<lastPhase)nextBreath=phase+.6+random.NextDouble()*1.8;
        lastPhase=phase;
        if(contact is BlobContactFeedback.Contact hit)
        {
            Play(hit.Water?Kind.Splash:hit.Drag?Kind.Drag:Kind.WetStep,hit.Position,hit.Strength);return;
        }
        if(phase<nextBreath||player.Playing||!actor.solver.idle_enabled)return;
        int mouth=anchors.FindIndex(a=>!a.Vapor&&!a.SurfaceDrip&&a.Bind.Z<.7f);
        var point=mouth>=0?actor.body.ToGlobal(anchors[mouth].Position(actor.solver)):
            actor.GlobalPosition+Vector3.Up*(float)actor.solver.height;
        Play(mouth>=0&&random.NextDouble()>.55?Kind.Gurgle:Kind.Breath,point,.32f);
        nextBreath=phase+2.1+random.NextDouble()*3.3;
    }
    private void Play(Kind kind,Vector3 position,float strength)
    {
        if(player is null||clips is null)return;
        player.Stop();player.GlobalPosition=position;player.Stream=clips[(int)kind];
        double size=actor.anatomy["dna"].AsGodotDictionary()["size"].AsDouble();
        player.PitchScale=(float)Math.Clamp((.91+random.NextDouble()*.20)*Math.Sqrt(1.3/Math.Max(.3,size)),.67,1.28);
        player.VolumeDb=-21+strength*9;player.Play();
    }
    internal void Stop(){if(player is not null&&GodotObject.IsInstanceValid(player))player.Stop();lastPhase=-1;}
    internal void Release()
    {
        if(player is null)return;
        if(GodotObject.IsInstanceValid(player)&&!player.IsQueuedForDeletion()){player.Stop();player.Stream=null;player.QueueFree();}
        player=null;live=Math.Max(0,live-1);lastPhase=-1;
        if(clips is not null)foreach(var clip in clips)clip.Dispose();clips=null;
    }
}

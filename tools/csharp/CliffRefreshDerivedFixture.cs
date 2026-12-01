using Godot;
using PredatorIsle.Rendering;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>Hidden Godot methods must keep subclass dispatch, not take the built-in fast path.</summary>
public partial class CliffRefreshDerivedFixture : CliffNormalSettings
{
    internal CliffRefreshProbeState State {get;set;}=null!;
    public new D uniforms(){State.UniformCalls++;return State.Uniforms;}
    public new A texture_signature(){State.SignatureCalls++;return State.Signature;}
    public new Texture2DArray? build_texture_array(){State.BuildCalls++;return State.Built;}
}

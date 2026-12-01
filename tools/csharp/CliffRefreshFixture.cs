using Godot;
using A=Godot.Collections.Array;
using D=Godot.Collections.Dictionary;

namespace PredatorIsle.Checks;

/// <summary>A custom Resource returns cached containers owned by the fixture.</summary>
public partial class CliffRefreshFixture : Resource
{
    internal CliffRefreshProbeState State {get;set;}=null!;
    public D uniforms(){State.UniformCalls++;return State.Uniforms;}
    public A texture_signature(){State.SignatureCalls++;return State.Signature;}
    public Texture2DArray? build_texture_array(){State.BuildCalls++;return State.Built;}
}

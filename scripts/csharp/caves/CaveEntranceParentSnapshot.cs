using System;
using A=Godot.Collections.Array;

namespace PredatorIsle.Caves;

/// <summary>Shares one immutable parent snapshot among jobs in one entrance batch.</summary>
internal sealed class CaveEntranceParentSnapshot
{
    private readonly object gate=new();
    private A? records;

    internal A? GetOrBuild(Func<A?> build)
    {
        lock(gate)
        {
            CaveJobCancellation.Checkpoint();
            if(records is null)records=build();
            return records;
        }
    }
}

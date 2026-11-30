using Godot;
using PredatorIsle.Terrain;
using System;
using System.Threading.Tasks;

namespace PredatorIsle.Checks;

internal static class TerrainFlightPhysicsChecks
{
    internal static async Task Run(Node3D owner,TerrainPhysicsPreparation preparation,Action<bool,string> require)
    {
        using var shape=TerrainCollision.CreateRingGroundShape(new[]{new Vector3(0,0,0),new Vector3(32,0,0),
            new Vector3(0,0,32),new Vector3(32,0,0),new Vector3(32,0,32),new Vector3(0,0,32)});
        TerrainPhysicsPreparation.InitializeShape(shape);
        await Task.Run(()=>preparation.Prepare(shape));
        using var support=new TerrainFlightPhysics(owner);
        TerrainFlightPhysics.Ground? Ground(Vector2I cell)=>new TerrainFlightPhysics.Ground(
            new Vector3(cell.X*32,cell.X-cell.Y,cell.Y*32),shape,1);
        bool HasGround(Vector2I cell)
        {
            using var query=PhysicsRayQueryParameters3D.Create(new Vector3(cell.X*32+12,1000,cell.Y*32+11),
                new Vector3(cell.X*32+12,-1000,cell.Y*32+11),1);
            using var hit=owner.GetWorld3D().DirectSpaceState.IntersectRay(query);
            return hit.Count>0&&Math.Abs(hit["position"].AsVector3().Y-(cell.X-cell.Y))<.001;
        }
        var center=new Vector2I(100,100);var ahead=center+new Vector2I(4,0);
        support.Update(center,ahead,1,true,_=>true,Ground);
        require(support.Count==18,"Independent physical previews failed to publish the complete bounded ready footprint in one update.");
        foreach(var anchor in new[]{center,ahead})for(int z=-1;z<=1;z++)for(int x=-1;x<=1;x++)
            require(HasGround(anchor+new Vector2I(x,z)),"A ready exact support cell waited for visual upload or had wrong physical height.");
        support.Update(center,ahead,1,true,_=>true,_=>null);
        require(support.Count==18&&HasGround(center),"Evicting a numerical cache entry removed still-required exact physical support.");
        support.Update(center,ahead,1,true,cell=>cell!=center,Ground);
        require(!support.Contains(center)&&!HasGround(center)&&HasGround(center+Vector2I.Right),
            "A committed cave/terrain owner failed to remove only its temporary physical support.");
        support.Update(center,ahead,2,true,_=>true,_=>null);
        require(support.Count==0&&!HasGround(center+Vector2I.Right),"Source invalidation retained stale physical ground.");
        for(int step=0;step<16;step++)
        {
            center+=new Vector2I(5,-1);ahead=center+new Vector2I(4,0);
            support.Update(center,ahead,2,true,_=>true,Ground);
            require(support.Count==18&&HasGround(center),"Exploration lost ground or exceeded the two-footprint support bound.");
            await owner.ToSignal(owner.GetTree(),SceneTree.SignalName.ProcessFrame);
        }
        support.Update(center,ahead,2,false,_=>true,Ground);
        require(support.Count==0&&!HasGround(center),"Disabling terrain collision left a temporary preview collider active.");
        support.Update(center,ahead,3,true,_=>true,Ground);support.Dispose();
        require(support.Count==0&&!HasGround(center),"Shutdown left a temporary physical support body active.");
    }
}

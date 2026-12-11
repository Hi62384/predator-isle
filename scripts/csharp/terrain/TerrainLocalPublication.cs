using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PredatorIsle.Terrain;

/// <summary>Replace the overlap/boundary dependency closure, retaining every other published owner.</summary>
internal static class TerrainLocalPublication
{
    private readonly record struct Rectangle(double X0,double Z0,double X1,double Z1)
    {
        public double Area=>(X1-X0)*(Z1-Z0);
        public bool Overlaps(Rectangle b)=>X0<b.X1&&X1>b.X0&&Z0<b.Z1&&Z1>b.Z0;
        public bool Touches(Rectangle b)=>((X1==b.X0||X0==b.X1)&&Math.Min(Z1,b.Z1)>Math.Max(Z0,b.Z0))||((Z1==b.Z0||Z0==b.Z1)&&Math.Min(X1,b.X1)>Math.Max(X0,b.X0));
        public double IntersectionArea(Rectangle b)=>Math.Max(0,Math.Min(X1,b.X1)-Math.Max(X0,b.X0))*Math.Max(0,Math.Min(Z1,b.Z1)-Math.Max(Z0,b.Z0));
    }
    /// <summary>A single full child takes exactly one immediate-parent cell.
    /// The remaining parent's immutable sample lattice can be remasked.
    /// Other cases retain the conservative general replacement closure.</summary>
    internal readonly record struct CellTransfer(TerrainRingLayout.Patch Parent,
        TerrainRingLayout.Patch Child,TerrainRingLayout.Patch Remainder);

    internal static bool TryCellTransfer(TerrainRingLayout.Patch[] published,
        TerrainRingLayout.Patch child,out CellTransfer transfer)
    {
        transfer=default;
        if(!child.Hole.Empty||child.Key.Z<0)return false;
        var parentKey=TerrainRingLayout.Parent(child.Key);
        TerrainRingLayout.Patch? owner=null;
        foreach(var patch in published)
        {
            if(patch.Key==child.Key)return false;
            if(patch.Key==parentKey)owner=patch;
        }
        if(owner is not {} parent||parent.Size!=child.Size*TerrainRingLayout.Nesting)return false;
        int x=child.Key.X-parent.Key.X*TerrainRingLayout.Nesting;
        int z=child.Key.Y-parent.Key.Y*TerrainRingLayout.Nesting;
        if(x<0||x>=TerrainRingLayout.Nesting||z<0||z>=TerrainRingLayout.Nesting||
            parent.Hole.Covers(x,z))return false;
        uint covered=parent.Hole.CoveredBits|(1u<<(z*TerrainRingLayout.Nesting+x));
        // A completely replaced parent already has a minimal ordinary closure.
        if(covered==TerrainRingResidency.AllCells)return false;
        var remainder=parent with
        {
            Hole=TerrainRingLayout.Mask.FromVisible(TerrainRingResidency.AllCells&~covered),
            ExactGroundCells=parent.LocalGround?parent.ExactGroundCells&~covered:parent.ExactGroundCells
        };
        var region=new Rectangle(child.OriginX,child.OriginZ,child.OriginX+child.Size,child.OriginZ+child.Size);
        Span<Rect2> scratch=stackalloc Rect2[TerrainRingLayout.Nesting*TerrainRingLayout.Nesting];
        foreach(var other in published)
        {
            if(other==parent)continue;
            if(other.OriginX>region.X1||other.OriginX+other.Size<region.X0||
                other.OriginZ>region.Z1||other.OriginZ+other.Size<region.Z0)continue;
            foreach(var rect in scratch[..other.CopyOwnedRegions(scratch)])
            {
                var world=new Rectangle(other.OriginX+rect.Position.X,other.OriginZ+rect.Position.Y,
                    other.OriginX+rect.End.X,other.OriginZ+rect.End.Y);
                if(region.Overlaps(world)||Math.Abs(child.Key.Z-other.Key.Z)>1&&region.Touches(world))return false;
            }
        }
        transfer=new(parent,child,remainder);return true;
    }

    // A completed old request may still be a valid local delta against a new
    // requested cut. Keep all new exact owners that remain requested, and
    // prove that every removed owner's intersection with the latest target
    // remains covered. Numerical/source compatibility is checked by caller.
    internal static bool CanRebase(TerrainRingLayout.Patch[] published,
        TerrainRingLayout.Patch[] proposed,TerrainRingLayout.Patch[] requested)
    {
        var previous=published.ToHashSet();var target=requested.ToHashSet();
        var next=proposed.ToHashSet();
        // A remasked remainder is not necessarily the final requested parent.
        // Accept it only if the exact retained immediate-child transfer can
        // be reconstructed from the old cut and the child is still requested.
        foreach(var patch in proposed)
        {
            if(previous.Contains(patch)||target.Contains(patch))continue;
            bool proved=proposed.Any(child=>target.Contains(child)&&!previous.Contains(child)&&
                TryCellTransfer(published,child,out var transfer)&&transfer.Remainder==patch&&
                !next.Contains(transfer.Parent));
            if(!proved)return false;
        }
        var removed=published.Where(p=>!next.Contains(p)).ToArray();
        if(removed.Length==0)return true;
        Rectangle[] Regions(TerrainRingLayout.Patch p)=>p.OwnedRegions().Select(r=>
            new Rectangle(p.OriginX+r.Position.X,p.OriginZ+r.Position.Y,
                p.OriginX+r.End.X,p.OriginZ+r.End.Y)).ToArray();
        bool Nearby(TerrainRingLayout.Patch a,TerrainRingLayout.Patch b)=>
            a.OriginX<b.OriginX+b.Size&&a.OriginX+a.Size>b.OriginX&&
            a.OriginZ<b.OriginZ+b.Size&&a.OriginZ+a.Size>b.OriginZ;
        foreach(var old in removed)
        {
            var oldRegions=Regions(old);
            var successors=proposed.Where(p=>Nearby(old,p)).SelectMany(Regions).ToArray();
            foreach(var desired in requested)
            {
                if(!Nearby(old,desired))continue;
                foreach(var a in oldRegions)foreach(var b in Regions(desired))
                {
                    if(!a.Overlaps(b))continue;
                    var overlap=new Rectangle(Math.Max(a.X0,b.X0),Math.Max(a.Z0,b.Z0),
                        Math.Min(a.X1,b.X1),Math.Min(a.Z1,b.Z1));
                    double remaining=overlap.Area;
                    foreach(var replacement in successors)remaining-=overlap.IntersectionArea(replacement);
                    if(remaining>0.0001)return false;
                }
            }
        }
        return true;
    }

    internal static TerrainRingLayout.Patch[]? Select(TerrainRingLayout.Patch[] published,TerrainRingLayout.Patch[] requested,HashSet<TerrainRingLayout.Patch> ready,Func<bool>? cancelled=null, int additionBudget=int.MaxValue, HashSet<TerrainRingLayout.Patch>? entranceGroup=null,
        IReadOnlyList<HashSet<TerrainRingLayout.Patch>>? entranceGroups=null,
        bool retireObsolete=false,HashSet<TerrainRingLayout.Patch>? protectedOwners=null,
        HashSet<TerrainRingLayout.Patch>? forbiddenOwners=null)
    {
        var groups=entranceGroups??(entranceGroup is null?Array.Empty<HashSet<TerrainRingLayout.Patch>>():new[]{entranceGroup});
        var regions=new Dictionary<TerrainRingLayout.Patch,Rectangle[]>();
        Rectangle[] Regions(TerrainRingLayout.Patch p)
        {if(!regions.TryGetValue(p,out var result))regions[p]=result=p.OwnedRegions().Select(r=>new Rectangle(p.OriginX+r.Position.X,p.OriginZ+r.Position.Y,p.OriginX+r.End.X,p.OriginZ+r.End.Y)).ToArray();return result;}
        // Reject disjoint bounding envelopes before enumerating partial-hole
        // ownership rectangles. Cache exact pair answers for the duration of
        // this publication transaction; repeated dependency closures then
        // reuse the same proof without rebuilding LINQ enumerations.
        var overlapping=new Dictionary<(TerrainRingLayout.Patch,TerrainRingLayout.Patch),bool>();
        var touching=new Dictionary<(TerrainRingLayout.Patch,TerrainRingLayout.Patch),bool>();
        static bool EnvelopesMeet(TerrainRingLayout.Patch a,TerrainRingLayout.Patch b,bool strict)
        {
            if(strict)
                return a.OriginX<b.OriginX+b.Size&&a.OriginX+a.Size>b.OriginX&&
                    a.OriginZ<b.OriginZ+b.Size&&a.OriginZ+a.Size>b.OriginZ;
            return a.OriginX<=b.OriginX+b.Size&&a.OriginX+a.Size>=b.OriginX&&
                a.OriginZ<=b.OriginZ+b.Size&&a.OriginZ+a.Size>=b.OriginZ;
        }
        bool Overlap(TerrainRingLayout.Patch a,TerrainRingLayout.Patch b)
        {
            if(!EnvelopesMeet(a,b,true))return false;
            if(overlapping.TryGetValue((a,b),out bool cached))return cached;
            var left=Regions(a);var right=Regions(b);
            bool hit=false;
            foreach(var x in left)
            {
                foreach(var y in right)if(x.Overlaps(y)){hit=true;break;}
                if(hit)break;
            }
            overlapping[(a,b)]=hit;return hit;
        }
        // A tile key identifies one mesh, even when two ownership variants do not overlap.
        bool Conflicts(TerrainRingLayout.Patch a,TerrainRingLayout.Patch b)=>a.Key==b.Key||Overlap(a,b);
        bool Touch(TerrainRingLayout.Patch a,TerrainRingLayout.Patch b)
        {
            if(!EnvelopesMeet(a,b,false))return false;
            if(touching.TryGetValue((a,b),out bool cached))return cached;
            var left=Regions(a);var right=Regions(b);
            bool hit=false;
            foreach(var x in left)
            {
                foreach(var y in right)if(x.Touches(y)){hit=true;break;}
                if(hit)break;
            }
            touching[(a,b)]=hit;return hit;
        }
        bool CoversRetiredOwners(HashSet<TerrainRingLayout.Patch> retired, HashSet<TerrainRingLayout.Patch> replacements)
        {
            // Only the part inside the new view needs a successor. Requiring
            // coverage outside it holds a retiring edge tile until the final swap.
            foreach (var old in retired)
                foreach (var target in requested)
                    if (Overlap(old,target) && !replacements.Contains(target)) return false;
            return true;
        }
        var original=new HashSet<TerrainRingLayout.Patch>(published);var accepted=new HashSet<TerrainRingLayout.Patch>(published);
        // Retiring disjoint old ground is a separate bounded transaction, not
        // a hidden side effect of every addition. Until new local support is
        // visible the caller retains the conservative distant-flight fallback.
        bool Protected(TerrainRingLayout.Patch patch)=>protectedOwners?.Contains(patch)==true;
        bool? protectedTransaction=null;
        int maximumPublished = Math.Max(published.Length, requested.Length * 2);
        // Near owners get the first opportunity. Disjoint distant closures can also complete.
        int added = 0;
        // Keep scratch local to this synchronous selection. Do not allocate
        // closures, LINQ iterators, and new membership sets for every owner
        // considered by every expansion of the dependency closure.
        var additions=new HashSet<TerrainRingLayout.Patch>();
        var removals=new HashSet<TerrainRingLayout.Patch>();
        var mixed=new List<TerrainRingLayout.Patch>(published.Length+requested.Length);
        bool HasIncomingConflict(TerrainRingLayout.Patch old)
        {
            foreach(var p in additions)if(Conflicts(old,p))return true;
            return false;
        }
        bool HasRetiringConflict(TerrainRingLayout.Patch next)
        {
            foreach(var p in removals)if(Conflicts(p,next))return true;
            return false;
        }
        bool HasRequestedConflict(TerrainRingLayout.Patch old)
        {
            foreach(var next in requested)if(Conflicts(old,next))return true;
            return false;
        }
        foreach(var seed in requested)
        {
            if(cancelled?.Invoke()==true)throw new OperationCanceledException();
            if(accepted.Contains(seed))continue;
            if(!ready.Contains(seed))continue;
            additions.Clear();removals.Clear();additions.Add(seed);
            bool valid=true,changed=true;
            while(changed&&valid)
            {
                changed=false;
                foreach(var group in groups)
                {
                    if(!additions.Overlaps(group))continue;
                    foreach(var tile in group)
                    {
                        if(accepted.Contains(tile)||additions.Contains(tile))continue;
                        if(!ready.Contains(tile)){valid=false;break;}
                        additions.Add(tile);changed=true;
                    }
                    if(!valid)break;
                }
                if(!valid)break;
                foreach(var old in accepted)if(!removals.Contains(old)&&HasIncomingConflict(old)){removals.Add(old);changed=true;}
                foreach(var next in requested)if(!additions.Contains(next)&&HasRetiringConflict(next))
                {if(!ready.Contains(next)&&!accepted.Contains(next)){valid=false;break;}additions.Add(next);changed=true;}
                if(!valid)break;
                // Preserve the exact former Distinct ordering and snapshot:
                // removals may grow while this mixed cut is inspected.
                mixed.Clear();
                foreach(var patch in accepted)if(!removals.Contains(patch))mixed.Add(patch);
                foreach(var patch in additions)if(!accepted.Contains(patch)||removals.Contains(patch))mixed.Add(patch);
                // Retained neighbors already passed the edge check in the visible cut.
                foreach(var incoming in additions)
                {
                    foreach(var neighbor in mixed)
                    {
                        if(Math.Abs(incoming.Key.Z-neighbor.Key.Z)<=1 || !Touch(incoming,neighbor))continue;
                        if(additions.Contains(neighbor)){valid=false;break;}
                        if(removals.Add(neighbor))changed=true;
                    }
                    if(!valid)break;
                }
                if(cancelled?.Invoke()==true)throw new OperationCanceledException();
            }
            if(!valid)continue;
            if(forbiddenOwners is not null&&(additions.Overlaps(forbiddenOwners)||removals.Overlaps(forbiddenOwners)))continue;
            bool affected=additions.Any(Protected)||removals.Any(Protected);
            // An entrance or its immediate seam support gets its own atomic
            // transaction, never mixed with an unrelated already-ready owner.
            if(protectedTransaction.HasValue&&(affected||protectedTransaction.Value))continue;
            if (removals.Count == 0)
            {
                // A long flight can put the nearby grid outside the old cut.
                // Publish independent ready owners while retaining old ground.
                if (accepted.Count + additions.Count > maximumPublished) continue;
            }
            else
            {
                if (!CoversRetiredOwners(removals, additions)) continue;
            }
            accepted.ExceptWith(removals);accepted.UnionWith(additions);
            protectedTransaction=affected;
            added += additions.Count;
            if(affected||added>=additionBudget)break;
        }
        if(added==0&&retireObsolete)
        {
            foreach(var old in published)
            {
                if(cancelled?.Invoke()==true)throw new OperationCanceledException();
                if(Protected(old)||forbiddenOwners?.Contains(old)==true||HasRequestedConflict(old))continue;
                accepted.Remove(old);
                if(++added>=additionBudget)break;
            }
        }
        if(accepted.SetEquals(original))return null;
        return accepted.OrderBy(p=>p.Key.Z).ThenBy(p=>p.Key.Y).ThenBy(p=>p.Key.X).ToArray();
    }
}

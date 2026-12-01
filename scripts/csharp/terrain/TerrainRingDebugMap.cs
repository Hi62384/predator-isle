using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PredatorIsle.Terrain;

/// <summary>Optional overhead owner map; no node or draw work when disabled.</summary>
public partial class TerrainRingDebugMap:Control
{
    private TerrainRingLayout.Plan? requested,committed;
    private Vector2 focus;
    private static readonly Color[] RingColors={new(.25f,.85f,.45f),new(.3f,.65f,.95f),new(.92f,.65f,.26f),new(.66f,.45f,.9f)};
    private HashSet<Vector3I> staged=new(),previews=new();
    internal Action? ExportReport;
    internal void SetSnapshot(TerrainRingLayout.Plan? next,TerrainRingLayout.Plan? published,Vector2 player,
        IEnumerable<Vector3I> stagedKeys,IEnumerable<Vector3I> previewKeys)
    {
        var nextStaged=stagedKeys.ToHashSet();var nextPreviews=previewKeys.ToHashSet();
        if(ReferenceEquals(requested,next)&&ReferenceEquals(committed,published)&&focus==player&&
            staged.SetEquals(nextStaged)&&previews.SetEquals(nextPreviews))return;
        requested=next;committed=published;focus=player;staged=nextStaged;previews=nextPreviews;QueueRedraw();
    }
    public override void _UnhandledKeyInput(InputEvent @event)
    {
        if(@event is InputEventKey{Pressed:true,Echo:false,CtrlPressed:true,ShiftPressed:true,Keycode:Key.F9})
        {ExportReport?.Invoke();GetViewport().SetInputAsHandled();}
    }
    public override void _Draw()
    {
        if(requested?.Residency is not {} state)return;
        var byKey=new Dictionary<Vector3I,TerrainRingLayout.Patch>();
        foreach(var patch in requested.Patches)byKey[patch.Key]=patch;
        var publishedByKey=committed?.Patches.ToDictionary(p=>p.Key)??new Dictionary<Vector3I,TerrainRingLayout.Patch>();
        var desired=requested.Patches.ToHashSet();
        int retained=publishedByKey.Values.Count(p=>!desired.Contains(p));
        DrawString(ThemeDB.FallbackFont,new Vector2(0,157),
            $"Dim: requested | solid: committed | orange: fallback ({retained}) | cyan: staged ({staged.Count}) | pink: preview ({previews.Count})",
            HorizontalAlignment.Left,-1,11,Colors.White);
        DrawString(ThemeDB.FallbackFont,new Vector2(0,171),"Ctrl+Shift+F9: export terrain report",HorizontalAlignment.Left,-1,11,Colors.White);
        for(int level=0;level<=requested.OuterRings;level++)
        {
            var window=state.At(level);float side=level==3?104:100;
            float tile=side/(window.Radius*2+1);
            var origin=new Vector2(level*122,20);
            DrawRect(new Rect2(origin-new Vector2(4,20),new Vector2(116,143)),new Color(.04f,.05f,.08f,.86f));
            DrawString(ThemeDB.FallbackFont,origin-new Vector2(0,6),$"R{level+1} · {requested.BaseSize*TerrainRingResidency.Size(level)/32:0}m",HorizontalAlignment.Left,-1,12,Colors.White);
            foreach(var cell in window.Cells())
            {
                var corner=origin+new Vector2(cell.X-window.MinX,cell.Z-window.MinZ)*tile;
                var rect=new Rect2(corner,Vector2.One*tile);
                var key=new Vector3I(cell.X,cell.Z,level);
                void DrawPatch(TerrainRingLayout.Patch patch,Color color)
                {
                    if(patch.Hole.Empty)DrawRect(rect,color);
                    else for(int z=0;z<5;z++)for(int x=0;x<5;x++)
                        if(!patch.Hole.Covers(x,z))DrawRect(new Rect2(corner+new Vector2(x,z)*tile/5,Vector2.One*tile/5),color);
                }
                if(byKey.TryGetValue(key,out var patch))DrawPatch(patch,new Color(RingColors[level].R,RingColors[level].G,RingColors[level].B,.25f));
                if(publishedByKey.TryGetValue(key,out var actual))DrawPatch(actual,desired.Contains(actual)?RingColors[level]:Colors.Orange);
                DrawRect(rect,new Color(0,0,0,.65f),false,1);
                if(staged.Contains(key))DrawRect(rect,Colors.Cyan,false,1);
                if(previews.Contains(key))DrawRect(rect,Colors.HotPink,false,2);
            }
            DrawRect(new Rect2(origin+Vector2.One*window.Radius*tile,Vector2.One*tile),Colors.White,false,2);
            if(committed?.Residency is {} published)
            {
                var old=published.At(level);
                DrawRect(new Rect2(origin+new Vector2(old.Anchor.X-window.MinX,old.Anchor.Z-window.MinZ)*tile,Vector2.One*tile),Colors.Orange,false,2);
            }
            float span=(float)(requested.BaseSize*TerrainRingResidency.Size(level)/32);
            var player=origin+(focus/span-new Vector2(window.MinX,window.MinZ))*tile;
            DrawCircle(player,3,Colors.White);
            DrawString(ThemeDB.FallbackFont,origin+new Vector2(0,side+14),$"({window.Anchor.X},{window.Anchor.Z})",HorizontalAlignment.Left,-1,11,Colors.White);
        }
    }
}

namespace LumiBar;

internal readonly record struct ScreenRect(int Left,int Top,int Right,int Bottom);
internal readonly record struct TaskbarItem(ScreenRect Bounds,bool Tray);
internal readonly record struct TaskbarSpaceResult(int Left,int Right);
internal static class TaskbarSpace
{
    internal static bool TryRoundBounds(double left,double top,double right,double bottom,out ScreenRect bounds)
    {
        bounds=default;
        if(!double.IsFinite(left)||!double.IsFinite(top)||!double.IsFinite(right)||!double.IsFinite(bottom)||
           left<int.MinValue||top<int.MinValue||right>int.MaxValue||bottom>int.MaxValue||right<=left||bottom<=top)return false;
        bounds=new((int)Math.Floor(left),(int)Math.Floor(top),(int)Math.Ceiling(right),(int)Math.Ceiling(bottom));
        return true;
    }

    internal static TaskbarSpaceResult? Measure(ScreenRect bar,IReadOnlyList<TaskbarItem> items,bool recognizedFrame)
    {
        if(!recognizedFrame||bar.Right<=bar.Left||bar.Bottom<=bar.Top)return null;
        var visible=items.Where(x=>x.Bounds.Right>x.Bounds.Left&&x.Bounds.Bottom>x.Bounds.Top&&x.Bounds.Right>bar.Left&&x.Bounds.Left<bar.Right&&x.Bounds.Top<bar.Bottom&&x.Bounds.Bottom>bar.Top).ToList();
        var tray=visible.Where(x=>x.Tray).ToList();var buttons=visible.Where(x=>!x.Tray).ToList();
        if(tray.Count==0||buttons.Count==0)return null;
        var right=Math.Clamp(tray.Min(x=>x.Bounds.Left),bar.Left,bar.Right);
        var left=Math.Clamp(buttons.Max(x=>x.Bounds.Right),bar.Left,bar.Right);
        return new(Math.Min(left,right),right);
    }
}

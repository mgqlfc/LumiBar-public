namespace LumiBar;

internal static class HoverPlacement
{
    internal static ScreenRect Place(ScreenRect workArea,ScreenRect anchor,int width,int height,int gap)
    {
        width=Math.Clamp(width,1,Math.Max(1,workArea.Right-workArea.Left));
        height=Math.Clamp(height,1,Math.Max(1,workArea.Bottom-workArea.Top));
        var x=Math.Clamp(anchor.Left+(anchor.Right-anchor.Left-width)/2,workArea.Left,Math.Max(workArea.Left,workArea.Right-width));
        var above=anchor.Top-height-gap;
        var below=anchor.Bottom+gap;
        var y=above>=workArea.Top||below+height>workArea.Bottom?above:below;
        y=Math.Clamp(y,workArea.Top,Math.Max(workArea.Top,workArea.Bottom-height));
        return new(x,y,x+width,y+height);
    }
}

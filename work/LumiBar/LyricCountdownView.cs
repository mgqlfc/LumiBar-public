using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;

namespace LumiBar;

internal sealed class LyricCountdownView : StackPanel
{
    private const double Size=5;
    private readonly RectangleGeometry[] _clips=new RectangleGeometry[3];
    private double _progress=-1;

    internal LyricCountdownView(bool intro,Brush? fill=null)
    {
        Orientation=Orientation.Horizontal;Spacing=5;Height=22;Opacity=0;IsHitTestVisible=false;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(this,intro?"前奏倒计时":"间奏倒计时");
        for(var i=0;i<_clips.Length;i++)
        {
            var dot=new Grid{Width=Size,Height=Size,VerticalAlignment=VerticalAlignment.Center};
            dot.Children.Add(new Ellipse{Fill=Ui.Brush(ColorHelper.FromArgb(72,128,128,142))});
            _clips[i]=new RectangleGeometry();
            dot.Children.Add(new Ellipse{Fill=fill??Ui.AccentBrush(),Clip=_clips[i]});
            Children.Add(dot);
        }
    }

    internal void SetProgress(double progress)
    {
        Opacity=1;
        if(Math.Abs(progress-_progress)<.001)return;
        _progress=progress;
        for(var i=0;i<_clips.Length;i++)_clips[i].Rect=new Rect(0,0,Size*Math.Clamp(progress*3-i,0,1),Size);
    }
}

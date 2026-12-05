using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Runtime.InteropServices.WindowsRuntime;
namespace LumiBar;

// A capsule keeps the original noise image across slot-width changes.
internal sealed class GlassDither:Grid
{
    private readonly Image _image=new(){Stretch=Stretch.Fill};
    private bool _ready;
    private int _width,_height;
    private static readonly Dictionary<(int,int),WeakReference<WriteableBitmap>> Images=[];
    internal GlassDither(bool followElementTheme=true)
    {
        IsHitTestVisible=false;
        Children.Add(_image);
        if(followElementTheme)ActualThemeChanged+=(_,_)=>Theme();
        Loaded+=(_,_)=>{if(followElementTheme)Theme();Update();};
        SizeChanged+=(_,_)=>{if(IsLoaded)Update();};
    }
    private void Theme()=>Opacity=Height==CapsuleGeometry.Height?.18:ActualTheme==ElementTheme.Light?.18:.65;
    private void Update()
    {
        if(ActualWidth<1||ActualHeight<1||_ready&&Height==CapsuleGeometry.Height)return;
        var scale=XamlRoot?.RasterizationScale??1;
        var w=Math.Clamp((int)Math.Ceiling(ActualWidth*scale),64,1024);
        var h=Math.Clamp((int)Math.Ceiling(ActualHeight*scale),64,1024);
        if(_ready&&w<=_width*1.8&&h<=_height*1.8)return;
        _ready=true;_width=w;_height=h;
        if(Images.TryGetValue((w,h),out var cached)&&cached.TryGetTarget(out var shared)){_image.Source=shared;return;}
        var pixels=new byte[w*h*4];uint seed=0x6d2b79f5;
        for(var i=0;i<pixels.Length;i+=4){seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;var value=(byte)((seed&1)==0?0:5);pixels[i]=pixels[i+1]=pixels[i+2]=value;pixels[i+3]=5;}
        var bitmap=new WriteableBitmap(w,h);using(var stream=bitmap.PixelBuffer.AsStream())stream.Write(pixels);bitmap.Invalidate();_image.Source=bitmap;
        if(Images.Count>=16)Images.Clear();Images[(w,h)]=new(bitmap);
    }
}

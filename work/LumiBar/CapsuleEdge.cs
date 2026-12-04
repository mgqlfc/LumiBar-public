using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using System.Buffers;
using System.Runtime.InteropServices.WindowsRuntime;

namespace LumiBar;

internal sealed class CapsuleEdge:Grid
{
    private readonly Image _image=new(){Stretch=Stretch.Fill};
    private readonly CapsuleEdgePixels _pixels=new();
    private (double Width,double Height,double Scale,bool Dark)? _key;
    private XamlRoot? _xamlRoot;

    internal CapsuleEdge()
    {
        IsHitTestVisible=false;
        Children.Add(_image);
        Loaded+=(_,_)=>
        {
            AttachXamlRoot();
            Draw();
        };
        Unloaded+=(_,_)=>DetachXamlRoot();
        SizeChanged+=(_,_)=>Draw();
        ActualThemeChanged+=(_,_)=>Draw();
    }

    private void AttachXamlRoot()
    {
        var current=XamlRoot;
        if(ReferenceEquals(_xamlRoot,current))return;
        DetachXamlRoot();
        _xamlRoot=current;
        if(_xamlRoot!=null)_xamlRoot.Changed+=OnXamlRootChanged;
    }

    private void DetachXamlRoot()
    {
        if(_xamlRoot==null)return;
        _xamlRoot.Changed-=OnXamlRootChanged;
        _xamlRoot=null;
    }

    private void OnXamlRootChanged(XamlRoot sender,XamlRootChangedEventArgs args)=>Draw();

    private void Draw()
    {
        // Keep the original bitmap bounds, including its fractional-DPI
        // coverage column, while the native window follows integer pixels.
        var scale=XamlRoot?.RasterizationScale??1;
        var width=ActualWidth*scale;
        var height=ActualHeight*scale;
        var w=(int)Math.Ceiling(width);
        var h=(int)Math.Ceiling(height);
        if(w<14||h<14)return;
        var dark=ActualTheme==ElementTheme.Dark;
        var key=(width,height,scale,dark);
        if(_key==key)return;
        var length=w*h*4;
        var pixels=ArrayPool<byte>.Shared.Rent(length);
        try
        {
            _pixels.Draw(pixels.AsSpan(0,length),width,height,scale,dark);
            var bitmap=new WriteableBitmap(w,h);
            using(var stream=bitmap.PixelBuffer.AsStream())stream.Write(pixels,0,length);
            bitmap.Invalidate();
            _image.Source=bitmap;
            _key=key;
        }
        finally{ArrayPool<byte>.Shared.Return(pixels);}
    }
}

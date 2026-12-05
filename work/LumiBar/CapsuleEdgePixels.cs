using System.Runtime.InteropServices;

namespace LumiBar;

// Build the original full-size image, with no image-processor scaling of the
// ends. At a fixed pixel height only the flat center columns repeat.
internal sealed class CapsuleEdgePixels
{
    private (int Width,int Height,double PixelHeight,double Scale,bool Dark)? _key;
    private readonly Dictionary<double,byte[]> _strips=[];
    private byte[] _leftAndCenter=[];
    internal int RasterizeCount { get; private set; }

    internal void Draw(Span<byte> pixels,double width,double height,double scale,bool dark)
    {
        var w=(int)Math.Ceiling(width);
        var h=(int)Math.Ceiling(height);
        var end=(int)Math.Ceiling((CapsuleGeometry.Gutter+CapsuleGeometry.Radius)*scale)+1;
        var stripWidth=2*end+1;
        if(w<=stripWidth)
        {
            Rasterize(pixels,w,h,width,height,scale,dark);
            return;
        }

        // The left cap and flat center are invariant with width. The far
        // cap needs the exact coverage phase, including tiny WinUI offsets.
        var phase=width-w;
        var sampleWidth=stripWidth+phase;
        var key=(stripWidth,h,height,scale,dark);
        if(_key!=key)
        {
            _strips.Clear();
            _leftAndCenter=new byte[(end+1)*h*4];
            Rasterize(_leftAndCenter,end+1,h,sampleWidth,height,scale,dark);
            _key=key;
        }
        if(!_strips.TryGetValue(phase,out var rightStrip))
        {
            rightStrip=new byte[end*h*4];
            Rasterize(rightStrip,end,h,sampleWidth,height,scale,dark,end+1);
            RasterizeCount++;
            if(_strips.Count>=512)_strips.Remove(_strips.Keys.First());
            _strips.Add(phase,rightStrip);
        }

        var endBytes=end*4;
        var centerBytes=(w-2*end)*4;
        var leftStride=endBytes+4;
        for(var y=0;y<h;y++)
        {
            var source=_leftAndCenter.AsSpan(y*leftStride,leftStride);
            var row=pixels.Slice(y*w*4,w*4);
            source[..endBytes].CopyTo(row);
            var center=MemoryMarshal.Read<uint>(source.Slice(endBytes,4));
            MemoryMarshal.Cast<byte,uint>(row.Slice(endBytes,centerBytes)).Fill(center);
            rightStrip.AsSpan(y*endBytes,endBytes).CopyTo(row[(endBytes+centerBytes)..]);
        }
    }

    internal static void Rasterize(Span<byte> pixels,int w,int h,double width,double height,double scale,bool dark,int offset=0)
    {
        for(var y=0;y<h;y++)
        for(var x=0;x<w;x++)
        {
            double alpha=0,white=0;
            for(var sy=0;sy<4;sy++)
            for(var sx=0;sx<4;sx++)
            {
                var px=offset+x+(sx+.5)/4;
                var py=y+(sy+.5)/4;
                var d=CapsuleGeometry.Distance(px,py,width,height,scale);
                var ds=CapsuleGeometry.Distance(px,py-.55*scale,width,height,scale);
                var shadow=(dark?.08:.07)*Math.Exp(-Math.Pow(Math.Max(0,ds)/(1.1*scale),2)/2)*Math.Clamp(d+.5,0,1);
                var light=(dark?.13:.22)*(1-py/height)*Math.Exp(-Math.Pow((d+.7*scale)/(.65*scale),2))*Math.Clamp(.5-d,0,1);
                alpha+=(light+shadow*(1-light))/16;
                white+=light/16;
            }
            var i=(y*w+x)*4;
            var gray=(byte)Math.Clamp((int)Math.Round(white*255),0,255);
            pixels[i]=pixels[i+1]=pixels[i+2]=gray;
            pixels[i+3]=(byte)Math.Clamp((int)Math.Round(alpha*255),0,255);
        }
    }
}

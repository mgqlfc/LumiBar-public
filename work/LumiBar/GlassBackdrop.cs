using Microsoft.UI;
using Microsoft.UI.Composition;
using Microsoft.UI.Composition.SystemBackdrops;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Controls;

namespace LumiBar;
internal sealed partial class GlassBackdrop : SystemBackdrop
{
    private DesktopAcrylicController? _controller;
    private BrushTarget? _brushTarget;
    private Windows.UI.Composition.CompositionBrush? _source;
    [WinRT.GeneratedWinRTExposedType]
    private sealed partial class BrushTarget : ICompositionSupportsSystemBackdrop
    {
        private Action<Windows.UI.Composition.CompositionBrush?>? _changed;
        private Windows.UI.Composition.CompositionBrush? _brush;
        internal BrushTarget(Action<Windows.UI.Composition.CompositionBrush?> changed){_changed=changed;}
        public Windows.UI.Composition.CompositionBrush SystemBackdrop{get=>_brush!;set{if(_changed==null)return;_brush=value;_changed(value);}}
        internal void Detach(){_changed=null;_brush=null;}
    }
    private readonly FrameworkElement _root;
    private readonly bool _capsule;
    private readonly string _name;
    private readonly Border _densityWash;
    private ElementTheme? _materialTheme;
    private ICompositionSupportsSystemBackdrop? _target;
    private Windows.UI.Composition.CompositionMaskBrush? _mask;
    private Windows.UI.Composition.CompositionVisualSurface? _maskSurface;
    private Windows.UI.Composition.ShapeVisual? _maskVisual;
    private Windows.UI.Composition.CompositionRoundedRectangleGeometry? _geometry;
    private Windows.UI.Composition.CompositionColorBrush? _coverage;
    private Windows.UI.Composition.CompositionSpriteShape? _shape;
    private Windows.UI.Composition.CompositionSurfaceBrush? _surfaceBrush;
    private TaskCompletionSource<bool>? _pendingFade;
    private XamlRoot? _xamlRoot;
    private bool _opaqueFallback;
    private readonly SystemBackdropConfiguration _configuration=new(){IsInputActive=true};
    internal GlassBackdrop(FrameworkElement root,bool capsule=false)
    {
        _root=root;_capsule=capsule;_name=capsule?"capsule":"popup-"+System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(root);
        _densityWash=new Border{IsHitTestVisible=false,Opacity=0};
        if(capsule){_densityWash.Height=CapsuleGeometry.Height;_densityWash.Margin=new Thickness(CapsuleGeometry.Gutter,0,CapsuleGeometry.Gutter,0);_densityWash.VerticalAlignment=VerticalAlignment.Center;_densityWash.CornerRadius=new CornerRadius(CapsuleGeometry.Radius);_densityWash.UseLayoutRounding=false;}
        ((Grid)root).Children.Insert(0,_densityWash);
    }
    protected override void OnTargetConnected(ICompositionSupportsSystemBackdrop target,XamlRoot xamlRoot)
    {
        GlassDiagnostics.Connected(_name);base.OnTargetConnected(target,xamlRoot);
        _xamlRoot=xamlRoot;_xamlRoot.Changed+=RootChanged;
        _opaqueFallback=!DesktopAcrylicController.IsSupported();
        if(_opaqueFallback){_root.ActualThemeChanged+=ThemeChanged;Refresh();return;}
        _target=target;_root.SizeChanged+=ResizeMask;_root.Loaded+=Loaded;_brushTarget=new BrushTarget(brush=>{GlassDiagnostics.Source();GlassDiagnostics.Event("source",_name);_source=brush;ApplyMask();});
        _controller=new DesktopAcrylicController{Kind=DesktopAcrylicKind.Thin};_controller.SetSystemBackdropConfiguration(_configuration);_controller.AddSystemBackdropTarget(_brushTarget??target);
        _root.ActualThemeChanged+=ThemeChanged;Update(target,xamlRoot);
    }
    private void ThemeChanged(FrameworkElement sender,object args)=>Refresh();
    // The acrylic controller owns our configuration. Hidden HWNDs can deliver a
    // late default-config callback after WinUI has detached its target; forwarding
    // that callback to the base implementation throws E_INVALIDARG.
    protected override void OnDefaultSystemBackdropConfigurationChanged(ICompositionSupportsSystemBackdrop target,XamlRoot root){GlassDiagnostics.Configuration();GlassDiagnostics.Event("config",_name);if(_controller!=null||_opaqueFallback)Update(target,root);}
    private void RootChanged(XamlRoot sender,XamlRootChangedEventArgs args)=>ApplyMask();
    private void Update(ICompositionSupportsSystemBackdrop target,XamlRoot root){var highContrast=AccessibilityMode.HighContrast;if(_configuration.IsHighContrast!=highContrast)_configuration.IsHighContrast=highContrast;Refresh();}
    private void Loaded(object sender,RoutedEventArgs args)=>ApplyMask();
    internal void Refresh([System.Runtime.CompilerServices.CallerMemberName]string caller="")
    {
        GlassDiagnostics.Refresh();
        GlassDiagnostics.Event("refresh-caller",caller);
        var light=_root.ActualTheme!=ElementTheme.Dark;
        var highContrast=AccessibilityMode.HighContrast;
        if(_configuration.IsHighContrast!=highContrast)_configuration.IsHighContrast=highContrast;
        if(_opaqueFallback||highContrast)
        {
            _materialTheme=null;
            var ui=new Windows.UI.ViewManagement.UISettings();
            _densityWash.Background=new SolidColorBrush(highContrast?ui.GetColorValue(Windows.UI.ViewManagement.UIColorType.Background):light?Colors.White:ColorHelper.FromArgb(255,24,27,35));
            _densityWash.Opacity=1;return;
        }
        if(_controller==null)return;
        var theme=light?ElementTheme.Light:ElementTheme.Dark;
        if(_materialTheme!=theme){
            GlassDiagnostics.Theme(_name);
            _materialTheme=theme;
            _configuration.Theme=light?SystemBackdropTheme.Light:SystemBackdropTheme.Dark;
            _controller.TintColor=light?Colors.White:ColorHelper.FromArgb(255,30,43,68);
            _controller.TintOpacity=light?(float)(.38+GlassDensity.Minimum*.32):.24f;
            _controller.LuminosityOpacity=(float)(light?.15+GlassDensity.Minimum*.25:.3+GlassDensity.Minimum*.45);
            _controller.FallbackColor=light?ColorHelper.FromArgb(255,247,249,253):ColorHelper.FromArgb(255,24,27,35);
            _densityWash.Background=new SolidColorBrush(light?Colors.White:ColorHelper.FromArgb(255,30,43,68));
        }
        // No controller property changes or mask reassignment while dragging.
        var density=_configuration.IsHighContrast?0:GlassDensity.WashOpacity(App.Instance.Prefs.GlassOpacity,light);
        if(Math.Abs(_densityWash.Opacity-density)>1e-8)_densityWash.Opacity=density;
    }
    internal void RefreshScale(){Refresh();ApplyMask();}
    private void ResizeMask(object sender,SizeChangedEventArgs args){GlassDiagnostics.Size();ApplyMask();}
    internal void Show()
    {
        _pendingFade?.TrySetResult(true);
        if(_coverage==null)return;
        _coverage.StopAnimation("Color");_coverage.Color=Colors.White;
    }
    internal async Task FadeOut(int milliseconds,CancellationToken cancellation)
    {
        if(_coverage is not {} coverage)return;
        _pendingFade?.TrySetResult(true);
        var finished=new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pendingFade=finished;
        try
        {
            var compositor=coverage.Compositor;
            using var fade=compositor.CreateColorKeyFrameAnimation();
            fade.InsertKeyFrame(1,ColorHelper.FromArgb(0,255,255,255));
            fade.Duration=TimeSpan.FromMilliseconds(milliseconds);
            fade.StopBehavior=Windows.UI.Composition.AnimationStopBehavior.SetToFinalValue;
            using var batch=compositor.CreateScopedBatch(Windows.UI.Composition.CompositionBatchTypes.Animation);
            batch.Completed+=(_,_)=>finished.TrySetResult(true);
            try{coverage.StartAnimation("Color",fade);}
            finally{batch.End();}
            await finished.Task.WaitAsync(cancellation);
        }
        finally{if(ReferenceEquals(_pendingFade,finished))_pendingFade=null;}
    }
    private void CreateMask(Windows.UI.Composition.Compositor compositor)
    {
        _geometry=compositor.CreateRoundedRectangleGeometry();
        _coverage=compositor.CreateColorBrush(Colors.White);
        _shape=compositor.CreateSpriteShape(_geometry);
        _shape.FillBrush=_coverage;
        _maskVisual=compositor.CreateShapeVisual();
        _maskVisual.Shapes.Add(_shape);
        _maskSurface=compositor.CreateVisualSurface();
        _maskSurface.SourceVisual=_maskVisual;
        _surfaceBrush=compositor.CreateSurfaceBrush(_maskSurface);
        _surfaceBrush.Stretch=Windows.UI.Composition.CompositionStretch.Fill;
        _surfaceBrush.BitmapInterpolationMode=Windows.UI.Composition.CompositionBitmapInterpolationMode.Linear;
        _mask=compositor.CreateMaskBrush();
        _mask.Mask=_surfaceBrush;
    }
    private void ApplyMask()
    {
        GlassDiagnostics.Mask();
        GlassDiagnostics.Event("mask",_name);
        if(_target==null||_source==null)return;
        // Popup acrylic is a separate native composition tree from the XAML
        // content. Leave a transparent gutter for the shadow we own and fade.
        if(!_capsule)
        {
            // Supersample rounded coverage, then downsample like the capsules;
            // one physical pixel per mask sample shows stair steps on light glass.
            var popupScale=(float)(_root.XamlRoot?.RasterizationScale??1)*2;
            var inner=new System.Numerics.Vector2((float)_root.ActualWidth*popupScale,(float)_root.ActualHeight*popupScale);
            if(inner.X<=0||inner.Y<=0)return;
            if(_mask==null)CreateMask(_source.Compositor);
            var popupInset=PopupShadow.Gutter*popupScale;var full=inner+new System.Numerics.Vector2(popupInset*2);
            _geometry!.Offset=new(popupInset);_geometry.Size=inner;_geometry.CornerRadius=new(12*popupScale);
            _maskVisual!.Size=full;_maskSurface!.SourceSize=full;
            _mask!.Source=_source;_target.SystemBackdrop=_mask;return;
        }
        if(_mask==null)CreateMask(_source.Compositor);
        if(_geometry==null||_maskVisual==null||_maskSurface==null)return;
        var scale=(float)(_root.XamlRoot?.RasterizationScale??1);var size=new System.Numerics.Vector2((float)_root.ActualWidth*scale,(float)_root.ActualHeight*scale);if(size.X<=0||size.Y<=0)return;
        // Rasterize the coverage mask at 4x then linearly downsample to the window.
        var high=size*4;var inset=(float)CapsuleGeometry.Gutter*scale*4;var contentHeight=(float)CapsuleGeometry.Height*scale*4;_geometry.Offset=new(inset,(high.Y-contentHeight)/2);_geometry.Size=new(high.X-inset*2,contentHeight);_geometry.CornerRadius=new((float)CapsuleGeometry.Radius*scale*4);_maskVisual.Size=high;_maskSurface.SourceSize=high;
        _mask!.Source=_source;_target.SystemBackdrop=_mask;
    }
    protected override void OnTargetDisconnected(ICompositionSupportsSystemBackdrop target)
    {
        GlassDiagnostics.Disconnected(_name);
        _pendingFade?.TrySetResult(true);
        _pendingFade=null;
        if(_xamlRoot!=null)_xamlRoot.Changed-=RootChanged;_xamlRoot=null;
        _root.ActualThemeChanged-=ThemeChanged;
        _root.SizeChanged-=ResizeMask;
        _root.Loaded-=Loaded;
        var controller=_controller;
        var brushTarget=_brushTarget;
        _controller=null;
        _brushTarget=null;
        _target=null;
        _source=null;
        _materialTheme=null;
        brushTarget?.Detach();
        try{controller?.RemoveSystemBackdropTarget(brushTarget??target);}
        catch(Exception ex){App.Log("glass-detach",ex);}
        foreach(var resource in new IDisposable?[]{controller,_mask,_surfaceBrush,_maskSurface,_maskVisual,_shape,_geometry,_coverage})
        {
            try{resource?.Dispose();}
            catch(Exception ex){App.Log("glass-release",ex);}
        }
        _mask=null;_surfaceBrush=null;_maskSurface=null;_maskVisual=null;_shape=null;_geometry=null;_coverage=null;
        base.OnTargetDisconnected(target);
    }
}

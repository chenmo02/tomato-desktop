using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace DesktopNook.App;

// Request physical pixels after both the panel's Viewbox and monitor DPI have
// been applied. Moving to another monitor or resizing reloads the matching size.
public sealed class ShellIcon : Image
{
    // 空 Source 会让 WPF 在解码前把图标排成零尺寸，首帧先用透明方块占位。
    private static readonly ImageSource EmptyIcon=new DrawingImage(new GeometryDrawing(Brushes.Transparent,null,new RectangleGeometry(new Rect(0,0,1,1))));
    public static readonly DependencyProperty IconPathProperty=DependencyProperty.Register(nameof(IconPath),typeof(string),typeof(ShellIcon),new PropertyMetadata("",Changed));
    public static readonly DependencyProperty IsRecycleBinProperty=DependencyProperty.Register(nameof(IsRecycleBin),typeof(bool),typeof(ShellIcon),new PropertyMetadata(false,Changed));
    public static readonly DependencyProperty FastProperty=DependencyProperty.Register(nameof(Fast),typeof(bool),typeof(ShellIcon),new PropertyMetadata(false,Changed));
    // 图标库一次有上百个条目：固定请求尺寸，避免布局过程中产生大量不同尺寸的孤儿请求。
    public static readonly DependencyProperty FixedPixelsProperty=DependencyProperty.Register(nameof(FixedPixels),typeof(int),typeof(ShellIcon),new PropertyMetadata(0,Changed));
    // 延迟请求：图标库只为滚动到视口内的卡片解码图标，未露面的条目不进队列。
    public static readonly DependencyProperty DeferredProperty=DependencyProperty.Register(nameof(Deferred),typeof(bool),typeof(ShellIcon),new PropertyMetadata(false,Changed));
    public string IconPath {get=>(string)GetValue(IconPathProperty);set=>SetValue(IconPathProperty,value);}
    public bool IsRecycleBin {get=>(bool)GetValue(IsRecycleBinProperty);set=>SetValue(IsRecycleBinProperty,value);}
    public bool Fast {get=>(bool)GetValue(FastProperty);set=>SetValue(FastProperty,value);}
    public int FixedPixels {get=>(int)GetValue(FixedPixelsProperty);set=>SetValue(FixedPixelsProperty,value);}
    public bool Deferred {get=>(bool)GetValue(DeferredProperty);set=>SetValue(DeferredProperty,value);}
    private string? _key;
    private bool _requested;
    public bool IconRequested=>_requested;
    public ShellIcon()
    {
        Source=EmptyIcon;
        SnapsToDevicePixels=true;UseLayoutRounding=true;
        RenderOptions.SetBitmapScalingMode(this,BitmapScalingMode.HighQuality);
        Loaded+=(_,_)=>
        {
            ShellIntegration.IconReady+=Ready;
            if(!Deferred)_requested=true;
            // 主面板按 1:1 排版；滚动和悬停不改变取图尺寸。
            if(FixedPixels<=0&&Window.GetWindow(this) is not MainWindow)LayoutUpdated+=LayoutChanged;
            Refresh(true);
        };
        SizeChanged+=(_,_)=>{if(IsLoaded&&FixedPixels<=0)Refresh();};
        IsVisibleChanged+=(_,_)=>{if(IsLoaded&&IsVisible)Refresh();};
        Unloaded+=(_,_)=>{ShellIntegration.IconReady-=Ready;LayoutUpdated-=LayoutChanged;};
    }
    public void RequestIcon()
    {
        if(_requested)return;
        _requested=true;
        if(IsLoaded)Refresh();
    }
    private static void Changed(DependencyObject sender,DependencyPropertyChangedEventArgs e)
    {
        var icon=(ShellIcon)sender;
        if(e.Property==IconPathProperty||e.Property==IsRecycleBinProperty)icon.Source=EmptyIcon;
        icon._key=null;
        if(icon.IsLoaded)icon.Refresh();
    }
    private void LayoutChanged(object? sender,EventArgs e)=>Refresh();
    private void Ready(string key)
    {
        // 每个图标就绪只唤醒对应控件，避免整页控件同时排入 Dispatcher 队列。
        if(!string.Equals(key,_key,StringComparison.Ordinal))return;
        Dispatcher.BeginInvoke(DispatcherPriority.Background,new Action(()=>
        {
            if(IsLoaded&&string.Equals(key,_key,StringComparison.Ordinal))Refresh(true);
        }));
    }
    protected override void OnDpiChanged(DpiScale oldDpi,DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi,newDpi);
        if(IsLoaded&&FixedPixels<=0)Refresh();
    }
    // 主界面图标以 2× 物理像素向 Shell 请求，再由 WPF HighQuality 缩到控件尺寸。
    // 1:1 取样时，只要 Shell 给的帧与显示尺寸差几像素就会出现插值软边；超采样让边缘抗锯齿干净。
    // 图标库（FixedPixels）不走这条路径，避免上百条目解码 2× 位图。
    internal const int SupersampleFactor=2;
    internal static int PixelSize(double logicalSize,double transformScale,double dpiScale)=>Math.Clamp((int)Math.Ceiling(logicalSize*transformScale*dpiScale),16,1024);
    private void Refresh(bool force=false)
    {
        if(!IsVisible||Deferred&&!_requested){_key=null;return;}
        int pixels;
        if(FixedPixels>0)pixels=FixedPixels;
        else
        {
            var dpi=VisualTreeHelper.GetDpi(this);double width=ActualWidth,height=ActualHeight;
            if(width<=0||height<=0)return;
            if(Window.GetWindow(this) is Window window&&window is not MainWindow)
            {
                var bounds=TransformToAncestor(window).TransformBounds(new Rect(0,0,width,height));width=bounds.Width;height=bounds.Height;
            }
            pixels=PixelSize(Math.Max(width,height)*SupersampleFactor,1,Math.Max(dpi.DpiScaleX,dpi.DpiScaleY));
        }
        string key=ShellIntegration.IconKey(IconPath,IsRecycleBin,pixels,Fast);
        if(!force&&_key==key)return;
        _key=key;
        var icon=Fast?ShellIntegration.IconForFast(IconPath,pixels):ShellIntegration.IconFor(IconPath,IsRecycleBin,pixels);
        // 同一路径缩放时保留已有图像，等新尺寸解码完成再一次替换。
        if(icon is null)return;
        if(ReferenceEquals(icon,ShellIntegration.AppIcon)&&Source!=EmptyIcon&&Source is not null&&!ReferenceEquals(Source,ShellIntegration.AppIcon))return;
        if(!ReferenceEquals(Source,icon))Source=icon;
    }
}

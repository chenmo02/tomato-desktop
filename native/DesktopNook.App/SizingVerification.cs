using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using System.Runtime.InteropServices;

namespace DesktopNook.App;
internal static class SizingVerification
{
    [StructLayout(LayoutKind.Sequential)]private struct CursorPoint{public int X,Y;}
    [DllImport("user32.dll")]private static extern bool GetCursorPos(out CursorPoint point);
    [DllImport("user32.dll")]private static extern bool SetCursorPos(int x,int y);
    [DllImport("user32.dll")]private static extern void mouse_event(uint flags,uint x,uint y,uint data,UIntPtr extra);
    [DllImport("user32.dll")]private static extern IntPtr WindowFromPoint(CursorPoint point);
    [DllImport("user32.dll")]private static extern IntPtr GetAncestor(IntPtr hwnd,uint flag);
    [DllImport("user32.dll")]private static extern bool GetWindowRect(IntPtr hwnd,out WindowRect rect);
    [StructLayout(LayoutKind.Sequential)]private struct WindowRect{public int Left,Top,Right,Bottom;}
    internal static async Task Run(MainWindow window,string root)
    {
        var checks=new List<string>();string failure="";
        void Check(bool result,string name){if(!result)throw new Exception(name);checks.Add(name);}
        void Snapshot(string name)
        {
            var bitmap=new RenderTargetBitmap((int)Math.Ceiling(window.ActualWidth),(int)Math.Ceiling(window.ActualHeight),96,96,PixelFormats.Pbgra32);bitmap.Render(window);
            var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));using var file=File.Create(Path.Combine(root,name+".png"));png.Save(file);
        }
        async Task Layout(){window.UpdateLayout();await window.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ContextIdle);window.UpdateLayout();}
        IEnumerable<T> Find<T>(DependencyObject parent) where T:DependencyObject
        {
            for(int n=0;n<VisualTreeHelper.GetChildrenCount(parent);n++){var child=VisualTreeHelper.GetChild(parent,n);if(child is T match)yield return match;foreach(var descendant in Find<T>(child))yield return descendant;}
        }
        double IconWidth(){var icon=Find<ShellIcon>(window.Icons).First();return icon.TransformToAncestor(window).TransformBounds(new Rect(0,0,icon.ActualWidth,icon.ActualHeight)).Width;}
        try
        {
            if(!App.IsSandbox)throw new Exception("尺寸自检只能在隔离目录运行。");window.KeepOpenForVerification=true;
            var key=@"Software\DesktopNook\SizingVerification\"+Guid.NewGuid().ToString("N");
            try
            {
                var settings=new StartupOptions(key+@"\Run",key+@"\Settings");
                Check(settings.ReadWindowSize()==new WindowSizePreference(),"旧版缺省设置为固定 100%");
                var preference=new WindowSizePreference{Free=true,Width=900,Height=420,Locked=false};settings.WriteWindowSize(preference);
                Check(settings.ReadWindowSize()==preference,"自定义宽高保存并重读");
                using(var registry=Registry.CurrentUser.CreateSubKey(key+@"\Settings"))registry.SetValue("WindowSize","broken json");
                Check(settings.ReadWindowSize()==new WindowSizePreference(),"损坏偏好安全恢复默认");
                Check(new WindowSizePreference{Width=double.NaN,Height=-20,Zoom=9}.Validated().Width==WindowSizePreference.BaseWidth,"非法尺寸数值校验");
                settings.WriteSettings(new AppSettings{AlwaysOnTop=false});
                Check(!settings.ReadSettings().AlwaysOnTop,"置顶开关关闭时随偏好持久化");
                Check(new AppSettings().AlwaysOnTop,"置顶开关默认保持原有常驻行为");
            }
            finally{Registry.CurrentUser.DeleteSubKeyTree(key,false);}
            for(int n=1;n<=12;n++){var file=Path.Combine(App.Store.DesktopRoots[0],$"示例应用 {n}.url");File.WriteAllText(file,"[InternetShortcut]\r\nURL=https://example.invalid/\r\n");App.Store.Collect(file,"office");}window.Render();await Layout();
            double originalIconWidth=IconWidth();
            Check(Math.Abs(originalIconWidth-44)<.25,"首次布局为异步图标保留完整宽度");
            foreach(var scale in WindowSizePreference.Presets)
            {
                window.SelectWindowSize(scale);await Layout();
                Check(Math.Abs(window.ActualWidth-WindowSizePreference.BaseWidth*scale)<2&&Math.Abs(window.ActualHeight-WindowSizePreference.BaseHeight*scale)<2,$"固定 {scale*100}% 尺寸");
                Check(Math.Abs(IconWidth()-originalIconWidth)<.25,$"{scale*100}% 窗口下图标尺寸不变（{IconWidth():F2}）");
                Snapshot("preset-"+(int)(scale*100));
            }
            window.SelectWindowSize(reset:true);window.SelectWindowSize();window.Width=1400;window.Height=760;await Layout();
            Check(window.IconColumns>8&&Math.Abs(window.Surface.Width-window.ActualWidth)<1,"自由模式宽面板自动增加列数且保持 1:1 内容比例");Snapshot("free-wide");
            Check(Math.Abs(IconWidth()-originalIconWidth)<.25,"自由模式图标尺寸不变");
            window.Width=560;window.Height=700;await Layout();Check(window.IconColumns<8,"窄窗口自动减少列数");Snapshot("free-narrow");
            window.SelectWindowSize(locked:true);await Layout();Check(Math.Abs(window.ActualWidth/window.ActualHeight-WindowSizePreference.Ratio)<.01,"锁定宽高比恢复设计稿比例");
            Check(Math.Abs(IconWidth()-originalIconWidth)<.25,"锁定窗口宽高比时图标尺寸不变");
            var start=new Rect(100,100,WindowSizePreference.BaseWidth,WindowSizePreference.BaseHeight);var work=new Rect(0,0,1920,1040);
            foreach(string edge in new[]{"L","R","T","B","LT","RT","LB","RB"})
            {
                foreach(bool locked in new[]{false,true})
                {
                    var resized=MainWindow.CalculateResize(start,edge,200,120,locked,work);
                    Check(work.Contains(resized)&&resized.Width>=560&&resized.Height>=360&&(!locked||Math.Abs(resized.Width/resized.Height-WindowSizePreference.Ratio)<.001),$"{edge} 边缘拖动，锁定={locked}");
                }
            }
            var huge=MainWindow.CalculateResize(start,"RB",5000,5000,false,work);Check(work.Contains(huge),"超大尺寸限制在屏幕内");
            var tiny=MainWindow.CalculateResize(start,"RB",-5000,-5000,false,work);Check(tiny.Width==560&&tiny.Height==360,"最小尺寸保护");
            // Exercise the same routed events used by actual mouse capture.
            window.SelectWindowSize(reset:true);window.SelectWindowSize();await Layout();
            var handle=window.ResizeHandles.Children.OfType<Thumb>().Single(t=>(string)t.Tag=="RB");
            handle.RaiseEvent(new DragStartedEventArgs(0,0){RoutedEvent=Thumb.DragStartedEvent});
            window.Width=850;window.Height=460;await Layout();
            handle.RaiseEvent(new DragCompletedEventArgs(0,0,false){RoutedEvent=Thumb.DragCompletedEvent});
            Check(Math.Abs(App.Options.ReadWindowSize().Width-850)<2,"拖动结束后保存尺寸");
            handle.RaiseEvent(new DragStartedEventArgs(0,0){RoutedEvent=Thumb.DragStartedEvent});window.Width=950;await Layout();handle.RaiseEvent(new DragCompletedEventArgs(0,0,true){RoutedEvent=Thumb.DragCompletedEvent});
            Check(Math.Abs(window.Width-850)<2,"取消拖动恢复原尺寸");
            GetCursorPos(out var originalCursor);
            try
            {
                window.SelectWindowSize(reset:true);window.SelectWindowSize();window.Left=100;window.Top=100;window.Activate();await Layout();await Task.Delay(200);
                // 圆角窗口的最外侧角不属于窗口命中区域，拖动点取圆角内的角落热区。
                var position=window.PointToScreen(new Point(window.ActualWidth-16,window.ActualHeight-16));var dpi=VisualTreeHelper.GetDpi(window);
                SetCursorPos((int)position.X,(int)position.Y);mouse_event(2,0,0,0,UIntPtr.Zero);await Task.Delay(100);
                for(int step=1;step<=4;step++){SetCursorPos((int)(position.X+60*dpi.DpiScaleX*step/4),(int)(position.Y+40*dpi.DpiScaleY*step/4));await Task.Delay(60);}
                mouse_event(4,0,0,0,UIntPtr.Zero);await Layout();
                var hit=GetAncestor(WindowFromPoint(new CursorPoint{X=(int)position.X,Y=(int)position.Y}),2);
                var own=new System.Windows.Interop.WindowInteropHelper(window).Handle;
                GetWindowRect(own,out var wr);
                Check(Math.Abs(window.ActualWidth-WindowSizePreference.BaseWidth-60)<4&&Math.Abs(window.ActualHeight-WindowSizePreference.BaseHeight-40)<4,
                    $"真实鼠标拖动右下角改变窗口宽高（实际 {window.ActualWidth:F1}×{window.ActualHeight:F1}；点 {position.X:F0},{position.Y:F0}；命中 {hit} / 本窗 {own}；窗矩形 {wr.Left},{wr.Top},{wr.Right},{wr.Bottom}；region {BackdropService.RegionRadius:F1}）");
                Check(Math.Abs(App.Options.ReadWindowSize().Width-window.ActualWidth)<2,"真实拖动尺寸持久保存");Snapshot("mouse-resize");
            }
            finally{mouse_event(4,0,0,0,UIntPtr.Zero);SetCursorPos(originalCursor.X,originalCursor.Y);}
            var more=window.MoreMenuEntries();
            Check(!more.OfType<MenuItem>().Any(m=>m.Header is string h&&(h=="文件管理"||h=="窗口大小")),"更多菜单已移除文件管理与窗口大小");
            Check(more.OfType<MenuItem>().Any(m=>m.Header is string h&&h=="打开设置"),"更多菜单仍保留设置入口");
            Check(window.UpdateMenuText.Contains(MainWindow.CurrentVersionLabel),"更新入口显示当前版本");
            // 线上正式版与当前版本相同时不会触发更新态，用预览入口直接渲染两态并留图核对。
            window.PreviewVersionBadge(new Version(9,9,9));await Layout();
            Check(window.VersionBadgeText.Contains("有更新"),"侧栏版本号在有更新时追加标记");
            Check(window.VersionBadgeAccent,"侧栏版本号在有更新时改用强调色");
            Snapshot("version-badge-update");
            window.PreviewVersionBadge(null);await Layout();
            Check(!window.VersionBadgeText.Contains("有更新")&&!window.VersionBadgeAccent,"无更新时侧栏版本号恢复常规样式");
            var sampleRepo=string.IsNullOrWhiteSpace(OnlineUpdater.Repository)?"example/desktop-nook-releases":OnlineUpdater.Repository;
            var download=new UpdateWindow(window);
            download.PreviewDownload(MainWindow.CurrentVersionLabel,new OnlineRelease(new Version(9,9,9),new Uri("https://github.com/"+sampleRepo+"/releases/download/v9.9.9/"+OnlineUpdater.AssetName),1,new string('0',64),"test"));
            string Text(DependencyObject parent){var result=parent is System.Windows.Controls.TextBlock text?text.Text:"";foreach(var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())result+=" "+Text(child);return result;}
            download.Measure(new Size(480,600));download.Arrange(new Rect(0,0,480,600));
            Check(Text(download).Contains(MainWindow.CurrentVersionLabel)&&Text(download).Contains("v9.9.9"),"更新窗口显示当前与目标版本");
            bool HasStateIcon(DependencyObject parent)
            {
                if(parent is System.Windows.Controls.Border box&&box.Width==38&&box.Height==38&&box.CornerRadius.TopLeft>=18)return true;
                foreach(var child in LogicalTreeHelper.GetChildren(parent).OfType<DependencyObject>())if(HasStateIcon(child))return true;
                return false;
            }
            Check(!HasStateIcon(download),"更新窗口标题区不再使用圆形状态图标");
            Check(Math.Abs(download.HeaderInset-download.ContentInset)<0.01,"更新窗口标题区与内容卡共用左边缘");
            // 把统一更新窗口的关键状态渲染成预览图，便于人工核对与设计稿的一致性。
            async Task Capture(UpdateWindow target,string name)
            {
                target.Show();await window.Dispatcher.InvokeAsync(()=>{},DispatcherPriority.ContextIdle);target.UpdateLayout();
                var bitmap=new RenderTargetBitmap((int)Math.Ceiling(target.ActualWidth),(int)Math.Ceiling(target.ActualHeight),96,96,PixelFormats.Pbgra32);
                bitmap.Render(target);
                var encoder=new PngBitmapEncoder();encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using(var file=File.Create(Path.Combine(root,name)))encoder.Save(file);
                target.Close();
            }
            var checking=new UpdateWindow(window);checking.PreviewChecking();
            await Capture(checking,"update-window-checking-preview.png");
            await Capture(download,"update-window-download-preview.png");
            var release=new OnlineRelease(new Version(9,9,9),new Uri("https://github.com/"+sampleRepo+"/releases/download/v9.9.9/"+OnlineUpdater.AssetName),1,new string('0',64),"test");
            var available=new UpdateWindow(window);available.PreviewAvailable(MainWindow.CurrentVersionLabel,release);
            await Capture(available,"update-window-available-preview.png");
            var confirm=new UpdateWindow(window);confirm.ShowLocal(MainWindow.CurrentVersionLabel,"v9.9.9");
            await Capture(confirm,"update-window-confirm-preview.png");
            window.SelectWindowSize(reset:true);await Layout();Check(!window.SizePreference.Free&&window.IconColumns==8,"一键恢复默认尺寸及八列布局");
            window.ShowSettingsView();await Layout();
            var settingsText=Find<TextBlock>(window).Select(t=>t.Text).ToList();
            Check(new[]{"窗口调整","窗口大小","锁定宽高比","恢复默认大小","贴回任务栏","窗口置顶"}.All(label=>settingsText.Contains(label)),"设置页窗口调整分组包含尺寸、置顶与贴回入口");
            Check(new[]{"隐藏到托盘","关闭时结束进程"}.All(label=>settingsText.Contains(label)),"设置页行为分组包含托盘后台与关闭偏好入口");
            // 分组下半部分默认需要滚动，这里滚到分组顶部留图，便于核对置顶开关与贴回按钮。
            var windowSection=window.SettingsGroups.Children.OfType<StackPanel>().Skip(1).First();
            var scroller=Find<ScrollViewer>(window.SettingsSurface).First();
            scroller.ScrollToVerticalOffset(Math.Max(0,windowSection.TransformToAncestor(scroller).Transform(new Point(0,0)).Y+scroller.VerticalOffset-8));
            await Layout();Snapshot("settings-window-group");
            window.ShowIconsView();await Layout();
            // 网格内拖动重排：调整顺序后图标仍紧凑排成网格，第一行始终八列。
            var ids=App.Store.State.Items.Select(i=>i.Id).ToList();
            App.Store.MoveItemToIndex(ids[0],8);window.Render();await Layout();
            Check(App.Store.State.Items[8].Id==ids[0],"图标顺序可调整");
            var arranged=window.IconPositions();
            Check(arranged.Count>=8&&arranged.Take(8).All(p=>Math.Abs(p.Y-arranged[0].Y)<1),"重排后前八个仍在同一行");
            App.Store.MoveItemToIndex(ids[0],0);window.Render();await Layout();
            Check(App.Store.State.Items[0].Id==ids[0],"顺序可恢复");
            Snapshot("default");
            // 托盘后台驻留：× 隐藏窗口、托盘状态切换、恢复后尺寸与布局不变。
            if(window.Tray is null||!window.Tray.Visible)throw new Exception("通知区图标未创建。");
            Check(window.Tray.MenuLabels.Contains("退出并结束进程"),"托盘右键菜单提供退出入口");
            var widthBefore=window.Width;var heightBefore=window.Height;
            var firstTile=window.IconButton(ids[0]);
            window.IconSearch.Text="示例应用 12";await Layout();
            Check(window.VisibleCount==1&&window.IconButton(ids[11]).IsVisible,"搜索只显示匹配项");
            window.IconSearch.Clear();await Layout();
            Check(ReferenceEquals(firstTile,window.IconButton(ids[0])),"清空搜索后复用原有图标");
            window.SelectCategory("dev");await Layout();
            Check(window.VisibleCount==0&&!firstTile.IsVisible,"空分类隐藏其它分类的图标");
            window.SelectCategory("office");await Layout();
            Check(ReferenceEquals(firstTile,window.IconButton(ids[0])),"切回分类时复用图标");
            window.KeepOpenForVerification=false;
            window.HideToTray();
            Check(!window.IsVisible&&window.Tray?.IsBackground==true,"点 × 后窗口隐藏且托盘显示后台状态");
            Check(window.IdleReclaimPending,"托盘隐藏后安排延迟回收");
            window.Render();await Layout();
            Check(window.ResourcesSuspended&&ReferenceEquals(firstTile,window.IconButton(ids[0])),"托盘后台刷新不会重建收纳图标");
            window.ShowPanel();await Layout();
            Check(window.IsVisible&&window.Tray?.IsBackground==false,"托盘唤起恢复窗口");
            Check(!window.IdleReclaimPending,"快速唤起取消后台回收");
            Check(window.VisibleCount==ids.Count&&window.IconPositions().Count==ids.Count&&ReferenceEquals(firstTile,window.IconButton(ids[0])),"托盘唤起复用未改变的图标控件");
            Check(Math.Abs(window.Width-widthBefore)<.01&&Math.Abs(window.Height-heightBefore)<.01,"托盘后台往返不改变窗口尺寸");
            window.HideToTray();
            App.Store.RenameItem(ids[0],"后台更新");
            window.Render();
            window.ShowPanel();await Layout();
            Check(window.Icons.Items.Cast<MainWindow.IconEntry>().First().Name=="后台更新","唤起时同步后台变更");
            window.IconSearch.Text="后台更新";await Layout();
            Check(window.RemoveVisible(false)==1&&App.Store.State.Items.Count==ids.Count-1&&!App.Store.State.Items.Any(i=>i.Id==ids[0]),"搜索后全部移除只处理匹配项");
            window.WindowState=WindowState.Minimized;await Layout();
            Check(window.IdleReclaimPending,"最小化后安排延迟回收");
            window.ShowPanel();await Layout();
            Check(!window.IdleReclaimPending,"从最小化恢复后取消回收");
        }
        catch(Exception ex){failure=ex.ToString();}
        finally{File.WriteAllText(Path.Combine(root,"sizing-verification.json"),JsonSerializer.Serialize(new{passed=checks.Count,success=failure=="",failure,checks},new JsonSerializerOptions{WriteIndented=true}));Application.Current.Shutdown(failure==""?0:1);}
    }
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using System.Windows.Interop;
using System.Runtime.InteropServices;
using System.IO;

namespace CalSorted;
public partial class Board : Window
{
    static readonly TimeZoneInfo China = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");
    static DateTime Local(long stamp) => TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(stamp), China).DateTime;
    DateTime Now => demo ? new DateTime(2026, 5, 20, showcase ? 11 : 10, 20, 0) : TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, China);
    static long Stamp(DateTime d) => new DateTimeOffset(DateTime.SpecifyKind(d, DateTimeKind.Unspecified), TimeSpan.FromHours(8)).ToUnixTimeSeconds();
    string muted => opt.Dark ? "#ABABB4" : "#71717A";
    string red => opt.Dark ? "#FF625C" : "#EB3433";
    readonly Options opt;
    readonly Reader reader = new();
    readonly bool demo;
    readonly DispatcherTimer timer = new() { Interval = TimeSpan.FromSeconds(1) };
    DateTime date, midnight, refreshAt, lastMinute, synced;
    Lane[] raw = [], lanes = [];
    bool busy, closing, again;
    string? failure;

    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int length);
    public Board(bool preview = false)
    {
        demo = preview; opt = demo ? new() : Options.Load(); InitializeComponent();
        var work = SystemParameters.WorkArea;
        Width = Math.Clamp(opt.Width, MinWidth, Math.Max(work.Width, MinWidth)); Height = Math.Clamp(opt.Height, MinHeight, Math.Max(work.Height, MinHeight));
        Left = double.IsFinite(opt.X) ? opt.X : work.Right - Width - 22; Top = double.IsFinite(opt.Y) ? opt.Y : work.Top + 26;
        if (Left + Width < SystemParameters.VirtualScreenLeft + 100 || Left > SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - 100 || Top < SystemParameters.VirtualScreenTop - 10 || Top > SystemParameters.VirtualScreenTop + SystemParameters.VirtualScreenHeight - 90) { Left = work.Left + 5; Top = work.Top + 10; }
        date = midnight = Now.Date; Topmost = opt.Pin; ApplyTheme();
        SourceInitialized += (_, _) => { int round = 2; DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 33, ref round, 4); };
        Loaded += (_, _) => { PinColor(); LayoutBoard(); if (!demo) { if (!Configured) failure = "credentials"; Render(); timer.Start(); if (Configured) { Request(); ResumeReview(); } else ConnectionSheet(); } };
        Clock.Cursor = Cursors.Hand; Clock.MouseLeftButtonDown += (_, e) => { e.Handled = true; SelectDate(Now.Date); };
        HScroll.SizeChanged += (_, _) => { LayoutBoard(); Track(); };
        SizeChanged += (_, _) => { LayoutBoard(); };
        timer.Tick += (_, _) =>
        {
            if (gesture != null || movingHeader != null || saving || signingIn || !Configured) return;
            var now = Now;
            CheckChanges(); StrategyTick();
            if (midnight != now.Date)
            {
                var follow = date == midnight || date == now.Date; midnight = now.Date;
                if (follow) { SelectDate(now.Date); return; }
            }
            if (lastMinute.Minute != now.Minute || now - lastMinute >= TimeSpan.FromMinutes(1)) { Render(); lastMinute = now; }
            if (!busy && DateTime.UtcNow >= refreshAt) Request();
        };
        Deactivated += (_, _) => { HeaderRelease(); CancelDrag(); };
        Closing += (_, e) => { if (ProtectReview(e)) return; if (saving) { e.Cancel = true; ShowNotice("正在核对飞书，请稍候"); return; } HeaderRelease(); CancelDrag(); closing = true; signInStop?.Cancel(); timer.Stop(); StopStrategy(); Save(); reader.Dispose(); };
        PreviewKeyDown += (_, e) =>
        {
            if (movingHeader != null) { if (e.Key == Key.Escape) HeaderRelease(); e.Handled = true; return; }
            if (gesture != null) { if (e.Key == Key.Escape) CancelDrag(); e.Handled = true; return; }
            if(saving)return;
            if(StrategyKey(e))return;
            if(e.Key==Key.Escape) { HideSheet(); return; }
            if (Shade.Visibility == Visibility.Visible) return;
            if (e.Key == Key.R && Keyboard.Modifiers == ModifierKeys.Control) { ReviewPast(this, e); e.Handled=true; return; }
            if (e.Key == Key.Home) BackToNow(this, e);
            if (e.Key == Key.Left) SelectDate(date.AddDays(-1));
            if (e.Key == Key.Right) SelectDate(date.AddDays(1));
            if (e.Key == Key.F5) Reload(this, e);
            if (e.Key == Key.D && Keyboard.Modifiers == ModifierKeys.Control) ToggleTheme(this, e);
            if (e.Key == Key.P && Keyboard.Modifiers == ModifierKeys.Control) TogglePin(this, e);
        };
    }
    void Save()
    {
        if (demo) return;
        var r = WindowState == WindowState.Normal ? new Rect(Left, Top, ActualWidth, ActualHeight) : RestoreBounds;
        opt.X = r.Left; opt.Y = r.Top; opt.Width = r.Width; opt.Height = r.Height; opt.Pin = Topmost; opt.Save();
    }
    void PinColor()
    {
        Pin.Background = Topmost ? B(opt.Dark ? "#482728" : "#FFEEEE") : Soft; Pin.Foreground = B(Topmost ? red : muted);
        Pin.ToolTip = (Topmost ? "已置顶，点击取消" : "置顶窗口") + "  Ctrl+P";
    }
    static Rect Restored(Rect saved, Point screen, double ratio, double fromTop, Size monitor)
    {
        double w = saved.Width, h = saved.Height;
        if (!double.IsFinite(w) || w < 376 || w >= monitor.Width - 2) w = Math.Min(1170, monitor.Width * .82);
        if (!double.IsFinite(h) || h < 278 || h >= monitor.Height - 2) h = Math.Min(540, monitor.Height * .75);
        w = Math.Max(376, w); h = Math.Max(278, h);
        return new Rect(screen.X - Math.Clamp(ratio, 0, 1) * w, screen.Y - Math.Clamp(fromTop, 6, Math.Max(6, h - 12)), w, h);
    }
    void MoveWindow(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed || sender is not FrameworkElement grip) return;
        if (e.ClickCount == 2)
        {
            if (WindowState == WindowState.Maximized) { WindowState = WindowState.Normal; return; }
            var r = SystemParameters.WorkArea; var edge = Left + ActualWidth;
            Width = ActualWidth < 600 ? Math.Min(1170, r.Width) : 426;
            Left = Math.Clamp(edge - Width, SystemParameters.VirtualScreenLeft, Math.Max(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenLeft + SystemParameters.VirtualScreenWidth - Width));
            return;
        }
        if (WindowState != WindowState.Maximized) { DragMove(); return; }
        // DragMove alone ignores maximized WPF windows. Don't restore on a plain click.
        var origin = e.GetPosition(this);
        var ratio = origin.X / Math.Max(1, ActualWidth);
        var monitor = new Size(ActualWidth, ActualHeight);
        var saved = RestoreBounds;
        if (!grip.CaptureMouse()) return;
        void Release()
        {
            grip.MouseMove -= Move; grip.MouseLeftButtonUp -= Up; grip.LostMouseCapture -= Lost;
            if (grip.IsMouseCaptured) grip.ReleaseMouseCapture();
        }
        void Up(object s, MouseButtonEventArgs a) => Release();
        void Lost(object s, MouseEventArgs a) => Release();
        void Move(object s, MouseEventArgs a)
        {
            if (a.LeftButton != MouseButtonState.Pressed) { Release(); return; }
            var point = a.GetPosition(this);
            if (Math.Abs(point.X - origin.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(point.Y - origin.Y) < SystemParameters.MinimumVerticalDragDistance) return;
            var transform = PresentationSource.FromVisual(this)?.CompositionTarget?.TransformFromDevice ?? Matrix.Identity;
            var dest = Restored(saved, transform.Transform(PointToScreen(point)), ratio, origin.Y, monitor);
            Release(); WindowState = WindowState.Normal;
            Width = dest.Width; Height = dest.Height; Left = dest.Left; Top = dest.Top;
            if (Mouse.LeftButton == MouseButtonState.Pressed) DragMove();
        }
        grip.MouseMove += Move; grip.MouseLeftButtonUp += Up; grip.LostMouseCapture += Lost;
    }
    void Minimize(object s, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    void Quit(object s, RoutedEventArgs e) => Close();
    void TogglePin(object s, RoutedEventArgs e) { Topmost = !Topmost; PinColor(); Save(); }
    void Previous(object s, RoutedEventArgs e) => SelectDate(date.AddDays(-1));
    void Following(object s, RoutedEventArgs e) => SelectDate(date.AddDays(1));
    void BackToNow(object s, RoutedEventArgs e)
    {
        if (date != Now.Date || raw.Length == 0) { SelectDate(Now.Date); return; }
        follow = true; focusTime = true; Render(); Track();
    }
    void Today(object s, RoutedEventArgs e) => BackToNow(s, e);
    void Reload(object s, RoutedEventArgs e) { if (showcase) Showcase(); else if (!Configured || failure == "auth") ConnectionSheet(); else Request(); }
    void SelectDate(DateTime d)
    {

        if (d.Year < 1971 || d.Year > 2099) return;
        HideSheet();
        focusTime = true; follow = d == Now.Date;
        if (showcase && date != d) { demoDays[date] = raw; raw = DemoDay(d); date = d; Columns.Children.Clear(); HScroll.ScrollToLeftEnd(); }
        if (date != d) { date = d; raw = []; synced = default; failure = null; Columns.Children.Clear(); HScroll.ScrollToLeftEnd(); }
        Request(); Render();
    }
    async void Request()
    {
        if (!demo && !Configured) { failure = "credentials"; return; }
        if (demo || closing || saving || signingIn || gesture != null || movingHeader != null) return;
        if (busy) { again = true; return; }
        busy = true; UpdateStatus(); var requested = date;
        var response = await reader.Read(date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture));
        if (closing) return;
        busy = false;
        if (saving || gesture != null || movingHeader != null) { refreshAt = DateTime.UtcNow; again = false; return; }
        if (date == requested)
        {
            failure = response.Error;
            if (response.Cols != null)
            {
                raw = response.Cols.Select(c => c.Error == null ? c : c with { Events = raw.FirstOrDefault(p => p.Key == c.Key)?.Events ?? [] }).ToArray();
                if (raw.All(c => c.Error == null)) synced = Now;
            }
            refreshAt = DateTime.UtcNow.AddSeconds(25);
            Render(); Health();
        }
        if (again || date != requested) { again = false; Request(); }
    }
    static string Error(string? key) => key switch
    {
        "auth" => "请在设置中重新连接飞书",
        "permission" => "缺少日历读取权限",
        "credentials" => "请在设置中连接飞书",
        "empty" => "未找到可读的日历",
        "format" => "日程格式无法识别",
        "api" => "飞书暂时无法返回日程",
        _ => "无法连接，请检查 Node.js 与飞书授权"
    };
    void UpdateStatus()
    {
        var errors = raw.Count(c => c.Error != null);
        bool bad = failure != null || errors > 0;
        var when = synced == default ? "" : $"上次同步 {synced:HH:mm}";
        Status.Text = busy ? "正在同步" : failure != null ? "同步失败" : errors > 0 ? $"{errors} 列同步失败" : $"飞书同步  {synced:HH:mm}";
        if (markError) Status.Text = "档案未读取";
        Status.Foreground = B(bad || markError ? red : muted);
        Sync.ToolTip = (markError ? "本地日程档案读取失败，完成状态可能未更新。\n" : "") + (bad ? Error(failure ?? raw.FirstOrDefault(c => c.Error != null)?.Error) + "  " + when + "\n" : "") + "点击刷新飞书日历  F5";
        if (showcase) { Status.Text = "演示数据"; Sync.ToolTip = "重置演示"; RefreshIcon.Visibility = Visibility.Collapsed; }
        if (raw.Length == 0) Blank.Text = failure != null ? Error(failure) + "\n点击右下角重试" : "正在读取飞书日历…";
    }
    void LayoutBoard()
    {
        if (MainPane == null || HScroll == null || Stats == null) return;
        var width = demo ? Width : ActualWidth; bool tiny = width < 600;
        MainPane.Margin = new Thickness(tiny ? 12 : 21, 10, tiny ? 12 : 21, 7);
        ZoomTools.Visibility = width < 760 ? Visibility.Collapsed : Visibility.Visible;
        Brief.Visibility = tiny ? Visibility.Collapsed : Visibility.Visible;
        ShortDate.Visibility = tiny ? Visibility.Visible : Visibility.Collapsed; Status.Visibility = width < 530 ? Visibility.Collapsed : Visibility.Visible; if(width < 416) ShortDate.Visibility = Visibility.Collapsed; Stats.Visibility = width < 880 ? Visibility.Collapsed : Visibility.Visible;
        Clock.Visibility = width < 455 ? Visibility.Collapsed : Visibility.Visible;
        ShortDate.Text = date.ToString(width < 495 ? "M月d日" : "yyyy年M月d日");
        Head.Margin = new Thickness(0, 1, 0, tiny ? 6 : 13);
        DayBox.Visibility = ReviewBadge.Visibility == Visibility.Visible && width < 435 ? Visibility.Collapsed : Visibility.Visible;
        LayoutStrategy(width);ResizePlot();
    }
    static SolidColorBrush B(string hex) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b; }
    static TextBlock T(string t, double size, string color, bool bold = false) => new() { Text = t, FontSize = size, Foreground = B(color), FontWeight = bold ? FontWeights.DemiBold : FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    static readonly (string dot, string tint, string ink)[] colors = [
    ("#0884FA","#E6F2FF","#0654A3"),("#A555E7","#F4EAFD","#7635A0"),("#FF9500","#FFF2DE","#9B5400"),("#16AE68","#E3F7ED","#087B49"),("#FF375F","#FFE9EF","#AC2145"),("#5856D6","#EEEEFF","#4843B1"),("#00A2BD","#E3F8FC","#006F86")];
    string Time(Item i)
    {
        if (i.AllDay) return "全天";
        var s = Local(i.Start); var f = Local(i.End);
        return (s.Date < date ? "前日 " : s.ToString("HH:mm")) + " – " + (f == date.AddDays(1) ? "24:00" : f.Date > date ? "次日 " + f.ToString("HH:mm") : f.ToString("HH:mm"));
    }
    static string Duration(Item i)
    {
        var minutes = (i.End - i.Start) / 60;
        return minutes >= 60 ? $"{minutes / 60} 小时" + (minutes % 60 > 0 ? $" {minutes % 60} 分钟" : "") : $"{minutes} 分钟";
    }
    bool IsNow(Item i) => !i.AllDay && i.Start <= Stamp(Now) && i.End > Stamp(Now);
    void Render()
    {
        if (gesture != null || movingHeader != null) return;
        ZoomLabels();
        var now = Now; var stamp = Stamp(now); bool today = date == now.Date;
        LoadMarks(); lanes = opt.Group(raw);
        var all = Options.Sorted(lanes.SelectMany(c => c.Events));
        var active = all.FirstOrDefault(i => IsNow(i) && !Done(i));
        var upcoming = all.FirstOrDefault(i => !i.AllDay && !Done(i) && i.Start > stamp);
        var focus = today ? active ?? upcoming : all.FirstOrDefault();
        Week.Text = "星期" + "日一二三四五六"[(int)date.DayOfWeek]; Num.Text = date.Day.ToString();
        var prefix = today ? (active != null ? "进行中" : "接下来") : "首项";
        DateLabel.Text = date.ToString("yyyy年M月d日") + (focus != null ? "   ·   " + prefix : "");
        Next.Text = raw.Length == 0 ? (failure == null ? "同步中…" : "日程暂不可用") : focus != null ? (focus.AllDay ? "全天" : Local(focus.Start).ToString("HH:mm")) + "  " + focus.Title : all.Length == 0 ? (raw.Any(c => c.Error != null) ? "部分日历未同步" : "暂无安排") : all.All(Done) ? "今天的日程已全部完成" : all.All(i => i.AllDay) ? "全天  " + all.First(i => !Done(i)).Title : "今天没有后续安排";
        if (showcase) DateLabel.Text = "CalSorted   ·   " + DateLabel.Text;
        Next.ToolTip = Next.Text;
        Clock.Text = now.ToString("HH:mm"); ShortDate.Text = date.ToString("yyyy年M月d日");
        Stats.Text = raw.Length == 0 ? "" : $"共 {all.Length} 项   ·   已完成 {all.Count(Done)}" + (today ? $"   ·   进行中 {all.Count(i => IsNow(i) && !Done(i))}   ·   待开始 {all.Count(i => i.Start > stamp && !Done(i))}" : "") + (failure != null ? "   ·   上次数据" : "");
        var pending = all.Count(Pending);
        PendingButton.Visibility = pending > 0 ? Visibility.Visible : Visibility.Collapsed;
        PendingButton.Content = $"待确认 {pending}";
        DrawTimeline(); LayoutBoard(); UpdateStatus();
    }
}

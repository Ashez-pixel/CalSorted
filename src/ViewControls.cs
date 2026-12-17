using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace CalSorted;
public partial class Board
{
    // Major grid lines are 108 DIPs apart at each preset. Keep older custom scales until changed.
    static readonly int[] Levels = [27, 36, 54, 108, 216];
    static int GridMinutes(double scale) => scale switch { <= 30 => 240, <= 43 => 180, <= 72 => 120, >= 168 => 30, _ => 60 };
    static string ScaleLabel(int minutes) => minutes < 60 ? $"{minutes} 分钟" : $"{minutes / 60} 小时";
    void ZoomLabels()
    {
        var minutes = GridMinutes(Hour);
        ZoomLabel.Content = ScaleLabel(minutes) + " / 格";
        ZoomMinus.IsEnabled = Hour > Levels[0]; ZoomPlus.IsEnabled = Hour < Levels[^1];
        ZoomMinus.Opacity = ZoomMinus.IsEnabled ? 1 : .35; ZoomPlus.Opacity = ZoomPlus.IsEnabled ? 1 : .35;
    }
    static int NextZoom(double current, int dir) => dir > 0
     ? Levels.FirstOrDefault(i => i > current, Levels[^1])
     : Levels.LastOrDefault(i => i < current, Levels[0]);
    void ChangeZoom(int value, double? anchor = null)
    {
        if (saving || gesture != null || movingHeader != null) return;
        var y = Math.Clamp(anchor ?? HScroll.ViewportHeight / 2, 0, HScroll.ViewportHeight);
        var at = (HScroll.VerticalOffset + y - Pad) / Hour;
        opt.Hour = value; Render();
        if (!follow && raw.Length > 0) Go(at * Hour + Pad - y);
        Save();
    }
    void ZoomOut(object s, RoutedEventArgs e) => ChangeZoom(NextZoom(Hour, -1));
    void ZoomIn(object s, RoutedEventArgs e) => ChangeZoom(NextZoom(Hour, 1));
    void ChooseZoom(object s, RoutedEventArgs e)
    {
        ShowSheet("时间轴缩放");
        foreach (int level in Levels.Reverse())
        {
            var minutes = GridMinutes(level);
            bool selected = GridMinutes(Hour) == minutes;
            var row = new Button
            {
                Content = $"{ScaleLabel(minutes)} / 格" + (level == 108 ? "     默认" : "") + (selected ? "     ✓" : ""),
                Margin = new(0, 2, 0, 3),
                Background = selected ? Soft : Brushes.Transparent,
                Foreground = B(selected ? red : ink)
            };
            row.Click += (_, _) => { HideSheet(); ChangeZoom(level); }; Sheet.Children.Add(row);
        }
        Line("按住 Ctrl 滚动鼠标滚轮，也可以缩放所有列。", muted, 12);
    }
    // Store the identity of each calendar rather than its visible position or name.
    static int SortIndex(List<string> order, string key) { int n = order.IndexOf(key); return n < 0 ? int.MaxValue : n; }
    static List<string> Reorder(IEnumerable<string> known, IEnumerable<string> current, string[] visible, string key, int gap)
    {
        var result = known.Concat(current).Distinct().ToList();
        var old = Array.IndexOf(visible, key);
        if (old < 0 || gap == old || gap == old + 1 || gap < 0 || gap > visible.Length) return result;
        result.Remove(key);
        int target = gap == visible.Length ? result.IndexOf(visible[^1]) + 1 : result.IndexOf(visible[gap]);
        result.Insert(target, key); return result;
    }
    static int Slot(double[] edges, double x)
    {
        for (int i = 0; i < edges.Length - 1; i++) if (x < (edges[i] + edges[i + 1]) / 2) return i;
        return Math.Max(0, edges.Length - 1);
    }
    sealed class HeaderDrag(DockPanel head, Lane lane, string color, Point point)
    {
        public readonly DockPanel Head = head;
        public readonly Lane Lane = lane;
        public readonly Point Origin = point;
        public readonly string Color = color;
        public bool Moving;
        public int Gap;
    }
    HeaderDrag? movingHeader;
    readonly DispatcherTimer headerPan = new() { Interval = TimeSpan.FromMilliseconds(35) };
    string[] VisibleKeys() => Columns.Children.Cast<StackPanel>().Select(v => (string)v.Tag).ToArray();
    void HeaderRelease()
    {
        if (movingHeader is not { } d) return;
        movingHeader = null; headerPan.Stop(); DragLayer.Children.Clear();
        if (d.Head.IsMouseCaptured) d.Head.ReleaseMouseCapture();
        d.Head.Cursor = Cursors.Hand; d.Head.Opacity = 1; ToolTipService.SetIsEnabled(d.Head, true);
    }
    void PlaceLane(string key, int gap)
    {
        var keys = VisibleKeys(); int old = Array.IndexOf(keys, key);
        if (old < 0 || gap == old || gap == old + 1 || gap < 0 || gap > keys.Length) return;
        opt.LaneOrder = Reorder(opt.LaneOrder, lanes.Select(l => l.Key), keys, key, gap);
        Render(); Save(); RevealLane(key);
    }
    void PanHeader(object? sender, EventArgs e)
    {
        if (movingHeader is not { Moving: true } d) return;
        if (Mouse.LeftButton != MouseButtonState.Pressed) { HeaderRelease(); return; }
        var pos = Mouse.GetPosition(HeaderClip);
        if (pos.X < 23 || pos.X > HeaderClip.ActualWidth - 23)
        {
            HScroll.ScrollToHorizontalOffset(HScroll.HorizontalOffset + (pos.X < 23 ? -15 : 15));
            HeaderPreview(d, pos);
        }
    }
    void HeaderPreview(HeaderDrag d, Point pos)
    {
        DragLayer.Children.Clear();
        if (xEdges.Length != Columns.Children.Count + 1) { d.Gap = -1; return; }
        d.Gap = Slot(xEdges, pos.X + HScroll.HorizontalOffset);
        var start = HeaderClip.TranslatePoint(new Point(), DragLayer);
        var x = Math.Clamp(xEdges[d.Gap] - HScroll.HorizontalOffset, 0, HeaderClip.ActualWidth);
        Put(DragLayer, new Border { Background = B(d.Color), CornerRadius = new(2), Width = 3, Height = HeaderClip.ActualHeight + HScroll.ViewportHeight }, start.X + x - 1, start.Y);
        var text = T(d.Lane.Name, 14, ink, true); text.MaxWidth = 200;
        var badge = new Border { Child = text, Background = (Brush)Resources["Paper"], BorderBrush = B(d.Color), BorderThickness = new(1.5), Padding = new(11, 5, 11, 5), CornerRadius = new(12) };
        badge.Measure(new Size(240, 42));
        Put(DragLayer, badge, Math.Clamp(start.X + pos.X - badge.DesiredSize.Width / 2, 5, Math.Max(5, DragLayer.ActualWidth - badge.DesiredSize.Width - 5)), start.Y - 4);
    }
    void BindHeader(DockPanel head, Lane lane, string color)
    {
        head.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            if (gesture != null || movingHeader != null || saving || !head.CaptureMouse()) return;
            movingHeader = new(head, lane, color, e.GetPosition(HeaderClip));
        };
        head.MouseMove += (_, e) =>
        {
            if (movingHeader is not { } d || d.Head != head) return;
            if (e.LeftButton != MouseButtonState.Pressed) { HeaderRelease(); return; }
            var pos = e.GetPosition(HeaderClip);
            if (!d.Moving)
            {
                if (Math.Abs(pos.X - d.Origin.X) < Math.Max(6, SystemParameters.MinimumHorizontalDragDistance)) return;
                d.Moving = true; head.Cursor = Cursors.SizeWE; head.Opacity = .4; ToolTipService.SetIsEnabled(head, false);
                headerPan.Tick -= PanHeader; headerPan.Tick += PanHeader; headerPan.Start();
            }
            HeaderPreview(d, pos); e.Handled = true;
        };
        head.MouseLeftButtonUp += (_, e) =>
        {
            if (movingHeader is not { } d || d.Head != head) return;
            e.Handled = true;
            var pos = e.GetPosition(HeaderClip);
            if (d.Moving) HeaderPreview(d, pos);
            HeaderRelease();
            if (d.Moving) { if (pos.Y >= -52 && pos.Y <= HeaderClip.ActualHeight + HScroll.ViewportHeight) PlaceLane(lane.Key, d.Gap); }
            else if (pos.Y >= 0 && pos.Y <= HeaderClip.ActualHeight && Math.Abs(pos.X - d.Origin.X) < 6) ToggleLane(lane.Key);
        };
        head.LostMouseCapture += (_, _) => { if (movingHeader?.Head == head) HeaderRelease(); };
        head.PreviewMouseRightButtonDown += (_, e) => { if (movingHeader != null) { HeaderRelease(); e.Handled = true; } };
    }
}

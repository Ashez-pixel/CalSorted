using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace CalSorted;
public partial class Board
{
    const double Pad = 15;
    double Hour => Math.Clamp(opt.Hour, 27, 240);
    double Y(long stamp) => Pad + Math.Clamp((stamp - Stamp(date)) / 3600d, 0, 24) * Hour;
    bool focusTime = true, follow = true;
    double cell;
    double[] xEdges = [];
    double? requestedOffset;
    readonly List<Action<double>> arrange = new();
    static void Put(Canvas panel, FrameworkElement v, double x, double y)
    {
        Canvas.SetLeft(v, x); Canvas.SetTop(v, y); panel.Children.Add(v);
    }
    void Scrolled(object sender, ScrollChangedEventArgs e)
    {
        if (e.OriginalSource != HScroll) return;
        HeaderShift.X = -HScroll.HorizontalOffset; RulerShift.Y = -HScroll.VerticalOffset;
        RulerClip.Margin = new Thickness(0, 0, 0, HScroll.ComputedHorizontalScrollBarVisibility == Visibility.Visible ? 7 : 0);
        if (e.VerticalChange != 0 && e.ViewportHeightChange == 0 && e.ExtentHeightChange == 0 &&
           (!requestedOffset.HasValue || Math.Abs(e.VerticalOffset - requestedOffset.Value) > 1.1)) follow = false;
        if (e.VerticalChange != 0) requestedOffset = null;
        FollowLabel();
    }
    void FollowLabel()
    {
        Clock.Foreground = B(follow && date == Now.Date ? red : ink);
        Clock.ToolTip = follow && date == Now.Date ? "正在跟随现在 · 滚动可暂停" : "回到今天并跟随当前时间";
    }
    void Wheel(object s, MouseWheelEventArgs e)
    {
        if (gesture != null || movingHeader != null) { e.Handled = true; return; }
        if (e.Delta == 0) return;
        e.Handled = true;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            ChangeZoom(NextZoom(Hour, Math.Sign(e.Delta)), e.GetPosition(HScroll).Y);
        }
        else if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            HScroll.ScrollToHorizontalOffset(HScroll.HorizontalOffset - e.Delta * 1.5);
        }
        else
        {
            follow = false; requestedOffset = null; FollowLabel(); HScroll.ScrollToVerticalOffset(HScroll.VerticalOffset - e.Delta * Hour / 240);
        }
    }
    void Go(double y)
    {
        var pos = Math.Clamp(y, 0, Math.Max(0, Plot.Height - HScroll.ViewportHeight));
        requestedOffset = pos; HScroll.ScrollToVerticalOffset(pos);
    }
    void Track()
    {
        if (HScroll.ViewportHeight <= 0 || raw.Length == 0) return;
        if (follow && date == Now.Date) Go(Y(Stamp(Now)) - HScroll.ViewportHeight * .38);
        else if (focusTime)
        {
            var first = lanes.SelectMany(c => c.Events).Where(i => !i.AllDay).OrderBy(i => i.Start).FirstOrDefault();
            Go(first == null ? Pad + Hour * 8 : Y(first.Start) - 25);
        }
        focusTime = false; FollowLabel();
    }
    void ResizePlot()
    {
        if (Columns.Children.Count == 0 || HScroll.ActualWidth <= 60) return;
        var w = HScroll.ActualWidth - 8;
        var n = Columns.Children.Count;
        var widths = Widths(w, Columns.Children.Cast<StackPanel>().Select(c => opt.Folded.Contains((string)c.Tag)).ToArray());
        var next = widths.Max();
        if (next == cell) return;
        cell = next; xEdges = new double[n + 1];
        for (int j = 0; j < n; j++) xEdges[j + 1] = xEdges[j] + widths[j];
        Plot.Width = xEdges[n];
        var headers = Columns.Children.Cast<StackPanel>().Select(c => (DockPanel)c.Children[0]).ToArray();
        double tallest = 22;
        int cursor = 0;
        foreach (StackPanel c in Columns.Children)
        {
            c.Width = widths[cursor++]; var h = (DockPanel)c.Children[0]; h.Height = double.NaN;
            if (h.Children.Count == 4 && h.Children[3] is TextBlock name)
            {
                name.FontSize = name.Text.Length > 7 && cell < 165 ? 13 : 15;
                var count = (FrameworkElement)h.Children[2];
                count.Measure(new Size(80, 22)); name.Measure(new Size(double.PositiveInfinity, 100));
                bool below = name.DesiredSize.Width + count.DesiredSize.Width + 46 > c.Width;
                DockPanel.SetDock(count, below ? Dock.Bottom : Dock.Right);
                count.HorizontalAlignment = below ? HorizontalAlignment.Left : HorizontalAlignment.Center;
                count.Margin = below ? new(0, 0, 0, 0) : new(4, 0, 0, 0);
            }
            h.Measure(new Size(c.Width, double.PositiveInfinity));
            tallest = Math.Max(tallest, h.DesiredSize.Height - h.Margin.Top - h.Margin.Bottom);
        }
        foreach (var h in headers) h.Height = tallest;
        HeaderClip.Height = AxisHeader.Height = tallest + (Columns.Children.Cast<StackPanel>().Any(c => c.Children.Count > 1) ? 38 : 6);
        if (AxisHeader.Children[0] is FrameworkElement caption) caption.Height = tallest;
        foreach (var f in arrange) f(cell);
    }
    void DrawTimeline()
    {
        Columns.Children.Clear(); AxisHeader.Children.Clear(); Ruler.Children.Clear(); Plot.Children.Clear(); arrange.Clear(); cell = 0;
        var shown = lanes.Select((l, j) => (l, j)).Where(t => !opt.HideEmpty || t.l.Events.Length > 0 || t.l.Error != null).OrderBy(t => SortIndex(opt.LaneOrder, t.l.Key)).ToArray();
        Timeline.Visibility = shown.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Blank.Visibility = shown.Length == 0 ? Visibility.Visible : Visibility.Collapsed; Blank.Text = "暂无安排";
        if (shown.Length == 0) return;
        bool allDay = shown.Any(t => t.l.Events.Any(i => i.AllDay));
        var headHeight = allDay ? 60 : 28;
        HeaderClip.Height = AxisHeader.Height = headHeight;
        var step = GridMinutes(Hour);
        var timeTitle = new Button { Content = step == 30 ? "30分⌄" : $"{step / 60}时⌄", FontSize = 12, MinHeight = 21, Padding = new(3, 1, 3, 1), Foreground = B(muted), Background = Soft, ToolTip = "选择每格时间 · Ctrl 加滚轮" };
        timeTitle.Click += ChooseZoom; AxisHeader.Children.Add(timeTitle);
        if (allDay) { var label = T("全天", 12, muted); label.Margin = new(4, 12, 0, 0); AxisHeader.Children.Add(label); }
        Plot.Height = Ruler.Height = Pad * 2 + Hour * 24 + 12;
        var now = Stamp(Now); var yNow = Y(now); var today = date == Now.Date;
        void LineAt(double y, string color, double height = 1)
        {
            var b = new Border { Height = height, Background = B(color), IsHitTestVisible = false };
            Put(Plot, b, 0, y); arrange.Add(w => b.Width = Plot.Width);
        }
        for (int i = 0; i <= 1440; i += step)
        {
            var y = Pad + i * Hour / 60d;
            LineAt(y, opt.Dark ? "#36363D" : "#E5E5EB");
            if (i != 1440) LineAt(y + Hour * step / 120d, opt.Dark ? "#24242B" : "#F4F4F7");
            if (today && Math.Abs(y - yNow) < 20) continue;
            var label = T($"{i / 60:00}:{i % 60:00}", 12, muted);
            label.Width = 42; label.TextAlignment = TextAlignment.Center; Put(Ruler, label, 0, y - 9);
        }
        if (today)
        {
            LineAt(yNow, red, 1.5);
            var label = T(Now.ToString("HH:mm"), 12, "#FFFFFF", true); label.TextAlignment = TextAlignment.Center;
            Put(Ruler, new Border { CornerRadius = new(9), Child = label, Width = 45, Height = 19, Background = B("#E63935") }, 0, yNow - 9.5);
        }
        var palette = opt.Dark ? nights : colors;
        for (int j = 0; j < shown.Length; j++)
        {
            var (lane, k) = shown[j]; int index = j;
            var pal = palette[(k < opt.Rules.Count ? k + 5 : k - opt.Rules.Count) % palette.Length];
            var col = new StackPanel { Tag = lane.Key };
            bool folded = opt.Folded.Contains(lane.Key);
            var header = LaneHeader(lane, pal, folded);
            col.Children.Add(header); Columns.Children.Add(col);
            var entire = lane.Events.Where(i => i.AllDay).ToArray();
            if (entire.Length == 1)
            {
                var card = Card(entire[0], lane, pal, 25, folded); card.Margin = new(4, 0, 4, 0); col.Children.Add(card);
            }
            else if (entire.Length > 1)
            {
                var list = new Button { Content = folded ? (entire.All(Done) ? "✓" : entire.Length.ToString()) : $"全部 {entire.Length} 项", Background = B(pal.tint), Foreground = B(pal.ink), Margin = new(4, 0, 4, 0), MinHeight = 25, Padding = new(3) };
                list.Click += (_, _) => { ShowSheet(lane.Name + " · 全天"); foreach (var item in entire) { var card = Card(item, lane, pal, 32); card.Margin = new(0, 2, 0, 3); Sheet.Children.Add(card); } };
                col.Children.Add(list);
            }
            if (index > 0)
            {
                var line = new Border { Width = 1, Height = 24 * Hour, Background = B(opt.Dark ? "#2B2B31" : "#F2F2F6"), IsHitTestVisible = false };
                Put(Plot, line, 0, Pad); arrange.Add(w => Canvas.SetLeft(line, xEdges[index]));
            }
            foreach (var placement in Pack(lane.Events))
            {
                var card = Card(placement.Item, lane, pal, placement.Height, folded);
                Put(Plot, card, 0, placement.Y);
                arrange.Add(w =>
                {
                    var part = (xEdges[index + 1] - xEdges[index]) / placement.Count; var inset = Math.Min(4, part * .04);
                    Canvas.SetLeft(card, xEdges[index] + part * placement.Column + inset);
                    card.Width = Math.Max(1, part - inset * 2);
                });
            }
        }
        ResizePlot(); Track();
    }
    record Placement(Item Item, double Y, double Height, int Column, int Count);
    // Partition intersecting intervals, including minimum clickable heights. Do not shift start times.
    List<Placement> Pack(Item[] items)
    {
        var result = new List<Placement>(); var ends = new List<double>(); int first = 0;
        void Finish()
        {
            for (int j = first; j < result.Count; j++) result[j] = result[j] with { Count = ends.Count };
            ends.Clear(); first = result.Count;
        }
        foreach (var i in items.Where(i => !i.AllDay).OrderBy(i => i.Start))
        {
            var y = Y(i.Start); var h = Math.Max(23, Y(i.End) - y - 3);
            if (ends.Count > 0 && ends.Max() <= y) Finish();
            int col = ends.FindIndex(e => e <= y);
            if (col < 0) { col = ends.Count; ends.Add(0); }
            ends[col] = y + h;
            result.Add(new(i, y, h, col, 0));
        }
        Finish(); return result;
    }
    FrameworkElement Card(Item i, Lane lane, (string dot, string tint, string ink) p, double height, bool compact = false)
    {
        if (compact) return Stripe(i, lane, p, height);
        bool done = Done(i), past = Pending(i), live = !done && IsNow(i);
        if (done || past) p = (p.dot, opt.Dark ? "#29292F" : "#F3F4F7", opt.Dark ? "#C0C0C8" : "#62626C");
        var box = new Border { Tag = i, Height = height, CornerRadius = new(Math.Min(height / 3, 10)), Background = B(p.tint), Padding = new(7, height >= 49 ? 5 : 1, 5, 1), Cursor = Cursors.Hand, Focusable = true, ClipToBounds = true };
        var dock = new DockPanel(); box.Child = dock;
        dock.Children.Add(new Border { Width = 3, Background = B(p.dot), CornerRadius = new(2), Margin = new(0, 2, 7, 4) });
        var body = new StackPanel { VerticalAlignment = height < 43 ? VerticalAlignment.Center : VerticalAlignment.Top }; dock.Children.Add(body);
        var title = T((done ? "✓  " : past && height < 46 ? "○  " : "") + i.Title, height >= 49 ? 15 : 13, p.ink, true);
        title.TextWrapping = TextWrapping.Wrap;
        title.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
        title.LineHeight = height < 60 ? 17 : 20;
        var available = height - box.Padding.Top - box.Padding.Bottom - 6;
        title.MaxHeight = Math.Max(1, Math.Floor(available / title.LineHeight)) * title.LineHeight;
        if (done) title.TextDecorations = TextDecorations.Strikethrough;
        body.Children.Add(title);
        var status = done ? "已完成" : past ? "待确认" : live ? "进行中" : "";
        if (!i.AllDay && height >= 43)
        {
            var timing = T(Time(i) + (height < 69 && status != "" ? "  " + status : ""), 12, p.ink); body.Children.Add(timing);
        }
        if (height >= 69)
        {
            if (status != "")
            {
                var remaining = (int)Math.Ceiling((i.End - Stamp(Now)) / 60d);
                var label = T(live ? $"进行中  ·  剩 {Math.Max(1, remaining)} 分钟" : status, 12, done ? (opt.Dark ? "#70DBA4" : "#147A4E") : p.ink, true);
                label.Margin = new(0, 2, 0, 0); body.Children.Add(label);
            }
            if ((status == "" || height >= 89) && (i.Place != "" || i.Online)) body.Children.Add(T(i.Place != "" ? i.Place : "线上会议", 12, p.ink));
        }
        if (live && height >= 98)
        {
            var strip = new Grid { Height = 3, Background = B(opt.Dark ? "#20FFFFFF" : "#16000000"), Margin = new(0, 5, 5, 0) };
            var spent = Math.Clamp(Stamp(Now) - i.Start, 0, i.End - i.Start);
            strip.ColumnDefinitions.Add(new() { Width = new(spent, GridUnitType.Star) }); strip.ColumnDefinitions.Add(new() { Width = new(i.End - i.Start - spent, GridUnitType.Star) });
            strip.Children.Add(new Border { Background = B(p.dot), CornerRadius = new(2) }); body.Children.Add(strip);
        }
        // Reserve whole text lines only. A long title takes priority over location and progress.
        void Fit()
        {
            double space = box.ActualWidth - box.Padding.Left - box.Padding.Right - 10;
            if (space <= 0) return;
            var limit = new Size(space, double.PositiveInfinity);
            title.Measure(limit);
            var rest = available - title.DesiredSize.Height;
            for (int j = 1; j < body.Children.Count; j++)
            {
                var part = (FrameworkElement)body.Children[j]; part.Visibility = Visibility.Visible;
                part.Measure(limit);
                if (rest + .5 < part.DesiredSize.Height) part.Visibility = Visibility.Collapsed;
                else rest -= part.DesiredSize.Height;
            }
        }
        box.SizeChanged += (_, _) => Fit();
        box.ToolTip = i.Title + "\n" + Time(i) + "   " + status + (i.Place != "" ? "\n" + i.Place : "") + "\n右键" + MarkLabel(i);
        if (!i.AllDay)
        {
            var reason = Locked(i);
            box.ToolTip += "\n" + (reason ?? "拖动改期 · 上下边缘调整时间 · Shift 精调");
            if (reason == null && height > 32)
            {
                box.Child = null;
                var wrap = new Grid(); wrap.Children.Add(dock); box.Child = wrap;
                foreach (var align in new[] { VerticalAlignment.Top, VerticalAlignment.Bottom })
                {
                    var handle = new Border
                    {
                        Width = 22,
                        Height = 2,
                        CornerRadius = new(1),
                        Background = B(p.dot),
                        VerticalAlignment = align,
                        Margin = align == VerticalAlignment.Top ? new Thickness(0, -box.Padding.Top + 2, 0, 0) : new Thickness(0, 0, 0, 1),
                        Opacity = 0,
                        IsHitTestVisible = false
                    };
                    wrap.Children.Add(handle);
                    box.MouseEnter += (_, _) => handle.Opacity = .88;
                    box.MouseLeave += (_, _) => handle.Opacity = 0;
                }
            }
        }
        box.MouseEnter += (_, _) => box.Opacity = .84; box.MouseLeave += (_, _) => box.Opacity = 1;
        if (i.AllDay) box.MouseLeftButtonUp += (_, e) => { e.Handled = true; Details(i, lane, p.ink); };
        else BindDrag(box, i, lane, p);
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) Details(i, lane, p.ink); };
        RightClick(box, i, lane); return box;
    }
}

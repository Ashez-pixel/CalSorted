using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace CalSorted;

public partial class Board
{
    readonly Dictionary<string, ScrollViewer> scrolls = new();
    void StyleStrategy()
    {
        StrategyTheme.Content = ThemeButton.Content;
        StrategyPin.Foreground = B(Topmost ? red : muted);
        SpanCycle.Content = $"{spanDays} 天";
        SpanCycle.ToolTip = "切换到 " + (spanDays == 14 ? 30 : spanDays == 30 ? 90 : 14) + " 天";
        foreach (var button in new[] { Span14, Span30, Span90 })
        {
            bool on = button.Tag.ToString() == spanDays.ToString();
            button.Background = on ? (Brush)Resources["Paper"] : Brushes.Transparent;
            button.FontWeight = on ? FontWeights.Bold : FontWeights.Normal;
            button.Foreground = B(on ? ink : muted);
        }
        StrategyFilter.Content = onlyOpen ? "显示全部" : "只看未完";
        StrategyFilter.ToolTip = onlyOpen ? "显示已完成的日程" : "隐藏已完成的日程";
        StrategyFilter.Foreground = B(onlyOpen ? (opt.Dark ? "#80BDFF" : "#0066CC") : ink);
    }
    void SizeColumns(double width)
    {
        if (StrategyColumns == null) return;
        var children = StrategyColumns.Children.OfType<Border>().ToArray();
        int folded = children.Count(x => rangeFold.Contains((string)x.Tag));
        int wide = children.Length - folded;
        double free = width - Strategy.Margin.Left - Strategy.Margin.Right - 58 * folded;
        var fit = Math.Max(1, Math.Min(wide, (int)(free / 218)));
        var size = width < 500 && wide > 1 ? width - Strategy.Margin.Left - Strategy.Margin.Right : Math.Max(218, Math.Floor(free / fit));
        foreach (var column in children) column.Width = rangeFold.Contains((string)column.Tag) ? 50 : Math.Min(440, size - 8);
    }
    void DrawSpan(bool focus)
    {
        if (!strategyOpen) return;
        StyleStrategy(); checkedMinute = Now;
        var offsets = scrolls.ToDictionary(x => x.Key, x => x.Value.VerticalOffset);
        scrolls.Clear(); StrategyColumns.Children.Clear();
        var all = rangeData.SelectMany(x => x.Events).ToArray();
        var done = all.Count(i => rangeDone.Contains(i.Key));
        var pending = all.Count(i => i.End <= Stamp(Now) && !rangeDone.Contains(i.Key));
        var grouped = opt.Group(rangeData).Select((lane, index) => (lane, index))
            .Where(t => t.lane.Events.Length > 0 && (!onlyOpen || t.lane.Events.Any(i => !rangeDone.Contains(i.Key))))
            .OrderBy(t => SortIndex(opt.LaneOrder, t.lane.Key)).ToArray();
        StrategySummary.Text = $"{grouped.Length} 列   ·   {done}/{all.Length} 已完成   ·   {pending} 待确认";
        if (rangeProblem != null && grouped.Length > 0) StrategySummary.Text = "未能刷新 · " + rangeProblem;
        StrategySummary.ToolTip = StrategySummary.Text;
        StrategyStatus.Text = spanStop != null ? "正在读取日历" : rangeProblem ?? (demo ? "演示数据" : $"更新于 {TimeZoneInfo.ConvertTimeFromUtc(loadedAt, China):HH:mm}");
        StrategyStatus.ToolTip = StrategyStatus.Text;
        StrategyStatus.Foreground = B(rangeProblem != null ? red : muted);
        StrategyBlank.Text = grouped.Length != 0 ? "" : spanStop != null ? "正在读取日历…" : rangeProblem ??
            (onlyOpen && all.Length > 0 ? "这段时间的日程已全部完成" : "这段时间没有日程");
        var palette = opt.Dark ? nights : colors;
        foreach (var (lane, index) in grouped)
        {
            var color = palette[(index < opt.Rules.Count ? index + 5 : index - opt.Rules.Count) % palette.Length];
            var mini = rangeFold.Contains(lane.Key);
            var items = OrderedSteps(lane, rangeDone, onlyOpen);
            var completed = lane.Events.Count(i => rangeDone.Contains(i.Key));
            var grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition());
            var column = new Border
            {
                Tag = lane.Key,
                Child = grid,
                Margin = new Thickness(4, 0, 4, 0),
                Background = B(opt.Dark ? "#24242A" : "#F2F4F8"),
                CornerRadius = new CornerRadius(16)
            };
            StrategyColumns.Children.Add(column);
            var header = new StackPanel
            {
                Margin = new Thickness(mini ? 5 : 13, 12, mini ? 5 : 13, 10),
                Cursor = Cursors.Hand,
                ToolTip = lane.Name + (mini ? " · 展开" : " · 折叠"),
                Background = Brushes.Transparent
            };
            header.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                if (!rangeFold.Add(lane.Key)) rangeFold.Remove(lane.Key);
                DrawSpan(false);
            };
            var title = new DockPanel();
            var count = T(mini ? $"{completed}/{lane.Events.Length}" : $"{completed} / {lane.Events.Length}", 12, muted, true);
            var dot = new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(5), Background = B(color.dot), Margin = new Thickness(0, 1, 7, 0) };
            if (!mini)
            {
                DockPanel.SetDock(count, Dock.Right); title.Children.Add(count);
                title.Children.Add(dot);
            }
            var name = T(mini ? string.Concat(lane.Name.EnumerateRunes().Take(2)) : lane.Name, mini ? 13 : 15, ink, true);
            name.Margin = new Thickness(0, 0, mini ? 0 : 6, 0);
            if (mini) name.HorizontalAlignment = HorizontalAlignment.Center;
            else { name.TextWrapping = TextWrapping.Wrap; name.TextTrimming = TextTrimming.None; }
            title.Children.Add(name); header.Children.Add(title);
            if (mini) { count.HorizontalAlignment = HorizontalAlignment.Center; header.Children.Add(count); }
            var track = new Grid { Height = 4, Margin = new Thickness(0, 8, 0, 0) };
            track.Children.Add(new Border { Background = B(opt.Dark ? "#3D3E45" : "#DFE3EA"), CornerRadius = new CornerRadius(2) });
            var fill = new Border { Background = B(color.dot), HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(2) };
            track.Children.Add(fill);
            track.SizeChanged += (_, _) => fill.Width = track.ActualWidth * completed / lane.Events.Length;
            header.Children.Add(track); grid.Children.Add(header);
            var stack = new StackPanel { Margin = new Thickness(8, 0, mini ? 4 : 3, 2) };
            var sv = new ScrollViewer
            {
                Content = stack,
                VerticalScrollBarVisibility = ScrollBarVisibility.Visible,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                CanContentScroll = false,
                PanningMode = PanningMode.VerticalOnly
            };
            scrolls[lane.Key] = sv; Grid.SetRow(sv, 1); grid.Children.Add(sv);
            int firstFuture = Array.FindIndex(items, i => !rangeDone.Contains(i.Key) && i.End > Stamp(Now));
            for (int i = 0; i < items.Length; i++)
            {
                stack.Children.Add(StepCard(items[i], lane, color, mini, i == firstFuture));
            }
            int target = FocusIndex(items, Stamp(Now), rangeDone);
            bool keep = !focus && offsets.ContainsKey(lane.Key);
            void Position()
            {
                if (!strategyOpen || !scrolls.TryGetValue(lane.Key, out var active) || active != sv || stack.Children.Count == 0) return;
                if (keep) sv.ScrollToVerticalOffset(offsets[lane.Key]);
                else if (target == 0) sv.ScrollToTop();
                else if (target > 0) sv.ScrollToVerticalOffset(VisualTreeHelper.GetOffset(stack.Children[target]).Y);
            }
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, Position);
        }
        LayoutStrategy(demo ? Width : ActualWidth);
    }
    Border StepCard(Item item, Lane lane, (string dot, string tint, string ink) color, bool mini, bool next)
    {
        var done = rangeDone.Contains(item.Key);
        var state = StateOf(item);
        var pastDue = state == "待确认";
        var label = next && state == "待开始" ? "下一项" : state;
        var accent = done ? (opt.Dark ? "#60DAA3" : "#098454") : pastDue ? (opt.Dark ? "#FFB765" : "#AB5700") : next ? color.ink : muted;
        var bg = next ? B(color.tint) : (Brush)Resources["Paper"];
        var card = new Border
        {
            Tag = item,
            Cursor = Cursors.Hand,
            CornerRadius = new CornerRadius(mini ? 7 : 11),
            Background = mini ? B(color.tint) : bg,
            Margin = new Thickness(0, 0, 0, 7),
            Padding = new Thickness(mini ? 2 : 10, mini ? 5 : 9, mini ? 2 : 10, mini ? 5 : 10),
            BorderThickness = new Thickness(1),
            BorderBrush = next ? B(color.dot) : Brushes.Transparent
        };
        var when = Local(item.Start).ToString(item.AllDay ? "M/d  全天" : "M/d  HH:mm");
        card.ToolTip = $"{item.Title}\n{when}  ·  {state}";
        System.Windows.Automation.AutomationProperties.SetName(card, $"{item.Title} {when} {state}");
        if (mini)
        {
            var glyph = T(done ? "✓" : pastDue ? "!" : next ? "▶" : "·", 14, accent, true);
            glyph.HorizontalAlignment = HorizontalAlignment.Center; card.Child = glyph;
        }
        else
        {
            var stack = new StackPanel();
            var top = new DockPanel();
            var status = T((done ? "✓  " : pastDue ? "●  " : "") + label, 12, accent, true);
            DockPanel.SetDock(status, Dock.Right); top.Children.Add(status);
            var stamp = T(when, 12, next ? color.ink : muted); top.Children.Add(stamp);
            stack.Children.Add(top);
            var title = T(item.Title, 14, next ? color.ink : done ? (opt.Dark ? "#B7BBC3" : "#606876") : ink, !done);
            title.TextWrapping = TextWrapping.Wrap; title.TextTrimming = TextTrimming.None;
            title.Margin = new Thickness(0, 4, 0, 0);
            stack.Children.Add(title); card.Child = stack;
        }
        card.MouseEnter += (_, _) => card.BorderBrush = B(color.dot);
        card.MouseLeave += (_, _) => card.BorderBrush = next ? B(color.dot) : Brushes.Transparent;
        card.MouseLeftButtonUp += (_, e) => { e.Handled = true; StrategyDetails(item, lane); };
        var menu = new ContextMenu { Background = (Brush)Resources["Paper"], Foreground = B(ink) };
        var mark = new MenuItem { Header = done ? "撤销完成" : "标记完成", Foreground = B(ink), Background = Soft };
        mark.Click += (_, _) => SetStrategyMark(item, !done);
        menu.Items.Add(mark); card.ContextMenu = menu;
        return card;
    }
}

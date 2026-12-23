using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
namespace CalSorted;

public partial class Board
{
    readonly Reader strategyReader = new();
    CancellationTokenSource? spanStop;
    int spanDays = 30;
    DateTime center, loadedAt, checkedMinute;
    bool strategyOpen, onlyOpen, checkingMark;
    Lane[] rangeData = [];
    HashSet<string> rangeDone = [];
    readonly HashSet<string> rangeFold = [];
    (long, long) archiveStamp;
    string? rangeProblem;
    static DateTime RangeStart(DateTime anchor, int days) => anchor.Date.AddDays(-((days - 1) / 2));
    DateTime FirstDay => RangeStart(center, spanDays);
    DateTime LastDay => FirstDay.AddDays(spanDays - 1);
    static Visibility VisibleIf(bool show) => show ? Visibility.Visible : Visibility.Collapsed;
    void LayoutStrategy(double width)
    {
        if (StrategyButton == null || Strategy == null) return;
        if (width < 520) ShortDate.Visibility = Visibility.Collapsed;
        if (width < 554) Clock.Visibility = Visibility.Collapsed;
        if (width < 622) Status.Visibility = Visibility.Collapsed;
        if (width < 955) Stats.Visibility = Visibility.Collapsed;
        if (!strategyOpen) return;
        SpanOptions.Visibility = VisibleIf(width >= 640);
        SpanCycle.Visibility = VisibleIf(width < 640);
        StrategySummary.Visibility = VisibleIf(width >= 505);
        StrategyPin.Visibility = VisibleIf(width >= 410);
        StrategyStatus.Visibility = VisibleIf(width >= 600);
        Strategy.Margin = new Thickness(width < 500 ? 9 : 17, 10, width < 500 ? 9 : 17, 8);
        StrategyDates.Text = FirstDay.ToString(width < 540 ? "M/d" : "yyyy/M/d") + " – " + LastDay.ToString(width < 540 || LastDay.Year == FirstDay.Year ? "M/d" : "yyyy/M/d");
        StrategyDates.ToolTip = $"{FirstDay:yyyy/M/d} – {LastDay:yyyy/M/d}";
        SizeColumns(width);
    }
    bool StrategyKey(KeyEventArgs e)
    {
        if (Shade.Visibility == Visibility.Visible) return false;
        if (e.Key == Key.G && Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            if (strategyOpen) CloseStrategy(this, e); else OpenStrategy(this, e);
            return true;
        }
        if (!strategyOpen) return false;
        switch (e.Key)
        {
            case Key.Escape: CloseStrategy(this, e); break;
            case Key.Left: MoveSpan(-1); break;
            case Key.Right: MoveSpan(1); break;
            case Key.F5: RefreshStrategy(this, e); break;
            case Key.Home: FocusStrategy(this, e); break;
            case Key.D when Keyboard.Modifiers == ModifierKeys.Control: StrategyThemeClick(this, e); break;
            case Key.P when Keyboard.Modifiers == ModifierKeys.Control: StrategyPinClick(this, e); break;
            default: return true;
        }
        e.Handled = true; return true;
    }
    void OpenStrategy(object sender, RoutedEventArgs e)
    {
        if (strategyOpen || saving || movingHeader != null || gesture != null || closing) return;
        if (!demo && !Configured) { ConnectionSheet(); return; }
        strategyOpen = true; center = date;
        MainPane.Visibility = Visibility.Hidden;
        Strategy.Visibility = Visibility.Visible;
        StrategyScroll.ScrollToLeftEnd();
        Strategy.Focus();
        ReadSpan(true);
    }
    void CloseStrategy(object sender, RoutedEventArgs e)
    {
        if (checkingMark) return;
        strategyOpen = false; spanStop?.Cancel();
        Strategy.Visibility = Visibility.Collapsed; MainPane.Visibility = Visibility.Visible;
        StrategyColumns.Children.Clear(); rangeData = []; scrolls.Clear();
        Render(); Track();
    }
    void StopStrategy()
    {
        spanStop?.Cancel(); strategyReader.Dispose();
    }
    void StrategyThemeClick(object s, RoutedEventArgs e) { ToggleTheme(s, e); DrawSpan(false); }
    void StrategyPinClick(object s, RoutedEventArgs e) { TogglePin(s, e); StyleStrategy(); }
    void PickSpan(object sender, RoutedEventArgs e)
    {
        if (checkingMark) return;
        var days = ((Button)sender).Tag is string t ? int.Parse(t) : spanDays switch { 14 => 30, 30 => 90, _ => 14 };
        if (spanDays == days) return;
        spanDays = days; ReadSpan(true);
    }
    void PageStrategy(object sender, RoutedEventArgs e) => MoveSpan(int.Parse((string)((Button)sender).Tag));
    void MoveSpan(int direction)
    {
        if (checkingMark) return;
        var next = center.AddDays(spanDays * direction);
        if (next.Year < 1971 || next.Year > 2099) return;
        center = next; ReadSpan(true);
    }
    void FocusStrategy(object s, RoutedEventArgs e)
    {
        if (checkingMark) return;
        if (center != Now.Date) { center = Now.Date; ReadSpan(true); }
        else DrawSpan(true);
    }
    void FilterStrategy(object s, RoutedEventArgs e) { onlyOpen = !onlyOpen; DrawSpan(true); }
    void RefreshStrategy(object s, RoutedEventArgs e) => ReadSpan(false);
    void StrategyWheel(object s, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift) || !OverScroll(e.OriginalSource as DependencyObject))
        {
            StrategyScroll.ScrollToHorizontalOffset(StrategyScroll.HorizontalOffset - e.Delta * 1.6);
            e.Handled = true;
        }
    }
    bool OverScroll(DependencyObject? element)
    {
        for (var v = element; v is Visual && v != StrategyScroll; v = VisualTreeHelper.GetParent(v))
            if (v is ScrollViewer scroll && scroll.ScrollableHeight > 0) return true;
        return false;
    }
    void StrategyTick()
    {
        if (!strategyOpen || closing || spanStop != null || checkingMark) return;
        if ((DateTime.UtcNow - loadedAt).TotalMinutes >= 3) { ReadSpan(false); return; }
        try
        {
            if (Now.Minute != checkedMinute.Minute || (!demo && Versions() != archiveStamp))
            {
                ReadRangeMarks(); DrawSpan(false);
            }
        }
        catch { rangeProblem = "完成记录未核实"; DrawSpan(false); }
    }
    void ReadRangeMarks()
    {
        if (demo) return;
        archiveStamp = Versions();
        rangeDone = Confirmations.Load(Confirmations.Archive, rangeData);
    }
    async void ReadSpan(bool changed)
    {
        spanStop?.Cancel();
        using var request = new CancellationTokenSource();
        spanStop = request;
        if (changed) { rangeData = []; rangeDone.Clear(); StrategyScroll.ScrollToLeftEnd(); }
        rangeProblem = null;
        DrawSpan(changed);
        try
        {
            var data = demo ? StrategySample() : await ReviewPlan.Fetch(strategyReader, FirstDay, LastDay.AddDays(1), request.Token, part =>
            {
                if (spanStop == request) StrategyBlank.Text = rangeData.Length == 0 ? "读取飞书日历\n" + part : "";
            });
            if (request.IsCancellationRequested || !strategyOpen || closing) return;
            rangeData = data;
            try { ReadRangeMarks(); } catch { rangeProblem = "完成记录未核实"; rangeDone.Clear(); }
        }
        catch (OperationCanceledException) { return; }
        catch (Exception ex)
        {
            if (request.IsCancellationRequested) return;
            rangeProblem = ex is ReviewError ? ex.Message : "日历同步失败，请刷新重试。";
        }
        finally
        {
            if (spanStop == request) spanStop = null;
        }
        loadedAt = DateTime.UtcNow;
        if (strategyOpen && !closing) { DrawSpan(changed); if (rangeProblem != null && rangeData.Length > 0) ShowNotice(rangeProblem); }
    }
    static Item[] OrderedSteps(Lane column, HashSet<string> done, bool remaining) =>
        column.Events.Where(i => !remaining || !done.Contains(i.Key)).OrderBy(i => i.Start).ThenBy(i => i.End).ThenBy(i => i.Title).ToArray();
    static int FocusIndex(Item[] steps, long point, HashSet<string> done)
    {
        var next = Array.FindIndex(steps, t => t.End > point && !done.Contains(t.Key));
        if (next < 0) next = steps.Length - 1;
        return Math.Max(0, next - 1);
    }
    string StateOf(Item i)
    {
        if (rangeDone.Contains(i.Key)) return "已完成";
        if (i.End <= Stamp(Now)) return "待确认";
        if (i.Start <= Stamp(Now)) return "进行中";
        return "待开始";
    }
    void StrategyDetails(Item item, Lane lane)
    {
        var source = rangeData.FirstOrDefault(l => l.Events.Any(v => ReferenceEquals(v, item)));
        ShowSheet(item.Title);
        Line(lane.Name + (source != null && source.Key != lane.Key ? " · " + source.Name : "") + "   ·   " + StateOf(item), ink);
        var start = Local(item.Start); var end = Local(item.End);
        Line(item.AllDay ? $"{start:yyyy/M/d}  全天" : $"{start:yyyy/M/d HH:mm} – " + end.ToString(start.Date == end.Date ? "HH:mm" : "yyyy/M/d HH:mm"));
        if (item.Place.Length > 0) Line(item.Place);
        if (item.Notes.Length > 0) Line(item.Notes);
        void ActionButton(string caption, Action action)
        {
            var b = new Button { Content = caption, Background = Soft, Margin = new Thickness(0, 7, 0, 0) };
            b.Click += (_, _) => action(); Sheet.Children.Add(b);
        }
        if (!demo) ActionButton("查看当天日程", () => { HideSheet(); CloseStrategy(this, new()); SelectDate(start.Date); });
        var set = !rangeDone.Contains(item.Key);
        ActionButton(set ? "标记完成" : "撤销完成", () => { HideSheet(); SetStrategyMark(item, set); });
    }
    async void SetStrategyMark(Item item, bool value)
    {
        if (checkingMark || !strategyOpen || saving || closing) return;
        if (demo)
        {
            if (value) mockDone.Add(item.Key); else mockDone.Remove(item.Key); rangeDone = mockDone.ToHashSet();
            DrawSpan(false); return;
        }
        checkingMark = true; saving = true;
        try
        {
            var day = Local(item.Start);
            var result = await strategyReader.Read(ReviewPlan.Day(day));
            if (result.Error != null || result.Cols == null || result.Cols.Any(c => c.Error != null))
                throw new ReviewError("没能读全飞书日历，请刷新重试。");
            var found = result.Cols.SelectMany(l => l.Events.Where(i => i.Key == item.Key).Select(i => (i, l))).ToArray();
            if (found.Length != 1 || item.Key.Length != 64 || SyncTool.Ref(item) != SyncTool.Ref(found[0].i))
                throw new ReviewError("原日程已变化，请刷新后核对。");
            var slot = item.AllDay ? $"{day:yyyy-MM-dd} 全天" : $"{day:yyyy-MM-dd HH:mm} – {Local(item.End):yyyy-MM-dd HH:mm}";
            Confirmations.Set(Confirmations.Archive, item.Key, value, item.Title, found[0].l.Name, slot, Now);
            ReadRangeMarks(); Render(); DrawSpan(false);
            ShowNotice(value ? "已标记完成" : "已撤销完成");
        }
        catch (Exception e) { ShowNotice(e is ReviewError ? e.Message : "完成状态未核实，请刷新重试。"); }
        finally { checkingMark = false; saving = false; }
    }
}

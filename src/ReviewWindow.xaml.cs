using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using System.IO;
using System.Globalization;
using static CalSorted.ReviewPlan;
namespace CalSorted;

public partial class ReviewWindow : Window
{
    readonly Reader reader = new();
    readonly CancellationTokenSource stop = new();
    readonly bool dark, demo;
    readonly Board board;
    static DateTime Now => Local(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
    readonly DateTime First = Now.Date.AddDays(-35);
    bool aiAllowed;
    static readonly CultureInfo Zh = CultureInfo.GetCultureInfo("zh-CN");
    Past[] past = [];
    Lane[] history = [];
    HashSet<string> marked = [];
    List<Pick> picks = [];
    List<Proposal> plans = [];
    HashSet<string> selected = [];
    int skipped;
    bool personal, writing, flying, started, planning, hasPlan;
    internal bool Running => planning || writing;
    bool KeepWindow => planning || writing || hasPlan;
    void Dismiss() { if (KeepWindow) Hide(); else Close(); }
    void PlanningStep(string title, int step)
    {
        board.ScheduleStatus(title + " · 查看进度", step);
        Exit.ToolTip = "收起，排期会继续";
        Range.Text = title; Progress(step, 4);
        Actions("", null, "在后台继续", Hide);
    }
    void FinishPlanning(bool failed)
    {
        planning = false;
        if (failed) { Progress(0, 0); Range.Text = "排期未完成"; }
        Exit.ToolTip = failed ? "关闭" : "收起方案，稍后继续";
        board.ScheduleStatus(failed ? "排期未完成 · 查看原因" : "排期完成 · 查看方案", failed ? 0 : 4, failed);
        board.ShowPlan();
    }
    double? origin;
    double progress;
    Action? left, right;
    static Brush B(string color) => (Brush)new BrushConverter().ConvertFromString(color)!;
    Brush ColorOf(string name) => (Brush)Resources[name];
    static Visibility V(bool show) => show ? Visibility.Visible : Visibility.Collapsed;
    Past? current;
    public ReviewWindow(Board owner, bool night, bool preview)
    {
        board = owner; demo = preview; dark = night;
        InitializeComponent(); store = demo ? null : PlanStore.Local;
        foreach (var k in new[] { "Text", "Soft", "Sub", "Paper", "Hover", "Press", "Edge", "Thumb" }) Resources[k] = owner.Resources[k];
        Resources[typeof(Button)] = owner.Resources[typeof(Button)];
        Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = owner.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)];
        void Shade(string key, string light, string night) => Resources[key] = B(dark ? night : light);
        Shade("Accent", "#0969D8", "#65ADFF"); Shade("Green", "#087A49", "#68DFA2"); Shade("Orange", "#A75405", "#FFBB6A");
        Shade("Mint", "#E0F7EA", "#143F31"); Shade("Peach", "#FFF0DC", "#472E19");
        Shade("Shadow1", "#DFE3EA", "#3A3B44"); Shade("Shadow2", "#EFF1F5", "#28282E");
        Range.Text = $"{First:yyyy.MM.dd} 至今"; Buttons.Visibility = Visibility.Collapsed;
        Loaded += (_, _) => { if (started) return; started = true; if (!demo) Begin(); else Example(true); };
        Closing += (_, e) => { if (KeepWindow) { e.Cancel = true; Dispatcher.BeginInvoke(() => Hide()); return; } stop.Cancel(); };
        Closed += (_, _) => { reader.Dispose(); };
    }
    void MoveReview(object s, MouseButtonEventArgs e) { if (e.LeftButton == MouseButtonState.Pressed && !e.Handled) DragMove(); }
    void ExitReview(object s, RoutedEventArgs e) => Dismiss();
    void ResizeTrack(object s, SizeChangedEventArgs e) { if (Fill != null) Fill.Width = Track.ActualWidth * progress; }
    void Progress(int n, int total)
    {
        Count.Text = total > 0 ? $"{n} / {total}" : "";
        progress = total > 0 ? Math.Clamp((double)n / total, 0, 1) : 0;
        Fill.Width = Track.ActualWidth * progress;
    }
    void Actions(string a, Action? l, string b, Action? r, bool card = false)
    {
        left = l; right = r; Buttons.Visibility = V(l != null || r != null);
        LeftAction.Content = a; LeftAction.Visibility = V(l != null); LeftAction.Background = ColorOf(card ? "Mint" : "Soft"); LeftAction.Foreground = ColorOf(card ? "Green" : "Text");
        RightAction.Content = b; RightAction.Visibility = V(r != null); RightAction.Background = card ? ColorOf("Peach") : B("#086BDE"); RightAction.Foreground = card ? ColorOf("Orange") : Brushes.White;
        Grid.SetColumn(RightAction, l == null ? 0 : 1); Grid.SetColumnSpan(RightAction, l == null ? 2 : 1);
    }
    void LeftClick(object s, RoutedEventArgs e) => left?.Invoke();
    void RightClick(object s, RoutedEventArgs e) => right?.Invoke();
    void Message(string title, string detail, bool loading = true)
    {
        current = null; Deck.Visibility = ListView.Visibility = Undo.Visibility = Visibility.Collapsed;
        Wait.Visibility = Visibility.Visible; State.Text = title; Detail.Text = detail; Spinner.Visibility = V(loading);
        Glyph.Text = loading ? "\uE787" : "\uE73E"; Actions("", null, "", null);
    }
    void Failure(Exception error, Action retry, bool maySave = false)
    {
        if (stop.IsCancellationRequested) return;
        Heading.Text = "清理积压";
        Message("暂时无法继续", error is ReviewError ? error.Message : error is OperationCanceledException ? "AI 排期超时，原日程未改。" : "请检查日历连接和本地档案后重试。", false);
        Glyph.Text = "\uE7BA";
        if (maySave) Detail.Text += "\n可手动安排，也可只保存已完成的日程。";
        if (maySave) Actions("手动安排", Manual, "重试排期", Plan);
        else Actions("关闭", Close, "重试", retry);
    }
    async void Begin()
    {
        try
        {
            if (RestorePlan()) return;
            Message("读取历史日程", "正在核对完成记录");
            marked = Confirmations.Load(Confirmations.Archive, []);
            var now = Now;
            history = await Fetch(reader, First, now.Date.AddDays(1), stop.Token, s => Detail.Text = s);
            marked = Confirmations.Load(Confirmations.Archive, history);
            past = Pending(history, marked, now, out skipped);
            var ids = past.Select(x => x.Id).ToHashSet();
            picks = Load().Where(x => ids.Contains(x.Id)).DistinctBy(x => x.Id).ToList();
            if (past.Length == 0)
            {
                Message(skipped == 0 ? "已经整理完了" : "有日程需要核对", skipped == 0 ? "没有已过期且未勾选的日程。" : $"{skipped} 项缺少唯一标识，请在飞书核对。", false); Actions("", null, "返回日程", Close); return;
            }
            if (picks.Count == past.Length)
            {
                Message("上次的选择已保留", $"{picks.Count(p => p.Done)} 项待确认完成，{picks.Count(p => !p.Done)} 项待重排。", false);
                Actions("重新逐项选", Restart, "继续整理", Plan); return;
            }
            ShowNext();
        }
        catch (Exception e) { Failure(e, Begin); }
    }
    void Restart()
    {
        aiAllowed = false; hasPlan = false; board.ScheduleStatus("", 0); Exit.ToolTip = "关闭";
        try { picks.Clear(); Persist(); DropPlan(); Begin(); } catch (Exception e) { Failure(e, Begin); }
    }
    void Persist() { if (!demo) Save(picks); }
    void ShowNext()
    {
        var chosen = picks.Select(x => x.Id).ToHashSet();
        current = past.FirstOrDefault(t => !chosen.Contains(t.Id));
        if (current == null) { Plan(); return; }
        var i = current.Event;
        Range.Text = $"{First:yyyy.MM.dd} 至今"; Heading.Text = "清理积压"; Undo.Visibility = V(picks.Count > 0);
        Wait.Visibility = ListView.Visibility = Visibility.Collapsed; Deck.Visibility = Visibility.Visible;
        Progress(picks.Count + 1, past.Length);
        var index = Math.Max(0, Array.FindIndex(history, l => l.Name == current.Calendar)) % 6;
        string[] dots = ["#1889FF", "#A562EE", "#EA8612", "#24B675", "#FF4776", "#6662DF"];
        string[] light = ["#E4F1FF", "#F3EAFF", "#FFF1DD", "#DEF7EB", "#FFEAF0", "#EDEBFF"];
        string[] night = ["#132F4D", "#342648", "#432F20", "#14392E", "#492633", "#282747"];
        Dot.Fill = B(dots[index]); Card.Background = B((dark ? night : light)[index]); Hair.Background = ColorOf("Text");
        LaneLabel.Text = current.Calendar; LaneLabel.ToolTip = current.Calendar;
        Moment.Text = current.When.ToString("yyyy 年 M 月 d 日   dddd", Zh);
        Moment.Foreground = Description.Foreground = Length.Foreground = B(dark ? "#C2CBDA" : "#536075");
        Subject.Text = i.Title;
        var desc = string.Join(" · ", new[] { current.Limit, i.Place, i.Notes }.Where(v => !string.IsNullOrWhiteSpace(v)));
        Description.Text = desc; Description.ToolTip = desc.Length > 0 ? desc : null; Description.Visibility = V(desc.Length > 0);
        var end = Local(i.End);
        Times.Text = i.AllDay ? "全天" : current.When.ToString("HH:mm") + " – " + end.ToString(end.Date == current.When.Date ? "HH:mm" : "M/d HH:mm");
        Length.Text = i.AllDay ? "" : $"{(i.End - i.Start) / 60} 分钟";
        personal = current.Personal; KindStyle();
        DoneCount.Text = $"已完成  {picks.Count(x => x.Done)}"; LaterCount.Text = $"待重排  {picks.Count(x => !x.Done)}";
        Hint.Text = picks.Count + 1 == past.Length ? "最后一张，随后确认安排" : "左右滑动或按方向键";
        Actions("←   已完成", () => Decide(true), "稍后安排   →", () => Decide(false), true);
    }
    void KindStyle()
    {
        Kind.Content = personal ? "生活  ⇄" : "工作  ⇄"; Kind.Background = B(dark ? "#45000000" : "#BDFFFFFF");
    }
    void ToggleKind(object sender, RoutedEventArgs e) { personal = !personal; KindStyle(); }
    void Keys(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { Dismiss(); e.Handled = true; return; }
        if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control && Undo.IsVisible) { UndoLast(this, e); e.Handled = true; return; }
        if (current == null || e.Key is not (Key.Left or Key.Right)) return;
        e.Handled = true; if (!e.IsRepeat && origin == null) Decide(e.Key == Key.Left);
    }
    void Hold(object s, MouseButtonEventArgs e)
    {
        if (flying || current == null || e.Handled || e.OriginalSource is not Visual) return;
        for (var v = e.OriginalSource as DependencyObject; v != null && v != Card; v = VisualTreeHelper.GetParent(v))
        {
            if (v is System.Windows.Controls.Primitives.ButtonBase or System.Windows.Controls.Primitives.ScrollBar or System.Windows.Controls.Primitives.Thumb) return;
        }
        origin = e.GetPosition(Root).X; Card.CaptureMouse(); e.Handled = true;
    }
    void Slide(object s, MouseEventArgs e)
    {
        if (origin == null || flying) return;
        Shift.X = Math.Clamp(e.GetPosition(Root).X - origin.Value, -240, 240); Tilt.Angle = Shift.X / 19;
        Hint.Text = Shift.X <= -62 ? "松开标为完成" : Shift.X >= 62 ? "松开加入待重排" : "左右滑动或按方向键";
    }
    void ReleaseCard(object s, MouseEventArgs e) { if (origin != null) { origin = null; ResetCard(); } }
    void ResetCard()
    {
        Shift.BeginAnimation(TranslateTransform.XProperty, null); Tilt.BeginAnimation(RotateTransform.AngleProperty, null);
        Shift.X = Tilt.Angle = 0; Hint.Text = "左右滑动或按方向键"; flying = false;
    }
    void DropCard(object s, MouseButtonEventArgs e)
    {
        if (origin == null) return; origin = null; Card.ReleaseMouseCapture();
        if (Math.Abs(Shift.X) >= 62) Decide(Shift.X < 0); else ResetCard();
    }
    void Decide(bool done)
    {
        if (current == null || flying || demo) return;
        flying = true;
        var item = new Pick(current.Id, done, personal); picks.Add(item);
        try { Persist(); } catch { picks.Remove(item); ResetCard(); Failure(new ReviewError("无法保存选择，请检查本机存储空间。"), Begin); return; }
        double sign = done ? -1 : 1;
        var anim = new DoubleAnimation(sign * ActualWidth, TimeSpan.FromMilliseconds(170)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseIn } };
        anim.Completed += (_, _) => { ResetCard(); if (!stop.IsCancellationRequested) ShowNext(); };
        Tilt.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(sign * 13, anim.Duration));
        Shift.BeginAnimation(TranslateTransform.XProperty, anim);
    }
    void UndoLast(object s, RoutedEventArgs e)
    {
        if (flying || picks.Count == 0 || writing) return;
        try
        {
            aiAllowed = false; hasPlan = false; board.ScheduleStatus("", 0); Exit.ToolTip = "关闭"; var previous = picks[^1]; picks.RemoveAt(picks.Count - 1); Persist(); if (restored) { DropPlan(); Begin(); return; }
            DropPlan();
            past = past.OrderBy(x => x.Id != previous.Id).ToArray();
            ShowNext(); personal = previous.Life; KindStyle();
        }
        catch (Exception ex) { Failure(ex, Begin); }
    }


    void Manual()
    {
        plans = past.Where(t => picks.Any(x => !x.Done && x.Id == t.Id)).Select(t => new Proposal(t, null, t.Limit ?? "请选择新时间", picks.Single(x => x.Id == t.Id).Life)).ToList();
        Results(); board.ScheduleStatus("查看安排", 4);
    }
    async void Plan()
    {
        if (demo || Running) return;
        try
        {
            Heading.Text = "重排日程"; Progress(past.Length, past.Length);
            plans = []; selected.Clear();
            var pool = past.Where(t => picks.Any(x => !x.Done && x.Id == t.Id)).ToArray();
            if (pool.Length > 0 && !aiAllowed)
            {
                Message("怎么安排这批日程？", "手动安排无需 AI。使用 AI 会将待重排标题、日历名、原时段、近期习惯统计和未来两周的忙闲时段发给 Codex，消耗你的额度。", false);
                Glyph.Text = "\uE787";
                Actions("手动安排", Manual, "用 AI 排期", () => { aiAllowed = true; Plan(); });
                return;
            }
            if (pool.Length > 0)
            {
                planning = true;
                Hide();
                Message("检查 AI 额度", "本次选择已保存在本机。");
                PlanningStep("检查 AI 额度", 1);
                var quota = await ReviewQuota.Check(stop.Token);
                if (quota.Blocked) throw new ReviewError(quota.Text);
                var warning = quota.Known ? quota.Text : "暂时查不到额度。";
                Message("查找未来两周的空档", "正在核对各本日历");
                PlanningStep("查找空档", 2);
                var now = Now;
                var future = await Fetch(reader, now.Date, now.Date.AddDays(Horizon), stop.Token, s => Detail.Text = warning + "\n" + s);
                var life = picks.Where(v => v.Life).Select(v => v.Id).ToHashSet();
                Message($"正在分析 {pool.Length} 项日程", warning + "\n结合近 35 天的安排和完成记录选择时段。\n工作只排周一至周六。");
                PlanningStep("AI 正在排期", 3);
                // Aggregate the decisions in this review into recent completion patterns.
                var observed = marked.ToHashSet();
                foreach (var p in past.Where(p => picks.Any(x => x.Id == p.Id && x.Done))) observed.Add(p.Event.Key);
                var advice = await Analyze(Request(pool, life, history, observed, future, now), stop.Token);
                stop.Token.ThrowIfCancellationRequested();
                plans = ReviewPlan.Arrange(pool, life, future, now, advice);
            }
            Results();
            if (planning) FinishPlanning(false);
        }
        catch (Exception e)
        {
            Failure(e, Plan, true);
            if (planning) FinishPlanning(true);
        }
    }
    TextBlock Text(string text, double size, string brush = "Text", bool bold = false) => new() { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap, Foreground = ColorOf(brush), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, Margin = new(0, 2, 0, 3) };
    void Results(bool reset = true)
    {
        hasPlan = picks.Count > 0 && !demo;
        if (hasPlan) Exit.ToolTip = "收起方案，稍后继续";
        var scroll = reset ? 0 : ListView.VerticalOffset;
        Heading.Text = "确认安排"; current = null; Undo.Visibility = V(picks.Count > 0);
        Wait.Visibility = Deck.Visibility = Visibility.Collapsed; ListView.Visibility = Visibility.Visible;
        Rows.Children.Clear(); ListView.ScrollToVerticalOffset(scroll);
        Range.Margin = new(0); Range.Text = $"已完成 {picks.Count(p => p.Done)} 项"; Progress(0, 0); Fill.Width = Track.ActualWidth;
        if (reset) selected = plans.Where(p => p.Start != null).Select(p => p.Task.Id).ToHashSet();
        SaveStatus(reset);
        void Refresh()
        {
            Count.Text = $"改期 {selected.Count} 项   暂留 {plans.Count - selected.Count} 项";
            var done = picks.Count(p => p.Done);
            if (demo) return;
            Actions("重新逐项选", Restart,
             selected.Count > 0 ? "确认并同步飞书" : done > 0 ? "保存完成记录" : "保留到下次", selected.Count + done > 0 ? Apply : KeepForLater);
        }
        Refresh();
        if (demo) { Actions("", null, "退出演示", Close); Undo.Visibility = Visibility.Collapsed; }
        if (skipped > 0) Rows.Children.Add(Text($"{skipped} 项缺少唯一标识，未纳入本次整理。", 13, "Orange"));
        if (plans.Count == 0) Rows.Children.Add(Text("确认后，完成记录将保存在本机。", 14, "Sub"));
        else Rows.Children.Add(Text("只同步勾选的日程，其他日程留到下次。", 13, "Sub"));
        foreach (var plan in plans)
        {
            var p = plan.Task;
            var row = new StackPanel { Margin = new(14, 10, 14, 11) };
            var wrap = new Border { CornerRadius = new(14), Background = ColorOf("Soft"), Margin = new(0, 7, 0, 2), Child = row };
            var date = plan.Start is DateTime d ? $"{d.ToString("M 月 d 日 ddd", Zh)}   {d:HH:mm} – {plan.End:HH:mm}" : "暂不改期";
            var line = new DockPanel();
            if (plan.Start != null)
            {
                var cb = new CheckBox { IsChecked = selected.Contains(p.Id), VerticalAlignment = VerticalAlignment.Center, ToolTip = "取消勾选可暂不改期", Cursor = Cursors.Hand };
                cb.Click += (_, _) =>
                {
                    if (cb.IsChecked == true)
                    {
                        var issue = ValidateSlot(plan, plans, selected, Now);
                        if (!demo && issue != null) { cb.IsChecked = false; ShowIssue(row, issue); return; }
                        selected.Add(p.Id);
                    }
                    else selected.Remove(p.Id);
                    SaveCheckBox(cb, row, plan); Refresh();
                };
                DockPanel.SetDock(cb, Dock.Right); line.Children.Add(cb);
            }
            line.Children.Add(Text(date, 14, plan.Start == null ? "Orange" : "Accent", true)); row.Children.Add(line);
            row.Children.Add(Text(p.Event.Title, 15, "Text", true));
            row.Children.Add(Text($"{p.Calendar}  ·  原 {p.When:M/d HH:mm}" + (plan.Life && p.Calendar == "生活" ? "" : plan.Life ? "  ·  生活" : "  ·  工作"), 12, "Sub"));
            row.Children.Add(Text(plan.Reason, 13, "Sub"));
            if (p.Limit == null) AddEditor(row, plan);
            RegisterCard(p.Id, row); Rows.Children.Add(wrap);
        }
        if (picks.Any(p => p.Done))
        {
            Rows.Children.Add(Text("已完成", 15, "Green", true));
            foreach (var p in past.Where(p => picks.Any(x => x.Id == p.Id && x.Done)))
            {
                var finished = new StackPanel(); finished.Children.Add(Text($"{p.When:M/d HH:mm}  {p.Event.Title}", 13));
                RegisterCard(p.Id, finished); Rows.Children.Add(finished);
            }
        }
    }
    void KeepForLater() { hasPlan = false; Close(); }
    async void Apply()
    {
        if (demo || writing) return;
        if (!board.CanReviewWrite) { Rows.Children.Insert(0, Text("请等当前日程保存后再同步。", 14, "Orange")); ListView.ScrollToTop(); return; }
        foreach (var plan in plans.Where(p => selected.Contains(p.Task.Id)))
        {
            var issue = ValidateSlot(plan, plans, selected, Now);
            if (issue != null) { Rows.Children.Insert(0, Text(plan.Task.Event.Title + " · " + issue, 14, "Orange")); ListView.ScrollToTop(); return; }
        }
        hasPlan = false; writing = true;
        board.ReviewWrite(true);
        board.ScheduleStatus("正在同步飞书", 1);
        Exit.ToolTip = "收起，同步会继续";
        var messages = new List<string>(); var synced = new HashSet<string>(); int completed = 0, moved = 0;
        try
        {
            Message("正在核对原日程", ""); Heading.Text = "同步日程";
            var todo = past.Where(p => selected.Contains(p.Id) || picks.Any(x => x.Id == p.Id && x.Done)).ToArray();
            int n = 0;
            foreach (var group in todo.GroupBy(t => Day(t.When)))
            {
                var result = await reader.Read(group.Key);
                var cols = result.Cols;
                foreach (var t in group)
                {
                    Progress(++n, todo.Length); board.ScheduleStatus($"正在同步 {n}/{todo.Length}", Math.Min(3, 1 + 3 * (n - 1) / todo.Length)); Detail.Text = t.Event.Title;
                    var original = t.Event;
                    try
                    {
                        if (cols == null || result.Error != null || cols.Any(c => c.Error != null)) throw new ReviewError("飞书读取不完整");
                        var matches = cols.SelectMany(l => l.Events).Where(i => i.Key == original.Key).ToArray();
                        if (matches.Length != 1 || SyncTool.Ref(matches[0]) != t.Id) throw new ReviewError("原日程已变化");
                        bool alreadyDone = Confirmations.Load(Confirmations.Archive, cols).Contains(original.Key);
                        if (!selected.Contains(t.Id))
                        {
                            if (!alreadyDone) Confirmations.Set(Confirmations.Archive, original.Key, true, original.Title, t.Calendar, original.AllDay ? $"{t.When:yyyy-MM-dd} 全天" : $"{t.When:yyyy-MM-dd HH:mm} – {Local(original.End):yyyy-MM-dd HH:mm}", Now);
                            synced.Add(t.Id); if (!Checkpoint(synced)) messages.Add("未能更新本机方案，请在退出前核对。"); completed++; continue;
                        }
                        if (alreadyDone) throw new ReviewError("已在微信标记完成");
                        var plan = plans.Single(p => p.Task.Id == t.Id);
                        var next = original with { Start = Stamp(plan.Start!.Value), End = Stamp(plan.End!.Value) };
                        if (plan.Start <= Now || !plan.Life && plan.Start.Value.DayOfWeek == DayOfWeek.Sunday) throw new ReviewError("建议时段已失效");
                        var changed = await reader.Retime(group.Key, original, next.Start, next.End, false, false, true, plan.Life);
                        bool verified = changed.Verified && changed.Start == next.Start && changed.End == next.End;
                        if (verified) { moved++; synced.Add(t.Id); if (!Checkpoint(synced)) messages.Add("未能更新本机方案，请在退出前核对。"); }
                        if (verified || changed.Error == "uncertain")
                        {
                            string status = verified ? "批量整理，飞书已回读核对" : "批量整理，飞书结果待核对";
                            try { Board.LogChange(Confirmations.Archive, t.Calendar, original, next, status, Now); }
                            catch
                            {
                                try
                                {
                                    var file = Path.Combine(Options.Folder, "待补同步.md"); using (File.Open(file, FileMode.OpenOrCreate, FileAccess.Write)) { }
                                    Board.LogChange(file, t.Calendar, original, next, status, Now);
                                }
                                catch { }
                                throw new ReviewError(verified ? "已改期，档案待补同步" : "飞书和档案待核对");
                            }
                        }
                        if (!verified) throw new ReviewError(changed.Error switch
                        {
                            "guests" => "可能有其他参与者，未改期",
                            "readonly" or "permission" => "没有改期权限",
                            "stale" => "原日程已变化",
                            "uncertain" => "请先在飞书核对结果",
                            "unchecked" => "日历读取不完整",
                            "conflict" => "时段已被占用",
                            "auth" => "请重新授权飞书",
                            _ => "未能确认改期"
                        });
                    }
                    catch (Exception ex) { messages.Add(t.Event.Title + " · " + (ex is ReviewError ? ex.Message : "请核对完成记录")); }
                }
            }
        }
        catch { messages.Add("同步中断，请刷新后核对。"); }
        finally { writing = false; Exit.ToolTip = "关闭"; board.ReviewWrite(false); }
        if (!Checkpoint(synced)) messages.Add("本机方案保存失败，请核对剩余日程。");
        picks.RemoveAll(x => synced.Contains(x.Id));
        try { Persist(); } catch { messages.Add("本地进度未更新，下次将重新核对。"); }
        Heading.Text = "整理结果"; Count.Text = ""; Range.Text = ""; Track.Visibility = Visibility.Collapsed;
        Rows.Children.Clear(); Wait.Visibility = Visibility.Collapsed; ListView.Visibility = Visibility.Visible; ListView.ScrollToTop();
        Rows.Children.Add(Text($"已完成 {completed} 项，已改期 {moved} 项", 20, "Text", true));
        Rows.Children.Add(Text($"待重排 {picks.Count(x => !x.Done)} 项，待核对完成 {picks.Count(x => x.Done)} 项", 14, "Sub"));
        foreach (var m in messages) Rows.Children.Add(Text(m, 14, "Orange"));
        foreach (var p in plans.Where(x => synced.Contains(x.Task.Id))) Rows.Children.Add(Text($"{p.Start:M/d HH:mm}  {p.Task.Event.Title}", 14, "Green"));
        Actions("", null, "返回日程", Close);
        board.ScheduleStatus(messages.Count == 0 ? "同步完成" : "有日程待核对", messages.Count == 0 ? 4 : 0, messages.Count != 0); board.ShowPlan();
    }
    internal void EditExample() => EditTime(plans[0]);
    internal void Example(bool summary)
    {
        var d = Now.Date.AddDays(-((6 + (int)Now.DayOfWeek) % 7) - 7).AddHours(10.5);
        Past Make(string title, string lane, int offset) => new(lane, new Item(title, Stamp(d.AddDays(offset)), Stamp(d.AddDays(offset).AddMinutes(45)), Key: offset.ToString().PadLeft(64, '0')));
        past = [Make("整理访谈笔记", "调研", 0), Make("核对图表与初稿", "论文写作", 1), Make("预约年度体检", "生活", 2), Make("整理项目资料，更新阶段报告", "设计项目", 3), Make("讨论下周计划", "小组例会", 4)];
        history = [new("0", "调研", []), new("1", "设计项目", [])];
        picks = [new(past[0].Id, true, false), new(past[1].Id, false, false), new(past[2].Id, false, true)];
        ShowNext();
        if (summary)
        {
            picks.Add(new(past[3].Id, true, false)); picks.Add(new(past[4].Id, false, false));
            plans = [new(past[1], d.AddDays(18), "上午常做写作，午前有完整空档", false), new(past[2], d.AddDays(20), "周日上午有空，避开工作日", true), new(past[4], null, "例会已过期，需先核对是否还要开会", false)]; Results();
        }
    }
}

using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Text;
using System.Text.RegularExpressions;
using System.IO;
namespace CalSorted;

// The human-readable local history is also the journal, so a failed write cannot
// leave an independent local "done" flag. Never truncate or rewrite older entries.
static class Confirmations
{
    public static string Archive
    {
        get
        {
            var existing = Environment.GetEnvironmentVariable("CALSORTED_HISTORY");
            if (!string.IsNullOrEmpty(existing)) return Path.GetFullPath(existing);
            var file = Path.Combine(Options.Folder, "history.md");
            if (!File.Exists(file))
            {
                Directory.CreateDirectory(Options.Folder);
                try
                {
                    using var output = new FileStream(file, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                    output.Write(Encoding.UTF8.GetBytes("# CalSorted\n"));
                }
                catch (IOException) when (File.Exists(file)) { }
            }
            return file;
        }
    }
    static readonly string MarkerName = Environment.GetEnvironmentVariable("CALSORTED_HISTORY_FORMAT") == "daydeck" ? "Daydeck" : "CalSorted";
    static readonly Regex marker = new(@"<!-- " + MarkerName + @":([a-f0-9]{64}):(done|open) -->\s*$");
    public static HashSet<string> Read(Stream file, HashSet<string>? explicitKeys = null)
    {
        var result = new HashSet<string>();
        using var input = new StreamReader(file, new UTF8Encoding(false, true), true, 4096, true);
        while (input.ReadLine() is { } line)
        {
            var m = marker.Match(line); if (!m.Success) continue;
            var key = m.Groups[1].Value; explicitKeys?.Add(key);
            if (m.Groups[2].Value == "done") result.Add(key); else result.Remove(key);
        }
        return result;
    }
    public static HashSet<string> Load(string path, Lane[] lanes)
    {
        using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete);
        if (file.Length == 0) throw new InvalidDataException();
        var keys = new HashSet<string>(); var result = Read(file, keys);
        try { Ledger.Merge(path, lanes, keys, result); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException or InvalidOperationException or KeyNotFoundException)
        {
            // Explicit per-occurrence feedback remains authoritative even while a ledger is being rebuilt.
        }
        return result;
    }
    static string Plain(string data) => Regex.Replace(data, @"[\p{C}\s]+", " ").Trim().Replace("<", "＜").Replace(">", "＞").Replace("「", "【").Replace("」", "】");
    public static HashSet<string> Set(string path, string key, bool done, string title, string calendar, string slot, DateTime now, bool wechat = false)
    {
        if (!Regex.IsMatch(key, @"\A[a-f0-9]{64}\z")) throw new InvalidDataException();
        using var file = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read);
        var keys = new HashSet<string>(); var state = Read(file, keys);
        if (file.Length > 0 && keys.Contains(key) && state.Contains(key) == done) return state;
        if (file.Length == 0) throw new InvalidDataException();
        string status = done ? "用户确认已完成" : "用户已撤销完成，恢复待确认";
        string line = $"\r\n- {now:yyyy-MM-dd HH:mm:ss} 北京时间 · {(wechat ? "同步工具" : "CalSorted")} · {status}（只针对本次日程）｜{slot}｜日历「{Plain(calendar)}」｜标题「{Plain(title)}」 <!-- {MarkerName}:{key}:{(done ? "done" : "open")} -->\r\n";
        file.Seek(0, SeekOrigin.End); file.Write(Encoding.UTF8.GetBytes(line)); file.Flush(true);
        file.Position = 0; var result = Read(file);
        if (result.Contains(key) != done) throw new IOException();
        return result;
    }
}
public partial class Board
{
    HashSet<string> marks = new();
    bool markError;
    (long, long) markVersion;
    static (long, long) Versions() => (File.GetLastWriteTimeUtc(Confirmations.Archive).Ticks, File.GetLastWriteTimeUtc(Ledger.PathFor(Confirmations.Archive)).Ticks);
    void CheckChanges()
    {
        if (demo || raw.Length == 0) return;
        try
        {
            if (!markError && Versions() == markVersion) return;
            var prior = marks; Render();
            if (!markError && !prior.SetEquals(marks))
            {
                if (Shade.Visibility == Visibility.Visible && SheetTitle.Text.EndsWith(" · 待确认")) ShowPending(this, new());
                ShowNotice("已同步 本地完成状态");
            }
        }
        catch (IOException) { markError = true; }
    }
    void LoadMarks()
    {
        if (demo) return;
        try
        {
            var version = Versions();
            var latest = Confirmations.Load(Confirmations.Archive, raw);
            marks = latest; markVersion = version; markError = false;
        }
        catch { markError = true; }
    }
    bool Done(Item i) => marks.Contains(i.Key);
    bool Pending(Item i) => !Done(i) && i.End <= Stamp(Now);
    string MarkLabel(Item i) => Done(i) ? "撤销完成" : "标记完成";
    bool Identified(Item i) => i.Key.Length == 64 && raw.Sum(c => c.Events.Count(e => e.Key == i.Key)) == 1;
    void ChangeMark(Item i, Lane lane, bool value)
    {
        if (!Identified(i)) { ShowSheet("未能确认日程"); Line("日程已变化或缺少唯一标识。请刷新后重试。"); return; }
        var source = raw.Single(c => c.Events.Any(x => x.Key == i.Key));
        var current = source.Events.Single(x => x.Key == i.Key);
        if (current.Start != i.Start || current.End != i.End || current.Title != i.Title) { ShowSheet("日程已经更新"); Line("请重新查看最新卡片再确认。"); return; }
        try
        {
            var slot = i.AllDay ? Local(i.Start).ToString("yyyy-MM-dd") + " 全天" : $"{Local(i.Start):yyyy-MM-dd HH:mm} – {Local(i.End):yyyy-MM-dd HH:mm}";
            if (demo) { if (value) marks.Add(i.Key); else marks.Remove(i.Key); }
            else marks = Confirmations.Set(Confirmations.Archive, i.Key, value, i.Title, source.Name, slot, Now);
            markError = false;
        }
        catch
        {
            ShowSheet("日程档案写入未确认"); Line("请检查 本地日程档案是否可用，刷新后核对状态再重试。"); return;
        }
        HideSheet(); Render();
        if (showcase) { ShowNotice("演示模式 · 仅本次有效"); return; }
        ShowNotice(value ? "已完成 · 已保存到本机" : "已撤销 · 已保存到本机");
    }
    readonly System.Windows.Threading.DispatcherTimer noticeTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    void ShowNotice(string message)
    {
        Notice.Text = message; NoticeBox.Visibility = Visibility.Visible;
        noticeTimer.Stop(); noticeTimer.Tick -= ClearNotice; noticeTimer.Tick += ClearNotice; noticeTimer.Start();
    }
    void ClearNotice(object? sender, EventArgs e) { noticeTimer.Stop(); NoticeBox.Visibility = Visibility.Collapsed; }
    void ShowPending(object sender, RoutedEventArgs e)
    {
        ShowSheet(date.ToString("M月d日") + " · 待确认");
        var pending = lanes.SelectMany(l => l.Events.Where(Pending).Select(i => (i, l))).OrderBy(v => v.i.Start);
        foreach (var (i, lane) in pending)
        {
            var row = new DockPanel { Margin = new(0, 4, 0, 4) };
            var button = new Button { Content = "标记完成", Background = Soft, Margin = new(6, 0, 0, 0) };
            button.Click += (_, _) => ChangeMark(i, lane, true);
            DockPanel.SetDock(button, Dock.Right); row.Children.Add(button);
            var detail = new StackPanel { Cursor = System.Windows.Input.Cursors.Hand };
            var name = T(i.Title, 14, ink, true); name.TextWrapping = TextWrapping.Wrap;
            detail.Children.Add(name); detail.Children.Add(T(Time(i) + "  " + lane.Name, 12, muted));
            detail.MouseLeftButtonUp += (_, _) => Details(i, lane, ink); RightClick(detail, i, lane);
            row.Children.Add(detail); Sheet.Children.Add(row);
        }
    }
    void FinishButton(Item i, Lane lane)
    {
        bool value = !Done(i);
        var button = new Button { Content = MarkLabel(i), Background = Soft, Foreground = B(ink), Margin = new(0, 6, 0, 6) };
        button.Click += (_, _) => ChangeMark(i, lane, value); Sheet.Children.Add(button);
        Line("完成状态只记在本机，不会更改飞书日程。", muted, 12);
    }
    void RightClick(FrameworkElement element, Item i, Lane lane)
    {
        var menu = new ContextMenu { Background = (Brush)Resources["Paper"], Foreground = B(ink), BorderBrush = (Brush)Resources["Edge"], Padding = new(4) };
        void AddAction(string title, Action click)
        {
            var act = new MenuItem { Header = title, Foreground = B(ink), Background = Soft, Padding = new(10, 6, 10, 6), FontSize = 14 };
            var template = new ControlTemplate(typeof(MenuItem));
            var surface = new FrameworkElementFactory(typeof(Border)); surface.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            surface.SetValue(Border.PaddingProperty, new Thickness(16, 7, 16, 7)); surface.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            var text = new FrameworkElementFactory(typeof(TextBlock)); text.SetValue(TextBlock.TextProperty, title); text.SetValue(TextBlock.ForegroundProperty, B(ink));
            surface.Name = "row"; surface.AppendChild(text); template.VisualTree = surface;
            var hover = new Trigger { Property = MenuItem.IsHighlightedProperty, Value = true };
            hover.Setters.Add(new Setter(Border.BackgroundProperty, Soft, "row")); template.Triggers.Add(hover); act.Template = template;
            act.Click += (_, _) => click();
            menu.Items.Add(act);
        }
        var value = !Done(i);
        AddAction(MarkLabel(i), () => ChangeMark(i, lane, value));
        if (Locked(i) == null)
        {
            AddAction(date == Now.Date ? "移到明天" : "移到后一天", () => MoveSheet(i, lane, Local(i.Start).Date.AddDays(1)));
            AddAction("选择日期…", () => MoveSheet(i, lane, date));
        }
        element.ContextMenu = menu;
    }
}

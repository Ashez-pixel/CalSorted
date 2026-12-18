using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
namespace CalSorted;

public partial class Board
{
    enum Part { Move, Start, End }
    sealed class Gesture(Border box, Item item, Lane lane, Part part, Point origin, string ink, string tint, string dot)
    {
        public readonly Border Box = box;
        public readonly Item Item = item;
        public readonly Lane Lane = lane;
        public readonly Part Edge = part;
        public readonly Point Origin = origin;
        public readonly string Ink = ink, Tint = tint, Dot = dot;
        public Item Next = item;
        public bool Moving;
        public int DayOffset;
    }
    Gesture? gesture;
    bool saving;
    readonly DispatcherTimer pan = new() { Interval = TimeSpan.FromMilliseconds(32) };
    static Part Hit(double y, double height)
    {
        var grip = Math.Min(7, height * .24);
        return y < grip ? Part.Start : y > height - grip ? Part.End : Part.Move;
    }
    static Item Adjust(Item old, Part edge, double seconds, long midnight, int step)
    {
        long endOfDay = midnight + 86400;
        long Snap(long original) => (long)Math.Round((original - midnight + seconds) / step, MidpointRounding.AwayFromZero) * step + midnight;
        if (Math.Abs(seconds) < 1) return old;
        long min = Math.Min(60, old.End - old.Start);
        if (edge == Part.Start) return old with { Start = Math.Clamp(Snap(old.Start), midnight, old.End - min) };
        if (edge == Part.End) return old with { End = Math.Clamp(Snap(old.End), old.Start + min, endOfDay) };
        long length = old.End - old.Start;
        long start = Math.Clamp(Snap(old.Start), midnight, endOfDay - length);
        return old with { Start = start, End = start + length };
    }
    string? Locked(Item i)
    {
        if (i.AllDay) return "全天日程请在飞书中调整";
        if (i.Repeat) return "重复日程请在飞书中指定要改的场次";
        if (i.ReadOnly) return "这个日历没有编辑权限";
        if (i.Start < Stamp(date) || i.End > Stamp(date) + 86400 || i.End <= i.Start) return "跨天日程请在飞书中 调整";
        if (!Identified(i) || failure != null || raw.Any(l => l.Error != null && l.Events.Contains(i))) return "请先刷新日历，再调整时间";
        return null;
    }
    void BindDrag(Border box, Item i, Lane lane, (string dot, string tint, string ink) pal)
    {
        box.MouseMove += (_, e) =>
        {
            var g = gesture;
            if (g == null)
            {
                var part = Hit(e.GetPosition(box).Y, box.ActualHeight);
                box.Cursor = part == Part.Move || Locked(i) != null ? Cursors.Hand : Cursors.SizeNS;
                return;
            }
            if (g.Box != box) return;
            if (e.LeftButton != MouseButtonState.Pressed) { CancelDrag(); return; }
            if (!g.Moving)
            {
                var delta = e.GetPosition(Plot) - g.Origin;
                if (Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance && (g.Edge != Part.Move || Math.Abs(delta.X) < 12)) return;
                if (Locked(i) is string warning) { CancelDrag(); ShowNotice(warning); return; }
                g.Moving = true; follow = false; FollowLabel(); ToolTipService.SetIsEnabled(box, false);
                if (box.ToolTip is ToolTip tip) tip.IsOpen = false;
                box.Opacity = .26; box.Cursor = g.Edge == Part.Move ? Cursors.SizeAll : Cursors.SizeNS;
                pan.Tick -= Pan; pan.Tick += Pan; pan.Start();
            }
            PreviewDrag(g, e.GetPosition(Plot).Y, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)); e.Handled = true;
        };
        box.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            if (saving || gesture != null || !box.CaptureMouse()) return;
            gesture = new(box, i, lane, Hit(e.GetPosition(box).Y, box.ActualHeight), e.GetPosition(Plot), pal.ink, pal.tint, pal.dot);
        };
        box.MouseLeftButtonUp += (_, e) =>
        {
            e.Handled = true;
            if (gesture is not { } g || g.Box != box) return;
            if (g.Moving) PreviewDrag(g, e.GetPosition(Plot).Y, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            CancelDrag();
            if (!g.Moving) { Details(i, lane, pal.ink); return; }
            if (g.DayOffset != 0) { MoveSheet(i, lane, date.AddDays(g.DayOffset)); return; }
            if (g.Next.Start == i.Start && g.Next.End == i.End) { Render(); return; }
            FinishDrag(g);
        };
        box.LostMouseCapture += (_, _) => { if (gesture?.Box == box) CancelDrag(); };
        box.PreviewMouseRightButtonDown += (_, e) => { if (gesture != null) { CancelDrag(); e.Handled = true; } };
    }
    void CancelDrag()
    {
        var g = gesture; if (g == null) return;
        gesture = null; pan.Stop(); DragLayer.Children.Clear();
        if (g.Box.IsMouseCaptured) g.Box.ReleaseMouseCapture();
        g.Box.Opacity = 1; g.Box.Cursor = Cursors.Hand; ToolTipService.SetIsEnabled(g.Box, true);
    }
    void Pan(object? s, EventArgs e)
    {
        if (gesture is not { Moving: true } g) return;
        if (Mouse.LeftButton != MouseButtonState.Pressed) { CancelDrag(); return; }
        double y = Mouse.GetPosition(HScroll).Y;
        if (g.DayOffset == 0 && (y < 16 || y > HScroll.ViewportHeight - 16))
        {
            HScroll.ScrollToVerticalOffset(HScroll.VerticalOffset + (y < 16 ? -6 : 6));
            PreviewDrag(g, Mouse.GetPosition(Plot).Y, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
        }
    }
    void PreviewDrag(Gesture g, double y, bool fine)
    {
        var dx = Mouse.GetPosition(Plot).X - g.Origin.X;
        g.DayOffset = g.Edge == Part.Move ? DayIntent(dx, y - g.Origin.Y) : 0;
        if (g.DayOffset != 0)
        {
            DragLayer.Children.Clear();
            var dest = date.AddDays(g.DayOffset);
            var label = T((dx > 0 ? "后一天 →  " : "← 前一天  ") + dest.ToString("M月d日") + "   " + Time(g.Item) + "  ·  松开确认", 13, "#FFFFFF", true);
            var hint = new Border { Background = B("#087AFE"), CornerRadius = new(10), Padding = new(12, 8, 12, 8), Child = label };
            hint.Measure(new Size(double.PositiveInfinity, 60));
            Put(DragLayer, hint, Math.Max(5, (DragLayer.ActualWidth - hint.DesiredSize.Width) / 2), Math.Clamp(Mouse.GetPosition(DragLayer).Y - 56, 8, Math.Max(8, DragLayer.ActualHeight - 48)));
            return;
        }
        var item = Adjust(g.Item, g.Edge, (y - g.Origin.Y) * 3600 / Hour, Stamp(date), fine ? 60 : 300);
        g.Next = item; DragLayer.Children.Clear();
        Point a = Plot.TranslatePoint(new Point(Canvas.GetLeft(g.Box), Y(item.Start)), DragLayer);
        Point origin = HScroll.TranslatePoint(new Point(0, 0), DragLayer);
        double top = origin.Y, bottom = top + HScroll.ViewportHeight;
        double end = a.Y + Y(item.End) - Y(item.Start);
        double lo = Math.Max(top, a.Y), hi = Math.Min(bottom, end);
        if (hi > lo)
        {
            var ghost = new Border { Background = B(g.Tint), Opacity = .97, CornerRadius = new(7), Width = g.Box.ActualWidth, Height = hi - lo, BorderThickness = new(1.6), BorderBrush = B(g.Dot), ClipToBounds = true };
            if (ghost.Width > 68 && hi - lo > 21) { var title = T(item.Title, 13, g.Ink, true); title.Margin = new(6, 3, 5, 1); title.VerticalAlignment = VerticalAlignment.Top; ghost.Child = title; }
            Put(DragLayer, ghost, a.X, lo);
        }
        foreach (double line in new[] { a.Y, end })
        {
            if (line < top || line > bottom) continue;
            Put(DragLayer, new Border { Background = B(g.Dot), Height = 1, Width = HScroll.ViewportWidth, Opacity = .84 }, origin.X, line);
        }
        double at = g.Edge == Part.End ? end : a.Y;
        var text = T(Time(item) + "   ·   " + Duration(item), 13, opt.Dark ? "#17171B" : "#FFFFFF", true);
        var tag = new Border { Background = B(ink), CornerRadius = new(9), Padding = new(10, 6, 10, 6), Child = text };
        tag.Measure(new Size(double.PositiveInfinity, 60));
        var x = a.X + g.Box.ActualWidth + 7;
        if (x + tag.DesiredSize.Width > DragLayer.ActualWidth - 10) x = a.X - tag.DesiredSize.Width - 7;
        Put(DragLayer, tag, Math.Clamp(x, 8, Math.Max(8, DragLayer.ActualWidth - tag.DesiredSize.Width - 8)), Math.Clamp(at - 15, top, Math.Max(top, bottom - 32)));
    }
    internal static long Overlap(Item a, Item b) => Math.Max(0, Math.Min(a.End, b.End) - Math.Max(a.Start, b.Start));
    sealed record Edit(Item Item, Item Next, Lane Lane, bool AcceptedConflict = false);
    static int DayIntent(double dx, double dy) => Math.Abs(dx) >= 52 && Math.Abs(dx) > Math.Abs(dy) * 1.6 ? Math.Sign(dx) : 0;
    static Item OnDate(Item i, DateTime day)
    {
        var delta = Stamp(day.Date) - Stamp(Local(i.Start).Date);
        return i with { Start = i.Start + delta, End = i.End + delta };
    }
    string Slot(Item i) => Local(i.Start).ToString("M月d日 HH:mm") + " – " + (Local(i.End).TimeOfDay == TimeSpan.Zero ? "24:00" : Local(i.End).ToString("HH:mm"));
    void MoveSheet(Item i, Lane lane, DateTime? proposed = null)
    {
        if (Locked(i) is string why) { ShowNotice(why); return; }
        var original = Local(i.Start).Date;
        var dest = proposed ?? original.AddDays(1);
        if (dest.Year < 1971 || dest.Year > 2099) { ShowNotice("超出可选日期范围"); return; }
        ShowSheet("移动到其他日期");
        Line(i.Title, ink, 16); Line("原时间   " + Slot(i));
        Line("保留原日历、开始时刻和时长。" + (demo ? "演示数据仅本次有效。" : "确认后会修改飞书原日程。"));
        var picker = new DatePicker { SelectedDate = dest, DisplayDate = dest, DisplayDateStart = new DateTime(1971, 1, 1), DisplayDateEnd = new DateTime(2099, 12, 31), FontSize = 15, Margin = new(0, 6, 0, 8), Language = System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN") };
        picker.Resources[typeof(Button)] = new Style(typeof(Button));
        picker.Resources[typeof(TextBox)] = new Style(typeof(TextBox));
        var ok = new Button { Background = B("#087AFE"), Foreground = Brushes.White, Margin = new(0, 6, 0, 0) };
        void Update()
        {
            ok.IsEnabled = picker.SelectedDate is DateTime end && end != original;
            ok.Content = ok.IsEnabled ? "移到 " + picker.SelectedDate!.Value.ToString("yyyy年M月d日 ddd") + "   " + Time(i) : "请选择其他日期";
        }
        picker.SelectedDateChanged += (_, _) => Update();
        picker.DateValidationError += (_, _) => { picker.SelectedDate = null; Update(); };
        ok.Click += (_, _) =>
        {
            if (picker.SelectedDate is not DateTime target || target == original || saving) return;
            HideSheet(); SaveDrag(new(i, OnDate(i, target), lane), false);
        };
        Update(); Sheet.Children.Add(picker); Sheet.Children.Add(ok);
    }
    void FinishDrag(Gesture gesture)
    {
        var g = new Edit(gesture.Item, gesture.Next, gesture.Lane);
        var conflict = raw.SelectMany(l => l.Events).FirstOrDefault(x => !x.AllDay && x.Key != g.Item.Key && !Done(x) && Overlap(x, g.Next) > Overlap(x, g.Item));
        if (conflict != null) ConfirmDrag(g, "和「" + conflict.Title + "」" + Time(conflict) + " 时间重叠。", false);
        else SaveDrag(g, false);
    }
    void ConfirmDrag(Edit g, string note, bool guests)
    {
        ShowSheet("确认调整时间"); Line(g.Item.Title, ink, 16); Line(Slot(g.Item) + "   →   " + Slot(g.Next), ink); Line(note);
        var button = new Button { Content = "仍然调整", Foreground = Brushes.White, Background = B("#087AFE"), Margin = new(0, 8, 0, 0) };
        button.Click += (_, _) => { HideSheet(); SaveDrag(g, guests); }; Sheet.Children.Add(button);
    }
    internal static void LogChange(string archive, string lane, Item old, Item next, string result, DateTime now)
    {
        string Clean(string data) => Regex.Replace(data, @"[\p{C}\s<>]+", " ").Trim();
        string Span(Item i) => $"{Local(i.Start):yyyy-MM-dd HH:mm} – {Local(i.End):yyyy-MM-dd HH:mm}";
        var entry = $"\r\n- {now:yyyy-MM-dd HH:mm:ss} 北京时间 · CalSorted · 本人改期 · {result}｜日历「{Clean(lane)}」｜标题「{Clean(old.Title)}」｜原 {Span(old)} → 目标 {Span(next)} <!-- CalSortedTime:{old.Key} -->\r\n";
        using var f = new FileStream(archive, FileMode.Open, FileAccess.Write, FileShare.Read); f.Seek(0, SeekOrigin.End);
        f.Write(Encoding.UTF8.GetBytes(entry)); f.Flush(true);
    }
    async void SaveDrag(Edit g, bool guests)
    {
        var old = g.Item; var next = g.Next;
        bool moved = Local(old.Start).Date != Local(next.Start).Date;
        var source = raw.FirstOrDefault(l => l.Events.Any(x => x.Key == old.Key && x.Start == old.Start && x.End == old.End && x.Title == old.Title));
        if (showcase)
        {
            if (source == null || saving || Locked(old) != null) { ShowNotice("日程已变化"); return; }
            raw = raw.Select(l => l with { Events = Options.Sorted(l.Events.Where(x => !moved || x.Key != old.Key).Select(x => x.Key == old.Key ? next : x)) }).ToArray();
            if (moved)
            {
                var target = Local(next.Start).Date;
                var dest = DemoDay(target);
                demoDays[target] = dest.Select(l => l.Key != source.Key ? l : l with { Events = Options.Sorted(l.Events.Append(next)) }).ToArray();
                SelectDate(target);
            }
            Render(); ShowNotice("演示模式 · 不会写入飞书"); return;
        }
        if (saving || demo || source == null || Locked(old) != null || date != Local(old.Start).Date) { ShowNotice("日程已变化，请刷新后重试"); return; }
        saving = true; MainPane.IsEnabled = false;
        Status.Text = "飞书保存中…"; Notice.Text = Slot(next) + "  ·  保存中"; noticeTimer.Stop(); NoticeBox.Visibility = Visibility.Visible;
        var result = await reader.Retime(date.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture), old, next.Start, next.End, guests, g.AcceptedConflict);
        saving = false; MainPane.IsEnabled = true; NoticeBox.Visibility = Visibility.Collapsed;
        if (result.Error is "conflict" or "unchecked")
        {
            UpdateStatus(); ConfirmDrag(g with { AcceptedConflict = true }, result.Error == "conflict" ? "目标日期有其他日程与这个时段重叠。" : "目标日期的部分日历读取失败，无法排除时间冲突。", false); return;
        }
        if (result.Error == "guests") { UpdateStatus(); ConfirmDrag(g, "这场日程可能有其他参与者，改期会影响对方的日历。", true); return; }
        bool ok = result.Verified && result.Start == next.Start && result.End == next.End;
        if (ok && !moved) raw = raw.Select(l => l with { Events = Options.Sorted(l.Events.Select(x => x.Key == old.Key ? next : x)) }).ToArray();
        string message = ok ? "已同步飞书  ·  " + Slot(next) : result.Error switch
        {
            "stale" => "飞书日程已有变化，未覆盖原日程",
            "readonly" or "permission" => "没有修改这条日程的权限",
            "repeat" => "请在飞书中 调整重复日程",
            "auth" => "请在设置中重新连接飞书",
            "uncertain" => "未能核实改期，正在重新读取飞书",
            _ => "调整未成功，正在刷新日历"
        };
        if (ok || result.Error == "uncertain")
        {
            var status = ok ? "飞书已回读核对" : "待核对，尚未确认成功";
            try { LogChange(Confirmations.Archive, source.Name, old, next, status, Now); }
            catch
            {
                try { LogChangeFallback(source.Name, old, next, status); } catch { }
                message = ok ? "飞书已更新，本地档案待补同步" : "飞书和档案状态待核对";
            }
        }
        if (ok && moved) SelectDate(Local(next.Start).Date); else { Render(); Request(); }
        ShowNotice(message);
    }
    void LogChangeFallback(string lane, Item old, Item next, string status)
    {
        Directory.CreateDirectory(Options.Folder);
        var path = Path.Combine(Options.Folder, "待补同步.md");
        using (File.Open(path, FileMode.OpenOrCreate, FileAccess.Write)) { }
        LogChange(path, lane, old, next, status, Now);
    }
}

using System.Windows;
using System.Windows.Controls;
using System.IO;
namespace CalSorted;
public partial class Board
{
    void Check()
    {
        ReviewChecks();
        int count = 0; void Assert(bool v, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0) { if (!v) throw new Exception($"Check failed at {line}"); count++; }
        var restored = Restored(new Rect(4, 4, 994, 600), new Point(810, 65), .75, 20, new Size(1536, 816));
        Assert(restored.Width == 994 && restored.Height == 600 && restored.Left == 64.5 && restored.Top == 45);
        var fallback = Restored(Rect.Empty, new Point(-400, 25), .5, 10, new Size(1280, 720));
        Assert(fallback.Width < 1280 && fallback.Height < 720 && fallback.Left < 0);
        Sample();
        Assert(Topmost && date == Now.Date && Columns.Children.Count == 6);
        TogglePin(this, new RoutedEventArgs()); Assert(!Topmost); TogglePin(this, new RoutedEventArgs());
        Assert(Next.Text.Contains("数据分析"));
        var a = raw[0].Events[1]; var b = raw[3].Events[0]; var c = raw[1].Events[1];
        Assert(DayIntent(53, 5) == 1 && DayIntent(-60, 10) == -1 && DayIntent(30, 1) == 0 && DayIntent(60, 50) == 0);
        var tomorrow = OnDate(a, date.AddDays(1));
        Assert(tomorrow.Start - a.Start == 86400 && tomorrow.End - a.End == 86400 && tomorrow.Key == a.Key && OnDate(tomorrow, date) == a);
        Assert(Locked(a with { AllDay = true }) != null);
        MoveSheet(a, raw[0]); Assert(Sheet.Children.OfType<DatePicker>().Single().SelectedDate == date.AddDays(1)); HideSheet();
        var zero = Stamp(date);
        var shifted = Adjust(a, Part.Move, 21 * 60, zero, 300);
        Assert(shifted.Start == a.Start + 1200 && shifted.End == a.End + 1200);
        Assert(Adjust(a, Part.Move, 21 * 60, zero, 60).Start == a.Start + 1260);
        Assert(Adjust(a, Part.Move, -90000, zero, 60).Start == zero);
        Assert(Adjust(a, Part.Move, 90000, zero, 60).End == zero + 86400);
        Assert(Adjust(a, Part.Start, -610, zero, 300) == (a with { Start = a.Start - 600 }));
        Assert(Adjust(a, Part.End, 610, zero, 300) == (a with { End = a.End + 600 }));
        Assert(Adjust(a, Part.End, -7200, zero, 60).End == a.Start + 60);
        Assert(Adjust(a, Part.Start, 7200, zero, 60).Start == a.End - 60);
        Assert(Adjust(a, Part.Start, 0, zero, 300) == a);
        Assert(Hit(1, 23) == Part.Start && Hit(12, 23) == Part.Move && Hit(22, 23) == Part.End);
        Assert(Overlap(a, c) == 1800 && Overlap(a, c with { Start = a.End }) == 0);
        Assert(Locked(a) == null && Locked(a with { Repeat = true }) != null && Locked(a with { ReadOnly = true }) != null);
        Assert(Widths(600, [true, false, true, false]).SequenceEqual(new double[] { 34, 266, 34, 266 }));
        Assert(Widths(600, [true, true]).All(w => w == 34));
        Assert(ShortName("美术设计") == "美术" && ShortName("生活") == "生活");
        Assert(ShortName(" A 项目") == "A项" && ShortName("研") == "研");
        Assert(ShortName("🧑‍🔬实验") == "🧑‍🔬实");
        ToggleLane("1"); Assert(opt.Folded.Contains("1") && Columns.Children.Count == 6);
        var folded = Plot.Children.OfType<Border>().Single(v => ReferenceEquals(v.Tag, a));
        Assert(folded.ToolTip is ToolTip && folded.ContextMenu != null && Canvas.GetTop(folded) == Y(a.Start));
        marks.Add(a.Key); Render(); folded = Plot.Children.OfType<Border>().Single(v => ReferenceEquals(v.Tag, a));
        Assert(((Grid)folded.Child).Children.OfType<TextBlock>().Any(t => t.Text == "✓"));
        marks.Clear(); ToggleLane("1"); Assert(!opt.Folded.Contains("1"));
        Assert(LaneCounts(raw[0]) == (0, 3) && LaneCounts(raw[5]) == (0, 0));
        var single = raw[0] with { Events = [a] };
        marks.Add(a.Key); Assert(LaneCounts(single) == (1, 0) && LaneCounts(raw[0]) == (1, 2));
        foreach (var compact in new[] { true, false })
        {
            var summary = LaneHeader(single, colors[0], compact);
            Assert(summary.ToolTip.ToString()!.Contains("已完成 1 项  ·  待办 0 项"));
            var green = (StackPanel)((Viewbox)CountBadge(1, 0, compact, false)).Child;
            Assert(green.Children.Count == 2 && ((TextBlock)green.Children[0]).Text == "✓");
            var mixed = (StackPanel)((Viewbox)CountBadge(1, 2, compact, false)).Child;
            Assert(mixed.Children.Count == 5 && mixed.Children[3] is Border);
            Assert(((TextBlock)mixed.Children[1]).Foreground.ToString() != ((TextBlock)mixed.Children[4]).Foreground.ToString());
        }
        marks.Clear(); Assert(LaneCounts(single) == (0, 1));
        var initial = VisibleKeys();
        Assert(Slot([0d, 180, 214, 400], 190) == 1 && Slot([0d, 180, 214, 400], 210) == 2);
        PlaceLane("5", 0); Assert(VisibleKeys().First() == "5");
        ToggleLane("5"); PlaceLane("5", 6); Assert(VisibleKeys().Last() == "5" && opt.Folded.Contains("5"));
        opt.X = Left; opt.Y = Top;
        var recorded = System.Text.Json.JsonSerializer.Deserialize<Options>(System.Text.Json.JsonSerializer.Serialize(opt))!;
        Assert(recorded.LaneOrder.SequenceEqual(VisibleKeys()) && recorded.Folded.Contains("5"));
        ToggleLane("5");
        var added = new[] { "5", "new", "1", "4", "2", "6", "3" }.OrderBy(k => SortIndex(opt.LaneOrder, k)).ToArray();
        Assert(added[^1] == "new" && added[^2] == "5");
        Assert(Reorder(["a", "b", "c", "d"], ["a", "b", "c", "d"], ["a", "c", "d"], "d", 0).SequenceEqual(new[] { "d", "a", "b", "c" }));
        opt.LaneOrder.Clear(); Render(); Assert(VisibleKeys().SequenceEqual(initial));
        foreach (var z in Levels)
        {
            ChangeZoom(z); Assert(Math.Abs(GridMinutes(Hour) * Hour / 60 - 108) < .01);
            Assert(Math.Abs(Y(a.Start + 1800) - Y(a.Start) - Hour / 2) < .01);
            Assert(Plot.Children.OfType<Border>().Single(v => ReferenceEquals(v.Tag, a)).Height == Math.Max(23, Hour - 3));
            Assert(VisibleKeys().SequenceEqual(initial));
        }
        ChangeZoom(54); Assert(Ruler.Children.OfType<TextBlock>().Any(t => t.Text == "02:00") && !Ruler.Children.OfType<TextBlock>().Any(t => t.Text == "01:00"));
        Assert(NextZoom(Hour, 1) == 108 && NextZoom(Hour, -1) == 36);
        ChooseZoom(this, new()); Assert(Sheet.Children.Count == 6); HideSheet();
        ChangeZoom(108);
        var arranged = Plot.Children.OfType<Border>().Where(v => v.Tag is Item).ToDictionary(v => ((Item)v.Tag).Key);
        Assert(Canvas.GetTop(arranged[a.Key]) == Canvas.GetTop(arranged[b.Key]));
        Assert(Canvas.GetTop(arranged[c.Key]) - Canvas.GetTop(arranged[b.Key]) == Hour / 2);
        Assert(Y(a.Start + 60) - Y(a.Start) > 1.79 && Y(a.Start + 60) - Y(a.Start) < 1.81);
        var pack = Pack([a, c, b with { Start = a.Start + 3600, End = a.End + 7200 }]);
        Assert(pack.Count == 3 && pack[0].Column != pack[1].Column && pack[0].Column == pack[2].Column);
        Assert(Pack([a with { Start = a.Start - 1, End = a.Start + 60 }, a])[0].Count == 2);
        Assert(Pack([a with { AllDay = true }]).Count == 0);
        Assert(Y(Stamp(date) - 60) == Pad && Y(Stamp(date) + 90000) == Pad + Hour * 24);
        var past = raw[1].Events[0]; Assert(Pending(past) && !Done(past));
        var other = past with { Key = new string('0', 64) };
        var firstCard = arranged[past.Key];
        var action = (MenuItem)firstCard.ContextMenu.Items[0];
        Assert(action.Header.ToString() == "标记完成"); action.ApplyTemplate();
        action.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Assert(Done(past) && !Done(other) && !Pending(past));
        var undo = (MenuItem)Plot.Children.OfType<Border>().Single(v => ReferenceEquals(v.Tag, past)).ContextMenu.Items[0];
        Assert(undo.Header.ToString() == "撤销完成"); undo.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent)); Assert(Pending(past) && !Done(past));
        var folder = Directory.CreateTempSubdirectory("CalSortedTest"); var path = Path.Combine(folder.FullName, "test.md");
        try
        {
            File.WriteAllText(path, "# 原有测试记录");
            HashSet<string> Set(bool value) => Confirmations.Set(path, past.Key, value, "测试\n<!-- CalSorted:" + other.Key + ":done -->", "测试列", "09:00", Now);
            Assert(Set(true).SetEquals([past.Key]));
            var bytes = new FileInfo(path).Length; Set(true); Assert(new FileInfo(path).Length == bytes);
            using (var input = File.OpenRead(path)) Assert(Confirmations.Read(input).SetEquals([past.Key]));
            Assert(Set(false).Count == 0);
            LogChange(path, "测试", a, shifted, "模拟回读", Now);
            Assert(File.ReadAllText(path).Contains("10:20") && Confirmations.Load(path, raw).Count == 0);
            var content = File.ReadAllText(path); Assert(content.StartsWith("# 原有测试记录") && content.Contains("确认已完成") && content.Contains("撤销完成"));
            using (var locked = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                bool failed = false; try { Set(true); } catch (IOException) { failed = true; }
                Assert(failed);
            }
            var ref1 = SyncTool.Ref(past); var ref2 = SyncTool.Ref(other);
            var rows = new Lane[] { new("cal", "列", [past, other]) }; var day = new Response("2026-05-20", rows);
            string Call(string op, string? id = null, Response? sample = null) => SyncTool.Execute(sample ?? day, op, id, path);
            bool Ok(string output) { using var doc = System.Text.Json.JsonDocument.Parse(output); return doc.RootElement.GetProperty("ok").GetBoolean(); }
            Assert(ref1 != ref2 && ref1.Length == 20);
            Assert(Ok(Call("done", ref1))); Assert(Confirmations.Load(path, rows).SetEquals([past.Key]));
            var before = new FileInfo(path).Length; Assert(Ok(Call("done", ref1)) && new FileInfo(path).Length == before);
            Assert(Ok(Call("open", ref1)) && Confirmations.Load(path, rows).Count == 0);
            Set(true);
            using (var json = System.Text.Json.JsonDocument.Parse(Call("list")))
            {
                var output = json.RootElement.GetProperty("items"); Assert(output[0].GetProperty("done").GetBoolean() && !output[1].GetProperty("done").GetBoolean());
            }
            Assert(Ok(Call("open", ref1)) && !Confirmations.Load(path, rows).Contains(past.Key));
            Assert(!Ok(Call("done", ref1, day with { Cols = [rows[0] with { Error = "network" }] })));
            Assert(!Ok(Call("done", ref1, day with { Cols = [rows[0] with { Events = [past, past] }] })));
            Assert(!Ok(Call("done", ref1, day with { Cols = [rows[0] with { Events = [past with { Start = past.Start + 60 }] }] })));
            Assert(!Ok(Call("done", "wrong")) && !Ok(Call("done", null)));
            var ledger = Ledger.PathFor(path);
            Directory.CreateDirectory(Path.GetDirectoryName(ledger)!);
            try
            {
                var match = other with { Link = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData("evt"u8)) };
                var task = new { title = match.Title, event_ids = new[] { "evt" }, status = "已完成", confirmed_completion_date = "2026-05-20" };
                File.WriteAllText(ledger, System.Text.Json.JsonSerializer.Serialize(new { items = new[] { task, task } }));
                HashSet<string> Get(Item i) => Confirmations.Load(path, [rows[0] with { Events = [i] }]);
                Assert(Get(match).Count == 0);
                File.WriteAllText(ledger, System.Text.Json.JsonSerializer.Serialize(new { items = new[] { task } }));
                Assert(Get(match).Contains(match.Key)); Assert(!Get(match with { Repeat = true }).Contains(match.Key));
                Assert(!Get(match with { Title = "别的日程" }).Contains(match.Key));
                Assert(Ok(Call("open", ref2, day with { Cols = [rows[0] with { Events = [match] }] })) && Get(match).Count == 0);
            }
            finally { File.Delete(ledger); Directory.Delete(Path.GetDirectoryName(ledger)!); }
        }
        finally { File.Delete(path); folder.Delete(); }
        ToggleTheme(this, new()); Assert(opt.Dark && ink == "#F3F3F7"); Month(date); Assert(Sheet.Children.Count == 2); HideSheet();
        ToggleTheme(this, new()); Assert(!opt.Dark);
        opt.Rules = [new("项目", "数据,核对"), new("备用", "数据")]; Render();
        Assert(lanes[0].Events.Length == 2 && lanes[1].Events.Length == 0 && lanes.Sum(l => l.Events.Length) == 13);
        Assert(lanes.All(l => l.Events.SequenceEqual(l.Events.OrderBy(i => i.Start))));
        opt.HideEmpty = true; Render(); Assert(Columns.Children.Count == 6);
        Details(raw[0].Events[0], lanes[2], "#222222"); Assert(Shade.Visibility == Visibility.Visible);
        HideSheet(); Settings(this, new RoutedEventArgs()); Assert(!MainPane.IsEnabled);
        HideSheet(); Assert(MainPane.IsEnabled);
        Following(this, new RoutedEventArgs()); Assert(date == Now.Date.AddDays(1) && raw.Length == 0);
        Today(this, new RoutedEventArgs()); Assert(date == Now.Date);
        Previous(this, new RoutedEventArgs()); Assert(date == Now.Date.AddDays(-1));
        follow = false; BackToNow(this, new()); Assert(date == Now.Date && follow);
        ConnectionSheet(); Assert(Sheet.Children.OfType<PasswordBox>().Count() == 1); HideSheet();
        Showcase(); var example = raw[0].Events[2]; var dest = date.AddDays(1);
        SaveDrag(new(example, OnDate(example, dest), raw[0]), false);
        Assert(date == dest && raw[0].Events.Single().Key == example.Key);
        SelectDate(Now.Date); Assert(!raw[0].Events.Any(x => x.Key == example.Key));
        SelectDate(dest); Assert(raw[0].Events.Single().Start == example.Start + 86400);
        Console.WriteLine($"{count} board checks passed");
    }
    void Health()
    {
        if (demo) return;
        // Store no event details, source IDs or user identifiers.
        try
        {
            Directory.CreateDirectory(Options.Folder);
            var status = new { at = DateTime.UtcNow, timeline = true, gridMinutes = GridMinutes(Hour), reorderEnabled = true, dragEnabled = true, folded = opt.Folded.Count, bidirectional = true, completed = raw.Sum(l => l.Events.Count(Done)), follow, aligned = HScroll.ViewportHeight > 0 && Math.Abs(HScroll.VerticalOffset + RulerShift.Y) < 1.1, archiveReadable = !markError, ok = failure == null && raw.Length > 0 && raw.All(c => c.Error == null), columns = raw.Length, count = raw.Sum(l => l.Events.Length), visible = IsVisible, pinned = Topmost };
            File.WriteAllText(Path.Combine(Options.Folder, "health.json"), System.Text.Json.JsonSerializer.Serialize(status));
        }
        catch { }
    }
}

using System.IO;
using System.Text.Json;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using static CalSorted.ReviewPlan;
namespace CalSorted;

// The swipe log is shared with the daily report. Keep the richer, private plan separate.
sealed class PlanStore(string folder)
{
    public static readonly PlanStore Local = new(Options.Folder);
    internal string FileName => Path.Combine(folder, "review-plan.dpapi");
    internal bool Exists => File.Exists(FileName);
    internal record Row(Pick Choice, Past Source, DateTime? Start, string Reason, bool Life, bool Checked, int Order);
    internal record Snapshot(int Version, Row[] Rows);
    internal void Clear() => File.Delete(FileName);
    internal void Save(Past[] past, List<Pick> picks, List<Proposal> plans, HashSet<string> selected, HashSet<string>? synced = null)
    {
        var sources = past.ToDictionary(x => x.Id);
        var moves = plans.ToDictionary(x => x.Task.Id);
        var order = plans.Select((v, i) => (v.Task.Id, i)).ToDictionary(x => x.Id, x => x.i);
        var rows = picks.Where(x => synced?.Contains(x.Id) != true).Select(choice =>
        {
            var task = sources[choice.Id];
            var item = task.Event with { Place = "", Notes = "" };
            var proposal = choice.Done ? null : moves[choice.Id];
            return new Row(choice, task with { Event = item }, proposal?.Start, proposal?.Reason ?? "", proposal?.Life ?? choice.Life,
                proposal?.Start != null && selected.Contains(choice.Id), order.GetValueOrDefault(choice.Id, -1));
        }).ToArray();
        if (rows.Length == 0) { Clear(); return; }
        var encrypted = ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(new Snapshot(1, rows)), null, DataProtectionScope.CurrentUser);
        Directory.CreateDirectory(folder);
        var tmp = FileName + ".tmp";
        using (var stream = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(encrypted); stream.Flush(true);
        }
        File.Move(tmp, FileName, true);
    }
    internal Row[] Read()
    {
        var bytes = ProtectedData.Unprotect(File.ReadAllBytes(FileName), null, DataProtectionScope.CurrentUser);
        var snap = JsonSerializer.Deserialize<Snapshot>(bytes);
        if (snap?.Version != 1 || snap.Rows is not { Length: > 0 } rows ||
           rows.Any(r => r.Source.Id.Length != 20 || r.Source.Id != r.Choice.Id || r.Checked && (r.Choice.Done || r.Start == null)) ||
           rows.Select(r => r.Choice.Id).Distinct().Count() != rows.Length) throw new InvalidDataException();
        return rows;
    }
}

public partial class Board
{
    void ResumeReview()
    {
        if (!demo && PlanStore.Local.Exists)
        {
            ScheduleStatus("查看未同步的安排", 4);
            if (!closing && review == null && WindowState != WindowState.Minimized && Shade.Visibility != Visibility.Visible)
                ReviewPast(this, new RoutedEventArgs());
        }
    }
}

public partial class ReviewWindow
{
    PlanStore? store;
    bool restored;
    int auditVersion;
    string auditText = "";
    TextBlock? planStatus;
    readonly Dictionary<string, string> issues = new();
    readonly Dictionary<string, StackPanel> cards = new();

    bool Checkpoint(HashSet<string>? synced = null)
    {
        if (store == null) return true;
        try
        {
            store.Save(past, picks, plans, selected, synced);
            return true;
        }
        catch
        {
            if (planStatus != null)
            {
                planStatus.Text = "本次更改未保存，请检查本机存储空间。";
                planStatus.Foreground = ColorOf("Orange"); planStatus.BringIntoView();
            }
            return false;
        }
    }
    void SaveStatus(bool reset)
    {
        cards.Clear();
        if (store == null) return;
        planStatus = Text(restored ? auditText : "方案已保存到本机", 13, "Sub");
        Rows.Children.Add(planStatus);
        if (reset) Checkpoint();
    }
    void SaveCheckBox(CheckBox cb, StackPanel row, Proposal plan)
    {
        bool original = !cb.IsChecked.GetValueOrDefault();
        if (!Checkpoint())
        {
            cb.IsChecked = original;
            if (original) selected.Add(plan.Task.Id); else selected.Remove(plan.Task.Id);
            ShowIssue(row, "无法保存勾选，已恢复原选择。");
        }
        else ShowIssue(row, issues.GetValueOrDefault(plan.Task.Id, ""));
    }
    void SaveEdited(Proposal plan, Proposal candidate)
    {
        int i = plans.IndexOf(plan);
        bool wasSelected = selected.Contains(plan.Task.Id);
        plans[i] = candidate; selected.Add(plan.Task.Id);
        if (!Checkpoint())
        {
            plans[i] = plan;
            if (!wasSelected) selected.Remove(plan.Task.Id);
            throw new ReviewError("时间未保存，请检查本机存储空间。");
        }
        issues.Remove(plan.Task.Id);
    }
    void DropPlan()
    {
        store?.Clear(); restored = false; issues.Clear(); auditVersion++;
    }
    bool RestorePlan()
    {
        if (store?.Exists != true) return false;
        PlanStore.Row[] rows;
        try { rows = store.Read(); }
        catch
        {
            Message("上次的方案无法读取", "可重试，或保留原文件并从上次滑过的卡片继续。", false);
            Glyph.Text = "\uE7BA";
            Actions("保留文件并继续", () =>
            {
                try { File.Move(store.FileName, store.FileName + "." + Guid.NewGuid().ToString("N") + ".bak"); Begin(); }
                catch { Detail.Text = "无法备份原文件，请检查本机存储空间。"; }
            }, "重试", Begin);
            return true;
        }
        past = rows.Select(r => r.Source).ToArray();
        picks = rows.Select(r => r.Choice).ToList();
        plans = rows.Where(r => !r.Choice.Done).OrderBy(r => r.Order).Select(r => new Proposal(r.Source, r.Start, r.Reason, r.Life)).ToList();
        selected = rows.Where(r => r.Checked).Select(r => r.Choice.Id).ToHashSet();
        restored = true;
        auditText = demo ? "已恢复上次方案" : "已恢复上次方案，正在核对飞书";
        foreach (var plan in plans.Where(p => p.Start != null))
        {
            var issue = ValidateSlot(plan, plans, selected, Now);
            if (issue != null) issues[plan.Task.Id] = issue;
        }
        Results(false);
        board.ScheduleStatus("查看上次方案", 4);
        if (!demo) AuditRestored(++auditVersion);
        return true;
    }
    async void AuditRestored(int version)
    {
        bool current() => version == auditVersion && hasPlan && !stop.IsCancellationRequested;
        var initial = plans.ToArray();
        bool complete = true;
        try
        {
            var dates = past.Select(t => t.When.Date).Concat(initial.Where(t => t.Start != null && t.Start >= Now)
                .Select(t => t.Start!.Value.Date)).Distinct().Order().ToArray();
            var calendar = new Dictionary<DateTime, Lane[]>();
            for (int i = 0; i < dates.Length;)
            {
                if (!current()) return;
                var first = dates[i];
                while (i < dates.Length && (dates[i] - first).Days < 7) i++;
                var cols = await Fetch(reader, first, dates[i - 1].AddDays(1), stop.Token, _ => { });
                if (!current()) return;
                foreach (var day in dates.Where(x => x >= first && x <= dates[i - 1])) calendar[day] = cols;
            }
            var done = Confirmations.Load(Confirmations.Archive, calendar.Values.Distinct().SelectMany(v => v).ToArray());
            foreach (var task in past)
            {
                var source = calendar[task.When.Date].SelectMany(c => c.Events).Where(e => e.Key == task.Event.Key).ToArray();
                if (source.Length != 1 || SyncTool.Ref(source[0]) != task.Id)
                    issues[task.Id] = "原日程已变化，请先在飞书核对。";
                else if (done.Contains(task.Event.Key)) issues[task.Id] = "这场日程已标记完成。";
            }
            foreach (var plan in initial)
            {
                if (plan.Start is not DateTime time || time <= Now || !plans.Contains(plan) || issues.ContainsKey(plan.Task.Id)) continue;
                var issue = CheckDay(plan, new Response(Day(time), calendar[time.Date]));
                if (issue != null) issues[plan.Task.Id] = issue;
            }
        }
        catch { complete = false; }
        if (!current()) return;
        auditText = !complete ? "已恢复本机方案，飞书未核实。同步时会再次检查。" :
            issues.Count > 0 ? "已恢复上次方案，标出的日程需核对。" : "已恢复上次方案，尚未同步";
        if (planStatus != null) planStatus.Text = auditText;
        foreach (var (id, issue) in issues)
            if (cards.TryGetValue(id, out var row)) ShowIssue(row, issue, false);
    }
    void RegisterCard(string id, StackPanel row)
    {
        cards[id] = row;
        if (issues.TryGetValue(id, out var issue)) ShowIssue(row, issue, false);
    }
}

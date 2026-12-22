namespace CalSorted;
public partial class Board
{
    static void ReviewChecks()
    {
        int count = 0; void Test(bool ok, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0) { if (!ok) throw new Exception("review " + line); count++; }
        var now = new DateTime(2026, 12, 19, 7, 0, 0);
        var s = Stamp(now.AddDays(-1));
        Item I(int index) => new("示例" + index, s, s + 2700, Key: index.ToString().PadLeft(64, '0'));
        var lanes = new Lane[] { new("a", "开发", [I(1), I(2), I(3), I(4) with { End = Stamp(now) + 60 }, I(5), I(5), I(6) with { Key = "" }]), new("b", "生活", [I(7)]) };
        var pool = ReviewPlan.Pending(lanes, [I(2).Key], now, out int skipped);
        Test(skipped == 3 && pool.Length == 3 && pool[2].Personal && !pool[0].Personal);
        var life = pool.Select(p => p.Id).ToHashSet();
        var advice = new Advice[] { new(0, 1, 600, false, "工作"), new(1, 1, 600, false, "工作"), new(2, 1, 600, true, "生活") };
        var r = ReviewPlan.Arrange(pool, life, [], now, advice);
        Test(r.Count == 3 && r[0].Start?.DayOfWeek == DayOfWeek.Sunday && r[0].Life && r[1].Start == null && r[2].Start == null);
        Test(ReviewPlan.Arrange(pool, [], [], now, advice).All(p => p.Start == null));
        var regular = advice.Select(a => a with { Day = 2, Personal = false }).ToArray();
        r = ReviewPlan.Arrange(pool, life, [], now, regular);
        Test(r.Count(p => p.Start != null) == 2); Test(r[1].Start >= r[0].End?.AddMinutes(10)); Test(r[0].End - r[0].Start == TimeSpan.FromMinutes(45));
        Lane[] busy = [new("a", "a", [I(2) with { Start = Stamp(now.AddDays(2)), End = Stamp(now.AddDays(2).AddHours(5)) }])];
        Test(ReviewPlan.Arrange(pool, life, busy, now, regular).All(p => p.Start == null));
        Test(ReviewPlan.Arrange(pool, life, [], now, regular.Select(x => x with { Day = -1 }).ToArray()).All(p => p.Start == null));
        Test(ReviewPlan.Arrange([new("a", I(1) with { Repeat = true })], life, [], now, [regular[0]])[0].Start == null);
        foreach (var invalid in new[] { new[] { regular[1] }, new[] { regular[0], regular[0], regular[2] }, regular.Select(x => x with { Day = 14 }).ToArray() })
        {
            try { ReviewPlan.Arrange(pool, life, [], now, invalid); Test(false); } catch (ReviewError) { Test(true); }
        }
        var payload = ReviewPlan.Request(pool, life, lanes, [], busy, now);
        Test(!payload.Contains(I(1).Key) && payload.Contains("示例1") && !payload.Contains("示例2"));
        using var usage = System.Text.Json.JsonDocument.Parse("""{"rateLimits":{"limitId":"codex","primary":{"windowDurationMins":300,"usedPercent":100,"resetsAt":5000},"secondary":{"windowDurationMins":10080,"usedPercent":95,"resetsAt":6000}}}""");
        Test(ReviewQuota.Read(usage.RootElement, 1000).Blocked); Test(!ReviewQuota.Read(usage.RootElement, 5100).Blocked);
        Test(ReviewQuota.Read(usage.RootElement, 5100).Text.Contains("5%")); Test(ReviewQuota.Read(usage.RootElement, 6100).Text == "");
        var edit = new Proposal(pool[0], now.AddDays(2).AddHours(3), "", false);
        var second = new Proposal(pool[1], edit.Start!.Value.AddMinutes(54), "", false);
        Test(ReviewWindow.ValidateSlot(edit, [second], [second.Task.Id], now) != null);
        Test(ReviewWindow.ValidateSlot(edit, [second], [], now) == null);
        Test(ReviewWindow.ValidateSlot(edit, [second with { Start = edit.Start.Value.AddMinutes(55) }], [second.Task.Id], now) == null);
        Test(ReviewWindow.ValidateSlot(edit with { Start = now }, [], [], now) != null);
        Test(ReviewWindow.ValidateSlot(edit with { Start = now.AddDays(1) }, [], [], now) != null);
        Test(ReviewWindow.ValidateSlot(edit with { Start = now.AddDays(1), Life = true }, [], [], now) == null);
        Test(ReviewWindow.ValidateSlot(edit with { Start = now.AddHours(16.5) }, [], [], now) != null);
        var date = ReviewPlan.Day(edit.Start.Value);
        Test(ReviewWindow.CheckDay(edit, new(date, busy)) != null);
        Test(ReviewWindow.CheckDay(edit, new(date, null)) != null);
        Test(ReviewWindow.CheckDay(edit, new(date, [new("1", "", [])])) == null);
        Console.WriteLine($"{count} review checks passed");
    }
}

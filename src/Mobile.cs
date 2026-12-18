using System.Globalization;
using System.Text;
using System.Text.Json;

namespace CalSorted;

static class Mobile
{
    record Request(string Day, string Op, string? Ref, long Start, long End, bool ConfirmGuests, bool ConfirmConflict);
    static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    public static async Task Run()
    {
        Console.InputEncoding = Console.OutputEncoding = new UTF8Encoding(false);
        object result;
        try
        {
            var req = JsonSerializer.Deserialize<Request>(await Console.In.ReadToEndAsync(), Web);
            if (req == null || !DateOnly.TryParseExact(req.Day, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                throw new FormatException();
            result = await Execute(req);
        }
        catch { result = new { error = "read_or_verify_failed" }; }
        Console.WriteLine(JsonSerializer.Serialize(result, Web));
    }

    static async Task<object> Execute(Request req)
    {
        using var reader = new Reader();
        var day = await reader.Read(req.Day);
        if (day.Error != null || day.Cols == null) return new { error = day.Error ?? "network" };
        var archive = Confirmations.Archive;
        if (req.Op == "list")
        {
            var marks = Confirmations.Load(archive, day.Cols);
            var opt = Options.Load(Environment.GetEnvironmentVariable("CALSORTED_PREFERENCES"));
            var lanes = opt.Group(day.Cols).Where(l => !opt.HideEmpty || l.Events.Length > 0 || l.Error != null)
                .OrderBy(l => opt.LaneOrder.IndexOf(l.Key) is var index && index >= 0 ? index : int.MaxValue);
            return new { day = req.Day, folded = opt.Folded, cols = lanes.Select(l => new {
                l.Key, l.Name, l.Error, events = l.Events.Select(i => new {
                    i.Title, i.Start, i.End, i.AllDay, i.Place, i.Notes, i.Repeat, i.ReadOnly,
                    done = marks.Contains(i.Key), @ref = SyncTool.Ref(i)
                })
            })};
        }
        if (day.Cols.Any(c => c.Error != null)) return new { error = "incomplete_calendar" };
        if (req.Op is "done" or "open")
            return JsonSerializer.Deserialize<JsonElement>(SyncTool.Execute(day, req.Op, req.Ref, archive));
        if (req.Op != "retime" || string.IsNullOrEmpty(req.Ref)) return new { error = "invalid" };
        var found = day.Cols.SelectMany(l => l.Events.Select(i => (lane:l, item:i)))
            .Where(t => SyncTool.Ref(t.item) == req.Ref).ToArray();
        if (found.Length != 1) return new { error = "stale" };
        var (lane, old) = found[0];
        var next = old with { Start = req.Start, End = req.End };
        if (!req.ConfirmConflict && DateTimeOffset.FromUnixTimeSeconds(req.Start)
            .ToOffset(TimeSpan.FromHours(8)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) == req.Day)
        {
            var marks = Confirmations.Load(archive, day.Cols);
            if (day.Cols.SelectMany(l => l.Events).Any(i => !i.AllDay && i.Key != old.Key &&
                !marks.Contains(i.Key) && Board.Overlap(i, next) > Board.Overlap(i, old)))
                return new { error = "conflict" };
        }
        var reply = await reader.Retime(req.Day, old, req.Start, req.End, req.ConfirmGuests, req.ConfirmConflict);
        if (reply.Verified || reply.Error == "uncertain")
        {
            var now = DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(8)).DateTime;
            try { Board.LogChange(archive, lane.Name, old, old with {Start=req.Start, End=req.End},
                                    reply.Verified ? "已回读确认" : "结果待核实", now); }
            catch { return new { verified = reply.Verified, error = "journal_failed" }; }
        }
        return new { reply.Verified, reply.Error };
    }
}

using System.Globalization;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Security.Cryptography;

namespace CalSorted;

static class SyncTool
{
    static readonly TimeZoneInfo China = TimeZoneInfo.FindSystemTimeZoneById("China Standard Time");
    static DateTime Local(long stamp) => TimeZoneInfo.ConvertTime(DateTimeOffset.FromUnixTimeSeconds(stamp), China).DateTime;
    static string Slot(Item i) => i.AllDay ? Local(i.Start).ToString("yyyy-MM-dd") + " 全天" : $"{Local(i.Start):yyyy-MM-dd HH:mm} – {Local(i.End):yyyy-MM-dd HH:mm}";
    internal static string Ref(Item item) => item.Key.Length != 64 ? "" : Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(
     JsonSerializer.Serialize(new { item.Key, item.Start, item.End, item.Title, item.AllDay }))))[..20];

    public static async Task<int> Run(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        try
        {
            if (args.Length < 3 || !DateOnly.TryParseExact(args[2], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
               || (args[1] == "list" ? args.Length != 3 : args[1] is not ("done" or "open") || args.Length != 4 || !Regex.IsMatch(args[3], @"\A[a-f0-9]{20}\z")))
            {
                Console.WriteLine("""{"ok":false,"error":"usage: sync list yyyy-MM-dd | sync done|open yyyy-MM-dd ref"}"""); return 2;
            }
            using var reader = new Reader();
            var response = await reader.Read(args[2]);
            var result = Execute(response, args[1], args.ElementAtOrDefault(3), Confirmations.Archive);
            Console.WriteLine(result);
            using var parsed = JsonDocument.Parse(result); return parsed.RootElement.GetProperty("ok").GetBoolean() ? 0 : 1;
        }
        catch { Console.WriteLine("""{"ok":false,"error":"read_or_verify_failed"}"""); return 1; }
    }
    // Resolving the reference again against the live day prevents an old choice
    // from silently approving a changed, moved, deleted or duplicate event.
    internal static string Execute(Response response, string command, string? reference, string path)
    {
        string Json(object value) => JsonSerializer.Serialize(value, new JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All) });
        if (response.Error != null || response.Cols == null || response.Cols.Any(c => c.Error != null))
            return Json(new { ok = false, error = "incomplete_calendar" });
        var columns = response.Cols;
        var all = columns.SelectMany(l => l.Events.Select(i => (lane: l, item: i))).OrderBy(v => v.item.Start).ToArray();
        var marks = Confirmations.Load(path, columns);
        if (command == "list")
        {
            return Json(new { ok = true, day = response.Day, items = all.Select(t => new { calendar = t.lane.Name, slot = Slot(t.item), title = t.item.Title, done = marks.Contains(t.item.Key), @ref = Ref(t.item) }) });
        }
        if (command is not ("done" or "open") || string.IsNullOrEmpty(reference)) return Json(new { ok = false, error = "invalid_action" });
        var found = all.Where(t => Ref(t.item) == reference).ToArray();
        if (found.Length != 1 || all.Count(t => t.item.Key == found[0].item.Key) != 1) return Json(new { ok = false, error = "ambiguous_or_changed" });
        var (lane, item) = found[0];
        bool value = command == "done";
        Confirmations.Set(path, item.Key, value, item.Title, lane.Name, Slot(item), TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, China), true);
        var verified = Confirmations.Load(path, columns).Contains(item.Key) == value;
        return Json(new { ok = verified, day = response.Day, @ref = reference, done = value, verified });
    }
}

// Optional compatibility with unambiguous historical ledger entries. A project
// containing several sessions must never be expanded into completed meetings.
static class Ledger
{
    static string Hash(string v) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(v)));
    static string Field(JsonElement obj, string k) => obj.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    public static string PathFor(string archive) => Environment.GetEnvironmentVariable("CALSORTED_LEDGER") ?? Path.Combine(Path.GetDirectoryName(archive)!, "integrations", "ledger.json");
    public static void Merge(string archive, Lane[] lanes, HashSet<string> explicitKeys, HashSet<string> state)
    {
        var file = PathFor(archive);
        if (!File.Exists(file)) return;
        using var doc = JsonDocument.Parse(File.ReadAllText(file, Encoding.UTF8));
        var entries = doc.RootElement.GetProperty("items").EnumerateArray();
        var links = new Dictionary<string, List<JsonElement>>();
        foreach (var task in entries)
        {
            if (!task.TryGetProperty("event_ids", out var ids) || ids.ValueKind != JsonValueKind.Array) continue;
            foreach (var v in ids.EnumerateArray())
            {
                if (v.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(v.GetString())) continue;
                var key = Hash(v.GetString()!);
                if (!links.TryGetValue(key, out var list)) links[key] = list = new();
                list.Add(task);
            }
        }
        var rows = lanes.SelectMany(l => l.Events.Select(i => (lane: l, item: i))).ToArray();
        foreach (var (lane, i) in rows)
        {
            if (i.Repeat || i.Key.Length != 64 || i.Link.Length != 64 || explicitKeys.Contains(i.Key) || !links.TryGetValue(i.Link, out var matches) || matches.Count != 1) continue;
            var task = matches[0];
            if (task.GetProperty("event_ids").GetArrayLength() != 1 || Field(task, "status") != "已完成" || Field(task, "confirmed_completion_date") == "" ||
               Field(task, "title").Trim() != i.Title.Trim() || i.Title is "" or "忙碌" || rows.Count(x => x.item.Link == i.Link) != 1) continue;
            var cal = Field(task, "calendar_id"); if (cal.Length > 0 && Hash(cal)[..24] != lane.Key) continue;
            state.Add(i.Key);
        }
    }
}

using System.Text.Json;
using System.IO;
using System.Diagnostics;
namespace CalSorted;

public record Item(string Title, long Start, long End, bool AllDay = false, string Place = "", string Notes = "", bool Repeat = false, bool Online = false, string Key = "", string Link = "", bool ReadOnly = false);
public record Lane(string Key, string Name, Item[] Events, string? Error = null);
public record Response(string Day, Lane[]? Cols, string? Error = null, bool Verified = false, long Start = 0, long End = 0);
public record Rule(string Name, string Words);
public class Options
{
    public double X { get; set; } = double.NaN;
    public double Y { get; set; } = double.NaN;
    public double Width { get; set; } = 1170;
    public double Height { get; set; } = 483;
    public bool Pin { get; set; } = true;
    public bool Dark { get; set; }
    public List<string> LaneOrder { get; set; } = [];
    public int Hour { get; set; } = 108;
    public HashSet<string> Folded { get; set; } = new();
    public bool HideEmpty { get; set; }
    public List<Rule> Rules { get; set; } = [];
    public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CalSorted");
    public static string FilePath => Path.Combine(Folder, "preferences.json");
    public static Options Load(string? path = null)
    {
        try
        {
            var o = JsonSerializer.Deserialize<Options>(File.ReadAllText(path ?? FilePath));
            if (o?.LaneOrder != null && o.Folded != null && o.Rules != null && o.Rules.All(a => a?.Name != null && a.Words != null)) return o;
        }
        catch { }
        return new();
    }
    public void Save()
    {
        try { Directory.CreateDirectory(Folder); File.WriteAllText(FilePath + ".tmp", JsonSerializer.Serialize(this)); File.Move(FilePath + ".tmp", FilePath, true); } catch { }
    }
    public static Item[] Sorted(IEnumerable<Item> items) => items.OrderByDescending(i => i.AllDay).ThenBy(i => i.Start).ThenBy(i => i.End).ToArray();
    public Lane[] Group(Lane[] source)
    {
        var buckets = Rules.Select(r => new List<Item>()).ToArray();
        var patterns = Rules.Select(r => r.Words.Split([',', '，', '、', ';', '；'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)).ToArray();
        var lanes = new List<Lane>();
        foreach (var lane in source)
        {
            var remain = new List<Item>();
            foreach (var i in lane.Events)
            {
                int ix = Array.FindIndex(patterns, keys => keys.Any(k => i.Title.Contains(k, StringComparison.OrdinalIgnoreCase)));
                if (ix < 0) remain.Add(i); else buckets[ix].Add(i);
            }
            lanes.Add(lane with { Events = Sorted(remain) });
        }
        lanes.InsertRange(0, Rules.Select((r, n) => new Lane("rule" + n, r.Name, Sorted(buckets[n]))));
        return lanes.ToArray();
    }
}

class Reader : IDisposable
{
    Process? worker;
    readonly SemaphoreSlim gate = new(1, 1);
    public Task<Response> Read(string day) => Send(day, day, false);
    public Task<Response> Period(string day, int days) => Send(day, JsonSerializer.Serialize(new { op = "window", day, days }), false);
    public Task<Response> Retime(string day, Item i, long start, long end, bool confirmGuests, bool confirmConflict, bool batch = false, bool life = false)
    {
        var request = new { op = batch ? "reschedule" : "retime", life, day, key = i.Key, title = i.Title, from = i.Start, to = i.End, start, end, confirmGuests, confirmConflict, destination = DateTimeOffset.FromUnixTimeSeconds(start).ToOffset(TimeSpan.FromHours(8)).ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) };
        return Send(day, JsonSerializer.Serialize(request), true);
    }
    async Task<Response> Send(string day, string lineOut, bool editing)
    {
        await gate.WaitAsync();
        using var deadline = new CancellationTokenSource(editing ? 55000 : 40000);
        try
        {
            if (worker == null || worker.HasExited)
            {
                Dispose();
                var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("CALSORTED_NODE") ?? "node.exe")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = System.Text.Encoding.UTF8,
                    WorkingDirectory = AppContext.BaseDirectory
                };
                start.ArgumentList.Add(Environment.GetEnvironmentVariable("CALSORTED_READER") ?? Path.Combine(AppContext.BaseDirectory, "reader.cjs"));
                worker = Process.Start(start)!; worker.BeginErrorReadLine();
            }
            await worker.StandardInput.WriteLineAsync(lineOut);
            var line = await worker.StandardOutput.ReadLineAsync(deadline.Token);
            var data = JsonSerializer.Deserialize<Response>(line!, JsonSerializerOptions.Web)!;
            if (data.Day != day) throw new InvalidDataException();
            return data;
        }
        catch { Dispose(); return new(day, null, editing ? "uncertain" : "network"); }
        finally { gate.Release(); }
    }
    public void Dispose()
    {
        try { if (worker != null && !worker.HasExited) { worker.StandardInput.Close(); if (!worker.WaitForExit(2500)) worker.Kill(true); } } catch { }
        worker?.Dispose(); worker = null;
    }
}

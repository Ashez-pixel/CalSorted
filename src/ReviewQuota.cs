using System.Diagnostics;
using System.Text;
using System.Text.Json;

namespace CalSorted;

record ReviewQuota(bool Blocked, string Text, bool Known = false)
{
    public static ReviewQuota Read(JsonElement result, long now)
    {
        JsonElement snapshot;
        if (result.TryGetProperty("rateLimitsByLimitId", out var map) && map.ValueKind == JsonValueKind.Object && map.TryGetProperty("codex", out var ordinary)) snapshot = ordinary;
        else if (!result.TryGetProperty("rateLimits", out snapshot)) return new(false, "");
        if (snapshot.TryGetProperty("limitId", out var key) && key.ValueKind == JsonValueKind.String && key.GetString() is not ("" or "codex")) return new(false, "");
        bool known = false;
        var rows = new List<(int left, string label, long reset)>();
        foreach (var name in new[] { "primary", "secondary" })
        {
            if (!snapshot.TryGetProperty(name, out var w) || w.ValueKind != JsonValueKind.Object || !w.TryGetProperty("windowDurationMins", out var mins) || !mins.TryGetInt32(out var length) || length is not (300 or 10080) || !w.TryGetProperty("usedPercent", out var used) || !used.TryGetDouble(out var n)) continue;
            known = true; if (n < 90) continue;
            long unix = w.TryGetProperty("resetsAt", out var stamp) && stamp.ValueKind == JsonValueKind.Number && stamp.TryGetInt64(out var seconds) ? seconds : 0;
            if (unix > 0 && unix <= now) continue;
            rows.Add((Math.Max(0, (int)Math.Ceiling(100 - n)), length == 300 ? "5 小时" : "本周", unix));
        }
        if (rows.Count == 0) return new(false, "", known);
        var row = rows.OrderBy(r => r.left).ThenByDescending(r => r.reset).First();
        string at = row.reset > 0 ? $"，{ReviewPlan.Local(row.reset):M/d HH:mm} 重置" : "";
        return new(row.left == 0, row.label + (row.left == 0 ? "额度已用完" : $"额度剩 {row.left}%") + at + "。", true);
    }

    // Metadata only. Never open a conversation or redeem account credits.
    public static async Task<ReviewQuota> Check(CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(12)); var token = timeout.Token;
        try
        {
            var psi = new ProcessStartInfo(await ReviewPlan.Cli(token))
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardInputEncoding = new UTF8Encoding(false),
                StandardOutputEncoding = Encoding.UTF8,
                WorkingDirectory = System.IO.Path.GetTempPath()
            };
            foreach (var key in new[] { "CODEX_APP_RUNTIME_CLI_PATH", "CODEX_APP_TOOLS_PIPE_PATH", "CODEX_WINDOWS_REGISTERED_CORE", "CODEX_THREAD_ID", "CODEX_SESSION_ID" }) psi.Environment.Remove(key);
            foreach (string arg in new[] { "app-server", "--listen", "stdio://" }) psi.ArgumentList.Add(arg);
            using var proc = Process.Start(psi)!;
            try
            {
                proc.BeginErrorReadLine();
                await proc.StandardInput.WriteLineAsync("""{"id":1,"method":"initialize","params":{"clientInfo":{"name":"calsorted","version":"1.0.0"},"capabilities":{"experimentalApi":true}}}""");
                while (await proc.StandardOutput.ReadLineAsync(token) is string line)
                {
                    using var doc = JsonDocument.Parse(line); var response = doc.RootElement;
                    if (!response.TryGetProperty("id", out var field) || field.ValueKind != JsonValueKind.Number || !field.TryGetInt32(out var id)) continue;
                    if (response.TryGetProperty("error", out _)) break;
                    if (id == 1)
                    {
                        await proc.StandardInput.WriteLineAsync("""{"method":"initialized","params":{}}""");
                        await proc.StandardInput.WriteLineAsync("""{"id":2,"method":"account/rateLimits/read","params":{}}""");
                    }
                    else if (id == 2) return Read(response.GetProperty("result"), DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                }
            }
            finally { try { proc.StandardInput.Close(); if (!proc.WaitForExit(600)) proc.Kill(true); } catch { } }
        }
        catch { ct.ThrowIfCancellationRequested(); }
        return new(false, "");
    }
}

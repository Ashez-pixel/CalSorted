using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace CalSorted;

public partial class Board
{
    static bool Configured => File.Exists(Path.Combine(Options.Folder, "app.dpapi"));
    bool signingIn;
    CancellationTokenSource? signInStop;

    void ConnectionSheet()
    {
        ShowSheet("连接你的飞书日历");
        void ActionButton(string title, Action action)
        {
            var b = new Button { Content = title, Background = Soft, Margin = new(0, 2, 0, 5) };
            b.Click += (_, _) => action(); Sheet.Children.Add(b);
        }
        void Copy(string text)
        {
            try { Clipboard.SetText(text); ShowNotice("已复制"); } catch { ShowNotice("剪贴板不可用，请稍后再试"); }
        }
        Line("本机通过飞书官方 MCP 连接，无需 Codex。请使用有应用权限的组织账号。", ink);
        Line("1   在飞书开放平台创建企业自建应用。在「安全设置」添加以下重定向 URL。");
        ActionButton("打开飞书开放平台  ↗", () =>
        {
            try { Process.Start(new ProcessStartInfo("https://open.feishu.cn/app") { UseShellExecute = true }); }
            catch { Copy("https://open.feishu.cn/app"); }
        });
        ActionButton("复制  http://localhost:3000/callback", () => Copy("http://localhost:3000/callback"));
        Line("2   在「权限管理」开通以下用户身份权限，然后创建并发布版本，确认账号在应用可用范围内。");
        foreach (var scope in new[] { "offline_access", "calendar:calendar:read", "calendar:calendar" })
        {
            ActionButton(scope + "    复制", () => Copy(scope));
        }
        Line("3   从「凭证与基础信息」填写应用凭证。仅在本机加密保存，请勿发给他人。");
        bool reuse = !demo && Configured;
        if (reuse) Line("两项都留空可使用已保存的凭证重新授权。", ink);
        Line("App ID", ink, 13);
        var id = new TextBox { MaxLength = 120 }; Sheet.Children.Add(id);
        Line("App Secret", ink, 13);
        var secret = new PasswordBox { MaxLength = 256, Height = 33, Padding = new(6, 3, 6, 3), Background = Soft, Foreground = B(ink), CaretBrush = B(ink), BorderBrush = (Brush)Resources["Edge"] };
        Sheet.Children.Add(secret);
        var info = T("", 13, red); info.TextWrapping = TextWrapping.Wrap; info.Margin = new(0, 8, 0, 4); Sheet.Children.Add(info);
        var go = new Button { Content = "打开浏览器授权", Foreground = Brushes.White, Background = B("#087AFE"), Margin = new(0, 5, 0, 0) };
        Sheet.Children.Add(go);
        go.Click += async (_, _) =>
        {
            if (signingIn || demo) return;
            if (busy) { info.Text = "日历正在刷新，请稍后再试。"; return; }
            var appId = id.Text.Trim();
            bool saved = reuse && appId == "" && secret.Password == "";
            if (!saved && (!appId.StartsWith("cli_", StringComparison.Ordinal) || string.IsNullOrWhiteSpace(secret.Password)))
            {
                info.Text = "请填写完整的 App ID 和 App Secret。"; return;
            }
            var input = JsonSerializer.Serialize(new { id = appId, secret = secret.Password.Trim(), reuse = saved });
            secret.Clear();
            signingIn = true; id.IsEnabled = secret.IsEnabled = go.IsEnabled = false;
            reader.Dispose();
            using var stop = new CancellationTokenSource(TimeSpan.FromSeconds(145));
            signInStop = stop;
            info.Foreground = B(ink); info.Text = "请在 2 分钟内用本机浏览器完成授权。关闭此面板可取消等待。";
            info.BringIntoView();
            try
            {
                var success = await SignIn(input, stop.Token);
                if (stop.IsCancellationRequested || closing) return;
                if (success)
                {
                    raw = []; synced = default; failure = null; HideSheet(); Render();
                    ShowNotice("授权成功，正在核对日历权限");
                }
                else
                {
                    info.Foreground = B(red); info.Text = "授权未完成。请核对凭证、应用版本和组织账号，确认本机端口 3000 未被占用，再重试。";
                }
            }
            catch (OperationCanceledException) { info.Text = "授权已超时，可重新尝试。"; }
            catch { info.Foreground = B(red); info.Text = "无法启动连接。请安装 Node.js 22 或 24，再运行 start.cmd。"; }
            finally
            {
                signInStop = null; signingIn = false; id.IsEnabled = secret.IsEnabled = go.IsEnabled = true;
                if (!closing && Configured) Request();
            }
        };
    }
    static async Task<bool> SignIn(string input, CancellationToken cancel)
    {
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("CALSORTED_NODE") ?? "node.exe")
        {
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            StandardInputEncoding = new UTF8Encoding(false),
            RedirectStandardError = true,
            RedirectStandardOutput = true
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "login.cjs"));
        using var child = Process.Start(start)!;
        child.BeginOutputReadLine(); child.BeginErrorReadLine();
        try
        {
            await child.StandardInput.WriteAsync(input);
            child.StandardInput.Close();
            await child.WaitForExitAsync(cancel);
            return child.ExitCode == 0 && Configured;
        }
        finally { if (!child.HasExited) child.Kill(); }
    }
}

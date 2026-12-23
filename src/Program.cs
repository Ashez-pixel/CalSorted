using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.IO;

namespace CalSorted;
public partial class Board
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (args is ["mobile"]) { Mobile.Run().GetAwaiter().GetResult(); return; }
        if (args.Length > 0 && args[0] == "sync") { Environment.ExitCode = SyncTool.Run(args).GetAwaiter().GetResult(); return; }
        var app = new Application();
        if(args.Contains("--strategy-preview")){StrategyPreview();return;}
        if(args is ["--review-plan-test",var phase,var testId]){PlanTest(phase,Guid.Parse(testId));return;}
        if(args.Contains("--review-ui-test")){ReviewUiCheck();return;}
        if (args.Contains("--test")) { new Board(true).Check(); return; }
        if (args.Contains("--icon")) { IconFile(); return; }
        if (args.Contains("--demo") || args.Contains("--preview"))
        {
            var preview = new Board(true);
            preview.Showcase();
            if (args.Contains("--preview")) preview.Capture("calsorted.png", 720, 1080, 1.5);
            else app.Run(preview);
            return;
        }
        using var mutex = new Mutex(true, @"Local\CalSortedSingle", out var first);
        using var open = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\CalSortedOpen");
        if (!first) { open.Set(); return; }
        var board = new Board();
        var listener = ThreadPool.RegisterWaitForSingleObject(open, (_, _) => app.Dispatcher.BeginInvoke(() =>
        {
            if (board.WindowState == WindowState.Minimized) board.WindowState = WindowState.Normal;
            board.Activate();
        }), null, -1, false);
        app.Run(board); listener.Unregister(null);
    }
    static void IconFile()
    {
        var visual = new DrawingVisual();
        using (var c = visual.RenderOpen())
        {
            c.DrawRoundedRectangle(B("#E1E3E9"), null, new Rect(6, 6, 244, 244), 55, 55);
            c.DrawRoundedRectangle(Brushes.White, null, new Rect(8, 8, 240, 236), 53, 53);
            c.DrawRoundedRectangle(B("#FF3B30"), null, new Rect(8, 8, 240, 114), 53, 53);
            c.DrawRectangle(Brushes.White, null, new Rect(8, 76, 240, 55));
            for (int i = 0; i < 3; i++)
            {
                var color = B(new[] { "#007AFF", "#AF52DE", "#FF9500" }[i]);
                c.DrawRoundedRectangle(color, null, new Rect(37 + 66 * i, 103, 50, new[] { 103, 68, 88 }[i]), 13, 13);
                c.DrawRoundedRectangle(Brushes.White, null, new Rect(47 + 66 * i, 119, 30, 6), 3, 3);
                c.DrawRoundedRectangle(Brushes.White, null, new Rect(47 + 66 * i, 134, 19, 5), 2, 2);
            }
            for (int i = 0; i < 2; i++) c.DrawRoundedRectangle(Brushes.White, null, new Rect(64 + 110 * i, 24, 18, 36), 9, 9);
        }
        var png = Png(visual, 256, 256);
        using var w = new BinaryWriter(File.Create("CalSorted.ico"));
        w.Write((short)0); w.Write((short)1); w.Write((short)1); w.Write(0); w.Write((short)1); w.Write((short)32); w.Write(png.Length); w.Write(22); w.Write(png);
    }
    static byte[] Png(Visual v, int width, int height, double scale = 1)
    {
        var bmp = new RenderTargetBitmap((int)(width * scale), (int)(height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32); bmp.Render(v);
        var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(bmp)); using var ms = new MemoryStream(); encoder.Save(ms); return ms.ToArray();
    }
    void Sample()
    {
        Item E(string title, int h, int m, int length, string place = "")
        {
            long start = Stamp(date.AddHours(h).AddMinutes(m)); return new(title, start, start + length * 60, false, place, Key: Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(title))));
        }
        raw = [
         new("1","设计",[E("整理访谈笔记",8,30,30,"会议室 302"),E("数据分析",10,0,60,"办公室"),E("复盘访谈结果",15,0,30)]),
   new("2","A 项目",[E("每周组会",9,0,45,"一楼会议室"),E("核对图表与初稿",10,30,60),E("阶段小结",17,0,30)]),
   new("3","B 项目",[E("进度讨论",11,0,50,"线上会议"),E("提交预算",16,0,20)]),
   new("4","C 项目",[E("材料归档",10,0,60),E("对接设计方案",16,30,30,"会议室 2")]),
   new("5","生活",[E("早餐",7,30,20),E("午餐",11,30,60,"小餐馆"),E("游泳",19,30,60,"游泳馆")]),
   new("6","主日历",[])];
        synced = Now; PinColor(); Render();
    }
    void Capture(string name, int w, int h, double scale = 1)
    {
        Width = w; Height = h; LayoutBoard();
        for (int i = 0; i < 4; i++) { Measure(new Size(w, h)); Arrange(new Rect(0, 0, w, h)); Surface.Measure(new Size(w, h)); Surface.Arrange(new Rect(0, 0, w, h)); Surface.UpdateLayout(); LayoutBoard(); Track(); }
        File.WriteAllBytes(name, Png(Surface, w, h, scale));
    }
}

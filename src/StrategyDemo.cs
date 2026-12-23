using System.Windows;
using System.Windows.Threading;
namespace CalSorted;
public partial class Board
{
    readonly HashSet<string> mockDone = [];
    bool seeded;
    Lane[] StrategySample()
    {
        var lanes = new List<Lane>();
        void LaneOf(string key, string title, params (int day, int hour, string name, bool complete)[] steps)
        {
            var entries = new List<Item>();
            foreach (var (day, hour, name, complete) in steps)
            {
                var start = Now.Date.AddDays(day).AddHours(hour);
                var id = Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes("demo/" + key + name)));
                if (complete && !seeded) mockDone.Add(id);
                if (start.Date < FirstDay || start.Date > LastDay) continue;
                entries.Add(new Item(name, Stamp(start), Stamp(start.AddMinutes(50)), Key: id));
            }
            if (entries.Count > 0) lanes.Add(new Lane(key, title, entries.ToArray()));
        }
        LaneOf("design", "产品设计", (-9, 9, "整理用户访谈笔记", true), (-4, 14, "完成首页线框图", true), (-1, 16, "评审导航方案", false),
            (0, Now.Hour, "打磨交互原型", false), (1, 14, "邀请用户试用新版首页", false), (5, 15, "整理反馈，交付设计稿", false));
        LaneOf("content", "内容发布", (-12, 15, "确定本期专题", true), (-6, 10, "采访两位独立开发者", true), (-2, 11, "校对初稿", true),
            (1, 9, "确认封面和导语", false), (3, 18, "发布专题文章", false), (10, 10, "回顾阅读数据", false));
        LaneOf("studio", "工作室搬迁", (-7, 13, "现场测量与拍照", true), (-3, 16, "核对家具清单", false), (2, 10, "确认搬运路线", false),
            (6, 9, "安装工位和照明", false), (8, 15, "验收新工作室", false));
        LaneOf("life", "生活", (-5, 7, "完成五公里慢跑", true), (-1, 20, "预约体检", true), (0, 18, "游泳训练", false),
            (4, 9, "年度体检", false), (7, 19, "和朋友一起做晚餐", false));
        LaneOf("reading", "读书会", (-7, 19, "确定本月书目", true), (-3, 10, "整理摘录", true), (3, 19, "讨论第三章", false));
        seeded = true; rangeDone = mockDone.ToHashSet();
        return lanes.ToArray();
    }
    static void StrategyPreview()
    {
        var b = new Board(true) { Width = 1120, Height = 654 }; b.Sample();
        b.rangeFold.Add("reading");
        b.OpenStrategy(b, new());
        void Check(bool pass, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            if (!pass) throw new Exception("Strategy test " + line);
        }
        Check(b.strategyOpen && b.rangeData.Length == 5 && b.StrategyColumns.Children.Count == 5);
        Check((b.LastDay - b.FirstDay).Days == 29);
        var lane = b.rangeData[0]; var done = b.rangeDone;
        var sorted = OrderedSteps(lane with { Events = lane.Events.Reverse().ToArray() }, done, false);
        Check(sorted.SequenceEqual(lane.Events) && sorted.Length == 6);
        Check(OrderedSteps(lane, done, true).Length == 4);
        Check(b.StateOf(sorted[2]) == "待确认" && b.StateOf(sorted[3]) == "进行中");
        Check(FocusIndex(sorted, Stamp(b.Now), done) == 2);
        b.Capture("strategy.png", 1120, 654);
        b.StrategyThemeClick(b, new()); b.Capture("strategy-dark.png", 1120, 654);
        b.Capture("strategy-small.png", 376, 460);
        b.CloseStrategy(b, new()); b.Capture("daily-small.png", 376, 460);
        Check(!b.strategyOpen && b.MainPane.Visibility == Visibility.Visible);
        b.OpenStrategy(b, new()); b.FilterStrategy(b, new());
        Check(b.onlyOpen && b.scrolls.Count > 0);
        b.SetStrategyMark(sorted[2], true);
        Check(b.StateOf(sorted[2]) == "已完成");
        b.SetStrategyMark(sorted[2], false);
        Check(b.StateOf(sorted[2]) == "待确认");
        b.PickSpan(b.Span14, new()); Check((b.LastDay - b.FirstDay).Days == 13);
        b.MoveSpan(1); Check(b.FirstDay > b.date);
        b.PickSpan(b.Span90, new()); Check((b.LastDay - b.FirstDay).Days == 89);
        b.FocusStrategy(b, new()); Check(b.center == b.Now.Date);
        b.CloseStrategy(b, new());
        Console.WriteLine("Strategy checks passed");
    }
}

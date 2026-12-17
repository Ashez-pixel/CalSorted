using System.Windows;
using System.Security.Cryptography;
using System.Text;

namespace CalSorted;
public partial class Board
{
    bool showcase;
    readonly Dictionary<DateTime, Lane[]> demoDays = new();
    Lane[] DemoDay(DateTime d) => demoDays.TryGetValue(d, out var existing) ? existing : raw.Select(l => l with { Events = [] }).ToArray();
    // A deterministic sample shared by --demo and --preview. No calendar is opened.
    void Showcase()
    {
        showcase = true; demoDays.Clear();
        date = midnight = Now.Date;
        Title = "CalSorted · 离线演示";
        opt.Hour = 96; opt.Dark = true; opt.HideEmpty = false;
        opt.Rules.Clear(); opt.LaneOrder.Clear();
        opt.Folded = ["course", "home", "sport"];
        marks.Clear();
        Item Plan(string title, int hour, int minute, int duration, string place = "", bool done = false)
        {
            long start = Stamp(date.AddHours(hour).AddMinutes(minute));
            string key = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes("demo/" + title)));
            if (done) marks.Add(key);
            return new(title, start, start + duration * 60, false, place, Key: key);
        }
        raw = [
         new("design","产品设计",[
    Plan("整理访谈笔记",8,30,60,"工作室",true),
    Plan("首页改版评审",10,0,60,"海盐会议室",true),
    Plan("打磨交互原型",11,0,75,"专注时间"),
    Plan("无障碍体验走查",14,0,60,"线上会议"),
    Plan("整理设计规范",16,0,45)]),
   new("editor","内容发布",[
    Plan("校对周刊",9,0,45,"",true),
    Plan("封面定稿",10,30,30,"",true),
    Plan("录制新品短片",13,0,90,"小型摄影棚"),
    Plan("发布图文",15,0,45),
    Plan("整理读者反馈",16,30,30)]),
   new("team","团队协作",[
    Plan("晨会",8,30,30,"",true),
    Plan("跟进合作提案",9,30,60,"线上会议"),
    Plan("约谈新同事",12,0,60,"楼下咖啡馆"),
    Plan("迭代排期",14,30,60,"松林会议室"),
    Plan("周中复盘",16,0,60,"线上会议")]),
   new("course","课程",[
    Plan("法语听力",8,0,45,"",true),
    Plan("摄影构图课",13,30,90,"线上课程")]),
   new("home","生活",[
    Plan("寄快递",9,45,30,"",true),
    Plan("取蛋糕",12,30,45),
    Plan("买花",15,30,45)]),
   new("sport","运动",[
    Plan("晨间拉伸",8,45,30,"",true),
    Plan("游泳",16,0,60,"社区泳池")])
        ];
        synced = Now; follow = true; focusTime = true;
        ApplyTheme(); Render();
    }
}

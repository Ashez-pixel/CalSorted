using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using static CalSorted.ReviewPlan;
namespace CalSorted;

public partial class ReviewWindow
{
    internal static string? ValidateSlot(Proposal plan, IEnumerable<Proposal> others, HashSet<string> enabled, DateTime now)
    {
        if (plan.Task.Limit != null) return plan.Task.Limit;
        if (plan.Start is not DateTime start || plan.End is not DateTime end || start <= now) return "请选择未来的时间。";
        if (end.Date != start.Date) return "结束时间不能跨天，请提前开始。";
        if (!plan.Life && start.DayOfWeek == DayOfWeek.Sunday) return "周日不排工作，请换一天。";
        if (others.Any(p => p.Task.Id != plan.Task.Id && enabled.Contains(p.Task.Id) &&
           p.Start < end.AddMinutes(10) && p.End > start.AddMinutes(-10))) return "和本次其他安排至少留出 10 分钟。";
        return null;
    }
    internal static string? CheckDay(Proposal plan, Response result)
    {
        if (result.Error != null || result.Cols == null || result.Cols.Length == 0 || result.Cols.Any(c => c.Error != null) ||
           result.Day != Day(plan.Start!.Value)) return "没能读全当天日历，请重试。";
        long begin = Stamp(plan.Start.Value), end = Stamp(plan.End!.Value);
        return result.Cols.SelectMany(c => c.Events).Any(i => i.Key != plan.Task.Event.Key && i.Start < end + 600 && i.End > begin - 600)
          ? "与飞书日程冲突，请留出 10 分钟。" : null;
    }
    void ShowIssue(StackPanel row, string message, bool scroll = true)
    {
        if (row.Tag is TextBlock old) row.Children.Remove(old);
        if (message.Length > 0)
        {
            var issue = Text(message, 13, "Orange"); row.Tag = issue; row.Children.Add(issue);
            if (scroll) issue.BringIntoView();
        }
    }
    void AddEditor(StackPanel row, Proposal plan)
    {
        var edit = new Button
        {
            Content = plan.Start == null ? "设置时间" : "改时间",
            Foreground = ColorOf("Accent"),
            Background = ColorOf("Paper"),
            HorizontalAlignment = HorizontalAlignment.Left,
            Padding = new(12, 3, 12, 3),
            FontSize = 13,
            Margin = new(0, 6, 0, 0)
        };
        row.Children.Add(edit);
        edit.Click += (_, _) => EditTime(plan);
    }
    internal void EditTime(Proposal plan)
    {
        double offset = ListView.VerticalOffset;
        var task = plan.Task;
        var initial = plan.Start ?? Now.Date.AddDays(1).AddHours(9);
        Heading.Text = "调整时间"; Undo.Visibility = Visibility.Collapsed;
        Range.TextTrimming = TextTrimming.CharacterEllipsis; Range.Margin = new(0, 0, 92, 0); Range.Text = task.Calendar; Count.Text = "北京时间";
        Rows.Children.Clear(); ListView.ScrollToTop();
        Rows.Children.Add(Text(task.Event.Title, 18, "Text", true));
        Rows.Children.Add(Text($"原定 {task.When:M 月 d 日 HH:mm} – {Local(task.Event.End):HH:mm}", 13, "Sub"));
        var panel = new StackPanel { Margin = new(16, 12, 16, 16) };
        Rows.Children.Add(new Border { Child = panel, Background = ColorOf("Soft"), CornerRadius = new(14), Margin = new(0, 14, 0, 0) });
        var date = new DatePicker
        {
            DisplayDateStart = Now.Date,
            DisplayDateEnd = new DateTime(2099, 12, 31),
            SelectedDate = initial.Date < Now.Date ? Now.Date : initial.Date,
            Language = System.Windows.Markup.XmlLanguage.GetLanguage("zh-CN"),
            FontSize = 16,
            Padding = new(6),
            Margin = new(0, 4, 0, 12),
            Background = ColorOf("Paper"),
            Foreground = Brushes.Black,
            BorderThickness = new(0)
        };
        panel.Children.Add(Text("日期", 13, "Sub")); panel.Children.Add(date);
        var time = new TextBox
        {
            Text = initial.ToString("HH:mm", CultureInfo.InvariantCulture),
            FontSize = 19,
            MaxLength = 5,
            Padding = new(10, 6, 10, 6),
            Background = ColorOf("Paper"),
            BorderThickness = new(0),
            CaretBrush = ColorOf("Accent"),
            Foreground = ColorOf("Text"),
            Margin = new(0, 4, 0, 8)
        };
        panel.Children.Add(Text("开始时间", 13, "Sub")); panel.Children.Add(time);
        var endLabel = Text("", 14, "Accent", true); panel.Children.Add(endLabel);
        var error = Text("", 14, "Orange"); Rows.Children.Add(error);
        Proposal? Candidate()
        {
            if (date.SelectedDate is not DateTime day || !DateTime.TryParseExact(time.Text.Trim().Replace('：', ':'), ["H:mm", "HH:mm", "HHmm"],
               CultureInfo.InvariantCulture, DateTimeStyles.None, out var clock)) return null;
            return plan with { Start = day.Date + clock.TimeOfDay, Reason = "手动调整" };
        }
        void Preview()
        {
            var next = Candidate(); error.Text = "";
            endLabel.Text = next == null ? "按 09:30 的格式输入时间" : $"结束 {next.End:HH:mm}   ·   保留原时长 {(task.Event.End - task.Event.Start) / 60} 分钟";
        }
        time.TextChanged += (_, _) => Preview(); date.SelectedDateChanged += (_, _) => Preview();
        date.DateValidationError += (_, e) => { e.ThrowException = false; date.SelectedDate = null; error.Text = "请选择有效日期。"; };
        Preview();
        void Return()
        {
            Results(false); ListView.ScrollToVerticalOffset(offset);
        }
        async void SaveTime()
        {
            var candidate = Candidate();
            if (candidate == null) { error.Text = "请选择日期并输入开始时间，例如 09:30。"; return; }
            var issue = ValidateSlot(candidate, plans, selected, Now);
            if (issue != null) { error.Text = issue; return; }
            panel.IsEnabled = Buttons.IsEnabled = false;
            RightAction.Content = "核对空档…";
            try
            {
                if (!demo)
                {
                    var live = await reader.Read(Day(candidate.Start!.Value));
                    issue = CheckDay(candidate, live);
                    if (issue != null) { error.Text = issue; return; }
                }
                SaveEdited(plan, candidate); Return();
            }
            catch (ReviewError ex) { error.Text = ex.Message; }
            catch { error.Text = "没能核对空档，请重试。"; }
            finally
            {
                panel.IsEnabled = Buttons.IsEnabled = true;
                if (Heading.Text == "调整时间") RightAction.Content = "保存时间";
            }
        }
        Actions("取消", Return, "保存时间", SaveTime);
        time.KeyDown += (_, e) => { if (e.Key == Key.Enter && Buttons.IsEnabled) { e.Handled = true; SaveTime(); } };
        time.Focus(); time.SelectAll();
    }
}

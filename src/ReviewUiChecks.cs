using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
namespace CalSorted;

public partial class Board
{
    static void ReviewUiCheck()
    {
        var host = new Board(true) { Opacity = 0, ShowInTaskbar = false, ShowActivated = false, Topmost = false };
        host.Show();
        var child = new ReviewWindow(host, false, true) { Owner = host, Opacity = 0, ShowActivated = false };
        host.review = child;
        child.Show();
        child.CheckReviewLifecycle();
        host.review = null;
        child.Close(); host.Close();
        Console.WriteLine("Review UI lifecycle passed");
    }
}
public partial class ReviewWindow
{
    internal void CheckReviewLifecycle()
    {
        if (!demo) throw new InvalidOperationException();
        void Check(bool ok, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            if (!ok) throw new Exception("Review state check failed at " + line);
        }
        Example(true);
        planning = true; Hide(); PlanningStep("排期", 3);
        Check(!IsVisible && board.IsEnabled && board.ReviewBadge.IsVisible);
        Show(); ExitReview(this, new());
        Check(!IsVisible && !stop.IsCancellationRequested && planning);
        Show(); Close(); Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
        Check(!IsVisible && !stop.IsCancellationRequested && planning);
        hasPlan = true;
        FinishPlanning(false);
        Check(IsVisible && board.ReviewCheck.IsVisible && !Running);
        var first = plans[0]; var second = plans[1];
        selected.Remove(second.Task.Id);
        EditTime(first);
        var panel = (StackPanel)Rows.Children.OfType<Border>().Single().Child;
        var date = panel.Children.OfType<DatePicker>().Single();
        var time = panel.Children.OfType<TextBox>().Single();
        var day = Now.Date.AddDays(1);
        while (day.DayOfWeek == DayOfWeek.Sunday) day = day.AddDays(1);
        date.SelectedDate = day;
        time.Text = "25:00"; right!();
        Check(plans[0] == first && Heading.Text == "调整时间");
        time.Text = "09:23"; right!();
        Check(plans[0].Start == day.AddHours(9).AddMinutes(23) && plans[0].End == day.AddHours(10).AddMinutes(8));
        Check(selected.Contains(first.Task.Id) && !selected.Contains(second.Task.Id));
        hasPlan = true; Dismiss(); Show();
        Check(!selected.Contains(second.Task.Id) && plans[0].Start!.Value.Minute == 23);
        EditTime(plans[0]); left!();
        Check(plans[0].Start!.Value.Minute == 23);
        hasPlan = false;
    }
}

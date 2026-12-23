using System.Windows;
using System.Windows.Media;
using System.ComponentModel;
namespace CalSorted;

public partial class Board
{
    ReviewWindow? review;
    bool ProtectReview(CancelEventArgs e)
    {
        if (review?.Running != true) return false;
        e.Cancel = true;
        review.Hide();
        WindowState = WindowState.Minimized;
        return true;
    }
    void ReviewPast(object sender, RoutedEventArgs e)
    {
        if (closing || saving || gesture != null || movingHeader != null) return;
        if (!demo && !Configured) { ConnectionSheet(); return; }
        if (review == null)
        {
            review = new ReviewWindow(this, opt.Dark, demo) { Owner = this, Topmost = Topmost };
            review.Closed += (_, _) =>
            {
                review = null;
                if (!demo && PlanStore.Local.Exists) ScheduleStatus("查看未同步的安排", 4); else ReviewBadge.Visibility = Visibility.Collapsed;
                LayoutBoard();
                if (!demo && !closing) { Render(); Request(); }
            };
        }
        review.Topmost = Topmost;
        review.Show();
        review.Activate();
    }
    internal void ScheduleStatus(string label, int step, bool alert = false)
    {
        ReviewBadge.Visibility = step == 0 && !alert ? Visibility.Collapsed : Visibility.Visible;
        ReviewBadge.ToolTip = label;
        System.Windows.Automation.AutomationProperties.SetName(ReviewBadge, label);
        bool ready = step == 4;
        var color = B(alert ? "#E88317" : ready ? "#18AE71" : "#288BFA");
        ReviewArc.Stroke = ReviewCheck.Stroke = ReviewAlert.Foreground = color;
        ReviewCheck.Visibility = ready ? Visibility.Visible : Visibility.Collapsed;
        ReviewAlert.Visibility = alert ? Visibility.Visible : Visibility.Collapsed;
        ReviewArc.Data = Geometry.Parse(step switch
        {
            1 => "M11,2 A9,9 0 0 1 20,11",
            2 => "M11,2 A9,9 0 0 1 11,20",
            3 => "M11,2 A9,9 0 1 1 2,11",
            _ => "M11,2 A9,9 0 1 1 11,20 A9,9 0 1 1 11,2"
        });
        LayoutBoard();
    }
    internal void ShowPlan()
    {
        if (closing || review == null || review.IsVisible || WindowState == WindowState.Minimized ||
           saving || gesture != null || movingHeader != null || Shade.Visibility == Visibility.Visible) return;
        review.Topmost = Topmost;
        review.ShowActivated = false;
        review.Show();
        review.ShowActivated = true;
    }
    internal bool CanReviewWrite => !saving && gesture == null && movingHeader == null && !closing;
    internal void ReviewWrite(bool busy)
    {
        MainPane.IsEnabled = !busy;
        if (busy) timer.Stop(); else if (!demo && !closing) timer.Start();
        if (!busy && !closing && !demo) { Render(); Request(); }
    }
}

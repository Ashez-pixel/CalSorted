using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Text;
namespace CalSorted;

public partial class Board
{
    static void PlanTest(string phase, Guid id)
    {
        var folder = Path.Combine(Path.GetTempPath(), "ReviewCheck-" + id.ToString("N"));
        var storage = new PlanStore(folder);
        var child = new ReviewWindow(new Board(true), false, true);
        child.ExercisePlan(storage, phase);
        Console.WriteLine("Plan test passed: " + phase);
    }
}
public partial class ReviewWindow
{
    internal void ExercisePlan(PlanStore storage, string phase)
    {
        if (!demo) throw new InvalidOperationException();
        void Assert(bool ok, [System.Runtime.CompilerServices.CallerLineNumber] int line = 0)
        {
            if (!ok) throw new Exception("Plan check failed: " + line);
        }
        store = storage;
        if (phase == "save")
        {
            Assert(!storage.Exists);
            Example(true);
            Assert(storage.Exists && storage.Read().Length == 5);
            var cb = ((DockPanel)cards[plans[1].Task.Id].Children[0]).Children.OfType<CheckBox>().Single();
            cb.IsChecked = false; cb.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            EditTime(plans[0]);
            var panel = (StackPanel)Rows.Children.OfType<Border>().Single().Child;
            var date = panel.Children.OfType<DatePicker>().Single();
            date.SelectedDate = new DateTime(2099, 1, 5);
            panel.Children.OfType<TextBox>().Single().Text = "09:23"; right!();
            Assert(plans[0].Start == new DateTime(2099, 1, 5, 9, 23, 0));
            plans.Reverse(); Assert(Checkpoint());
            Assert(!Encoding.UTF8.GetString(File.ReadAllBytes(storage.FileName)).Contains(plans[0].Task.Event.Title));
            File.WriteAllText(storage.FileName + ".tmp", "incomplete");
        }
        else if (phase == "restore")
        {
            Assert(RestorePlan() && restored && plans.Count == 3 && picks.Count == 5);
            Assert(plans[0].Start == null); plans.Reverse();
            Assert(plans[0].Reason == "手动调整" && plans[0].Start == new DateTime(2099, 1, 5, 9, 23, 0));
            Assert(plans[0].End == new DateTime(2099, 1, 5, 10, 8, 0));
            Assert(selected.SetEquals([plans[0].Task.Id]) && plans[1].Life && plans[2].Start == null);
            Assert(picks.Count(p => p.Done) == 2 && !planning && !writing);
            Assert(Checkpoint([plans[0].Task.Id]));
        }
        else if (phase == "partial")
        {
            Assert(RestorePlan() && plans.Count == 2 && selected.Count == 0 && picks.Count == 4);
            Assert(Checkpoint(picks.Select(t => t.Id).ToHashSet()));
            Assert(!storage.Exists);
        }
        else throw new ArgumentException();
    }
}
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
namespace CalSorted;
public partial class Board
{
    string ink => opt.Dark ? "#F3F3F7" : "#1B1B20";
    SolidColorBrush Soft => B(opt.Dark ? "#303036" : "#F3F3F6");
    static readonly (string dot, string tint, string ink)[] nights = [
    ("#369CFF","#142F4D","#94CCFF"),("#C68BFF","#39274F","#DFBCFF"),("#FFAB36","#442F1C","#FFD08B"),
 ("#37CD89","#123B30","#83E7B8"),("#FF6484","#4A2332","#FFAEC3"),("#8D8AFF","#2C2B52","#C6C5FF"),("#27C7DE","#143940","#91EAF5")];
    void ApplyTheme()
    {
        bool dark = opt.Dark;
        Resources["Text"] = B(ink); Resources["Paper"] = B(dark ? "#19191D" : "#FFFFFF");
        Resources["Soft"] = Soft; Resources["Sub"] = B(muted); Resources["Red"] = B(red);
        Resources["Edge"] = B(dark ? "#505059" : "#CECED5"); Resources["Thumb"] = B(dark ? "#606069" : "#C7C7CD");
        Resources["Hover"] = B(dark ? "#18FFFFFF" : "#10000000"); Resources["Press"] = B(dark ? "#30FFFFFF" : "#20000000");
        Surface.Background = (Brush)Resources["Paper"]; Shade.Background = B(dark ? "#90000000" : "#350F1020");
        ThemeButton.Content = dark ? "\uE706" : "\uE708";
        ThemeButton.ToolTip = (dark ? "切换浅色" : "切换深色") + "  Ctrl+D"; PinColor();
    }
    void ToggleTheme(object s, RoutedEventArgs e) { opt.Dark = !opt.Dark; ApplyTheme(); Render(); Save(); }
    void Month(DateTime d)
    {
        ShowSheet("选择日期");
        var start = new DateTime(d.Year, d.Month, 1);
        var nav = new DockPanel { Margin = new(0, 0, 0, 10) };
        foreach (var n in new[] { -12, -1, 12, 1 })
        {
            var target = start.AddMonths(n);
            var b = new Button { Content = n switch { -12 => "«", -1 => "‹", 1 => "›", _ => "»" }, FontSize = 19, Padding = new(6, 0, 6, 0), ToolTip = target.ToString("yyyy年M月"), IsEnabled = target.Year >= 1971 && target.Year < 2100 };
            b.Click += (_, _) => Month(target); DockPanel.SetDock(b, n < 0 ? Dock.Left : Dock.Right); nav.Children.Add(b);
        }
        var h = T(start.ToString("yyyy 年 M 月"), 15, ink, true); h.HorizontalAlignment = HorizontalAlignment.Center; nav.Children.Add(h); Sheet.Children.Add(nav);
        var grid = new UniformGrid { Columns = 7 };
        foreach (char c in "一二三四五六日") { var v = T(c.ToString(), 13, muted); v.HorizontalAlignment = HorizontalAlignment.Center; grid.Children.Add(v); }
        for (int j = 0; j < ((int)start.DayOfWeek + 6) % 7; j++) grid.Children.Add(new Border());
        for (int j = 0; j < DateTime.DaysInMonth(d.Year, d.Month); j++)
        {
            var day = start.AddDays(j);
            var b = new Button { Content = day.Day, Margin = new(1, 3, 1, 0), Padding = new(3, 3, 3, 3), Background = day == date ? B("#DF3136") : Brushes.Transparent, Foreground = day == date ? Brushes.White : B(day == Now.Date ? red : ink) };
            b.Click += (_, _) => SelectDate(day); grid.Children.Add(b);
        }
        Sheet.Children.Add(grid);
    }
}

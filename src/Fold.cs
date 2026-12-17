using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
namespace CalSorted;

public partial class Board
{
    static double[] Widths(double available, bool[] mini)
    {
        int n = mini.Count(b => !b);
        double space = available - 34 * (mini.Length - n);
        int fit = Math.Max(1, Math.Min(n, (int)(space / 125)));
        double wide = Math.Max(125, Math.Floor(space / fit));
        return mini.Select(b => b ? 34d : wide).ToArray();
    }
    void ToggleLane(string key)
    {
        if (!opt.Folded.Add(key)) opt.Folded.Remove(key);
        Save(); Render(); RevealLane(key);
    }
    void RevealLane(string key)
    {
        var selected = Columns.Children.Cast<StackPanel>().FirstOrDefault(v => key.Equals(v.Tag));
        if (selected == null || xEdges.Length <= Columns.Children.Count) return;
        int j = Columns.Children.IndexOf(selected);
        double x = HScroll.HorizontalOffset;
        if (xEdges[j] < x) x = xEdges[j];
        else if (xEdges[j + 1] > x + HScroll.ViewportWidth) x = xEdges[j + 1] - HScroll.ViewportWidth;
        HScroll.ScrollToHorizontalOffset(Math.Max(0, x));
    }
    static string ShortName(string name)
    {
        var chars = System.Globalization.StringInfo.GetTextElementEnumerator(name);
        var result = "";
        for (int n = 0; n < 2 && chars.MoveNext();)
        {
            var text = chars.GetTextElement();
            if (string.IsNullOrWhiteSpace(text)) continue;
            result += text; n++;
        }
        return result == "" ? "›" : result;
    }
    (int complete, int todo) LaneCounts(Lane lane)
    {
        var complete = lane.Events.Count(Done);
        return (complete, lane.Events.Length - complete);
    }
    FrameworkElement CountBadge(int complete, int todo, bool compact, bool invalid)
    {
        var group = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var green = opt.Dark ? "#52DB89" : "#137C43";
        var orange = opt.Dark ? "#FFAC43" : "#AA5000";
        void AddNumber(int n, bool done)
        {
            if (n <= 0) return;
            if (group.Children.Count > 0) group.Children.Add(new Border { Width = compact ? 3 : 7 });
            var color = done ? green : orange;
            if (done)
            {
                var symbol = T("✓", compact ? 10 : 13, color, true);
                symbol.FontFamily = new FontFamily("Segoe UI Symbol");
                symbol.Margin = new(0, 0, compact ? 0 : 2, 0);
                group.Children.Add(symbol);
            }
            else
            {
                double size = compact ? 4 : 6;
                group.Children.Add(new Border { Background = B(color), Width = size, Height = size, CornerRadius = new(size / 2), VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 1, compact ? 2 : 3, 0) });
            }
            group.Children.Add(T(n.ToString(), compact ? 11 : 13, color, true));
        }
        if (invalid) group.Children.Add(T(compact ? "!" : "未同步", 12, red, true));
        else if (complete + todo == 0) group.Children.Add(T("–", 12, muted));
        else { AddNumber(complete, true); AddNumber(todo, false); }
        return new Viewbox
        {
            Child = group,
            Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.DownOnly,
            MaxWidth = compact ? 30 : 70,
            Height = compact ? 16 : 20,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center
        };
    }
    DockPanel LaneHeader(Lane lane, (string dot, string tint, string ink) p, bool compact)
    {
        var head = new DockPanel { Margin = compact ? new Thickness(2, 0, 2, 5) : new Thickness(6, 0, 5, 5), MinHeight = 23, Cursor = Cursors.Hand, Background = Brushes.Transparent, Focusable = true };
        var (complete, todo) = LaneCounts(lane);
        bool invalid = lane.Error != null || markError || failure != null;
        var count = CountBadge(complete, todo, compact, invalid);
        string summary = invalid ? (markError ? "完成状态读取失败" : Error(lane.Error ?? failure)) : ($"已完成 {complete} 项  ·  待办 {todo} 项" + (todo > 0 ? "（含进行中和待确认）" : ""));
        head.ToolTip = "「" + lane.Name + "」  " + summary + "\n点击" + (compact ? "展开" : "折叠") + " · 左右拖动调整顺序";
        System.Windows.Automation.AutomationProperties.SetName(head, lane.Name + " " + summary);
        ToolTipService.SetInitialShowDelay(head, 180);
        BindHeader(head, lane, p.dot);
        head.KeyDown += (_, e) => { if (e.Key == Key.Enter || e.Key == Key.Space) { e.Handled = true; ToggleLane(lane.Key); } };
        if (compact)
        {
            var glyph = T(ShortName(lane.Name), 12, lane.Error == null ? p.ink : red, true);
            var label = new Viewbox { Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Child = glyph };
            var column = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            column.Children.Add(new Border { Background = B(p.tint), CornerRadius = new(8), Width = 30, Height = 22, Padding = new(2, 1, 2, 1), Child = label });
            column.Children.Add(count); head.Children.Add(column);
        }
        else
        {
            head.Children.Add(new Border { Background = B(p.dot), Width = 9, Height = 9, CornerRadius = new(5), Margin = new(0, 1, 6, 0) });
            var arrow = T("‹", 16, muted, true); arrow.Margin = new(5, 0, 2, 1); DockPanel.SetDock(arrow, Dock.Right); head.Children.Add(arrow);
            DockPanel.SetDock(count, Dock.Right); count.Margin = new(4, 0, 0, 0); head.Children.Add(count);
            var name = T(lane.Name, 15, ink, true); name.TextWrapping = TextWrapping.Wrap; name.LineHeight = 19; name.MaxHeight = 76; head.Children.Add(name);
        }
        head.MouseEnter += (_, _) => head.Opacity = .7; head.MouseLeave += (_, _) => head.Opacity = 1;
        return head;
    }
    Border Stripe(Item item, Lane lane, (string dot, string tint, string ink) p, double h)
    {
        var done = Done(item); var pending = Pending(item);
        var box = new Border { Tag = item, Height = h, Cursor = Cursors.Hand, ClipToBounds = true, Focusable = true, CornerRadius = new(7), Background = B(p.tint) };
        var layers = new Grid(); box.Child = layers;
        var swatch = new Border { Background = B(p.dot), Width = done ? 4 : 7, Opacity = done ? .68 : 1, HorizontalAlignment = done ? HorizontalAlignment.Left : HorizontalAlignment.Center, CornerRadius = new(4), Margin = new(2, 3, 2, 3) };
        layers.Children.Add(swatch);
        if (done)
        {
            var check = T("✓", 14, p.ink, true); check.FontFamily = new FontFamily("Segoe UI Symbol"); check.HorizontalAlignment = HorizontalAlignment.Center; check.Margin = new(4, 0, 0, 0);
            layers.Children.Add(check);
            box.SizeChanged += (_, _) => { var narrow = box.ActualWidth < 20; check.FontSize = narrow ? 10 : 14; check.Margin = new(narrow ? 0 : 4, 0, 0, 0); swatch.Width = narrow ? 2 : 4; swatch.Margin = new(narrow ? 0 : 2, 3, 2, 3); };
        }
        var panel = new StackPanel { MaxWidth = 245, Margin = new(5, 3, 5, 3) };
        var heading = T(lane.Name, 12, p.ink, true); heading.TextWrapping = TextWrapping.Wrap;
        panel.Children.Add(heading);
        var title = T(item.Title, 15, ink, true); title.TextWrapping = TextWrapping.Wrap; title.Margin = new(0, 4, 0, 2);
        if (done) title.TextDecorations = TextDecorations.Strikethrough;
        panel.Children.Add(title);
        panel.Children.Add(T(Time(item) + (done ? "   ✓ 已完成" : pending ? "   待确认" : IsNow(item) ? "   进行中" : ""), 13, p.ink));
        if (item.Place != "" || item.Online) { var place = T(item.Place != "" ? item.Place : "线上会议", 12, muted); place.TextWrapping = TextWrapping.Wrap; panel.Children.Add(place); }
        var tip = new ToolTip { Content = panel, Placement = System.Windows.Controls.Primitives.PlacementMode.Right, Background = (Brush)Resources["Paper"], BorderBrush = B(p.dot) };
        box.ToolTip = tip; ToolTipService.SetInitialShowDelay(box, 110); ToolTipService.SetShowDuration(box, 30000);
        box.MouseEnter += (_, _) => box.Opacity = .8; box.MouseLeave += (_, _) => box.Opacity = 1;
        if (item.AllDay) box.MouseLeftButtonUp += (_, e) => { e.Handled = true; Details(item, lane, p.ink); };
        else BindDrag(box, item, lane, p);
        box.KeyDown += (_, e) => { if (e.Key == Key.Enter) Details(item, lane, p.ink); };
        RightClick(box, item, lane); return box;
    }
}

using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Jamm.Core.Workshop;
using Path = Avalonia.Controls.Shapes.Path;

namespace Jamm.Gui.Workshop;

/// <summary>The behavior of a fish as a board of states. Every rule has its own dot that can be dragged to another state.</summary>
internal sealed class WorkshopBoard : Border
{
    private const double NodeWidth = 236;
    private readonly Canvas world = new() { RenderTransformOrigin = RelativePoint.TopLeft };
    private readonly Canvas wires = new() { IsHitTestVisible = false };
    private readonly List<Border> nodes = [];
    private readonly List<List<Control>> rows = [];
    private WorkshopDesign design = WorkshopDesign.Fresh("fish");
    private int chosen, openRule = -1, live;
    private double panX, panY, zoom = 1;
    private bool fitNext = true, tidyNext, revealNext;
    private (int State, int Rule, Point At)? loose;

    public WorkshopBoard()
    {
        Classes.Add("board"); ClipToBounds = true; MinHeight = 140; world.Children.Add(wires); Focusable = false;
        var tools = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Margin = new(10) };
        tools.Children.Add(Tool("−", "Zoom out", () => ZoomBy(1 / 1.2, Middle))); tools.Children.Add(Tool("+", "Zoom in", () => ZoomBy(1.2, Middle)));
        tools.Children.Add(Tool("Tidy up", "Tidy up", () => { Tidy(); Fit(); Place(); Changed?.Invoke(); }));
        Child = new Panel { Children = { world, tools } };
        PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed || e.Handled) return;
            var from = e.GetPosition(this); double x = panX, y = panY;
            Drag(this, e, p => { panX = x + p.X - from.X; panY = y + p.Y - from.Y; Place(); }, _ => { });
        };
        PointerWheelChanged += (_, e) => { ZoomBy(Math.Exp(e.Delta.Y * .15), e.GetPosition(this)); e.Handled = true; };
        LayoutUpdated += (_, _) =>
        {
            if (Bounds.Width < 1 || nodes.Count == 0 || nodes[0].Bounds.Height < 1) return;
            if (tidyNext) { tidyNext = false; Tidy(); fitNext = true; }
            if (fitNext) { fitNext = false; Fit(); } else if (revealNext) Reveal();
            revealNext = false;
            Place();
        };
        SizeChanged += (_, _) => fitNext = true;
    }
    /// <summary>Raised after every change.</summary>
    public event Action? Changed;
    /// <summary>Raised with a short message for the player.</summary>
    public event Action<string>? Say;
    private Point Middle => new(Bounds.Width / 2, Bounds.Height / 2);
    private List<WorkshopState> Brain => design.Brain!;
    private static WorkshopCatalog Catalog => WorkshopCatalog.Current;

    private static Button Tool(string text, string name, Action click) { var b = new Button { Content = text }; AutomationProperties.SetName(b, name); b.Click += (_, _) => click(); return b; }
    private static Button Quiet(string text, Action click, bool danger = false) { var b = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Left }; b.Classes.Add("quiet"); if (danger) b.Classes.Add("danger"); b.Click += (_, _) => click(); return b; }
    private static string Text(WorkshopRule rule) { var when = Catalog.Whens[rule.When]; return when.Min is null ? when.Label : FormattableString.Invariant($"{when.Label} {rule.N} {when.Unit}"); }

    /// <summary>Shows a design.</summary>
    public void Show(WorkshopDesign value, bool tidy = false) { design = value; chosen = 0; openRule = -1; fitNext = true; tidyNext = tidy; Build(); }
    /// <summary>Marks the state the fish is in.</summary>
    public void Live(int state) { live = state; for (int i = 0; i < nodes.Count; i++) nodes[i].Classes.Set("live", i == state); }
    /// <summary>Adds a state below the others.</summary>
    public void AddState()
    {
        if (!Room()) return;
        chosen = New(Brain.Max(s => s.X), Brain.Select((s, i) => s.Y + NodeHeight(i)).Max() + 36); openRule = -1; fitNext = true; Update();
    }
    private bool Room() { if (Brain.Count < WorkshopDesign.MaxStates) return true; Say?.Invoke("Eight states are the limit."); return false; }
    private int New(double x, double y, string act = "wander") { Brain.Add(new() { Act = act, X = Math.Round(x), Y = Math.Round(y) }); return Brain.Count - 1; }
    private void Update() { Build(); Changed?.Invoke(); }
    private double NodeHeight(int i) => i < nodes.Count && nodes[i].Bounds.Height > 1 ? nodes[i].Bounds.Height : 150;

    private void AddRule(int i)
    {
        var state = Brain[i]; if (state.Rules.Count >= WorkshopDesign.MaxRules) { Say?.Invoke("Five rules per state are the limit."); return; }
        int to = Brain.Count > 1 ? (i + 1) % Brain.Count : New(state.X + NodeWidth + 96, state.Y + 20, state.Act == "flee" ? "rest" : "flee");
        string when = new[] { "near", "time", "far", "chance" }.FirstOrDefault(w => state.Rules.All(r => r.When != w)) ?? "time";
        state.Rules.Add(new() { When = when, N = Catalog.Whens[when].Def ?? 0, To = to }); chosen = i; openRule = state.Rules.Count - 1; Update();
    }
    private void RemoveState(int i)
    {
        Brain.RemoveAt(i);
        foreach (var state in Brain) { state.Rules.RemoveAll(r => r.To == i); foreach (var rule in state.Rules) if (rule.To > i) rule.To--; }
        chosen = 0; openRule = -1; live = 0; Update();
    }

    private void Build()
    {
        chosen = Math.Min(chosen, Brain.Count - 1); world.Children.Clear(); world.Children.Add(wires); nodes.Clear(); rows.Clear(); revealNext = true;
        var reached = new List<int> { 0 }; for (int i = 0; i < reached.Count; i++) foreach (var rule in Brain[reached[i]].Rules) if (!reached.Contains(rule.To)) reached.Add(rule.To);
        for (int i = 0; i < Brain.Count; i++) { rows.Add([]); var node = Node(i, reached.Contains(i)); nodes.Add(node); world.Children.Add(node); }
        Live(Math.Min(live, Brain.Count - 1));
    }
    private Border Node(int i, bool reached)
    {
        var state = Brain[i]; var act = Catalog.Acts[state.Act]; bool on = i == chosen; var hue = Brush.Parse(act.Hue);
        var list = new StackPanel { Spacing = 5 };
        var node = new Border { Width = NodeWidth, Child = list, Opacity = reached || on ? 1 : .7, ZIndex = on ? 1 : 0 }; node.Classes.Add("state"); node.Classes.Set("on", on);
        var head = new Grid { ColumnDefinitions = new("Auto,*,Auto"), ColumnSpacing = 8, Background = Brushes.Transparent, Cursor = new(StandardCursorType.SizeAll) };
        head.Children.Add(new Border { Width = 28, Height = 28, CornerRadius = new(8), Background = hue, Child = new Path { Data = Geometry.Parse(act.Icon), Stroke = Brush.Parse("#06122a"), StrokeThickness = 2, StrokeLineCap = PenLineCap.Round, StrokeJoin = PenLineJoin.Round, Width = 18, Height = 18 } });
        Control title;
        if (on)
        {
            var keys = Catalog.Acts.Keys.ToArray(); var box = new ComboBox { ItemsSource = Catalog.Acts.Values.Select(a => a.Label).ToArray(), SelectedIndex = Array.IndexOf(keys, state.Act), HorizontalAlignment = HorizontalAlignment.Stretch };
            AutomationProperties.SetName(box, "What the fish does"); box.SelectionChanged += (_, _) => { if (box.SelectedIndex < 0) return; state.Act = keys[box.SelectedIndex]; Later(); }; title = box;
        }
        else { var name = new Button { Content = new TextBlock { Text = act.Label, FontWeight = FontWeight.Bold, TextWrapping = TextWrapping.Wrap }, HorizontalAlignment = HorizontalAlignment.Stretch }; name.Classes.Add("quiet"); AutomationProperties.SetName(name, act.Label); name.Click += (_, _) => { chosen = i; openRule = -1; Build(); }; title = name; }
        Grid.SetColumn(title, 1); head.Children.Add(title);
        string? badge = !reached ? "No way here" : i == 0 ? "Start" : !on && state.Light != "normal" ? Catalog.Lights[state.Light] : null;
        if (badge is not null) { var tag = new Border { Child = new TextBlock { Text = badge, FontSize = 11, FontWeight = FontWeight.Bold }, VerticalAlignment = VerticalAlignment.Center }; tag.Classes.Add("tag"); Grid.SetColumn(tag, 2); head.Children.Add(tag); }
        head.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
            var from = World(e.GetPosition(this)); double x = state.X, y = state.Y; bool moved = false;
            Drag(head, e, p => { var at = World(p); if (!moved && Math.Abs(at.X - from.X) + Math.Abs(at.Y - from.Y) < 5) return; moved = true; state.X = Math.Round(x + at.X - from.X); state.Y = Math.Round(y + at.Y - from.Y); Place(); },
                _ => { if (moved) Changed?.Invoke(); else if (chosen != i) { chosen = i; openRule = -1; Build(); } });
        };
        list.Children.Add(head);
        for (int j = 0; j < state.Rules.Count; j++) list.Children.Add(Rule(i, j, hue, on && openRule == j));
        list.Children.Add(Quiet("+ Rule", () => AddRule(i)));
        if (on)
        {
            list.Children.Add(WorkshopView.Choices("Light", Catalog.Lights, state.Light, v => { state.Light = v; Changed?.Invoke(); }));
            if (Brain.Count > 1 && i > 0) list.Children.Add(Quiet("Delete state", () => RemoveState(i), true));
        }
        return node;
    }
    private StackPanel Rule(int i, int j, IBrush hue, bool open)
    {
        var state = Brain[i]; var rule = state.Rules[j]; var box = new StackPanel { Spacing = 6 };
        var text = new TextBlock { Text = Text(rule), TextWrapping = TextWrapping.Wrap };
        var row = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left }; row.Classes.Add("rule"); row.Classes.Set("on", open);
        AutomationProperties.SetName(row, $"{Text(rule)}, then {Catalog.Acts[Brain[rule.To].Act].Label}"); row.Click += (_, _) => { chosen = i; openRule = open ? -1 : j; Build(); };
        var dot = new Ellipse { Width = 16, Height = 16, Fill = hue, Stroke = Brush.Parse("#06122a"), StrokeThickness = 3, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, -17, 0), Cursor = new(StandardCursorType.Cross) };
        ToolTip.SetTip(dot, "Drag to another state");
        dot.PointerPressed += (_, e) =>
        {
            if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
            bool moved = false; var from = e.GetPosition(this);
            Drag(dot, e, p =>
            {
                if (!moved && Math.Abs(p.X - from.X) + Math.Abs(p.Y - from.Y) < 6) return;
                moved = true; loose = (i, j, World(p)); int over = Over(World(p), i); for (int z = 0; z < nodes.Count; z++) nodes[z].Classes.Set("target", z == over); Place();
            }, p =>
            {
                loose = null; if (!moved) return; if (p is not { } end) { Build(); return; }
                var at = World(end); int over = Over(at, i);
                if (over >= 0) rule.To = over; else if (Room()) { rule.To = New(at.X, at.Y - 27); chosen = rule.To; openRule = -1; }
                Update();
            });
        };
        var line = new Grid { Children = { row, dot } }; rows[i].Add(line); box.Children.Add(line);
        if (!open) return box;
        var keys = Catalog.Whens.Keys.ToArray(); var when = Catalog.Whens[rule.When];
        var pick = new ComboBox { ItemsSource = Catalog.Whens.Values.Select(w => w.Min is null ? w.Label : w.Label + " …").ToArray(), SelectedIndex = Array.IndexOf(keys, rule.When), HorizontalAlignment = HorizontalAlignment.Stretch }; AutomationProperties.SetName(pick, "When");
        pick.SelectionChanged += (_, _) => { if (pick.SelectedIndex < 0) return; rule.When = keys[pick.SelectedIndex]; rule.N = Catalog.Whens[rule.When].Def ?? 0; Later(); };
        var field = new StackPanel { Spacing = 6, Margin = new(8, 0) }; field.Children.Add(pick);
        if (when.Min is { } min) field.Children.Add(WorkshopView.Slider(when.Unit == "s" ? "Time" : "Distance", min, when.Max!.Value, when.Step!.Value, rule.N, v => FormattableString.Invariant($"{v} {when.Unit}"), v => { rule.N = v; text.Text = Text(rule); Changed?.Invoke(); }));
        var others = Enumerable.Range(0, Brain.Count).Where(z => z != i).ToArray();
        var to = new ComboBox { ItemsSource = others.Select(z => $"{z + 1}. {Catalog.Acts[Brain[z].Act].Label}").ToArray(), SelectedIndex = Array.IndexOf(others, rule.To), HorizontalAlignment = HorizontalAlignment.Stretch }; AutomationProperties.SetName(to, "Then go to");
        to.SelectionChanged += (_, _) => { if (to.SelectedIndex < 0) return; rule.To = others[to.SelectedIndex]; Later(); };
        field.Children.Add(new TextBlock { Text = "Then go to", FontWeight = FontWeight.SemiBold }); field.Children.Add(to); field.Children.Add(Quiet("Delete rule", () => { state.Rules.RemoveAt(j); openRule = -1; Update(); }, true));
        box.Children.Add(field); return box;
    }
    // The list of an open box must close before its control goes away.
    private void Later() => Dispatcher.UIThread.Post(Update);

    private Point World(Point p) => new((p.X - panX) / zoom, (p.Y - panY) / zoom);
    private int Over(Point p, int not) { for (int i = 0; i < Brain.Count; i++) if (i != not && p.X > Brain[i].X - 24 && p.X < Brain[i].X + NodeWidth + 12 && p.Y > Brain[i].Y - 12 && p.Y < Brain[i].Y + NodeHeight(i) + 12) return i; return -1; }
    private void ZoomBy(double factor, Point at) { double z = Math.Clamp(zoom * factor, .4, 1.4); panX = at.X - (at.X - panX) * z / zoom; panY = at.Y - (at.Y - panY) * z / zoom; zoom = z; Place(); }
    private void Fit()
    {
        double left = Brain.Min(s => s.X) - 52, top = Brain.Min(s => s.Y) - 30, right = Brain.Max(s => s.X) + NodeWidth + 40, bottom = Brain.Select((s, i) => s.Y + NodeHeight(i)).Max() + 44;
        zoom = Math.Clamp(Math.Min(Bounds.Width / (right - left), Bounds.Height / (bottom - top)), .4, 1); panX = (Bounds.Width - (right - left) * zoom) / 2 - left * zoom; panY = (Bounds.Height - (bottom - top) * zoom) / 2 - top * zoom;
    }
    // Moves the board just enough to show the whole open state.
    private void Reveal()
    {
        double left = Brain[chosen].X * zoom + panX, top = Brain[chosen].Y * zoom + panY, right = left + NodeWidth * zoom, bottom = top + NodeHeight(chosen) * zoom;
        if (bottom > Bounds.Height - 16) panY -= Math.Min(bottom - Bounds.Height + 16, top - 14); else if (top < 14) panY += 14 - top;
        if (right > Bounds.Width - 24) panX -= right - Bounds.Width + 24; else if (left < 20) panX += 20 - left;
    }
    // Columns by distance from the start, each column centered.
    private void Tidy()
    {
        var column = new int[Brain.Count]; Array.Fill(column, -1); column[0] = 0; var queue = new Queue<int>([0]);
        while (queue.TryDequeue(out int i)) foreach (var rule in Brain[i].Rules) if (column[rule.To] < 0) { column[rule.To] = column[i] + 1; queue.Enqueue(rule.To); }
        int last = column.Max() + 1; for (int i = 0; i < column.Length; i++) if (column[i] < 0) column[i] = last;
        foreach (var group in Enumerable.Range(0, Brain.Count).GroupBy(i => column[i]))
        {
            double y = -(group.Sum(i => NodeHeight(i) + 36) - 36) / 2;
            foreach (int i in group) { Brain[i].X = group.Key * (NodeWidth + 96); Brain[i].Y = Math.Round(y); y += NodeHeight(i) + 36; }
        }
    }
    private Point Plug(int i, int j)
    {
        var row = rows[i][j]; var at = row.TranslatePoint(new(0, row.Bounds.Height / 2), nodes[i]); return new(Brain[i].X + NodeWidth, Brain[i].Y + (at?.Y ?? 60));
    }
    private void Place()
    {
        if (nodes.Count != Brain.Count) return;
        var transform = new Matrix(zoom, 0, 0, zoom, panX, panY);
        if (world.RenderTransform is not MatrixTransform now || now.Matrix != transform) world.RenderTransform = new MatrixTransform(transform);
        for (int i = 0; i < nodes.Count; i++) { if (Canvas.GetLeft(nodes[i]) != Brain[i].X) Canvas.SetLeft(nodes[i], Brain[i].X); if (Canvas.GetTop(nodes[i]) != Brain[i].Y) Canvas.SetTop(nodes[i], Brain[i].Y); }
        var lines = new List<(string Data, string Color, double Opacity, bool Fill)>();
        for (int i = 0; i < Brain.Count; i++)
            for (int j = 0; j < Brain[i].Rules.Count && j < rows[i].Count; j++)
            {
                int to = Brain[i].Rules[j].To; var target = Brain[to]; var p = Plug(i, j); double tx = target.X - 9, ty = target.Y + 17 + i % 5 * 5, g = 24 + j * 9; Point[] way;
                if (tx - p.X > 34) { double m = Math.Clamp(p.X + g, p.X + 14, tx - 14); way = [p, new(m, p.Y), new(m, ty), new(tx, ty)]; }
                else { double low = Math.Max(target.Y + NodeHeight(to), Brain[i].Y + NodeHeight(i)) + 18 + j * 9 + i * 5; way = [p, new(p.X + g, p.Y), new(p.X + g, low), new(tx - g, low), new(tx - g, ty), new(tx, ty)]; }
                string hue = Catalog.Acts[Brain[i].Act].Hue; double o = i == chosen ? 1 : .6;
                lines.Add((Round(way), hue, o, false)); lines.Add((FormattableString.Invariant($"M{target.X - 12} {ty - 6}l10 6l-10 6z"), hue, o, true));
            }
        if (loose is { } drag) { var p = Plug(drag.State, drag.Rule); double dx = Math.Max(50, Math.Abs(drag.At.X - p.X) / 2); lines.Add((FormattableString.Invariant($"M{p.X} {p.Y}C{p.X + dx} {p.Y} {drag.At.X - dx} {drag.At.Y} {drag.At.X} {drag.At.Y}"), "#ffffff", 1, false)); }
        // Only touch what changed: this runs after every layout.
        string key = string.Join("|", lines); if (Equals(wires.Tag, key)) return; wires.Tag = key; wires.Children.Clear();
        foreach (var (data, color, opacity, fill) in lines) wires.Children.Add(new Path { Data = Geometry.Parse(data), Opacity = opacity, Fill = fill ? Brush.Parse(color) : null, Stroke = fill ? null : Brush.Parse(color), StrokeThickness = 2.5 });
    }
    private static string Round(Point[] p)
    {
        var s = new System.Text.StringBuilder(FormattableString.Invariant($"M{p[0].X} {p[0].Y}"));
        for (int i = 1; i < p.Length - 1; i++)
        {
            Point a = p[i - 1], m = p[i], b = p[i + 1]; double da = Math.Max(1, Math.Abs(m.X - a.X) + Math.Abs(m.Y - a.Y)), db = Math.Max(1, Math.Abs(b.X - m.X) + Math.Abs(b.Y - m.Y)), r = Math.Min(16, Math.Min(da / 2, db / 2));
            s.Append(FormattableString.Invariant($"L{m.X - (m.X - a.X) / da * r} {m.Y - (m.Y - a.Y) / da * r}Q{m.X} {m.Y} {m.X + (b.X - m.X) / db * r} {m.Y + (b.Y - m.Y) / db * r}"));
        }
        return s.Append(FormattableString.Invariant($"L{p[^1].X} {p[^1].Y}")).ToString();
    }
    private void Drag(InputElement source, PointerPressedEventArgs start, Action<Point> move, Action<Point?> done)
    {
        start.Pointer.Capture(source); start.Handled = true;
        void moved(object? s, PointerEventArgs e) => move(e.GetPosition(this));
        void released(object? s, PointerReleasedEventArgs e) { stop(); e.Pointer.Capture(null); done(e.GetPosition(this)); }
        void lost(object? s, PointerCaptureLostEventArgs e) { stop(); done(null); }
        void stop() { source.PointerMoved -= moved; source.PointerReleased -= released; source.PointerCaptureLost -= lost; }
        source.PointerMoved += moved; source.PointerReleased += released; source.PointerCaptureLost += lost;
    }
}

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Jamm.Core.Management;
using Jamm.Core.Workshop;
using Jamm.Gui.ViewModels;
using SkiaSharp;

namespace Jamm.Gui.Workshop;

/// <summary>The Create tab: build a fish, boat, rod or hat and add it to your mods.</summary>
public sealed class WorkshopView : UserControl
{
    private readonly Dictionary<string, WorkshopDesign> designs = [];
    private readonly WorkshopStage stage = new() { Height = 200 };
    private readonly WorkshopBoard board = new();
    private readonly TextBox name = new() { MaxLength = 40 }, about = new() { MaxLength = 160 };
    private readonly StackPanel aboutField;
    private readonly ContentControl kinds = new(), tabs = new(), sheet = new();
    private readonly TextBlock status = new() { TextWrapping = TextWrapping.Wrap };
    private readonly Button add = new() { Content = "Add to my mods", HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center };
    private readonly DispatcherTimer save;
    private readonly List<SkiaView> tiles = [];
    private string kind = "fish", tab = "look";
    private bool loading;

    /// <summary>Creates the editor. Designs are loaded once the tab is shown.</summary>
    public WorkshopView()
    {
        foreach (string k in WorkshopCatalog.Current.Kinds.Keys) designs[k] = WorkshopDesign.Fresh(k);
        save = new(TimeSpan.FromMilliseconds(400), DispatcherPriority.Background, (_, _) => Save()) { IsEnabled = false };
        aboutField = Field("Description", about); AutomationProperties.SetName(name, "Name"); AutomationProperties.SetName(about, "Description");
        name.TextChanged += (_, _) => { if (loading) return; Design.Name = name.Text ?? ""; Keep(); };
        about.TextChanged += (_, _) => { if (loading) return; Design.Text = about.Text ?? ""; Keep(); };
        add.Classes.Add("primary"); add.Click += async (_, _) => await AddAsync();
        var play = new Button { Content = "Pause" }; play.Click += (_, _) => { stage.Playing = !stage.Playing; play.Content = stage.Playing ? "Pause" : "Resume"; };
        var again = new Button { Content = "Start over" }; again.Click += (_, _) => { designs[kind] = WorkshopDesign.Fresh(kind); Choose(kind); Keep(); };
        var row = new Grid { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 8 }; row.Children.Add(play);
        var day = Choices("Time of day", new() { ["day"] = "Day", ["night"] = "Night" }, "day", v => stage.Night = v == "night"); Grid.SetColumn(day, 1); row.Children.Add(day);
        var form = new StackPanel { Spacing = 10, Margin = new(0, 0, 12, 0), Children = { new Border { CornerRadius = new(14), ClipToBounds = true, Child = stage }, row, Field("Name", name), aboutField } };
        var foot = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 8, RowDefinitions = new("Auto,Auto"), RowSpacing = 6, Children = { add, again, status } }; Grid.SetColumn(again, 1); Grid.SetRow(status, 1); Grid.SetColumnSpan(status, 2);
        var left = new Grid { RowDefinitions = new("Auto,*,Auto"), RowSpacing = 10, Children = { kinds, new ScrollViewer { Content = form }, foot } }; Grid.SetRow(left.Children[1], 1); Grid.SetRow(foot, 2);
        var right = new Border { Child = new Grid { RowDefinitions = new("Auto,*"), RowSpacing = 12, Children = { tabs, sheet } } }; right.Classes.Add("card"); Grid.SetRow(sheet, 1); Grid.SetColumn(right, 1);
        Content = new Grid { ColumnDefinitions = new("340,*"), ColumnSpacing = 16, Children = { left, right } };
        board.Changed += () => Keep(); board.Say += Say;
        stage.Moved += (_, _) => board.Live(stage.State);
        AttachedToVisualTree += (_, _) => Load(); DetachedFromVisualTree += (_, _) => { if (save.IsEnabled) Save(); };
        Choose(kind);
    }
    private MainViewModel? Model => DataContext as MainViewModel;
    internal WorkshopDesign Design => designs[kind];
    private static WorkshopCatalog Catalog => WorkshopCatalog.Current;

    /// <summary>Shows one kind of item.</summary>
    internal void Choose(string value)
    {
        kind = value; if (kind != "fish" && tab == "brain") tab = "look";
        loading = true; name.Text = Design.Name; about.Text = Design.Text; loading = false; aboutField.IsVisible = kind != "rod"; status.Text = "";
        kinds.Content = Choices("What do you want to make?", Catalog.Kinds.ToDictionary(k => k.Key, k => k.Value.Label), kind, Choose);
        stage.Show(Design); Open(tab);
    }
    /// <summary>Shows a page of the editor: look, stats or brain.</summary>
    internal void Open(string value)
    {
        var names = new Dictionary<string, string> { ["look"] = "Look", ["stats"] = "Stats" }; if (kind == "fish") names["brain"] = "Behavior";
        tab = value; tabs.Content = Choices("Step", names, tab, Open); tiles.Clear(); stage.ShowRules = tab == "brain";
        sheet.Content = tab switch { "brain" => Behavior(), "stats" => new ScrollViewer { Content = Stats() }, _ => new ScrollViewer { Content = Look() } };
        if (tab == "brain") { board.Show(Design); board.Live(stage.State); }
    }
    private void Say(string text) => status.Text = text;
    private void Keep(bool look = false) { if (look) { stage.Show(Design); foreach (var tile in tiles) tile.Redraw(); } save.Stop(); save.Start(); }

    private string? DesignFile => Model is { } vm ? Path.Combine(vm.WorkshopFolder, "designs.json") : null;
    private bool loaded;
    private void Load()
    {
        if (loaded || DesignFile is not { } file) return; loaded = true;
        try
        {
            if (File.Exists(file) && JsonNode.Parse(File.ReadAllText(file)) is JsonObject all)
                foreach (var (k, v) in all) if (designs.ContainsKey(k) && v is not null && WorkshopDesign.Parse(v.ToJsonString()) is { } d && d.Kind == k) designs[k] = d;
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException) { Say("Your last designs could not be loaded."); }
        Choose(kind);
    }
    private void Save()
    {
        save.Stop(); if (DesignFile is not { } file || !loaded) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!); var all = new JsonObject(); foreach (var (k, d) in designs) all[k] = JsonNode.Parse(d.ToJson());
            File.WriteAllText(file + ".new", all.ToJsonString()); File.Move(file + ".new", file, true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Say("Your design could not be saved: " + ex.Message); }
    }
    /// <summary>Writes the package and adds it to the library, or rebuilds it when it is already there.</summary>
    internal async Task AddAsync()
    {
        if (Model is not { } vm) return; if (!vm.CanEdit) { Say("Please wait until JAMM is done with the current step."); return; }
        var design = WorkshopDesign.Parse(Design.ToJson()); if (design is null) { Say("This design has a value that does not fit."); return; }
        add.IsEnabled = false; Say("Building your mod…");
        try
        {
            Save(); string? problem = await vm.AddWorkshopModAsync(WorkshopMod.Id(design), folder => WorkshopArt.Write(design, folder));
            Say(problem ?? $"{WorkshopMod.DisplayName(design)} is in your mods and switched on. Press Play to try it.");
        }
        finally { add.IsEnabled = true; }
    }

    private static StackPanel Field(string label, Control inner) => new() { Spacing = 5, Children = { new TextBlock { Text = label, FontWeight = FontWeight.SemiBold }, inner } };
    /// <summary>A row of buttons of which one is on.</summary>
    internal static UniformGrid Choices(string label, Dictionary<string, string> options, string value, Action<string> set)
    {
        var grid = new UniformGrid { Rows = 1 }; AutomationProperties.SetName(grid, label);
        foreach (var (key, text) in options)
        {
            var button = new Button { Content = text, HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Center, Margin = new(2, 0), Padding = new(6, 7) }; button.Classes.Add("pick"); button.Classes.Set("on", key == value);
            button.Click += (_, _) => { foreach (var other in grid.Children) other.Classes.Set("on", other == button); set(key); }; grid.Children.Add(button);
        }
        return grid;
    }
    /// <summary>A labelled slider that shows its value.</summary>
    internal static StackPanel Slider(string label, double min, double max, double step, double value, Func<double, string> show, Action<double> set)
    {
        var text = new TextBlock { Text = show(value), HorizontalAlignment = HorizontalAlignment.Right, Opacity = .8 };
        var slider = new Slider { Minimum = min, Maximum = max, TickFrequency = step, SmallChange = step, LargeChange = step, IsSnapToTickEnabled = true, Value = value }; AutomationProperties.SetName(slider, label);
        slider.ValueChanged += (_, e) => { double v = Math.Round(Math.Round((e.NewValue - min) / step) * step + min, 4); text.Text = show(v); set(v); };
        return new() { Children = { new Panel { Children = { new TextBlock { Text = label, FontWeight = FontWeight.SemiBold }, text } }, slider } };
    }
    private static Button Plain(string text, Action click) { var b = new Button { Content = text, Margin = new(0, 0, 8, 8) }; b.Click += (_, _) => click(); return b; }

    private StackPanel Look()
    {
        var k = Catalog.Kinds[kind]; var page = new StackPanel { Spacing = 14, Margin = new(0, 0, 14, 0) };
        var own = Plain(Design.Picture is null ? "Use my own picture" : "Remove my picture", async () => { if (Design.Picture is null) await PickAsync(); else { Design.Picture = null; Keep(true); Open("look"); } });
        if (Design.Picture is not null)
        {
            string side = kind switch { "fish" => "It should look to the left", "boat" => "The bow should point to the right", "rod" => "The tip should point to the right", _ => "It sits on the head with its lower edge" };
            page.Children.Add(new TextBlock { Text = $"Your picture is the {k.Label.ToLowerInvariant()} now. {side} and have a transparent background.", TextWrapping = TextWrapping.Wrap }); page.Children.Add(own); return page;
        }
        foreach (var (part, info) in k.Parts)
        {
            var row = new WrapPanel(); AutomationProperties.SetName(row, info.Label);
            foreach (var (option, label) in info.Options)
            {
                var view = new SkiaView { Width = 96, Height = 60 }; view.Draw = (c, w, h) => Tile(c, w, h, part, option); tiles.Add(view);
                var button = new Button { Content = new StackPanel { Spacing = 2, Children = { view, new TextBlock { Text = label, HorizontalAlignment = HorizontalAlignment.Center, FontSize = 12 } } }, Margin = new(0, 0, 8, 8), Padding = new(6) }; button.Classes.Add("tile"); button.Classes.Set("on", Design.Parts[part] == option); AutomationProperties.SetName(button, $"{info.Label}: {label}");
                button.Click += (_, _) => { Design.Parts[part] = option; foreach (var other in row.Children) other.Classes.Set("on", other == button); Keep(true); }; row.Children.Add(button);
            }
            page.Children.Add(Field(info.Label, row));
        }
        page.Children.Add(Colors(k.A, () => Design.A, v => Design.A = v)); page.Children.Add(Colors(k.B, () => Design.B, v => Design.B = v));
        page.Children.Add(new WrapPanel { Children = { Plain("Surprise me", () =>
        {
            foreach (var (part, info) in k.Parts) Design.Parts[part] = info.Options.Keys.ElementAt(Random.Shared.Next(info.Options.Count));
            Design.A = Catalog.Colors[Random.Shared.Next(Catalog.Colors.Length)]; do Design.B = Catalog.Colors[Random.Shared.Next(Catalog.Colors.Length)]; while (Design.B == Design.A); Keep(true); Open("look");
        }), own } });
        return page;
    }
    private void Tile(SKCanvas c, float w, float h, string part, string option)
    {
        SKRect at = kind switch
        {
            "fish" => SKRect.Create(-62, -60, 142, 112),
            "boat" => SKRect.Create(-10, -330, 1060, 680),
            "hat" => SKRect.Create(-14, -10, 366, 250),
            _ => (part, option) switch { ("shaft", _) => SKRect.Create(40, -36, 110, 62), ("reel", _) => SKRect.Create(-6, -30, 92, 56), ("grip", _) => SKRect.Create(-10, -32, 92, 56), (_, "bell") => SKRect.Create(130, -24, 78, 50), (_, "feather") => SKRect.Create(40, -22, 78, 54), _ => SKRect.Create(66, -36, 80, 52) }
        };
        float s = Math.Min((w - 4) / at.Width, (h - 4) / at.Height); c.Translate(w / 2 - at.MidX * s, h / 2 - at.MidY * s); c.Scale(s);
        WorkshopArt.Paint(c, Catalog.Kinds[kind], new Dictionary<string, string>(Design.Parts) { [part] = option }, Design.A, Design.B);
    }
    private StackPanel Colors(string label, Func<string> get, Action<string> set)
    {
        var row = new WrapPanel(); var hex = new TextBox { Text = get(), Width = 96, MaxLength = 7 }; AutomationProperties.SetName(hex, label + " as #rrggbb"); bool quiet = false;
        void mark() { foreach (var b in row.Children.OfType<Button>()) b.Classes.Set("on", Equals(b.Tag, get())); }
        foreach (string color in Catalog.Colors)
        {
            var b = new Button { Tag = color, Background = Brush.Parse(color), Width = 30, Height = 30, CornerRadius = new(15), Margin = new(0, 0, 7, 7) }; b.Classes.Add("color"); AutomationProperties.SetName(b, $"{label} {color}");
            b.Click += (_, _) => { set(color); quiet = true; hex.Text = color; quiet = false; mark(); Keep(true); }; row.Children.Add(b);
        }
        hex.TextChanged += (_, _) => { if (quiet || hex.Text is not { Length: 7 } t || t[0] != '#' || !int.TryParse(t.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out _)) return; set(t.ToLowerInvariant()); mark(); Keep(true); };
        row.Children.Add(hex); mark(); return Field(label, row);
    }
    private async Task PickAsync()
    {
        if (TopLevel.GetTopLevel(this)?.StorageProvider is not { } provider) return;
        var files = await provider.OpenFilePickerAsync(new() { Title = "Choose a picture", FileTypeFilter = [new("Pictures") { Patterns = ["*.png", "*.webp", "*.gif", "*.jpg", "*.jpeg"] }] }); if (files.Count == 0) return;
        try
        {
            await using var stream = await files[0].OpenReadAsync(); using var memory = new MemoryStream(); await stream.CopyToAsync(memory);
            if (WorkshopArt.Import(memory.ToArray(), kind == "boat" ? 900 : 480) is not { } picture) { Say("This file is not a picture JAMM can open."); return; }
            Design.Picture = picture; Keep(true); Open("look");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Say("The picture could not be read: " + ex.Message); }
    }

    private static string Unit(WorkshopStat s, double v) { string n = v.ToString("#,0.##", CultureInfo.InvariantCulture); return s.Unit switch { "$" => "$" + n, "×" => "× " + n, "+" => v == 0 ? "no change" : "+ " + n, null or "" => n, _ => $"{n} {s.Unit}" }; }
    private StackPanel Stats()
    {
        var page = new StackPanel { Spacing = 14, Margin = new(0, 0, 14, 0) };
        foreach (var s in Catalog.Kinds[kind].Stats)
            switch (s.Type)
            {
                case "range": page.Children.Add(Slider(s.Label, s.Min, s.Max, s.Step, Design.Number(s.Key), v => Unit(s, v), v => { Design.Set(s.Key, v); Keep(); })); break;
                case "steps": page.Children.Add(Slider(s.Label, 0, s.Values!.Length - 1, 1, Array.IndexOf(s.Values, Design.Number(s.Key)), v => Unit(s, s.Values[(int)v]), v => { Design.Set(s.Key, s.Values[(int)v]); Keep(); })); break;
                case "pick": page.Children.Add(Field(s.Label, Choices(s.Label, s.Options!, Design.Pick(s.Key), v => { Design.Set(s.Key, v); if (s.Key != "size") { Keep(); return; } Design.Set("strength", Catalog.Sizes[v][1]); Keep(true); Open("stats"); }))); break;
                default:
                    bool forced = s.Key == "night" && Design.NeedsNight; var box = new CheckBox { Content = s.Label, IsChecked = forced || Design.Flag(s.Key), IsEnabled = !forced };
                    box.IsCheckedChanged += (_, _) => { Design.Set(s.Key, box.IsChecked == true); Keep(); }; page.Children.Add(box);
                    if (forced) page.Children.Add(new TextBlock { Text = "Always on, because one of its rules needs day or night.", Opacity = .8 }); break;
            }
        return page;
    }
    private Grid Behavior()
    {
        var bar = new WrapPanel(); bar.Children.Add(new TextBlock { Text = "Start from", FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center, Margin = new(0, 0, 10, 8) });
        foreach (var (key, brain) in Catalog.Brains) bar.Children.Add(Plain(brain.Label, () => { Design.UseBrain(key); stage.Restart(); board.Show(Design, true); board.Live(0); Keep(); }));
        bar.Children.Add(Plain("New state", board.AddState)); (board.Parent as Panel)?.Children.Remove(board);
        var help = new TextBlock { Text = "Click a rule to change it. Drag its dot to another state, or into empty water to make a new one. The glowing state is what the fish is doing right now.", TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = .8 };
        board.SizeChanged += (_, e) => { if (e.NewSize.Height < 200) help.IsVisible = false; }; Grid.SetRow(board, 1); Grid.SetRow(help, 2); return new Grid { RowDefinitions = new("Auto,*,Auto"), RowSpacing = 6, Children = { bar, board, help } };
    }
}

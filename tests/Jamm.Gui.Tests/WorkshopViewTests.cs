using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Jamm.Core.Management;
using Jamm.Core.ModKit;
using Jamm.Core.Workshop;
using Jamm.Gui.ViewModels;
using Jamm.Gui.Workshop;

namespace Jamm.Gui.Tests;

public sealed class WorkshopViewTests
{
    private static async Task<(MainWindow Window, WorkshopView View, MainViewModel Model)> OpenAsync(TestFiles files, double width = 1200, double height = 800)
    {
        var vm = new MainViewModel(files.Store, gameSearch: (_, _) => []); await vm.InitializeAsync();
        var window = new MainWindow(false) { DataContext = vm, Width = width, Height = height }; window.Show();
        window.FindControl<TabControl>("MainTabs")!.SelectedIndex = 2; Settle(window);
        return (window, window.GetVisualDescendants().OfType<WorkshopView>().Single(), vm);
    }
    private static void Settle(Window window) { for (int i = 0; i < 4; i++) { Dispatcher.UIThread.RunJobs(); window.UpdateLayout(); AvaloniaHeadlessPlatform.ForceRenderTimerTick(); } }
    private static void Shot(Window window, string name)
    {
        Settle(window);
        if (Environment.GetEnvironmentVariable("JAMM_SCREENSHOTS") is not { Length: > 0 } folder) return;
        using var bitmap = window.CaptureRenderedFrame()!; bitmap.Save(Path.Combine(folder, name + ".png"));
    }
    private static Button Find(Visual root, string text) => root.GetVisualDescendants().OfType<Button>().First(b => Equals(b.Content, text) && b.IsEffectivelyVisible);
    private static Point Center(Control control, Window window) => control.TranslatePoint(new(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
    private static void Click(Control control, Window window) { var p = Center(control, window); window.MouseDown(p, MouseButton.Left); window.MouseUp(p, MouseButton.Left); Settle(window); }

    [AvaloniaFact]
    public async Task EveryKindShowsItsPagesAndSavesTheDesign()
    {
        using var files = new TestFiles(); var (window, view, vm) = await OpenAsync(files);
        foreach (string kind in WorkshopCatalog.Current.Kinds.Keys)
        {
            Click(Find(view, WorkshopCatalog.Current.Kinds[kind].Label), window); Assert.Equal(kind, view.Design.Kind); Shot(window, "make-" + kind);
            var (part, info) = WorkshopCatalog.Current.Kinds[kind].Parts.First(); string last = info.Options.Keys.Last();
            Click(view.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == $"{info.Label}: {info.Options[last]}"), window); Assert.Equal(last, view.Design.Parts[part]);
            Click(Find(view, "Stats"), window); Shot(window, "make-" + kind + "-stats"); Click(Find(view, "Look"), window);
        }
        string saved = Path.Combine(vm.WorkshopFolder, "designs.json"); for (int i = 0; i < 200 && !File.Exists(saved); i++) { await Task.Delay(10); Dispatcher.UIThread.RunJobs(); }
        window.Close(); Assert.True(File.Exists(saved));
        var (again, reopened, _) = await OpenAsync(files); reopened.Choose("hat"); Assert.Equal(WorkshopCatalog.Current.Kinds["hat"].Parts.First().Value.Options.Keys.Last(), reopened.Design.Parts.First().Value); again.Close();
    }

    [AvaloniaFact]
    public async Task RulesCanBeDraggedToOtherStatesAndToNewOnes()
    {
        using var files = new TestFiles(); var (window, view, _) = await OpenAsync(files);
        Click(Find(view, "Behavior"), window); Shot(window, "make-brain"); var brain = view.Design.Brain!; Assert.Equal(3, brain.Count);
        var board = view.GetVisualDescendants().OfType<WorkshopBoard>().Single();
        Control Dot(int i) => board.GetVisualDescendants().OfType<Avalonia.Controls.Shapes.Ellipse>().ElementAt(i);
        Border State(int i) => board.GetVisualDescendants().OfType<Border>().Where(b => b.Classes.Contains("state")).ElementAt(i);
        void Drag(Point from, Point to) { window.MouseDown(from, MouseButton.Left); window.MouseMove(from + new Point(12, 4)); window.MouseMove(to); window.MouseUp(to, MouseButton.Left); Settle(window); }
        int target = brain[0].Rules[0].To == 1 ? 2 : 1; Drag(Center(Dot(0), window), Center(State(target), window)); Assert.Equal(target, brain[0].Rules[0].To); Assert.Equal(3, brain.Count);
        var corner = board.TranslatePoint(new(30, board.Bounds.Height - 20), window)!.Value; Drag(Center(Dot(0), window), corner); Assert.Equal(4, brain.Count); Assert.Equal(3, brain[0].Rules[0].To); Shot(window, "make-brain-new");
        Click(Find(board, "Delete state"), window); Assert.Equal(3, view.Design.Brain!.Count); Assert.True(view.Design.IsValid());
        Click(Find(board, "Tidy up"), window); double x = brain[1].X; var head = State(1).TranslatePoint(new(100, 6), window)!.Value; Drag(State(1).TranslatePoint(new(20, 24), window)!.Value, State(1).TranslatePoint(new(20, 24), window)!.Value + new Point(40, 30)); Assert.NotEqual(x, brain[1].X);
        Click(board.GetVisualDescendants().OfType<Button>().First(b => b.Classes.Contains("rule")), window); Shot(window, "make-rule"); Assert.Contains(board.GetVisualDescendants().OfType<ComboBox>(), c => AutomationProperties.GetName(c) == "When");
        window.Close();
    }

    [AvaloniaFact]
    public async Task SmallWindowKeepsTheEditorUsable()
    {
        using var files = new TestFiles(); var (window, view, _) = await OpenAsync(files, 960, 640); view.Open("brain"); Shot(window, "make-small");
        var board = view.GetVisualDescendants().OfType<WorkshopBoard>().Single(); Assert.True(board.Bounds.Height >= 150); Assert.True(board.TranslatePoint(new(board.Bounds.Width, 0), window)!.Value.X <= window.Bounds.Width); window.Close();
    }

    [AvaloniaFact]
    public void WrittenPackagesPassTheModKitCheckAndMatchTheWebsitesPictures()
    {
        string root = Path.Combine(Path.GetTempPath(), "jamm-workshop-" + Guid.NewGuid().ToString("N"));
        // Sizes and origins the website bakes for the same designs.
        var web = new Dictionary<string, (int W, int H, int X, int Y)> { ["fish"] = (796, 112, 0, 0), ["boat"] = (748, 543, 481, 323), ["rod"] = (206, 32, 4, 11), ["hat"] = (236, 161, 128, 140) };
        try
        {
            foreach (string kind in WorkshopCatalog.Current.Kinds.Keys)
            {
                var design = WorkshopDesign.Fresh(kind); var baked = WorkshopArt.Bake(design, null); var want = web[kind];
                Assert.InRange(baked.Image.Width, want.W - 8, want.W + 8); Assert.InRange(baked.Image.Height, want.H - 2, want.H + 2);
                if (kind != "fish") { Assert.InRange(baked.Info.OriginX, want.X - 1, want.X + 1); Assert.InRange(baked.Info.OriginY, want.Y - 1, want.Y + 1); }
                string folder = Path.Combine(root, kind); WorkshopArt.Write(design, folder); WorkshopArt.Write(design, folder);
                Assert.Equal(WorkshopMod.Id(design), ModKitPackage.Load(folder).Id);
            }
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
    }

    [AvaloniaFact]
    public void PreviewFollowsTheRules()
    {
        var stage = new WorkshopStage(); var design = WorkshopDesign.Fresh("fish"); design.Brain = [new() { Act = "wander", Rules = [new() { When = "time", N = 1, To = 1 }] }, new() { Act = "rest", Rules = [new() { When = "night", To = 0 }] }];
        stage.Show(design); for (int i = 0; i < 29; i++) stage.Tick(); Assert.Equal(0, stage.State); stage.Tick(); Assert.Equal(1, stage.State);
        for (int i = 0; i < 50; i++) stage.Tick(); Assert.Equal(1, stage.State); stage.Night = true; stage.Tick(); Assert.Equal(0, stage.State);
    }

    [AvaloniaFact]
    public void OwnPicturesAreShrunkAndOtherFilesRefused()
    {
        Assert.Null(WorkshopArt.Import([1, 2, 3], 480)); var design = WorkshopDesign.Fresh("hat"); using var big = SkiaSharp.SKSurface.Create(new SkiaSharp.SKImageInfo(1000, 500)); big.Canvas.Clear(SkiaSharp.SKColors.Red); using var image = big.Snapshot();
        design.Picture = WorkshopArt.Import(WorkshopArt.Png(image), 480); Assert.True(design.IsValid()); using var own = WorkshopArt.Own(design)!; Assert.Equal(480, own.Width); Assert.Equal(240, own.Height); Assert.True(WorkshopArt.Bake(design, own).Image.Width > 200);
    }

    private sealed class RealFactAttribute : FactAttribute { public RealFactAttribute() { if (!File.Exists(Environment.GetEnvironmentVariable("JAMM_ORIGINAL"))) Skip = "Set JAMM_ORIGINAL to build workshop mods with the real game file."; } }
    [RealFact]
    public async Task AddingTwiceUpdatesTheSameModAndEnablesIt()
    {
        using var files = new TestFiles(false); string original = Environment.GetEnvironmentVariable("JAMM_ORIGINAL")!, game = Path.Combine(files.Root, "game"); Directory.CreateDirectory(game); File.Copy(original, Path.Combine(game, "data.win"));
        files.Store.Set("base", original); files.Store.Set("gameDir", game); var vm = new MainViewModel(files.Store, gameSearch: (_, _) => []); await vm.InitializeAsync();
        Task<string?> add(WorkshopDesign d) => vm.AddWorkshopModAsync(WorkshopMod.Id(d), folder => WorkshopArt.Write(d, folder)); string hash() => new ModLibrary(files.Store).Find("Sunfin").Sha256;
        var fish = WorkshopDesign.Fresh("fish"); Assert.Null(await add(fish)); Assert.Equal("Sunfin", Assert.Single(vm.Mods).Name); Assert.True(Assert.Single(vm.Order).Enabled); string first = hash();
        fish.Set("value", 25); Assert.Null(await add(fish)); Assert.Single(vm.Mods); Assert.NotEqual(first, hash());
        Assert.Null(await add(WorkshopDesign.Fresh("boat"))); Assert.Equal(2, vm.Mods.Count); Assert.All(vm.Order, m => Assert.True(m.Enabled));
        Assert.NotNull(await vm.AddWorkshopModAsync("broken", _ => throw new IOException("disk full"))); Assert.Contains("disk full", vm.Status); Assert.Equal(2, vm.Mods.Count);
    }
}

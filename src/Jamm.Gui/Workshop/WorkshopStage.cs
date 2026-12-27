using Avalonia.Input;
using Avalonia.Threading;
using Jamm.Core.Workshop;
using SkiaSharp;

namespace Jamm.Gui.Workshop;

/// <summary>Live preview. A fish swims by the same rules as in the game, 30 steps a second, and the mouse is the lure.</summary>
internal sealed class WorkshopStage : Avalonia.Controls.Panel
{
    private readonly SkiaView view = new();
    private readonly DispatcherTimer timer;
    private readonly Random random = new();
    private WorkshopDesign design = WorkshopDesign.Fresh("fish");
    private SKImage? own;
    private BakedPicture baked;
    private float x = 300, y = 120, vx = 1, vy, alpha = 1, side = 1, frame, w = 640, h = 330;
    private int time, clock, hooked;
    private (float X, float Y)? lure;

    public WorkshopStage()
    {
        baked = WorkshopArt.Bake(design, null);
        ClipToBounds = true; Children.Add(view); view.Draw = Paint;
        timer = new(TimeSpan.FromMilliseconds(1000d / 30), DispatcherPriority.Background, (_, _) => { if (!IsEffectivelyVisible) return; if (Playing) Tick(); view.Redraw(); }) { IsEnabled = false };
        AttachedToVisualTree += (_, _) => timer.Start(); DetachedFromVisualTree += (_, _) => timer.Stop();
        PointerMoved += (_, e) => { var p = e.GetPosition(this); float s = Zoom; lure = ((float)p.X / s, Math.Clamp((float)p.Y / s, 14, h - 14)); };
        PointerExited += (_, _) => lure = null;
    }
    /// <summary>State the fish is in.</summary>
    public int State { get; private set; }
    /// <summary>Whether it moves.</summary>
    public bool Playing { get; set; } = true;
    /// <summary>Whether it is night.</summary>
    public bool Night { get; set; }
    /// <summary>Whether the distances of the rules are shown.</summary>
    public bool ShowRules { get; set; }
    /// <summary>Raised when the state changes, with the old state and the rule that fired.</summary>
    public event Action<int, int>? Moved;
    private float Zoom => Math.Min(1, Math.Max(.1f, (float)Bounds.Width / 480));

    /// <summary>Shows a design. Call it again after every change of the look.</summary>
    public void Show(WorkshopDesign value)
    {
        if (value != design) { State = time = 0; }
        design = value; var oldOwn = own; own = WorkshopArt.Own(value); baked = WorkshopArt.Bake(value, own); oldOwn?.Dispose();
        if (design.Brain is { } brain && State >= brain.Count) State = 0;
        view.Redraw();
    }
    /// <summary>Starts over in the first state.</summary>
    public void Restart() => State = time = 0;

    internal void Tick()
    {
        clock++; if (design.Kind != "fish") return;
        var c = WorkshopCatalog.Current; var brain = design.Brain!; float mx = w / 2, my = h * .55f; int frames = baked.Info.Frames;
        if (State >= brain.Count) State = 0;
        if (frames > 1) frame = (frame + .2f) % frames;
        if (hooked > 0) { y -= 5; if (lure is { } l) x = l.X; if (--hooked == 0) { x = random.Next(2) == 0 ? -80 : w + 80; y = my; vx = vy = 0; State = time = 0; } return; }
        float d = 1e5f, kx = 0, ky = 0;
        if (lure is { } at) { float dx = at.X - x, dy = at.Y - y; d = MathF.Sqrt(dx * dx + dy * dy); if (d > 0) { kx = dx / d; ky = dy / d; } }
        if (d < 60) { vx = kx * 8; vy = ky * 8; x += vx; y += vy; alpha = Math.Min(1, alpha + .1f); if (d < 14) hooked = 70; if (MathF.Abs(vx) > .3f) side = vx < 0 ? 1 : -1; return; }
        time++;
        int rule = brain[State].Rules.FindIndex(r => r.When switch { "near" => d < r.N, "far" => d > r.N, "time" => time >= r.N * 30, "chance" => random.NextDouble() < 1 / (r.N * 30), "night" => Night, "day" => !Night, _ => false });
        if (rule >= 0) { int from = State; State = brain[from].Rules[rule].To; time = 0; Moved?.Invoke(from, rule); }
        var state = brain[State]; var act = c.Acts[state.Act];
        if (!act.Lure || d < 1e5f) switch (state.Act)
            {
                case "rest": vx *= .9f; vy *= .9f; break;
                case "dart": if (random.NextDouble() < .07) Push(5, 3); break;
                case "flee": vx -= kx * .8f; vy -= ky * .8f; break;
                case "chase": vx += kx * .6f; vy += ky * .6f; break;
                case "circle": { float z = Math.Clamp((d - 130) * .02f, -1, 1); vx += ky * .6f + kx * .6f * z; vy += -kx * .6f + ky * .6f * z; break; }
                case "dive": vy += .5f; break;
                case "rise": vy -= .5f; break;
            }
        float ox = mx - x, oy = my - y, away = MathF.Sqrt(ox * ox + oy * oy);
        if (away > 180) { vx += ox / away * .12f; vy += oy / away * .12f; } else if (random.NextDouble() < .03) Push(.5f, .5f);
        float rb = baked.FrameWidth / WorkshopArt.Fine / 2, rh = baked.Image.Height / WorkshopArt.Fine / 2;
        if (y < rh + 14) vy += 1; if (y > h - rh - 10) vy -= 1; if (x < rb) vx += 1; if (x > w - rb) vx -= 1;
        float v = MathF.Max(.5f, (float)(design.Number("speed") * act.Pace)), speed = MathF.Sqrt(vx * vx + vy * vy), want = Math.Clamp(speed, v * .5f, v * 1.6f);
        if (speed < .01f) { vx = .01f; speed = .01f; }
        vx *= want / speed; vy *= want / speed; x += vx; y += vy;
        alpha = state.Light == "hide" ? Math.Max(.12f, alpha - .05f) : Math.Min(1, alpha + .1f); if (MathF.Abs(vx) > .3f) side = vx < 0 ? 1 : -1;
    }
    private void Push(float a, float b) { double z = random.NextDouble() * Math.PI * 2; vx += (float)Math.Cos(z) * a; vy += (float)Math.Sin(z) * b; }

    private static void Fill(SKCanvas k, SKRect area, params (float At, string Color)[] stops)
    {
        using var shader = SKShader.CreateLinearGradient(new(0, area.Top), new(0, area.Bottom), [.. stops.Select(s => WorkshopArt.Color(s.Color))], [.. stops.Select(s => s.At)], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader }; k.DrawRect(area, paint);
    }
    private static SKPaint Ink(string color, float line = 0) => new() { IsAntialias = true, Color = WorkshopArt.Color(color), IsStroke = line > 0, StrokeWidth = line, StrokeCap = SKStrokeCap.Round };
    private void Wave(SKCanvas k, float level, float amp, float shift, string color)
    {
        using var path = new SKPath(); path.MoveTo(0, h); for (float q = 0; q <= w + 12; q += 12) path.LineTo(q, level + MathF.Sin((q + shift) * .021f) * amp); path.LineTo(w + 12, h); path.Close();
        using var paint = Ink(color); k.DrawPath(path, paint);
    }
    private static void Hook(SKCanvas k, float x, float from, float y)
    {
        using var line = Ink("rgba(255,255,255,.8)", 1.5f); k.DrawLine(x, from, x, y - 12, line); line.StrokeWidth = 3; k.DrawLine(x, y - 12, x, y, line);
        using var bend = new SKPath(); bend.AddArc(new(x - 12, y - 6, x, y + 6), 0, 171); k.DrawPath(bend, line);
    }
    private void Paint(SKCanvas k, float width, float height)
    {
        float zoom = Zoom, nw = width / zoom, nh = height / zoom; if (nw != w || nh != h) { x *= nw / w; y *= nh / h; w = nw; h = nh; }
        k.Scale(zoom); if (design.Kind == "fish") Water(k); else Dock(k);
    }
    private void Water(SKCanvas k)
    {
        Fill(k, new(0, 0, w, h), (0, Night ? "#0f2147" : "#2f7dc0"), (1, Night ? "#050b1c" : "#123a70"));
        using (var ray = Ink(Night ? "rgba(120,160,230,.07)" : "rgba(255,255,255,.09)"))
            for (int i = 0; i < 4; i++) { float q = w * (.12f + i * .26f); using var path = new SKPath(); path.AddPoly([new(q, 0), new(q + 46, 0), new(q - 40, h), new(q - 150, h)]); k.DrawPath(path, ray); }
        using (var ground = Ink(Night ? "#0b1730" : "#1d4a7f")) { using var path = new SKPath(); path.MoveTo(0, h); path.LineTo(0, h - 20); path.QuadTo(w * .25f, h - 44, w * .5f, h - 18); path.QuadTo(w * .75f, h - 2, w, h - 30); path.LineTo(w, h); k.DrawPath(path, ground); }
        var state = design.Brain![Math.Min(State, design.Brain.Count - 1)];
        if (ShowRules && hooked == 0)
        {
            using var ring = Ink("rgba(255,255,255,.45)", 1.5f); ring.PathEffect = SKPathEffect.CreateDash([6, 7], 0);
            foreach (var rule in state.Rules) if (rule.When is "near" or "far") k.DrawCircle(x, y, (float)rule.N, ring);
        }
        float fw = baked.FrameWidth, fh = baked.Image.Height; var source = SKRect.Create((int)frame % baked.Info.Frames * fw, 0, fw, fh); var target = SKRect.Create(-fw / 4, -fh / 4, fw / 2, fh / 2);
        k.Save(); k.Translate(x, y); if (hooked > 0) k.RotateDegrees(90); else k.Scale(side, 1);
        using (var paint = new SKPaint { FilterQuality = SKFilterQuality.Medium, Color = SKColors.White.WithAlpha((byte)(alpha * 255)) })
        {
            if (Night && state.Light != "glow") paint.ColorFilter = SKColorFilter.CreateColorMatrix([.6f, 0, 0, 0, 0, 0, .6f, 0, 0, 0, 0, 0, .6f, 0, 0, 0, 0, 0, 1, 0]);
            k.DrawImage(baked.Image, source, target, paint);
            if (state.Light == "glow" && hooked == 0) { paint.BlendMode = SKBlendMode.Plus; paint.Color = SKColors.White.WithAlpha((byte)(255 * (.45f + .3f * MathF.Sin(clock * .167f)))); k.DrawImage(baked.Image, source, target, paint); }
        }
        k.Restore();
        if (lure is { } at) Hook(k, at.X, 0, hooked > 0 ? y - fw / 4 : at.Y);
    }
    private void Dock(SKCanvas k)
    {
        string kind = design.Kind; float level = kind == "hat" ? h + 40 : h * .74f, bob = MathF.Sin(clock * .055f), go = clock * (kind == "boat" ? (float)design.Number("speed") * .55f : 1.2f);
        Fill(k, new(0, 0, w, level), Night ? [(0, "#0a1230"), (1, "#2b3f7d")] : [(0, "#d81e56"), (.6f, "#f2495c"), (1, "#ff9a72")]);
        using (var light = Ink(Night ? "rgba(240,244,255,.9)" : "rgba(255,196,138,.6)")) if (Night) k.DrawCircle(w * .14f, 62, 20, light); else k.DrawCircle(w * .2f, level - 8, 82, light);
        if (Night) { using var star = Ink("rgba(255,255,255,.7)"); for (int i = 0; i < 26; i++) k.DrawRect(i * 137.5f % w, i * 71 % (level * .7f), 2, 2, star); }
        string front = Night ? "#0b1f42" : "#17508c"; if (kind != "hat") Wave(k, level - 12, 6, go * .6f, Night ? "#1c3a6e" : "#3a77b5");
        k.Save();
        if (kind == "boat")
        {
            float s = Math.Min(.6f, Math.Min((level + 6) / 640, w / 1250)); k.Translate(w * .53f, level + 8 + bob * 4); k.RotateRadians(bob * .014f); k.Scale(s); k.Translate(-540, -283);
            void cat() { k.Save(); k.Translate(648, -50); WorkshopArt.Cat(k); k.Restore(); }
            if (own is null) { cat(); WorkshopArt.Item(k, design, null); } else { WorkshopArt.Item(k, design, own); cat(); }
            k.Restore(); Wave(k, level + 6, 6, go, front);
        }
        else if (kind == "rod")
        {
            float s = Math.Min(2.6f, Math.Min(w / 330, h / 130)), left = w / 2 - 92 * s, deck = level - 8, lift = Math.Max(0, MathF.Sin(clock * .04f)) * .22f;
            using (var wood = Ink("#6e4526")) k.DrawRect(0, deck, left + 60 * s, 14, wood); using (var post = Ink("#54331b")) k.DrawRect(left + 34 * s, deck + 14, 16, h, post);
            k.Translate(left, deck); k.Scale(s); k.Translate(0, -21); k.Save(); k.Translate(-56, -68.5f); k.Scale(.5f); WorkshopArt.Cat(k); k.Restore(); k.RotateRadians(-lift); WorkshopArt.Item(k, design, own); k.Restore();
            Hook(k, left + MathF.Cos(lift) * 201 * s, deck - 21 * s - MathF.Sin(lift) * 201 * s, level + 38 + bob * 5); Wave(k, level + 8, 5, go, front);
        }
        else
        {
            float s = Math.Min(1, h / 420); k.Translate(w / 2, h * .5f + 26 + bob * 4); k.RotateRadians(bob * .025f); k.Scale(s); k.Translate(-164, -200);
            k.Save(); k.Translate(-70, 88); k.Scale(2); WorkshopArt.Cat(k, false); k.Restore(); WorkshopArt.Item(k, design, own); k.Restore();
        }
    }
}

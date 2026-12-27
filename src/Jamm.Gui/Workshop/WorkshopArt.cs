using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Jamm.Core.Workshop;
using SkiaSharp;

namespace Jamm.Gui.Workshop;

/// <summary>A finished sprite, cut to its outline.</summary>
/// <param name="Image">The picture, all frames side by side.</param>
/// <param name="Info">Frame count and origin for the package.</param>
/// <param name="FrameWidth">Width of one frame.</param>
internal sealed record BakedPicture(SKImage Image, WorkshopPicture Info, int FrameWidth);

/// <summary>Draws and bakes workshop items, equal to the website.</summary>
internal static class WorkshopArt
{
    /// <summary>Fish are baked at twice their size in the game.</summary>
    public const float Fine = 2;
    private static readonly Dictionary<string, SKPath> Paths = [];
    /// <summary>Scales pictures without jagged edges.</summary>
    public static void Picture(SKCanvas k, SKImage image, SKRect target) { using var paint = new SKPaint { FilterQuality = SKFilterQuality.High }; k.DrawImage(image, target, paint); }
    private static SKPath PathOf(string d) => Paths.TryGetValue(d, out var path) ? path : Paths[d] = SKPath.ParseSvgPathData(d);

    /// <summary>Reads #rgb, #rrggbb, #rrggbbaa and rgba(…) colors.</summary>
    public static SKColor Color(string text)
    {
        if (!text.StartsWith("rgb", StringComparison.Ordinal))
        {
            string hex = text.TrimStart('#');
            if (hex.Length is 3 or 4) hex = string.Concat(hex.Select(c => new string(c, 2)));
            uint value = uint.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
            return hex.Length == 8 ? new((byte)(value >> 24), (byte)(value >> 16), (byte)(value >> 8), (byte)value) : new((byte)(value >> 16), (byte)(value >> 8), (byte)value);
        }
        var n = text[(text.IndexOf('(') + 1)..text.IndexOf(')')].Split(',').Select(p => float.Parse(p, CultureInfo.InvariantCulture)).ToArray();
        return new((byte)n[0], (byte)n[1], (byte)n[2], n.Length > 3 ? (byte)MathF.Round(n[3] * 255) : (byte)255);
    }

    /// <summary>Draws all layers that fit the chosen parts.</summary>
    public static void Paint(SKCanvas k, WorkshopArtwork art, IReadOnlyDictionary<string, string> parts, string a, string b, float squash = 1)
    {
        using var paint = new SKPaint { IsAntialias = true, StrokeCap = SKStrokeCap.Round, StrokeJoin = SKStrokeJoin.Round };
        SKColor color(string f) => Color(f == "a" ? a : f == "b" ? b : f);
        foreach (var layer in art.Layers)
        {
            if (layer.If?.Any(q => !parts.TryGetValue(q.Key, out string? v) || v != q.Value) == true) continue;
            k.Save();
            if (layer.C is { } clip) k.ClipPath(PathOf(art.Clips[clip]), antialias: true);
            if (layer.T is { } tail) k.Scale(squash, 1, tail, 0);
            if (layer.F is { } fill) { paint.Style = SKPaintStyle.Fill; paint.Color = color(fill); k.DrawPath(PathOf(layer.D), paint); }
            if (layer.S is { } line) { paint.Style = SKPaintStyle.Stroke; paint.Color = color(line); paint.StrokeWidth = layer.W; k.DrawPath(PathOf(layer.D), paint); }
            k.Restore();
        }
    }
    /// <summary>Draws the cat.</summary>
    public static void Cat(SKCanvas k, bool ears = true) => Paint(k, WorkshopCatalog.Current.Cat, new Dictionary<string, string> { ["ears"] = ears ? "yes" : "no" }, "#000000", "#000000");

    /// <summary>Draws the item where the game would: fish around 0/0, everything else around its anchor.</summary>
    public static void Item(SKCanvas k, WorkshopDesign d, SKImage? own, float squash = 1)
    {
        var kind = WorkshopCatalog.Current.Kinds[d.Kind];
        if (own is null) { Paint(k, kind, d.Parts, d.A, d.B, squash); return; }
        SKRect at;
        if (d.Kind == "fish") { float s = 110f / Math.Max(own.Width, own.Height); at = SKRect.Create(-own.Width * s / 2, -own.Height * s / 2, own.Width * s, own.Height * s); }
        else { float h = own.Height * kind.Pic[0] / own.Width; at = SKRect.Create(kind.Pic[1], kind.Pic[2] - h, kind.Pic[0], h); }
        Picture(k, own, at);
    }

    /// <summary>Makes the sprite as the game gets it.</summary>
    public static BakedPicture Bake(WorkshopDesign d, SKImage? own)
    {
        var c = WorkshopCatalog.Current; var kind = c.Kinds[d.Kind];
        bool fish = d.Kind == "fish"; int frames = fish && own is null ? 4 : 1;
        float bx = kind.Box[0], by = kind.Box[1], bw = kind.Box[2], bh = kind.Box[3];
        if (own is not null && fish) (bx, by, bw, bh) = (-60, -60, 120, 120);
        else if (own is not null) { float h = own.Height * kind.Pic[0] / own.Width; by = Math.Min(by, MathF.Floor(kind.Pic[2] - h)); bh = Math.Max(kind.Box[1] + kind.Box[3], kind.Pic[2]) - by; }
        float s = fish ? c.Sizes[d.Pick("size")][0] * Fine / 110 : 1;
        int w = (int)MathF.Ceiling(bw * s), high = (int)MathF.Ceiling(bh * s);
        using var raw = new SKBitmap(new SKImageInfo(w * frames, high, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var k = new SKCanvas(raw))
        {
            k.Clear();
            for (int i = 0; i < frames; i++)
            {
                k.Save(); k.ClipRect(SKRect.Create(i * w, 0, w, high)); k.Translate(i * w - MathF.Round(bx * s), -MathF.Round(by * s)); k.Scale(s);
                Item(k, d, own, 1 - .28f * (.5f - .5f * MathF.Cos((float)i / frames * MathF.PI * 2))); k.Restore();
            }
        }
        int left = w, right = -1, top = high, bottom = -1;
        var pixels = raw.GetPixelSpan(); int row = raw.RowBytes;
        for (int y = 0; y < high; y++)
            for (int x = 0; x < w * frames; x++)
                if (pixels[y * row + x * 4 + 3] != 0) { int q = x % w; left = Math.Min(left, q); right = Math.Max(right, q); top = Math.Min(top, y); bottom = Math.Max(bottom, y); }
        if (right < 0) { left = top = 0; right = bottom = 3; }
        int ax = 0, ay = 0;
        if (!fish) { ax = (int)(kind.Anchor![0] - bx); ay = (int)(kind.Anchor[1] - by); left = Math.Min(left, ax); right = Math.Max(right, ax); top = Math.Min(top, ay); bottom = Math.Max(bottom, ay); }
        left = Math.Max(0, left - 1); top = Math.Max(0, top - 1); right = Math.Min(w - 1, right + 1); bottom = Math.Min(high - 1, bottom + 1);
        int cw = right - left + 1, ch = bottom - top + 1;
        using var cut = SKSurface.Create(new SKImageInfo(cw * frames, ch, SKColorType.Rgba8888, SKAlphaType.Premul));
        cut.Canvas.Clear();
        for (int i = 0; i < frames; i++) cut.Canvas.DrawBitmap(raw, SKRect.Create(i * w + left, top, cw, ch), SKRect.Create(i * cw, 0, cw, ch));
        return new(cut.Snapshot(), new(frames, ax - left, ay - top), cw);
    }

    /// <summary>Encodes the sprite as PNG.</summary>
    public static byte[] Png(SKImage image) { using var data = image.Encode(SKEncodedImageFormat.Png, 100); return data.ToArray(); }
    /// <summary>Makes the small shop picture of a boat.</summary>
    public static byte[] Card(BakedPicture baked, int[] size)
    {
        float s = Math.Min((float)size[0] / baked.Image.Width, (float)size[1] / baked.Image.Height);
        using var surface = SKSurface.Create(new SKImageInfo(size[0], size[1], SKColorType.Rgba8888, SKAlphaType.Premul));
        surface.Canvas.Clear();
        Picture(surface.Canvas, baked.Image, SKRect.Create((size[0] - baked.Image.Width * s) / 2, size[1] - baked.Image.Height * s, baked.Image.Width * s, baked.Image.Height * s));
        using var image = surface.Snapshot(); return Png(image);
    }

    /// <summary>Reads the player's picture from a design.</summary>
    public static SKImage? Own(WorkshopDesign d)
    {
        if (d.Picture is null) return null;
        try { return SKImage.FromEncodedData(Convert.FromBase64String(d.Picture[(d.Picture.IndexOf(',') + 1)..])); }
        catch (FormatException) { return null; }
    }
    /// <summary>Loads a picture file and shrinks it to a sensible size. Returns null when it is not a picture.</summary>
    public static string? Import(byte[] file, int longest)
    {
        using var data = SKData.CreateCopy(file); using var codec = SKCodec.Create(data); if (codec is null) return null;
        using var picture = SKBitmap.Decode(codec); if (picture is null || picture.Width < 1 || picture.Height < 1) return null;
        float s = Math.Min(1, (float)longest / Math.Max(picture.Width, picture.Height));
        using var small = SKSurface.Create(new SKImageInfo(Math.Max(1, (int)(picture.Width * s)), Math.Max(1, (int)(picture.Height * s)), SKColorType.Rgba8888, SKAlphaType.Premul));
        small.Canvas.Clear(); using var image = SKImage.FromBitmap(picture);
        Picture(small.Canvas, image, SKRect.Create(Math.Max(1, (int)(picture.Width * s)), Math.Max(1, (int)(picture.Height * s))));
        using var done = small.Snapshot(); return "data:image/png;base64," + Convert.ToBase64String(Png(done));
    }

    /// <summary>Writes the complete ModKit package. Files of an earlier version of the same mod are replaced.</summary>
    public static void Write(WorkshopDesign d, string folder)
    {
        using var own = Own(d); var baked = Bake(d, own); using var image = baked.Image;
        Directory.CreateDirectory(Path.Combine(folder, "art")); Directory.CreateDirectory(Path.Combine(folder, "hooks"));
        foreach (string old in Directory.EnumerateFiles(Path.Combine(folder, "hooks"), "*.gml")) File.Delete(old);
        foreach (var (path, text) in WorkshopMod.Files(d, baked.Info)) File.WriteAllText(Path.Combine(folder, path), text);
        string key = WorkshopMod.Key(d);
        File.WriteAllBytes(Path.Combine(folder, "art", key + ".png"), Png(image));
        if (WorkshopCatalog.Current.Kinds[d.Kind].Card is { } card) File.WriteAllBytes(Path.Combine(folder, "art", key + "-card.png"), Card(baked, card));
    }
}

/// <summary>Shows a Skia drawing. The picture is recorded on the UI thread, so the render thread never sees half-changed data.</summary>
internal sealed class SkiaView : Control
{
    private SKPicture? picture;
    /// <summary>Draws the content for the given size.</summary>
    public Action<SKCanvas, float, float>? Draw { get; set; }
    /// <summary>Records the drawing again.</summary>
    public void Redraw()
    {
        if (Draw is null || Bounds.Width < 1 || Bounds.Height < 1) return;
        using var recorder = new SKPictureRecorder();
        Draw(recorder.BeginRecording(SKRect.Create((float)Bounds.Width, (float)Bounds.Height)), (float)Bounds.Width, (float)Bounds.Height);
        picture = recorder.EndRecording(); InvalidateVisual();
    }
    /// <inheritdoc/>
    protected override void OnSizeChanged(SizeChangedEventArgs e) { base.OnSizeChanged(e); Redraw(); }
    /// <inheritdoc/>
    public override void Render(DrawingContext context) { if (picture is not null) context.Custom(new Operation(new Rect(Bounds.Size), picture)); }
    private sealed class Operation(Rect bounds, SKPicture picture) : ICustomDrawOperation
    {
        public Rect Bounds => bounds;
        public void Dispose() { }
        public bool Equals(ICustomDrawOperation? other) => false;
        public bool HitTest(Point p) => bounds.Contains(p);
        public void Render(ImmediateDrawingContext context)
        {
            if (context.TryGetFeature<ISkiaSharpApiLeaseFeature>() is not { } feature) return;
            using var lease = feature.Lease(); lease.SkCanvas.Save(); lease.SkCanvas.ClipRect(SKRect.Create((float)bounds.Width, (float)bounds.Height)); lease.SkCanvas.DrawPicture(picture); lease.SkCanvas.Restore();
        }
    }
}

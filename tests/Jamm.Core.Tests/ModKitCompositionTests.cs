using ImageMagick;
using Jamm.Core.ModKit;
using UndertaleModLib;

namespace Jamm.Core.Tests;

/// <summary>Verifies that composed sprites read base pixels, respect layer order and fail clearly on missing inputs.</summary>
public sealed class ModKitCompositionTests
{
    [Fact]
    public void ComposesMultipleFramesWithStableOrderAndTransparentSvg()
    {
        using var temp = new ModKitAreaTests.AreaTestDirectory();
        using var data = UndertaleData.CreateNew();
        AddDonor(temp, data);
        string package = temp.Package("""
            {"id":"kit","name":"Composition Test","sprites":[
              {"key":"fish","width":8,"height":6,"origin":[2,3],"compose":[
                [{"from":"spr_donor","crop":{"x":0,"y":0,"w":1,"h":2},"x":2,"y":1,"scaleX":2,"paletteMap":{"#ff0000":"#2255aa"},"z":0},
                 {"file":"fin.svg","x":2,"y":1,"z":1},
                 {"from":"spr_donor","x":2,"y":1,"opacity":0,"z":1}],
                [{"from":"spr_donor","crop":{"x":0,"y":0,"w":1,"h":1},"x":1,"y":3,"tint":"#4400ff"},
                 {"from":"spr_donor","x":2,"y":2,"opacity":0.5,"tones":{"colors":["#263348","#8fb2de"],"cutoffs":[51]} }]
              ]}
            ]}
            """);
        File.WriteAllText(Path.Combine(package, "fin.svg"), """
            <svg xmlns="http://www.w3.org/2000/svg" width="2" height="2"><rect x="1" width="1" height="1" fill="#00ff00"/></svg>
            """);
        var recipe = Assert.Single(ModKitPackage.Load(package).Sprites);
        using var compositor = new ModKitComposition(data);
        using var first = compositor.Render(recipe, 0);
        using var repeat = compositor.Render(recipe, 0);
        using var second = compositor.Render(recipe, 1);
        Assert.Equal(first.ToByteArray(MagickFormat.Rgba), repeat.ToByteArray(MagickFormat.Rgba));
        Assert.Equal(new byte[] { 34, 85, 170, 255 }, Color(first, 2, 1));
        Assert.Equal(new byte[] { 0, 255, 0, 255 }, Color(first, 3, 1));
        Assert.Equal(0, Color(first, 0, 0)[3]);
        Assert.Equal(new byte[] { 68, 0, 0, 255 }, Color(second, 1, 3));
        Assert.Equal(new byte[] { 143, 178, 222, 128 }, Color(second, 2, 2));
        ModKitBuilder.Apply(data, ModKitPackage.Load(package));
        var sprite = data.Sprites.ByName("jmk_kit_recipe_fish")!;
        Assert.Equal(2, sprite.Textures.Count);
        Assert.Equal(2, sprite.OriginX);
        Assert.Equal(3, sprite.OriginY);

        static byte[] Color(MagickImage image, int x, int y)
        {
            using var pixels = image.GetPixels();
            return pixels.GetArea(x, y, 1, 1)!;
        }
    }

    [Fact]
    public void AlphaMaskPreservesRgbAndClipsTheCropBeforeFlipping()
    {
        using var temp = new ModKitAreaTests.AreaTestDirectory();
        using var data = UndertaleData.CreateNew();
        AddDonor(temp, data);
        string package = temp.Package("""
            {"id":"kit","name":"Mask Test","sprites":[{"key":"plate","width":4,"height":2,"compose":[
              {"from":"spr_donor","crop":{"x":1,"y":0,"w":2,"h":1},"alphaMask":"plate.svg","flip":"x","x":1}
            ]}]}
            """);
        string mask = Path.Combine(package, "plate.svg");
        File.WriteAllText(mask, """
            <svg xmlns="http://www.w3.org/2000/svg" width="2" height="1">
              <rect width="1" height="1" fill="#0000ff" fill-opacity="0.5"/>
            </svg>
            """);
        var recipe = Assert.Single(ModKitPackage.Load(package).Sprites);
        using var compositor = new ModKitComposition(data);
        using var frame = compositor.Render(recipe, 0);
        using var pixels = frame.GetPixels();
        Assert.Equal(new byte[] { 255, 0, 0, 0 }, pixels.GetArea(1, 0, 1, 1)!);
        Assert.Equal(new byte[] { 255, 0, 0, 128 }, pixels.GetArea(2, 0, 1, 1)!);
        Assert.Equal(0, pixels.GetArea(0, 0, 1, 1)![3]);

        File.WriteAllText(mask, """
            <svg xmlns="http://www.w3.org/2000/svg" width="3" height="1"/>
            """);
        var error = Assert.Throws<InvalidDataException>(() => compositor.Render(recipe, 0));
        Assert.Contains("Alpha mask 'plate.svg' must match the cropped layer's 2×1 size", error.Message);
    }

    [Fact]
    public void AlphaMaskPreservesTransparentRgbAcrossAtlasPackingForSeamlessBilinearBlending()
    {
        using var temp = new ModKitAreaTests.AreaTestDirectory();
        using var data = UndertaleData.CreateNew();
        const byte r = 150, g = 155, b = 148;
        string donor = temp.PathFor("silo-donor.png");
        using (var image = new MagickImage(MagickColor.FromRgba(r, g, b, 255), 380, 106))
            image.Write(donor);
        ModKitSpriteImporter.ImportAll(data, [new("spr_silo", donor, 1, null, false, false)]);

        string siloDir = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..", "..",
            "examples", "modkit", "silo"));
        string package = temp.Package("""
            {"id":"kit","name":"Rim Seam Test","sprites":[{"key":"rim","width":380,"height":106,
              "compose":[{"from":"spr_silo","alphaMask":"rim-mask.svg"}]}]}
            """);
        File.Copy(Path.Combine(siloDir, "parts", "rim-mask.svg"), Path.Combine(package, "rim-mask.svg"));

        var loaded = ModKitPackage.Load(package);
        ModKitBuilder.Apply(data, loaded);
        var item = data.Sprites.ByName("jmk_kit_recipe_rim")!.Textures[0].Texture;
        using var atlas = item.TexturePage.TextureData.Image.GetMagickImage();
        atlas.Crop(new MagickGeometry(item.SourceX, item.SourceY, item.SourceWidth, item.SourceHeight));
        atlas.ResetPage();
        atlas.ColorType = ColorType.TrueColorAlpha;
        using var pixels = atlas.GetPixels();
        byte[] rgba = pixels.GetArea(0, 0, atlas.Width, atlas.Height)!;
        int transparentCount = 0;
        for (int i = 0; i < rgba.Length; i += 4)
        {
            Assert.Equal(r, rgba[i]);
            Assert.Equal(g, rgba[i + 1]);
            Assert.Equal(b, rgba[i + 2]);
            if (rgba[i + 3] == 0) transparentCount++;
        }
        Assert.True(transparentCount > 0);
        // Verify a 0.5-texel vertical bilinear blend over the identical body produces zero darkening.
        int w = (int)atlas.Width, h = (int)atlas.Height;
        for (int y = 0; y < h - 1; y++)
        {
            for (int x = 0; x < w; x++)
            {
                int i0 = 4 * (y * w + x);
                int i1 = 4 * ((y + 1) * w + x);
                double sr = 0.5 * (rgba[i0] + rgba[i1]);
                double sg = 0.5 * (rgba[i0 + 1] + rgba[i1 + 1]);
                double sb = 0.5 * (rgba[i0 + 2] + rgba[i1 + 2]);
                double sa = 0.5 * (rgba[i0 + 3] + rgba[i1 + 3]) / 255.0;
                Assert.Equal(r, sr * sa + r * (1 - sa), precision: 6);
                Assert.Equal(g, sg * sa + g * (1 - sa), precision: 6);
                Assert.Equal(b, sb * sa + b * (1 - sa), precision: 6);
            }
        }
    }

    [Fact]
    public void EdgeSoftnessAntialiasesTheSilhouetteWithoutChangingOpaqueColor()
    {
        using var temp = new ModKitAreaTests.AreaTestDirectory();
        using var data = UndertaleData.CreateNew();
        string donor = temp.PathFor("donor.png");
        using (var image = new MagickImage(MagickColors.Red, 9, 9))
            image.Write(donor);
        ModKitSpriteImporter.ImportAll(data, [new("spr_donor", donor, 1, null, true, true)]);
        string package = temp.Package("""
            {"id":"kit","name":"Edge test","sprites":[{"key":"fish","width":11,"height":11,
            "compose":[{"from":"spr_donor","x":1,"y":1,"edgeSoftness":0.64}]}]}
            """);

        using var compositor = new ModKitComposition(data);
        using var frame = compositor.Render(Assert.Single(ModKitPackage.Load(package).Sprites), 0);
        using var pixels = frame.GetPixels();
        Assert.InRange(pixels.GetArea(1, 1, 1, 1)![3], 1, 254);
        Assert.Equal(new byte[] { 255, 0, 0, 255 }, pixels.GetArea(5, 5, 1, 1)!);
        Assert.Equal(0, pixels.GetArea(0, 0, 1, 1)![3]);
    }

    [Fact]
    public void RepeatedWeatherSpriteWrapsAtlasSamplesOutsideItsFrame()
    {
        using var temp = new ModKitAreaTests.AreaTestDirectory();
        using var data = UndertaleData.CreateNew();
        string package = temp.Package("""
            {"id":"kit","name":"Cloud Test",
             "sprites":[{"key":"cloud","width":4,"height":2,"origin":[1,0],"compose":[{"file":"cloud.png"}]}],
             "weathers":[{"id":"cloudy","name":"Cloudy","background":[{"sprite":"cloud"}]}]}
            """);
        using (var tile = new MagickImage(MagickColors.Transparent, 4, 2))
        {
            byte[] row = [220, 50, 70, 128, 160, 90, 100, 128, 95, 170, 160, 128, 36, 220, 194, 128];
            using (var pixels = tile.GetPixels())
                pixels.SetArea(0, 0, 4, 2, row.Concat(row).ToArray().AsSpan());
            tile.Write(Path.Combine(package, "cloud.png"));
        }

        ModKitBuilder.Apply(data, ModKitPackage.Load(package));
        var sprite = data.Sprites.ByName("jmk_kit_recipe_cloud")!;
        var frame = sprite.Textures[0].Texture;
        Assert.Equal((uint)4, sprite.Width);
        Assert.Equal(1, sprite.OriginX);
        Assert.Equal((ushort)4, frame.SourceWidth);
        Assert.Equal(frame.SourceWidth, frame.TargetWidth);
        Assert.Equal(frame.SourceWidth, frame.BoundingWidth);
        using var atlas = frame.TexturePage.TextureData.Image.GetMagickImage();
        using var atlasPixels = atlas.GetPixels();
        Assert.Equal(atlasPixels.GetArea(frame.SourceX + 2, frame.SourceY, 2, 2),
            atlasPixels.GetArea(frame.SourceX - 2, frame.SourceY, 2, 2));
        Assert.Equal(atlasPixels.GetArea(frame.SourceX, frame.SourceY, 2, 2),
            atlasPixels.GetArea(frame.SourceX + 4, frame.SourceY, 2, 2));
    }

    [Theory]
    [InlineData("[90, 45]")]
    [InlineData("[90, \"45\"]")]
    [InlineData("[90]")]
    public void ToneCutoffsMustBeAscendingAndMatchThePalette(string values)
    {
        using var temp = new ModKitAreaTests.AreaTestDirectory();
        string package = temp.Package($$$"""
            {"id":"kit","name":"Palette Test","sprites":[{"key":"fish","width":8,"height":8,
            "compose":[{"from":"spr_donor","tones":{"colors":["#112233","#445566","#778899"],"cutoffs":{{{values}}}}}]}]}
            """);
        Assert.Contains("tones", Assert.Throws<InvalidDataException>(() => ModKitPackage.Load(package)).Message);
    }

    [Theory]
    [InlineData("spr_missing", 0)]
    [InlineData("spr_donor", 2)]
    public void MissingBaseAssetOrFrameNamesTheRecipeAndSource(string source, int frame)
    {
        using var temp = new ModKitAreaTests.AreaTestDirectory();
        using var data = UndertaleData.CreateNew();
        AddDonor(temp, data);
        string package = temp.Package($$$"""
            {"id":"kit","name":"Composition Test","sprites":[
              {"key":"fish","width":4,"height":4,"compose":[{"from":"{{{source}}}","frame":{{{frame}}}}]}]}
            """);
        var error = Assert.Throws<InvalidDataException>(() => ModKitBuilder.Apply(data, ModKitPackage.Load(package)));
        Assert.Contains("Sprite recipe 'fish', output frame 0, layer 0", error.Message);
        Assert.Contains($"'{source}' has no usable frame {frame}", error.Message);
    }

    private static void AddDonor(ModKitAreaTests.AreaTestDirectory temp, UndertaleData data)
    {
        string png = temp.PathFor("donor.png");
        using (var image = new MagickImage(MagickColors.Red, 3, 2))
            image.Write(png);
        ModKitSpriteImporter.ImportAll(data, [new("spr_donor", png, 1, null, true, true)]);
    }
}

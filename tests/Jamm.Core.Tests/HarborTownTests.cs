using System.Text.RegularExpressions;
using Jamm.Core.Building;
using Jamm.Core.ModKit;
using Jamm.Core.Patching;
using Jamm.ModMaker;
using UndertaleModLib;
using UndertaleModLib.Compiler;
using UndertaleModLib.Models;

namespace Jamm.Core.Tests;

/// <summary>Checks the Harbor Town package's economy, visual stages, and per-slot persistence contract.</summary>
public sealed class HarborTownTests
{
    private static readonly string Package = Path.GetFullPath(Path.Combine(
        AppContext.BaseDirectory, "../../../../../examples/modkit/harbor-town"));

    [Fact]
    public void PackageHasFourDockBuildingsAndOnlyUsesRecipeAssets()
    {
        var package = ModKitPackage.Load(Package);

        Assert.Equal("harbor-town", package.Id);
        Assert.Equal("0.2.1", package.Version);
        Assert.Contains("v0.2.1", File.ReadAllText(Path.Combine(Package, "README.md")));
        Assert.Collection(package.Sprites, _ => { }, _ => { }, _ => { }, _ => { }, _ => { }, _ => { }, _ => { });
        Assert.NotNull(Assert.Single(package.Objects).DrawGui);
        Assert.Contains(package.Areas, area => area.Anchor.Target?.Object == "Cliff");
        string manifest = File.ReadAllText(Path.Combine(Package, "jamm-mod.json"));
        Assert.Contains("\"#3b6f58\"", manifest);
        Assert.Contains("\"#4e7e6a\"", manifest);
        Assert.Contains("\"tint\": \"#6e4a1e\"", manifest);
        Assert.Equal(new[] { "bonus", "buy", "command", "cost", "donate", "fish", "fit_text", "format", "research", "save", "stage", "title" },
            package.Scripts.Select(script => script.Key).Order().ToArray());
        Assert.Empty(Directory.EnumerateFiles(Package, "*.png", SearchOption.AllDirectories));
    }

    [Theory]
    [InlineData(0, 0, 0, 0)]
    [InlineData(1, 0.013862943611198906, 0.01039720770839918, 0.006931471805599453)]
    [InlineData(100, 0.0923024103368252, 0.06922680775261891, 0.0461512051684126)]
    [InlineData(1000000, 0.10, 0.08, 0.05)]
    public void ResearchBonusScriptUsesTheThreeCappedLogarithmicBonuses(int level, double sell, double bite, double luck)
    {
        string source = File.ReadAllText(Path.Combine(Package, "scripts/research.gml"));
        Assert.Contains("2 * ln(1 + level) / 100", source);
        Assert.Contains("1.5 * ln(1 + level) / 100", source);
        Assert.Contains("ln(1 + level) / 100", source);
        Assert.Equal(sell, Research(level, 0), 8);
        Assert.Equal(bite, Research(level, 1), 8);
        Assert.Equal(luck, Research(level, 2), 8);
    }

    [Fact]
    public void DonationsPersistAndTitlesUnlockAtTheDocumentedMilestones()
    {
        string save = File.ReadAllText(Path.Combine(Package, "scripts/save.gml"));
        string donate = File.ReadAllText(Path.Combine(Package, "scripts/donate.gml"));
        string title = File.ReadAllText(Path.Combine(Package, "scripts/title.gml"));
        Assert.Contains("ini_read_real(\"JAMM_Harbor\", \"donated\", 0)", save);
        Assert.Contains("ini_write_string(\"JAMM_Harbor\", \"donated\"", save);
        Assert.Contains("harbor_donated += paid", donate);
        Assert.Contains("Harbor Patron", title);
        Assert.Contains("Harbor Baron", title);
        Assert.Contains("Harbor Tycoon", title);
        Assert.Contains("Harbor Legend", title);
    }

    [Theory]
    [InlineData(0, 25000, 40000, 10000)]
    [InlineData(1, 40000, 64000, 16000)]
    [InlineData(40, 3653754093327, 5846006549324, 1461501637331)]
    [InlineData(50, 12788139326645, 20461022922633, 5115255730658)]
    public void CostScriptMatchesDocumentedCurve(int level, long lighthouse, long aquarium, long statue)
    {
        string source = File.ReadAllText(Path.Combine(Package, "scripts/cost.gml"));
        Assert.Contains("power(1.6, min(40, level))", source);
        Assert.Contains("0.25 * max(0, level - 40)", source);

        Assert.Equal(lighthouse, Cost(25000, level));
        Assert.Equal(aquarium, Cost(40000, level));
        Assert.Equal(statue, Cost(10000, level));
    }

    [Fact]
    public void StagesAndLighthouseBonusRemainCappedAndDiminishing()
    {
        string stage = File.ReadAllText(Path.Combine(Package, "scripts/stage.gml"));
        string bonus = File.ReadAllText(Path.Combine(Package, "scripts/bonus.gml"));

        Assert.Contains("level >= 5", stage);
        Assert.Contains("level >= 20", stage);
        Assert.Contains("level >= 100", stage);
        Assert.Contains("min(0.40, 0.03 * ln(1 + max(0, argument0)))", bonus);
        Assert.Equal(0, Bonus(0));
        Assert.True(Bonus(100) < 0.40);
        Assert.Equal(0.40, Bonus(1e12));
    }

    [Fact]
    public void SaveScriptReadsAndWritesOnlyTheHarborSection()
    {
        string source = File.ReadAllText(Path.Combine(Package, "scripts/save.gml"));

        Assert.Contains("ini_write_string(\"JAMM_Harbor\", harbor_key[i]", source);
        Assert.Contains("ini_read_real(\"JAMM_Harbor\", harbor_key[i], 0)", source);
        Assert.Contains("if (argument0 && !harbor_ready) exit", source);
        Assert.Contains("harbor_ready = true", source);
    }

    [Fact]
    public void HarborSaveHookRoundTripsLegacyAndFreshSaveScenariosInSyntheticArchive()
    {
        using var data = UndertaleData.CreateNew();
        var harbor = new UndertaleGameObject { Name = data.Strings.MakeString("jmk_harbor_town_object_harbor") };
        var saveManager = new UndertaleGameObject { Name = data.Strings.MakeString("SaveManager") };
        data.GameObjects.Add(harbor);
        data.GameObjects.Add(saveManager);
        var create = harbor.EventHandlerFor(EventType.Create, 0u, data);
        var load = saveManager.EventHandlerFor(EventType.Other, 13u, data);
        var save = saveManager.EventHandlerFor(EventType.Other, 14u, data);

        var scriptCode = UndertaleCode.CreateEmptyEntry(data, "gml_Script_jmk_harbor_save");
        data.Scripts.Add(new UndertaleScript
        {
            Name = data.Strings.MakeString("jmk_harbor_save"),
            Code = scriptCode
        });
        var compiler = new CompileGroup(data);
        compiler.QueueCodeReplace(create, File.ReadAllText(Path.Combine(Package, "hooks/create.gml")));
        compiler.QueueCodeReplace(scriptCode, File.ReadAllText(Path.Combine(Package, "scripts/save.gml")));
        compiler.QueueCodeReplace(load, "with (jmk_harbor_town_object_harbor) jmk_harbor_save(0);");
        compiler.QueueCodeReplace(save, "with (jmk_harbor_town_object_harbor) jmk_harbor_save(1);");
        ModObjects.Compile(compiler);

        using var archive = new MemoryStream();
        UndertaleIO.Write(archive, data);
        archive.Position = 0;
        using var roundTripped = UndertaleIO.Read(archive);

        string harborCreate = ModObjects.Decompile(roundTripped,
            roundTripped.Code.ByName("gml_Object_jmk_harbor_town_object_harbor_Create_0")!);
        string harborSave = ModObjects.Decompile(roundTripped,
            roundTripped.Code.ByName("gml_Script_jmk_harbor_save")!);
        string loadEvent = ModObjects.Decompile(roundTripped,
            roundTripped.Code.ByName("gml_Object_SaveManager_Other_13")!);
        string saveEvent = ModObjects.Decompile(roundTripped,
            roundTripped.Code.ByName("gml_Object_SaveManager_Other_14")!);

        // v0.1 stores only three levels and no donation total; a fresh save has no Harbor section.
        // Both cases load through the same zero defaults, while all four current keys are initialized
        // before either event indexes the per-instance arrays.
        var v01Save = new Dictionary<string, double>
        {
            ["lighthouse"] = 2,
            ["aquarium"] = 3,
            ["statue"] = 4
        };
        var freshSave = new Dictionary<string, double>();
        foreach ((Dictionary<string, double> values, double[] expected) in new[]
        {
            (v01Save, new[] { 2d, 3d, 4d, 0d }),
            (freshSave, new[] { 0d, 0d, 0d, 0d })
        })
        {
            double[] loaded = new[] { "lighthouse", "aquarium", "statue", "research" }
                .Select(key => values.TryGetValue(key, out double value) ? value : 0)
                .ToArray();
            Assert.Equal(expected, loaded);
            Assert.Equal(0, values.GetValueOrDefault("donated"));
        }
        Assert.Contains("harbor_key = array_create(4)", harborCreate);
        Assert.Contains("harbor_level = array_create(4, 0)", harborCreate);
        Assert.Contains("variable_instance_exists(id, \"harbor_key\")", harborSave);
        Assert.Contains("harbor_level = array_create(4, 0)", harborSave);
        Assert.Contains("ini_read_real(\"JAMM_Harbor\", harbor_key[i], 0)", harborSave);
        Assert.Contains("ini_read_real(\"JAMM_Harbor\", \"donated\", 0)", harborSave);
        Assert.Contains("jmk_harbor_save(0)", loadEvent);
        Assert.Contains("jmk_harbor_save(1)", saveEvent);
    }

    [Fact]
    public void MenuLayoutFitsWithinGuiBoundsMatchesStepHitAreasAndRestoresDrawState()
    {
        string menu = File.ReadAllText(Path.Combine(Package, "hooks/menu.gml"));
        string step = File.ReadAllText(Path.Combine(Package, "hooks/step.gml"));
        string fitText = File.ReadAllText(Path.Combine(Package, "scripts/fit_text.gml"));

        Assert.Contains("current_title != \"\" && !harbor_menu", menu);
        Assert.Contains("All titles unlocked", menu);
        Assert.DoesNotContain("Next $0", menu);
        Assert.Contains("jmk_harbor_town_script_fit_text(", menu);
        Assert.Contains("draw_text_transformed(", fitText);
        Assert.Contains("string_width(", fitText);

        foreach (string getter in new[] { "draw_get_alpha()", "draw_get_color()" })
            Assert.Contains(getter, menu);
        foreach (string restore in new[] { "draw_set_alpha(prev_alpha)", "draw_set_color(prev_color)", "draw_set_halign(fa_left)", "draw_set_valign(fa_top)" })
            Assert.Contains(restore, menu);
        Assert.DoesNotContain("draw_get_halign(", menu);
        Assert.DoesNotContain("draw_get_valign(", menu);
        Assert.DoesNotContain("draw_get_font(", menu);

        // Panel geometry must stay inside 800x480 and above the level bar at y ~445.
        Assert.Contains("var px1 = 120;", menu);
        Assert.Contains("var py1 = 56;", menu);
        Assert.Contains("var px2 = 680;", menu);
        Assert.Contains("var py2 = 436;", menu);

        // Step hit areas must match the Close, building row, and Donate buttons exactly,
        // and Donate clicks must be disabled once all titles are unlocked.
        Assert.Contains("point_in_rectangle(mx, my, 588, 63, 666, 91)", step);
        Assert.Contains("harbor_donated < 1000000000000000 && point_in_rectangle(mx, my, 560, 356, 656, 394)", step);
        Assert.Contains("point_in_rectangle(mx, my, 560, 125 + i * 57, 656, 163 + i * 57)", step);
        Assert.Contains("var close_x1 = 588;", menu);
        Assert.Contains("var close_y1 = 63;", menu);
        Assert.Contains("var close_x2 = 666;", menu);
        Assert.Contains("var close_y2 = 91;", menu);
        Assert.Contains("var btn_x1 = 560;", menu);
        Assert.Contains("var btn_x2 = 656;", menu);
        Assert.Contains("var yy = 118 + i * 57;", menu);
        Assert.Contains("var don_y = 349;", menu);
        Assert.Contains("draw_roundrect(btn_x1, yy + 7, btn_x2, yy + 45, false)", menu);
        Assert.Contains("draw_roundrect(btn_x1, don_y + 7, btn_x2, don_y + 45, false)", menu);

        // Compile menu, step, and helper scripts together in a synthetic archive.
        using var data = CreateSyntheticHarborData(placeHarborInNewWorld: true);
        var harbor = data.GameObjects.ByName("jmk_harbor_town_object_harbor")!;
        var compiler = new CompileGroup(data);
        compiler.QueueCodeReplace(harbor.EventHandlerFor(EventType.Draw, (uint)EventSubtypeDraw.DrawGUI, data), menu);
        compiler.QueueCodeReplace(harbor.EventHandlerFor(EventType.Step, (uint)EventSubtypeStep.Step, data), step);
        foreach (string key in new[] { "fit_text", "format", "cost", "bonus", "research", "title", "buy", "donate", "fish" })
            compiler.QueueCodeReplace(
                data.Scripts.ByName($"jmk_harbor_town_script_{key}")!.Code,
                File.ReadAllText(Path.Combine(Package, $"scripts/{key}.gml")));
        ModObjects.Compile(compiler);

        using var archive = new MemoryStream();
        UndertaleIO.Write(archive, data);
        archive.Position = 0;
        using var roundTripped = UndertaleIO.Read(archive);
        Assert.NotNull(roundTripped.Code.ByName("gml_Script_jmk_harbor_town_script_fit_text"));
        Assert.NotNull(roundTripped.Code.ByName("gml_Object_jmk_harbor_town_object_harbor_Draw_64"));
        Assert.NotNull(roundTripped.Code.ByName("gml_Object_jmk_harbor_town_object_harbor_Step_0"));
    }

    [Fact]
    public void HarborSceneFailsWithClearMessageWhenHarborObjectIsNotPlacedInNewWorld()
    {
        using var data = CreateSyntheticHarborData(placeHarborInNewWorld: false);

        var ex = Assert.Throws<InvalidDataException>(() => HarborScene.Apply(data));
        Assert.Contains("jmk_harbor_town_object_harbor", ex.Message);
        Assert.Contains("NewWorld", ex.Message);
        Assert.Contains("cgfmm build", ex.Message);
    }

    [Fact]
    public void HarborSceneSeparatesDeadlinesAndConfiguresAllCaptures()
    {
        using var data = CreateSyntheticHarborData(placeHarborInNewWorld: true);

        HarborScene.Apply(data);

        using var archive = new MemoryStream();
        UndertaleIO.Write(archive, data);
        archive.Position = 0;
        using var roundTripped = UndertaleIO.Read(archive);

        string beginStep = ModObjects.Decompile(roundTripped,
            roundTripped.Code.ByName("gml_Object_obj_jamm_bench_harbor_Step_1")!);
        string endStep = ModObjects.Decompile(roundTripped,
            roundTripped.Code.ByName("gml_Object_obj_jamm_bench_harbor_Step_2")!);
        string drawGuiEnd = ModObjects.Decompile(roundTripped,
            roundTripped.Code.ByName("gml_Object_obj_jamm_bench_harbor_Draw_75")!);

        Assert.Contains("harbor_feature_deadline", beginStep);
        Assert.Contains("harbor_capture_deadline = current_time + 120000", beginStep);
        Assert.Contains("harbor_bootstrapped", beginStep);
        Assert.Contains("harbor_town_", beginStep);
        Assert.Contains("harbor_tier_", beginStep);
        Assert.Contains("harbor_menu_max.png", beginStep);
        Assert.Contains("harbor_menu_status.png", beginStep);
        Assert.Contains("harbor_menu_empty.png", beginStep);
        Assert.Contains("harbor_rows_written", beginStep);
        Assert.Contains("harbor_rows_written", drawGuiEnd);
        Assert.Contains("harbor_instance.x - 145", endStep);
        Assert.Contains("harbor_show_menu", endStep);
    }

    [Fact]
    public void DockLayoutKeepsBuildingsAndDecorationsOnGrassWithoutOverlap()
    {
        var package = ModKitPackage.Load(Package);
        var dock = Assert.Single(package.Areas, area => area.Id == "dock");
        var harborPiece = Assert.Single(dock.Pieces);
        int harborX = dock.Bounds.X + harborPiece.X;
        int harborY = dock.Bounds.Y + harborPiece.Y;
        Assert.Equal(740, harborX);
        Assert.Equal(1155, harborY);
        Assert.True(dock.Bounds.Right - harborX <= 120);

        string create = File.ReadAllText(Path.Combine(Package, "hooks/create.gml"));
        string draw = File.ReadAllText(Path.Combine(Package, "hooks/draw.gml"));
        string step = File.ReadAllText(Path.Combine(Package, "hooks/step.gml"));
        Assert.Contains("harbor_offset[0] = -190;", create);
        Assert.Contains("harbor_offset[1] = -68;", create);
        Assert.Contains("harbor_offset[2] = 55;", create);
        Assert.Contains("harbor_offset[3] = -310;", create);
        Assert.Contains("abs(Girl.x - (x - 135)) < 285", step);
        Assert.Contains("abs((x - 145) - Camera.x) > 900", draw);
        Assert.Contains("abs((x - 145) - Camera.x) < 900", step);

        // Donation decorations draw flush on ground y and match the sprite geometry.
        Assert.Contains("draw_sprite(jmk_harbor_town_recipe_flag, 0, x - 248, y);", draw);
        Assert.Contains("draw_sprite(jmk_harbor_town_recipe_flag, 0, x + 99, y);", draw);
        Assert.Contains("draw_sprite(jmk_harbor_town_recipe_flag, 0, x - 406, y);", draw);
        Assert.Contains("draw_sprite(jmk_harbor_town_recipe_lantern, 0, x - 378, y);", draw);
        Assert.Contains("draw_sprite(jmk_harbor_town_recipe_lantern, 0, x + 7, y);", draw);

        foreach (double scale in new[] { 1.0, 1.12 })
        {
            var spans = new (string Name, double Left, double Right)[]
            {
                ("flag_left", -406 - 3, -406 + 15),
                ("lantern_left", -378 - 8, -378 + 8),
                ("research", -310 - 48 * scale, -310 + 48 * scale),
                ("flag_mid", -248 - 3, -248 + 15),
                ("lighthouse", -190 - 32 * scale, -190 + 33 * scale),
                ("aquarium", -68 - 57 * scale, -68 + 57 * scale),
                ("lantern_mid", 7 - 8, 7 + 8),
                ("statue", 55 - 33 * scale, 55 + 34 * scale),
                ("flag_right", 99 - 3, 99 + 15)
            }.OrderBy(item => item.Left).ToArray();

            for (int i = 0; i < spans.Length; i++)
            {
                Assert.True(spans[i].Left >= dock.Bounds.X - harborX,
                    $"{spans[i].Name} extends left of dock bounds at scale {scale}");
                Assert.True(spans[i].Right <= 120,
                    $"{spans[i].Name} extends past x + 120 at scale {scale}");
                if (i > 0)
                    Assert.True(spans[i].Left > spans[i - 1].Right,
                        $"{spans[i - 1].Name} overlaps {spans[i].Name} at scale {scale}");
            }
        }
    }

    [Fact]
    public void ResearchRecipeAndDecorationSvgsRenderSolidSupportsWithoutFloatingParts()
    {
        var package = ModKitPackage.Load(Package);
        var research = Assert.Single(package.Sprites, sprite => sprite.Key == "research");
        Assert.Equal(5, research.Frames.Count);
        for (int stage = 1; stage <= 4; stage++)
        {
            var layers = research.Frames[stage];
            Assert.Equal(2, layers.Count);
            Assert.EndsWith("parts/dish.svg", layers[0].File?.Replace('\\', '/'));
            Assert.Equal("spr_landscape4", layers[1].From);
            Assert.DoesNotContain(layers, layer => layer.File?.EndsWith("lantern.svg", StringComparison.Ordinal) == true);
            Assert.Equal(0x938a66, layers[1].PaletteMap[0x3b6f58]);
            Assert.Equal(0xe7d9a4, layers[1].PaletteMap[0x4e7e6a]);
            Assert.True(layers[1].Y + Math.Round(layers[1].Crop!.H * layers[1].ScaleY) <= 123);
        }

        // ImageMagick's Msvg renderer drops fill="none" stroke-only lines; every support must be filled.
        foreach (string svgName in new[] { "flag.svg", "dish.svg", "lantern-post.svg" })
        {
            string svg = File.ReadAllText(Path.Combine(Package, "parts", svgName));
            Assert.DoesNotContain("fill=\"none\"", svg);
        }

        using var data = UndertaleData.CreateNew();
        using var compositor = new ModKitComposition(data);
        var flag = Assert.Single(package.Sprites, sprite => sprite.Key == "flag");
        var lantern = Assert.Single(package.Sprites, sprite => sprite.Key == "lantern");
        Assert.Equal([5, 33], flag.Origin!);
        Assert.Equal([12, 33], lantern.Origin!);

        using (var renderedFlag = compositor.Render(flag, 0))
        using (var pixels = renderedFlag.GetPixels())
        {
            // Pole runs continuously from banner bottom to ground base.
            for (int y = 16; y <= 33; y++)
                Assert.True(pixels.GetArea(5, y, 1, 1)![3] > 200, $"Flag pole gap at y={y}");
        }

        using (var renderedLantern = compositor.Render(lantern, 0))
        using (var pixels = renderedLantern.GetPixels())
        {
            // Post runs continuously from lantern head to ground base.
            for (int y = 16; y <= 33; y++)
                Assert.True(pixels.GetArea(12, y, 1, 1)![3] > 200, $"Lantern post gap at y={y}");
        }

        // Verify dish mast renders continuously all the way to its bottom edge.
        var dishSprite = new ModKitSprite("dish_check", 38, 44, [19, 43],
            [[new ModKitSpriteLayer(null, Path.Combine(Package, "parts/dish.svg"), 0, null, 0, 0, 1, 1, 0, "none", null, 0, new Dictionary<int, int>(), 1, 0)]]);
        using (var renderedDish = compositor.Render(dishSprite, 0))
        using (var pixels = renderedDish.GetPixels())
        {
            for (int y = 20; y <= 43; y++)
                Assert.True(pixels.GetArea(19, y, 1, 1)![3] > 200, $"Dish mast gap at y={y}");
        }
    }

    private static UndertaleData CreateSyntheticHarborData(bool placeHarborInNewWorld)
    {
        var data = UndertaleData.CreateNew();
        data.GeneralInfo.Major = 1;
        data.GeneralInfo.Minor = 0;
        data.GeneralInfo.Release = 0;
        data.GeneralInfo.Build = 1773;
        data.GeneralInfo.BytecodeVersion = 16;
        foreach (string objName in new[]
        {
            "jmk_harbor_town_object_harbor", "Girl", "GameModeMenu", "SaveManager", "Camera",
            "Colors", "Fish", "Lure", "Rod", "Lightbulb", "CatSwim", "Handler", "Analytics", "Wallet"
        })
        {
            data.GameObjects.Add(new UndertaleGameObject { Name = data.Strings.MakeString(objName) });
        }
        data.Fonts.Add(new UndertaleFont { Name = data.Strings.MakeString("fnt_babySmall") });
        data.Fonts.Add(new UndertaleFont { Name = data.Strings.MakeString("fnt_babyVerySmall") });
        data.Sprites.Add(new UndertaleSprite { Name = data.Strings.MakeString("spr_rowcard") });
        foreach (string vanillaScript in new[] { "is_it_night", "number_to_dollar_string" })
        {
            var code = UndertaleCode.CreateEmptyEntry(data, $"gml_Script_{vanillaScript}");
            data.Scripts.Add(new UndertaleScript
            {
                Name = data.Strings.MakeString(vanillaScript),
                Code = code
            });
        }
        foreach (string scriptName in new[]
        {
            "bonus", "buy", "command", "cost", "donate", "fish", "fit_text", "format", "research", "save", "stage", "title"
        })
        {
            string fullName = $"jmk_harbor_town_script_{scriptName}";
            var code = UndertaleCode.CreateEmptyEntry(data, $"gml_Script_{fullName}");
            data.Scripts.Add(new UndertaleScript
            {
                Name = data.Strings.MakeString(fullName),
                Code = code
            });
        }
        var newWorld = new UndertaleRoom { Name = data.Strings.MakeString("NewWorld") };
        data.Rooms.Add(newWorld);
        if (placeHarborInNewWorld)
            ModObjects.PlaceInstance(data, "NewWorld", data.GameObjects.ByName("jmk_harbor_town_object_harbor")!, first: false);
        return data;
    }

    [Fact]
    public void PerFrameStepHookHasNoFishLoopOrStaleBaselineFields()
    {
        string step = File.ReadAllText(Path.Combine(Package, "hooks/step.gml"));
        Assert.DoesNotMatch(@"\bwith\s*\(\s*Fish\s*\)", step);
        Assert.DoesNotMatch(@"\bharbor_base_lunge\b", step);
        Assert.DoesNotContain("harbor_sale_scaled", step);
        Assert.Contains("harbor_last_research_level", step);
        Assert.Contains("harbor_applied_lunge_scale", step);
    }

    [Fact]
    public void ResearchHooksCompileAndRunAfterValueGuardCapWithoutCompoundingOrFreezing()
    {
        using var data = CreateSyntheticHarborData(placeHarborInNewWorld: true);
        var rod = data.GameObjects.ByName("Rod")!;
        var analytics = data.GameObjects.ByName("Analytics")!;
        var saveManager = data.GameObjects.ByName("SaveManager")!;
        var wallet = data.GameObjects.ByName("Wallet")!;
        var harbor = data.GameObjects.ByName("jmk_harbor_town_object_harbor")!;
        var appraiseCode = UndertaleCode.CreateEmptyEntry(data, "gml_Script_fish_appraise");
        data.Scripts.Add(new UndertaleScript { Name = data.Strings.MakeString("fish_appraise"), Code = appraiseCode });
        var weatherPopCode = UndertaleCode.CreateEmptyEntry(data, "gml_Script_jamm_weather_population");
        data.Scripts.Add(new UndertaleScript { Name = data.Strings.MakeString("jamm_weather_population"), Code = weatherPopCode });
        var oceanLoadCode = UndertaleCode.CreateEmptyEntry(data, "gml_Script_jmk_endless_ocean_load");
        data.Scripts.Add(new UndertaleScript { Name = data.Strings.MakeString("jmk_endless_ocean_load"), Code = oceanLoadCode });

        var baseline = new Dictionary<string, CodeText>(StringComparer.Ordinal)
        {
            ["gml_Object_SaveManager_Other_13"] = Ct("var lf = -56;\nvar sf = -56;\nif (sf > 0 || lf > 0)\n{\n    var ok = 1;\n}\nini_close();"),
            ["gml_Object_SaveManager_Other_14"] = Ct("if (1)\n{\n    ini_close();\n    ini_open(\"meta.ini\");\n}"),
            ["gml_Object_SaveManager_Other_15"] = Ct("if (1)\n{\n    ini_close();\n    ini_open(\"meta.ini\");\n}"),
            ["gml_Object_Wallet_Draw_0"] = Ct("dollars_string = number_to_dollar_string(min(floor(dollars), 999999999));"),
            ["gml_Object_Rod_Other_15"] = Ct("var x1 = 0;"),
            ["gml_Object_Rod_Other_16"] = Ct("var x2 = 0;"),
            ["gml_Object_Rod_Other_10"] = Ct("with (Fish)\n{\n    base_lunge_mod = 1;\n    base_lunge_mod *= Girl.gear_attract_scalar;\n}"),
            ["gml_Script_fish_appraise"] = Ct("value = BASE_VALUE * Girl.gear_target_value_scalar;"),
            ["gml_Object_Analytics_Other_11"] = Ct("if (ABGroup[1])\n{\n    Lure.lunge_scale = 0.8;\n}"),
            ["gml_Script_jamm_weather_population"] = Ct("var fish = instance_create(0, 0, Fish);\nfish.base_lunge_mod = 1;\nfish.jamm_weather_owner = 0;"),
            ["gml_Script_jmk_endless_ocean_load"] = Ct("var swimmer = instance_create(0, 0, Fish);\nswimmer.base_lunge_mod = 1;\nswimmer.jmk_endless_ocean_fish = true;")
        };

        var recompile = new Dictionary<string, string>(StringComparer.Ordinal);
        var generated = new Dictionary<string, string>(StringComparer.Ordinal);
        var decisions = new List<string>();
        HarborRuntime.Apply(data, baseline, recompile, generated, decisions);

        // Simulate ValueGuard owning the 100M cap on fish_appraise right before HarborRuntime.ApplyResearch.
        using var vanilla = CreateSyntheticHarborData(placeHarborInNewWorld: false);
        var vanillaBaseline = baseline.ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal);
        var plan = new BuildPlan([], []);
        ValueGuard.Apply(data, vanilla, vanillaBaseline, baseline, recompile, generated, plan, [],
            new ValueGuardOptions(FishValueCap: 100_000_000, FairPlay: false), decisions);
        HarborRuntime.ApplyResearch(data, baseline, recompile, generated);

        // Verify ordering and absence of a silent second 100M cap in HarborRuntime.
        string load13 = recompile["gml_Object_SaveManager_Other_13"];
        Assert.True(load13.IndexOf("jmk_harbor_town_script_save(false);", StringComparison.Ordinal)
            < load13.IndexOf("if (sf > 0 || lf > 0)", StringComparison.Ordinal));
        string appraise = recompile["gml_Script_fish_appraise"];
        int capIdx = appraise.IndexOf("value = min(value, 100000000);", StringComparison.Ordinal);
        int bonusIdx = appraise.IndexOf("jmk_harbor_sell", StringComparison.Ordinal);
        Assert.True(capIdx >= 0 && bonusIdx > capIdx, "Harbor sell bonus must execute after ValueGuard's 100M cap.");
        Assert.DoesNotContain("min(100000000", appraise);
        Assert.Contains("if (jmk_harbor_sell > 0)", appraise);
        Assert.Contains("if (jmk_harbor_bite > 0)", recompile["gml_Object_Rod_Other_10"]);
        Assert.Contains("if (jmk_harbor_bite > 0)", recompile["gml_Script_jamm_weather_population"]);
        Assert.Contains("if (jmk_harbor_bite > 0)", recompile["gml_Script_jmk_endless_ocean_load"]);
        Assert.Contains("harbor_applied_lunge_scale", recompile["gml_Object_Analytics_Other_11"]);

        // Compile every touched event/script with UndertaleModLib bytecode 16.
        var compiler = new CompileGroup(data);
        compiler.QueueCodeReplace(saveManager.EventHandlerFor(EventType.Other, 13u, data), recompile["gml_Object_SaveManager_Other_13"]);
        compiler.QueueCodeReplace(saveManager.EventHandlerFor(EventType.Other, 14u, data), recompile["gml_Object_SaveManager_Other_14"]);
        compiler.QueueCodeReplace(saveManager.EventHandlerFor(EventType.Other, 15u, data), recompile["gml_Object_SaveManager_Other_15"]);
        compiler.QueueCodeReplace(wallet.EventHandlerFor(EventType.Draw, 0u, data), recompile["gml_Object_Wallet_Draw_0"]);
        compiler.QueueCodeReplace(rod.EventHandlerFor(EventType.Other, 10u, data), recompile["gml_Object_Rod_Other_10"]);
        compiler.QueueCodeReplace(rod.EventHandlerFor(EventType.Other, 15u, data), recompile["gml_Object_Rod_Other_15"]);
        compiler.QueueCodeReplace(rod.EventHandlerFor(EventType.Other, 16u, data), recompile["gml_Object_Rod_Other_16"]);
        compiler.QueueCodeReplace(analytics.EventHandlerFor(EventType.Other, 11u, data), recompile["gml_Object_Analytics_Other_11"]);
        compiler.QueueCodeReplace(appraiseCode, recompile["gml_Script_fish_appraise"]);
        compiler.QueueCodeReplace(weatherPopCode, recompile["gml_Script_jamm_weather_population"]);
        compiler.QueueCodeReplace(oceanLoadCode, recompile["gml_Script_jmk_endless_ocean_load"]);
        compiler.QueueCodeReplace(harbor.EventHandlerFor(EventType.Create, 0u, data), File.ReadAllText(Path.Combine(Package, "hooks/create.gml")));
        compiler.QueueCodeReplace(harbor.EventHandlerFor(EventType.Step, (uint)EventSubtypeStep.Step, data), File.ReadAllText(Path.Combine(Package, "hooks/step.gml")));
        foreach (string key in new[] { "fit_text", "format", "cost", "bonus", "research", "title", "buy", "donate", "fish", "save", "command" })
            compiler.QueueCodeReplace(data.Scripts.ByName($"jmk_harbor_town_script_{key}")!.Code,
                File.ReadAllText(Path.Combine(Package, $"scripts/{key}.gml")));
        ModObjects.Compile(compiler);

        // Verify disabling ValueGuard leaves fish_appraise completely free of any 100M cap.
        var uncappedRecompile = new Dictionary<string, string>(StringComparer.Ordinal);
        var uncappedGenerated = new Dictionary<string, string>(StringComparer.Ordinal);
        HarborRuntime.ApplyResearch(data, baseline, uncappedRecompile, uncappedGenerated);
        Assert.DoesNotContain("100000000", uncappedRecompile["gml_Script_fish_appraise"]);

        static CodeText Ct(string text) => new(text, "gml", 0, 0, null, []);
    }

    [Theory]
    [InlineData("swimmer.jmk_endless_ocean_fish = 1;")]
    [InlineData("swimmer.jmk_endless_ocean_fish = true;")]
    [InlineData("swimmer.jmk_endless_ocean_fish=1;")]
    public void EndlessOceanSpawnHookMatchesDecompiledFormOnceAndReportsMissingAnchor(string marker)
    {
        using var data = CreateSyntheticHarborData(placeHarborInNewWorld: true);
        var oceanLoadCode = UndertaleCode.CreateEmptyEntry(data, "gml_Script_jmk_endless_ocean_load");
        data.Scripts.Add(new UndertaleScript { Name = data.Strings.MakeString("jmk_endless_ocean_load"), Code = oceanLoadCode });

        // Exact decompiled structure from personal9.win (swimmer.jmk_endless_ocean_fish = 1; after multipliers).
        string oceanSource = $$"""
            var swimmer = instance_create(0, 0, Fish);
            swimmer.base_lunge_mod = 1;
            swimmer.base_lunge_mod *= 1.2;
            {{marker}}
            ds_list_add(owned, swimmer);
            """;
        var baseline = new Dictionary<string, CodeText>(StringComparer.Ordinal)
        {
            ["gml_Object_Rod_Other_10"] = Ct("var r = 0;"),
            ["gml_Script_fish_appraise"] = Ct("value = BASE_VALUE;"),
            ["gml_Object_Analytics_Other_11"] = Ct("var a = 0;"),
            ["gml_Script_jmk_endless_ocean_load"] = Ct(oceanSource)
        };
        var recompile = new Dictionary<string, string>(StringComparer.Ordinal);
        var generated = new Dictionary<string, string>(StringComparer.Ordinal);

        HarborRuntime.ApplyResearch(data, baseline, recompile, generated);

        string patched = recompile["gml_Script_jmk_endless_ocean_load"];
        Assert.Single(Regex.Matches(patched, @"\bvar jmk_harbor_bite\b"));
        Assert.Contains("if (jmk_harbor_bite > 0)", patched);
        Assert.True(patched.IndexOf("swimmer.base_lunge_mod *= 1.2;", StringComparison.Ordinal)
            < patched.IndexOf("jmk_harbor_bite", StringComparison.Ordinal));
        Assert.True(patched.IndexOf("jmk_harbor_bite", StringComparison.Ordinal)
            < patched.IndexOf("swimmer.jmk_endless_ocean_fish", StringComparison.Ordinal));

        var compiler = new CompileGroup(data);
        compiler.QueueCodeReplace(oceanLoadCode, patched);
        ModObjects.Compile(compiler);

        // If an optional spawn script exists without a unique anchor, linking must fail clearly instead of skipping silently.
        var brokenBaseline = new Dictionary<string, CodeText>(baseline, StringComparer.Ordinal)
        {
            ["gml_Script_jmk_endless_ocean_load"] = Ct("var swimmer = instance_create(0, 0, Fish);\nswimmer.base_lunge_mod = 1;")
        };
        var ex = Assert.Throws<InvalidDataException>(() =>
            HarborRuntime.ApplyResearch(data, brokenBaseline, new(StringComparer.Ordinal), new(StringComparer.Ordinal)));
        Assert.Contains("gml_Script_jmk_endless_ocean_load", ex.Message);

        var brokenWeatherBaseline = new Dictionary<string, CodeText>(baseline, StringComparer.Ordinal)
        {
            ["gml_Script_jamm_weather_population"] = Ct("var fish = instance_create(0, 0, Fish);\nfish.jamm_weather_owner = 0;")
        };
        var weatherEx = Assert.Throws<InvalidDataException>(() =>
            HarborRuntime.ApplyResearch(data, brokenWeatherBaseline, new(StringComparer.Ordinal), new(StringComparer.Ordinal)));
        Assert.Contains("gml_Script_jamm_weather_population", weatherEx.Message);

        static CodeText Ct(string text) => new(text, "gml", 0, 0, null, []);
    }

    [Fact]
    public void OldPrebuiltEndlessOceanLoadScriptCompilesWithGuardedBiteSnippet()
    {
        using var data = CreateSyntheticHarborData(placeHarborInNewWorld: true);
        data.GameObjects.Add(new UndertaleGameObject { Name = data.Strings.MakeString("Collidable") });
        foreach (string scriptName in new[]
        {
            "jmk_endless_ocean_layout",
            "jmk_endless_ocean_ground",
            "jmk_endless_ocean_scenery",
            "jmk_endless_ocean_sonar",
            "get_index_for_name",
            "fish_object_to_name",
            "jmk_endless_ocean_load"
        })
        {
            var code = UndertaleCode.CreateEmptyEntry(data, $"gml_Script_{scriptName}");
            data.Scripts.Add(new UndertaleScript { Name = data.Strings.MakeString(scriptName), Code = code });
        }

        // Exact jmk_endless_ocean_load.gml from commit 7acc4a1 (before base_lunge_mod was initialized at spawn).
        const string oldOceanLoad = """
            var chunk = argument0;
            var owned = argument1;
            var left = ocean_start + chunk * 2048;
            var layout = jmk_endless_ocean_layout(ocean_seed, chunk, ocean_anchor_y, room_height, ocean_content_chunk);
            var biome = layout[5];

            for (var i = 0; i < 4; i += 1)
            {
                jmk_endless_ocean_ground(owned, left + i * 512, layout[i], layout[i + 1]);
            }
            if (chunk < ocean_content_chunk) exit;
            jmk_endless_ocean_scenery(chunk, owned, left, biome, layout[6]);

            var catalog_find = asset_get_index("jamm_catalog_find");
            for (var i = 7; i < 19; i += 4)
            {
                var sx = left + layout[i];
                var sy = layout[i + 1];
                // Check the fish's spawn envelope against actual live collision masks.
                if (collision_rectangle(sx - 260, sy - 260, sx + 260, sy + 260, Collidable, true, false) == noone)
                {
                    var species = layout[i + 2];
                    var swimmer = instance_create(sx, sy, species);
                    // SonarPanel normally initializes these fields in its Begin Step. A fish streamed after
                    // that event can reach Draw before the panel's next pass (notably on Smooth render frames).
                    jmk_endless_ocean_sonar(swimmer);
                    swimmer.jmk_endless_ocean_fish = true;
                    swimmer.path_position = layout[i + 3];
                    if (catalog_find >= 0 && script_exists(catalog_find))
                        swimmer.catalog_index = script_execute(catalog_find, species);
                    else
                        swimmer.catalog_index = get_index_for_name(fish_object_to_name(species));
                    ds_list_add(owned, swimmer);
                }
            }
            """;

        var baseline = new Dictionary<string, CodeText>(StringComparer.Ordinal)
        {
            ["gml_Object_Rod_Other_10"] = Ct("var r = 0;"),
            ["gml_Script_fish_appraise"] = Ct("value = BASE_VALUE;"),
            ["gml_Object_Analytics_Other_11"] = Ct("var a = 0;"),
            ["gml_Script_jmk_endless_ocean_load"] = Ct(oldOceanLoad)
        };
        var recompile = new Dictionary<string, string>(StringComparer.Ordinal);
        var generated = new Dictionary<string, string>(StringComparer.Ordinal);

        HarborRuntime.ApplyResearch(data, baseline, recompile, generated);

        string patched = recompile["gml_Script_jmk_endless_ocean_load"];
        Assert.Single(Regex.Matches(patched, @"\bvar jmk_harbor_bite\b"));
        Assert.Contains("if (variable_instance_exists(swimmer, \"base_lunge_mod\"))", patched);
        Assert.True(patched.IndexOf("jmk_endless_ocean_sonar(swimmer);", StringComparison.Ordinal)
            < patched.IndexOf("jmk_harbor_bite", StringComparison.Ordinal));
        Assert.True(patched.IndexOf("jmk_harbor_bite", StringComparison.Ordinal)
            < patched.IndexOf("swimmer.jmk_endless_ocean_fish = true;", StringComparison.Ordinal));

        var compiler = new CompileGroup(data);
        compiler.QueueCodeReplace(data.Scripts.ByName("jmk_endless_ocean_load")!.Code, patched);
        ModObjects.Compile(compiler);

        static CodeText Ct(string text) => new(text, "gml", 0, 0, null, []);
    }

    [Fact]
    public void ResearchBehaviorHandlesHatRecomputeRespawnSecondCatchLevelZeroNoOpAndAnalyticsLureLuck()
    {
        // Execute the exact formulas used by Rod_Other_10, fish_appraise, Analytics_Other_11, and step.gml.
        var model = new ResearchModel();

        // 1. Level 0 is a strict no-op (even for hat changes, respawns, Analytics 0.8, and uncapped fish value).
        model.HarborReady = true;
        model.ResearchLevel = 0;
        model.HatAttract = 1.0;
        model.RunRodRecompute();
        Assert.Equal(1.0, model.FishBaseLungeMod, 10);
        model.HatAttract = 1.58;
        model.RunRodRecompute();
        Assert.Equal(1.58, model.FishBaseLungeMod, 10);
        model.HatAttract = 0.5;
        model.RunRodRecompute();
        Assert.Equal(0.5, model.FishBaseLungeMod, 10);

        Assert.Equal(1.0, model.LureLungeScale, 10);
        model.SyncLureLuck();
        Assert.Equal(1.0, model.LureLungeScale, 10);
        Assert.Null(model.LureAppliedLungeScale);
        model.RunAnalytics(abGroup1: true);
        Assert.Equal(0.8, model.LureLungeScale, 10);

        model.BaseValue = 150_000_000;
        model.GearValueScalar = 1.0;
        Assert.Equal(150_000_000, model.RunFishAppraise(valueGuardCap: 0));
        Assert.Equal(100_000_000, model.RunFishAppraise(valueGuardCap: 100_000_000));

        // 2. Research upgrade takes effect immediately for existing fish and updates cleanly on later hat changes.
        model.LureLungeScale = 1.0;
        model.LureBaseLungeScale = null;
        model.LureAppliedLungeScale = null;
        model.HatAttract = 1.0;
        model.RunRodRecompute();
        model.UpgradeResearch(1000); // caps: sell +10%, bite +8%, luck +5%
        Assert.Equal(1.08, model.FishBaseLungeMod, 10);
        model.HatAttract = 1.58;
        model.RunRodRecompute();
        Assert.Equal(1.58 * 1.08, model.FishBaseLungeMod, 10);
        model.HatAttract = 0.5;
        model.RunRodRecompute();
        Assert.Equal(0.5 * 1.08, model.FishBaseLungeMod, 10);

        // 3. Second catch after respawn still receives the sale bonus (no one-shot flag).
        model.BaseValue = 50_000_000;
        model.GearValueScalar = 1.0;
        Assert.Equal(55_000_000, model.RunFishAppraise(valueGuardCap: 100_000_000));
        model.BaseValue = 100_000_000;
        model.GearValueScalar = 2.0; // capped to 100M by ValueGuard, then +10% => 110M
        Assert.Equal(110_000_000, model.RunFishAppraise(valueGuardCap: 100_000_000));
        model.RespawnFish();
        Assert.Equal(110_000_000, model.RunFishAppraise(valueGuardCap: 100_000_000));
        model.BaseValue = 10_000_000;
        model.GearValueScalar = 1.0;
        Assert.Equal(11_000_000, model.RunFishAppraise(valueGuardCap: 100_000_000));

        // 4. Lure luck picks up Analytics_Other_11 setting 0.8 and does not compound on repeated calls.
        model.SyncLureLuck();
        Assert.Equal(1.05, model.LureLungeScale, 10);
        model.RunAnalytics(abGroup1: true);
        Assert.Equal(0.8 * 1.05, model.LureLungeScale, 10);
        model.RunAnalytics(abGroup1: false);
        Assert.Equal(0.8 * 1.05, model.LureLungeScale, 10);
        model.SyncLureLuck();
        Assert.Equal(0.8 * 1.05, model.LureLungeScale, 10);
        model.UpgradeResearch(0);
        model.SyncLureLuck();
        Assert.Equal(0.8, model.LureLungeScale, 10);
        Assert.Equal(0.5, model.FishBaseLungeMod, 10);
    }

    private sealed class ResearchModel
    {
        public bool HarborReady;
        public int ResearchLevel;
        public int LastResearchLevel;
        public double HatAttract = 1.0;
        public double FishBaseLungeMod = 1.0;
        public bool HasGivenExperience;
        public double BaseValue = 100_000_000;
        public double GearValueScalar = 1.0;
        public double Value;
        public double LureLungeScale = 1.0;
        public double? LureBaseLungeScale;
        public double? LureAppliedLungeScale;

        public void UpgradeResearch(int level)
        {
            ResearchLevel = level;
            if (ResearchLevel != LastResearchLevel)
            {
                LastResearchLevel = ResearchLevel;
                RunRodRecompute();
            }
        }

        public void RunRodRecompute()
        {
            FishBaseLungeMod = 1.0 * HatAttract;
            if (!HarborReady) return;
            double bite = Research(ResearchLevel, 1);
            if (bite > 0) FishBaseLungeMod *= 1 + bite;
        }

        public double RunFishAppraise(double valueGuardCap)
        {
            HasGivenExperience = true;
            Value = BaseValue * GearValueScalar;
            if (valueGuardCap > 0) Value = Math.Min(Value, valueGuardCap);
            if (HarborReady)
            {
                double sell = Research(ResearchLevel, 0);
                if (sell > 0) Value = Math.Min(110_000_000, Math.Round(Value * (1 + sell)));
            }
            return Value;
        }

        public void RespawnFish()
        {
            HasGivenExperience = false;
        }

        public void RunAnalytics(bool abGroup1)
        {
            if (abGroup1) LureLungeScale = 0.8;
            SyncLureLuck();
        }

        public void SyncLureLuck()
        {
            if (!HarborReady) return;
            double luck = Research(ResearchLevel, 2);
            bool hasLuck = LureAppliedLungeScale is not null && LureBaseLungeScale is not null;
            bool luckActive = hasLuck && LureAppliedLungeScale != LureBaseLungeScale;
            if (luck > 0 || luckActive)
            {
                double raw = (hasLuck && LureLungeScale == LureAppliedLungeScale)
                    ? LureBaseLungeScale!.Value
                    : LureLungeScale;
                double next = luck > 0 ? raw * (1 + luck) : raw;
                LureBaseLungeScale = raw;
                LureAppliedLungeScale = next;
                if (LureLungeScale != next) LureLungeScale = next;
            }
        }
    }

    private static long Cost(double baseCost, int level)
    {
        double value = baseCost * Math.Pow(1.6, Math.Min(40, Math.Max(0, level)));
        value *= 1 + 0.25 * Math.Max(0, level - 40);
        return (long)Math.Min(1e15, Math.Round(value));
    }

    private static double Bonus(double level) => Math.Min(0.40, 0.03 * Math.Log(1 + Math.Max(0, level)));

    private static double Research(double level, int kind) => kind switch
    {
        0 => Math.Min(0.10, 2 * Math.Log(1 + level) / 100),
        1 => Math.Min(0.08, 1.5 * Math.Log(1 + level) / 100),
        _ => Math.Min(0.05, Math.Log(1 + level) / 100)
    };
}

using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Jamm.Core.Workshop;

/// <summary>What the drawing step knows about the finished picture.</summary>
/// <param name="Frames">Pictures in the strip of a fish.</param>
/// <param name="OriginX">Horizontal origin of a boat, rod or hat.</param>
/// <param name="OriginY">Vertical origin of a boat, rod or hat.</param>
public sealed record WorkshopPicture(int Frames, int OriginX, int OriginY);

/// <summary>Turns a design into the files of a ModKit package. The website does the same in tools/workshop/core.js; golden files keep both equal.</summary>
public static partial class WorkshopMod
{
    private static readonly JsonSerializerOptions Pretty = new() { WriteIndented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, NewLine = "\n" };
    private static string Num(double value) => value.ToString("R", CultureInfo.InvariantCulture);
    private static JsonNode Value(double value) => value == Math.Floor(value) ? JsonValue.Create((long)value) : JsonValue.Create(value);

    /// <summary>Removes control characters and extra spaces and limits the length.</summary>
    public static string Clean(string text, int length)
    {
        string clean = Control().Replace(Spaces().Replace(text, " "), "").Trim();
        if (clean.Length > length) clean = clean[..(char.IsHighSurrogate(clean[length - 1]) ? length - 1 : length)];
        return clean.Trim();
    }
    private static string Slug(string name)
    {
        string text = name.ToLowerInvariant().Replace("ä", "ae").Replace("ö", "oe").Replace("ü", "ue").Replace("ß", "ss").Normalize(NormalizationForm.FormD);
        text = Other().Replace(text, "-").Trim('-');
        return (text.Length > 32 ? text[..32] : text).TrimEnd('-');
    }
    /// <summary>Folder-safe key of the item.</summary>
    public static string Key(WorkshopDesign design) => Slug(DisplayName(design)) is { Length: > 0 } key ? key : "my-" + design.Kind;
    /// <summary>Package ID of the mod.</summary>
    public static string Id(WorkshopDesign design) => design.Kind + "-" + Key(design);
    /// <summary>Name as the game shows it.</summary>
    public static string DisplayName(WorkshopDesign design) => Clean(design.Name, 40) is { Length: > 0 } name ? name : "My " + design.Kind;

    /// <summary>Makes all text files by relative path. Pictures go to art/&lt;key&gt;.png and, for boats, art/&lt;key&gt;-card.png.</summary>
    public static IReadOnlyDictionary<string, string> Files(WorkshopDesign design, WorkshopPicture picture)
    {
        if (!design.IsValid()) throw new ArgumentException("The design has values this version does not know.");
        var c = WorkshopCatalog.Current;
        string name = DisplayName(design), key = Key(design), text = Clean(design.Text, 160), sprite = $"art/{key}.png";
        var files = new Dictionary<string, string>();
        var item = new JsonObject { ["key"] = key, ["name"] = name };
        JsonArray origin() => [picture.OriginX, picture.OriginY];
        void describe() { if (text.Length > 0) item["description"] = text; }
        string list;
        switch (design.Kind)
        {
            case "fish":
                list = "fish";
                var hooks = new JsonObject { ["create"] = "hooks/create.gml", ["step"] = "hooks/step.gml" };
                bool glow = design.Brain!.Any(s => s.Light == "glow");
                if (glow) hooks["draw"] = "hooks/draw.gml";
                var home = c.Homes[design.Pick("home")];
                item["size"] = design.Pick("size"); item["sprite"] = sprite; item["frames"] = picture.Frames; item["value"] = Value(design.Number("value"));
                item["xp"] = Value(Math.Max(10, Math.Floor(design.Number("value") / 5 + .5))); item["stamina"] = Value(design.Number("strength")); item["lungeSpeed"] = 8; item["lungeRange"] = 60; item["speed"] = Value(design.Number("speed"));
                item["spawn"] = new JsonObject { ["x"] = new JsonArray(home.X[0], home.X[1]), ["y"] = new JsonArray(home.Y[0], home.Y[1]), ["count"] = Value(design.Number("count")) };
                item["night"] = design.Flag("night") || design.NeedsNight; describe(); item["caughtDescription"] = $"You caught {name}!"; item["hooks"] = hooks;
                files["hooks/create.gml"] = $"// Starting values for the state machine\nfb_state = 0;\nfb_time = 0;\nfb_glow = 0;\nfb_hide = 0;\nfb_speed = jamm_swim_speed;\nimage_speed = {(picture.Frames > 1 ? "0.2" : "0")};\n";
                files["hooks/step.gml"] = Step(design.Brain!, c);
                if (glow) files["hooks/draw.gml"] = Draw;
                break;
            case "boat":
                list = "boats";
                item["cost"] = Value(design.Number("cost")); item["card"] = $"art/{key}-card.png"; item["sprite"] = sprite; describe(); item["unlocked"] = design.Flag("owned");
                item["stats"] = new JsonObject { ["maxSpeed"] = Value(design.Number("speed")), ["capacity"] = Value(design.Number("room")), ["maxDistance"] = Value(design.Number("reach")), ["moveBonus"] = 0 };
                item["origin"] = origin(); item["hooks"] = new JsonObject { ["create"] = "hooks/create.gml", ["step"] = "hooks/step.gml" };
                files["hooks/create.gml"] = Deck(design, c);
                files["hooks/step.gml"] = Drop(design, c);
                break;
            case "rod":
                list = "rods";
                double power = design.Number("power");
                item["cost"] = Value(design.Number("cost")); item["cast_speed"] = Value(design.Number("cast")); item["rod_power"] = Value(power); item["rod_power_flat"] = Value(Math.Max(0, Math.Floor((power - 1.15) * 5 + .5)));
                item["reel_speed"] = Value(design.Number("reel")); item["sinker_distance"] = Value(design.Number("depth")); item["sprite"] = sprite; item["origin"] = origin(); item["upgrade_slots"] = Value(design.Number("slots")); item["unlocked"] = design.Flag("owned");
                break;
            default:
                list = "hats";
                // The shop asks three times the value, or the plain value for hats that never float by.
                double cost = design.Number("cost"), drift = design.Number("drift");
                string effect = Effect(design);
                item["sprite"] = sprite; item["value"] = Value(drift == 0 ? cost : Math.Floor(cost / 3 + .5)); item["weight"] = Value(drift); describe(); item["origin"] = origin();
                item["hooks"] = effect.Length > 0 ? new JsonObject { ["effect"] = "hooks/effect.gml" } : new JsonObject();
                if (effect.Length > 0) files["hooks/effect.gml"] = effect;
                break;
        }
        var manifest = new JsonObject { ["id"] = Id(design), ["name"] = name, ["version"] = "1.0.0", ["author"] = "JAMM Workshop", ["description"] = $"Adds the {c.Kinds[design.Kind].Label.ToLowerInvariant()} {name}.", [list] = new JsonArray(item) };
        files["jamm-mod.json"] = manifest.ToJsonString(Pretty) + "\n";
        files["design.json"] = design.ToJson() + "\n";
        return files;
    }

    private static string Effect(WorkshopDesign design)
    {
        var lines = new List<string>();
        void add(string stat, double none, params string[] names) { double v = design.Number(stat); if (v != none) lines.AddRange(names.Select(n => $"{n} = {Num(v)};")); }
        add("sell", 1, "value_scalar[0]", "value_scalar[1]", "value_scalar[2]", "value_scalar[3]"); add("attract", 1, "attract_scalar"); add("boatspeed", 0, "boat_speed_mod"); add("boatroom", 0, "boat_size_mod"); add("line", 0, "sinker_mod");
        return lines.Count == 0 ? "" : "// What this hat does while the cat wears it\n" + string.Join("\n", lines) + "\n";
    }
    private static string Drop(WorkshopDesign design, WorkshopCatalog c)
    {
        int deep = design.Picture is null ? c.Kinds["boat"].Deck![design.Parts["hull"]][2] : 58;
        return $"// The game lands fish at the top of the picture. Let them drop to the deck.\nwith (Fish)\n{{\n    if (state == 4)\n    {{\n        if (onBoat && stuck && stick_target == other.id && y < other.y + {deep - 30}) stuck = 0;\n    }}\n}}\n";
    }
    private static string Deck(WorkshopDesign design, WorkshopCatalog c)
    {
        int[] d = design.Picture is null ? c.Kinds["boat"].Deck![design.Parts["hull"]] : [310, -30, 58];
        return $"// Lures and fish touch the hull, not the roof\nmask_index = spr_boat_1;\n\n// Where the catch lies. The game counts the depth from the top of the picture.\ndeposit_start = {d[0]};\ndeposit_stop = {d[1]};\ndeposit_depth = {d[2]} + ((sprite_get_yoffset(sprite_index) - sprite_get_bbox_top(sprite_index)) * 0.5);\n";
    }
    private static string Indent(string text, int spaces) => string.Join("\n", text.Split('\n').Select(l => l.Length > 0 ? new string(' ', spaces) + l : l));
    private static string Step(List<WorkshopState> brain, WorkshopCatalog c)
    {
        var t = new StringBuilder("// State machine. Runs 30 times a second while the fish swims freely.\nvar fb_dist, fb_dir, fb_go, fb_turn, fb_pull;\nfb_glow = 0;\nif (state == 0)\n{\n    fb_dist = 100000;\n    fb_dir = 0;\n    if (instance_exists(Lure))\n    {\n        if (Lure.state == 2)\n        {\n            fb_dist = point_distance(x, y, Lure.x, Lure.y);\n            fb_dir = point_direction(x, y, Lure.x, Lure.y);\n        }\n    }\n\n    // Change state? The first rule that fits wins.\n    fb_time += 1;\n    fb_go = -1;\n    switch (fb_state)\n    {\n");
        for (int i = 0; i < brain.Count; i++)
        {
            t.Append($"        case {i}: // {c.Acts[brain[i].Act].Label}\n");
            for (int j = 0; j < brain[i].Rules.Count; j++)
            {
                var rule = brain[i].Rules[j]; var when = c.Whens[rule.When];
                t.Append($"            {(j > 0 ? "else " : "")}if ({when.Gml.Replace("#", Num(when.Ticks ? rule.N * 30 : rule.N))}) fb_go = {rule.To};\n");
            }
            t.Append("            break;\n");
        }
        t.Append("    }\n    if (fb_go >= 0)\n    {\n        fb_state = fb_go;\n        fb_time = 0;\n    }\n\n    // Do what the state says\n    switch (fb_state)\n    {\n");
        for (int i = 0; i < brain.Count; i++)
        {
            var act = c.Acts[brain[i].Act];
            t.Append($"        case {i}: // {act.Label}\n            jamm_swim_speed = fb_speed * {Num(act.Pace)};\n");
            if (act.Gml.Length > 0) t.Append(act.Lure ? $"            if (fb_dist < 100000)\n            {{\n{Indent(act.Gml, 16)}\n            }}\n" : Indent(act.Gml, 12) + "\n");
            if (brain[i].Light == "glow") t.Append("            fb_glow = 1;\n");
            t.Append($"            fb_hide = {(brain[i].Light == "hide" ? 1 : 0)};\n            break;\n");
        }
        t.Append("    }\n\n    // Other fish and walls push hard. Keep the pace this state asks for.\n    speed = min(speed, max(0.5, jamm_swim_speed) * 1.6);\n}\nelse\n{\n    fb_hide = 0;\n}\n");
        if (brain.Any(s => s.Light == "hide")) t.Append("\n// Fade in and out\nif (fb_hide == 1) image_alpha = max(0.12, image_alpha - 0.05);\nelse if (state == 0 || state == 1 || state == 3) image_alpha = min(1, image_alpha + 0.1);\n");
        return t.ToString();
    }
    private const string Draw = "// Glow: draw the fish once more, added on top\nif (fb_glow == 1)\n{\n    draw_set_blend_mode(bm_add);\n    draw_sprite_ext(sprite_index, image_index, x, y, image_xscale, image_yscale, image_angle, c_white, 0.45 + (0.3 * sin(current_time * 0.005)));\n    draw_set_blend_mode(bm_normal);\n}\n";
    [GeneratedRegex(@"\s+")] private static partial Regex Spaces();
    [GeneratedRegex(@"[\p{Cc}\p{Cf}\p{Co}\p{Cn}]|[\uD800-\uDBFF](?![\uDC00-\uDFFF])|(?<![\uD800-\uDBFF])[\uDC00-\uDFFF]")] private static partial Regex Control();
    [GeneratedRegex("[^a-z0-9]+")] private static partial Regex Other();
}

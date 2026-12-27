using System.Text.Json;
using System.Text.Json.Nodes;
using Ked.AssetKeys;

namespace Sa.Core;

internal static class ProjectUsage
{
    private const string Template = "game/template-assets.json";
    private const string Emojis = "game/emojis.json";

    // Keep confirmed locations visible even when another dependency cannot be checked.
    internal static ScriptMatch Complete(string project, UsageSnapshot snapshot, List<ScriptUse> uses, List<ScriptProblem> problems)
    {
        var library = AssetLibrary.Read(project);
        foreach (string problem in library.Problems) problems.Add(new("assets", problem));
        foreach (var stray in library.Strays.Where(s => s.Kind is StrayKind.BrokenPng or StrayKind.UnreadableWav))
            problems.Add(new(AssetProject.Relative(project, stray.File), stray.Reason ?? "자료를 읽을 수 없습니다."));
        if (library.EmojiMotions.Problem is { } why) problems.Add(new(Emojis, why));
        Check(Template, () =>
        {
            var doc = UsageSnapshot.Document(Path.Combine(project, Template));
            if (doc.Count != 3 || doc["format"]?.GetValue<string>() != "ked-template-assets/1"
                || doc["templateId"]?.GetValue<string>() != snapshot.TemplateId || doc["assets"] is not JsonArray assets)
                throw new FormatException("템플릿 ID와 자료 선언을 확인하세요.");
            var seen = new HashSet<AssetKey>();
            foreach (var item in assets)
            {
                var key = UsageSnapshot.Key(item);
                if (!seen.Add(key)) throw new FormatException($"중복 참조 — {key.Kind} {key.Value}");
                uses.Add(Source(key, Template, "템플릿"));
            }
        });

        foreach (var pair in library.EmojiMotions.SpritesByName)
            foreach (var sprite in pair.Value)
                uses.Add(Source(AssetKey.Parse(AssetKind.EmojiImage, sprite), Emojis, pair.Key));

        var motions = new HashSet<(string? Scene, string Name)>();
        ReadMotions("game/motions.json", null);
        foreach (var script in snapshot.Scripts)
        {
            var scene = Path.GetFileNameWithoutExtension(script);
            ReadMotions($"game/script/{scene}.motions.json", scene);
        }

        foreach (var use in uses)
        {
            if (use.Resolved is { } key)
            {
                if (library.Index.Resolve(key) == null)
                    problems.Add(new(use.Where, $"{key.Kind} 자료 누락 — {key.Value}"));
                continue;
            }
            bool known = use.Catalog switch
            {
                "emoji" => library.EmojiMotions.Names.Contains(use.Name, StringComparer.Ordinal),
                "motion" => motions.Contains((null, use.Name)) || motions.Contains((use.Scene, use.Name)),
                "character" or "pose" => uses.Any(other => other.Resolved?.Kind == AssetKind.Portrait
                    && other.File == use.File && other.Line == use.Line && other.Command == use.Command
                    && SameActor(other, use)),
                "stage" or "screen_cover" or "screen_flash" or "screen_noise" or "screen_vignette"
                    or "stage_mask" or "surface_layout" or "char_visual" or "shake" => true,
                _ => false
            };
            if (!known) problems.Add(new(use.Where, $"참조 미확인 — {use.Catalog} {use.Name}"));
        }
        return ScriptMatch.Of(uses, problems);

        void Check(string file, Action action)
        {
            try { action(); }
            catch (Exception e) when (e is JsonException or InvalidOperationException or IOException or FormatException or UnauthorizedAccessException)
            {
                problems.Add(new(file, e.Message));
            }
        }

        void ReadMotions(string file, string? scene)
        {
            string path = Path.Combine(project, file);
            if (!File.Exists(path)) return;
            Check(file, () =>
            {
                var doc = UsageSnapshot.Document(path);
                if (doc["schema"]?.GetValue<string>() != "motions/2" || doc["motions"] is not JsonArray list)
                    throw new FormatException("모션 목록 오류");
                foreach (var motion in list)
                    if (motion?["name"]?.GetValue<string>() is not { Length: > 0 } name
                        || !System.Text.RegularExpressions.Regex.IsMatch(name, @"\A[a-z0-9_]+\z") || !motions.Add((scene, name)))
                        throw new FormatException("모션 이름 누락 또는 중복");
            });
        }
    }

    private static bool SameActor(ScriptUse face, ScriptUse context) =>
        context.Catalog == "character"
            ? face.Character == context.Name
            : face.Character == context.Character && face.Pose == context.Name;

    private static ScriptUse Source(AssetKey key, string file, string source)
    {
        var parts = key.Value.Split('/');
        if (key.Kind == AssetKind.Portrait) return new("face", parts[2], null, file, null, source, parts[0], parts[1], key);
        string catalog = key.Kind switch
        {
            AssetKind.Background => "background", AssetKind.Audio => "audio", AssetKind.CutInPanel => "cutin_panel",
            AssetKind.Popup => "popup", AssetKind.EmojiImage => "emoji_image",
            _ => throw new FormatException("지원하지 않는 자료 종류")
        };
        return new(catalog, key.Value, null, file, null, source, Resolved: key);
    }
}

using Avalonia;
using Avalonia.Markup.Xaml.Styling;
using System.Reflection;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Sa.Core;
using Sa.Core.Tests;

namespace Sa.App.Tests;

public sealed class R03Tests
{
    private sealed class PackageTheoryAttribute : TheoryAttribute
    {
        public PackageTheoryAttribute()
        {
            if (Environment.GetEnvironmentVariable("KED_R03_FIXTURES") == null || Environment.GetEnvironmentVariable("L08_ST") == null
                || Environment.GetEnvironmentVariable("KED_R03_REPOS") == null)
                Skip = "KED_R03_FIXTURES, KED_R03_REPOS, L08_ST 필요";
        }
    }

    [PackageTheory]
    [InlineData("classic", "Starter")]
    [InlineData("classic", "sample-project")]
    [InlineData("cycle", "Starter")]
    [InlineData("cycle", "sample-project")]
    public void ComposeInspectAndNavigate(string variant, string material)
    {
        using Bench bench = new();
        var cli = Environment.GetEnvironmentVariable("L08_ST")!;
        var fixtures = Environment.GetEnvironmentVariable("KED_R03_FIXTURES")!;
        string id = "ked-template-" + variant;
        var package = Path.Combine(Environment.GetEnvironmentVariable("KED_R03_REPOS")!, id, "Builds", "R03", "templates", id, "0.7.2", "template");
        var manifest = Path.Combine(package, "ked-template.json");
        string Hash() => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(manifest)));
        string fingerprint = Hash();
        var source = Path.Combine(package, material);
        var root = Path.Combine(bench.Work, "한글 사본 " + variant);
        foreach (var file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
            FakeProject.AddBytes(root, Path.GetRelativePath(source, file), File.ReadAllBytes(file));
        var projectId = Guid.NewGuid().ToString("N");
        FakeProject.AddFile(root, "ked-project.json", JsonSerializer.Serialize(new
        {
            format = "ked-project/2", projectId, name = "시험 사본",
            template = new { id, version = "0.7.2", fingerprint, contentVersion = 1, saveVersion = 1 }
        }));
        File.WriteAllText(Path.Combine(bench.Work, "st.txt"), cli);
        var query = new StScriptQuery(bench.Work);
        var original = query.Ask(root);
        Assert.True(original.Matched, original.Why);
        Assert.Empty(original.Problems);
        var rows = JsonSerializer.Deserialize<Dictionary<string, string[][]>>(File.ReadAllText(Path.Combine(fixtures, "keys.json")))!;
        foreach (string[] row in rows["valid"])
            FakeProject.AddBytes(root, row[1], row[0] == "Audio" ? FakeWav.Make() : FakePng.Make(row[2] == "school/room" ? 8 : 16, 16));

        string scene = variant == "classic" ? "summer_frequency_01_booth" : "ch_open_ch_open_scene";
        string line = variant == "classic" ? "sf01_001" : "cy_open_001";
        var stage = Path.Combine(root, "story", "staging");
        // Packages omit ownership records. Compose unchanged layers before editing the copy.
        Run("compose", stage);
        var path = Path.Combine(stage, scene + ".yarn");
        string text = File.ReadAllText(path);
        var commands = """
            <<at in bg_spawn bg school/room>>
            <<at in bg_sprite bg night/room>>
            <<at in bgm summer 0.5s>>
            <<at in cast s1 mina a 1>>
            """;
        File.WriteAllText(path, text.Insert(text.IndexOf("<<at in ", StringComparison.Ordinal), commands + "\n"));
        Run("compose", stage);
        string response = Run("assets", root);
        var match = query.Ask(root);
        Assert.True(match.Matched, match.Why);
        Assert.Empty(match.Problems);
        var usage = AssetUsage.Of(match)!;
        foreach (var key in new[] { "school/room", "night/room" })
            Assert.Contains(usage.UsesOf(UseKind.Background, key), u => u.Line == line && u.Scene == scene);
        Assert.Contains(match.Uses, u => u.Resolved?.Value == "mina/a/01" && u.Line == line);
        Assert.Contains(usage.UsesOf(UseKind.Sound, "summer"), u => u.Line == line);
        if (variant == "cycle")
        {
            Assert.Contains(match.Uses, u => u.File == "game/template-assets.json" && u.Resolved?.Value == "seoha/a/01");
            Assert.Contains(usage.UsesOf(UseKind.Background, "harbor"), u => u.File == "game/template-assets.json");
        }
        var library = AssetLibrary.Read(root);
        Assert.Equal(8, library.Backgrounds.Single(p => p.Key == "school/room").Width);
        Assert.Equal(16, library.Backgrounds.Single(p => p.Key == "night/room").Width);

        var replacement = FakeProject.AddBytes(bench.Work, "Room.png", FakePng.Make(24, 16));
        var target = IntakeTarget.Pictures(library, IntakeKind.Background);
        var plan = AssetIntake.Plan(target, [replacement]).WithName(0, "school/room").WithReplace(0, true);
        var placed = Assert.Single(AssetIntake.Apply(plan, new FakeBin(bench.Work).AsOutside()).Placed);
        Assert.NotNull(placed.Destination);
        Assert.Equal("assets/backgrounds/School/Room.PNG", AssetProject.Relative(root, placed.Destination));
        Assert.Equal(24, AssetLibrary.Read(root).Backgrounds.Single(p => p.Key == "school/room").Width);

        if (material == "Starter")
        {
            var outside = new FakeOutside { Bin = new FakeBin(bench.Work) };
            HeadlessUi.Run(() =>
            {
                var w = new MainWindow(root, query, outside);
                w.Show();
                try
                {
                    HeadlessUi.Pump(w.Editor.Matching);
                    Assert.True(w.Editor.OpenAsset("assets/backgrounds/School/Room.PNG"));
                    Dispatcher.UIThread.RunJobs();
                    w.UpdateLayout();
                    w.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "CompactUses")
                        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    w.UpdateLayout();
                    var link = w.GetVisualDescendants().OfType<Button>().First(b => (b.Content as TextBlock)?.Text ==
                        $"{scene} · game/script/{scene}.yarn · {line} · bg_spawn");
                    link.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Assert.Equal(stage, Assert.Single(outside.Opened));
                    Assert.Equal(line, outside.LastLine);
                    var declaration = Path.Combine(root, "game", "template-assets.json");
                    var previous = File.ReadAllText(declaration);
                    File.Delete(declaration);
                    w.Editor.Reload();
                    HeadlessUi.Pump(w.Editor.Matching);
                    w.UpdateLayout();
                    AssertIncomplete(w, outside);
                    File.WriteAllText(declaration, previous);
                }
                finally { w.Close(); }
            });
            HeadlessUi.Run(() => VerifyEditorLine(Path.Combine(bench.Work, "settings.json"),
                outside.Opened[0], outside.LastLine!));
        }

        static void AssertIncomplete(MainWindow w, FakeOutside outside)
        {
            var uses = w.GetVisualDescendants().OfType<Button>().Single(b => b.Name == "CompactUses");
            if (uses.Content as string == "사용처") uses.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            w.UpdateLayout();
            Assert.Contains(w.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("사용처 미확인") == true);
            Assert.Empty(outside.Bin!.Trashed);
        }

        void Reject(string json)
        {
            var rejected = StAssetsOutput.Read(0, json, "", root);
            Assert.False(rejected.Matched);
            if (material != "Starter") return;
            HeadlessUi.Run(() =>
            {
                var outside = new FakeOutside { Bin = new FakeBin(bench.Work) };
                var w = new MainWindow(root, new FakeScripts(rejected), outside);
                w.Show();
                try
                {
                    HeadlessUi.Pump(w.Editor.Matching);
                    w.UpdateLayout();
                    AssertIncomplete(w, outside);
                }
                finally { w.Close(); }
            });
        }
        Reject(response.Replace(projectId, Guid.NewGuid().ToString("N")));
        Reject(response[..^4]);
        var yarn = Path.Combine(root, "game", "script", scene + ".yarn");
        string playback = File.ReadAllText(yarn);
        File.WriteAllText(yarn, playback.Replace("bgm summer", "bgm audio/summer"));
        Reject(response);
        Assert.False(query.Ask(root).Matched);
        File.WriteAllText(yarn, playback);
        Assert.NotNull(AssetUsage.Of(query.Ask(root)));
        Assert.Equal(fingerprint, Hash());

        string Run(string command, string folder)
        {
            var info = new ProcessStartInfo(cli)
            {
                UseShellExecute = false, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8,
                ArgumentList = { command, folder, "--json" }
            };
            using var process = Process.Start(info)!;
            var output = process.StandardOutput.ReadToEndAsync();
            if (!process.WaitForExit(30000)) { process.Kill(true); throw new TimeoutException(command); }
            string json = output.GetAwaiter().GetResult();
            Assert.True(process.ExitCode == 0, json);
            return json;
        }
    }

    // Use the delivered editor's actual argument parser and line selection without changing desktop settings.
    private static void VerifyEditorLine(string settings, string stage, string line)
    {
        var assembly = Assembly.LoadFrom(Path.Combine(Environment.GetEnvironmentVariable("KED_R03_REPOS")!,
            "ked-story-tools", "src", "St.App", "bin", "Release", "net10.0", "St.App.dll"));
        var resources = Application.Current!.Resources;
        var tokens = new ResourceInclude(new Uri("avares://St.App/"))
            { Source = new Uri("avares://St.App/Themes/ClearSky/Tokens.axaml") };
        resources.MergedDictionaries.Add(tokens);
        resources.Add("UiFont", Avalonia.Media.FontFamily.Default);
        try { OpenEditor(assembly, settings, stage, line); }
        finally
        {
            resources.Remove("UiFont");
            resources.MergedDictionaries.Remove(tokens);
        }
    }

    private static void OpenEditor(Assembly assembly, string settings, string stage, string line)
    {
        var app = assembly.GetType("St.App.App", true)!;
        var window = assembly.GetType("St.App.MainWindow", true)!;
        string[] args = [stage, "--line", line];
        object? Parse(string name) => app.GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [args]);
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        var editor = (Window)Activator.CreateInstance(window, flags, null,
            [settings, Parse("StartPath"), Parse("StartLine"), true], null)!;
        try
        {
            editor.Show();
            var selected = window.GetProperty("SelectedLine", flags)!.GetValue(editor);
            Assert.NotNull(selected);
            Assert.Equal(line, selected.GetType().GetProperty("Id")!.GetValue(selected));
        }
        finally { editor.Close(); }
    }
}

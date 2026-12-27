using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using Sa.Core;

namespace Sa.App;

public sealed partial class AssetsView
{
    private RemovalTarget? _replacement;
    private bool _pickingReplacement;
    private ContentControl? _replacementUses;

    private RemovalTarget? SelectedReplacement()
    {
        if (_library == null || _disposed || _sheet.IsVisible || _finder.IsVisible) return null;
        var file = ActiveFile(_library);
        if (file == null) return null;
        if (IsCompact) return _browser?.SelectedTarget is { } entry && entry.Path == file ? entry : null;
        if (SelectedTab == 1 && _pictures.Selected.Count > 1) return null;
        return _removables.Values.FirstOrDefault(t => t.Path == file &&
            t.Kind is RemovalKind.Sound or RemovalKind.Expression or RemovalKind.Picture);
    }

    private static bool CanReplace(string file)
    {
        try
        {
            return (File.GetAttributes(file) & (FileAttributes.Directory | FileAttributes.ReadOnly | FileAttributes.ReparsePoint)) == 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return false; }
    }

    private Button ReplaceButton(string title, string name)
    {
        var button = ActionButton(title, async () => await ReplaceAsset());
        button.Name = name;
        ToolTip.SetTip(button, "선택한 자료와 같은 키로 교체합니다. 파일 하나를 미리보기에 놓아도 됩니다.");
        return button;
    }

    private async Task ReplaceAsset()
    {
        if (_pickingReplacement || SelectedReplacement() is not { } selected) return;
        var project = _library!.Project;
        if (!CanReplace(selected.Path)) { SetStatus("선택한 파일을 교체할 수 없습니다."); return; }
        _pickingReplacement = true;
        try
        {
            bool sound = selected.Kind == RemovalKind.Sound;
            var files = await PickFilesAsync(sound ? "교체할 WAV 선택" : "교체할 PNG 선택", sound, multiple: false);
            if (files.Count == 0 || _library?.Project != project || SelectedReplacement()?.Path != selected.Path) return;
            PrepareReplacement(selected, files);
        }
        finally { _pickingReplacement = false; }
    }

    // Only the selected file consumes a drop. Other rows keep their parent import route.
    private void ReplacementDrop(Control control, string? row = null)
    {
        DragDrop.SetAllowDrop(control, true);
        void Route(DragEventArgs e, bool commit)
        {
            if (SelectedReplacement() is not { } target || row != null && row != target.Path) return;
            e.Handled = true;
            var items = e.DataTransfer.TryGetFiles();
            if (items is not [IStorageFile file] || file.TryGetLocalPath() is not { } path)
            {
                e.DragEffects = DragDropEffects.None;
                if (commit) SetStatus("교체할 파일 하나만 놓으세요.");
                return;
            }
            e.DragEffects = DragDropEffects.Copy;
            if (commit) PrepareReplacement(target, [path]);
        }
        control.AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            Route(e, false);
            if (e.Handled && IsCompact) _browser?.HighlightReplacement(e.DragEffects == DragDropEffects.Copy);
        });
        control.AddHandler(DragDrop.DragLeaveEvent, (_, _) => _browser?.HighlightReplacement(null));
        control.AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            _browser?.HighlightReplacement(null);
            Route(e, true);
        });
    }

    private void PrepareReplacement(RemovalTarget selected, IReadOnlyList<string> files)
    {
        if (_library is not { } library || _sheet.IsVisible) return;
        if (files.Count != 1) { SetStatus("교체할 파일 하나만 선택하세요."); return; }
        if (!CanReplace(selected.Path)) { SetStatus("선택한 파일을 교체할 수 없습니다."); return; }
        if (string.Equals(Path.GetFullPath(files[0]), selected.Path, StringComparison.OrdinalIgnoreCase))
        {
            SetStatus("같은 파일입니다. 다른 파일을 선택하세요.");
            return;
        }
        var target = selected.Kind switch
        {
            RemovalKind.Sound => IntakeTarget.Sounds(library),
            RemovalKind.Expression => IntakeTarget.Outfit(library.Characters.Single(c => c.Key == selected.Character), selected.Outfit!),
            RemovalKind.Picture => IntakeTarget.Pictures(library, selected.Use switch
            {
                UseKind.Background => IntakeKind.Background, UseKind.Popup => IntakeKind.Popup,
                UseKind.CutInPanel => IntakeKind.CutInPanel, _ => IntakeKind.Emoji
            }),
            _ => null
        };
        if (target == null || target.Project != library.Project) return;
        var plan = AssetIntake.Plan(target, files).WithName(0, selected.Key).WithReplace(0, true);
        var item = plan.Items.Single();
        if (item.State == IntakeState.Blocked) { SetStatus(item.Why ?? "지원하지 않는 파일입니다."); return; }
        if (item.Existing != selected.Path || item.PreviousHash == null || item.SourceHash == null)
        {
            SetStatus("파일을 읽을 수 없습니다. 새로 고침 후 다시 시도하세요.");
            return;
        }
        if (item.PreviousHash == item.SourceHash) { SetStatus("내용이 같은 파일입니다. 기존 파일을 유지했습니다."); return; }
        if (target.Kind == IntakeKind.Sound) Listen(p => p.Stop());
        _replacement = selected;
        _intake = plan;
        ShowReplacement(plan, selected);
    }

    private void ShowReplacement(IntakePlan plan, RemovalTarget selected)
    {
        var item = plan.Items[0];
        bool narrow = Bounds.Width < 540;
        bool sound = plan.Target.Kind == IntakeKind.Sound;
        IntakeSheet = new("자료 교체", null, null,
            [new(item.SourceName, item.Name, item.State, null, null, true)], 1);
        var confirm = ActionButton("교체하기", () =>
        {
            if (_intake == plan) ConfirmIntake();
        });
        confirm.Name = "ConfirmReplacement";
        confirm.Classes.Add("accent");
        confirm.IsEnabled = sound;
        var cancel = ActionButton("취소", CloseSheet);
        cancel.Name = "CancelReplacement";
        var warning = Hint("기존 파일은 휴지통으로 이동합니다. 새 파일의 이용 조건을 확인하세요.");
        Control Card(string heading, string file, string hash, bool incoming)
        {
            var parts = new StackPanel { Spacing = 4 };
            var headingLabel = Caption(heading, 12);
            headingLabel.Foreground = incoming ? SilverStyle.Brush("#146559") : SilverStyle.Muted;
            parts.Children.Add(headingLabel);
            string description;
            if (sound)
            {
                description = WavHeader.TryRead(file, out var audio, out _) ?
                    $"{audio!.LengthText}\n{audio.FormatText}" : "WAV 읽기 실패";
            }
            else
            {
                var image = Thumbnails.Create(file, narrow ? 88 : 218, narrow ? 68 : 136, 480, ok =>
                {
                    if (!incoming || _intake != plan) return;
                    confirm.IsEnabled = ok;
                    if (!ok) warning.Text = "새 그림을 읽지 못했습니다. 다른 PNG 파일을 선택하세요.";
                }, hash.ToLowerInvariant());
                image.Name = incoming ? "IncomingImage" : "CurrentImage";
                parts.Children.Add(image);
                description = PngHeader.TryReadSize(file, out int width, out int height) ? $"{width} × {height}" : "크기 미확인";
            }
            var name = Caption(Path.GetFileName(file), 12);
            ToolTip.SetTip(name, file);
            parts.Children.Add(name);
            parts.Children.Add(Hint(description));
            return new Border
            {
                Background = incoming ? SilverStyle.Brush("#E3F2ED") : SilverStyle.Shell,
                Padding = new Thickness(7), CornerRadius = new CornerRadius(5), Child = parts
            };
        }

        var header = new StackPanel { Spacing = 4, Margin = new Thickness(0, 0, 0, 9), Children =
        {
            SheetTitle(sound ? "오디오 교체" : "그림 교체"),
            Hint($"경로 유지 · {AssetProject.Relative(plan.Target.Project, selected.Path)}")
        }};
        _replacementUses = new ContentControl { Content = ReferenceList(selected) };
        var details = new StackPanel { Spacing = 8, Children =
        {
            Columns("*,*", Card("현재 파일", selected.Path, item.PreviousHash!, false),
                Card("새 파일", item.Source, item.SourceHash!, true)),
            OriginInfo(selected.Path, replacing: true),
            Caption("같이 바뀌는 사용처", 13), _replacementUses, warning
        }};
        var foot = Footer(cancel, confirm);
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(foot, Dock.Bottom);
        var panel = new DockPanel { Name = "ReplacementPanel", Children = { header, foot, Scroll(details) } };
        panel.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            CloseSheet();
        };
        _sheet.Child = new Border
        {
            Background = SheetBrush, BorderBrush = LineBrush, BorderThickness = new Thickness(1),
            Padding = new Thickness(narrow ? 10 : 18), Margin = new Thickness(narrow ? 6 : 22),
            CornerRadius = new CornerRadius(8), MaxWidth = 560, VerticalAlignment = VerticalAlignment.Center, MaxHeight = sound ? 430 : 550,
            Child = panel
        };
        _sheet.IsVisible = true;
        cancel.Focus();
    }
}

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
    private static readonly IBrush DropBrush = new SolidColorBrush(Color.Parse("#FF3B8DE0"));
    private static readonly IBrush DropFill = new SolidColorBrush(Color.Parse("#223B8DE0"));
    private static readonly IBrush ScrimBrush = new SolidColorBrush(Color.Parse("#B0000000"));
    private static readonly IBrush SheetBrush = new SolidColorBrush(Color.Parse("#FFFAFAF8"));
    private static readonly IBrush OkBrush = new SolidColorBrush(Color.Parse("#FF15654A"));

    private readonly Border _sheet = new() { IsVisible = false, Background = ScrimBrush };

    private static readonly IBrush LineBrush = SilverStyle.Line;
    internal Func<FilePickerOpenOptions, Task<IReadOnlyList<string>>>? IntakePicker { get; set; }
    internal IntakePlan? IntakeSheet => _intake;
    private IntakePlan? _intake;

    private void CloseSheet()
    {
        _intake = null;
        _replacement = null;
        _replacementUses = null;
        _sheet.Child = null;
        _sheet.IsVisible = false;
        _body.IsEnabled = true;
    }

    private void ConfirmIntake()
    {
        if (_disposed || _intake is not { PlaceCount: > 0 } plan || _library?.Project != plan.Target.Project) return;
        var replacement = _replacement;
        if (replacement != null && (!CanReplace(replacement.Path) || SelectedFile != replacement.Path))
        {
            CloseSheet();
            SetStatus("선택한 파일이 바뀌었습니다. 다시 확인하세요.");
            return;
        }

        if (IntakeLocked)
        {
            CloseSheet();
            SetStatus("완본 편집을 종료한 뒤 소재를 추가하거나 교체하세요.");
            return;
        }
        if (replacement != null) ReleaseSound();
        var result = AssetIntake.Apply(plan, _outside);
        CloseSheet();
        if (_browser is not { } browser)
        {
            FinishShelfIntake(plan, result, replacement != null);
            return;
        }
        if (replacement != null)
        {
            browser.RevealPreview();
            Reload(result.Placed.Count == 1 ? "교체 완료 · 게임에서 같은 장면을 다시 재생해 확인하세요."
                : result.Describe(plan.Target.Label));
            return;
        }

        var status = $"{plan.Target.Label} {result.Placed.Count}개 가져옴 · {result.Skipped.Count}개 건너뜀 · {result.Failed.Count}개 실패";
        if (result.Placed.FirstOrDefault() is { } added)
        {
            browser.RevealPreview();
            if (browser.HasSearch) status = "검색 해제 · " + status;
            Reload(status, added.Destination);
        }
        else SetStatus(status);
        if (result.Failed.Count > 0) browser.OfferRetry(plan.Target.Kind, result);
    }

    private static Border DropZone(Control content, Action<IReadOnlyList<string>> take)
    {
        IBrush rest = Brushes.Transparent;
        Border zone = new()
        {
            Child = content,
            BorderThickness = new Thickness(2),
            BorderBrush = rest,
            CornerRadius = new CornerRadius(6),
            Padding = new Thickness(6),
        };

        DragDrop.SetAllowDrop(zone, true);

        void Light(bool on)
        {
            zone.BorderBrush = on ? DropBrush : rest;
            zone.Background = on ? DropFill : null;
        }

        zone.AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            bool files = e.DataTransfer.TryGetFiles() is { Length: > 0 };
            e.DragEffects = files ? DragDropEffects.Copy : DragDropEffects.None;
            Light(files);
            e.Handled = true;
        });
        zone.AddHandler(DragDrop.DragLeaveEvent, (_, _) => Light(false));
        zone.AddHandler(DragDrop.DropEvent, (_, e) =>
        {
            Light(false);

            if (e.DataTransfer.TryGetFiles() is { } items)
            {
                List<string> files = [.. items.Select(item => item.TryGetLocalPath()).OfType<string>()];

                if (files.Count > 0)
                {
                    take(files);
                }
            }

            e.Handled = true;
        });

        return zone;
    }

    private async Task<IReadOnlyList<string>> PickFilesAsync(string title, bool sounds, bool multiple = true)
    {
        if (_owner is not { } owner) return [];
        var options = new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = multiple,
            FileTypeFilter = [sounds ? new FilePickerFileType("WAV") { Patterns = ["*.wav"] } : new FilePickerFileType("PNG") { Patterns = ["*.png"] }],
        };
        if (IntakePicker != null) return await IntakePicker(options);
        IReadOnlyList<IStorageFile> files = await owner.StorageProvider.OpenFilePickerAsync(options);
        if (_owner != owner) return [];
        return [.. files.Select(file => file.TryGetLocalPath()).OfType<string>()];
    }

    private static TextBlock SheetTitle(string text) => new() { Text = text, FontSize = 16, FontWeight = FontWeight.SemiBold };

    private static Control Footer(Button cancel, Button confirm)
        => new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0), Children = { cancel, confirm } };
}

using Avalonia.Controls;
using Avalonia.Layout;
using Sa.Core;

namespace Sa.App;

public sealed partial class MainWindow
{
    // 각 인물은 독립된 이력을 갖는다. 외부 편집을 발견하면 해당 인물의 이력만 폐기한다.
    private sealed record Change(string? Before, string? After);
    private sealed class History
    {
        public readonly List<Change> Done = [];
        public readonly Stack<Change> Redo = [];
        public string? Expected;
    }

    private readonly Dictionary<string, History> _histories = [];
    private Button? _undo, _redo;
    private TextBlock? _saveLabel;
    private bool _dragging, _mergeDrag;

    internal void BeginGesture()
    {
        FlushCharacterEdit();
        _dragging = true;
        _mergeDrag = false;
    }

    internal void EndGesture()
    {
        if (!_dragging) return;
        FlushCharacterEdit();
        _dragging = _mergeDrag = false;
    }

    private Control HistoryBar()
    {
        _undo = ActionButton("실행 취소", () => TraverseHistory(false));
        _redo = ActionButton("다시 실행", () => TraverseHistory(true));
        StudioStyle.WithIcon(StudioStyle.Quiet(_undo), StudioStyle.Undo);
        StudioStyle.WithIcon(StudioStyle.Quiet(_redo), StudioStyle.Redo);
        _undo.FontSize = _redo.FontSize = StudioStyle.Detail;
        ToolTip.SetTip(_undo, "인물 설정 실행 취소 (Ctrl+Z)");
        ToolTip.SetTip(_redo, "다시 실행 (Ctrl+Y)");
        _saveLabel = Hint("");
        _saveLabel.VerticalAlignment = VerticalAlignment.Center;
        _saveLabel.HorizontalAlignment = HorizontalAlignment.Right;
        ShowHistory(_edit?.Editable != true ? "읽기 전용" : CharacterDetail?.Sheet.FileSeverity != null ? "기본값" : "저장됨");
        return Columns("Auto,Auto,*", _undo, _redo, _saveLabel);
    }

    private void ShowHistory(string label)
    {
        if (_undo == null || _redo == null || _saveLabel == null || _edit == null) return;
        _saveLabel.Text = label;
        _saveLabel.Foreground = label switch
        {
            "저장 실패" => WrongBrush,
            "저장 대기" => LookBrush,
            _ => StudioStyle.Muted
        };
        ToolTip.SetTip(_saveLabel, CharacterDetail?.Sheet.FileLine);
        _histories.TryGetValue(_edit.Key, out var history);
        _undo.IsEnabled = _editPending || history?.Done.Count > 0;
        _redo.IsEnabled = !_editPending && history?.Redo.Count > 0;
    }

    private void Remember(string key, string? before, string? after)
    {
        if (!_histories.TryGetValue(key, out var history) || history.Expected != before)
            _histories[key] = history = new();
        if (_mergeDrag && history.Done.Count > 0)
            history.Done[^1] = history.Done[^1] with { After = after };
        else
            history.Done.Add(new(before, after));
        if (history.Done.Count > 80) history.Done.RemoveAt(0);
        history.Expected = after;
        history.Redo.Clear();
        _mergeDrag = _dragging;
    }

    internal void TraverseHistory(bool redo)
    {
        EndGesture();
        if (FlushCharacterEdit() is not (null or CharacterWriteOutcome.Written or CharacterWriteOutcome.Same)) return;
        if (_library == null || _edit is not { } edit || !_histories.TryGetValue(edit.Key, out var history)) return;
        Change? change = redo ? history.Redo.FirstOrDefault() : history.Done.LastOrDefault();
        if (change == null) return;
        var character = _library.Characters.First(c => c.Key == edit.Key);
        string file = Path.Combine(character.Folder, AssetProject.CharacterFileName);
        string? snapshot = redo ? change.After : change.Before;
        CharacterWrite result = CharacterFile.Restore(file, history.Expected, snapshot, _outside);
        if (result.Outcome is not (CharacterWriteOutcome.Written or CharacterWriteOutcome.Same))
        {
            if (result.Outcome == CharacterWriteOutcome.ChangedOutside) Load(_library.Project);
            SetStatus(result.Describe(AssetProject.Relative(_library.Project, file)));
            return;
        }

        if (redo) history.Done.Add(history.Redo.Pop());
        else
        {
            history.Done.RemoveAt(history.Done.Count - 1);
            history.Redo.Push(change);
        }
        history.Expected = snapshot;
        RefreshAfterOwnWrite(edit.Key);
        ShowCharacter();
        SetStatus($"{edit.Key} · {(redo ? "다시 실행" : "실행 취소")} 완료");
    }
}

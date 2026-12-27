using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Sa.Core;

namespace Sa.App;

public sealed partial class AssetsView
{
    private void ShowCompactIntake(IntakePlan initial, IReadOnlyDictionary<string, string>? errors = null)
    {
        var plan = initial;
        int decoding = 0;
        var target = plan.Target;
        var title = SheetTitle($"{target.Label} 추가");
        var path = Hint("");
        var rows = new StackPanel { Spacing = 6 };
        var states = new List<TextBlock>();
        var add = ActionButton("추가", () =>
        {
            if (_intake == plan) ConfirmIntake();
        });
        add.Name = "ConfirmAdd";
        add.Classes.Add("accent");
        var cancel = ActionButton("취소", CloseSheet);
        cancel.Name = "CancelAdd";
        var count = Hint("");
        var note = Hint("");
        var header = new StackPanel { Spacing = 5, Margin = new Thickness(0, 0, 0, 8) };
        var kinds = new[] { IntakeKind.Popup, IntakeKind.CutInPanel, IntakeKind.Emoji };
        if (kinds.Contains(target.Kind))
        {
            title.Text = "그림 추가";
            var kind = new ComboBox
            {
                Name = "AddKind", ItemsSource = new[] { "팝업", "컷인 판", "이모지" },
                SelectedIndex = Array.IndexOf(kinds, target.Kind), MinWidth = 110
            };
            kind.SelectionChanged += (_, _) =>
            {
                if (_intake == plan && kind.SelectedIndex >= 0 && _library != null)
                    Update(plan.WithPictureKind(_library, kinds[kind.SelectedIndex]));
            };
            header.Children.Add(Columns("*,Auto", title, kind));
        }
        else header.Children.Add(title);
        header.Children.Add(path);
        header.Children.Add(note);

        for (int i = 0; i < plan.Items.Count; i++)
        {
            int index = i;
            var item = plan.Items[i];
            var source = Caption(item.SourceName, 13);
            ToolTip.SetTip(source, item.Source);
            var name = new TextBox
            {
                Name = $"AddName{i}", Text = item.Name, FontSize = 13, Padding = new Thickness(5, 3),
                PlaceholderText = "저장 이름"
            };
            name.TextChanging += (_, _) =>
            {
                if (_intake == plan) Update(plan.WithName(index, name.Text ?? ""));
            };
            var state = Hint("");
            states.Add(state);
            var fields = new StackPanel { Spacing = 4 };
            if (item.SourceHash != null && item.Width > 0)
            {
                decoding++;
                var image = Thumbnails.Create(item.Source, 40, 28, 96, ok =>
                {
                    if (_intake != plan) return;
                    decoding--;
                    Update(ok ? plan : plan.WithInputProblem(index, "그림을 읽을 수 없습니다. PNG를 확인하세요."));
                }, item.SourceHash.ToLowerInvariant());
                fields.Children.Add(Columns("40,*", image, source));
            }
            else fields.Children.Add(source);
            if (errors?.GetValueOrDefault(item.Source) is { } reason)
                fields.Children.Add(Hint("이전 실패 · " + reason));
            if (item.SourceHash != null)
                fields.Children.Add(Columns("*,Auto", name, Caption(target.Extension, 12)));
            fields.Children.Add(state);
            rows.Children.Add(new Border
            {
                Background = SilverStyle.Shell, CornerRadius = new CornerRadius(5),
                Padding = new Thickness(8), Child = fields
            });
        }

        void Update(IntakePlan next)
        {
            plan = _intake = next;
            IntakeSheet = new(plan.Title, plan.Notice, null,
                [.. plan.Items.Select(i => new IntakeRowView(i.SourceName, i.Name, i.State, i.Why, i.Note, false))],
                plan.PlaceCount);
            path.Text = "저장 위치 · " + AssetProject.Relative(plan.Target.Project, plan.Target.Folder) + "/";
            note.Text = plan.Target.Kind == IntakeKind.Emoji
                ? "이미지만 추가합니다. 동작은 Character Rig에서 설정하세요. 중복은 건너뜁니다."
                : "기존 파일은 유지합니다. 이름이 같으면 건너뜁니다.";
            for (int i = 0; i < states.Count; i++)
            {
                var item = plan.Items[i];
                var state = states[i];
                (state.Text, state.Foreground) = item.State switch
                {
                    IntakeState.Add => ($"추가 · {item.Name}{plan.Target.Extension}", OkBrush),
                    IntakeState.Exists => ("건너뜀 · 다른 이름으로 추가 가능", LookBrush),
                    _ => ($"추가 불가 · {item.Why}", WrongBrush)
                };
            }
            count.Text = $"전체 {plan.Items.Count}개 · 건너뜀 {plan.Items.Count(i => i.State == IntakeState.Exists)}개 · 불가 {plan.Items.Count(i => i.State == IntakeState.Blocked)}개";
            add.Content = decoding > 0 ? "확인 중…" : $"{plan.PlaceCount}개 추가";
            add.IsEnabled = decoding == 0 && plan.PlaceCount > 0;
        }

        Update(plan);
        var footer = new StackPanel { Margin = new Thickness(0, 6, 0, 0), Children = { count, Footer(cancel, add) } };
        DockPanel.SetDock(header, Dock.Top);
        DockPanel.SetDock(footer, Dock.Bottom);
        var panel = new DockPanel { Children = { header, footer, Scroll(rows) } };
        panel.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Escape) return;
            e.Handled = true;
            CloseSheet();
        };
        _sheet.Child = new Border
        {
            Background = SheetBrush, BorderBrush = LineBrush, BorderThickness = new Thickness(1),
            Padding = new Thickness(10), Margin = new Thickness(6), CornerRadius = new CornerRadius(8),
            MaxWidth = 460, MaxHeight = 680, VerticalAlignment = VerticalAlignment.Center, Child = panel
        };
        _sheet.IsVisible = true;
        cancel.Focus();
    }
}

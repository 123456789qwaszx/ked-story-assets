using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Sa.Core;

namespace Sa.App;

public sealed partial class AssetsView
{
    private Control BuildPlacement(Character character)
    {
        var edit = _edit!;
        var stage = new Canvas { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, ClipToBounds = true, Background = Surface, Name = "PlacementStage" };
        var host = new Grid { Background = Brushes.Black, ClipToBounds = true, Children = { stage } };
        var background = new ContentControl { ClipToBounds = true };
        var figure = new Border { Cursor = new Cursor(StandardCursorType.SizeAll) };
        var vertical = new Border { Width = 1, Background = Brushes.White, Opacity = 0.42 };
        var horizontal = new Border { Height = 1, Background = Brushes.White, Opacity = 0.42 };
        var scaleGrip = new Border { Name = "ScaleGrip", Width = 16, Height = 16, Background = SilverStyle.Brush("#F4DC37"), CornerRadius = new CornerRadius(3),
            BorderBrush = Surface, BorderThickness = new Thickness(2), Cursor = new Cursor(StandardCursorType.SizeNorthSouth) };
        var marker = new Border { Name = "EmojiGrip", Width = 18, Height = 18, Background = SilverStyle.Brush("#EE8834"), CornerRadius = new CornerRadius(9),
            BorderBrush = Surface, BorderThickness = new Thickness(2), Cursor = new Cursor(StandardCursorType.SizeAll) };
        ToolTip.SetTip(scaleGrip, "위아래로 드래그해 배율 조절");
        ToolTip.SetTip(marker, "드래그해 이모지 기준점 설정");
        stage.Children.AddRange(new Control[] { background, figure, vertical, horizontal, scaleGrip, marker });
        bool own = false;
        var target = ActionButton("", () => SetScope(own ? 0 : 1));
        target.Name = "PlacementScope";
        target.Background = Active;
        var guides = new CheckBox { Content = "안내선", IsChecked = true, FontSize = 12 };
        var value = Caption("", 12);
        var fit = ActionButton("높이 맞춤", () =>
        {
            if (own && _standOutfit?.SelectedItem is string key && _outfitRows.ContainsKey(key)) PressOutfitFit(key);
            else PressFit();
        });
        fit.Name = "PlacementFit";
        var note = Hint("인물 이동 · 노란 사각형 배율 · 주황 점 이모지");
        note.TextTrimming = TextTrimming.CharacterEllipsis;
        note.TextWrapping = TextWrapping.NoWrap;
        var bar = Columns("Auto,*,Auto,Auto", target, value, guides, fit);
        var panel = new DockPanel();
        DockPanel.SetDock(bar, Dock.Top);
        DockPanel.SetDock(note, Dock.Bottom);
        note.Margin = new Thickness(0, 5, 0, 0);
        panel.Children.AddRange(new Control[] { bar, note, host });
        PlacementFrame frame = default;
        Expression? face = null;
        string? backgroundFile = null;
        Point2 emoji = default;
        string outfit = "";

        void Update()
        {
            if (!_placementMode || _edit != edit || _standOutfit?.SelectedItem is not string key) return;
            outfit = key;
            var selected = character.Outfits.First(o => o.Key == outfit).Expressions
                .FirstOrDefault(f => f.Code == _standExpression?.SelectedItem as string);
            if (selected == null) return;
            bool canOverride = _outfitRows.ContainsKey(outfit);
            own = canOverride && (_scope == 1 || (_scope == 2 && (edit.AnchorOf(outfit) != null || edit.OutfitEmoji.ContainsKey(outfit))));
            target.IsEnabled = canOverride;
            target.Content = own ? $"의상 {outfit}만 ⇄" : "인물 공통 ⇄";
            ToolTip.SetTip(target, canOverride ? "인물 기본값 / 현재 의상 전환" : "인물 기본값에 적용");
            var offset = own ? edit.OffsetFor(outfit) : new Point2(edit.OffsetX, edit.OffsetY);
            double scale = own ? edit.ScaleFor(outfit) : edit.Scale;
            emoji = edit.EmojiFor(own ? outfit : null);
            value.Text = $"저장 배율 {scale:0.##%}   X {offset.X:0.#}   Y {offset.Y:0.#}";
            ToolTip.SetTip(value, value.Text);
            bool overridden = !own && (edit.AnchorOf(key) != null || edit.OutfitEmoji.ContainsKey(key));
            note.Text = !edit.Editable ? "인물 파일 오류 · 읽기 전용" : overridden
                ? "기본값 미리보기 · Player에서는 이 의상의 개별 설정이 우선합니다."
                : "인물 이동   ·   노란 사각형 배율   ·   주황 점 이모지   ·   최종 확인은 Player에서";
            stage.IsEnabled = fit.IsEnabled = edit.Editable;
            if (host.Bounds.Width <= 0 || host.Bounds.Height <= 0) return;
            frame = PlacementFrame.Fit(host.Bounds.Width, host.Bounds.Height);
            double w = stage.Width = background.Width = PlacementFrame.Width * frame.Pixel;
            double h = stage.Height = background.Height = PlacementFrame.Height * frame.Pixel;
            var bg = _library!.Backgrounds.FirstOrDefault(p => p.Key == _standBackground);
            if (backgroundFile != bg?.File)
            {
                backgroundFile = bg?.File;
                if (bg != null)
                {
                    var image = Thumbnails.Create(bg.File, w, h, 1920);
                    image.Stretch = Stretch.UniformToFill;
                    background.Content = image;
                }
                else background.Content = null;
            }
            if (background.Content is Image bgImage) { bgImage.Width = w; bgImage.Height = h; }
            if (face != selected)
            {
                face = selected;
                var image = Thumbnails.Create(face.File, face.Width, face.Height, 2048);
                image.Stretch = Stretch.Fill;
                image.ClearValue(WidthProperty);
                image.ClearValue(HeightProperty);
                figure.Child = image;
            }
            double width = figure.Width = face.Width * scale * frame.Pixel;
            double height = figure.Height = face.Height * scale * frame.Pixel;
            var center = frame.ImageCenter(offset, scale);
            Canvas.SetLeft(figure, center.X - width / 2);
            Canvas.SetTop(figure, center.Y - height / 2);
            bool show = guides.IsChecked == true;
            vertical.IsVisible = horizontal.IsVisible = show;
            vertical.Height = h;
            horizontal.Width = w;
            Canvas.SetLeft(vertical, w / 2);
            Canvas.SetTop(horizontal, h / 2);
            void Grip(Border item, Point2 pos)
            {
                item.IsVisible = show && edit.Editable;
                Canvas.SetTop(item, Math.Clamp(pos.Y - item.Height / 2, 0, Math.Max(0, h - item.Height)));
                Canvas.SetLeft(item, Math.Clamp(pos.X - item.Width / 2, 0, Math.Max(0, w - item.Width)));
            }
            Grip(scaleGrip, new Point2(center.X + width / 2, center.Y - height / 2));
            Grip(marker, frame.Screen(emoji));
        }

        host.SizeChanged += (_, _) => Update();
        guides.IsCheckedChanged += (_, _) => Update();
        _updatePlacement = Update;
        Control? drag = null;
        Point start = default;
        Point2 origin = default;
        double initialScale = 1;
        string prefix = "";
        bool moved = false;
        stage.PointerPressed += (_, e) =>
        {
            if (face == null || frame.Pixel <= 0 || !edit.Editable || !e.GetCurrentPoint(stage).Properties.IsLeftButtonPressed) return;
            moved = false;
            BeginGesture();
            if (_edit != edit) { EndGesture(); return; }
            drag = e.Source == scaleGrip ? scaleGrip : e.Source == marker ? marker : figure;
            prefix = own ? $"옷 {outfit} " : "";
            origin = drag == marker ? emoji : own ? edit.OffsetFor(outfit) : new Point2(edit.OffsetX, edit.OffsetY);
            initialScale = own ? edit.ScaleFor(outfit) : edit.Scale;
            start = e.GetPosition(stage);
            e.Pointer.Capture(stage);
            e.Handled = true;
        };
        stage.PointerMoved += (_, e) =>
        {
            if (drag == null || face == null || _edit != edit || frame.Pixel <= 0) return;
            Vector delta = e.GetPosition(stage) - start;
            if (!moved && delta.Length < 0.1) return;
            moved = true;
            if (drag == scaleGrip) SetEditorNumber(prefix + "배율", frame.Resize(initialScale, delta.Y, face.Height));
            else
            {
                var p = frame.Move(origin, delta.X, delta.Y);
                string field = prefix + (drag == marker ? "이모지" : "자리");
                if (drag == marker) SetEditorToggle(field, true);
                SetEditorNumber(field + " x", p.X);
                SetEditorNumber(field + " y", p.Y);
            }
        };
        void Finish()
        {
            if (drag == null) return;
            drag = null;
            EndGesture();
        }
        stage.PointerReleased += (_, e) => { Finish(); e.Pointer.Capture(null); };
        stage.PointerCaptureLost += (_, _) => Finish();
        return panel;
    }
}

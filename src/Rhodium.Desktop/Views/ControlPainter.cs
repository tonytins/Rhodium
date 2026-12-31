using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views.Controls;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views;

/// <summary>
/// Draws the controls that aren't buttons: what's typed in, chosen from, or moved, and what an app draws itself. It changes
/// nothing about them.
/// </summary>
/// <param name="offset">Where the window's content starts on the screen.</param>
/// <param name="isFront">Whether they're in the window in front. What's chosen there takes the accent where the keyboard is.</param>
internal readonly struct ControlPainter(
    IPainter painter, DesktopLook look, InterfaceView view, (int X, int Y) offset, bool isFront)
{
    // How far a focus ring goes past the edge of what it's around.
    private const int Ring = 2;
    private const int RowPadding = 10;
    private const int SidebarRowPadding = 9;
    private const int IconGap = 7;

    public void Draw(Control control)
    {
        // Something squeezed to nothing has nothing to show, and nothing worked out about it.
        if (control.Area.IsEmpty)
            return;

        switch (control)
        {
            case TextControl { IsField: true } field:
                DrawField(field);
                break;
            case TextControl area:
                DrawTextArea(area);
                break;
            case ItemsControl items:
                DrawItems(items);
                break;
            case CheckboxControl checkbox:
                DrawCheckbox(checkbox);
                break;
            case PopupControl popup:
                DrawPopup(popup);
                break;
            case SwatchesControl swatches:
                DrawSwatches(swatches);
                break;
            case RangeControl { Element: SliderElement } slider:
                DrawSlider(slider);
                break;
            case RangeControl progress:
                DrawProgress(progress);
                break;
            case TabsControl tabs:
                DrawTabs(tabs);
                break;
            case ScrollControl page:
                DrawScrollBar(page.Bar);
                if (HasKeyboard(page))
                    DrawInnerRing(OnScreen(page.Inside));
                break;
            case RegionControl region:
                DrawRegion(region);
                break;
        }
    }

    private Rect OnScreen(Rect area) => area.Offset(offset.X, offset.Y);

    private Color Role(ColorRole role) => look.Role(role);

    // Whether to show a ring. After a click there's none.
    private bool HasKeyboard(Control control) => isFront && view.IsFocusSeen(control);

    // Whether what's typed goes to it, ring or not, so what's chosen says which list the arrow keys move.
    private bool TakesKeys(Control control) => isFront && view.Focused == control.Element;

    // Narrows what can be drawn on, and says what it was, so it can be put back.
    private Rect Narrow(Rect to)
    {
        var clip = painter.Clip;
        painter.Clip = clip.Intersect(to);
        return clip;
    }

    // Its edge joins the ring, so together they're one line three pixels thick.
    private void DrawEdge(Control control, Rect area, Corners corners, Color edge, Paint inside)
    {
        var isOn = HasRing(control);
        if (isOn)
            painter.Fill(area.Inset(-Ring), corners.Outset(Ring), new Paint(look.Accent.Middle));
        painter.Fill(area, corners, new Paint(isOn ? look.Accent.Middle : edge));
        painter.Fill(area.Inset(1), corners.Inset(1), inside);
    }

    // A gap between the two, so the ring shows around something that's the accent already.
    private void DrawRingAround(Rect area, Corners corners)
    {
        painter.Fill(area.Inset(-3), corners.Outset(3), new Paint(look.Accent.Middle));
        painter.Fill(area.Inset(-1), corners.Outset(1), new Paint(Role(ColorRole.Panel)));
    }

    // For what has no edge, and may reach the window's own.
    private void DrawInnerRing(Rect area) => DrawInnerRing(area, look.Accent.Middle, Ring);

    // White beside dark, so one of them shows over any picture.
    private void DrawBareRing(Rect area)
    {
        DrawInnerRing(area.Inset(-3), DesktopLook.BarePlate, 1);
        DrawInnerRing(area.Inset(-2), Color.White, Ring);
    }

    private void DrawInnerRing(Rect area, Color color, int thick)
    {
        Paint paint = new(color);
        painter.Fill(area with { Height = thick }, Corners.Square, paint);
        painter.Fill(area with { Y = area.Bottom - thick, Height = thick }, Corners.Square, paint);
        painter.Fill(area with { Y = area.Y + thick, Width = thick, Height = area.Height - (thick * 2) }, Corners.Square, paint);
        painter.Fill(area with { X = area.Right - thick, Y = area.Y + thick, Width = thick, Height = area.Height - (thick * 2) }, Corners.Square, paint);
    }

    private Paint Sunk(TextControl control)
    {
        var background = look.Background(control.Entry.Style) ?? Role(control.IsDisabled ? ColorRole.Panel : ColorRole.InputBackground);
        return new Paint(background) { FirstRow = look.InsetShade };
    }

    private Color TextColor(TextControl control) =>
        control.IsDisabled ? Role(ColorRole.DisabledText) : look.Text(control.Entry.Style) ?? Role(ColorRole.Text);

    private void DrawField(TextControl field)
    {
        var area = OnScreen(field.Area);
        DrawEdge(field, area, look.ControlCorners, look.Border(field.Entry.Style) ?? Role(ColorRole.Border), Sunk(field));

        var inside = OnScreen(field.Inside);
        var height = field.Typeface.LineHeight(field.Size);
        var y = inside.Y + ((inside.Height - height) / 2);
        var clip = Narrow(inside);
        DrawLine(field, field.Shown, 0, inside.X - field.Slide, y, height, wrapsSelection: false);
        if (field.Text.Length == 0)
            painter.DrawText(field.Entry.Placeholder, inside.X, y, field.Size, isBold: false, Role(ColorRole.DisabledText), field.Typeface);
        painter.Clip = clip;
    }

    private void DrawTextArea(TextControl control)
    {
        var area = OnScreen(control.Area);
        var hasFrame = control.Entry is TextAreaElement { HasFrame: true };
        if (hasFrame)
            DrawEdge(control, area, look.ControlCorners, look.Border(control.Entry.Style) ?? Role(ColorRole.Border), Sunk(control));
        else
            painter.Fill(area, Corners.Square, new Paint(Sunk(control).Middle));

        var inside = OnScreen(control.Inside);
        var height = control.Typeface.LineHeight(control.Size);
        var clip = Narrow(area.Inset(hasFrame ? 1 : 0) with { Width = inside.Right - area.X });
        var first = control.Bar.Offset / height;
        for (var line = first; line < control.Flow.Lines.Count; line++)
        {
            var y = inside.Y + (line * height) - control.Bar.Offset;
            if (y >= area.Bottom)
                break;
            var (start, length) = control.Flow.Lines[line];
            DrawLine(control, control.Text.Substring(start, length), start, inside.X, y, height, start + length < control.Selection.End);
        }

        if (control.Text.Length == 0)
            painter.DrawText(control.Entry.Placeholder, inside.X, inside.Y, control.Size, isBold: false, Role(ColorRole.DisabledText), control.Typeface);
        if (IsBlockCaret(control) && control.BlockCaret is { } caret)
            DrawBlockCaret(control, caret, inside.X, inside.Y - control.Bar.Offset, height);
        painter.Clip = clip;

        DrawScrollBar(control.Bar);
        if (!hasFrame && HasRing(control))
            DrawInnerRing(area);
    }

    // Beside output, a block shows where typing goes, in every window, so it doesn't need a ring as well.
    private static bool IsBlockCaret(Control control) => control is TextControl { ShowsOutput: true, Entry.IsReadOnly: false };

    private bool HasRing(Control control) => HasKeyboard(control) && !IsBlockCaret(control);

    // It's filled where the keyboard is, and an outline everywhere else.
    private void DrawBlockCaret(TextControl control, int caret, int x, int top, int height)
    {
        var line = control.Flow.LineOf(caret);
        var (start, length) = control.Flow.Lines[line];
        var y = top + (line * height);
        Rect block = new(x + control.Flow.XOf(caret), y, control.Typeface.Measure(" ", control.Size), height);
        var color = TextColor(control);
        painter.Fill(block, Corners.Square, new Paint(color));
        var isFilled = HasKeyboard(control);
        if (!isFilled)
            painter.Fill(block.Inset(1), Corners.Square, new Paint(Sunk(control).Middle));

        var clip = Narrow(isFilled ? block : block.Inset(1));
        var under = isFilled ? Sunk(control).Middle : color;
        painter.DrawText(control.Text.Substring(start, length), x, y, control.Size, isBold: false, under, control.Typeface);
        painter.Clip = clip;
    }

    /// <param name="start">Where the line starts in the text.</param>
    /// <param name="wrapsSelection">Whether the selection carries on below, so the line break is in it.</param>
    private void DrawLine(TextControl control, string line, int start, int x, int y, int height, bool wrapsSelection)
    {
        var typeface = control.Typeface;
        var color = TextColor(control);
        if (!control.ShowsOutput)
            painter.DrawText(line, x, y, control.Size, isBold: false, color, typeface);
        else
            DrawColored(control, line, start, x, y, height);

        var (from, to) = (Math.Clamp(control.Selection.Start - start, 0, line.Length), Math.Clamp(control.Selection.End - start, 0, line.Length));
        var hasBreak = wrapsSelection && control.Selection.Start <= start + line.Length;
        if (from < to || hasBreak)
        {
            // The whole line is drawn again in the selection's colour, seen only where it's selected. Drawing the pieces
            // would let the letters shift.
            var selection = SelectedFace(control);
            var left = x + typeface.Measure(line[..from], control.Size);
            var right = x + typeface.Measure(line[..to], control.Size) + (hasBreak ? 4 : 0);
            Rect chosen = new(left, y, right - left, height);
            painter.Fill(chosen, Corners.Square, new Paint(selection.Paint.Middle));
            var clip = Narrow(chosen);
            painter.DrawText(line, x, y, control.Size, isBold: false, selection.Text, typeface);
            painter.Clip = clip;
            return;
        }

        var isCaretHere = control.IsField || control.Flow.Lines[control.Flow.LineOf(control.Caret)].Start == start;
        if (HasKeyboard(control) && !control.Entry.IsReadOnly && !IsBlockCaret(control) && isCaretHere && control.Selection.Start == control.Selection.End)
        {
            Rect caret = new(x + typeface.Measure(line[..(control.Caret - start)], control.Size), y + 1, 1, height - 2);
            painter.Fill(caret, Corners.Square, new Paint(color));
        }
    }

    // Each colour is the whole line again, seen only where it's that colour, so one picture of the line does for all of them.
    private void DrawColored(TextControl control, string line, int start, int x, int y, int height)
    {
        var plain = TextColor(control);
        var at = 0;
        foreach (var (from, to, role) in control.Colors.Within(start, line.Length))
        {
            DrawRun(control, line, (from - start, to - start), (x, y, height), role is { } known && !control.IsDisabled ? Role(known) : plain);
            at = to - start;
        }

        DrawRun(control, line, (at, line.Length), (x, y, height), plain);
    }

    private void DrawRun(TextControl control, string line, (int From, int To) run, (int X, int Y, int Height) place, Color color)
    {
        if (run.From >= run.To)
            return;

        // The first and the last reach past the letters' own widths, for one that leans out.
        var clip = painter.Clip;
        var left = run.From == 0 ? clip.X : place.X + control.Typeface.Measure(line[..run.From], control.Size);
        var right = run.To == line.Length ? clip.Right : place.X + control.Typeface.Measure(line[..run.To], control.Size);
        Narrow(new Rect(left, place.Y, right - left, place.Height));
        painter.DrawText(line, place.X, place.Y, control.Size, isBold: false, color, control.Typeface);
        painter.Clip = clip;
    }

    private void DrawItems(ItemsControl items)
    {
        var area = OnScreen(items.Area);
        var isInSidebar = items.Element is ListElement { IsInSidebar: true };
        var isBare = IsBare(items);
        if (items.Kind.HasFrame)
            DrawEdge(items, area, look.ControlCorners, look.Line, new Paint(look.Pane));
        else if (!isInSidebar && !isBare)
            painter.Fill(area, Corners.Square, new Paint(look.Pane));

        var clip = Narrow(OnScreen(items.Inside));
        var (first, end) = items.Seen;
        for (var index = first; index < end; index++)
        {
            var place = OnScreen(items.PlaceOf(index));
            if (items.IsGrid)
                DrawCell(items, index, place, isBare);
            else
                DrawRow(items, index, place, isInSidebar);
        }

        painter.Clip = clip;
        DrawScrollBar(items.Bar);
        if (!items.Kind.HasFrame && !isBare && HasKeyboard(items))
            DrawInnerRing(area);
    }

    // A grid with no frame, on a screen with no window, has nothing of its own behind it, so its names have to be readable over anything.
    private bool IsBare(ItemsControl items) => items is { IsGrid: true, Kind.HasFrame: false } && view.Document.Window.Kind == DocumentKind.Shell;

    private Face SelectedFace(Control control) => TakesKeys(control) ? look.Selection : look.SelectionBehind;

    private void DrawRow(ItemsControl items, int index, Rect row, bool isInSidebar)
    {
        var item = items.Items[index];
        var isChosen = items.Chosen == index;
        if (isChosen)
            painter.Fill(row, isInSidebar ? look.ControlCorners : Corners.Square, SelectedFace(items).Paint);
        else if (!isInSidebar && index % 2 == 1)
            painter.Fill(row, Corners.Square, new Paint(look.AlternateRow));

        const int Size = 13;
        var color = isChosen ? SelectedFace(items).Text : Role(items.IsDisabled ? ColorRole.DisabledText : ColorRole.Text);
        var quiet = isChosen ? SelectedFace(items).Text : Role(items.IsDisabled ? ColorRole.DisabledText : ColorRole.SecondaryText);
        var padding = isInSidebar ? SidebarRowPadding : RowPadding;
        var (left, right) = (row.X + padding, row.Right - padding);
        var y = row.Y + ((row.Height - painter.Typeface.LineHeight(Size)) / 2);
        const int Icon = DesktopLook.SmallIconSize;
        if (view.PictureOf(item) is { } picture)
            painter.DrawPicture(picture, new Rect(left, row.Y + ((row.Height - Icon) / 2), Icon, Icon));
        if (items.HasIcons)
            left += Icon + IconGap;

        if (item.Detail.Length > 0)
        {
            // It gives way to the name, which matters more, by never taking over half of the row.
            var detail = TextLines.Break(item.Detail, (right - left) / 2, Size, TextOverflow.Shorten, painter.Typeface)[0];
            var width = painter.Typeface.Measure(detail, Size);
            painter.DrawText(detail, right - width, y, Size, isBold: false, quiet);
            right -= width + IconGap;
        }

        painter.DrawText(
            TextLines.Break(item.Text, right - left, Size, TextOverflow.Shorten, painter.Typeface)[0], left, y, Size, isBold: false, color);
    }

    private void DrawCheckbox(CheckboxControl checkbox)
    {
        const int Box = CheckboxControl.BoxSize;
        var area = OnScreen(checkbox.Area);
        Rect box = new(area.X, area.Y + ((area.Height - Box) / 2), Box, Box);
        var corners = look.ReadoutCorners;
        if (HasKeyboard(checkbox))
            DrawRingAround(box, corners);

        var face = checkbox.IsDisabled ? look.Disabled
            : checkbox.IsChecked && isFront ? look.AccentFace
            : (checkbox.IsDown ? look.Alternate : look.Standard) with { Edge = look.ShapeEdge };
        painter.Fill(box, corners, new Paint(face.Edge));
        painter.Fill(box.Inset(1), corners.Inset(1), face.Paint);
        if (checkbox.IsChecked)
            CheckMark.Draw(painter, box.X + 3, box.Y + 1, face.Text);

        var element = (CheckboxElement)checkbox.Element;
        var typeface = DesktopLook.Font(element.Style, painter.Typeface);
        var size = DesktopLook.Size(element.Style?.FontSize);
        var left = box.Right + CheckboxControl.Gap;
        var label = TextLines.Break(view.TextOf(element), area.Right - left, size, TextOverflow.Shorten, typeface)[0];
        var color = checkbox.IsDisabled ? Role(ColorRole.DisabledText) : look.Text(element.Style) ?? Role(ColorRole.Text);
        painter.DrawText(label, left, area.Y + ((area.Height - typeface.LineHeight(size)) / 2), size, isBold: false, color, typeface);
    }

    private void DrawPopup(PopupControl popup)
    {
        const int Size = 13;
        const int Arrow = 4;
        var area = OnScreen(popup.Area);
        var corners = look.ControlCorners;
        if (HasKeyboard(popup))
            DrawRingAround(area, corners);
        else if (!popup.IsDisabled)
            painter.Fill(area.Offset(0, 1), corners, new Paint(look.Lip));

        var face = popup.IsDisabled ? look.Disabled : look.Standard;
        painter.Fill(area, corners, new Paint(face.Edge));
        painter.Fill(area.Inset(1), corners.Inset(1), face.Paint);

        // One pointing up and one pointing down, since the menu goes both ways.
        var (x, middle) = (area.Right - 17, area.Y + (area.Height / 2));
        for (var row = 0; row < Arrow; row++)
        {
            Rect line = new(x + Arrow - 1 - row, middle - 2 - Arrow + row, (row * 2) + 1, 1);
            painter.Fill(line, Corners.Square, new Paint(face.Text));
            painter.Fill(line with { Y = middle + 1 + Arrow - row }, Corners.Square, new Paint(face.Text));
        }

        var left = area.X + PopupControl.TextLeft;
        var says = TextLines.Break(popup.Says, x - 6 - left, Size, TextOverflow.Shorten, painter.Typeface)[0];
        painter.DrawText(says, left, area.Y + ((area.Height - painter.Typeface.LineHeight(Size)) / 2), Size, isBold: false, face.Text);
    }

    private void DrawTabs(TabsControl tabs)
    {
        const int Size = 13;
        ViewPainter.DrawBox(painter, look, OnScreen(tabs.Box));
        var (first, last) = (OnScreen(tabs.PlaceOf(0)), OnScreen(tabs.PlaceOf(tabs.Items.Count - 1)));
        var row = first with { Width = last.Right - first.X };
        if (HasKeyboard(tabs))
            DrawRingAround(row, look.ControlCorners);
        else if (!tabs.IsDisabled)
            painter.Fill(row.Offset(0, 1), look.ControlCorners, new Paint(look.Lip));

        for (var index = 0; index < tabs.Items.Count; index++)
        {
            var place = OnScreen(tabs.PlaceOf(index));
            var isChosen = tabs.Chosen == index;
            var face = isChosen ? look.Checked : tabs.IsDisabled ? look.Disabled : look.Standard;
            ViewPainter.DrawKey(painter, look.ControlCorners, place, face, (index > 0, index < tabs.Items.Count - 1), tabs.IsDown(index));
            ViewPainter.DrawLabel(painter, place, tabs.Items[index].Text, painter.Typeface, Size, face.Text);
        }
    }

    // What's chosen has a mark on it, and a ring around it, so it doesn't rest on telling two colours apart.
    private void DrawSwatches(SwatchesControl swatches)
    {
        const int Size = SwatchesControl.Size;
        var round = Corners.All((Size + 1) / 2);
        for (var index = 0; index < swatches.Items.Count; index++)
        {
            var place = OnScreen(swatches.PlaceOf(index));
            var isChosen = swatches.Chosen == index;
            var hasKeyboard = HasKeyboard(swatches) && swatches.Marked == index;
            if (isChosen || hasKeyboard)
            {
                painter.Fill(place.Inset(-3), round.Outset(3), new Paint(hasKeyboard ? look.Accent.Middle : Role(ColorRole.SecondaryText)));
                painter.Fill(place.Inset(hasKeyboard ? -1 : -2), round.Outset(hasKeyboard ? 1 : 2), new Paint(Role(ColorRole.Panel)));
            }

            var color = look.Resolve(swatches.Items[index].Color!.Value);
            painter.Fill(place, round, new Paint(look.ShapeEdge));
            painter.Fill(place.Inset(1), round.Inset(1), new Paint(swatches.IsDisabled ? Paint.Mix(color, Role(ColorRole.Panel), 140) : color));
            if (isChosen)
                CheckMark.Draw(painter, place.X + ((Size - CheckMark.Width) / 2), place.Y + 3, InkOn(color));
        }
    }

    /// <summary>Which of white and near black reads better on a colour.</summary>
    internal static Color InkOn(Color color)
    {
        Color dark = new(0x15, 0x17, 0x1C);
        return Contrast.Between(color, Color.White) >= Contrast.Between(color, dark) ? Color.White : dark;
    }

    // What's chosen is marked twice: its name takes the accent, and its icon sits on a neutral plate, so no icon has to work
    // on every accent.
    private void DrawCell(ItemsControl items, int index, Rect cell, bool isBare)
    {
        const int Size = 13;
        const int NameHeight = 18;
        var item = items.Items[index];
        var isChosen = items.Chosen == index;
        var (iconWidth, iconHeight) = items.IconSize;
        const int Sides = ItemsControl.PlateSides;
        const int Ends = ItemsControl.PlateEnds;
        var plateWidth = iconWidth + (Sides * 2);
        Rect plate = new(cell.X + ((cell.Width - plateWidth) / 2), cell.Y + 2, plateWidth, iconHeight + (Ends * 2));
        if (isChosen)
            painter.Fill(plate, look.ControlCorners, new Paint(isBare ? DesktopLook.BareSelection : Role(ColorRole.Selection)));

        // There's no edge to put a ring around, so it's on what an arrow starts from.
        if (isBare && HasKeyboard(items) && index == (items.Chosen ?? 0))
            DrawBareRing(plate);

        Rect icon = new(plate.X + Sides, plate.Y + Ends, iconWidth, iconHeight);
        if (view.PictureOf(item) is { } picture)
            painter.DrawPicture(picture, icon);
        else if (item.Color is { } color)
            painter.Fill(icon, look.ReadoutCorners, new Paint(look.Resolve(color)));
        else
            Tile.Draw(painter, look, item.Text, new Rect(icon.X + ((iconWidth - iconHeight) / 2), icon.Y, iconHeight, iconHeight).Inset(3));

        var name = TextLines.Break(item.Text, cell.Width - 10, Size, TextOverflow.Shorten, painter.Typeface)[0];
        var width = painter.Typeface.Measure(name, Size);
        Rect label = new(cell.X + ((cell.Width - width - 10) / 2), plate.Bottom + 3, width + 10, NameHeight);
        if (isChosen)
            painter.Fill(label, look.ReadoutCorners, new Paint(TakesKeys(items) ? look.Selection.Paint.Middle : look.SelectionBehind.Paint.Bottom));
        else if (isBare)
            painter.Fill(label, look.ReadoutCorners, new Paint(DesktopLook.BarePlate));
        var ink = isChosen ? SelectedFace(items).Text : isBare ? Color.White : Role(items.IsDisabled ? ColorRole.DisabledText : ColorRole.Text);
        painter.DrawText(name, label.X + 5, label.Y + ((NameHeight - painter.Typeface.LineHeight(Size)) / 2), Size, isBold: false, ink);
    }

    private void DrawScrollBar(ScrollBar bar) => ScrollBarPainter.Draw(painter, look, bar, offset, isFront);

    private void DrawSlider(RangeControl slider)
    {
        const int TrackHeight = 5;
        const int Knob = RangeControl.KnobSize;
        var area = OnScreen(slider.Area);
        var middle = area.Y + (area.Height / 2);
        Rect track = area with { Y = middle - (TrackHeight / 2), Height = TrackHeight };
        var knobX = slider.KnobX + offset.X;
        painter.Fill(track, Corners.All(2), new Paint(look.TrackEdge));
        painter.Fill(track.Inset(1), Corners.All(1), new Paint(look.Track) { FirstRow = look.InsetShade });
        if (slider.Share > 0)
            painter.Fill(track with { Width = knobX - track.X }, Corners.All(2), FilledPaint(slider));

        Rect knob = new(knobX - (Knob / 2), middle - (Knob / 2), Knob, Knob);
        var round = Corners.All((Knob + 1) / 2);
        var face = slider.IsDisabled || !isFront ? look.Disabled : (slider.IsHeld ? look.Alternate : look.Standard) with { Edge = look.ShapeEdge };
        if (HasKeyboard(slider))
        {
            DrawRingAround(knob, round);
        }

        painter.Fill(knob, round, new Paint(face.Edge));
        painter.Fill(knob.Inset(1), round, face.Paint);
    }

    private void DrawProgress(RangeControl progress)
    {
        var area = OnScreen(progress.Area);
        painter.Fill(area, look.ReadoutCorners, new Paint(Role(ColorRole.Border)));
        painter.Fill(area.Inset(1), Corners.All(2), new Paint(Role(ColorRole.InputBackground)) { FirstRow = look.InsetShade });
        var room = area.Inset(2);
        var filled = (int)Math.Round(room.Width * progress.Share);
        if (filled > 0)
            painter.Fill(room with { Width = filled }, Corners.All(1), FilledPaint(progress));
    }

    private Paint FilledPaint(Control control) => isFront && !control.IsDisabled ? look.Accent.Paint : new Paint(look.Disabled.Text);

    private void DrawRegion(RegionControl region)
    {
        var area = OnScreen(region.Area);
        if (region.Region.HasFrame)
            DrawEdge(region, area, look.ReadoutCorners, look.Line, new Paint(look.Pane));

        var inside = OnScreen(region.Inside);
        var clip = Narrow(inside);
        foreach (var shape in region.Shapes)
        {
            var place = shape.Place.Offset(inside.X, inside.Y);
            var color = look.Resolve(shape.Color);
            if (shape.Picture is { } picture)
                painter.DrawPicture(picture, place);
            else if (shape.Text is { } text)
                painter.DrawText(text, place.X, place.Y, DesktopLook.Size(shape.Size), isBold: false, color);
            else
                painter.Fill(place, Corners.All(shape.Corners), new Paint(color));
        }

        painter.Clip = clip;
    }
}

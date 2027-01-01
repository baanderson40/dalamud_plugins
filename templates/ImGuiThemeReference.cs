// Reference implementation for the shared plugin UI theme. See UI-THEMING.md.
//
// This file is a starting point to copy into a plugin, not a shared library. To use it:
//   1. Copy it into the plugin's Windows folder and rename the namespace (and the classes if you like).
//   2. Replace the two sample palettes with colours taken from the plugin's icon. Keep existing theme ids.
//   3. Call PluginTheme.Get(config.Theme).Push() in each window's PreDraw and Pop() in PostDraw.
//   4. Replace stock widgets with the helpers in PluginUi, as listed in UI-THEMING.md.
//
// Only Dalamud and ImGui APIs are used. Every size drawn by hand is scaled by ImGuiHelpers.GlobalScale.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Numerics;

using Dalamud.Bindings.ImGui;
using Dalamud.Interface;
using Dalamud.Interface.Colors;
using Dalamud.Interface.Utility;

namespace PluginName.Windows;

/// <summary>
/// Window themes: a dark and a light palette from the plugin icon, plus a Dalamud theme that pushes no colours.
/// Every theme shares the same rounding. Push in <c>PreDraw</c>, pop in <c>PostDraw</c>.
/// </summary>
internal sealed class PluginTheme
{
    // SAMPLE PALETTES: replace every value with colours from the plugin's icon. Keep the structure:
    // controls a step lighter than the cards, gold for selection and focus, ivory text on dark surfaces.
    // If the plugin already has theme ids, keep them so saved settings still load.
    internal static readonly PluginTheme Dark = new("dark", "Dark", new Palette(
        Background: 0x0E1B1F, Surface: 0x162A30, Header: 0x122328, Border: 0x36575F, Line: 0x2A4249,
        Text: 0xF2E8D1, Dim: 0xAEB9B6, Accent: 0x1AA5B8, Gold: 0xDDB05A,
        Good: 0x4FC3CF, Warn: 0xE0A440, Bad: 0xE57F5E, TabSelected: 0x5C4A22,
        Control: 0x1E3840, ControlHover: 0x27474F, ControlActive: 0x30565F,
        TableHeader: 0x22383F, TitleBg: 0x122328, TitleActive: 0x2A4F59, ScrollGrab: 0x2A4249));

    // Light variant: pale surfaces, dark text, deeper accents so gold and pill text keep their contrast.
    // Keep large surfaces (including title bars) pale: ImGui draws title text in the shared text colour.
    internal static readonly PluginTheme Light = new("light", "Light", new Palette(
        Background: 0xF4EEE1, Surface: 0xFFFBF2, Header: 0xFBF6EA, Border: 0xC7B993, Line: 0xE3D9C3,
        Text: 0x16303A, Dim: 0x5E7378, Accent: 0x005B70, Gold: 0xA2761C,
        Good: 0x007C8C, Warn: 0xB26A10, Bad: 0xA8402A, TabSelected: 0xE9D6A3,
        Control: 0xF1EBDD, ControlHover: 0xE8DFCB, ControlActive: 0xDED2B7,
        TableHeader: 0xECE3CD, TitleBg: 0xE6DCC4, TitleActive: 0xDCCBA0, ScrollGrab: 0xC7B993));

    /// <summary>Leaves Dalamud's colours alone; accessors read the live ImGui style instead.</summary>
    internal static readonly PluginTheme Dalamud = new("dalamud", "Dalamud", null);

    internal static readonly PluginTheme[] All = [Dark, Light, Dalamud];

    /// <summary>Theme of the window being drawn. The helpers in <see cref="PluginUi"/> read their colours from it.</summary>
    internal static PluginTheme Current { get; private set; } = Dark;

    internal static PluginTheme Get(string? id) => All.FirstOrDefault(t => t.Id == id) ?? Dark;

    internal string Id { get; }
    internal string Label { get; }

    private readonly Palette? palette;
    private readonly (ImGuiCol Slot, Vector4 Color)[] colors;
    private int pushedVars;
    private PluginTheme? previous;

    private PluginTheme(string id, string label, Palette? palette)
    {
        Id = id;
        Label = label;
        this.palette = palette;
        colors = palette is { } p ? BuildColors(p) : [];
    }

    private static Vector4 StyleColor(ImGuiCol slot) => ImGui.GetStyle().Colors[(int)slot];

    internal Vector4 Text => palette is { } p ? Rgb(p.Text) : StyleColor(ImGuiCol.Text);
    internal Vector4 Dim => palette is { } p ? Rgb(p.Dim) : StyleColor(ImGuiCol.TextDisabled);
    internal Vector4 Accent => palette is { } p ? Rgb(p.Accent) : ImGuiColors.TankBlue;
    internal Vector4 Gold => palette is { } p ? Rgb(p.Gold) : ImGuiColors.DalamudYellow;
    internal Vector4 Good => palette is { } p ? Rgb(p.Good) : ImGuiColors.HealerGreen;
    internal Vector4 Warn => palette is { } p ? Rgb(p.Warn) : ImGuiColors.DalamudOrange;
    internal Vector4 Bad => palette is { } p ? Rgb(p.Bad) : ImGuiColors.DalamudRed;

    /// <summary>Plain card and panel fill. Never tint cards by category or mode.</summary>
    internal Vector4 Card => palette is { } p
        ? Rgb(p.Surface)
        : Vector4.Lerp(StyleColor(ImGuiCol.WindowBg), Vector4.One, 0.05f) with { W = 1f };

    internal Vector4 Control => palette is { } p ? Rgb(p.Control) : StyleColor(ImGuiCol.Button);
    internal Vector4 ControlHover => palette is { } p ? Rgb(p.ControlHover) : StyleColor(ImGuiCol.ButtonHovered);
    internal Vector4 ControlActive => palette is { } p ? Rgb(p.ControlActive) : StyleColor(ImGuiCol.ButtonActive);
    /// <summary>Control outline (unselected segments).</summary>
    internal Vector4 Edge => palette is { } p ? Rgb(p.Border) : StyleColor(ImGuiCol.Border);
    /// <summary>Faint grid line: card borders, switch outlines, progress tracks.</summary>
    internal Vector4 Grid => palette is { } p ? Rgb(p.Line) : StyleColor(ImGuiCol.Border);
    /// <summary>Table header band.</summary>
    internal Vector4 Band => palette is { } p ? Rgb(p.TableHeader) : StyleColor(ImGuiCol.TableHeaderBg);
    /// <summary>Knob on an "on" switch track: ivory on dark palettes, white on light ones.</summary>
    internal Vector4 Knob => palette is { } p && Rgb(p.Background).X > 0.5f ? Vector4.One : Text;
    /// <summary>Section rules and table header dividers.</summary>
    internal Vector4 Rule => Gold with { W = 0.35f };

    internal void Push()
    {
        previous = Current;
        Current = this;

        var s = ImGuiHelpers.GlobalScale;
        pushedVars = 0;
        Var(ImGuiStyleVar.WindowRounding, 6f * s);
        Var(ImGuiStyleVar.ChildRounding, 5f * s);
        Var(ImGuiStyleVar.PopupRounding, 4f * s);
        Var(ImGuiStyleVar.FrameRounding, 4f * s);
        Var(ImGuiStyleVar.GrabRounding, 4f * s);
        Var(ImGuiStyleVar.TabRounding, 4f * s);
        Var(ImGuiStyleVar.ScrollbarRounding, 6f * s);
        // Plugin palettes outline every frame so fields and buttons stand off the cards; Dalamud is unchanged.
        if (palette is not null)
            Var(ImGuiStyleVar.FrameBorderSize, Math.Max(1f, MathF.Round(s)));

        foreach (var (slot, color) in colors)
            ImGui.PushStyleColor(slot, color);
    }

    internal void Pop()
    {
        if (colors.Length > 0)
            ImGui.PopStyleColor(colors.Length);
        if (pushedVars > 0)
            ImGui.PopStyleVar(pushedVars);
        pushedVars = 0;
        Current = previous ?? Dark;
        previous = null;
    }

    private void Var(ImGuiStyleVar slot, float value)
    {
        ImGui.PushStyleVar(slot, value);
        pushedVars++;
    }

    private static (ImGuiCol Slot, Vector4 Color)[] BuildColors(Palette p)
    {
        var bg = Rgb(p.Background);
        var surface = Rgb(p.Surface);
        var header = Rgb(p.Header);
        var border = Rgb(p.Border);
        var line = Rgb(p.Line);
        var gold = Rgb(p.Gold);
        var tabSelected = Rgb(p.TabSelected);
        var control = Rgb(p.Control);
        var controlHover = Rgb(p.ControlHover);
        var controlActive = Rgb(p.ControlActive);
        return
        [
            (ImGuiCol.Text, Rgb(p.Text)), (ImGuiCol.TextDisabled, Rgb(p.Dim)),
            (ImGuiCol.WindowBg, bg), (ImGuiCol.ChildBg, Vector4.Zero), (ImGuiCol.PopupBg, header),
            (ImGuiCol.TitleBg, Rgb(p.TitleBg)), (ImGuiCol.TitleBgActive, Rgb(p.TitleActive)), (ImGuiCol.TitleBgCollapsed, Rgb(p.TitleBg)),
            (ImGuiCol.MenuBarBg, header),
            (ImGuiCol.Border, border), (ImGuiCol.BorderShadow, Vector4.Zero),
            (ImGuiCol.FrameBg, control), (ImGuiCol.FrameBgHovered, controlHover), (ImGuiCol.FrameBgActive, controlActive),
            (ImGuiCol.Button, control), (ImGuiCol.ButtonHovered, controlHover), (ImGuiCol.ButtonActive, controlActive),
            (ImGuiCol.Header, control), (ImGuiCol.HeaderHovered, controlHover), (ImGuiCol.HeaderActive, controlActive),
            (ImGuiCol.Tab, control), (ImGuiCol.TabHovered, controlHover), (ImGuiCol.TabActive, tabSelected),
            (ImGuiCol.TabUnfocused, control), (ImGuiCol.TabUnfocusedActive, tabSelected),
            (ImGuiCol.Separator, line), (ImGuiCol.SeparatorHovered, border), (ImGuiCol.SeparatorActive, gold),
            (ImGuiCol.TableHeaderBg, Rgb(p.TableHeader)), (ImGuiCol.TableBorderStrong, line), (ImGuiCol.TableBorderLight, line),
            (ImGuiCol.TableRowBg, Vector4.Zero), (ImGuiCol.TableRowBgAlt, surface with { W = 0.55f }),
            (ImGuiCol.CheckMark, Rgb(p.Good)), (ImGuiCol.SliderGrab, gold with { W = 0.75f }), (ImGuiCol.SliderGrabActive, gold),
            (ImGuiCol.ResizeGrip, line), (ImGuiCol.ResizeGripHovered, border), (ImGuiCol.ResizeGripActive, gold),
            (ImGuiCol.ScrollbarBg, bg), (ImGuiCol.ScrollbarGrab, Rgb(p.ScrollGrab)),
            (ImGuiCol.ScrollbarGrabHovered, border), (ImGuiCol.ScrollbarGrabActive, gold),
            (ImGuiCol.TextSelectedBg, gold with { W = 0.28f }),
            (ImGuiCol.DragDropTarget, gold),
            (ImGuiCol.NavHighlight, gold),
            (ImGuiCol.ModalWindowDimBg, new Vector4(0.02f, 0.05f, 0.06f, 0.55f)),
        ];
    }

    internal static Vector4 Rgb(uint rgb) => new(
        ((rgb >> 16) & 0xff) / 255f, ((rgb >> 8) & 0xff) / 255f, (rgb & 0xff) / 255f, 1f);

    private readonly record struct Palette(
        uint Background, uint Surface, uint Header, uint Border, uint Line,
        uint Text, uint Dim, uint Accent, uint Gold, uint Good, uint Warn, uint Bad, uint TabSelected,
        uint Control, uint ControlHover, uint ControlActive,
        uint TableHeader, uint TitleBg, uint TitleActive, uint ScrollGrab);
}

/// <summary>
/// Shared widgets drawn in the current <see cref="PluginTheme"/>. Each control takes a tooltip; wrap controls that
/// don't apply in <see cref="Gate"/> / <see cref="EndGate"/> so they grey out and explain why.
/// </summary>
internal static class PluginUi
{
    private static float Scale => ImGuiHelpers.GlobalScale;
    private static PluginTheme Theme => PluginTheme.Current;
    private static uint U32(Vector4 color) => ImGui.GetColorU32(color);

    /// <summary>Blend <paramref name="color"/> over the card colour; used for every tinted fill and border.</summary>
    internal static Vector4 Tint(Vector4 color, float amount) => Vector4.Lerp(Theme.Card, color, amount) with { W = 1f };

    // ---------------------------------------------------------------- tooltips and disabled controls

    private static string? disabledNote;

    /// <summary>Grey out the following controls until <see cref="EndGate"/>; <paramref name="reason"/> is added to their tooltips.</summary>
    internal static void Gate(bool applies, string reason)
    {
        if (applies || disabledNote is not null)
            return;
        ImGui.BeginDisabled();
        disabledNote = reason;
    }

    internal static void EndGate()
    {
        if (disabledNote is null)
            return;
        ImGui.EndDisabled();
        disabledNote = null;
    }

    internal static bool Gated => disabledNote is not null;

    /// <summary>Tooltip for the last item, shown even while it is disabled, with the gate reason underneath.</summary>
    internal static void Tip(string text)
    {
        if (!ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
            return;
        // Disabled controls fade everything submitted after BeginDisabled; keep the tooltip fully readable.
        ImGui.PushStyleVar(ImGuiStyleVar.Alpha, 1f);
        ImGui.BeginTooltip();
        ImGui.PushTextWrapPos(ImGui.GetFontSize() * 24f);
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.Text);
        ImGui.TextUnformatted(text);
        ImGui.PopStyleColor();
        if (disabledNote is not null)
        {
            ImGui.Spacing();
            ImGui.TextColored(Theme.Gold, disabledNote);
        }
        ImGui.PopTextWrapPos();
        ImGui.EndTooltip();
        ImGui.PopStyleVar();
    }

    // ---------------------------------------------------------------- combos

    /// <summary>Rounder corners for a combo box and its dropdown. Wrap each <c>ImGui.Combo</c>/<c>BeginCombo</c>.</summary>
    internal static void PushComboRound()
    {
        ImGui.PushStyleVar(ImGuiStyleVar.FrameRounding, 8f * Scale);
        ImGui.PushStyleVar(ImGuiStyleVar.PopupRounding, 8f * Scale);
    }

    internal static void PopComboRound() => ImGui.PopStyleVar(2);

    // ---------------------------------------------------------------- segmented control

    /// <summary>
    /// Replacement for a combo with 2-4 choices. Segments share one width (widest label + 16 px). The row is at least
    /// <paramref name="width"/> and grows up to the available width when the labels need it. Optional per-segment
    /// <paramref name="colors"/> replace gold for the selected fill.
    /// </summary>
    internal static bool Segmented(string id, IReadOnlyList<string> labels, ref int selected, float width, string tip, IReadOnlyList<Vector4>? colors = null)
    {
        var s = Scale;
        var height = ImGui.GetFrameHeight();
        var radius = Math.Min(4f * s, height * 0.5f);
        var need = (labels.Max(l => ImGui.CalcTextSize(l).X) + 16f * s) * labels.Count;
        width = Math.Max(20f * s, Math.Min(Math.Max(width, need), Math.Max(width, ImGui.GetContentRegionAvail().X)));
        var each = MathF.Floor(width / labels.Count);
        var changed = false;
        var dl = ImGui.GetWindowDrawList();

        ImGui.PushID(id);
        ImGui.BeginGroup();
        for (var i = 0; i < labels.Count; i++)
        {
            if (i > 0)
                ImGui.SameLine(0f, 0f);
            var w = i == labels.Count - 1 ? width - each * (labels.Count - 1) : each;
            var p = ImGui.GetCursorScreenPos();
            if (ImGui.InvisibleButton($"##seg{i}", new Vector2(w, height)) && selected != i)
            {
                selected = i;
                changed = true;
            }

            var hovered = ImGui.IsItemHovered();
            var on = selected == i;
            var accent = colors is not null && i < colors.Count ? colors[i] : Theme.Gold;
            var flags = labels.Count == 1 ? ImDrawFlags.RoundCornersAll
                : i == 0 ? ImDrawFlags.RoundCornersLeft
                : i == labels.Count - 1 ? ImDrawFlags.RoundCornersRight
                : ImDrawFlags.RoundCornersNone;
            var max = p + new Vector2(w, height);
            var fill = on ? Tint(accent, hovered ? 0.42f : 0.34f) : hovered ? Theme.ControlHover : Theme.Control;
            dl.AddRectFilled(p, max, U32(fill), radius, flags);
            dl.AddRect(p, max, U32(on ? accent : Theme.Edge), radius, flags, Math.Max(1f, MathF.Round(s)));
            if (ImGui.IsItemFocused() && ImGui.GetIO().NavVisible)
                dl.AddRect(p - new Vector2(s), max + new Vector2(s), U32(Theme.Gold), radius, flags);

            var size = ImGui.CalcTextSize(labels[i]);
            dl.PushClipRect(p, max, true);
            dl.AddText(new Vector2(p.X + Math.Max(6f * s, (w - size.X) * 0.5f), p.Y + (height - size.Y) * 0.5f),
                U32(on ? Theme.Text : Theme.Dim), labels[i]);
            dl.PopClipRect();
        }
        ImGui.EndGroup();
        ImGui.PopID();
        Tip(tip);
        return changed;
    }

    // ---------------------------------------------------------------- switches

    /// <summary>On/off switch without a label. Returns true when toggled, like <c>ImGui.Checkbox</c>.</summary>
    internal static bool Switch(string id, ref bool value, string tip)
    {
        var s = Scale;
        var size = new Vector2(34f * s, 18f * s);
        var frame = ImGui.GetFrameHeight();
        var p = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton($"##{id}", new Vector2(size.X, Math.Max(size.Y, frame)));
        var hovered = ImGui.IsItemHovered();
        var focused = ImGui.IsItemFocused() && ImGui.GetIO().NavVisible;
        Tip(tip);
        if (clicked)
            value = !value;

        p.Y += MathF.Round(Math.Max(0f, (frame - size.Y) * 0.5f));
        var dl = ImGui.GetWindowDrawList();
        var radius = size.Y * 0.5f;
        var track = value ? Tint(Theme.Accent, hovered ? 0.95f : 0.8f) : hovered ? Theme.ControlHover : Theme.Control;
        dl.AddRectFilled(p, p + size, U32(track), radius);
        if (!value)
            dl.AddRect(p, p + size, U32(Theme.Grid), radius);
        if (focused)
            dl.AddRect(p - new Vector2(2f * s), p + size + new Vector2(2f * s), U32(Theme.Gold), radius + 2f * s);
        var knobX = value ? p.X + size.X - radius : p.X + radius;
        dl.AddCircleFilled(new Vector2(knobX, p.Y + radius), radius - 2.5f * s, U32(value ? Theme.Knob : Theme.Dim));
        return clicked;
    }

    /// <summary>Checkbox replacement: switch with a wrapped label. Clicking the label toggles it too (unless gated).</summary>
    internal static bool Toggle(string id, string label, ref bool value, string tip)
    {
        var clicked = Switch(id, ref value, tip);
        ImGui.SameLine();
        ImGui.AlignTextToFramePadding();
        ImGui.TextWrapped(label);
        if (ImGui.IsItemClicked() && !Gated)
        {
            value = !value;
            clicked = true;
        }
        Tip(tip);
        return clicked;
    }

    // ---------------------------------------------------------------- pills

    internal static Vector2 PillSize(string text)
    {
        var t = ImGui.CalcTextSize(text);
        return new Vector2(t.X + 12f * Scale, t.Y + 2f * Scale);
    }

    /// <summary>Draw a pill without adding an item (for use inside other hand-drawn widgets).</summary>
    internal static void DrawPill(ImDrawListPtr dl, Vector2 p, string text, Vector4 color)
    {
        var size = PillSize(text);
        var radius = size.Y * 0.5f;
        dl.AddRectFilled(p, p + size, U32(Tint(color, 0.18f)), radius);
        dl.AddRect(p, p + size, U32(Tint(color, 0.55f)), radius);
        dl.AddText(p + new Vector2(6f * Scale, 1f * Scale), U32(color), text);
    }

    /// <summary>
    /// Read-only badge for statuses, counts, "modified", "disabled" and owner tags. Centred on a text line, or on a
    /// frame widget's height when <paramref name="frame"/> is true.
    /// </summary>
    internal static void Pill(string text, Vector4? color = null, string? tip = null, bool frame = false)
    {
        var size = PillSize(text);
        var h = frame ? ImGui.GetFrameHeight() : ImGui.GetTextLineHeight();
        var p = ImGui.GetCursorScreenPos();
        p.Y += MathF.Round(Math.Max(0f, (h - size.Y) * 0.5f));
        ImGui.Dummy(new Vector2(size.X, h));
        DrawPill(ImGui.GetWindowDrawList(), p, text, color ?? Theme.Good);
        if (tip is not null)
            Tip(tip);
    }

    // ---------------------------------------------------------------- headers

    private static Vector2 DrawIcon(ImDrawListPtr dl, FontAwesomeIcon icon, Vector2 pos, Vector4 color)
    {
        ImGui.PushFont(UiBuilder.IconFont);
        var text = icon.ToIconString();
        var size = ImGui.CalcTextSize(text);
        dl.AddText(pos, U32(color), text);
        ImGui.PopFont();
        return size;
    }

    /// <summary>
    /// Replacement for <c>CollapsingHeader</c> and <c>TreeNode</c>: gold chevron and title, optional dim detail text.
    /// Returns true when toggled.
    /// </summary>
    internal static bool ChevronHeader(string id, string title, ref bool expanded, string? detail = null)
    {
        var s = Scale;
        var lh = ImGui.GetTextLineHeight();
        var p = ImGui.GetCursorScreenPos();
        var width = Math.Max(40f * s, ImGui.GetContentRegionAvail().X);
        var clicked = ImGui.InvisibleButton($"##{id}", new Vector2(width, lh + 2f * s));
        if (clicked)
            expanded = !expanded;

        var hovered = ImGui.IsItemHovered();
        if (hovered)
            ImGui.SetMouseCursor(ImGuiMouseCursor.Hand);
        var color = hovered ? Theme.Text : Theme.Gold;
        var dl = ImGui.GetWindowDrawList();
        ImGui.PushFont(UiBuilder.IconFont);
        var iconSize = ImGui.CalcTextSize(FontAwesomeIcon.ChevronRight.ToIconString());
        ImGui.PopFont();
        DrawIcon(dl, expanded ? FontAwesomeIcon.ChevronDown : FontAwesomeIcon.ChevronRight,
            p + new Vector2(2f * s, (lh - iconSize.Y) * 0.5f + 1f * s), color);
        dl.AddText(p + new Vector2(18f * s, 1f * s), U32(color), title);
        if (detail is not null)
            dl.AddText(p + new Vector2(18f * s + ImGui.CalcTextSize(title).X + 10f * s, 1f * s), U32(Theme.Dim), detail);
        if (ImGui.IsItemFocused() && ImGui.GetIO().NavVisible)
            dl.AddRect(p - new Vector2(2f * s), p + new Vector2(width, lh + 2f * s) + new Vector2(2f * s), U32(Theme.Gold), 3f * s);
        return clicked;
    }

    /// <summary>Gold section title with a gold rule (35% alpha) running to the right edge.</summary>
    internal static void SectionHeader(string title)
    {
        var avail = ImGui.GetContentRegionAvail().X;
        var p = ImGui.GetCursorScreenPos();
        ImGui.TextColored(Theme.Gold, title);
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        var y = MathF.Round((min.Y + max.Y) * 0.5f);
        ImGui.GetWindowDrawList().AddLine(new Vector2(max.X + 8f * Scale, y), new Vector2(p.X + avail, y),
            U32(Theme.Rule), Math.Max(1f, MathF.Round(Scale)));
    }

    /// <summary>
    /// Replacement for <c>ImGui.TableHeadersRow()</c>: same per-column <c>TableHeader</c> calls (sorting and resizing
    /// unchanged) on a tinted band, with muted labels and a faint gold line underneath.
    /// </summary>
    internal static void HeadersRow()
    {
        ImGui.TableNextRow(ImGuiTableRowFlags.Headers);
        ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, U32(Theme.Band));
        var pad = ImGui.GetStyle().CellPadding;
        ImGui.PushStyleColor(ImGuiCol.Text, Theme.Dim);
        for (var i = 0; i < ImGui.TableGetColumnCount(); i++)
        {
            if (!ImGui.TableSetColumnIndex(i))
                continue;
            var top = ImGui.GetCursorScreenPos();
            var w = ImGui.GetContentRegionAvail().X;
            ImGui.PushID(i);
            ImGui.TableHeader(ImGui.TableGetColumnName(i));
            ImGui.PopID();
            var y = MathF.Floor(top.Y + ImGui.GetTextLineHeight() + pad.Y) - 1f;
            ImGui.GetWindowDrawList().AddLine(new Vector2(top.X - pad.X, y), new Vector2(top.X + w + pad.X, y),
                U32(Theme.Rule), Math.Max(1f, MathF.Round(Scale)));
        }
        ImGui.PopStyleColor();
    }

    // ---------------------------------------------------------------- buttons

    /// <summary>Button tinted with <paramref name="color"/>: 30% fill, 45% hover, 60% pressed, 70% border.</summary>
    internal static bool TintButton(string label, Vector4 color, string tip, Vector2 size = default)
    {
        ImGui.PushStyleColor(ImGuiCol.Button, Tint(color, 0.30f));
        ImGui.PushStyleColor(ImGuiCol.ButtonHovered, Tint(color, 0.45f));
        ImGui.PushStyleColor(ImGuiCol.ButtonActive, Tint(color, 0.60f));
        ImGui.PushStyleColor(ImGuiCol.Border, Tint(color, 0.70f));
        var clicked = ImGui.Button(label, size);
        ImGui.PopStyleColor(4);
        Tip(tip);
        return clicked;
    }

    /// <summary>Red-tinted button for destructive actions (delete, clear, remove ✕).</summary>
    internal static bool DangerButton(string label, string tip, Vector2 size = default)
        => TintButton(label, Theme.Bad, tip, size);

    // ---------------------------------------------------------------- sliders

    /// <summary>
    /// Draw a slider's value inside its bar, at the end away from the thumb. Call right after a slider drawn with
    /// format <c>""</c>; <paramref name="fraction"/> is the thumb position from 0 to 1.
    /// </summary>
    internal static void SliderValue(string text, float fraction)
    {
        var min = ImGui.GetItemRectMin();
        var max = ImGui.GetItemRectMax();
        var size = ImGui.CalcTextSize(text);
        var x = fraction < 0.5f ? max.X - size.X - 8f * Scale : min.X + 8f * Scale;
        ImGui.GetWindowDrawList().AddText(new Vector2(x, min.Y + (max.Y - min.Y - size.Y) * 0.5f), U32(Theme.Text), text);
    }

    internal static bool SliderInt(string id, ref int value, int min, int max, float width, string tip, string? display = null)
    {
        ImGui.SetNextItemWidth(width);
        var changed = ImGui.SliderInt($"##{id}", ref value, min, max, "");
        SliderValue(display ?? value.ToString(CultureInfo.CurrentCulture), max > min ? (value - min) / (float)(max - min) : 0f);
        Tip(tip);
        return changed;
    }

    internal static bool SliderFloat(string id, ref float value, float min, float max, float width, string tip, string format = "0.0")
    {
        ImGui.SetNextItemWidth(width);
        var changed = ImGui.SliderFloat($"##{id}", ref value, min, max, "");
        SliderValue(value.ToString(format, CultureInfo.CurrentCulture), max > min ? (value - min) / (max - min) : 0f);
        Tip(tip);
        return changed;
    }

    // ---------------------------------------------------------------- number fields

    // Text of the number field being edited; only one item can be active at a time.
    private static uint numberEditId;
    private static string numberEditBuffer = string.Empty;

    /// <summary>
    /// Whole-number field. Amounts show thousands separators (<paramref name="grouped"/>); ports and IDs pass false.
    /// Only digits are read, so pasting "5,000,000" works. The value is clamped and applied while typing and again
    /// when the field is left. Returns true when <paramref name="value"/> changed.
    /// </summary>
    internal static bool NumberField(string id, ref long value, long min, long max, float width, string tip, bool grouped = true)
    {
        var key = ImGui.GetID(id);
        var editing = numberEditId == key;
        var buffer = editing ? numberEditBuffer : value.ToString(grouped ? "N0" : "0", CultureInfo.CurrentCulture);
        ImGui.SetNextItemWidth(width);
        var edited = ImGui.InputText($"##{id}", ref buffer, 24, ImGuiInputTextFlags.AutoSelectAll);
        var active = ImGui.IsItemActive();
        Tip(tip);
        var source = edited ? buffer : editing && !active ? numberEditBuffer : null;
        if (active)
        {
            numberEditId = key;
            numberEditBuffer = buffer;
        }
        else if (editing)
        {
            numberEditId = 0;
            numberEditBuffer = string.Empty;
        }

        if (source is null)
            return false;
        var digits = new string(source.Where(char.IsAsciiDigit).ToArray());
        var parsed = digits.Length == 0 ? min
            : long.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? number : max;
        var clamped = Math.Clamp(parsed, min, max);
        if (clamped == value)
            return false;
        value = clamped;
        return true;
    }

    // ---------------------------------------------------------------- text

    /// <summary>Cut <paramref name="text"/> with "..." so it fits <paramref name="maxWidth"/>.</summary>
    internal static string Ellipsize(string text, float maxWidth)
    {
        if (ImGui.CalcTextSize(text).X <= maxWidth)
            return text;
        const string dots = "...";
        var room = maxWidth - ImGui.CalcTextSize(dots).X;
        int lo = 0, hi = text.Length;
        while (lo < hi)
        {
            var mid = (lo + hi + 1) / 2;
            if (ImGui.CalcTextSize(text[..mid]).X <= room) lo = mid;
            else hi = mid - 1;
        }
        if (lo > 0 && char.IsHighSurrogate(text[lo - 1]))
            lo--;
        return text[..lo].TrimEnd() + dots;
    }

    /// <summary>One line of text cut to the available width; the full text shows on hover.</summary>
    internal static void TruncatedText(string text, Vector4? color = null, float? width = null)
    {
        var display = Ellipsize(text, Math.Max(0f, width ?? ImGui.GetContentRegionAvail().X));
        if (color is { } c)
            ImGui.PushStyleColor(ImGuiCol.Text, c);
        ImGui.TextUnformatted(display);
        if (color is not null)
            ImGui.PopStyleColor();
        if (!ReferenceEquals(display, text) && ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled))
        {
            ImGui.BeginTooltip();
            ImGui.PushTextWrapPos(ImGui.GetFontSize() * 35f);
            ImGui.TextUnformatted(text);
            ImGui.PopTextWrapPos();
            ImGui.EndTooltip();
        }
    }

    // ---------------------------------------------------------------- progress

    /// <summary>Rounded progress bar, taller than ImGui's, with the text centred inside.</summary>
    internal static void Progress(float fraction, string? text = null, float? height = null)
    {
        var s = Scale;
        var h = height ?? ImGui.GetTextLineHeight() + 8f * s;
        var width = Math.Max(40f * s, ImGui.GetContentRegionAvail().X);
        var p = ImGui.GetCursorScreenPos();
        ImGui.Dummy(new Vector2(width, h));
        var dl = ImGui.GetWindowDrawList();
        var radius = h * 0.5f;
        dl.AddRectFilled(p, p + new Vector2(width, h), U32(Theme.Grid), radius);
        var fill = width * Math.Clamp(fraction, 0f, 1f);
        if (fill > 1f)
            dl.AddRectFilled(p, p + new Vector2(Math.Max(fill, h), h), U32(Tint(Theme.Gold, 0.6f)), radius);
        if (text is not null)
        {
            var size = ImGui.CalcTextSize(text);
            dl.AddText(new Vector2(p.X + (width - size.X) * 0.5f, p.Y + (h - size.Y) * 0.5f), U32(Theme.Text), text);
        }
    }

    // ---------------------------------------------------------------- cards

    private readonly record struct CardFrame(Vector2 Start, float Width);

    private static readonly Stack<CardFrame> Cards = new();

    /// <summary>
    /// Open a rounded card in the plain card colour with a gold icon and title and an optional dim subtitle.
    /// Pair with <see cref="EndCard"/>. Don't tint cards by category; a thin coloured stripe or icon is fine.
    /// Cards use draw-list channels, so don't nest them.
    /// </summary>
    internal static void BeginCard(FontAwesomeIcon icon, string title, string? subtitle = null)
    {
        var s = Scale;
        var pad = 10f * s;
        var start = ImGui.GetCursorScreenPos();
        var width = Math.Max(120f * s, ImGui.GetContentRegionAvail().X);
        Cards.Push(new CardFrame(start, width));
        var dl = ImGui.GetWindowDrawList();
        dl.ChannelsSplit(2);
        dl.ChannelsSetCurrent(1);
        ImGui.SetCursorScreenPos(start + new Vector2(pad, pad * 0.8f));
        ImGui.BeginGroup();
        ImGui.PushTextWrapPos(start.X + width - pad - ImGui.GetWindowPos().X);
        ImGui.PushFont(UiBuilder.IconFont);
        ImGui.TextColored(Theme.Gold, icon.ToIconString());
        ImGui.PopFont();
        ImGui.SameLine();
        ImGui.TextColored(Theme.Gold, title);
        if (!string.IsNullOrEmpty(subtitle))
        {
            ImGui.PushStyleColor(ImGuiCol.Text, Theme.Dim);
            ImGui.TextWrapped(subtitle);
            ImGui.PopStyleColor();
        }
    }

    internal static void EndCard()
    {
        if (Cards.Count == 0)
            return;
        var s = Scale;
        var card = Cards.Pop();
        ImGui.PopTextWrapPos();
        ImGui.EndGroup();
        var bottom = ImGui.GetItemRectMax().Y + 8f * s;
        var max = new Vector2(card.Start.X + card.Width, bottom);
        var dl = ImGui.GetWindowDrawList();
        dl.ChannelsSetCurrent(0);
        dl.AddRectFilled(card.Start, max, U32(Theme.Card), 5f * s);
        dl.AddRect(card.Start, max, U32(Theme.Grid), 5f * s);
        dl.ChannelsMerge();
        ImGui.SetCursorScreenPos(new Vector2(card.Start.X, bottom));
        ImGui.Dummy(new Vector2(1f, 8f * s));
    }
}

# UI theming standard

Every plugin's ImGui windows share one look: the same widgets, rounding and spacing, with colours taken from each plugin's own icon. Restyling changes only the look. Features, settings and behaviour stay the same.

Start from [`templates/ImGuiThemeReference.cs`](templates/ImGuiThemeReference.cs). Copy it into the plugin, rename the namespace, and replace the sample palettes. Don't reference another plugin's code. The file has two classes:

- `PluginTheme`: palette record, `BuildColors`, style variables, the Dalamud passthrough theme, and the `Control`, `ControlHover`, `Edge`, `Grid`, `Band`, `Knob` and `Rule` accessors.
- `PluginUi`: `Tip`, `Gate`/`EndGate`, `PushComboRound`, `Segmented`, `Switch`/`Toggle`, `Pill`/`DrawPill`, `ChevronHeader`, `SectionHeader`, `HeadersRow`, `TintButton`/`DangerButton`, `SliderValue`/`SliderInt`/`SliderFloat`, `NumberField`, `Ellipsize`/`TruncatedText`, `Progress` and `BeginCard`/`EndCard`.

Adapt the helpers to the plugin (for example, a tooltip setting), but keep the values below.

## Theme

1. **Three themes:** a dark and a light palette taken from the plugin's icon (`images/icon.png`), plus a **Dalamud** theme that pushes no colours. Its accessors read the live ImGui style.
2. **Controls:** separate `Control`, `ControlHover` and `ControlActive` colours a step lighter than the cards. `FrameBorderSize` is 1 (scaled) in the plugin palettes, so fields and buttons stand off the cards.
3. **Gold accents:** selected tab, slider grabs, text selection, focus outline, and section rules (gold at 35% alpha).
4. **Text:** ivory-type text on dark surfaces. The light theme uses dark text and keeps large surfaces, including title bars, pale.
5. **Transparent backgrounds:** `ChildBg` and `TableRowBg` are transparent. `TableRowBgAlt` is the surface colour at 55%.
6. **Rounding:** window 6, child 5, popup 4, frame 4, grab 4, tab 4, scrollbar 6. Combo boxes and their popups use 8, via `PushComboRound`/`PopComboRound` around each combo.
7. **Saved settings:** keep existing theme ids so saved settings still load. Add a theme selector if there isn't one.

Push the theme in each window's `PreDraw` and pop it in `PostDraw`.

## Controls

- **Segmented controls** replace any combo with 2–4 choices.
  - Every segment has the same width: the widest label plus about 16 px. The row is at least the normal control width and grows up to the available width when the labels need it.
  - Selected: gold fill at 34% (42% on hover), 1 px gold border, normal text colour. Unselected: `Control` fill, edge border, dim text.
  - Shorten labels where possible ("Limsa", not "Limsa Lominsa") and keep the full wording in the tooltip.
- **Switches** replace checkboxes.
  - On: accent track, ivory knob (white in the light theme).
  - Off: `Control` fill, grid outline, dim knob.
  - Gold focus ring for keyboard and gamepad navigation. Clicking the label also toggles the switch.
- **Pills** are fully rounded read-only badges: fill at 18%, border at 55%, text in the full colour. Use them for statuses, counts, "modified", "disabled" and owner tags. Convert existing chips and tags to pills so there is one style.
- **Chevron headers** replace `CollapsingHeader` and `TreeNode` bars: gold chevron and title, with optional dim detail text after the title.
- **Table headers** replace `TableHeadersRow`: tinted band, muted labels, faint gold line underneath.
- **Destructive buttons** (delete, clear, remove ✕): red tint at 30%, 45% on hover, 60% pressed, border at 70%.
- **Sliders:** hide ImGui's value text (format `""`) and draw the value inside the bar at the end away from the thumb: right-aligned when the thumb is in the left half, left-aligned when it is in the right half.
- **Number fields:** thousands separators for amounts. Only digits are read, so pasting "5,000,000" works. Values are clamped. Ports and IDs get no separators.
- **Long text** is cut with "..." and shows in full on hover.
- **Progress bars** are taller than ImGui's, with the text centred inside.

## Rules

The owner has already rejected the alternatives to these.

- Cards and panels use the plain card colour. Don't tint cards, controls or table headers by category or mode. A thin coloured stripe on the left or a coloured icon is fine.
- Category and mode colours must not clash with the panels or inputs, and must stay easy to tell apart from each other.
- Don't add extra `ImGui.Spacing()` between a top button row and the content under it.
- Every control has a tooltip. Controls that don't apply are greyed out with the reason in the tooltip, never hidden.
- Keep the layout and spacing of existing hand-drawn widgets unless the owner asks to change them.
- Scale every size inside a hand-drawn widget by `ImGuiHelpers.GlobalScale`.

## Workflow

1. Read the reference file and the plugin's window code. Send the owner a short plan and wait for approval:
   - the palette table: the icon's main colours and the proposed dark and light values, in hex;
   - which combos become segmented controls;
   - which widgets change.
2. Implement in small steps. Keep the helpers in one place: a theme class plus a UI helpers class, or one section of the main window.
3. Build Debug and Release after every change and report the result. From WSL:

   ```bash
   powershell.exe -NoProfile -Command "cd '<WINDOWS_PATH>'; dotnet build -c Debug"
   powershell.exe -NoProfile -Command "cd '<WINDOWS_PATH>'; dotnet build -c Release"
   ```

   If the build environment isn't available, say so; don't claim it passed. Run tests only if the repo has a test project.
4. Follow the repo's `AGENTS.md` / `CLAUDE.md`.
5. Don't commit or push until the owner asks. The owner checks every change in game.

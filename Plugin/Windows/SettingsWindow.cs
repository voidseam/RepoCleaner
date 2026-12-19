using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Windowing;

namespace RepoCleaner.Windows;

// Ajustes: solo el tema de colores.
public sealed class SettingsWindow : Window
{
    private readonly Configuration config;
    private readonly Action save;
    private (int Colors, int Vars) themePushed;

    public SettingsWindow(Configuration config, Action save) : base("Repository Manager settings###RepoCleanerSettings")
    {
        this.config = config;
        this.save = save;
        Size = new Vector2(590, 300);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(230, 200), MaximumSize = new Vector2(1100, 900) };
    }

    public override void PreDraw() => themePushed = Theme.Push();
    public override void PostDraw() => Theme.Pop(themePushed);
    public override void Draw() => DrawThemes();


    private void DrawThemes()
    {
        Theme.Heading("Color theme");
        var scale = ImGuiHelpers.GlobalScale;
        var cardSize = new Vector2(170 * scale, 58 * scale);
        var perRow = Math.Max(1, (int)((ImGui.GetContentRegionAvail().X + ImGui.GetStyle().ItemSpacing.X) / (cardSize.X + ImGui.GetStyle().ItemSpacing.X)));
        for (var i = 0; i < ThemePresets.All.Count; i++)
        {
            if (i % perRow != 0) ImGui.SameLine();
            if (ThemeCard(ThemePresets.All[i], cardSize))
            {
                Theme.Current = ThemePresets.All[i];
                config.ThemeName = Theme.Current.Name;
                save();
            }
        }
    }

    // Tarjeta de un tema: su fondo, su nombre y tres muestras de color; la elegida lleva borde de acento.
    private static bool ThemeCard(ThemePalette palette, Vector2 size)
    {
        var selected = Theme.Current == palette;
        var min = ImGui.GetCursorScreenPos();
        var clicked = ImGui.InvisibleButton($"##theme{palette.Name}", size);
        var hovered = ImGui.IsItemHovered();
        var max = min + size;
        var draw = ImGui.GetWindowDrawList();
        var scale = ImGuiHelpers.GlobalScale;
        var rounding = 6 * scale;

        draw.AddRectFilled(min, max, ImGui.GetColorU32(hovered ? palette.PanelHover : palette.Background), rounding);
        draw.AddRect(min, max, ImGui.GetColorU32(selected ? palette.Accent : palette.Border), rounding, ImDrawFlags.None,
            (selected ? 2.5f : 1f) * scale);
        draw.AddText(min + new Vector2(10, 8) * scale, ImGui.GetColorU32(palette.Text), palette.Name);

        // Muestras: acento, acento claro y panel.
        var dot = 14 * scale;
        var y = max.Y - dot - 9 * scale;
        var x = min.X + 10 * scale;
        foreach (var color in new[] { palette.Accent, palette.AccentLight, palette.PanelActive, palette.Text })
        {
            draw.AddRectFilled(new Vector2(x, y), new Vector2(x + dot, y + dot), ImGui.GetColorU32(color), 3 * scale);
            x += dot + 5 * scale;
        }
        if (selected)
            draw.AddText(new Vector2(max.X - ImGui.CalcTextSize("In use").X - 10 * scale, y), ImGui.GetColorU32(palette.AccentLight), "In use");
        return clicked;
    }
}

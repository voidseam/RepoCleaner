using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using Dalamud.Interface.Windowing;
using Dalamud.Plugin.Services;
using RepoCleaner.Repos;

namespace RepoCleaner.Windows;

// Ventana principal: cuatro pestañas (sin usar, en uso, los que faltan y quitados).
public sealed class MainWindow : Window
{
    private const string ConfirmPopup = "Remove repositories?###confirmRemove";

    private readonly Cleaner cleaner;
    private readonly bool compatible;
    private readonly IPluginLog log;
    private readonly Action openSettings;

    private readonly HashSet<string> selected = [];
    private IReadOnlyList<RepoUsage> unused = [];
    private IReadOnlyList<RepoUsage> inUse = [];
    private IReadOnlyList<MissingRepo> missing = [];
    private DateTime nextRefresh;
    private string search = "";
    private string message = "";
    private bool messageIsError;
    private (RemovedRepo Repo, string Text)? noteEdit; // nota que se está escribiendo (solo en memoria)
    private bool noteActive; // el cursor sigue en esa nota en este cuadro
    private (int Colors, int Vars) themePushed;

    public MainWindow(Cleaner cleaner, bool compatible, IPluginLog log, Action openSettings)
        : base("Repository Manager###RepoCleanerMain")
    {
        this.cleaner = cleaner;
        this.compatible = compatible;
        this.log = log;
        this.openSettings = openSettings;
        Size = new Vector2(760, 560);
        SizeCondition = ImGuiCond.FirstUseEver;
        SizeConstraints = new WindowSizeConstraints { MinimumSize = new Vector2(480, 340), MaximumSize = new Vector2(1800, 1400) };
    }

    public override void PreDraw() => themePushed = Theme.Push();
    public override void PostDraw() => Theme.Pop(themePushed);

    public override void OnOpen()
    {
        selected.Clear();
        message = "";
        nextRefresh = default;
    }

    public override void Draw()
    {
        using var spacing = ImRaii.PushStyle(ImGuiStyleVar.ItemSpacing, new Vector2(8, 6) * ImGuiHelpers.GlobalScale);
        using var padding = ImRaii.PushStyle(ImGuiStyleVar.FramePadding, new Vector2(8, 5) * ImGuiHelpers.GlobalScale);

        // Una vez por segundo basta para enterarse de plugins instalados o quitados con la ventana abierta.
        if (DateTime.UtcNow >= nextRefresh) Refresh();

        DrawHeader();
        noteActive = false;
        DrawTabs();
        // La nota ya no tiene el cursor (Enter, otro campo) o dejó de verse (otra pestaña, búsqueda): guardarla.
        if (!noteActive) SavePendingNote();
    }

    public override void OnClose() => SavePendingNote();

    private void DrawTabs()
    {
        using var tabs = ImRaii.TabBar("##tabs");
        if (!tabs) return;
        DrawTab($"Unused ({unused.Count})###unused", DrawUnused);
        DrawTab($"In use ({inUse.Count})###inUse", DrawInUse);
        DrawTab($"Missing ({missing.Count})###missing", DrawMissing);
        DrawTab($"Removed ({cleaner.History.Count})###removed", DrawRemoved);
    }

    private static void DrawTab(string label, Action draw)
    {
        using var tab = ImRaii.TabItem(label);
        if (tab) draw();
    }

    private bool Refresh()
    {
        nextRefresh = DateTime.UtcNow.AddSeconds(1);
        return Try("read the repositories", () =>
        {
            var all = cleaner.Analyze();
            unused = all.Where(u => u.Plugins.Count == 0).ToList();
            inUse = all.Where(u => u.Plugins.Count > 0).ToList();
            missing = cleaner.FindMissing();
            selected.IntersectWith(unused.Select(u => u.Repo.Url));
        });
    }

    // Si algo falla, se avisa en la ventana y el detalle va al registro de Dalamud.
    private bool Try(string what, Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception e)
        {
            log.Error(e, $"Could not {what}.");
            Say($"Could not {what}. See /xllog for details.", true);
            return false;
        }
    }

    private void Say(string text, bool error = false)
    {
        message = text;
        messageIsError = error;
    }

    private void DrawHeader()
    {
        var buttons = ButtonWidth("Refresh") + ButtonWidth("Settings") + ImGui.GetStyle().ItemSpacing.X;
        ImGui.SetNextItemWidth(Math.Max(80, ImGui.GetContentRegionAvail().X - buttons - ImGui.GetStyle().ItemSpacing.X));
        Theme.Input("##search", "Search repositories, plugins or notes...", ref search, 200);
        ImGui.SameLine();
        using (ImRaii.Disabled(!cleaner.Ready))
            if (ImGui.Button("Refresh") && Refresh()) Say($"List refreshed: {unused.Count} unused, {inUse.Count} in use, {missing.Count} missing.");
        ImGui.SameLine();
        if (ImGui.Button("Settings")) openSettings();

        if (!compatible)
            Wrapped(Theme.Bad, "This Dalamud version is not supported yet, so nothing can be changed. Your removed list is still available.");
        else if (!cleaner.Ready)
            Wrapped(Theme.Warn, "Dalamud is still loading your plugins. The list will appear when it finishes.");
        if (message.Length > 0) Wrapped(messageIsError ? Theme.Bad : Theme.Good, message);
    }

    // ---------------------------------------------------------------- Sin usar

    private void DrawUnused()
    {
        var visible = unused.Where(u => Matches(u.Repo.Url)).ToList();
        Wrapped(Theme.TextSoft, "None of your installed plugins came from these repositories.");

        var footer = ImGui.GetFrameHeightWithSpacing() + ImGui.GetStyle().ItemSpacing.Y;
        using (var list = ImRaii.Child("##unusedList", new Vector2(0, -footer), true))
        {
            if (list)
            {
                if (visible.Count == 0 && cleaner.Ready) Colored(Theme.TextSoft, unused.Count == 0 ? "Nothing to clean up." : "No matches.");
                foreach (var usage in visible)
                {
                    using var id = ImRaii.PushId(usage.Repo.Url);
                    var on = selected.Contains(usage.Repo.Url);
                    if (ImGui.Checkbox("##pick", ref on))
                    {
                        if (on) selected.Add(usage.Repo.Url);
                        else selected.Remove(usage.Repo.Url);
                    }
                    ImGui.SameLine();
                    DrawRepo(usage.Repo.Url, usage.Repo.Enabled, ButtonWidth("Copy"));
                    ImGui.SameLine(RightEdge(ButtonWidth("Copy")));
                    CopyButton(usage.Repo.Url);
                    ImGui.Separator();
                }
            }
        }

        if (ImGui.Button("Select all")) selected.UnionWith(visible.Select(u => u.Repo.Url));
        ImGui.SameLine();
        if (ImGui.Button("Clear")) selected.Clear();
        var label = $"Remove selected ({selected.Count})";
        ImGui.SameLine(RightEdge(ButtonWidth(label)));
        using (ImRaii.Disabled(selected.Count == 0 || !cleaner.Ready))
            if (Theme.PrimaryButton($"{label}###remove")) ImGui.OpenPopup(ConfirmPopup);
        DrawConfirm();
    }

    private void DrawConfirm()
    {
        ImGui.SetNextWindowSize(new Vector2(460, 0) * ImGuiHelpers.GlobalScale);
        using var popup = ImRaii.PopupModal(ConfirmPopup, ImGuiWindowFlags.NoResize);
        if (!popup) return;

        // Se ven todos los elegidos, también los que el buscador esté ocultando.
        var rows = Math.Min(selected.Count, 8);
        using (var list = ImRaii.Child("##confirmList", new Vector2(0, rows * ImGui.GetTextLineHeightWithSpacing() + 16 * ImGuiHelpers.GlobalScale), true))
            if (list)
                foreach (var url in selected) ImGui.TextUnformatted(RepoAnalysis.DisplayName(url));
        Wrapped(Theme.Text, "They will be removed from Dalamud and kept in the Removed tab, where you can restore them.");
        Wrapped(Theme.Warn, "If Dalamud's settings window is open, close it first: saving it could bring them back.");

        if (Theme.PrimaryButton("Remove"))
        {
            Try("remove the repositories", () =>
            {
                var removed = cleaner.Remove(selected.ToList());
                Say(removed.Count == 1 ? "1 repository removed." : $"{removed.Count} repositories removed.");
            });
            selected.Clear();
            Refresh();
            ImGui.CloseCurrentPopup();
        }
        ImGui.SameLine();
        if (ImGui.Button("Cancel")) ImGui.CloseCurrentPopup();
    }

    // ---------------------------------------------------------------- En uso

    private void DrawInUse()
    {
        Wrapped(Theme.TextSoft, "These repositories keep your plugins updated. Disabled plugins count too.");
        using var list = ImRaii.Child("##inUseList", Vector2.Zero, true);
        if (!list) return;
        foreach (var usage in inUse.Where(u => Matches(u.Repo.Url, string.Join(' ', u.Plugins))))
        {
            using var id = ImRaii.PushId(usage.Repo.Url);
            DrawRepo(usage.Repo.Url, usage.Repo.Enabled, ButtonWidth("Copy"));
            ImGui.SameLine(RightEdge(ButtonWidth("Copy")));
            CopyButton(usage.Repo.Url);
            Wrapped(Theme.Text, string.Join(", ", usage.Plugins));
            ImGui.Separator();
        }
    }

    // ---------------------------------------------------------------- Los que faltan

    private void DrawMissing()
    {
        Wrapped(Theme.TextSoft, "Dalamud won't load or update these plugins because their repository is disabled or not in your list. They show as \"unknown repository\" in the plugin list.");
        using var list = ImRaii.Child("##missingList", Vector2.Zero, true);
        if (!list) return;
        if (missing.Count == 0 && cleaner.Ready) Colored(Theme.TextSoft, "Nothing is missing.");

        foreach (var repo in missing.Where(m => Matches(m.Url, string.Join(' ', m.Plugins))))
        {
            using var id = ImRaii.PushId(repo.Url);
            var action = repo.InList ? "Enable" : "Add";
            var buttons = ButtonWidth(action) + ButtonWidth("Copy") + ImGui.GetStyle().ItemSpacing.X;
            DrawRepo(repo.Url, !repo.InList, buttons);

            ImGui.SameLine(RightEdge(buttons));
            if (ImGui.Button(action))
                Try("add the repository", () =>
                {
                    cleaner.AddMissing(repo.Url);
                    Say($"{RepoAnalysis.DisplayName(repo.Url)} {(repo.InList ? "enabled" : "added")}. If its plugins still show a warning, the repository may be offline.");
                    nextRefresh = default;
                });
            ImGui.SameLine();
            CopyButton(repo.Url);

            Wrapped(Theme.Text, string.Join(", ", repo.Plugins));
            // Para que quede claro si lo quitó este plugin o ya faltaba.
            var removed = cleaner.History.FirstOrDefault(h => h.Url == repo.Url);
            Wrapped(removed is null ? Theme.TextSoft : Theme.Warn,
                removed is not null ? $"Removed with Repository Manager on {removed.RemovedAt.ToLocalTime():d}."
                : repo.InList ? "Disabled in your Dalamud settings."
                : "Not removed by Repository Manager.");
            ImGui.Separator();
        }
    }

    // ---------------------------------------------------------------- Quitados

    private void DrawRemoved()
    {
        Wrapped(Theme.TextSoft, "Everything you removed with Repository Manager.");
        using var list = ImRaii.Child("##removedList", Vector2.Zero, true);
        if (!list) return;
        if (cleaner.History.Count == 0) Colored(Theme.TextSoft, "Nothing here yet.");

        // Copia de la lista: Restore y Forget la cambian mientras se dibuja.
        foreach (var repo in cleaner.History.Where(r => Matches(r.Url, r.Note)).OrderByDescending(r => r.RemovedAt).ToList())
        {
            using var id = ImRaii.PushId(repo.Url);
            var buttons = ButtonWidth("Restore") + ButtonWidth("Copy") + ButtonWidth("Forget") + 2 * ImGui.GetStyle().ItemSpacing.X;
            DrawRepo(repo.Url, repo.WasEnabled, buttons);

            ImGui.SameLine(RightEdge(buttons));
            using (ImRaii.Disabled(!cleaner.Ready))
                if (ImGui.Button("Restore"))
                    Try("restore the repository", () =>
                    {
                        cleaner.Restore(repo);
                        Say($"{RepoAnalysis.DisplayName(repo.Url)} is back in Dalamud.");
                        nextRefresh = default;
                    });
            ImGui.SameLine();
            CopyButton(repo.Url);
            ImGui.SameLine();
            var ctrl = ImGui.GetIO().KeyCtrl;
            using (ImRaii.Disabled(!ctrl))
                if (ImGui.Button("Forget")) Try("update the removed list", () => cleaner.Forget(repo));
            if (ImGui.IsItemHovered(ImGuiHoveredFlags.AllowWhenDisabled)) ImGui.SetTooltip("Hold Ctrl and click to delete it from this list.");

            Colored(Theme.TextSoft, $"Removed {repo.RemovedAt.ToLocalTime():d}");
            ImGui.SameLine();
            DrawNote(repo);
            ImGui.Separator();
        }
    }

    // Lo escrito se queda en memoria; se guarda una sola vez al terminar (ver Draw y OnClose), no con cada letra.
    private void DrawNote(RemovedRepo repo)
    {
        var text = noteEdit is { } edit && edit.Repo == repo ? edit.Text : repo.Note;
        ImGui.SetNextItemWidth(-1);
        if (Theme.Input("##note", "Add a note...", ref text, 200)) noteEdit = (repo, text);
        if (ImGui.IsItemActive() && noteEdit?.Repo == repo) noteActive = true;
    }

    // Guarda la nota a medias, si hay una. También se llama al descargar el plugin.
    public void SavePendingNote()
    {
        if (noteEdit is not { } edit) return;
        noteEdit = null;
        Try("save the note", () => cleaner.SetNote(edit.Repo, edit.Text));
    }

    // ---------------------------------------------------------------- Piezas

    private bool Matches(string url, string extra = "") =>
        $"{RepoAnalysis.DisplayName(url)} {url} {extra}".Contains(search.Trim(), StringComparison.OrdinalIgnoreCase);

    // Nombre corto y, debajo, la dirección completa; se corta antes de llegar a los botones.
    private static void DrawRepo(string url, bool enabled, float reserved)
    {
        using var group = ImRaii.Group();
        var start = ImGui.GetCursorScreenPos();
        var right = start.X + ImGui.GetContentRegionAvail().X - reserved - ImGui.GetStyle().ItemSpacing.X;
        ImGui.PushClipRect(start, new Vector2(Math.Max(start.X + 1, right), start.Y + 3 * ImGui.GetTextLineHeightWithSpacing()), true);
        Colored(Theme.Lilac, RepoAnalysis.DisplayName(url) + (enabled ? "" : "  (disabled)"));
        Colored(Theme.TextSoft, url);
        ImGui.PopClipRect();
        if (ImGui.IsItemHovered() && ImGui.GetMousePos().X < right) ImGui.SetTooltip(url);
    }

    private void CopyButton(string url)
    {
        if (!ImGui.Button("Copy")) return;
        ImGui.SetClipboardText(url);
        Say("Address copied.");
    }

    private static float ButtonWidth(string label) => ImGui.CalcTextSize(label).X + 2 * ImGui.GetStyle().FramePadding.X;

    // Posición para SameLine que deja algo de este ancho pegado a la derecha.
    private static float RightEdge(float width) => ImGui.GetContentRegionMax().X - width;

    private static void Colored(Vector4 color, string text)
    {
        using var c = ImRaii.PushColor(ImGuiCol.Text, color);
        ImGui.TextUnformatted(text);
    }

    private static void Wrapped(Vector4 color, string text)
    {
        ImGui.PushTextWrapPos(0);
        Colored(color, text);
        ImGui.PopTextWrapPos();
    }
}

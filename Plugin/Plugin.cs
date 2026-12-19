using Dalamud.Game.Command;
using Dalamud.Interface.Windowing;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using RepoCleaner.Repos;
using RepoCleaner.Windows;

namespace RepoCleaner;

// Punto de entrada: Dalamud crea esta clase al cargar el plugin y llama a Dispose al descargarlo.
public sealed class Plugin : IDalamudPlugin
{
    private const string Command = "/repomanager";

    [PluginService] private static IDalamudPluginInterface PluginInterface { get; set; } = null!;
    [PluginService] private static ICommandManager Commands { get; set; } = null!;
    [PluginService] private static IPluginLog Log { get; set; } = null!;

    private readonly WindowSystem windows = new("RepoCleaner");
    private readonly MainWindow mainWindow;
    private readonly SettingsWindow settingsWindow;

    public Plugin()
    {
        var config = PluginInterface.GetPluginConfig() as Configuration
            ?? new Configuration { ThemeName = SharedTheme.Find(PluginInterface.ConfigFile.DirectoryName) };
        void Save() => PluginInterface.SavePluginConfig(config);
        Theme.Current = ThemePresets.Get(config.ThemeName);

        IRepoSource source;
        var compatible = true;
        try
        {
            source = new DalamudRepos(PluginInterface, Log);
        }
        catch (Exception e)
        {
            Log.Error(e, "This Dalamud version is not supported: repositories can't be changed.");
            source = new UnavailableRepos();
            compatible = false;
        }

        settingsWindow = new SettingsWindow(config, Save);
        mainWindow = new MainWindow(new Cleaner(source, config.Removed, Save, () => DateTime.UtcNow), compatible, Log, settingsWindow.Toggle);
        windows.AddWindow(mainWindow);
        windows.AddWindow(settingsWindow);

        PluginInterface.UiBuilder.Draw += windows.Draw;
        PluginInterface.UiBuilder.OpenMainUi += mainWindow.Toggle;
        PluginInterface.UiBuilder.OpenConfigUi += settingsWindow.Toggle;
        Commands.AddHandler(Command, new CommandInfo((_, _) => mainWindow.Toggle()) { HelpMessage = "Open Repository Manager." });
    }

    public void Dispose()
    {
        mainWindow.SavePendingNote();
        Commands.RemoveHandler(Command);
        PluginInterface.UiBuilder.OpenConfigUi -= settingsWindow.Toggle;
        PluginInterface.UiBuilder.OpenMainUi -= mainWindow.Toggle;
        PluginInterface.UiBuilder.Draw -= windows.Draw;
        windows.RemoveAllWindows();
    }
}

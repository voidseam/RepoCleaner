using Dalamud.Configuration;
using RepoCleaner.Repos;

namespace RepoCleaner;

// Ajustes e historial. Dalamud los escribe en la carpeta de configuración de los plugins.
[Serializable]
public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;

    // Tema de colores de las ventanas (nombre de ThemePresets).
    public string ThemeName { get; set; } = Windows.ThemePresets.Default.Name;

    // Los repos que se quitaron con este plugin.
    public List<RemovedRepo> Removed { get; set; } = [];
}

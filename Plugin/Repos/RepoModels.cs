namespace RepoCleaner.Repos;

// Un repositorio de la lista de Dalamud.
public sealed record RepoEntry(string Url, bool Enabled);

// De un plugin instalado solo interesa su nombre y de qué repo vino.
public sealed record PluginSource(string Name, string Url);

// Un repo y los plugins instalados que vinieron de él (vacío = no se usa).
public sealed record RepoUsage(RepoEntry Repo, IReadOnlyList<string> Plugins);

// Un repo del que vinieron plugins instalados, pero que falta en la lista o está desactivado (InList = está, desactivado).
public sealed record MissingRepo(string Url, bool InList, IReadOnlyList<string> Plugins);

// Un repo quitado con este plugin. Es una clase con "set" porque se guarda en la configuración.
[Serializable]
public sealed class RemovedRepo
{
    public string Url { get; set; } = "";
    public bool WasEnabled { get; set; } = true;
    public DateTime RemovedAt { get; set; }
    public string Note { get; set; } = "";
}

// Lo que el limpiador necesita de Dalamud. Al ser una interfaz, las pruebas usan una lista de mentira.
public interface IRepoSource
{
    // Dalamud ya terminó de cargar los plugins: antes, la lista de instalados está incompleta.
    bool Ready { get; }

    IReadOnlyList<RepoEntry> GetRepos();
    IReadOnlyList<PluginSource> GetPlugins();
    void Remove(IReadOnlyCollection<string> urls);
    void Add(RepoEntry repo);
    void Enable(string url);
}

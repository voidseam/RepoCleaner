namespace RepoCleaner.Repos;

// Se usa cuando esta versión de Dalamud no es compatible: el historial se puede ver, pero no se cambia nada.
public sealed class UnavailableRepos : IRepoSource
{
    public bool Ready => false;
    public IReadOnlyList<RepoEntry> GetRepos() => [];
    public IReadOnlyList<PluginSource> GetPlugins() => [];
    public void Remove(IReadOnlyCollection<string> urls) => throw new NotSupportedException();
    public void Add(RepoEntry repo) => throw new NotSupportedException();
    public void Enable(string url) => throw new NotSupportedException();
}

using System.Collections;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;

namespace RepoCleaner.Repos;

// Lee y cambia la lista de repos de Dalamud, igual que su ventana de ajustes. Se usa desde el hilo del juego.
public sealed class DalamudRepos : IRepoSource
{
    private readonly IDalamudPluginInterface pluginInterface;
    private readonly IPluginLog log;
    private readonly DalamudInternals api;
    private readonly object configuration;
    private readonly object pluginManager;

    // Lanza una excepción si esta versión de Dalamud no tiene lo que se necesita.
    public DalamudRepos(IDalamudPluginInterface pluginInterface, IPluginLog log)
    {
        this.pluginInterface = pluginInterface;
        this.log = log;
        api = DalamudInternals.Resolve(typeof(IDalamudPluginInterface).Assembly);
        configuration = api.GetConfiguration.Invoke(null, null) ?? throw new InvalidOperationException("Dalamud configuration is not available.");
        pluginManager = api.GetPluginManager.Invoke(null, null) ?? throw new InvalidOperationException("Dalamud plugin manager is not available.");
    }

    public bool Ready => (bool)api.PluginsReady.GetValue(pluginManager)!;

    public IReadOnlyList<RepoEntry> GetRepos() =>
        Current().Select(ToEntry).Where(r => !string.IsNullOrWhiteSpace(r.Url)).ToList();

    // Los plugins oficiales y los de desarrollo no traen dirección de repo: no coinciden con ninguno.
    public IReadOnlyList<PluginSource> GetPlugins() =>
        pluginInterface.InstalledPlugins.Select(p => new PluginSource(p.Name, p.Manifest.InstalledFromUrl ?? "")).ToList();

    public void Remove(IReadOnlyCollection<string> urls)
    {
        var all = Current();
        Apply(all.Where(r => !urls.Contains(ToEntry(r).Url)));
    }

    public void Add(RepoEntry repo)
    {
        var item = Activator.CreateInstance(api.RepoType, true)!;
        api.RepoUrl.SetValue(item, repo.Url);
        api.RepoEnabled.SetValue(item, repo.Enabled);
        Apply(Current().Append(item));
    }

    public void Enable(string url)
    {
        var all = Current();
        foreach (var repo in all.Where(r => ToEntry(r).Url == url)) api.RepoEnabled.SetValue(repo, true);
        Apply(all);
    }

    private List<object> Current() => ((IEnumerable)api.RepoList.GetValue(configuration)!).Cast<object>().ToList();

    private RepoEntry ToEntry(object repo) => new(api.RepoUrl.GetValue(repo) as string ?? "", (bool)api.RepoEnabled.GetValue(repo)!);

    // Pone una lista nueva en lugar de cambiar la que hay: Dalamud podría estar recorriéndola en otro hilo.
    private void Apply(IEnumerable<object> repos)
    {
        var list = (IList)Activator.CreateInstance(api.RepoList.PropertyType)!;
        foreach (var repo in repos) list.Add(repo);
        api.RepoList.SetValue(configuration, list);
        api.QueueSave.Invoke(configuration, null);

        // La lista ya cambió: si solo falla la recarga, se arregla sola en el próximo arranque.
        try
        {
            if (api.ReloadRepos.Invoke(pluginManager, [true]) is Task reload)
                reload.ContinueWith(t => log.Warning(t.Exception!, "Dalamud could not reload the repositories."), TaskContinuationOptions.OnlyOnFaulted);
        }
        catch (Exception e)
        {
            log.Warning(e, "Dalamud could not reload the repositories.");
        }
    }
}

namespace RepoCleaner.Repos;

// Las acciones del plugin: quitar repos guardándolos en el historial, restaurarlos y olvidarlos.
public sealed class Cleaner(IRepoSource source, List<RemovedRepo> history, Action save, Func<DateTime> now)
{
    public IReadOnlyList<RemovedRepo> History => history;

    public bool Ready => source.Ready;

    public IReadOnlyList<RepoUsage> Analyze() =>
        source.Ready ? RepoAnalysis.Analyze(source.GetRepos(), source.GetPlugins()) : [];

    // Quita los repos pedidos que SIGUEN sin usarse. Devuelve los que quitó de verdad.
    public IReadOnlyList<string> Remove(IReadOnlyCollection<string> urls)
    {
        var targets = Analyze().Where(u => u.Plugins.Count == 0 && urls.Contains(u.Repo.Url)).Select(u => u.Repo).ToList();
        if (targets.Count == 0) return [];

        // Primero el historial: si guardar falla, la excepción sale de aquí y no se quita nada.
        var before = history.ToList();
        foreach (var repo in targets)
        {
            var old = history.Find(h => h.Url == repo.Url);
            if (old is not null) history.Remove(old);
            history.Add(new RemovedRepo { Url = repo.Url, WasEnabled = repo.Enabled, RemovedAt = now(), Note = old?.Note ?? "" });
        }

        var saved = false;
        try
        {
            save();
            saved = true;
            source.Remove(targets.Select(r => r.Url).ToList());
        }
        catch
        {
            history.Clear();
            history.AddRange(before);
            if (saved) save();
            throw;
        }
        return targets.Select(r => r.Url).ToList();
    }

    // Vuelve a poner el repo en Dalamud (si no lo está ya) y lo saca del historial.
    public void Restore(RemovedRepo repo)
    {
        if (!source.Ready) return;
        if (!source.GetRepos().Any(r => r.Url == repo.Url)) source.Add(new RepoEntry(repo.Url, repo.WasEnabled));
        Forget(repo);
    }

    public IReadOnlyList<MissingRepo> FindMissing() =>
        source.Ready ? RepoAnalysis.FindMissing(source.GetRepos(), source.GetPlugins()) : [];

    // Añade un repo que falta, o lo activa si está en la lista. Si estaba en el historial, sale de él.
    public void AddMissing(string url)
    {
        if (!source.Ready) return;
        var existing = source.GetRepos().Where(r => r.Url == url).ToList();
        if (existing.Count == 0) source.Add(new RepoEntry(url, true));
        else if (!existing.Any(r => r.Enabled)) source.Enable(url);
        if (history.Find(h => h.Url == url) is { } old) Forget(old);
    }

    public void Forget(RemovedRepo repo)
    {
        if (history.Remove(repo)) save();
    }

    public void SetNote(RemovedRepo repo, string note)
    {
        note = note.Trim();
        if (repo.Note == note) return;
        repo.Note = note;
        save();
    }
}

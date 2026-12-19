namespace RepoCleaner.Repos;

// Cruza la lista de repos con los plugins instalados. Sin nada de Dalamud, para poder probarlo.
public static class RepoAnalysis
{
    public static IReadOnlyList<RepoUsage> Analyze(IEnumerable<RepoEntry> repos, IEnumerable<PluginSource> plugins)
    {
        var byRepo = plugins.ToLookup(p => Key(p.Url), p => p.Name);
        return repos
            .DistinctBy(r => r.Url)
            .Select(r => new RepoUsage(r, byRepo[Key(r.Url)].Distinct().Order(StringComparer.OrdinalIgnoreCase).ToList()))
            .ToList();
    }

    // Plugins cuyo repo falta o está desactivado: los que Dalamud marca como "unknown repository".
    // Aquí la dirección se compara exacta, como hace Dalamud. Los oficiales y los de desarrollo no cuentan.
    public static IReadOnlyList<MissingRepo> FindMissing(IEnumerable<RepoEntry> repos, IEnumerable<PluginSource> plugins)
    {
        var enabled = repos.ToLookup(r => r.Url, r => r.Enabled);
        return plugins
            .Where(p => Uri.TryCreate(p.Url, UriKind.Absolute, out var uri) && uri.Scheme is ("http" or "https"))
            .GroupBy(p => p.Url)
            .Where(g => !enabled[g.Key].Contains(true))
            .Select(g => new MissingRepo(g.Key, enabled.Contains(g.Key),
                g.Select(p => p.Name).Distinct().Order(StringComparer.OrdinalIgnoreCase).ToList()))
            .OrderBy(m => DisplayName(m.Url), StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    // Para comparar direcciones: sin http/https, mayúsculas ni barra final. Si dos se parecen tanto,
    // es mejor tomar el repo como "en uso" que quitar uno que sí hacía falta.
    public static string Key(string? url)
    {
        var key = (url ?? "").Trim();
        var scheme = key.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0) key = key[(scheme + 3)..];
        return key.TrimEnd('/').ToLowerInvariant();
    }

    // Nombre corto para la lista: "autor / repo" en GitHub, "sitio / archivo" en los demás.
    public static string DisplayName(string url)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return url;
        var parts = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries).Select(Uri.UnescapeDataString).ToArray();
        if (uri.Host is "raw.githubusercontent.com" or "github.com" && parts.Length >= 2) return $"{parts[0]} / {parts[1]}";
        if (parts.Length == 0) return uri.Host;
        var last = parts[^1];
        if (last.EndsWith(".json", StringComparison.OrdinalIgnoreCase)) last = last[..^5];
        return $"{uri.Host} / {last}";
    }
}

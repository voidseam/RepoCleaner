using System.Reflection;

namespace RepoCleaner.Repos;

// Las partes NO públicas de Dalamud que hacen falta, buscadas por su nombre (reflection).
// Si una actualización cambia algo, Resolve lanza un error y el plugin se queda sin tocar nada.
public sealed class DalamudInternals
{
    private const BindingFlags Any = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    public required Type RepoType { get; init; }
    public required PropertyInfo RepoUrl { get; init; }
    public required PropertyInfo RepoEnabled { get; init; }
    public required MethodInfo GetConfiguration { get; init; }
    public required PropertyInfo RepoList { get; init; }
    public required MethodInfo QueueSave { get; init; }
    public required MethodInfo GetPluginManager { get; init; }
    public required PropertyInfo PluginsReady { get; init; }
    public required MethodInfo ReloadRepos { get; init; }

    public static DalamudInternals Resolve(Assembly dalamud)
    {
        var service = FindType(dalamud, "Dalamud.Service`1");
        var configuration = FindType(dalamud, "Dalamud.Configuration.Internal.DalamudConfiguration");
        var manager = FindType(dalamud, "Dalamud.Plugin.Internal.PluginManager");
        var repo = FindType(dalamud, "Dalamud.Configuration.ThirdPartyRepoSettings");

        return new DalamudInternals
        {
            RepoType = repo,
            RepoUrl = FindProperty(repo, "Url", typeof(string)),
            RepoEnabled = FindProperty(repo, "IsEnabled", typeof(bool)),
            // Service<T>.Get() es como Dalamud reparte sus piezas internas.
            GetConfiguration = FindMethod(service.MakeGenericType(configuration), "Get"),
            RepoList = FindProperty(configuration, "ThirdRepoList", typeof(List<>).MakeGenericType(repo)),
            QueueSave = FindMethod(configuration, "QueueSave"),
            GetPluginManager = FindMethod(service.MakeGenericType(manager), "Get"),
            PluginsReady = FindProperty(manager, "PluginsReady", typeof(bool)),
            ReloadRepos = FindMethod(manager, "SetPluginReposFromConfigAsync", typeof(bool)),
        };
    }

    private static Type FindType(Assembly assembly, string name) =>
        assembly.GetType(name) ?? throw new MissingMemberException($"Dalamud type not found: {name}");

    private static PropertyInfo FindProperty(Type type, string name, Type expected) =>
        type.GetProperty(name, Any) is { } p && p.PropertyType == expected
            ? p
            : throw new MissingMemberException(type.FullName, name);

    private static MethodInfo FindMethod(Type type, string name, params Type[] parameters) =>
        type.GetMethod(name, Any, parameters) ?? throw new MissingMethodException(type.FullName, name);
}

using System.Reflection;
using System.Runtime.Loader;
using RepoCleaner.Repos;

namespace RepoCleaner.Tests;

// Contra el Dalamud instalado de verdad: si una actualización cambia lo que se usa, esta prueba lo dice.
public class DalamudInternalsTests
{
    private static Assembly LoadDalamud()
    {
        var folder = Environment.GetEnvironmentVariable("DALAMUD_HOME") is { Length: > 0 } home ? home : Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "XIVLauncher", "addon", "Hooks", "dev");
        var context = new AssemblyLoadContext("dalamud");
        context.Resolving += (c, name) =>
            Path.Combine(folder, name.Name + ".dll") is var file && File.Exists(file) ? c.LoadFromAssemblyPath(file) : null;
        return context.LoadFromAssemblyPath(Path.Combine(folder, "Dalamud.dll"));
    }

    [Fact]
    public void Everything_needed_exists_in_the_installed_Dalamud()
    {
        var api = DalamudInternals.Resolve(LoadDalamud());

        // Crear un repo y meterlo en una lista, como hace DalamudRepos.
        var repo = Activator.CreateInstance(api.RepoType, true)!;
        api.RepoUrl.SetValue(repo, "https://a.com");
        api.RepoEnabled.SetValue(repo, true);
        var list = (System.Collections.IList)Activator.CreateInstance(api.RepoList.PropertyType)!;
        list.Add(repo);
        Assert.Equal("https://a.com", api.RepoUrl.GetValue(list[0]));
        Assert.True(api.RepoList.CanWrite);
        Assert.True(api.GetConfiguration.IsStatic && api.GetPluginManager.IsStatic);
        Assert.Equal(typeof(Task), api.ReloadRepos.ReturnType);
    }

    [Fact]
    public void A_different_Dalamud_is_reported() =>
        Assert.ThrowsAny<MissingMemberException>(() => DalamudInternals.Resolve(typeof(string).Assembly));
}

using RepoCleaner.Repos;

namespace RepoCleaner.Tests;

public class CleanerTests
{
    private const string A = "https://a.com/repo.json", B = "https://b.com/repo.json", C = "https://c.com/repo.json";
    private static readonly DateTime Now = new(2026, 12, 19, 12, 0, 0, DateTimeKind.Utc);

    private sealed class FakeSource : IRepoSource
    {
        public bool Ready { get; set; } = true;
        public bool FailRemove;
        public List<RepoEntry> Repos = [new(A, true), new(B, false), new(C, true)];
        public List<PluginSource> Plugins = [new("Used", C)];
        public IReadOnlyList<RepoEntry> GetRepos() => Repos;
        public IReadOnlyList<PluginSource> GetPlugins() => Plugins;
        public void Add(RepoEntry repo) => Repos.Add(repo);
        public void Enable(string url) => Repos = Repos.Select(r => r.Url == url ? r with { Enabled = true } : r).ToList();
        public void Remove(IReadOnlyCollection<string> urls)
        {
            if (FailRemove) throw new InvalidOperationException();
            Repos.RemoveAll(r => urls.Contains(r.Url));
        }
    }

    private readonly FakeSource source = new();
    private readonly List<RemovedRepo> history = [];
    private Action save = () => { };
    private Cleaner Create() => new(source, history, () => save(), () => Now);

    [Fact]
    public void Removes_and_remembers()
    {
        // Al guardar, el historial ya está completo y el repo sigue en Dalamud.
        save = () => { Assert.Equal(2, history.Count); Assert.Equal(3, source.Repos.Count); };
        Assert.Equal([A, B], Create().Remove([A, B]));
        Assert.Equal([C], source.Repos.Select(r => r.Url));
        Assert.True(history[0].WasEnabled);
        Assert.False(history[1].WasEnabled);
        Assert.Equal(Now, history[0].RemovedAt);
    }

    [Fact]
    public void Never_removes_a_repo_in_use()
    {
        source.Plugins.Add(new("Just installed", A));
        Assert.Equal([B], Create().Remove([A, B, C]));
        Assert.Equal([A, C], source.Repos.Select(r => r.Url));
    }

    [Fact]
    public void Does_nothing_while_plugins_are_still_loading()
    {
        source.Ready = false;
        Assert.Empty(Create().Analyze());
        Assert.Empty(Create().Remove([A]));
        Assert.Equal(3, source.Repos.Count);
    }

    [Fact]
    public void If_saving_fails_nothing_is_removed()
    {
        save = () => throw new IOException();
        Assert.Throws<IOException>(() => Create().Remove([A]));
        Assert.Equal(3, source.Repos.Count);
        Assert.Empty(history);
    }

    [Fact]
    public void If_removing_fails_the_history_goes_back()
    {
        source.FailRemove = true;
        Assert.Throws<InvalidOperationException>(() => Create().Remove([A]));
        Assert.Empty(history);
    }

    [Fact]
    public void Restores_with_its_enabled_state()
    {
        var cleaner = Create();
        cleaner.Remove([B]);
        cleaner.Restore(history[0]);
        Assert.Contains(new RepoEntry(B, false), source.Repos);
        Assert.Empty(history);
    }

    [Fact]
    public void Restoring_is_ignored_when_Dalamud_is_not_available()
    {
        history.Add(new RemovedRepo { Url = A });
        new Cleaner(new UnavailableRepos(), history, () => { }, () => Now).Restore(history[0]);
        Assert.Single(history);
    }

    [Fact]
    public void Restoring_a_repo_already_added_by_hand_does_not_duplicate_it()
    {
        var cleaner = Create();
        cleaner.Remove([A]);
        source.Repos.Add(new(A, true));
        cleaner.Restore(history[0]);
        Assert.Single(source.Repos, r => r.Url == A);
    }

    [Fact]
    public void Removing_again_keeps_the_note_and_one_entry()
    {
        var cleaner = Create();
        cleaner.Remove([A]);
        cleaner.SetNote(history[0], " housing ");
        source.Repos.Add(new(A, true));
        cleaner.Remove([A]);
        Assert.Equal("housing", Assert.Single(history).Note);
    }

    [Fact]
    public void An_unchanged_note_is_not_saved()
    {
        var cleaner = Create();
        cleaner.Remove([A]);
        var saves = 0;
        save = () => saves++;
        cleaner.SetNote(history[0], "");
        Assert.Equal(0, saves);
        cleaner.SetNote(history[0], "x");
        Assert.Equal(1, saves);
    }

    [Fact]
    public void Finds_plugins_whose_repo_is_missing_or_disabled()
    {
        source.Plugins = [new("Off", B), new("Gone 2", "https://gone.com/repo.json"), new("Gone 1", "https://gone.com/repo.json"),
            new("Fine", C), new("Official", "OFFICIAL"), new("Dev", "")];
        var missing = Create().FindMissing();
        Assert.Equal([B, "https://gone.com/repo.json"], missing.Select(m => m.Url));
        Assert.Equal([true, false], missing.Select(m => m.InList));
        Assert.Equal(["Gone 1", "Gone 2"], missing[1].Plugins);
        source.Ready = false;
        Assert.Empty(Create().FindMissing());
    }

    [Fact]
    public void Adds_a_missing_repo_and_enables_a_disabled_one()
    {
        source.Plugins = [new("Off", B), new("Gone", "https://gone.com/repo.json")];
        history.Add(new RemovedRepo { Url = "https://gone.com/repo.json" });
        var cleaner = Create();
        foreach (var repo in cleaner.FindMissing()) cleaner.AddMissing(repo.Url);
        Assert.Equal(4, source.Repos.Count);
        Assert.All(source.Repos, r => Assert.True(r.Enabled));
        Assert.Empty(cleaner.FindMissing());
        Assert.Empty(history);
    }
}

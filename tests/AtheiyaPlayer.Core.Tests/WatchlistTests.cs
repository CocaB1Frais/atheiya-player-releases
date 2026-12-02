namespace AtheiyaPlayer.Core.Tests;

public class WatchlistTests : IDisposable
{
    readonly string folder = Path.Combine(Path.GetTempPath(), "atheiya-wl-" + Guid.NewGuid().ToString("N"));
    string File1 => Path.Combine(folder, "watchlist.txt");

    public void Dispose() { try { Directory.Delete(folder, true); } catch (IOException) { } }

    [Fact]
    public void Toggle_adds_newest_first_and_removes_on_the_second_call()
    {
        var list = new Watchlist(File1);

        Assert.True(list.Toggle("a"));
        Assert.True(list.Toggle("b"));
        Assert.Equal(["b", "a"], list.Ids);
        Assert.True(list.Contains("a"));

        Assert.False(list.Toggle("a"));
        Assert.Equal(["b"], list.Ids);
        Assert.False(list.Contains("a"));
    }

    [Fact]
    public void The_list_survives_a_restart()
    {
        new Watchlist(File1).Toggle("a");
        var again = new Watchlist(File1);
        again.Toggle("b");

        Assert.Equal(["b", "a"], new Watchlist(File1).Ids);
    }

    [Fact]
    public void A_missing_or_blank_file_gives_an_empty_list()
    {
        Assert.Empty(new Watchlist(File1).Ids);
        Directory.CreateDirectory(folder);
        File.WriteAllText(File1, "\n  \n");
        Assert.Empty(new Watchlist(File1).Ids);
    }
}

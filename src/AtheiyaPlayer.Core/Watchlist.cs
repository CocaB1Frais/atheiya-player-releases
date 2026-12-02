namespace AtheiyaPlayer.Core;

/// <summary>
/// "À regarder": the titles the user put aside. One id per line in a small file on this PC (a Jellyfin playlist cannot hold a whole show),
/// newest first. The titles themselves are read from the server by id when the page opens.
/// </summary>
public sealed class Watchlist
{
    readonly string path;
    readonly List<string> ids;

    public Watchlist(string path)
    {
        this.path = path;
        try { ids = File.Exists(path) ? File.ReadAllLines(path).Select(l => l.Trim()).Where(l => l.Length > 0).Distinct().ToList() : []; }
        catch (IOException) { ids = []; } // an unreadable list starts empty rather than stopping the app
    }

    /// <summary>Newest first.</summary>
    public IReadOnlyList<string> Ids => ids;

    public bool Contains(string itemId) => ids.Contains(itemId);

    /// <summary>Adds the title, or removes it when it is already there. Returns true when it is in the list afterwards.</summary>
    public bool Toggle(string itemId)
    {
        var added = !ids.Remove(itemId);
        if (added) ids.Insert(0, itemId);
        Save();
        return added;
    }

    void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            var tmp = path + ".tmp"; // written whole then swapped in: a crash never leaves half a list
            File.WriteAllLines(tmp, ids);
            File.Move(tmp, path, overwrite: true);
        }
        catch (IOException) { /* the change holds until the app closes */ }
    }
}

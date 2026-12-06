using System.Globalization;
using System.Text.Json;

namespace UnlimitedGraffiti;

public sealed record SavedGraffiti(int Id, int TintId);

public sealed class SelectionStore(string directory)
{
    private string PlayerFile(ulong steamId)
    {
        if (steamId == 0)
            throw new ArgumentOutOfRangeException(nameof(steamId));
        return Path.Combine(directory, steamId.ToString(CultureInfo.InvariantCulture) + ".json");
    }

    public SavedGraffiti? Read(ulong steamId)
    {
        string json;
        try { json = File.ReadAllText(PlayerFile(steamId)); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
        var selection = JsonSerializer.Deserialize<SavedGraffiti>(json);
        if (selection == null || selection.Id <= 0 || selection.Id > ushort.MaxValue
            || selection.TintId < 0 || selection.TintId > ushort.MaxValue)
            throw new JsonException("Invalid saved graffiti selection.");
        return selection;
    }

    public void Save(ulong steamId, SavedGraffiti selection)
    {
        string target = PlayerFile(steamId);
        Directory.CreateDirectory(directory);
        string temporary = target + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
            {
                JsonSerializer.Serialize(stream, selection);
                stream.Flush(flushToDisk: true);
            }
            // Same-directory rename leaves the previous selection intact on a failed write.
            File.Move(temporary, target, overwrite: true);
        }
        finally
        {
            try { File.Delete(temporary); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}

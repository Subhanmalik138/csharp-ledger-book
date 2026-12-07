using System.Text.Json;

namespace LedgerBook.Core;

/// <summary>
/// Persists a whole book as one JSON file. Saves are atomic: the new content
/// is written to a temp file in the same directory and renamed over the old
/// file, so a crash mid-save leaves either the old book or the new one —
/// never a torn half-file.
/// </summary>
public static class JsonBookStore
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true
    };

    public static Book Load(string path)
    {
        if (!File.Exists(path))
            throw new LedgerException($"Book file '{path}' does not exist. Run 'init' first.");
        var json = File.ReadAllText(path);
        var book = JsonSerializer.Deserialize<Book>(json, Options)
            ?? throw new LedgerException($"Book file '{path}' is empty or invalid JSON.");
        return book;
    }

    public static void Save(Book book, string path)
    {
        var directory = Path.GetDirectoryName(Path.GetFullPath(path));
        Directory.CreateDirectory(directory!);
        var tempPath = Path.Combine(directory!, $".{Path.GetFileName(path)}.{Guid.NewGuid():N}.tmp");
        try
        {
            File.WriteAllText(tempPath, JsonSerializer.Serialize(book, Options));
            File.Move(tempPath, path, overwrite: true);
        }
        finally
        {
            if (File.Exists(tempPath))
                File.Delete(tempPath);
        }
    }

    public static Book CreateNew(string name, string currency, string path)
    {
        if (File.Exists(path))
            throw new LedgerException($"Book file '{path}' already exists.");
        var book = new Book { Name = name, Currency = currency.Trim().ToUpperInvariant() };
        Save(book, path);
        return book;
    }
}

using System.Text.Json;
using System.Text.Json.Serialization;

namespace Fleet.Web.Website.Frontend;

/// <summary>
/// The Vite build manifest (<c>.vite/manifest.json</c>): maps each source entry to its hashed output files.
/// </summary>
/// <remarks>See https://vite.dev/guide/backend-integration.</remarks>
public sealed class ViteManifest
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    private readonly IReadOnlyDictionary<string, ViteManifestChunk> _chunks;

    private ViteManifest(IReadOnlyDictionary<string, ViteManifestChunk> chunks) => _chunks = chunks;

    public static ViteManifest Parse(string json)
        => new(JsonSerializer.Deserialize<Dictionary<string, ViteManifestChunk>>(json, Options) ?? []);

    /// <summary>
    /// Returns the files to load for an entry, relative to the build output, or <c>null</c> when the
    /// manifest has no such entry. Stylesheets and preloads include those of the chunks it imports.
    /// </summary>
    /// <param name="entry">The entry's source path as in <c>vite.config.ts</c>, e.g. <c>src/fleet.ts</c>.</param>
    public ViteEntryAssets? Resolve(string entry)
    {
        if (!_chunks.TryGetValue(entry, out var chunk) || string.IsNullOrEmpty(chunk.File))
        {
            return null;
        }

        var styles = new List<string>();
        var preloads = new List<string>();
        var visited = new HashSet<string>(StringComparer.Ordinal) { entry };

        AddStyles(chunk, styles);
        foreach (var import in chunk.Imports)
        {
            AddImport(import, styles, preloads, visited);
        }

        return new ViteEntryAssets(chunk.File, styles, preloads);
    }

    private void AddImport(string key, List<string> styles, List<string> preloads, HashSet<string> visited)
    {
        if (!visited.Add(key) || !_chunks.TryGetValue(key, out var chunk))
        {
            return;
        }

        if (!string.IsNullOrEmpty(chunk.File) && !preloads.Contains(chunk.File))
        {
            preloads.Add(chunk.File);
        }

        AddStyles(chunk, styles);
        foreach (var import in chunk.Imports)
        {
            AddImport(import, styles, preloads, visited);
        }
    }

    private static void AddStyles(ViteManifestChunk chunk, List<string> styles)
    {
        foreach (var css in chunk.Css.Where(css => !styles.Contains(css)))
        {
            styles.Add(css);
        }
    }

    private sealed class ViteManifestChunk
    {
        public string File { get; init; } = string.Empty;

        public string[] Css { get; init; } = [];

        public string[] Imports { get; init; } = [];

        [JsonPropertyName("isEntry")]
        public bool IsEntry { get; init; }
    }
}

/// <summary>
/// Output files of one Vite entry, relative to the build output folder.
/// </summary>
/// <param name="Script">The entry's ES module.</param>
/// <param name="Styles">Stylesheets of the entry and the chunks it imports.</param>
/// <param name="Preloads">Imported chunks, for <c>modulepreload</c>.</param>
public sealed record ViteEntryAssets(string Script, IReadOnlyList<string> Styles, IReadOnlyList<string> Preloads);

using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;

namespace Fleet.Web.Website.Frontend;

/// <summary>
/// Loads the Vite manifest from <c>wwwroot/dist/.vite/manifest.json</c>. The manifest is read again
/// when the file changes, so <c>npm run dev</c> (a watching build) works without restarting the site.
/// </summary>
public sealed class ViteManifestProvider
{
    /// <summary>URL path of the build output; matches <c>base</c> in <c>vite.config.ts</c>.</summary>
    public const string BasePath = "/dist/";

    private const string ManifestPath = "dist/.vite/manifest.json";

    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<ViteManifestProvider> _logger;
    private readonly Lock _lock = new();

    private ViteManifest? _manifest;
    private DateTimeOffset _lastModified;

    public ViteManifestProvider(IWebHostEnvironment environment, ILogger<ViteManifestProvider> logger)
    {
        _environment = environment;
        _logger = logger;
    }

    /// <summary>The current manifest, or <c>null</c> when the front-end has not been built.</summary>
    public ViteManifest? GetManifest()
    {
        var file = _environment.WebRootFileProvider.GetFileInfo(ManifestPath);
        if (!file.Exists)
        {
            return null;
        }

        lock (_lock)
        {
            if (_manifest is not null && file.LastModified == _lastModified)
            {
                return _manifest;
            }

            try
            {
                using var reader = new StreamReader(file.CreateReadStream());
                _manifest = ViteManifest.Parse(reader.ReadToEnd());
                _lastModified = file.LastModified;
            }
            catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException)
            {
                // A watching build may be rewriting the file; keep the previous manifest.
                _logger.LogWarning(ex, "Could not read the Vite manifest {Path}", ManifestPath);
            }

            return _manifest;
        }
    }
}

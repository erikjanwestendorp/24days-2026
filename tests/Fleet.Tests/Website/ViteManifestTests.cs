using Fleet.Web.Website.Frontend;

namespace Fleet.Tests.Website;

public class ViteManifestTests
{
    // Shape of a Vite manifest with a shared chunk and CSS (see https://vite.dev/guide/backend-integration).
    private const string ManifestJson = """
        {
          "src/fleet.ts": {
            "file": "assets/fleet-0vXbK4Uy.js",
            "name": "fleet",
            "src": "src/fleet.ts",
            "isEntry": true,
            "imports": ["_shared-B7PI925R.js", "_maplibre-Dq1a2b3c.js"],
            "css": ["assets/fleet-5UjPuW-k.css"]
          },
          "_shared-B7PI925R.js": {
            "file": "assets/shared-B7PI925R.js",
            "name": "shared",
            "css": ["assets/shared-ChJ_j-JJ.css"]
          },
          "_maplibre-Dq1a2b3c.js": {
            "file": "assets/maplibre-Dq1a2b3c.js",
            "name": "maplibre",
            "imports": ["_shared-B7PI925R.js"],
            "css": ["assets/maplibre-9xYz.css"]
          }
        }
        """;

    [Test]
    public void Resolve_ReturnsTheEntryScriptWithTheStylesAndPreloadsOfItsImports()
    {
        var assets = ViteManifest.Parse(ManifestJson).Resolve("src/fleet.ts");

        Assert.That(assets, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(assets!.Script, Is.EqualTo("assets/fleet-0vXbK4Uy.js"));
            Assert.That(assets.Styles, Is.EqualTo(new[]
            {
                "assets/fleet-5UjPuW-k.css", "assets/shared-ChJ_j-JJ.css", "assets/maplibre-9xYz.css",
            }));
            Assert.That(assets.Preloads, Is.EqualTo(new[] { "assets/shared-B7PI925R.js", "assets/maplibre-Dq1a2b3c.js" }),
                "each chunk once, even when imported twice");
        });
    }

    [Test]
    public void Resolve_UnknownEntry_ReturnsNull()
        => Assert.That(ViteManifest.Parse(ManifestJson).Resolve("src/unknown.ts"), Is.Null);

    [Test]
    public void Resolve_EntryWithoutImports_HasNoStylesOrPreloads()
    {
        var assets = ViteManifest.Parse("""
            { "src/fleet.ts": { "file": "assets/fleet-0vXbK4Uy.js", "src": "src/fleet.ts", "isEntry": true } }
            """).Resolve("src/fleet.ts");

        Assert.Multiple(() =>
        {
            Assert.That(assets!.Script, Is.EqualTo("assets/fleet-0vXbK4Uy.js"));
            Assert.That(assets.Styles, Is.Empty);
            Assert.That(assets.Preloads, Is.Empty);
        });
    }

    [Test]
    public void Resolve_CircularImports_DoesNotLoop()
    {
        var assets = ViteManifest.Parse("""
            {
              "src/fleet.ts": { "file": "assets/fleet.js", "isEntry": true, "imports": ["_a.js"] },
              "_a.js": { "file": "assets/a.js", "imports": ["_b.js"] },
              "_b.js": { "file": "assets/b.js", "imports": ["_a.js", "src/fleet.ts"] }
            }
            """).Resolve("src/fleet.ts");

        Assert.That(assets!.Preloads, Is.EqualTo(new[] { "assets/a.js", "assets/b.js" }));
    }

    [Test]
    public void Render_WritesStylesheetsPreloadsAndTheModuleScript()
    {
        var html = ViteEntryTagHelper.Render(
            new ViteEntryAssets("assets/fleet.js", ["assets/fleet.css"], ["assets/shared.js"]), "/dist/");

        Assert.That(html, Is.EqualTo(
            "<link rel=\"stylesheet\" href=\"/dist/assets/fleet.css\" />\n" +
            "<link rel=\"modulepreload\" href=\"/dist/assets/shared.js\" />\n" +
            "<script type=\"module\" src=\"/dist/assets/fleet.js\"></script>\n"));
    }

    [Test]
    public void Render_EncodesUrls()
    {
        var html = ViteEntryTagHelper.Render(new ViteEntryAssets("assets/\"><script>.js", [], []), "/dist/");

        Assert.That(html, Does.Not.Contain("\"><script>"));
    }
}

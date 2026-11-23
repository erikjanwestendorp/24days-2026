using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Hosting;

namespace Fleet.Web.Website.Frontend;

/// <summary>
/// Renders the stylesheets, module preloads and script of a Vite entry:
/// <c>&lt;vite-entry name="src/fleet.ts" /&gt;</c>. Place it in the page head; module scripts are deferred.
/// </summary>
/// <remarks>
/// Renders nothing when the front-end has not been built (for example on a .NET-only machine without Node),
/// so the server-rendered page keeps working. In Development an HTML comment says how to build it.
/// </remarks>
[HtmlTargetElement("vite-entry", Attributes = "name", TagStructure = TagStructure.WithoutEndTag)]
public sealed class ViteEntryTagHelper : TagHelper
{
    private readonly ViteManifestProvider _manifestProvider;
    private readonly IWebHostEnvironment _environment;

    public ViteEntryTagHelper(ViteManifestProvider manifestProvider, IWebHostEnvironment environment)
    {
        _manifestProvider = manifestProvider;
        _environment = environment;
    }

    /// <summary>The entry's source path as in <c>vite.config.ts</c>, e.g. <c>src/fleet.ts</c>.</summary>
    public string Name { get; set; } = string.Empty;

    [ViewContext]
    [HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; } = null!;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = null;

        var assets = _manifestProvider.GetManifest()?.Resolve(Name);
        if (assets is null)
        {
            if (_environment.IsDevelopment())
            {
                output.Content.SetHtmlContent(
                    $"<!-- vite-entry: '{HtmlEncoder.Default.Encode(Name)}' is not built. Run 'npm run build' in src/Fleet.Web.UI/Client. -->");
            }
            else
            {
                output.SuppressOutput();
            }

            return;
        }

        output.Content.SetHtmlContent(Render(assets, ViewContext.HttpContext.Request.PathBase + ViteManifestProvider.BasePath));
    }

    internal static string Render(ViteEntryAssets assets, string basePath)
    {
        string Url(string file) => HtmlEncoder.Default.Encode(basePath + file);

        var html = new System.Text.StringBuilder();
        foreach (var style in assets.Styles)
        {
            html.Append($"<link rel=\"stylesheet\" href=\"{Url(style)}\" />\n");
        }

        foreach (var preload in assets.Preloads)
        {
            html.Append($"<link rel=\"modulepreload\" href=\"{Url(preload)}\" />\n");
        }

        html.Append($"<script type=\"module\" src=\"{Url(assets.Script)}\"></script>\n");
        return html.ToString();
    }
}

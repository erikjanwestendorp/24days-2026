# Fleet

Umbraco 17 customer project (.NET 10).

## Solution structure

| Project | Purpose |
|---|---|
| `src/Fleet.Web.UI` | Umbraco site (startup project) |
| `src/Fleet.Web.Website` | Front-end code: controllers, view components, surface controllers |
| `src/Fleet.Web.Backoffice` | Backoffice extensions |
| `src/Fleet.Core` | Shared domain logic and services |
| `src/Fleet.Data` | ModelsBuilder models (`ContentTypes/`) |
| `src/Fleet.Automations` | Umbraco Automate extensions (connection types, actions) |
| `tests/Fleet.Tests` | NUnit tests |

Package versions are managed centrally in `Directory.Packages.props`; shared MSBuild settings live in `Directory.Build.props`.

## Local development

Run the site:

```sh
dotnet run --project src/Fleet.Web.UI/Fleet.Web.UI.csproj
```

On the first run Umbraco installs unattended on a local SQLite database (`src/Fleet.Web.UI/umbraco/Data/Umbraco.sqlite.db`, ignored by git). Log in to the backoffice at `/umbraco` with:

| Setting | Value |
|---|---|
| UnattendedUserName | `admin@example.com` |
| UnattendedUserEmail | `admin@example.com` |
| UnattendedUserPassword | `0123456789` |

> These are **local development credentials only**, intended solely for local development against a SQLite database. They may only appear in `src/Fleet.Web.UI/appsettings.Development.json` and this README. Never use them in `appsettings.json`, other appsettings files, pipelines or any shared environment.

### Umbraco Automate

[Umbraco Automate](https://docs.umbraco.com/umbraco-automate) (`Umbraco.Automate` 17.x) is installed in `Fleet.Web.UI`. It registers itself automatically; no code changes are needed.

- Locally it uses its own SQLite database (`umbracoAutomateDbDSN` in `appsettings.Development.json` → `umbraco/Data/UmbracoAutomate.sqlite.db`, ignored by git). The first run applies its migrations.
- Other environments need either a dedicated `umbracoAutomateDbDSN` connection string, or `Umbraco:Automate:UseNamedConnectionString` set to `umbracoDbDSN` to share the CMS database (required on Umbraco Cloud).
- If the **Automation** section is missing in the backoffice, enable it for the user group under Users → User Groups → Sections.

#### Škoda integration (`src/Fleet.Automations/Skoda`)

Taken from the community project [Umbraco.Community.Automate](https://github.com/umbraco-community/Umbraco.Community.Automate/tree/main/Skoda) (commit `d87f609`) until that package is published on NuGet. Only a subset is included for this demo:

- **Connection type** `Škoda` (`community.skoda`): API key and VIN from the MyŠkoda app.
- **Action** `Get Vehicle Status` (`community.automate.skoda.getVehicleStatus`), with its settings and output.
- The API client, trimmed to `GetVehicleAsync`, plus the response models, options and composer.
- The `icon-skoda` backoffice icon, served from `/App_Plugins/FleetAutomations`.

The aliases match the community package, so once it is published this folder can be removed in favour of the NuGet package without breaking existing connections and automations. The API base URL can be overridden with `Umbraco:Community:Automate:Skoda:BaseUrl`.

### ModelsBuilder

- Mode: `SourceCodeManual`. Generate models from the backoffice (Settings → Models Builder → Generate models) after changing document types, then rebuild.
- Models are written to `src/Fleet.Data/ContentTypes` with namespace `Fleet.Data.ContentTypes` (configured in `appsettings.Development.json`). Commit the generated files.
- After the first model generation, add the following line to `src/Fleet.Web.UI/Views/_ViewImports.cshtml`:

  ```cshtml
  @using Fleet.Data.ContentTypes
  ```

  Do not add it before models exist; the namespace would not resolve and Razor compilation would fail.

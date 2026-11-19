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

#### Status of multiple vehicles in one run (temporary)

Automate 17.6.0 runs a step against a single connection. Until [umbraco/Umbraco.Automate#599](https://github.com/umbraco/Umbraco.Automate/pull/599) (connection bindings on steps) and [#600](https://github.com/umbraco/Umbraco.Automate/pull/600) (Get Connections action) are released, this project contains a workaround:

| Upstream PR | Workaround in `src/Fleet.Automations` |
|---|---|
| #600 Get Connections | `Actions/GetConnectionsAction` (`community.automate.getConnections`) plus the `Community.Automate.ConnectionTypePicker` property editor in `wwwroot/PropertyEditors`. |
| #599 Connection binding on a step | `Connections/ConnectionBindingResolver` and an optional, bindable **Connection** setting on Get Vehicle Status. It applies the same checks as the PR: the value must be a connection ID that is allowed in the workspace, exists and is a Škoda connection; otherwise the step fails without retrying. |

Build the automation like this:

1. **Get Connections**, connection type `Škoda`. Its `notFound` outcome fires when the workspace has no Škoda connections.
2. **For Each** over `${ steps.<get-connections-alias>.connections }`.
3. Inside the loop, **Get Vehicle Status** with **Connection** bound to `${ loop.item.id }`. Leave the step's own connection empty; the bound setting takes precedence over it.

The workspace must allow every Škoda connection that should be included.

When the upstream PRs are released, switch the automation to the built-in `umbracoAutomate.getConnections` action and the step's connection binding, then remove `GetConnectionsAction`, the picker, `ConnectionBindingResolver` and the **Connection** setting.

### uSync

[uSync](https://github.com/KevinJump/uSync) (`uSync` 17.x) keeps the Umbraco schema in source control under `src/Fleet.Web.UI/uSync/`. Commit that folder.

**Only settings are synchronised, never content.** Vehicle nodes hold vehicle data and locations, and this repository may become public. The restrictions live in `appsettings.json`, so they apply in every environment:

| Setting | Effect |
|---|---|
| `Sets:Default:DisabledHandlers`: `ContentHandler`, `ContentTemplateHandler`, `MediaHandler`, `DomainHandler`, `WebhookHandler` | These handlers are switched off for **every** operation: save, dashboard export/import and startup. Webhooks are excluded too, because their headers can contain secrets. |
| `Settings:ExportOnSave` / `UIEnabledGroups`: `Settings` | Saving and the uSync dashboard only work on the Settings group. |
| `Sets:Default:Handlers:{DictionaryHandler,RelationTypeHandler}:Group`: `Settings` | Dictionary items and relation types belong to uSync's Content group by default. They are moved to Settings because they are schema, not content. |

What is synchronised: document types, data types, media types, member types, templates, languages, dictionary items and relation types. Uninstalled add-ons such as uSync.Complete (members and users) are not involved.

- **Exporting:** saving one of these items in the backoffice writes it to disk.
- **Fresh clone:** the first run after the unattended install imports the uSync folder (`ImportOnFirstBoot` in `appsettings.Development.json`), so a new database gets the full schema.
- **Existing local database:** the first-boot import does not run. Do a one-off **Settings → uSync → Export** to write the current schema.
- **After pulling schema changes** made by others: run an import from the backoffice (Settings → uSync → Import), or restart with an empty database.

### ModelsBuilder

- Mode: `SourceCodeManual`. Generate models from the backoffice (Settings → Models Builder → Generate models) after changing document types, then rebuild.
- Models are written to `src/Fleet.Data/ContentTypes` with namespace `Fleet.Data.ContentTypes` (configured in `appsettings.Development.json`). Commit the generated files.
- After the first model generation, add the following line to `src/Fleet.Web.UI/Views/_ViewImports.cshtml`:

  ```cshtml
  @using Fleet.Data.ContentTypes
  ```

  Do not add it before models exist; the namespace would not resolve and Razor compilation would fail.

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

### ModelsBuilder

- Mode: `SourceCodeManual`. Generate models from the backoffice (Settings → Models Builder → Generate models) after changing document types, then rebuild.
- Models are written to `src/Fleet.Data/ContentTypes` with namespace `Fleet.Data.ContentTypes` (configured in `appsettings.Development.json`). Commit the generated files.
- After the first model generation, add the following line to `src/Fleet.Web.UI/Views/_ViewImports.cshtml`:

  ```cshtml
  @using Fleet.Data.ContentTypes
  ```

  Do not add it before models exist; the namespace would not resolve and Razor compilation would fail.

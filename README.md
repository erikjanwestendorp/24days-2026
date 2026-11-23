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

The Fleet page is for fleet staff only (see [Fleet staff login](#fleet-staff-login)). In Development the site creates a demo member in the **Wagenpark** group, to sign in on the front-end:

| Setting (`Fleet:Access:DemoMember`) | Value |
|---|---|
| Email (also the username) | `member@example.com` |
| Password | `0123456789` |

> The same rule applies: **local development only**, configured in `src/Fleet.Web.UI/appsettings.Development.json` and documented here. The demo member is only created when the environment is Development.

### Umbraco Automate

[Umbraco Automate](https://docs.umbraco.com/umbraco-automate) (`Umbraco.Automate` 17.x) is installed in `Fleet.Web.UI`. It registers itself automatically; no code changes are needed.

- Locally it uses its own SQLite database (`umbracoAutomateDbDSN` in `appsettings.Development.json` → `umbraco/Data/UmbracoAutomate.sqlite.db`, ignored by git). The first run applies its migrations.
- Other environments need either a dedicated `umbracoAutomateDbDSN` connection string, or `Umbraco:Automate:UseNamedConnectionString` set to `umbracoDbDSN` to share the CMS database (required on Umbraco Cloud).
- If the **Automation** section is missing in the backoffice, enable it for the user group under Users → User Groups → Sections.

#### Škoda integration (`src/Fleet.Automations/Skoda`)

Taken from the community project [Umbraco.Community.Automate](https://github.com/umbraco-community/Umbraco.Community.Automate/tree/main/Skoda) (commit `d87f609`) until that package is published on NuGet. Only a subset is included for this demo:

- **Connection type** `Škoda` (`community.skoda`): API key and VIN from the MyŠkoda app.
- **Action** `Get Vehicle Status` (`community.automate.skoda.getVehicleStatus`), with its settings and output. Fleet additions to the output (not in the community package), used by the Fleet Dashboard:
  - `vehicleImageUrl`: URL of an image of the car (Škoda's render of the exact model and colour), not of an Umbraco page. On the dashboard, an image chosen by an editor on the Vehicle document takes precedence.
  - `chargePowerInKw`, `chargeType`, `remainingTimeToFullyChargedInMinutes`
  - `carCapturedTimestamp`: when the car last reported its state; taken from the charging data, or from the odometer if there is none
- The API client, trimmed to `GetVehicleAsync`, plus the response models, options and composer.
- Fleet fix (not in the community package): the action no longer fails when the API leaves out `errors` (or sends `null`), or the charging status or battery. Those values are then empty.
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

#### Save Vehicle Snapshot (`src/Fleet.Automations/Vehicles`)

The action `community.automate.fleet.saveVehicleSnapshot` (group *Fleet*) stores the latest status of a car as a Vehicle node under the Fleet node (see [Data model](#data-model)). The site reads those nodes, so it never calls a manufacturer's API.

- **Find or create by VIN:** it updates the Vehicle node with this VIN under the chosen Fleet node, or creates one. A new node is named after the car, falling back to the license plate and then the VIN. An existing node keeps its name, so an editor can rename it.
- **Every snapshot replaces all values:** an empty field clears the property, so a value that is no longer reported (e.g. the charge power once charging stops) does not linger. A value that is not a number or date is cleared too, with a warning in the run log.
- **Never touches `image`,** the editor's image.
- **Saves only when something changed.** Running every 15 minutes would otherwise add a content version per car per run. `lastUpdated` is therefore the time of the last change; `carCapturedTimestamp` tells when the car last reported its state.
- **Publish** (on by default) publishes the node after saving. An unchanged node that is not published yet is still published.
- **Outcomes:** `updated` (default), `created`, `unchanged`.
- **Permissions:** it runs as the workspace's service account, which needs the Content section and the Create, Update and Publish permissions on the Fleet node.

The settings are brand-neutral text fields, so a status action of any brand can feed them. Inside the For Each above, after Get Vehicle Status (here with the alias `getVehicleStatus`), bind them like this:

| Setting | Value |
|---|---|
| Fleet node | the Fleet page (picker) |
| VIN, Name, License plate | `${ steps.getVehicleStatus.vin }`, `….name`, `….licensePlate` |
| Brand / Connection type | `Škoda` / `community.skoda` (fixed text) |
| Mileage (km), Vehicle image URL, Reported by car at | `….mileageInKm`, `….vehicleImageUrl`, `….carCapturedTimestamp` |
| State of charge (%), Remaining range (m) | `….stateOfChargeInPercent`, `….remainingCruisingRangeInMeters` (stored in km) |
| Charging state, Charge type, Charge power (kW), Time to fully charged (min) | `….chargingState`, `….chargeType`, `….chargePowerInKw`, `….remainingTimeToFullyChargedInMinutes` |
| Latitude, Longitude, Address | `….latitude`, `….longitude`, `….formattedAddress` |

#### Fleet status automation (`docs/automations`)

[`docs/automations/fleet-status.automate.json`](docs/automations/fleet-status.automate.json) is a ready-made automation in Automate's export format. Every 15 minutes it updates a Vehicle node for every Škoda connection in the workspace:

```
Scheduled (*/15 * * * *) → Get Connections (Škoda) ─┬─ success → For Each vehicle ─┬─ body → Get Vehicle Status → Save Vehicle Snapshot
                                                    │                              └─ done → Log Message (Information)
                                                    └─ notFound → Log Message (Warning)
```

- **Get Vehicle Status** retries twice, one minute apart; **Save Vehicle Snapshot** retries twice, 30 seconds apart. A step that still fails stops the run, so the remaining vehicles wait for the next run. Validation errors, such as a missing Fleet node, stop the run straight away without retrying.
- **Timing** is *Flexible*: Automate starts each automation with its own fixed offset of up to 5 minutes (`MaxJitter`), so automations sharing a schedule do not all start at the same moment. The interval stays 15 minutes.
- The export holds no connections, credentials or content IDs. Get Vehicle Status takes its connection from the loop, and the **Fleet node** is left empty, because content IDs differ per environment.

To import it:

1. Make sure the workspace allows the Škoda connections (see [Status of multiple vehicles in one run](#status-of-multiple-vehicles-in-one-run-temporary)). Its service account needs the Create, Update and Publish permissions on the Fleet node.
2. In the **Automation** section, open the workspace's actions menu (**…**) and choose **Import**. Select the JSON file. The automation is created as a **draft**, with the ID from the file.
3. Open the **Save Vehicle Snapshot** step and pick the Fleet page as **Fleet node**.
4. Optionally start a manual run to check it, then **publish** the automation. Only a published automation runs on its schedule.

To change the automation, edit it in the backoffice and export it again with **Export**. Import it in another environment as described above. To overwrite an existing automation from the file, use the Management API (`PUT /umbraco/automate/management/api/v1/automations/{id}/import`); the backoffice import only creates new automations. Either way, the Fleet node needs to be set again after an import from the repository.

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
- `src/Fleet.Web.UI/Views/_ViewImports.cshtml` imports `Fleet.Data.ContentTypes`, so views can use the models directly.
- ModelsBuilder writes `ContentTypes/ood.flag` when the models are out of date, and removes it when they are generated again. It is deliberately **not** ignored: if it shows up in `git status`, generate the models before committing.

### Data model

| Document type | Purpose |
|---|---|
| `fleet` (Fleet) | Dashboard page, allowed at the root, with the `fleet` template (see [Fleet page](#fleet-page)). Only `vehicle` children are allowed. |
| `vehicle` (Vehicle) | One car. No template: the Fleet page renders the vehicles. |

The Vehicle properties are filled by the automation (Save Vehicle Snapshot) and use **Label** data types, so editors can see but not change them. The VIN is the unique key; the node name is the car's name.

| Group | Properties |
|---|---|
| Vehicle | `vin`, `licensePlate`, `brand`, `mileageInKm`, `image`, `vehicleImageUrl` |
| Battery | `stateOfChargeInPercent`, `remainingRangeInKm`, `chargingState`, `chargeType`, `chargePowerInKw`, `remainingTimeToFullyChargedInMinutes` |
| Location | `latitude`, `longitude` (exact coordinates, 6 decimals), `formattedAddress` |
| Sync | `connectionTypeAlias` (source, e.g. `community.skoda`), `carCapturedTimestamp` (when the car reported its state), `lastUpdated` (when a snapshot last changed the node) |

- `image` is the only property for editors: an image chosen there takes precedence over `vehicleImageUrl`, the manufacturer's render. The automation never changes `image`.
- `vehicleImageUrl` uses the **Label (text)** data type (`TEXT` storage), because render URLs can be longer than the 512 characters of Label (string).
- The type and the brand are brand-neutral, so other manufacturers can feed the same document type later.
- Label models are not nullable: an empty number reads as `0` and an empty date as `DateTime.MinValue`. Use `HasValue("alias")` where "unknown" differs from zero, for example `chargePowerInKw`.

### Fleet page

The Fleet page shows every car with its battery, range, charging status and address. It is rendered on the server and shows all information without JavaScript.

| File | Purpose |
|---|---|
| `Views/layout.cshtml` | Umbraco template **Layout**: the HTML shell, with the stylesheet and the optional `Head` and `Scripts` sections. |
| `Views/login.cshtml` | Umbraco template **Login**, see [Fleet staff login](#fleet-staff-login). |
| `Views/fleet.cshtml` | Umbraco template **Fleet** (master: Layout), the default and only allowed template of `fleet`. Renders the `FleetDashboard` view component. |
| `src/Fleet.Web.Website/FleetDashboard` | `FleetDashboardService` reads the published Vehicle children; `FleetDashboardBuilder` turns them into cards, a summary and their display texts. Used by `FleetDashboardViewComponent` (the page) and `FleetVehiclesController` (live refresh). |
| `Views/Shared/Components/FleetDashboard/Default.cshtml` | The summary and the list of cards, plus the page data as JSON. |
| `Views/Partials/Fleet/_VehicleCard.cshtml` | One vehicle card. |
| `wwwroot/css/fleet.css` | Light, brand-neutral styling of the server-rendered page: a neutral grey palette and one accent colour (`--fleet-accent`), all as CSS custom properties. Status colours (`--fleet-battery-*`) are used only for the battery level. |

All view files live under `src/Fleet.Web.UI/`. The templates are created in the backoffice (or through the Management API) and exported by uSync to `uSync/v17/Templates`. Umbraco names the files after the template alias, so keep them lower case: Linux file systems are case-sensitive.

- **Summary:** how many cars are charging, the average state of charge, the total remaining range, and when a car last reported its state. Averages and totals only count cars that reported the value. With the scripts running, the numbers count up from zero on load.
- **Unknown is not zero:** Label models return `0` for an empty value, so the builder checks `HasValue` first. An unknown value is shown as "Unknown", never as "0 km".
- **Image:** the editor's `image` (cropped to 640×360), then `vehicleImageUrl`, then the generic `wwwroot/images/vehicle-placeholder.svg`.
- **Battery:** a bar in the battery colour, which fills up on load when the scripts run, plus the percentage as text, so the level does not rely on colour. A visually hidden `<meter>` carries the value for assistive technology. Below 20 % the card says "Low battery".
- **Filters** (with the scripts running): *All*, *Charging* and *Low battery*, each with a count.
  - They hide the cards and the map markers that do not match, and the map zooms to the rest.
  - The filter is kept in the URL (`?filter=charging`), so a filtered view can be reloaded or shared.
  - A live region announces the result, e.g. "Showing 2 of 5 cars: charging".
  - The change is animated with the View Transitions API where the browser supports it.
  - "Low battery" uses the battery level the server derived, so cards, filter and map always agree.
- **Small screens:** the map comes first, the summary shows two tiles per row, and the cards scroll sideways with scroll snapping. The list can be focused, so it also scrolls by keyboard.
- **Live refresh** (with the scripts running):
  - Every minute, while the tab is visible, the page fetches `GET /api/fleet/vehicles?fleet={key}`. That is the same JSON as the page data, read from published content; no manufacturer API is called. When the tab becomes visible again after a while, it fetches right away.
  - Changed cards, the summary, the map markers and the filter counts are updated in place, and changed cards are briefly highlighted.
  - The display texts ("268 km", "7.2 kW, AC, full in 1 h 35 min") come formatted from the server, so the updated cards look exactly like the rendered ones. The card markup has a `data-field` for every value, and every part is always rendered (hidden when empty).
  - When cars are added or removed, a notice offers a reload, because their cards come from the server.
  - "Last update" and "Reported" show relative times ("5 minutes ago") that keep ticking; the absolute time is the tooltip. Without JavaScript the absolute time stays.
  - The endpoint is for fleet staff only: 401 without a logged-in member, 403 for a member outside the group. When the session ends, polling stops and a notice asks to reload (and sign in again).
  - Responses are not cached (`Cache-Control: no-store`). An output cache would serve a cached response before the access check runs; reading the in-memory published content cache is cheap enough. A new snapshot therefore shows on the next poll, within a minute.
- **Motion:** all animations (count-up, battery bars, filter transitions, the charging pulse, map camera moves) are switched off for visitors who prefer reduced motion.
- **Charging state:** the manufacturer's code made readable (`READY_FOR_CHARGING` → "Ready for charging"). Only `CHARGING` counts as charging.
- **Times:** snapshots are stored in UTC and shown in `Fleet:Dashboard:TimeZone`.
- **Page data:** a `<script type="application/json" id="fleet-data">` element holds the summary and the vehicles for the interactive map and live refresh. It contains no VIN, and the serializer escapes `<` and `>`.
- **Map** (`<fleet-map>`, `Client/src/components/fleet-map.ts`), shown when at least one car has a location and the scripts run:
  - [MapLibre GL](https://maplibre.org) with the light, neutral [OpenFreeMap](https://openfreemap.org) Positron style. The attribution (OpenFreeMap, OpenMapTiles, OpenStreetMap) comes from the style.
  - The map zooms to fit all cars.
  - One marker per car: a ring in the battery colour (red via orange to green), with the percentage in the middle, a pulse while charging and a "!" below 20 %. Markers are buttons with a text label, e.g. "Enyaq: 66 % battery, charging".
  - Choosing a marker opens a popup and highlights the car's card. **Show on map** on a card moves the map to the car.
  - One finger scrolls the page on touch screens; moving the map takes two fingers (or Ctrl + scroll).
  - Animations respect `prefers-reduced-motion`.
  - MapLibre (about 300 kB gzipped) is loaded only when the map starts. Its web worker is emitted as a separate hashed file and set with `setWorkerUrl`, because MapLibre 6 otherwise looks for it next to its own (renamed) file.
  - Without JavaScript, or when the map fails to load, the cards still show every address.

Optional settings, under `Fleet:Dashboard` in appsettings:

| Setting | Default | Meaning |
|---|---|---|
| `TimeZone` | `Europe/Amsterdam` | Time zone for the times on the page (IANA or Windows ID; falls back to UTC) |
| `Culture` | `en-US` | Culture for numbers and dates, so the page and the live refresh endpoint format alike |
| `LowBatteryThresholdInPercent` | `20` | Below this a car counts as low |
| `HighBatteryThresholdInPercent` | `50` | From this a car counts as high |

### Fleet staff login

The page and `/api/fleet/vehicles` show the exact locations of the cars, so only logged-in members of the member group **Wagenpark** (`Fleet:Access:MemberGroup`) see them. Members are created by an administrator in the backoffice (*Members*); there is no self-registration.

| Part | Where |
|---|---|
| Member group **Wagenpark** | Created at startup when it does not exist (`FleetAccessInitializer`), because uSync does not sync member groups. |
| Document type and template **Login** (`login`) | `Views/login.cshtml`: Umbraco's `UmbLoginController` (with antiforgery), and the message for a member without access. Synced by uSync. |
| Sign out, "Signed in as" | `Views/Partials/Fleet/_MemberStatus.cshtml` and `_SignOut.cshtml` (`UmbLoginStatusController`), in the layout. |
| Access check in code | `src/Fleet.Web.Website/FleetAccess/FleetAccessService.cs`: used by the endpoint (401/403) and by the dashboard, which shows `Restricted.cshtml` instead of data when public access is missing (and logs a warning). Without a configured group nobody gets access. |
| Lockout | After 5 failed attempts (`Umbraco:CMS:Security:MemberPassword:MaxFailedAccessAttemptsBeforeLockout`) for 15 minutes (`MemberDefaultLockoutTimeInMinutes`; Umbraco's default is 30 days). An administrator can unlock a member in the backoffice. |
| Forgotten password | No self-service reset (that needs e-mail): the login page asks to contact the fleet administrator, who sets a new password in the backoffice. |

**Set up per environment** (content and public access are not in the repository):

1. Create a page of type **Login** at the root, e.g. "Sign in", and publish it.
2. On the Fleet page, choose *Public access* → *Group based protection*: group **Wagenpark**, login page and no-access page both "Sign in".
3. Create the members in the backoffice and add them to the **Wagenpark** group.

Public access shows the login page at the URL of the Fleet page; after signing in the visitor stays there. A member without the group sees the no-access message with a sign out button.

### Front-end build (`src/Fleet.Web.UI/Client`)

The interactive parts of the Fleet page are TypeScript with [Lit](https://lit.dev) and [MapLibre GL](https://maplibre.org), built with [Vite](https://vite.dev) into `src/Fleet.Web.UI/wwwroot/dist` (ignored by git).

- **Node:** 22.12 or later; `Client/.nvmrc` pins 24 (LTS).
- **Without Node** the .NET solution still builds and runs. The Fleet page then renders without scripts, which it supports anyway.

```sh
cd src/Fleet.Web.UI/Client
npm ci          # install the exact versions from package-lock.json
npm run build   # type-check (tsc) and build into ../wwwroot/dist
npm run dev     # rebuild on every change (development mode, with source maps)
npm test        # unit tests of the pure helpers, with Node's built-in test runner (no extra packages)
```

`npm run dev` is a watching build rather than the Vite dev server: the site runs on HTTPS through IIS Express or Kestrel, and a separate HTTP dev server would mean mixed content and CORS. Reload the page after a change; the site picks up the new manifest without a restart.

**How the page loads the bundle:** Vite writes a manifest (`wwwroot/dist/.vite/manifest.json`) that maps each entry to its hashed files. The `<vite-entry name="src/fleet.ts" />` tag helper (`src/Fleet.Web.Website/Frontend`) reads it and renders the stylesheets, module preloads and script. The Fleet template uses it in its `Head` section. Hashed file names make caching safe. When there is no build, the tag helper renders nothing; in Development it renders an HTML comment that says how to build.

**The entry and the page data:**
- `src/fleet.ts` is the entry. `src/fleet-data.ts` reads and types the page's JSON data (`#fleet-data`).
- Keep its types in step with `FleetDashboardJson`.
- New entries go into `build.rollupOptions.input` in `vite.config.ts`.

**Conventions:**
- **Lit components** declare reactive properties with `static properties` and `declare` fields, and register themselves with `customElements.define`. Do not use decorators: browsers do not support them natively yet, and Vite leaves them untransformed, which breaks the bundle.
- **Imports** within `src` use the `.ts` extension, so `node --test` can run the tests directly through Node's type stripping.
- **Tests** sit next to the module as `*.test.ts`.

**Publish:**
- `dotnet publish` runs `npm ci` and `npm run build` and publishes `wwwroot/dist`, so the publishing machine needs Node.
- To build the front-end in a separate pipeline step instead, pass `-p:SkipFrontendBuild=true` and make sure `wwwroot/dist` exists before publishing.

**Package policy** (`Client/.npmrc`):
- `save-exact`: exact versions, no ranges.
- `engine-strict`: refuse an unsupported Node version.
- `ignore-scripts`: dependencies may not run install scripts. None of the current packages need them; if one ever does, allow it explicitly.

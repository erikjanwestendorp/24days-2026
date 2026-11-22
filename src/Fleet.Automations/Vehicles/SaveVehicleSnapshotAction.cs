using System.Globalization;
using Umbraco.Automate.Core.Actions;
using Umbraco.Automate.Core.Security;
using Umbraco.Automate.Core.StepTypes;
using Umbraco.Automate.Extensions;
using Umbraco.Cms.Core.Actions;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.ContentPublishing;
using Umbraco.Cms.Core.Services;
using Umbraco.Cms.Core.Web;
using UmbracoConstants = Umbraco.Cms.Core.Constants;

namespace Fleet.Automations.Vehicles;

/// <summary>
/// Saves the latest status of a car as a Vehicle node under the Fleet node: it finds the node by
/// VIN and updates it, or creates it when there is none yet. The site reads the Vehicle nodes,
/// so it never has to call a manufacturer's API.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Brand-neutral: the settings are plain fields, so a status step for any brand can feed it.</item>
/// <item>Only a new node gets a name; an existing node keeps the name an editor may have given it.</item>
/// <item>The editor's <c>image</c> property is never written.</item>
/// <item>Nothing is saved when the snapshot matches the node (outcome <c>unchanged</c>). An
/// automation running every 15 minutes would otherwise add a content version per car per run.
/// <c>lastUpdated</c> is therefore the time of the last change, while <c>carCapturedTimestamp</c>
/// tells when the car last reported its state.</item>
/// <item>Runs as the workspace's service account, which needs Create, Update and Publish
/// permissions on the Fleet node.</item>
/// </list>
/// </remarks>
[Action(ActionAlias, "Save Vehicle Snapshot",
    Description = "Creates or updates the Vehicle node with this VIN under the Fleet node, with the latest status of the car.",
    Group = "Fleet",
    Icon = "icon-car",
    RequiredSections = [UmbracoConstants.Applications.Content],
    RequiredPermissions = [ActionNew.ActionLetter, ActionUpdate.ActionLetter, ActionPublish.ActionLetter])]
public sealed class SaveVehicleSnapshotAction : ActionBase<SaveVehicleSnapshotSettings, SaveVehicleSnapshotOutput>, ICmsAction
{
    public const string ActionAlias = "community.automate.fleet.saveVehicleSnapshot";

    /// <summary>Outcome when an existing Vehicle node was updated. The default outcome.</summary>
    public const string OutcomeUpdated = "updated";

    /// <summary>Outcome when a new Vehicle node was created.</summary>
    public const string OutcomeCreated = "created";

    /// <summary>Outcome when the snapshot matched the Vehicle node, so nothing was saved.</summary>
    public const string OutcomeUnchanged = "unchanged";

    /// <summary>
    /// Umbraco stores decimals with 6 decimal places (about 10 cm for coordinates). Values are
    /// rounded to that before comparing, or every run would see a "change".
    /// </summary>
    private const int DecimalPlaces = 6;

    private const int PageSize = 200;

    private readonly IContentService _contentService;
    private readonly IContentPublishingService _contentPublishingService;
    private readonly IUserIdKeyResolver _userIdKeyResolver;
    private readonly IUmbracoContextFactory _umbracoContextFactory;
    private readonly IAutomationActionAuthorizer _authorizer;
    private readonly TimeProvider _timeProvider;

    public SaveVehicleSnapshotAction(
        ActionInfrastructure infrastructure,
        IContentService contentService,
        IContentPublishingService contentPublishingService,
        IUserIdKeyResolver userIdKeyResolver,
        IUmbracoContextFactory umbracoContextFactory,
        IAutomationActionAuthorizer authorizer,
        TimeProvider timeProvider)
        : base(infrastructure)
    {
        _contentService = contentService;
        _contentPublishingService = contentPublishingService;
        _userIdKeyResolver = userIdKeyResolver;
        _umbracoContextFactory = umbracoContextFactory;
        _authorizer = authorizer;
        _timeProvider = timeProvider;
    }

    /// <inheritdoc />
    public override IReadOnlyList<StepOutcome> GetOutcomes()
        =>
        [
            new StepOutcome(OutcomeUpdated, "#uaOutcomes_updated") { IsDefault = true },
            new StepOutcome(OutcomeCreated, "#uaOutcomes_created"),
            new StepOutcome(OutcomeUnchanged, "Unchanged"),
        ];

    /// <inheritdoc />
    public override async Task<ActionResult> ExecuteAsync(ActionContext context, CancellationToken cancellationToken)
    {
        var settings = context.GetSettings<SaveVehicleSnapshotSettings>();

        if (!TryReadKey(settings.FleetNode, out var fleetKey))
        {
            return Invalid("Pick the Fleet node the Vehicle nodes live under.");
        }

        var vin = settings.Vin?.Trim().ToUpperInvariant();
        if (string.IsNullOrEmpty(vin))
        {
            return Invalid("A VIN is required: it is the unique key of the Vehicle node.");
        }

        if (context.ExecutionContext is null)
        {
            return ActionResult.Failed(
                new InvalidOperationException("No service account: the automation must run in a workspace with a service account."),
                StepRunErrorCategory.Authentication);
        }

        var authorization = await _authorizer.AuthorizeContentAsync(
            fleetKey, RequiredPermissions.ToHashSet(), cancellationToken);
        if (authorization.IsNotFound)
        {
            return Invalid($"The Fleet node {fleetKey} was not found.");
        }

        if (!authorization.Authorized)
        {
            return authorization.ToFailedActionResult();
        }

        var fleet = _contentService.GetById(fleetKey);
        if (fleet is null || fleet.Trashed)
        {
            return Invalid($"The Fleet node {fleetKey} was not found.");
        }

        var values = BuildValues(context, settings, vin);
        var existing = FindByVin(fleet.Id, vin);

        if (existing is not null && (existing.Published || !settings.Publish) && Matches(existing, values))
        {
            context.LogInfo($"'{existing.Name}' ({vin}) is unchanged, so nothing was saved");
            return SuccessWithOutcome(OutcomeUnchanged, Output(existing, vin, created: false, saved: false, published: false));
        }

        var serviceAccountKey = context.ExecutionContext.ServiceAccountKey;
        var userId = await _userIdKeyResolver.GetAsync(serviceAccountKey);

        var content = existing ?? _contentService.Create(
            FirstNonEmpty(settings.Name, settings.LicensePlate, vin)!,
            fleet.Key,
            VehicleDocument.ContentTypeAlias,
            userId);

        foreach (var (alias, value) in values)
        {
            if (!content.HasProperty(alias))
            {
                context.LogWarning($"The Vehicle document type has no property '{alias}', so it was skipped");
                continue;
            }

            content.SetValue(alias, value);
        }

        if (content.HasProperty(VehicleDocument.LastUpdated))
        {
            content.SetValue(VehicleDocument.LastUpdated, TruncateToSeconds(_timeProvider.GetUtcNow().UtcDateTime));
        }

        // Saving and publishing raise notifications that resolve URLs, which needs an
        // UmbracoContext; a scheduled run has no HTTP request to provide one.
        using var umbracoContext = _umbracoContextFactory.EnsureUmbracoContext();

        var saveResult = _contentService.Save(content, userId);
        if (!saveResult.Success)
        {
            return ActionResult.Failed(
                new InvalidOperationException($"Saving the Vehicle node for {vin} failed: {saveResult.Result}"),
                saveResult.Result == OperationResultType.FailedCancelledByEvent ? StepRunErrorCategory.Cancelled : StepRunErrorCategory.Unknown);
        }

        var created = existing is null;
        if (settings.Publish)
        {
            var publishResult = await _contentPublishingService.PublishAsync(
                content.Key,
                [new CulturePublishScheduleModel { Culture = null, Schedule = null }],
                serviceAccountKey);

            if (!publishResult.Success)
            {
                return ActionResult.Failed(
                    new InvalidOperationException($"'{content.Name}' ({vin}) was saved, but publishing failed: {publishResult.Status}"),
                    StepRunErrorCategory.Unknown);
            }
        }

        context.LogInfo($"{(created ? "Created" : "Updated")} '{content.Name}' ({vin}) under '{fleet.Name}'{(settings.Publish ? " and published it" : string.Empty)}");

        return SuccessWithOutcome(
            created ? OutcomeCreated : OutcomeUpdated,
            Output(content, vin, created, saved: true, published: settings.Publish));
    }

    /// <summary>
    /// The property values the snapshot writes, already in the form Umbraco stores them, so they
    /// can be compared with the node. An empty setting gives <c>null</c>, which clears the property.
    /// </summary>
    private static List<(string Alias, object? Value)> BuildValues(ActionContext context, SaveVehicleSnapshotSettings settings, string vin)
    {
        var rangeInMeters = ParseDecimal(context, "Remaining range (m)", settings.RemainingRangeInMeters);

        return
        [
            (VehicleDocument.Vin, vin),
            (VehicleDocument.LicensePlate, Text(settings.LicensePlate)),
            (VehicleDocument.Brand, Text(settings.Brand)),
            (VehicleDocument.ConnectionTypeAlias, Text(settings.ConnectionTypeAlias)),
            (VehicleDocument.MileageInKm, ParseInt(context, "Mileage (km)", settings.MileageInKm)),
            (VehicleDocument.VehicleImageUrl, Text(settings.VehicleImageUrl)),
            (VehicleDocument.CarCapturedTimestamp, ParseUtcDateTime(context, "Reported by car at", settings.CarCapturedTimestamp)),
            (VehicleDocument.StateOfChargeInPercent, ParseInt(context, "State of charge (%)", settings.StateOfChargeInPercent)),
            (VehicleDocument.RemainingRangeInKm, rangeInMeters is { } meters ? (int)Math.Round(meters / 1000m, MidpointRounding.AwayFromZero) : null),
            (VehicleDocument.ChargingState, Text(settings.ChargingState)),
            (VehicleDocument.ChargeType, Text(settings.ChargeType)),
            (VehicleDocument.ChargePowerInKw, ParseDecimal(context, "Charge power (kW)", settings.ChargePowerInKw)),
            (VehicleDocument.RemainingTimeToFullyChargedInMinutes, ParseInt(context, "Time to fully charged (min)", settings.RemainingTimeToFullyChargedInMinutes)),
            (VehicleDocument.Latitude, ParseDecimal(context, "Latitude", settings.Latitude)),
            (VehicleDocument.Longitude, ParseDecimal(context, "Longitude", settings.Longitude)),
            (VehicleDocument.FormattedAddress, Text(settings.FormattedAddress)),
        ];
    }

    /// <summary>
    /// Finds the Vehicle node with this VIN among the children of the Fleet node.
    /// </summary>
    private IContent? FindByVin(int fleetId, string vin)
    {
        long page = 0;
        long total;
        do
        {
            var children = _contentService.GetPagedChildren(
                fleetId, page, PageSize, out total, propertyAliases: null, filter: null, ordering: null, loadTemplates: false);
            var match = children.FirstOrDefault(child =>
                child.ContentType.Alias == VehicleDocument.ContentTypeAlias
                && string.Equals(child.GetValue<string>(VehicleDocument.Vin)?.Trim(), vin, StringComparison.OrdinalIgnoreCase));

            if (match is not null)
            {
                return match;
            }

            page++;
        }
        while (page * PageSize < total);

        return null;
    }

    private static bool Matches(IContent content, IEnumerable<(string Alias, object? Value)> values)
        => values
            .Where(v => content.HasProperty(v.Alias))
            .All(v => Equals(Normalize(content.GetValue(v.Alias)), Normalize(v.Value)));

    /// <summary>
    /// Puts a stored and a new value in the same form: numbers as decimals (the database may hand
    /// back another numeric type), dates to whole seconds, empty text as <c>null</c>.
    /// </summary>
    private static object? Normalize(object? value) => value switch
    {
        null => null,
        string s => string.IsNullOrEmpty(s) ? null : s,
        DateTime d => TruncateToSeconds(d),
        int or long or short or decimal or double or float => Math.Round(Convert.ToDecimal(value, CultureInfo.InvariantCulture), DecimalPlaces),
        _ => value,
    };

    private static string? Text(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static int? ParseInt(ActionContext context, string label, string? value)
        => ParseDecimal(context, label, value) is { } number ? (int)Math.Round(number, MidpointRounding.AwayFromZero) : null;

    private static decimal? ParseDecimal(ActionContext context, string label, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (decimal.TryParse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out var number))
        {
            return Math.Round(number, DecimalPlaces);
        }

        context.LogWarning($"{label} '{value}' is not a number, so it was cleared");
        return null;
    }

    private static DateTime? ParseUtcDateTime(ActionContext context, string label, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (DateTimeOffset.TryParse(value.Trim(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var date))
        {
            return TruncateToSeconds(date.UtcDateTime);
        }

        context.LogWarning($"{label} '{value}' is not a date, so it was cleared");
        return null;
    }

    /// <summary>
    /// Whole seconds, in UTC: database date columns can be less precise than .NET ticks.
    /// </summary>
    private static DateTime TruncateToSeconds(DateTime value)
        => new(value.Ticks - (value.Ticks % TimeSpan.TicksPerSecond), DateTimeKind.Utc);

    private static string? FirstNonEmpty(params string?[] values)
        => values.Select(Text).FirstOrDefault(v => v is not null);

    /// <summary>
    /// Reads the key from the document picker's value. It stores keys comma-separated, also when
    /// capped at one, so the first key counts.
    /// </summary>
    private static bool TryReadKey(string? pickerValue, out Guid key)
    {
        foreach (var part in (pickerValue ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Guid.TryParse(part, out key))
            {
                return true;
            }
        }

        key = Guid.Empty;
        return false;
    }

    private static ActionResult Invalid(string message)
        => ActionResult.Failed(new ArgumentException(message), StepRunErrorCategory.Validation);

    private static SaveVehicleSnapshotOutput Output(IContent content, string vin, bool created, bool saved, bool published) => new()
    {
        ContentKey = content.Key,
        Name = content.Name ?? string.Empty,
        Vin = vin,
        Created = created,
        Saved = saved,
        Published = published,
    };
}

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Umbraco.Cms.Core;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services;

namespace Fleet.Web.Website.FleetAccess;

/// <summary>
/// At startup: creates the fleet staff member group when it does not exist (member groups are not synced by
/// uSync), and in Development the demo member from <see cref="FleetAccessOptions.DemoMember"/>.
/// </summary>
public sealed class FleetAccessInitializer : INotificationAsyncHandler<UmbracoApplicationStartedNotification>
{
    private readonly IRuntimeState _runtimeState;
    private readonly IMemberGroupService _memberGroupService;
    private readonly IMemberService _memberService;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHostEnvironment _hostEnvironment;
    private readonly FleetAccessOptions _options;
    private readonly ILogger<FleetAccessInitializer> _logger;

    public FleetAccessInitializer(
        IRuntimeState runtimeState,
        IMemberGroupService memberGroupService,
        IMemberService memberService,
        IServiceScopeFactory scopeFactory,
        IHostEnvironment hostEnvironment,
        IOptions<FleetAccessOptions> options,
        ILogger<FleetAccessInitializer> logger)
    {
        _runtimeState = runtimeState;
        _memberGroupService = memberGroupService;
        _memberService = memberService;
        _scopeFactory = scopeFactory;
        _hostEnvironment = hostEnvironment;
        _options = options.Value;
        _logger = logger;
    }

    public async Task HandleAsync(UmbracoApplicationStartedNotification notification, CancellationToken cancellationToken)
    {
        if (_runtimeState.Level != RuntimeLevel.Run || string.IsNullOrWhiteSpace(_options.MemberGroup))
        {
            return;
        }

        await EnsureMemberGroupAsync(_options.MemberGroup);

        if (_hostEnvironment.IsDevelopment() && _options.DemoMember is { } demo
            && !string.IsNullOrWhiteSpace(demo.Email) && !string.IsNullOrWhiteSpace(demo.Password))
        {
            await EnsureDemoMemberAsync(demo, _options.MemberGroup);
        }
    }

    private async Task EnsureMemberGroupAsync(string name)
    {
        if (await _memberGroupService.GetByNameAsync(name) is not null)
        {
            return;
        }

        var result = await _memberGroupService.CreateAsync(new MemberGroup { Name = name });
        if (result.Success)
        {
            _logger.LogInformation("Created member group {MemberGroup} for the fleet staff", name);
        }
        else
        {
            _logger.LogWarning("Could not create member group {MemberGroup}: {Status}", name, result.Status);
        }
    }

    private async Task EnsureDemoMemberAsync(FleetDemoMemberOptions demo, string group)
    {
        using var scope = _scopeFactory.CreateScope();
        var memberManager = scope.ServiceProvider.GetRequiredService<IMemberManager>();

        var member = await memberManager.FindByEmailAsync(demo.Email);
        if (member is null)
        {
            member = MemberIdentityUser.CreateNew(
                demo.Email,
                demo.Email,
                Constants.Conventions.MemberTypes.DefaultAlias,
                isApproved: true,
                string.IsNullOrWhiteSpace(demo.Name) ? demo.Email : demo.Name);

            var created = await memberManager.CreateAsync(member, demo.Password);
            if (!created.Succeeded)
            {
                _logger.LogWarning("Could not create the demo member: {Errors}", string.Join("; ", created.Errors.Select(e => e.Description)));
                return;
            }

            _logger.LogInformation("Created the demo member for local development");
        }

        // A member that is not approved cannot sign in. Make sure the demo member is approved: it is not yet clear
        // whether MemberIdentityUser.CreateNew(isApproved: true) reaches the stored member (see the work file).
        if (_memberService.GetByEmail(demo.Email) is { IsApproved: false } stored)
        {
            stored.IsApproved = true;
            _memberService.Save(stored);
        }

        var roles = await memberManager.GetRolesAsync(member);
        if (!roles.Contains(group, StringComparer.OrdinalIgnoreCase))
        {
            await memberManager.AddToRolesAsync(member, [group]);
        }
    }
}

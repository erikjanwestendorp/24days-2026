using Fleet.Web.Website.FleetAccess;
using Fleet.Web.Website.FleetDashboard;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Moq;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Security;
using Umbraco.Cms.Core.Services.Navigation;

namespace Fleet.Tests.Website;

public class FleetVehiclesControllerTests
{
    private Mock<IPublishedContentCache> _contentCache = null!;
    private Mock<IMemberManager> _memberManager = null!;
    private FleetVehiclesController _controller = null!;

    [SetUp]
    public void SetUp()
    {
        _contentCache = new Mock<IPublishedContentCache>();
        var service = new FleetDashboardService(
            new FleetDashboardBuilder(Options.Create(new FleetDashboardOptions())),
            _contentCache.Object,
            Mock.Of<IDocumentNavigationQueryService>(),
            Mock.Of<IPublishedContentStatusFilteringService>());

        // Logged in as fleet staff, unless a test says otherwise.
        _memberManager = new Mock<IMemberManager>();
        _memberManager.Setup(m => m.IsLoggedIn()).Returns(true);
        _memberManager.Setup(m => m.IsMemberAuthorizedAsync(null, It.IsAny<IEnumerable<string>>(), null)).ReturnsAsync(true);
        var access = new FleetAccessService(_memberManager.Object, Options.Create(new FleetAccessOptions()));

        _controller = new FleetVehiclesController(service, access);
    }

    [Test]
    public async Task Get_Anonymous_ReturnsUnauthorizedWithoutReadingContent()
    {
        _memberManager.Setup(m => m.IsLoggedIn()).Returns(false);

        var result = await _controller.Get(Guid.NewGuid());

        Assert.That(result, Is.InstanceOf<StatusCodeResult>().With.Property(nameof(StatusCodeResult.StatusCode)).EqualTo(401));
        _contentCache.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Get_MemberOutsideFleetStaff_ReturnsForbiddenWithoutReadingContent()
    {
        _memberManager.Setup(m => m.IsMemberAuthorizedAsync(null, It.IsAny<IEnumerable<string>>(), null)).ReturnsAsync(false);

        var result = await _controller.Get(Guid.NewGuid());

        Assert.That(result, Is.InstanceOf<StatusCodeResult>().With.Property(nameof(StatusCodeResult.StatusCode)).EqualTo(403));
        _contentCache.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Get_WithoutFleetKey_ReturnsNotFound()
    {
        Assert.That(await _controller.Get(Guid.Empty), Is.InstanceOf<NotFoundResult>());
        _contentCache.VerifyNoOtherCalls();
    }

    [Test]
    public async Task Get_UnknownFleet_ReturnsNotFound()
    {
        var key = Guid.NewGuid();
        _contentCache.Setup(c => c.GetByIdAsync(key, false)).ReturnsAsync((IPublishedContent?)null);

        Assert.That(await _controller.Get(key), Is.InstanceOf<NotFoundResult>());
    }

    [Test]
    public async Task Get_KeyOfAnotherDocumentType_ReturnsNotFound()
    {
        var key = Guid.NewGuid();
        _contentCache.Setup(c => c.GetByIdAsync(key, false)).ReturnsAsync(Mock.Of<IPublishedContent>());

        Assert.That(await _controller.Get(key), Is.InstanceOf<NotFoundResult>(), "only Fleet pages, so the endpoint cannot list other content");
    }

    [Test]
    public void Get_IsNeverCached()
    {
        var method = typeof(FleetVehiclesController).GetMethod(nameof(FleetVehiclesController.Get))!;
        var responseCache = method.GetCustomAttributes(typeof(ResponseCacheAttribute), inherit: false).Cast<ResponseCacheAttribute>().Single();

        Assert.That(responseCache.NoStore, Is.True, "personal data: no browser or proxy cache");
        Assert.That(
            method.GetCustomAttributes(inherit: false).Select(a => a.GetType().Name),
            Has.None.EqualTo("OutputCacheAttribute"),
            "an output cache would serve a cached response before the access check runs");
    }

    [Test]
    public void GetUrl_PointsToTheEndpoint()
        => Assert.That(FleetVehiclesController.GetUrl(Guid.Parse("8543b123-3a31-4ba3-b874-99266994dc00")),
            Is.EqualTo("/api/fleet/vehicles?fleet=8543b123-3a31-4ba3-b874-99266994dc00"));
}

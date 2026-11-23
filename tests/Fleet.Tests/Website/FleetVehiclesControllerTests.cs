using Fleet.Web.Website.FleetDashboard;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.Options;
using Moq;
using Umbraco.Cms.Core.Events;
using Umbraco.Cms.Core.Models;
using Umbraco.Cms.Core.Models.PublishedContent;
using Umbraco.Cms.Core.Notifications;
using Umbraco.Cms.Core.PublishedCache;
using Umbraco.Cms.Core.Services.Navigation;

namespace Fleet.Tests.Website;

public class FleetVehiclesControllerTests
{
    private Mock<IPublishedContentCache> _contentCache = null!;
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
        _controller = new FleetVehiclesController(service);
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
    public void Get_IsOutputCachedPerFleet()
    {
        var attribute = typeof(FleetVehiclesController).GetMethod(nameof(FleetVehiclesController.Get))!
            .GetCustomAttributes(typeof(OutputCacheAttribute), inherit: false).Cast<OutputCacheAttribute>().Single();

        Assert.That(attribute.PolicyName, Is.EqualTo(FleetOutputCache.PolicyName));
        Assert.That(FleetVehiclesController.GetUrl(Guid.Parse("8543b123-3a31-4ba3-b874-99266994dc00")),
            Is.EqualTo("/api/fleet/vehicles?fleet=8543b123-3a31-4ba3-b874-99266994dc00"));
    }

    [TestCase("vehicle", true)]
    [TestCase("fleet", true)]
    [TestCase("contentPage", false)]
    public async Task EvictionHandler_EvictsOnlyForFleetContent(string contentTypeAlias, bool expected)
    {
        var store = new Mock<IOutputCacheStore>();
        var content = Mock.Of<IContent>(c => c.ContentType == Mock.Of<ISimpleContentType>(t => t.Alias == contentTypeAlias));

        await new FleetOutputCacheEvictionHandler(store.Object)
            .HandleAsync(new ContentPublishedNotification(content, new EventMessages()), CancellationToken.None);

        store.Verify(s => s.EvictByTagAsync(FleetOutputCache.Tag, It.IsAny<CancellationToken>()), expected ? Times.Once() : Times.Never());
    }
}

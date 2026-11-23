using Fleet.Web.Website.FleetAccess;
using Microsoft.Extensions.Options;
using Moq;
using Umbraco.Cms.Core.Security;

namespace Fleet.Tests.Website;

public class FleetAccessServiceTests
{
    private Mock<IMemberManager> _memberManager = null!;

    [SetUp]
    public void SetUp() => _memberManager = new Mock<IMemberManager>();

    private FleetAccessService CreateService(string memberGroup = "Wagenpark")
        => new(_memberManager.Object, Options.Create(new FleetAccessOptions { MemberGroup = memberGroup }));

    [Test]
    public async Task NotLoggedIn()
    {
        _memberManager.Setup(m => m.IsLoggedIn()).Returns(false);

        Assert.That(await CreateService().CheckAsync(), Is.EqualTo(FleetAccessResult.NotLoggedIn));
    }

    [Test]
    public async Task MemberOfTheFleetStaffGroup_IsAllowed()
    {
        _memberManager.Setup(m => m.IsLoggedIn()).Returns(true);
        _memberManager
            .Setup(m => m.IsMemberAuthorizedAsync(null, It.Is<IEnumerable<string>>(g => g.SequenceEqual(new[] { "Wagenpark" })), null))
            .ReturnsAsync(true);

        Assert.That(await CreateService().CheckAsync(), Is.EqualTo(FleetAccessResult.Allowed));
    }

    [Test]
    public async Task MemberOutsideTheGroup_IsForbidden()
    {
        _memberManager.Setup(m => m.IsLoggedIn()).Returns(true);
        _memberManager.Setup(m => m.IsMemberAuthorizedAsync(null, It.IsAny<IEnumerable<string>>(), null)).ReturnsAsync(false);

        Assert.That(await CreateService().CheckAsync(), Is.EqualTo(FleetAccessResult.Forbidden));
    }

    [TestCase("")]
    [TestCase("  ")]
    public async Task WithoutConfiguredGroup_NobodyIsAllowed(string memberGroup)
    {
        // Umbraco treats an empty group list as "any logged-in member"; that must not open up the dashboard.
        _memberManager.Setup(m => m.IsLoggedIn()).Returns(true);
        _memberManager.Setup(m => m.IsMemberAuthorizedAsync(It.IsAny<IEnumerable<string>?>(), It.IsAny<IEnumerable<string>?>(), It.IsAny<IEnumerable<int>?>())).ReturnsAsync(true);

        Assert.That(await CreateService(memberGroup).CheckAsync(), Is.EqualTo(FleetAccessResult.Forbidden));
    }
}

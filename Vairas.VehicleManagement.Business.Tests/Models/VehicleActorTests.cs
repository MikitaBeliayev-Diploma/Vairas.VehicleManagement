namespace Vairas.VehicleManagement.Business.Tests.Models;

[TestFixture, Category("Unit")]
public sealed class VehicleActorTests
{
    private static readonly DateTimeOffset SessionEnd = new(2026, 11, 24, 10, 1, 0, TimeSpan.Zero);

    [Test]
    public void Actor_is_trusted_no_longer_than_an_earlier_limit()
    {
        var actor = new VehicleActor(Guid.NewGuid(), SessionEnd);

        var limited = actor.LimitedTo(SessionEnd.AddSeconds(-30));

        Assert.Multiple(() =>
        {
            Assert.That(limited.UserId, Is.EqualTo(actor.UserId));
            Assert.That(limited.ValidUntil, Is.EqualTo(SessionEnd.AddSeconds(-30)));
        });
    }

    [Test]
    public void Later_limit_does_not_extend_the_session()
    {
        var actor = new VehicleActor(Guid.NewGuid(), SessionEnd);

        Assert.Multiple(() =>
        {
            Assert.That(actor.LimitedTo(SessionEnd.AddSeconds(30)), Is.EqualTo(actor));
            Assert.That(actor.LimitedTo(SessionEnd), Is.EqualTo(actor));
        });
    }
}

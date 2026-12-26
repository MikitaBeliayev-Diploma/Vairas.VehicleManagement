namespace Vairas.VehicleManagement.Domain.Tests.Entities;

[TestFixture, Category("Unit")]
public sealed class OutboxMessageTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 24, 10, 0, 0, TimeSpan.Zero);

    private static OutboxMessage NewMessage()
    {
        return new()
        {
            MessageId = Guid.NewGuid(),
            SchoolId = Guid.NewGuid(),
            VehicleId = Guid.NewGuid(),
            EventType = "VehicleActivated",
            PayloadJson = "{}",
            OccurredAt = Now,
            NextAttemptAt = Now,
        };
    }

    [Test]
    public void New_message_that_is_due_can_be_claimed()
    {
        Assert.That(NewMessage().CanBeClaimed(Now), Is.True);
    }

    [Test]
    public void Message_that_is_not_due_yet_cannot_be_claimed()
    {
        var message = NewMessage();
        message.NextAttemptAt = Now.AddSeconds(1);

        Assert.That(message.CanBeClaimed(Now), Is.False);
    }

    [Test]
    public void Leased_message_cannot_be_claimed_until_the_lease_runs_out()
    {
        var message = NewMessage();
        message.Lease(Guid.NewGuid(), Now.AddMinutes(2));

        Assert.Multiple(() =>
        {
            Assert.That(message.CanBeClaimed(Now.AddMinutes(2).AddTicks(-1)), Is.False);
            Assert.That(message.CanBeClaimed(Now.AddMinutes(2)), Is.True);
        });
    }

    [Test]
    public void Lease_counts_the_attempt_and_belongs_to_its_worker_until_it_runs_out()
    {
        var message = NewMessage();
        var lease = Guid.NewGuid();

        message.Lease(lease, Now.AddMinutes(2));

        Assert.Multiple(() =>
        {
            Assert.That(message.Attempts, Is.EqualTo(1));
            Assert.That(message.IsLeasedBy(lease, Now), Is.True);
            Assert.That(message.IsLeasedBy(Guid.NewGuid(), Now), Is.False);
            Assert.That(message.IsLeasedBy(lease, Now.AddMinutes(2)), Is.False);
        });
    }

    [Test]
    public void Published_message_gives_its_lease_back_and_is_never_claimed_again()
    {
        var message = NewMessage();
        message.Lease(Guid.NewGuid(), Now.AddMinutes(2));

        message.MarkPublished(Now.AddSeconds(1));

        Assert.Multiple(() =>
        {
            Assert.That(message.PublishedAt, Is.EqualTo(Now.AddSeconds(1)));
            Assert.That(message.LeaseToken, Is.Null);
            Assert.That(message.LeaseUntil, Is.Null);
            Assert.That(message.CanBeClaimed(Now.AddDays(1)), Is.False);
        });
    }

    [Test]
    public void Failed_attempt_gives_the_lease_back_and_is_due_again_at_the_retry_time()
    {
        var message = NewMessage();
        message.Lease(Guid.NewGuid(), Now.AddMinutes(2));

        message.ScheduleRetry(Now.AddSeconds(30));

        Assert.Multiple(() =>
        {
            Assert.That(message.PublishedAt, Is.Null);
            Assert.That(message.LeaseToken, Is.Null);
            Assert.That(message.LeaseUntil, Is.Null);
            Assert.That(message.Attempts, Is.EqualTo(1));
            Assert.That(message.CanBeClaimed(Now.AddSeconds(29)), Is.False);
            Assert.That(message.CanBeClaimed(Now.AddSeconds(30)), Is.True);
        });
    }
}

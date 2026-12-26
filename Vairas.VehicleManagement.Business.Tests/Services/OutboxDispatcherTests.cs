namespace Vairas.VehicleManagement.Business.Tests.Services;

[TestFixture, Category("Unit")]
public sealed class OutboxDispatcherTests : BusinessTestBase
{
    [Test]
    public async Task Unknown_message_is_not_dispatched()
    {
        var dispatched = await Dispatcher.DispatchAsync(new WorkItem(School, Guid.NewGuid()), default);

        Assert.That(dispatched, Is.False);
        VerifyNothingPublished();
        VerifyCommitted(Times.Never());
    }

    [Test]
    public async Task Published_message_is_never_published_again()
    {
        var message = TestData.OutboxMessage(School, Start, attempts: 1, publishedAt: Start);
        GivenStored(message);

        var dispatched = await Dispatch(message);

        Assert.Multiple(() =>
        {
            Assert.That(dispatched, Is.False);
            Assert.That(message.Attempts, Is.EqualTo(1));
        });
        VerifyNothingPublished();
        VerifyCommitted(Times.Never());
    }

    [Test]
    public async Task Message_that_is_not_due_yet_is_not_dispatched()
    {
        var message = TestData.OutboxMessage(School, Start, nextAttemptAt: Start.AddSeconds(1));
        GivenStored(message);

        var dispatched = await Dispatch(message);

        Assert.Multiple(() =>
        {
            Assert.That(dispatched, Is.False);
            Assert.That(message.Attempts, Is.Zero);
            Assert.That(message.LeaseToken, Is.Null);
        });
        VerifyNothingPublished();
    }

    [Test]
    public async Task Message_leased_by_another_worker_is_not_dispatched()
    {
        var message = TestData.OutboxMessage(School, Start, leaseUntil: Start.AddSeconds(1));
        GivenStored(message);
        var lease = message.LeaseToken;

        var dispatched = await Dispatch(message);

        Assert.Multiple(() =>
        {
            Assert.That(dispatched, Is.False);
            Assert.That(message.LeaseToken, Is.EqualTo(lease));
            Assert.That(message.Attempts, Is.Zero);
        });
        VerifyNothingPublished();
    }

    [Test]
    public async Task Message_is_leased_for_two_minutes_before_it_is_published_outside_a_transaction()
    {
        var message = TestData.OutboxMessage(School, Start);
        GivenStored(message);
        (Guid? Token, DateTimeOffset? Until, int Attempts, int Commits) whenPublished = default;
        var commits = 0;
        Transaction
            .Setup(x => x.CommitAsync(It.IsAny<CancellationToken>()))
            .Callback(() => commits++)
            .Returns(Task.CompletedTask);
        Publisher
            .Setup(x => x.PublishAsync(message, It.IsAny<CancellationToken>()))
            .Callback(() => whenPublished = (message.LeaseToken, message.LeaseUntil, message.Attempts, commits))
            .Returns(Task.CompletedTask);

        await Dispatch(message);

        Assert.Multiple(() =>
        {
            Assert.That(whenPublished.Token, Is.Not.Null);
            Assert.That(whenPublished.Until, Is.EqualTo(Start.AddMinutes(2)));
            Assert.That(whenPublished.Attempts, Is.EqualTo(1));
            // The lease was committed before the broker was called.
            Assert.That(whenPublished.Commits, Is.EqualTo(1));
            Assert.That(Transactions, Is.EqualTo(new[] { (School, true), (School, true) }));
        });
    }

    [Test]
    public async Task Published_message_is_marked_and_given_back()
    {
        var message = TestData.OutboxMessage(School, Start);
        GivenStored(message);
        Advance(TimeSpan.FromSeconds(7));

        var dispatched = await Dispatch(message);

        Assert.Multiple(() =>
        {
            Assert.That(dispatched, Is.True);
            Assert.That(message.PublishedAt, Is.EqualTo(DatabaseNow));
            Assert.That(message.LeaseToken, Is.Null);
            Assert.That(message.LeaseUntil, Is.Null);
            Assert.That(message.Attempts, Is.EqualTo(1));
            Assert.That(message.NextAttemptAt, Is.EqualTo(Start));
        });
        Publisher.Verify(x => x.PublishAsync(message, It.IsAny<CancellationToken>()), Times.Once);
        VerifyCommitted(Times.Exactly(2));
    }

    // The delay doubles with every attempt up to two to the eighth; up to four seconds are added at random.
    [TestCase(0, 2)]
    [TestCase(2, 8)]
    [TestCase(7, 256)]
    [TestCase(30, 256)]
    public async Task Failed_publication_is_retried_later_with_the_same_message(int earlierAttempts, int delaySeconds)
    {
        var message = TestData.OutboxMessage(School, Start, attempts: earlierAttempts);
        GivenStored(message);
        var messageId = message.MessageId;
        Publisher
            .Setup(x => x.PublishAsync(message, It.IsAny<CancellationToken>()))
            .ThrowsAsync(new IOException("synthetic broker outage"));

        var dispatched = await Dispatch(message);

        Assert.Multiple(() =>
        {
            Assert.That(dispatched, Is.True);
            Assert.That(message.PublishedAt, Is.Null);
            Assert.That(message.MessageId, Is.EqualTo(messageId));
            Assert.That(message.LeaseToken, Is.Null);
            Assert.That(message.LeaseUntil, Is.Null);
            Assert.That(message.Attempts, Is.EqualTo(earlierAttempts + 1));
            Assert.That(
                (message.NextAttemptAt - DatabaseNow).TotalSeconds,
                Is.GreaterThanOrEqualTo(delaySeconds).And.LessThan(delaySeconds + 5)
            );
        });
        VerifyCommitted(Times.Exactly(2));
    }

    [Test]
    public async Task Message_whose_lease_ran_out_is_taken_over_and_published()
    {
        var message = TestData.OutboxMessage(School, Start, attempts: 1, leaseUntil: Start);
        GivenStored(message);

        var dispatched = await Dispatch(message);

        Assert.Multiple(() =>
        {
            Assert.That(dispatched, Is.True);
            Assert.That(message.PublishedAt, Is.EqualTo(DatabaseNow));
            Assert.That(message.Attempts, Is.EqualTo(2));
        });
    }

    [Test]
    public async Task Result_is_not_stored_when_another_worker_took_the_message_over_while_publishing()
    {
        var message = TestData.OutboxMessage(School, Start);
        GivenStored(message);
        Publisher
            .Setup(x => x.PublishAsync(message, It.IsAny<CancellationToken>()))
            .Callback(() => TestData.Lease(message, Start.AddMinutes(2)))
            .Returns(Task.CompletedTask);

        var dispatched = await Dispatch(message);

        Assert.Multiple(() =>
        {
            Assert.That(dispatched, Is.True);
            Assert.That(message.PublishedAt, Is.Null);
            Assert.That(message.LeaseToken, Is.Not.Null);
        });
        VerifyCommitted(Times.Once());
    }

    [Test]
    public async Task Result_is_not_stored_when_the_lease_ran_out_while_publishing()
    {
        var message = TestData.OutboxMessage(School, Start);
        GivenStored(message);
        Publisher
            .Setup(x => x.PublishAsync(message, It.IsAny<CancellationToken>()))
            .Callback(() => DatabaseNow = Start.AddMinutes(2))
            .Returns(Task.CompletedTask);

        var dispatched = await Dispatch(message);

        Assert.Multiple(() =>
        {
            Assert.That(dispatched, Is.True);
            Assert.That(message.PublishedAt, Is.Null);
        });
        VerifyCommitted(Times.Once());
    }

    [Test]
    public void Message_that_disappeared_while_publishing_fails_the_run()
    {
        var message = TestData.OutboxMessage(School, Start);
        Outbox
            .SetupSequence(x => x.FindAsync(School, message.MessageId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(message)
            .ReturnsAsync((OutboxMessage?)null);

        Assert.ThrowsAsync<NotFoundException>(() => Dispatch(message));
    }

    [Test]
    public void Cancelled_publication_stops_without_scheduling_a_retry()
    {
        var message = TestData.OutboxMessage(School, Start);
        GivenStored(message);
        using var cancellation = new CancellationTokenSource();
        Publisher
            .Setup(x => x.PublishAsync(message, It.IsAny<CancellationToken>()))
            .Callback(() => cancellation.Cancel())
            .ThrowsAsync(new OperationCanceledException());

        Assert.ThrowsAsync<OperationCanceledException>(() =>
            Dispatcher.DispatchAsync(new WorkItem(School, message.MessageId), cancellation.Token)
        );

        Assert.Multiple(() =>
        {
            Assert.That(message.PublishedAt, Is.Null);
            Assert.That(message.NextAttemptAt, Is.EqualTo(Start));
            // The lease stays until it runs out; then the message is published again.
            Assert.That(message.LeaseToken, Is.Not.Null);
        });
        VerifyCommitted(Times.Once());
    }

    private Task<bool> Dispatch(OutboxMessage message)
    {
        return Dispatcher.DispatchAsync(new WorkItem(message.SchoolId, message.MessageId), default);
    }

    private void VerifyNothingPublished()
    {
        Publisher.Verify(x => x.PublishAsync(It.IsAny<OutboxMessage>(), It.IsAny<CancellationToken>()), Times.Never);
    }
}

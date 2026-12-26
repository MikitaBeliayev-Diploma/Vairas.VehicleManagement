namespace Vairas.VehicleManagement.Domain.Entities;

public sealed class OutboxMessage
{
    public required Guid MessageId { get; init; }
    public required Guid SchoolId { get; init; }
    public required Guid VehicleId { get; init; }
    public long AggregateVersion { get; init; }
    public string EventType { get; init; } = "";
    public string PayloadJson { get; init; } = "";
    public string CorrelationId { get; init; } = "";
    public DateTimeOffset OccurredAt { get; init; }
    public DateTimeOffset NextAttemptAt { get; set; }
    public Guid? LeaseToken { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public int Attempts { get; set; }
    public DateTimeOffset? PublishedAt { get; set; }

    /// <summary>A worker may take the message when it is not published, is due and no other worker holds it.</summary>
    public bool CanBeClaimed(DateTimeOffset now)
    {
        return !PublishedAt.HasValue && NextAttemptAt <= now && !(LeaseUntil > now);
    }

    /// <summary>Gives the message to one worker until the given moment and counts the attempt.</summary>
    public void Lease(Guid leaseToken, DateTimeOffset leaseUntil)
    {
        LeaseToken = leaseToken;
        LeaseUntil = leaseUntil;
        Attempts++;
    }

    public bool IsLeasedBy(Guid leaseToken, DateTimeOffset now)
    {
        return LeaseToken == leaseToken && LeaseUntil > now;
    }

    public void MarkPublished(DateTimeOffset publishedAt)
    {
        ReleaseLease();
        PublishedAt = publishedAt;
    }

    /// <summary>Gives the message back after a failed attempt; it is published again at the given moment.</summary>
    public void ScheduleRetry(DateTimeOffset retryAt)
    {
        ReleaseLease();
        NextAttemptAt = retryAt;
    }

    private void ReleaseLease()
    {
        LeaseToken = null;
        LeaseUntil = null;
    }
}

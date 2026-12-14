namespace Vairas.VehicleManagement.Business.Services;

/// <summary>
/// Publishes one outbox message. The message is leased first, published outside any transaction and then marked as
/// published; a failed attempt is repeated later with the same message identifier.
/// </summary>
public sealed class OutboxDispatcher(IUnitOfWork unitOfWork, IOutboxRepository outbox, IEventPublisher publisher)
    : IOutboxDispatcher
{
    /// <summary>How long one worker owns a message; another worker may take it over afterwards.</summary>
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(2);

    private const int MaxRetryDelaySeconds = 300;
    private const int MaxRetryExponent = 8;
    private const int RetryJitterSeconds = 5;

    public async Task<bool> DispatchAsync(WorkItem item, CancellationToken ct)
    {
        var lease = Guid.NewGuid();
        var message = await ClaimAsync(item, lease, ct);
        if (message is null)
        {
            return false;
        }

        var sent = false;
        try
        {
            await publisher.PublishAsync(message, ct);
            sent = true;
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            // The message stays in the outbox and is published again later with the same identifier.
        }

        await using var transaction = await unitOfWork.BeginTransactionAsync(item.SchoolId, write: true, ct);
        var current = await outbox.FindAsync(item.SchoolId, item.ItemId, ct) ?? throw new NotFoundException();
        var now = await unitOfWork.GetDatabaseTimeAsync(ct);
        // The lease was lost while publishing: another worker owns the message now.
        if (current.LeaseToken != lease || current.LeaseUntil <= now)
        {
            return true;
        }

        current.LeaseToken = null;
        current.LeaseUntil = null;
        if (sent)
        {
            current.PublishedAt = now;
            VehicleTelemetry.EventsPublished.Add(1);
        }
        else
        {
            current.NextAttemptAt = now.AddSeconds(
                Math.Min(MaxRetryDelaySeconds, Math.Pow(2, Math.Min(current.Attempts, MaxRetryExponent)))
                    + Random.Shared.Next(RetryJitterSeconds)
            );
        }

        await unitOfWork.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return true;
    }

    /// <summary>
    /// Takes the message for this worker. Returns null when it is already published, not due yet or owned by
    /// another worker.
    /// </summary>
    private async Task<OutboxMessage?> ClaimAsync(WorkItem item, Guid lease, CancellationToken ct)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(item.SchoolId, write: true, ct);
        var message = await outbox.FindAsync(item.SchoolId, item.ItemId, ct);
        var now = await unitOfWork.GetDatabaseTimeAsync(ct);
        if (message is null || message.PublishedAt.HasValue || message.NextAttemptAt > now || message.LeaseUntil > now)
        {
            return null;
        }

        message.LeaseToken = lease;
        message.LeaseUntil = now + LeaseDuration;
        message.Attempts++;
        await unitOfWork.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return message;
    }
}

namespace Vairas.VehicleManagement.Domain.Exceptions;

/// <summary>The request conflicts with the stored state: a duplicate, a stale revision or a reused operation ID.</summary>
public sealed class ConflictException(string message = ErrorMessages.ResourceConflict, Exception? innerException = null)
    : VairasBaseException(message, innerException);

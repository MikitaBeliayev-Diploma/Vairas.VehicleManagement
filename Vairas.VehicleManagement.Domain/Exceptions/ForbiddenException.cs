namespace Vairas.VehicleManagement.Domain.Exceptions;

/// <summary>The caller is known but may not perform the operation.</summary>
public sealed class ForbiddenException(string message = ErrorMessages.AccessDenied, Exception? innerException = null)
    : VairasBaseException(message, innerException);

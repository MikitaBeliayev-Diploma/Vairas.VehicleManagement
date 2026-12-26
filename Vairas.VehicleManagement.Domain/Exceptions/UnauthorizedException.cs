namespace Vairas.VehicleManagement.Domain.Exceptions;

/// <summary>The caller could not be identified or the session is no longer valid.</summary>
public sealed class UnauthorizedException(
    string message = ErrorMessages.AuthenticationRequired,
    Exception? innerException = null
) : VairasBaseException(message, innerException);

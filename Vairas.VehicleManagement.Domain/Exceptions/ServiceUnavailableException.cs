namespace Vairas.VehicleManagement.Domain.Exceptions;

/// <summary>Something the service depends on did not answer; the caller may retry.</summary>
public sealed class ServiceUnavailableException(
    string message = ErrorMessages.DependencyUnavailable,
    Exception? innerException = null
) : VairasBaseException(message, innerException);

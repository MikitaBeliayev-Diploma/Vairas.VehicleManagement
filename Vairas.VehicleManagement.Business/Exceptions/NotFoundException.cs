namespace Vairas.VehicleManagement.Business.Exceptions;

/// <summary>The resource does not exist or is outside the caller's scope.</summary>
public sealed class NotFoundException(string code, string? message = null, Exception? innerException = null)
    : BusinessException(code, message ?? code, innerException);

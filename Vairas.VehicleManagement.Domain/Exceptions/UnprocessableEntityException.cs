namespace Vairas.VehicleManagement.Domain.Exceptions;

/// <summary>The command is understood but a business rule does not allow it.</summary>
public sealed class UnprocessableEntityException(
    string message = ErrorMessages.BusinessRuleRejected,
    Exception? innerException = null
) : VairasBaseException(message, innerException);

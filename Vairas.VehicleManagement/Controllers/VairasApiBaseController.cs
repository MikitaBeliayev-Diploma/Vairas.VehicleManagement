namespace Vairas.VehicleManagement.Controllers;

/// <summary>
/// Common HTTP-level contract for MVC controllers: automatic model validation (converted to the VALIDATION_FAILED
/// problem by ExceptionHandlingConfiguration), binding-source inference and the helpers the controllers share.
/// Authorization stays on each controller.
/// </summary>
[ApiController]
public abstract class VairasApiBaseController : ControllerBase
{
    protected string CorrelationId => CorrelationMiddleware.GetId(HttpContext);
}

namespace Vairas.VehicleManagement.Configuration;

public static class LoggingConfiguration
{
    /// <summary>Structured JSON console logs with scopes, as in the other Vairas services.</summary>
    public static ILoggingBuilder AddJsonLogging(this ILoggingBuilder logging)
    {
        logging.ClearProviders();
        logging.AddJsonConsole(options => options.IncludeScopes = true);
        return logging;
    }
}

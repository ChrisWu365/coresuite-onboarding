using Microsoft.Extensions.DependencyInjection;

namespace CoreSuite.Modules.Hr;

public static class DependencyInjection
{
    public static IServiceCollection AddHrModule(this IServiceCollection services)
    {
        return services;
    }
}

using Microsoft.Extensions.DependencyInjection;
using Posto.Application.Postos.Geocodificar;
using Posto.Application.Precos.ImportarAnp;

namespace Posto.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddScoped<ImportarPrecosAnpHandler>();
        services.AddScoped<GeocodificarPostosHandler>();
        return services;
    }
}

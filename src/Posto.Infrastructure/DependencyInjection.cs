using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Posto.Application.Abstractions;
using Posto.Application.Postos.Geocodificar;
using Posto.Application.Precos.ImportarAnp;
using Posto.Infrastructure.Anp;
using Posto.Infrastructure.Geocodificacao;
using Posto.Infrastructure.Persistence;
using Posto.Infrastructure.Persistence.Repositories;

namespace Posto.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var connectionString = configuration.GetConnectionString(PostoDbContextOptions.ConnectionStringName)
            ?? throw new InvalidOperationException($"Connection string '{PostoDbContextOptions.ConnectionStringName}' não configurada.");

        services.AddDbContext<PostoDbContext>(options => PostoDbContextOptions.Configurar(options, connectionString));
        services.AddScoped<IUnitOfWork>(sp => sp.GetRequiredService<PostoDbContext>());
        services.AddScoped<IPostoRepository, PostoRepository>();
        services.AddScoped<IPrecoCombustivelRepository, PrecoCombustivelRepository>();

        services.AddOptions<AnpOptions>().Bind(configuration.GetSection(AnpOptions.Secao));
        services.AddHttpClient<IFonteDadosAnp, FonteDadosAnp>(http =>
        {
            http.Timeout = TimeSpan.FromMinutes(5);
            http.DefaultRequestHeaders.UserAgent.ParseAdd("ProjetoPosto/1.0");
        });

        services.AddOptions<GeocodificacaoOptions>().Bind(configuration.GetSection(GeocodificacaoOptions.Secao));
        services.AddSingleton<LimitadorDeConsultas>();
        services.AddSingleton<IFonteCorrecoesLocalizacao, ArquivoCorrecoesLocalizacao>();
        services.AddHttpClient<IGeocodificador, NominatimGeocodificador>((sp, http) =>
        {
            var geo = sp.GetRequiredService<IOptions<GeocodificacaoOptions>>().Value;
            http.BaseAddress = geo.NominatimUrl;
            http.Timeout = TimeSpan.FromSeconds(30);
            http.DefaultRequestHeaders.UserAgent.ParseAdd(geo.UserAgent);
        });

        services.AddSingleton(TimeProvider.System);

        return services;
    }
}

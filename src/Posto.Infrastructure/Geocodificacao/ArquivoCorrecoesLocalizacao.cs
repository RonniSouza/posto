using System.Text.Json;
using Microsoft.Extensions.Options;
using Posto.Application.Postos.Geocodificar;

namespace Posto.Infrastructure.Geocodificacao;

/// <summary>Lê as correções manuais de um arquivo JSON versionado no repositório.</summary>
internal sealed class ArquivoCorrecoesLocalizacao(IOptions<GeocodificacaoOptions> options) : IFonteCorrecoesLocalizacao
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
    };

    public async Task<IReadOnlyList<CorrecaoLocalizacao>> ListarAsync(CancellationToken cancellationToken = default)
    {
        var caminho = Path.Combine(AppContext.BaseDirectory, options.Value.ArquivoCorrecoes);
        if (!File.Exists(caminho))
        {
            return [];
        }

        await using var arquivo = File.OpenRead(caminho);
        return await JsonSerializer.DeserializeAsync<List<CorrecaoLocalizacao>>(arquivo, Json, cancellationToken) ?? [];
    }
}

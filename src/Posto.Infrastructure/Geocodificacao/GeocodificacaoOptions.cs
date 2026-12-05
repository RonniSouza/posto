namespace Posto.Infrastructure.Geocodificacao;

public sealed class GeocodificacaoOptions
{
    public const string Secao = "Geocodificacao";

    public Uri NominatimUrl { get; init; } = new("https://nominatim.openstreetmap.org/");

    /// <summary>
    /// A política de uso do Nominatim exige um User-Agent que identifique a aplicação
    /// (o padrão das bibliotecas HTTP é bloqueado).
    /// </summary>
    public string UserAgent { get; init; } = "ProjetoPosto/1.0 (projeto de portfolio)";

    /// <summary>A política do Nominatim permite no máximo 1 consulta por segundo.</summary>
    public TimeSpan IntervaloEntreConsultas { get; init; } = TimeSpan.FromSeconds(1.1);

    /// <summary>
    /// JSON com as coordenadas corrigidas à mão. Caminho relativo é resolvido a partir da
    /// pasta do executável (o arquivo é copiado para lá no build).
    /// </summary>
    public string ArquivoCorrecoes { get; init; } = "correcoes-localizacao.json";
}

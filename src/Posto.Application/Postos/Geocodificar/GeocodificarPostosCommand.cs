namespace Posto.Application.Postos.Geocodificar;

/// <param name="IntervaloEntreTentativas">
/// Quanto esperar antes de mandar de novo ao geocodificador um endereço que ele não encontrou.
/// </param>
public sealed record GeocodificarPostosCommand(TimeSpan IntervaloEntreTentativas);

public sealed record ResumoGeocodificacao(
    int CorrecoesAplicadas,
    int EnderecosConsultados,
    int LocalizadosPeloNumero,
    int LocalizadosPelaRua,
    int NaoEncontrados,
    IReadOnlyList<string> CorrecoesIgnoradas);

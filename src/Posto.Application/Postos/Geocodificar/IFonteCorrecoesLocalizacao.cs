namespace Posto.Application.Postos.Geocodificar;

/// <summary>Coordenada conferida à mão para um posto, identificado pelo CNPJ (com ou sem pontuação).</summary>
public sealed record CorrecaoLocalizacao(string Cnpj, double Latitude, double Longitude);

/// <summary>Entrega as correções manuais de localização (implementada na Infrastructure lendo um arquivo JSON).</summary>
public interface IFonteCorrecoesLocalizacao
{
    Task<IReadOnlyList<CorrecaoLocalizacao>> ListarAsync(CancellationToken cancellationToken = default);
}

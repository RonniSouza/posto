using Posto.Domain.Postos;

namespace Posto.Application.Postos.Geocodificar;

public sealed record LocalizacaoGeocodificada(double Latitude, double Longitude, PrecisaoLocalizacao Precisao);

/// <summary>Converte endereço em coordenadas (implementado na Infrastructure com o Nominatim).</summary>
public interface IGeocodificador
{
    /// <summary>Retorna nulo quando o serviço não encontra o endereço. Falhas de rede viram exceção.</summary>
    Task<LocalizacaoGeocodificada?> GeocodificarAsync(Endereco endereco, CancellationToken cancellationToken = default);
}

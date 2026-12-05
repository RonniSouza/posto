using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using Posto.Application.Postos.Geocodificar;
using Posto.Domain.Postos;

namespace Posto.Infrastructure.Geocodificacao;

/// <summary>
/// Geocodificação pelo Nominatim (OpenStreetMap): gratuito e sem chave, mas limitado a
/// 1 consulta por segundo e sem a numeração de boa parte das avenidas de Recife/Olinda.
/// Ver ADR 0007.
/// </summary>
internal sealed class NominatimGeocodificador(
    HttpClient http,
    LimitadorDeConsultas limitador,
    IOptions<GeocodificacaoOptions> options) : IGeocodificador
{
    public async Task<LocalizacaoGeocodificada?> GeocodificarAsync(Endereco endereco, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(endereco);

        var logradouro = NormalizadorLogradouro.Normalizar(endereco.Logradouro);
        var numero = NormalizadorLogradouro.NumeroOuNulo(endereco.Numero);

        // Com número primeiro; se o OSM não conhecer a combinação, tenta só a rua.
        var resultado = await BuscarAsync(numero is null ? logradouro : $"{numero} {logradouro}", endereco, cancellationToken);
        if (resultado is null && numero is not null)
        {
            resultado = await BuscarAsync(logradouro, endereco, cancellationToken);
        }

        return resultado is null ? null : Converter(resultado, endereco);
    }

    /// <summary>
    /// Traduz a resposta para o domínio. Nulo quando o ponto não serve: fora do município
    /// pedido (homônimo em outra cidade) ou sem nem a rua identificada.
    /// </summary>
    internal static LocalizacaoGeocodificada? Converter(ResultadoNominatim resultado, Endereco endereco)
    {
        var a = resultado.Endereco;
        if (a is null || !NormalizadorLogradouro.MesmoNome(a.City ?? a.Town ?? a.Municipality, endereco.Municipio))
        {
            return null;
        }

        PrecisaoLocalizacao? precisao = a switch
        {
            { HouseNumber: not null } => PrecisaoLocalizacao.Numero,
            { Road: not null } => PrecisaoLocalizacao.Rua,
            _ => null,
        };

        if (precisao is null
            || !double.TryParse(resultado.Lat, NumberStyles.Float, CultureInfo.InvariantCulture, out var lat)
            || !double.TryParse(resultado.Lon, NumberStyles.Float, CultureInfo.InvariantCulture, out var lon))
        {
            return null;
        }

        return new LocalizacaoGeocodificada(lat, lon, precisao.Value);
    }

    private async Task<ResultadoNominatim?> BuscarAsync(string rua, Endereco endereco, CancellationToken cancellationToken)
    {
        var query = string.Join('&', new Dictionary<string, string>
        {
            ["street"] = rua,
            ["city"] = endereco.Municipio,
            ["state"] = endereco.Uf,
            ["country"] = "Brasil",
            ["countrycodes"] = "br",
            ["format"] = "jsonv2",
            ["addressdetails"] = "1",
            ["limit"] = "1",
        }.Select(kv => $"{kv.Key}={Uri.EscapeDataString(kv.Value)}"));

        await limitador.AguardarVezAsync(options.Value.IntervaloEntreConsultas, cancellationToken);
        var resultados = await http.GetFromJsonAsync<ResultadoNominatim[]>($"search?{query}", cancellationToken);
        return resultados is { Length: > 0 } ? resultados[0] : null;
    }
}

/// <summary>Parte da resposta do /search do Nominatim que interessa (formato jsonv2).</summary>
internal sealed record ResultadoNominatim(
    [property: JsonPropertyName("lat")] string Lat,
    [property: JsonPropertyName("lon")] string Lon,
    [property: JsonPropertyName("address")] EnderecoNominatim? Endereco);

internal sealed record EnderecoNominatim(
    [property: JsonPropertyName("house_number")] string? HouseNumber,
    [property: JsonPropertyName("road")] string? Road,
    [property: JsonPropertyName("city")] string? City,
    [property: JsonPropertyName("town")] string? Town,
    [property: JsonPropertyName("municipality")] string? Municipality);

using System.Net;
using System.Text;
using Microsoft.Extensions.Options;
using Posto.Domain.Postos;
using Posto.Infrastructure.Geocodificacao;

namespace Posto.Infrastructure.Tests;

public class NormalizadorLogradouroTests
{
    [Theory]
    [InlineData("AVENIDA PRES GETULIO VARGAS", "AVENIDA PRESIDENTE GETULIO VARGAS")]
    [InlineData("AVENIDA GOVERNARDOR CARLOS DE LIMA CAVALCANTI", "AVENIDA GOVERNADOR CARLOS DE LIMA CAVALCANTI")]
    [InlineData("AVENIDA DR. JOSE RUFINO", "AVENIDA DOUTOR JOSE RUFINO")]
    [InlineData("AV ENG  ABDIAS DE CARVALHO", "AVENIDA ENGENHEIRO ABDIAS DE CARVALHO")]
    [InlineData("RUA BOM PASTOR", "RUA BOM PASTOR")]
    public void Normalizar_ExpandeAbreviacoes(string anp, string esperado) =>
        Assert.Equal(esperado, NormalizadorLogradouro.Normalizar(anp));

    [Theory]
    [InlineData("S/N", null)]
    [InlineData(" sn ", null)]
    [InlineData("", null)]
    [InlineData(" 1540 ", "1540")]
    public void NumeroOuNulo_TrataSemNumero(string numero, string? esperado) =>
        Assert.Equal(esperado, NormalizadorLogradouro.NumeroOuNulo(numero));

    [Fact]
    public void MesmoNome_IgnoraAcentoECaixa() =>
        Assert.True(NormalizadorLogradouro.MesmoNome("SAO JOSE DO EGITO", "São José do Egito"));
}

public class NominatimGeocodificadorTests
{
    private static readonly Endereco Endereco =
        Posto.Domain.Postos.Endereco.Criar("AVENIDA CONS AGUIAR", "1540", null, "BOA VIAGEM", "51111010", "RECIFE", "PE").Value;

    private static ResultadoNominatim Resultado(string? numero, string? rua, string? cidade) =>
        new("-8.1234567", "-34.9012345", new EnderecoNominatim(numero, rua, cidade, null, null));

    [Fact]
    public void Converter_ComNumero_EhPrecisaoNumero()
    {
        var r = NominatimGeocodificador.Converter(Resultado("1540", "Avenida Conselheiro Aguiar", "Recife"), Endereco);

        Assert.NotNull(r);
        Assert.Equal(PrecisaoLocalizacao.Numero, r.Precisao);
        Assert.Equal(-8.1234567, r.Latitude);
        Assert.Equal(-34.9012345, r.Longitude);
    }

    [Fact]
    public void Converter_SoComRua_EhPrecisaoRua() =>
        Assert.Equal(PrecisaoLocalizacao.Rua, NominatimGeocodificador.Converter(Resultado(null, "Avenida Conselheiro Aguiar", "Recife"), Endereco)!.Precisao);

    [Theory]
    [InlineData(null, "Avenida Conselheiro Aguiar", "Paulista")] // homônimo em outro município
    [InlineData(null, null, "Recife")] // nem a rua foi identificada (só bairro/cidade)
    public void Converter_PontoQueNaoServe_RetornaNulo(string? numero, string? rua, string? cidade) =>
        Assert.Null(NominatimGeocodificador.Converter(Resultado(numero, rua, cidade), Endereco));

    [Fact]
    public async Task Geocodificar_SemResultadoComNumero_TentaSoARua()
    {
        var http = new HttpFake(
            "[]",
            """[{"lat":"-8.1","lon":"-34.9","address":{"road":"Avenida Conselheiro Aguiar","city":"Recife"}}]""");
        var geocodificador = Criar(http);

        var r = await geocodificador.GeocodificarAsync(Endereco);

        Assert.Equal(PrecisaoLocalizacao.Rua, r!.Precisao);
        Assert.Equal(2, http.Consultas.Count);
        Assert.Contains("street=1540%20AVENIDA%20CONSELHEIRO%20AGUIAR", http.Consultas[0], StringComparison.Ordinal);
        Assert.Contains("street=AVENIDA%20CONSELHEIRO%20AGUIAR&", http.Consultas[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Geocodificar_NaoEncontrado_RetornaNulo()
    {
        var geocodificador = Criar(new HttpFake("[]", "[]"));

        Assert.Null(await geocodificador.GeocodificarAsync(Endereco));
    }

    private static NominatimGeocodificador Criar(HttpFake handler)
    {
        var options = Options.Create(new GeocodificacaoOptions { IntervaloEntreConsultas = TimeSpan.Zero });
#pragma warning disable CA2000 // HttpClient e limitador vivem só durante o teste.
        var http = new HttpClient(handler) { BaseAddress = options.Value.NominatimUrl };
        return new NominatimGeocodificador(http, new LimitadorDeConsultas(TimeProvider.System), options);
#pragma warning restore CA2000
    }

    /// <summary>Devolve as respostas na ordem e guarda as URLs pedidas.</summary>
    private sealed class HttpFake(params string[] respostas) : HttpMessageHandler
    {
        private int _proxima;

        public List<string> Consultas { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Consultas.Add(request.RequestUri!.AbsoluteUri);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(respostas[_proxima++], Encoding.UTF8, "application/json"),
            });
        }
    }
}

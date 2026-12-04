using Posto.Application.Postos.Geocodificar;
using Posto.Domain.Postos;
using PostoEntity = Posto.Domain.Postos.Posto;

namespace Posto.Application.Tests;

public class GeocodificarPostosHandlerTests
{
    private const string CnpjA = "08726064000186";
    private const string CnpjB = "04155302000190";

    private static readonly DateTimeOffset Agora = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);
    private static readonly GeocodificarPostosCommand Command = new(TimeSpan.FromDays(30));

    private static PostoEntity NovoPosto(string cnpj, string logradouro) =>
        PostoEntity.Criar(
            Cnpj.Criar(cnpj).Value,
            "POSTO",
            "VIBRA",
            Endereco.Criar(logradouro, "100", null, "BOA VIAGEM", "51111010", "RECIFE", "PE").Value).Value;

    private static GeocodificarPostosHandler Handler(BancoFake banco, IGeocodificador geocodificador, params CorrecaoLocalizacao[] correcoes) =>
        new(new CorrecoesFake(correcoes), geocodificador, banco, banco, new RelogioFixo(Agora));

    [Fact]
    public async Task Geocodifica_PostosSemLocalizacao_ComAPrecisaoRetornada()
    {
        var banco = new BancoFake();
        banco.Postos.AddRange([NovoPosto(CnpjA, "RUA A"), NovoPosto(CnpjB, "RUA B")]);
        var geocodificador = new GeocodificadorFake(new()
        {
            ["RUA A"] = new(-8.1, -34.9, PrecisaoLocalizacao.Numero),
            ["RUA B"] = new(-8.2, -34.9, PrecisaoLocalizacao.Rua),
        });

        var result = await Handler(banco, geocodificador).HandleAsync(Command);

        Assert.Equal(2, result.Value.EnderecosConsultados);
        Assert.Equal(1, result.Value.LocalizadosPeloNumero);
        Assert.Equal(1, result.Value.LocalizadosPelaRua);
        Assert.All(banco.Postos, p => Assert.Equal(Agora, p.GeocodificacaoTentadaEm));
        Assert.Equal(PrecisaoLocalizacao.Rua, banco.Postos[1].PrecisaoLocalizacao);
    }

    [Fact]
    public async Task EnderecoNaoEncontrado_SoEhConsultadoDeNovoDepoisDoIntervalo()
    {
        var banco = new BancoFake();
        var posto = NovoPosto(CnpjA, "RUA DESCONHECIDA");
        banco.Postos.Add(posto);
        var geocodificador = new GeocodificadorFake([]);

        var primeira = await Handler(banco, geocodificador).HandleAsync(Command);
        var segunda = await Handler(banco, geocodificador).HandleAsync(Command);

        Assert.Equal(1, primeira.Value.NaoEncontrados);
        Assert.Equal(0, segunda.Value.EnderecosConsultados);
        Assert.Single(geocodificador.Consultados);
        Assert.Null(posto.Localizacao);
    }

    [Fact]
    public async Task CorrecaoManual_TemPrioridadeENaoConsultaOGeocodificador()
    {
        var banco = new BancoFake();
        var posto = NovoPosto(CnpjA, "RUA A");
        posto.DefinirLocalizacao(-8.5, -35.0, PrecisaoLocalizacao.Rua);
        banco.Postos.Add(posto);
        var geocodificador = new GeocodificadorFake([]);

        var result = await Handler(banco, geocodificador, new CorrecaoLocalizacao("08.726.064/0001-86", -8.1234, -34.9012)).HandleAsync(Command);

        Assert.Equal(1, result.Value.CorrecoesAplicadas);
        Assert.Empty(geocodificador.Consultados);
        Assert.Equal(PrecisaoLocalizacao.Manual, posto.PrecisaoLocalizacao);
        Assert.Equal(-8.1234, posto.Localizacao!.Y);
        Assert.Equal(-34.9012, posto.Localizacao.X);
    }

    [Fact]
    public async Task CorrecaoJaAplicada_NaoContaDeNovo()
    {
        var banco = new BancoFake();
        banco.Postos.Add(NovoPosto(CnpjA, "RUA A"));
        var correcao = new CorrecaoLocalizacao(CnpjA, -8.1, -34.9);

        await Handler(banco, new GeocodificadorFake([]), correcao).HandleAsync(Command);
        var segunda = await Handler(banco, new GeocodificadorFake([]), correcao).HandleAsync(Command);

        Assert.Equal(0, segunda.Value.CorrecoesAplicadas);
    }

    [Fact]
    public async Task CorrecaoComCnpjInvalidoDesconhecidoOuCoordenadaForaDosLimites_EhIgnoradaEInformada()
    {
        var banco = new BancoFake();
        banco.Postos.Add(NovoPosto(CnpjA, "RUA A"));

        var result = await Handler(
            banco,
            new GeocodificadorFake([]),
            new CorrecaoLocalizacao("123", -8.1, -34.9),
            new CorrecaoLocalizacao(CnpjB, -8.1, -34.9),
            new CorrecaoLocalizacao(CnpjA, -91, -34.9)).HandleAsync(Command);

        Assert.Equal(0, result.Value.CorrecoesAplicadas);
        Assert.Equal(3, result.Value.CorrecoesIgnoradas.Count);
        Assert.Contains(result.Value.CorrecoesIgnoradas, m => m.StartsWith(CnpjB, StringComparison.Ordinal));
    }
}

using NetTopologySuite.Geometries;
using Posto.Domain.Common;

namespace Posto.Domain.Postos;

/// <summary>
/// Posto revendedor de combustíveis, identificado pelo CNPJ.
/// </summary>
/// <remarks>
/// A classe tem o mesmo nome do namespace raiz (<c>Posto</c>). Fora deste namespace,
/// referencie-a por um alias (<c>using PostoEntity = Posto.Domain.Postos.Posto;</c>),
/// senão o compilador entende <c>Posto</c> como o namespace.
/// </remarks>
public sealed class Posto : Entity<Guid>
{
    /// <summary>WGS 84, o sistema de coordenadas do GPS (latitude/longitude).</summary>
    public const int Srid = 4326;

    private Posto(Guid id, Cnpj cnpj, string razaoSocial, string? bandeira, Endereco endereco)
        : base(id)
    {
        Cnpj = cnpj;
        RazaoSocial = razaoSocial;
        Bandeira = bandeira;
        Endereco = endereco;
    }

    // Usado pelo EF Core ao materializar a entidade.
    private Posto()
        : base(Guid.Empty)
    {
    }

    public Cnpj Cnpj { get; private set; } = null!;

    public string RazaoSocial { get; private set; } = null!;

    /// <summary>Distribuidora (VIBRA, IPIRANGA, RAIZEN...) ou BRANCA, quando não tem bandeira.</summary>
    public string? Bandeira { get; private set; }

    public Endereco Endereco { get; private set; } = null!;

    /// <summary>
    /// Ponto geográfico do posto. A ANP não publica coordenadas, então fica nulo
    /// até o endereço ser geocodificado.
    /// </summary>
    public Point? Localizacao { get; private set; }

    /// <summary>Nula enquanto não houver <see cref="Localizacao"/>.</summary>
    public PrecisaoLocalizacao? PrecisaoLocalizacao { get; private set; }

    /// <summary>
    /// Última vez que o endereço foi enviado ao geocodificador, achando ou não. Evita repetir
    /// todo dia a consulta de um endereço que o serviço não conhece.
    /// </summary>
    public DateTimeOffset? GeocodificacaoTentadaEm { get; private set; }

    public static Result<Posto> Criar(Cnpj cnpj, string? razaoSocial, string? bandeira, Endereco endereco)
    {
        ArgumentNullException.ThrowIfNull(cnpj);
        ArgumentNullException.ThrowIfNull(endereco);

        if (string.IsNullOrWhiteSpace(razaoSocial))
        {
            return Result.Failure<Posto>(PostoErrors.RazaoSocialVazia);
        }

        return Result.Success(new Posto(Guid.CreateVersion7(), cnpj, razaoSocial.Trim(), Opcional(bandeira), endereco));
    }

    /// <summary>
    /// Atualiza os dados cadastrais vindos da fonte. Retorna <c>true</c> se algo mudou.
    /// </summary>
    /// <remarks>
    /// Se o endereço mudar, a localização antiga deixa de valer (inclusive a manual):
    /// o posto volta para a fila de geocodificação.
    /// </remarks>
    public Result<bool> AtualizarCadastro(string? razaoSocial, string? bandeira, Endereco endereco)
    {
        ArgumentNullException.ThrowIfNull(endereco);

        if (string.IsNullOrWhiteSpace(razaoSocial))
        {
            return Result.Failure<bool>(PostoErrors.RazaoSocialVazia);
        }

        var novaRazaoSocial = razaoSocial.Trim();
        var novaBandeira = Opcional(bandeira);
        var enderecoMudou = Endereco != endereco; // Endereco é record: compara pelo valor dos campos.
        var alterou = enderecoMudou || RazaoSocial != novaRazaoSocial || Bandeira != novaBandeira;

        RazaoSocial = novaRazaoSocial;
        Bandeira = novaBandeira;
        Endereco = endereco;

        if (enderecoMudou)
        {
            Localizacao = null;
            PrecisaoLocalizacao = null;
            GeocodificacaoTentadaEm = null;
        }

        return Result.Success(alterou);
    }

    public Result DefinirLocalizacao(double latitude, double longitude, PrecisaoLocalizacao precisao)
    {
        if (latitude is < -90 or > 90 || longitude is < -180 or > 180)
        {
            return Result.Failure(PostoErrors.LocalizacaoInvalida);
        }

        if (!Enum.IsDefined(precisao))
        {
            return Result.Failure(PostoErrors.PrecisaoInvalida);
        }

        // No NetTopologySuite, X é a longitude e Y é a latitude.
        Localizacao = new Point(longitude, latitude) { SRID = Srid };
        PrecisaoLocalizacao = precisao;
        return Result.Success();
    }

    public void RegistrarTentativaDeGeocodificacao(DateTimeOffset quando) => GeocodificacaoTentadaEm = quando;

    private static string? Opcional(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim();
}

using Posto.Domain.Postos;
using PostoEntity = Posto.Domain.Postos.Posto;

namespace Posto.Application.Abstractions;

public interface IPostoRepository
{
    Task<IReadOnlyList<PostoEntity>> ListarPorCnpjsAsync(IReadOnlyCollection<Cnpj> cnpjs, CancellationToken cancellationToken = default);

    /// <summary>
    /// Postos sem localização que nunca foram ao geocodificador ou cuja última tentativa
    /// é anterior a <paramref name="tentadosAntesDe"/>.
    /// </summary>
    Task<IReadOnlyList<PostoEntity>> ListarParaGeocodificarAsync(DateTimeOffset tentadosAntesDe, CancellationToken cancellationToken = default);

    void Adicionar(PostoEntity posto);
}

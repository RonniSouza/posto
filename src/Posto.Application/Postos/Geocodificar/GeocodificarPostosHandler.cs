using Posto.Application.Abstractions;
using Posto.Domain.Common;
using Posto.Domain.Postos;

namespace Posto.Application.Postos.Geocodificar;

/// <summary>
/// Dá coordenadas aos postos: primeiro aplica as correções manuais (sem rede), depois
/// consulta o geocodificador só para quem continua sem localização.
/// </summary>
/// <remarks>
/// Postos localizados só pela rua não são consultados de novo: o geocodificador daria a
/// mesma resposta. Para melhorá-los, adicione uma correção manual.
/// </remarks>
public sealed class GeocodificarPostosHandler(
    IFonteCorrecoesLocalizacao fonteCorrecoes,
    IGeocodificador geocodificador,
    IPostoRepository postos,
    IUnitOfWork unitOfWork,
    TimeProvider relogio)
{
    public async Task<Result<ResumoGeocodificacao>> HandleAsync(GeocodificarPostosCommand command, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(command);

        var agora = relogio.GetUtcNow();
        var ignoradas = new List<string>();

        // 1. Correções manuais: têm prioridade e não dependem de rede.
        var aplicadas = await AplicarCorrecoesAsync(ignoradas, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        // 2. Geocodificação dos que seguem sem localização.
        var pendentes = await postos.ListarParaGeocodificarAsync(agora - command.IntervaloEntreTentativas, cancellationToken);
        int porNumero = 0, porRua = 0, naoEncontrados = 0;

        foreach (var posto in pendentes)
        {
            var localizacao = await geocodificador.GeocodificarAsync(posto.Endereco, cancellationToken);
            posto.RegistrarTentativaDeGeocodificacao(agora);

            if (localizacao is null
                || posto.DefinirLocalizacao(localizacao.Latitude, localizacao.Longitude, localizacao.Precisao).IsFailure)
            {
                naoEncontrados++;
            }
            else if (localizacao.Precisao == PrecisaoLocalizacao.Numero)
            {
                porNumero++;
            }
            else
            {
                porRua++;
            }

            // Salva a cada posto: o geocodificador é lento (1 consulta/s) e assim uma
            // falha no meio do caminho não perde o que já foi resolvido.
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }

        return Result.Success(new ResumoGeocodificacao(aplicadas, pendentes.Count, porNumero, porRua, naoEncontrados, ignoradas));
    }

    private async Task<int> AplicarCorrecoesAsync(List<string> ignoradas, CancellationToken cancellationToken)
    {
        var correcoes = await fonteCorrecoes.ListarAsync(cancellationToken);
        var porCnpj = new Dictionary<Cnpj, CorrecaoLocalizacao>();

        foreach (var correcao in correcoes)
        {
            var cnpj = Cnpj.Criar(correcao.Cnpj);
            if (cnpj.IsFailure)
            {
                ignoradas.Add($"{correcao.Cnpj}: {cnpj.Error.Message}");
                continue;
            }

            porCnpj[cnpj.Value] = correcao;
        }

        if (porCnpj.Count == 0)
        {
            return 0;
        }

        var encontrados = await postos.ListarPorCnpjsAsync(porCnpj.Keys, cancellationToken);
        var aplicadas = 0;

        foreach (var posto in encontrados)
        {
            var correcao = porCnpj[posto.Cnpj];
            porCnpj.Remove(posto.Cnpj);

            if (posto.PrecisaoLocalizacao == PrecisaoLocalizacao.Manual
                && posto.Localizacao!.Y == correcao.Latitude
                && posto.Localizacao.X == correcao.Longitude)
            {
                continue; // Já aplicada numa execução anterior.
            }

            var resultado = posto.DefinirLocalizacao(correcao.Latitude, correcao.Longitude, PrecisaoLocalizacao.Manual);
            if (resultado.IsFailure)
            {
                ignoradas.Add($"{correcao.Cnpj}: {resultado.Error.Message}");
                continue;
            }

            aplicadas++;
        }

        // O que sobrou não corresponde a nenhum posto importado (CNPJ digitado errado?).
        ignoradas.AddRange(porCnpj.Values.Select(c => $"{c.Cnpj}: nenhum posto importado com esse CNPJ."));
        return aplicadas;
    }
}

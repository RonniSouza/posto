using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Posto.Application.Postos.Geocodificar;
using Posto.Application.Precos.ImportarAnp;
using Posto.Infrastructure.Persistence;

namespace Posto.Worker;

public sealed class ImportacaoOptions
{
    public const string Secao = "Importacao";

    public string Uf { get; init; } = "PE";

    public IList<string> Municipios { get; init; } = [];

    /// <summary>A ANP publica uma vez por semana; checar diariamente pega a atualização sem pressa.</summary>
    public TimeSpan Intervalo { get; init; } = TimeSpan.FromDays(1);

    /// <summary>Importa uma vez e encerra (útil para rodar à mão: --Importacao:ExecutarUmaVez=true).</summary>
    public bool ExecutarUmaVez { get; init; }

    /// <summary>Aplica as migrations pendentes ao iniciar. Ok para ambiente local; em produção seria um passo do deploy.</summary>
    public bool AplicarMigrations { get; init; } = true;

    /// <summary>Espera antes de mandar de novo ao geocodificador um endereço que ele não encontrou.</summary>
    public TimeSpan RetentarGeocodificacaoApos { get; init; } = TimeSpan.FromDays(30);
}

public sealed partial class ImportacaoAnpWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<ImportacaoOptions> options,
    IHostApplicationLifetime lifetime,
    ILogger<ImportacaoAnpWorker> logger) : BackgroundService
{
    private readonly ImportacaoOptions _options = options.Value;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (_options.AplicarMigrations && !await AplicarMigrationsAsync(stoppingToken))
        {
            // Sem banco não há o que fazer: encerra com erro em vez de ficar rodando "vazio".
            Encerrar(sucesso: false);
            return;
        }

        using var timer = new PeriodicTimer(_options.Intervalo);
        do
        {
            // Geocodifica mesmo se a importação falhar: os postos já gravados continuam precisando de coordenadas.
            var importou = await ImportarAsync(stoppingToken);
            var geocodificou = await GeocodificarAsync(stoppingToken);
            var sucesso = importou && geocodificou;

            if (_options.ExecutarUmaVez)
            {
                Encerrar(sucesso);
                return;
            }

            // No modo agendado, uma falha não derruba o processo: tenta de novo no próximo ciclo.
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>
    /// Para o host definindo o código de saída. Sem isso o processo sempre termina com 0,
    /// e quem o chama (script, agendador, CI) não percebe que a importação falhou.
    /// </summary>
    private void Encerrar(bool sucesso)
    {
        if (!sucesso)
        {
            Environment.ExitCode = 1;
        }

        lifetime.StopApplication();
    }

    private async Task<bool> AplicarMigrationsAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<PostoDbContext>();

        try
        {
            await context.Database.MigrateAsync(cancellationToken);
            LogMigrationsAplicadas();
            return true;
        }
        catch (Exception ex) when (EhFalhaDeInfraestrutura(ex, cancellationToken))
        {
            LogMigrationsFalharam(ex);
            return false;
        }
    }

    private async Task<bool> ImportarAsync(CancellationToken cancellationToken)
    {
        // Um escopo por execução: DbContext e repositórios novos a cada importação.
        await using var scope = scopeFactory.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<ImportarPrecosAnpHandler>();

        try
        {
            var result = await handler.HandleAsync(new ImportarPrecosAnpCommand(_options.Uf, [.. _options.Municipios]), cancellationToken);

            if (result.IsFailure)
            {
                LogImportacaoFalhou(result.Error.Code, result.Error.Message);
                return false;
            }

            var r = result.Value;
            LogImportacaoConcluida(r.RegistrosLidos, r.RegistrosDaRegiao, r.PostosCriados, r.PostosAtualizados, r.PrecosInseridos, r.PrecosJaExistentes, r.RegistrosInvalidos);
            foreach (var erro in r.AmostraDeErros)
            {
                LogRegistroInvalido(erro);
            }

            return true;
        }
        catch (Exception ex) when (EhFalhaDeInfraestrutura(ex, cancellationToken))
        {
            LogErroInesperado(ex);
            return false;
        }
    }

    private async Task<bool> GeocodificarAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var handler = scope.ServiceProvider.GetRequiredService<GeocodificarPostosHandler>();

        try
        {
            var result = await handler.HandleAsync(new GeocodificarPostosCommand(_options.RetentarGeocodificacaoApos), cancellationToken);
            var r = result.Value;
            LogGeocodificacaoConcluida(r.CorrecoesAplicadas, r.EnderecosConsultados, r.LocalizadosPeloNumero, r.LocalizadosPelaRua, r.NaoEncontrados);
            foreach (var ignorada in r.CorrecoesIgnoradas)
            {
                LogCorrecaoIgnorada(ignorada);
            }

            return true;
        }
        catch (Exception ex) when (EhFalhaDeInfraestrutura(ex, cancellationToken) || ex is System.Text.Json.JsonException)
        {
            // JsonException: arquivo de correções malformado ou resposta inesperada do Nominatim.
            LogErroGeocodificacao(ex);
            return false;
        }
    }

    /// <summary>
    /// Falha de rede, arquivo ou banco. Percorre as InnerExceptions porque o EF Core embrulha
    /// a NpgsqlException (uma DbException) numa InvalidOperationException quando não consegue conectar.
    /// Cancelamento pedido pelo host não conta: é desligamento normal, não erro.
    /// </summary>
    private static bool EhFalhaDeInfraestrutura(Exception ex, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        for (Exception? atual = ex; atual is not null; atual = atual.InnerException)
        {
            if (atual is HttpRequestException or IOException or System.Data.Common.DbException or DbUpdateException or TimeoutException or TaskCanceledException)
            {
                return true;
            }
        }

        return false;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Migrations aplicadas")]
    private partial void LogMigrationsAplicadas();

    [LoggerMessage(Level = LogLevel.Critical, Message = "Não foi possível aplicar as migrations; verifique se o banco está no ar")]
    private partial void LogMigrationsFalharam(Exception ex);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Importação da ANP não realizada: {Codigo} - {Mensagem}")]
    private partial void LogImportacaoFalhou(string codigo, string mensagem);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Importação da ANP concluída: {Lidos} linhas lidas, {DaRegiao} da região; postos: {Criados} novos, {Atualizados} atualizados; preços: {Inseridos} novos, {Existentes} já existentes; {Invalidos} inválidos")]
    private partial void LogImportacaoConcluida(int lidos, int daRegiao, int criados, int atualizados, int inseridos, int existentes, int invalidos);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Linha da ANP ignorada: {Detalhe}")]
    private partial void LogRegistroInvalido(string detalhe);

    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Geocodificação concluída: {Correcoes} correções manuais aplicadas; {Consultados} endereços consultados: {PeloNumero} pelo número, {PelaRua} só pela rua, {NaoEncontrados} não encontrados")]
    private partial void LogGeocodificacaoConcluida(int correcoes, int consultados, int peloNumero, int pelaRua, int naoEncontrados);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Correção de localização ignorada: {Detalhe}")]
    private partial void LogCorrecaoIgnorada(string detalhe);

    [LoggerMessage(Level = LogLevel.Error, Message = "Erro ao geocodificar postos")]
    private partial void LogErroGeocodificacao(Exception ex);

    [LoggerMessage(Level = LogLevel.Error, Message = "Erro de infraestrutura ao importar preços da ANP")]
    private partial void LogErroInesperado(Exception ex);
}

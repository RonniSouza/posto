namespace Posto.Infrastructure.Geocodificacao;

/// <summary>
/// Garante um intervalo mínimo entre consultas ao Nominatim, mesmo com várias instâncias do
/// cliente HTTP (é registrado como singleton).
/// </summary>
internal sealed class LimitadorDeConsultas(TimeProvider relogio) : IDisposable
{
    private readonly SemaphoreSlim _trava = new(1, 1);
    private DateTimeOffset _ultimaConsulta = DateTimeOffset.MinValue;

    public async Task AguardarVezAsync(TimeSpan intervalo, CancellationToken cancellationToken)
    {
        await _trava.WaitAsync(cancellationToken);
        try
        {
            var espera = _ultimaConsulta + intervalo - relogio.GetUtcNow();
            if (espera > TimeSpan.Zero)
            {
                await Task.Delay(espera, relogio, cancellationToken);
            }

            _ultimaConsulta = relogio.GetUtcNow();
        }
        finally
        {
            _trava.Release();
        }
    }

    public void Dispose() => _trava.Dispose();
}

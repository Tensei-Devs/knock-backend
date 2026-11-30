using System.Collections.Frozen;
using System.Threading.Channels;
using Microsoft.IdentityModel.Tokens;

namespace Knock.Gateway.Hosting.AppCheck;

/// <summary>
/// Llaves públicas de App Check (spec 065, R-06): se descargan y renuevan en segundo plano; las peticiones solo leen la copia en memoria. Una descarga
/// fallida conserva las anteriores y se reintenta en 5 minutos; un <c>kid</c> desconocido pide una renovación, como máximo una cada 5 minutos.
/// No escribe registros: sin llaves, el contador marca <c>sin_verificador</c> (CA-11 solo admite el registro de observación).
/// </summary>
internal sealed class AppCheckKeys(IHttpClientFactory clients, TimeProvider clock) : BackgroundService
{
    /// <summary>Nombre del cliente HTTP, con 5 segundos de tiempo límite.</summary>
    public const string HttpClientName = "appcheck-jwks";

    private static readonly Uri _jwks = new("https://firebaseappcheck.googleapis.com/v1/jwks");

    /// <summary>La documentación de Firebase admite guardar las llaves hasta 6 horas.</summary>
    private static readonly TimeSpan _refreshEvery = TimeSpan.FromHours(6);

    private static readonly TimeSpan _minimumBetweenRenewals = TimeSpan.FromMinutes(5);

    private readonly Channel<bool> _renewals = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });
    private readonly TaskCompletionSource _firstAttempt = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Lock _gate = new();
    private DateTimeOffset? _lastRequested;
    private volatile FrozenDictionary<string, SecurityKey> _keys = FrozenDictionary<string, SecurityKey>.Empty;

    /// <summary>Termina con el primer intento de descarga, haya salido bien o mal.</summary>
    public Task FirstAttempt => _firstAttempt.Task;

    public bool HasKeys => _keys.Count > 0;

    public SecurityKey? Find(string kid) => _keys.GetValueOrDefault(kid);

    /// <summary>Pide una renovación sin esperarla.</summary>
    public void RequestRenewal()
    {
        lock (_gate)
        {
            var now = clock.GetUtcNow();
            if (now - _lastRequested < _minimumBetweenRenewals)
            {
                return;
            }

            _lastRequested = now;
        }

        _renewals.Writer.TryWrite(true);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            var loaded = await TryLoadAsync(stoppingToken);
            _firstAttempt.TrySetResult();
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
            wait.CancelAfter(loaded ? _refreshEvery : _minimumBetweenRenewals);
            try
            {
                await _renewals.Reader.ReadAsync(wait.Token);
            }
            catch (OperationCanceledException)
            {
                // Se cumplió el plazo (toca renovar) o el servicio se está apagando (lo decide la condición del ciclo).
            }
        }
    }

    private async Task<bool> TryLoadAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var client = clients.CreateClient(HttpClientName);
            var json = await client.GetStringAsync(_jwks, cancellationToken);
            var keys = new JsonWebKeySet(json).Keys
                .Where(IsUsable)
                .DistinctBy(key => key.Kid, StringComparer.Ordinal)
                .ToFrozenDictionary(key => key.Kid, key => (SecurityKey)key, StringComparer.Ordinal);
            if (keys.Count == 0)
            {
                return false;
            }

            _keys = keys;
            return true;
        }
        // Cualquier falla de la descarga deja las llaves anteriores: la observación nunca afecta a la puerta de entrada.
        catch (Exception exception) when (exception is not OutOfMemoryException && !cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }

    private static bool IsUsable(JsonWebKey key) =>
        key.Kty == JsonWebAlgorithmsKeyTypes.RSA && !string.IsNullOrEmpty(key.Kid) && !string.IsNullOrEmpty(key.N) && !string.IsNullOrEmpty(key.E);
}

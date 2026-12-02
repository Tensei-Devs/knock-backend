using FirebaseAdmin;
using FirebaseAdmin.Auth;
using Google.Apis.Auth.OAuth2;

namespace Knock.Identity.Api.Modules.Account.Services;

/// <summary>
/// Falla al hablar con Firebase Authentication (red, cuota, 5xx o permiso). <see cref="Forbidden"/> es el 403 de permiso insuficiente: se registra como error y no se descarta (spec 039, FIR-03). No lleva el UID, el celular ni
/// credenciales.
/// </summary>
public sealed class FirebaseUsersException : Exception
{
    public FirebaseUsersException()
        : this(forbidden: false)
    {
    }

    public FirebaseUsersException(string message)
        : base(message)
    {
    }

    public FirebaseUsersException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public FirebaseUsersException(bool forbidden, Exception? innerException = null)
        : base("Firebase Authentication did not answer the request.", innerException) => Forbidden = forbidden;

    public bool Forbidden { get; }
}

/// <summary>
/// Lo que Identidad hace con los usuarios de Firebase Authentication para eliminar una cuenta (spec 039, FIR-01 a FIR-05 y enmiendas «UID exacto» y «umbral de UID»): saber si un UID sigue existiendo, borrarlo y, solo para las cuentas
/// anteriores a guardar el UID, buscar por celular. Ningún método registra el UID ni el celular.
/// </summary>
internal interface IFirebaseUsers
{
    /// <summary>Si hay cuenta de servicio configurada (<c>Firebase:ServiceAccount</c>); sin ella la eliminación completa responde 503 antes de borrar nada.</summary>
    bool IsConfigured { get; }

    /// <summary>Si Firebase todavía tiene al usuario (<c>GetUserAsync</c>); un usuario que no existe es <see langword="false"/>, no un error.</summary>
    /// <exception cref="FirebaseUsersException">Firebase no respondió o negó el permiso.</exception>
    Task<bool> ExistsAsync(string uid, CancellationToken cancellationToken);

    /// <summary>Borra al usuario por UID (<c>DeleteUserAsync</c>); si ya no existe se da por borrado.</summary>
    /// <exception cref="FirebaseUsersException">Firebase no respondió o negó el permiso.</exception>
    Task DeleteAsync(string uid, CancellationToken cancellationToken);

    /// <summary>El UID del usuario con ese celular (<c>GetUserByPhoneNumberAsync</c>), o <see langword="null"/> si no hay. Solo para cuentas anteriores a guardar el UID (UID-03).</summary>
    /// <exception cref="FirebaseUsersException">Firebase no respondió o negó el permiso.</exception>
    Task<string?> FindUidByPhoneAsync(string phoneNumber, CancellationToken cancellationToken);
}

/// <summary>Sin <c>Firebase:ServiceAccount</c>: nada se consulta ni se borra y la eliminación completa responde 503 <c>firebase_unavailable</c> (falla cerrado, FIR-04).</summary>
internal sealed class UnconfiguredFirebaseUsers : IFirebaseUsers
{
    public bool IsConfigured => false;

    public Task<bool> ExistsAsync(string uid, CancellationToken cancellationToken) => throw new FirebaseUsersException();

    public Task DeleteAsync(string uid, CancellationToken cancellationToken) => throw new FirebaseUsersException();

    public Task<string?> FindUidByPhoneAsync(string phoneNumber, CancellationToken cancellationToken) => throw new FirebaseUsersException();
}

/// <summary>
/// Usuarios de Firebase con el SDK de administración y la cuenta de servicio de <c>Firebase:ServiceAccount</c> (el mismo secreto <c>fcm-service-account</c> que usa Mensajería). Se crea una sola app, bajo demanda; el JSON de la
/// cuenta de servicio nunca se registra.
/// </summary>
internal sealed class FirebaseUsers(IConfiguration configuration) : IFirebaseUsers, IDisposable
{
    private readonly Lazy<FirebaseApp> _app = new(() => CreateApp(configuration), LazyThreadSafetyMode.ExecutionAndPublication);

    public bool IsConfigured => true;

    public async Task<bool> ExistsAsync(string uid, CancellationToken cancellationToken)
    {
        try
        {
            await FirebaseAuth.GetAuth(_app.Value).GetUserAsync(uid, cancellationToken);
            return true;
        }
        catch (FirebaseAuthException exception) when (exception.AuthErrorCode == AuthErrorCode.UserNotFound)
        {
            return false;
        }
        catch (Exception exception) when (IsFirebaseFailure(exception, cancellationToken))
        {
            throw Wrap(exception);
        }
    }

    public async Task DeleteAsync(string uid, CancellationToken cancellationToken)
    {
        try
        {
            await FirebaseAuth.GetAuth(_app.Value).DeleteUserAsync(uid, cancellationToken);
        }
        catch (FirebaseAuthException exception) when (exception.AuthErrorCode == AuthErrorCode.UserNotFound)
        {
            // Ya no existe: el paso se da por hecho (idempotente, CA-E09).
        }
        catch (Exception exception) when (IsFirebaseFailure(exception, cancellationToken))
        {
            throw Wrap(exception);
        }
    }

    public async Task<string?> FindUidByPhoneAsync(string phoneNumber, CancellationToken cancellationToken)
    {
        try
        {
            return (await FirebaseAuth.GetAuth(_app.Value).GetUserByPhoneNumberAsync(phoneNumber, cancellationToken)).Uid;
        }
        catch (FirebaseAuthException exception) when (exception.AuthErrorCode == AuthErrorCode.UserNotFound)
        {
            return null;
        }
        catch (Exception exception) when (IsFirebaseFailure(exception, cancellationToken))
        {
            throw Wrap(exception);
        }
    }

    public void Dispose()
    {
        if (_app.IsValueCreated)
        {
            _app.Value.Delete();
        }
    }

    private static bool IsFirebaseFailure(Exception exception, CancellationToken cancellationToken) =>
        !(exception is OperationCanceledException && cancellationToken.IsCancellationRequested)
        && exception is FirebaseAuthException or HttpRequestException or TaskCanceledException or IOException or Google.GoogleApiException;

    private static FirebaseUsersException Wrap(Exception exception) =>
        new(exception is FirebaseAuthException { HttpResponse.StatusCode: System.Net.HttpStatusCode.Forbidden } or Google.GoogleApiException { HttpStatusCode: System.Net.HttpStatusCode.Forbidden }, exception);

    private static FirebaseApp CreateApp(IConfiguration configuration)
    {
        var projectId = configuration["Firebase:ProjectId"];
        var serviceAccount = configuration["Firebase:ServiceAccount"];
        if (string.IsNullOrWhiteSpace(projectId) || string.IsNullOrWhiteSpace(serviceAccount))
        {
            throw new InvalidOperationException("Firebase:ProjectId and Firebase:ServiceAccount are required.");
        }

        // Una app por instancia (nombre único), distinta de la del verificador de tokens: esta sí necesita la cuenta de servicio.
        return FirebaseApp.Create(
            new AppOptions { ProjectId = projectId, Credential = CredentialFactory.FromJson<ServiceAccountCredential>(serviceAccount).ToGoogleCredential() },
            $"knock-identity-users-{Guid.NewGuid():N}");
    }
}

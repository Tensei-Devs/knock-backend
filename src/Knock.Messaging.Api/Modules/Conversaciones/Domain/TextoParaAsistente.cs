using Knock.Messaging.Api.Modules.Moderation.Services;

namespace Knock.Messaging.Api.Modules.Conversaciones.Domain;

/// <summary>Un mensaje como lo recibe el asistente: solo quién (<c>cliente</c> o <c>tecnico</c>) y el texto ya limpio (spec 052, enmienda 2026-11-30, R-E04).</summary>
internal sealed record MensajeParaAsistente(string Autor, string Texto);

/// <summary>Reglas puras del texto que Mensajería entrega a Mercado (spec 052, enmienda 2026-11-30).</summary>
internal static class TextoParaAsistente
{
    /// <summary>Solo el técnico de la conversación (R-E03), y solo si está abierta y sin bloqueo (decisión b: cerradas o bloqueadas quedan fuera).</summary>
    public static bool PuedeLeer(string? rol, string estado, bool bloqueada) =>
        rol == ConversacionRoles.Tecnico && estado == ConversacionEstados.Abierta && !bloqueada;

    /// <summary>Oculta los datos de contacto y los datos personales, aunque el técnico ya haya sido elegido (R-E04).</summary>
    public static string Limpiar(string texto) => FiltroDatosPersonales.Censurar(OcultadorDeContacto.Ocultar(texto).Texto).Text;
}

/// <summary>
/// Junta los mensajes más recientes que caben en <see cref="MaxCaracteres"/> (spec 024, R-06). Se le dan del más reciente al más antiguo; al primero que no cabe se cierra, para que lo entregado sea un
/// tramo seguido de la conversación.
/// </summary>
internal sealed class RecorteParaAsistente
{
    public const int MaxCaracteres = 4_000;

    private readonly List<MensajeParaAsistente> _messages = [];
    private int _used;
    private bool _full;

    /// <summary>Agrega el siguiente mensaje más antiguo; falso cuando ya no cabe.</summary>
    public bool Agregar(string autor, string texto)
    {
        var clean = TextoParaAsistente.Limpiar(texto);
        _full = _full || _used + clean.Length > MaxCaracteres;
        if (_full)
        {
            return false;
        }

        _used += clean.Length;
        _messages.Add(new MensajeParaAsistente(autor, clean));
        return true;
    }

    /// <summary>Del más antiguo al más reciente (R-E04).</summary>
    public IReadOnlyList<MensajeParaAsistente> EnOrden() => [.. Enumerable.Reverse(_messages)];
}

using System.Security.Cryptography;
using System.Text;

namespace Knock.Contracts.Accounts;

/// <summary>
/// Identificador del aviso de texto fijo <c>cuenta_no_disponible</c> o <c>tecnico_no_disponible</c> (spec 039, ELI-04; spec 046, PRO-D01). Mercado y Mensajería avisan a la misma contraparte por la misma pareja de personas y deben usar
/// el mismo <c>eventoId</c> para que el aviso no se duplique; es un resumen opaco (no lleva el identificador de la persona eliminada, que no debe quedar en los registros de la otra parte).
/// </summary>
public static class AvisoNoDisponible
{
    /// <summary>El <c>eventoId</c> del aviso de <paramref name="person"/> a su contraparte <paramref name="counterpart"/>.</summary>
    public static string EventId(string person, string counterpart)
    {
        ArgumentException.ThrowIfNullOrEmpty(person);
        ArgumentException.ThrowIfNullOrEmpty(counterpart);
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(person + "\n" + counterpart));
        return "NoDisponible:" + Convert.ToHexStringLower(hash.AsSpan(0, 16));
    }
}

using System.Reflection;
using System.Reflection.Emit;
using AwesomeAssertions;
using Xunit;

namespace Knock.ArchitectureTest;

/// <summary>
/// Spec 054, enmienda 2026-11-29 (CA-27), parte de Identidad: cada tipo de evento que Identidad escribe está en exactamente una lista, la de entregas
/// (<c>EntregaInternaHttp.TiposConEntrega</c>) o <c>OutboxReglas.TiposSinDestino</c>. Los tipos que escribe se descubren leyendo el IL del ensamblado: cada
/// cadena del catálogo <c>OutboxReglas.Tipos</c> que aparece en un método fuera de las dos reglas (las constantes se copian como <c>ldstr</c> en quien las usa).
/// </summary>
public sealed class Spec054SinDestinoIdentidadTests
{
    private const string _rules = "Knock.Identity.Api.Hosting.Procesos.Outbox.OutboxReglas";
    private const string _delivery = "Knock.Identity.Api.Hosting.Procesos.Outbox.EntregaInternaHttp";

    private static readonly Dictionary<short, OpCode> _opCodes = typeof(OpCodes).GetFields(BindingFlags.Public | BindingFlags.Static)
        .Select(field => (OpCode)field.GetValue(null)!).ToDictionary(code => code.Value);

    private static readonly string[] _identityNoDestination = ["VerificacionSinRevisarAlertada", "FotosDeVerificacionBorradas"];

    private static Assembly Identity => Assembly.Load("Knock.Identity.Api");

    [Fact]
    public void Each_Type_Identity_Writes_Is_In_Exactly_One_List_CA_054_27()
    {
        var withDelivery = List(_delivery, "TiposConEntrega");
        var noDestination = List(_rules, "TiposSinDestino");
        var written = WrittenTypes();

        written.Should().Contain(
            ["sesion_revocada", "CuentaEliminada", "exportacion_lista", "BloqueoCreado", "BloqueoEliminado", "CuentaSuspendida", "CuentaReactivada", "TecnicoOcultado", "ReporteDecidido",
                "ApelacionResuelta", "VerificacionSinRevisarAlertada", "FotosDeVerificacionBorradas"],
            "la lectura del IL encuentra los tipos que escribe Identidad; si no, la regla pasaría en vacío");
        noDestination.Should().BeEquivalentTo(_identityNoDestination, "la lista cerrada de la enmienda 2026-11-29");
        withDelivery.Intersect(noDestination).Should().BeEmpty("ningún tipo está en las dos listas");
        Unclassified(written, withDelivery, noDestination).Should().BeEmpty("cada tipo que escribe Identidad tiene entrega o está en TiposSinDestino");
    }

    [Fact]
    public void A_Type_Outside_Both_Lists_Is_Reported_CA_054_27()
    {
        var withDelivery = List(_delivery, "TiposConEntrega");
        var noDestination = List(_rules, "TiposSinDestino");

        Unclassified([.. WrittenTypes(), "TipoFicticioSinLista"], withDelivery, noDestination).Should().Equal("TipoFicticioSinLista");
    }

    private static List<string> Unclassified(IEnumerable<string> written, IReadOnlyCollection<string> withDelivery, IReadOnlyCollection<string> noDestination) =>
        [.. written.Where(type => withDelivery.Contains(type) == noDestination.Contains(type)).Order(StringComparer.Ordinal)];

    private static IReadOnlyCollection<string> List(string typeName, string field) =>
        (IReadOnlyCollection<string>)(Identity.GetType(typeName, throwOnError: true)!.GetField(field, BindingFlags.Public | BindingFlags.Static)?.GetValue(null)
            ?? throw new InvalidOperationException($"{typeName}.{field} no existe: la regla pasaría en vacío."));

    /// <summary>Las cadenas del catálogo <c>OutboxReglas.Tipos</c> que usa algún método de Identidad fuera de <c>OutboxReglas</c> y <c>EntregaInternaHttp</c>.</summary>
    private static HashSet<string> WrittenTypes()
    {
        var catalog = List(_rules, "Tipos").ToHashSet(StringComparer.Ordinal);
        var found = new HashSet<string>(StringComparer.Ordinal);
        const BindingFlags all = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;
        foreach (var type in Identity.GetTypes().Where(type => !IsRule(type)))
        {
            foreach (var method in type.GetMethods(all).Cast<MethodBase>().Concat(type.GetConstructors(all)))
            {
                foreach (var text in Strings(method))
                {
                    if (catalog.Contains(text))
                    {
                        found.Add(text);
                    }
                }
            }
        }

        return found;
    }

    private static bool IsRule(Type type)
    {
        for (var current = type; current is not null; current = current.DeclaringType)
        {
            if (current.FullName is _rules or _delivery)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Las cadenas que carga un método con <c>ldstr</c>.</summary>
    private static IEnumerable<string> Strings(MethodBase method)
    {
        var il = method.GetMethodBody()?.GetILAsByteArray();
        if (il is null)
        {
            yield break;
        }

        var position = 0;
        while (position < il.Length)
        {
            var value = (short)il[position++];
            if (value == 0xFE)
            {
                value = (short)(0xFE00 | il[position++]);
            }

            var code = _opCodes[value];
            if (code == OpCodes.Ldstr)
            {
                yield return method.Module.ResolveString(BitConverter.ToInt32(il, position));
            }

            position += code.OperandType switch
            {
                OperandType.InlineNone => 0,
                OperandType.ShortInlineBrTarget or OperandType.ShortInlineI or OperandType.ShortInlineVar => 1,
                OperandType.InlineVar => 2,
                OperandType.InlineI8 or OperandType.InlineR => 8,
                OperandType.InlineSwitch => 4 + (4 * BitConverter.ToInt32(il, position)),
                _ => 4,
            };
        }
    }
}

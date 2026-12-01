using System.Collections;
using System.Collections.Concurrent;
using System.Reflection;
using System.Text.Json.Serialization;

namespace Knock.Hosting.Http;

/// <summary>
/// Revisión común de toda entrada ya enlazada (cuerpo, consulta, ruta y cabeceras) antes de los validadores de cada campo (KNOCK-266):
/// ningún texto lleva caracteres de control (salvo salto de línea y tabulador), marcas de dirección bidireccional ni sustitutos sin pareja,
/// y ninguna clave de objeto o diccionario empieza con <c>$</c> ni contiene <c>.</c> (operadores y rutas de MongoDB). Solo mira; nunca devuelve el valor recibido.
/// </summary>
public static class InputGuard
{
    /// <summary>Profundidad máxima de objetos anidados que se revisa; más allá se considera entrada hostil.</summary>
    public const int MaxDepth = 8;

    /// <summary>Elementos máximos de una colección o diccionario recibido.</summary>
    public const int MaxItems = 1000;

    /// <summary>Motivo genérico: nunca repite el valor enviado.</summary>
    public const string Reason = "Contains characters or keys that are not allowed.";

    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> _properties = new();

    /// <summary>Revisa un argumento de la acción y devuelve la ruta (camelCase) de cada campo con problema; vacío si no hay ninguno.</summary>
    public static IReadOnlyList<string> Inspect(string name, object? value)
    {
        ArgumentNullException.ThrowIfNull(name);
        var problems = new List<string>();
        // Como en los validadores de cada servicio, los campos de un objeto se nombran sin el nombre del parámetro (nombre, no request.nombre).
        var isBody = value is { } bound && bound is not (string or IEnumerable) && IsOwnType(bound.GetType());
        Walk(isBody ? string.Empty : name, value, 0, problems);
        return problems;
    }

    /// <summary>Verdadero si el texto no trae caracteres prohibidos.</summary>
    public static bool IsSafeText(string? value)
    {
        if (value is null)
        {
            return true;
        }

        var index = 0;
        while (index < value.Length)
        {
            var c = value[index];
            if (char.IsHighSurrogate(c))
            {
                if (index + 1 >= value.Length || !char.IsLowSurrogate(value[index + 1]))
                {
                    return false;
                }

                index += 2;
                continue;
            }

            if (char.IsLowSurrogate(c) || IsForbidden(c))
            {
                return false;
            }

            index++;
        }

        return true;
    }

    /// <summary>Verdadero si la clave es aceptable como nombre de campo: sin <c>$</c> inicial, sin <c>.</c> y sin caracteres prohibidos.</summary>
    public static bool IsSafeKey(string? key) =>
        key is not null && !key.StartsWith('$', StringComparison.Ordinal) && !key.Contains('.', StringComparison.Ordinal) && IsSafeText(key);

    private static bool IsForbidden(char c) =>
        (char.IsControl(c) && c is not ('\n' or '\r' or '\t'))
        || c is >= '\u202A' and <= '\u202E'
        || c is >= '\u2066' and <= '\u2069'
        || c == '\uFEFF';

    private static void Walk(string path, object? value, int depth, List<string> problems)
    {
        if (value is null || problems.Count >= 50)
        {
            return;
        }

        switch (value)
        {
            case string text:
                if (!IsSafeText(text))
                {
                    problems.Add(path);
                }

                return;
            case IDictionary dictionary:
                WalkDictionary(path, dictionary, depth, problems);
                return;
            case IEnumerable items:
                WalkItems(path, items, depth, problems);
                return;
        }

        var type = value.GetType();
        if (!IsOwnType(type))
        {
            return;
        }

        if (depth >= MaxDepth)
        {
            problems.Add(path);
            return;
        }

        foreach (var property in PropertiesOf(type))
        {
            Walk(path.Length == 0 ? NameOf(property) : $"{path}.{NameOf(property)}", property.GetValue(value), depth + 1, problems);
        }
    }

    private static bool IsOwnType(Type type) =>
        !type.IsPrimitive && !type.IsEnum && type.Namespace is { } space
        && !space.StartsWith("System", StringComparison.Ordinal) && !space.StartsWith("Microsoft", StringComparison.Ordinal);

    private static void WalkDictionary(string path, IDictionary dictionary, int depth, List<string> problems)
    {
        if (dictionary.Count > MaxItems || depth >= MaxDepth)
        {
            problems.Add(path);
            return;
        }

        foreach (DictionaryEntry entry in dictionary)
        {
            if (entry.Key is not string key || !IsSafeKey(key))
            {
                problems.Add(path);
                return;
            }

            Walk($"{path}.{key}", entry.Value, depth + 1, problems);
        }
    }

    private static void WalkItems(string path, IEnumerable items, int depth, List<string> problems)
    {
        if (depth >= MaxDepth)
        {
            problems.Add(path);
            return;
        }

        var count = 0;
        foreach (var item in items)
        {
            if (++count > MaxItems)
            {
                problems.Add(path);
                return;
            }

            Walk(path, item, depth + 1, problems);
        }
    }

    private static PropertyInfo[] PropertiesOf(Type type) =>
        _properties.GetOrAdd(type, static t => [.. t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(p => p.CanRead && p.GetIndexParameters().Length == 0 && p.GetCustomAttribute<JsonIgnoreAttribute>() is null && p.GetCustomAttribute<OpaqueCredentialAttribute>() is null)]);

    private static string NameOf(PropertyInfo property)
    {
        var json = property.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name;
        return json ?? string.Concat(char.ToLowerInvariant(property.Name[0]).ToString(), property.Name.AsSpan(1));
    }
}

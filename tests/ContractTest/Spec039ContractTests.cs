using System.Text.Json;

namespace Knock.ContractTest;

/// <summary>Spec 039, enmienda 2026-12-01 (SEL-02, CA-E02): ni el cambio de número ni la recuperación de acceso aceptan o devuelven imágenes.</summary>
public sealed class Spec039ContractTests
{
    private static readonly string[] _routes = ["/api/v{version}/me/cambio-numero", "/api/v{version}/me/cambio-numero/confirmar", "/api/v{version}/recuperacion-acceso"];
    private static readonly string[] _imageWords = ["image", "imagen", "foto", "selfie", "photo", "multipart"];

    [Fact]
    public void Las_Rutas_De_Cambio_De_Numero_Y_Recuperacion_No_Aceptan_Ni_Devuelven_Imagenes_CA_039_E02()
    {
        using var document = OpenApiDocs.Load("openapi.identity.v1.json");
        var paths = document.RootElement.GetProperty("paths");

        foreach (var route in _routes)
        {
            var names = new List<string>();
            Collect(paths.GetProperty(route), names);
            Assert.NotEmpty(names);
            Assert.DoesNotContain(names, name => _imageWords.Any(word => name.Contains(word, StringComparison.OrdinalIgnoreCase)));
        }
    }

    // Nombres de campo y tipos de contenido; las descripciones pueden decir «sin selfie».
    private static void Collect(JsonElement element, List<string> names)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject().Where(p => p.Name is not ("description" or "summary")))
                {
                    names.Add(property.Name);
                    Collect(property.Value, names);
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    Collect(item, names);
                }

                break;
        }
    }
}

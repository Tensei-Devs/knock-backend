extern alias MarketApi;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using AwesomeAssertions;
using Knock.IntegrationTest.Support;
using MarketApi::Knock.Market.Api.Modules.Assistant.Data;
using MarketApi::Knock.Market.Api.Modules.Assistant.Services;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Knock.IntegrationTest.Assistant;

/// <summary>
/// Spec 052 sobre el canal HTTP de ASI-01 a ASI-06: sesión, rol, forma del cuerpo, 413, 429, 404 y registros sin datos personales. Host sin contenedores: la IA, las cuentas, la conversación, la
/// referencia de mercado y las bitácoras son dobles (la IA real queda detrás del interruptor <c>Asistente:Habilitado</c>, apagado); la prueba con MongoDB real está en <c>Spec052BitacoraMongoTests</c>.
/// </summary>
public sealed class Spec052HttpTests
{
    private const string _solicitud = "665f1f77bcf86cd799439012";
    private const string _bitacoraRoute = "/api/v1/asistente/bitacora/" + _solicitud;
    private const string _validLog = """{"sabe":["a"],"porConfirmar":["b"],"queLlevar":["c"]}""";
    private const string _conversationBody = """{"conversacionId":"665f1f77bcf86cd799439011"}""";

    public static TheoryData<string, string, string?> Rutas => new()
    {
        { "POST", "/api/v1/asistente/conversaciones", """{"mensaje":"Gotea una llave"}""" },
        { "POST", "/api/v1/asistente/resumen-chat", _conversationBody },
        { "POST", "/api/v1/asistente/borrador-cotizacion", _conversationBody },
        { "GET", "/api/v1/asistente/rango-precio?oficio=plomeria&tipoTrabajo=reparacion", null },
        { "PUT", _bitacoraRoute, _validLog },
        { "GET", _bitacoraRoute, null },
    };

    public static TheoryData<string, string, string?> RutasDeTecnico => new()
    {
        { "POST", "/api/v1/asistente/resumen-chat", _conversationBody },
        { "POST", "/api/v1/asistente/borrador-cotizacion", _conversationBody },
        { "GET", "/api/v1/asistente/rango-precio?oficio=plomeria&tipoTrabajo=reparacion", null },
        { "PUT", _bitacoraRoute, _validLog },
        { "GET", _bitacoraRoute, null },
    };

    /// <summary>
    /// Datos personales ficticios de CA-37 (R-18 y R-24: teléfono, correo, dirección, coordenadas, nombre y texto escrito por la persona). Son ASCII a propósito: el registro JSON escapa lo demás
    /// (<c>\u00ED</c>) y una búsqueda de texto con acentos pasaría sin ver la fuga.
    /// </summary>
    private const string _datosPersonales = "Soy Zacarias Quintanar, tel 55 5555 1234, correo zacarias.quintanar@example.com, Calle Hidalgo 123, 20.054321 -99.341234, tinacoazul roto";

    /// <summary>Trozos que delatan cada dato, también si saliera recortado, sin espacios o codificado en una URL.</summary>
    private static readonly string[] _rastros =
        ["Zacarias", "Quintanar", "5555 1234", "55551234", "5555%201234", "@example.com", "%40example.com", "Hidalgo", "20.054321", "99.341234", "tinacoazul"];

    private static MarketApiFactory Crear(
        bool technician = true, DobleIa? ia = null, bool realAi = false, IReadOnlyDictionary<string, string?>? settings = null, string? transcript = null) => MarketApiFactory.CreateOffline(
        services =>
        {
            if (!realAi)
            {
                services.AddSingleton<IAiClient>(ia ?? new DobleIa());
            }

            services.AddSingleton<IAsistenteCuentas>(new DobleCuentas(technician));
            services.AddSingleton<IConversacionesAsistente>(new DobleConversaciones(transcript));
            services.AddSingleton<ISolicitudesAsistente>(new DobleSolicitudes());
            services.AddSingleton<IReferenciaMercado>(new DobleReferencia());
            services.AddSingleton<IBitacoraStore>(new DobleBitacoras());
        },
        new Dictionary<string, string?>(settings ?? new Dictionary<string, string?>()) { ["Mongo:Databases:Assistant"] = "market_offline" });

    private static HttpClient Autenticado(MarketApiFactory factory, string? sub = null)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", GatewayTestSupport.IssueToken(sub: sub ?? Guid.NewGuid().ToString("D"), key: Convert.FromBase64String(MarketApiFactory.SigningKeyBase64)));
        return client;
    }

    private static async Task<HttpResponseMessage> Enviar(HttpClient client, HttpMethod method, string route, string? json = null)
    {
        using var request = new HttpRequestMessage(method, route);
        if (json is not null)
        {
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }

        return await client.SendAsync(request);
    }

    [Theory]
    [MemberData(nameof(Rutas))]
    public async Task Sin_Token_401_CA_052_02_CA_052_06_CA_052_10_CA_052_14_CA_052_19_CA_052_25(string method, string route, string? json)
    {
        using var factory = Crear();
        using var anonimo = factory.CreateClient();

        using var response = await Enviar(anonimo, new HttpMethod(method), route, json);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [MemberData(nameof(RutasDeTecnico))]
    public async Task Sin_Perfil_De_Tecnico_403_CA_052_07_CA_052_11_CA_052_15_CA_052_20_CA_052_26(string method, string route, string? json)
    {
        using var factory = Crear(technician: false);
        using var client = Autenticado(factory);

        using var response = await Enviar(client, new HttpMethod(method), route, json);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be("not_a_technician");
    }

    [Fact]
    public async Task Turno_Valido_Responde_200_Como_Sugerencia_CA_052_01()
    {
        using var factory = Crear();
        using var client = Autenticado(factory);

        using var response = await Enviar(client, HttpMethod.Post, "/api/v1/asistente/conversaciones", """{"mensaje":"Gotea una llave"}""");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("generadoPorIa").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Resumen_Y_Borrador_Validos_Responden_200_CA_052_05_CA_052_09()
    {
        using var factory = Crear();
        using var client = Autenticado(factory);

        using var summary = await Enviar(client, HttpMethod.Post, "/api/v1/asistente/resumen-chat", _conversationBody);
        using var draft = await Enviar(client, HttpMethod.Post, "/api/v1/asistente/borrador-cotizacion", _conversationBody);

        summary.StatusCode.Should().Be(HttpStatusCode.OK);
        draft.StatusCode.Should().Be(HttpStatusCode.OK);
        (await draft.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("generadoPorIa").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task Rango_De_Precio_Valido_200_CA_052_13()
    {
        using var factory = Crear();
        using var client = Autenticado(factory);

        using var response = await Enviar(client, HttpMethod.Get, "/api/v1/asistente/rango-precio?oficio=plomeria&tipoTrabajo=reparacion");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("minimo").GetDecimal().Should().Be(300);
    }

    [Fact]
    public async Task Bitacora_Se_Crea_201_Se_Reemplaza_200_Y_Se_Lee_CA_052_18_CA_052_24()
    {
        using var factory = Crear();
        using var client = Autenticado(factory);

        using var first = await Enviar(client, HttpMethod.Put, _bitacoraRoute, _validLog);
        using var second = await Enviar(client, HttpMethod.Put, _bitacoraRoute, _validLog);
        using var read = await Enviar(client, HttpMethod.Get, _bitacoraRoute);

        first.StatusCode.Should().Be(HttpStatusCode.Created);
        second.StatusCode.Should().Be(HttpStatusCode.OK);
        read.StatusCode.Should().Be(HttpStatusCode.OK);
        (await read.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("sabe")[0].GetString().Should().Be("a");
    }

    [Fact]
    public async Task Cuerpo_Ilegible_400_Sin_Guardar_CA_052_04_CA_052_22()
    {
        using var factory = Crear();
        using var client = Autenticado(factory);

        using var turn = await Enviar(client, HttpMethod.Post, "/api/v1/asistente/conversaciones", "{no es json");
        using var save = await Enviar(client, HttpMethod.Put, _bitacoraRoute, "{no es json");
        using var read = await Enviar(client, HttpMethod.Get, _bitacoraRoute);

        turn.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        save.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        read.StatusCode.Should().Be(HttpStatusCode.NotFound, "no se guardó nada");
    }

    [Fact]
    public async Task Valores_Invalidos_422_Sin_Repetir_El_Valor_CA_052_03_CA_052_08_CA_052_12_CA_052_16_CA_052_21_CA_052_27()
    {
        using var factory = Crear();
        using var client = Autenticado(factory);
        const string secret = "55-5555-1234-secreto";

        var responses = new[]
        {
            await Enviar(client, HttpMethod.Post, "/api/v1/asistente/conversaciones", $$"""{"mensaje":"{{new string('x', 1001)}}{{secret}}"}"""),
            await Enviar(client, HttpMethod.Post, "/api/v1/asistente/resumen-chat", $$"""{"conversacionId":"{{secret}}"}"""),
            await Enviar(client, HttpMethod.Post, "/api/v1/asistente/borrador-cotizacion", $$"""{"conversacionId":"{{secret}}"}"""),
            await Enviar(client, HttpMethod.Get, "/api/v1/asistente/rango-precio?oficio=" + Uri.EscapeDataString(secret + "<>") + "&tipoTrabajo=x"),
            await Enviar(client, HttpMethod.Put, _bitacoraRoute, $$"""{"sabe":["{{secret}}\u0001"],"porConfirmar":["b"],"queLlevar":["c"]}"""),
            await Enviar(client, HttpMethod.Get, "/api/v1/asistente/bitacora/no-es-un-id"),
        };

        foreach (var response in responses)
        {
            using (response)
            {
                response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
                var text = await response.Content.ReadAsStringAsync();
                text.Should().Contain("errors");
                // El valor enviado, no «5555» a secas: traceId y correlationId son hexadecimales al azar y pueden contener esos dígitos.
                text.Should().NotContain("5555-1234").And.NotContain("secreto");
            }
        }
    }

    [Fact]
    public async Task Bitacora_Inexistente_404_Log_Not_Found_CA_052_28()
    {
        using var factory = Crear();
        using var client = Autenticado(factory);

        using var response = await Enviar(client, HttpMethod.Get, _bitacoraRoute);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be("log_not_found");
    }

    [Fact]
    public async Task Sin_IA_Configurada_503_Y_No_Se_Envia_Nada_CA_052_29()
    {
        using var factory = Crear(realAi: true); // cliente real con Asistente:Habilitado apagado: plantilla «disabled», sin red
        using var client = Autenticado(factory);

        using var response = await Enviar(client, HttpMethod.Post, "/api/v1/asistente/conversaciones", """{"mensaje":"Gotea una llave"}""");

        response.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be("ai_unavailable");
    }

    [Fact]
    public async Task Tope_Diario_429_Con_Retry_After_CA_052_30()
    {
        using var factory = Crear(ia: new DobleIa { Reason = FallbackReasons.BudgetExhausted });
        using var client = Autenticado(factory);

        using var response = await Enviar(client, HttpMethod.Post, "/api/v1/asistente/conversaciones", """{"mensaje":"Gotea una llave"}""");

        response.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
        response.Headers.RetryAfter.Should().NotBeNull();
        (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("code").GetString().Should().Be("ai_daily_limit_reached");
    }

    [Fact]
    public async Task Persona_Del_Token_No_Del_Cuerpo_CA_052_36()
    {
        var ia = new DobleIa();
        using var factory = Crear(ia: ia);
        using var client = Autenticado(factory, "persona-del-token");

        using var response = await Enviar(client, HttpMethod.Post, "/api/v1/asistente/conversaciones", """{"mensaje":"Gotea","usuarioId":"otra-persona","sub":"otra-persona"}""");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        ia.Requests.Should().ContainSingle().Which.UsuarioId.Should().Be("persona-del-token");
    }

    [Fact]
    public async Task Registros_Sin_Datos_Personales_CA_052_37()
    {
        const string turnos = "/api/v1/asistente/conversaciones";
        const string resumen = "/api/v1/asistente/resumen-chat";
        const string borrador = "/api/v1/asistente/borrador-cotizacion";
        const string rango = "/api/v1/asistente/rango-precio";
        var turno = $$"""{"mensaje":"{{_datosPersonales}}","contexto":"{{_datosPersonales}}"}""";
        var bitacora = $$"""{"sabe":["{{_datosPersonales}}"],"porConfirmar":["b"],"queLlevar":["c"]}""";
        var idInvalido = $$"""{"conversacionId":"{{_datosPersonales}}"}""";
        var exitos = new List<HttpStatusCode>();
        var errores = new List<(HttpStatusCode Estado, string Cuerpo)>();

        // Lo que se inspecciona es la salida real de Serilog. Un host a la vez y creado dentro de la captura: AddSerilog fija el logger estático y, con dos hosts vivos, los registros
        // que se crean durante una petición saldrían con el nivel del último host construido.
        var registros = await ConsoleCapture.RunAsync(async () =>
        {
            async Task Probar(MarketApiFactory factory, params (HttpMethod Metodo, string Ruta, string? Json)[] pruebas)
            {
                using (factory)
                {
                    using var client = Autenticado(factory);
                    foreach (var (metodo, ruta, json) in pruebas)
                    {
                        using var response = await Enviar(client, metodo, ruta, json);
                        if (response.IsSuccessStatusCode)
                        {
                            exitos.Add(response.StatusCode);
                        }
                        else
                        {
                            errores.Add((response.StatusCode, await response.Content.ReadAsStringAsync()));
                        }
                    }
                }
            }

            await Probar(
                Crear(settings: QueryLeakDetector.VerboseSettings, transcript: "Cliente: " + _datosPersonales),
                (HttpMethod.Post, turnos, turno),
                (HttpMethod.Post, resumen, _conversationBody),
                (HttpMethod.Post, borrador, _conversationBody),
                (HttpMethod.Put, _bitacoraRoute, bitacora),
                (HttpMethod.Get, _bitacoraRoute, null),
                (HttpMethod.Post, turnos, "{\"mensaje\":\"" + _datosPersonales),
                (HttpMethod.Post, turnos, $$"""{"mensaje":"{{_datosPersonales}}{{new string('x', 1001)}}"}"""),
                (HttpMethod.Post, turnos, $$"""{"mensaje":"{{_datosPersonales}}","contexto":"{{new string('x', 9000)}}"}"""),
                (HttpMethod.Post, resumen, idInvalido),
                (HttpMethod.Post, borrador, idInvalido),
                (HttpMethod.Get, rango + "?oficio=" + Uri.EscapeDataString(_datosPersonales) + "&tipoTrabajo=reparacion", null),
                (HttpMethod.Put, _bitacoraRoute, $$"""{"sabe":["{{_datosPersonales}}\u0001"],"porConfirmar":["b"],"queLlevar":["c"]}"""));

            // Un dato metido en la ruta se prueba con el nivel de producción: en Debug el enrutador de ASP.NET escribe la ruta tal como llega.
            await Probar(
                Crear(settings: new Dictionary<string, string?> { ["Serilog:MinimumLevel:Default"] = "Information" }),
                (HttpMethod.Get, "/api/v1/asistente/bitacora/" + Uri.EscapeDataString(_datosPersonales), null));

            await Probar(Crear(realAi: true, settings: QueryLeakDetector.VerboseSettings), (HttpMethod.Post, turnos, turno));
        });

        exitos.Should().Equal(HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.OK, HttpStatusCode.Created, HttpStatusCode.OK);
        errores.Select(e => e.Estado).Should().Equal(
            HttpStatusCode.BadRequest,
            HttpStatusCode.UnprocessableEntity,
            HttpStatusCode.RequestEntityTooLarge,
            HttpStatusCode.UnprocessableEntity,
            HttpStatusCode.UnprocessableEntity,
            HttpStatusCode.UnprocessableEntity,
            HttpStatusCode.UnprocessableEntity,
            HttpStatusCode.UnprocessableEntity,
            HttpStatusCode.ServiceUnavailable);

        // Sin esto la comprobación de ausencia pasaría con una captura vacía: cada petición tiene que haber dejado su registro.
        var peticiones = RegistrosDePeticion(registros);
        peticiones.Should().HaveCount(exitos.Count + errores.Count);
        peticiones.Should().Contain(("POST", turnos, 200))
            .And.Contain(("POST", resumen, 200))
            .And.Contain(("POST", borrador, 200))
            .And.Contain(("PUT", "/api/v1/asistente/bitacora/{solicitudId}", 201))
            .And.Contain(("GET", "/api/v1/asistente/bitacora/{solicitudId}", 200))
            .And.Contain(("GET", rango, 422))
            .And.Contain(("POST", turnos, 503));

        foreach (var rastro in _rastros)
        {
            registros.Should().NotContainEquivalentOf(rastro, "los registros no llevan datos personales (CA-37)");
            foreach (var (estado, cuerpo) in errores)
            {
                cuerpo.Should().NotContainEquivalentOf(rastro, "la respuesta de error {0} no repite datos personales (CA-37)", (int)estado);
            }
        }
    }

    /// <summary>Método, plantilla de ruta y estado de cada registro de petición (<c>UseSerilogRequestLogging</c>) que salió por la consola.</summary>
    private static List<(string Metodo, string Ruta, int Estado)> RegistrosDePeticion(string salida)
    {
        var peticiones = new List<(string, string, int)>();
        foreach (var linea in salida.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Where(l => l is ['{', ..]))
        {
            using var json = JsonDocument.Parse(linea);
            var evento = json.RootElement;
            if (evento.TryGetProperty("SourceContext", out var origen) && origen.GetString() == "Serilog.AspNetCore.RequestLoggingMiddleware")
            {
                peticiones.Add((evento.GetProperty("RequestMethod").GetString()!, evento.GetProperty("RequestPath").GetString()!, evento.GetProperty("StatusCode").GetInt32()));
            }
        }

        return peticiones;
    }

    [Fact]
    public async Task Cuerpo_Excesivo_413_Y_Limite_429_Con_Retry_After_CA_052_38()
    {
        using var factory = Crear();
        using var client = Autenticado(factory);

        using var large = await Enviar(client, HttpMethod.Post, "/api/v1/asistente/conversaciones", $$"""{"mensaje":"a","contexto":"{{new string('x', 9000)}}"}""");
        large.StatusCode.Should().Be(HttpStatusCode.RequestEntityTooLarge);

        HttpResponseMessage? last = null;
        for (var i = 0; i < 12; i++)
        {
            last?.Dispose();
            last = await Enviar(client, HttpMethod.Post, "/api/v1/asistente/resumen-chat", _conversationBody);
        }

        using (last)
        {
            last!.StatusCode.Should().Be(HttpStatusCode.TooManyRequests);
            last.Headers.RetryAfter.Should().NotBeNull();
        }
    }
}

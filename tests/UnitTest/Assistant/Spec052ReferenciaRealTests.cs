using AwesomeAssertions;
using Knock.Market.Api.Modules.Assistant;
using Knock.Market.Api.Modules.Assistant.Dtos;
using Knock.Market.Api.Modules.Assistant.Services;
using Knock.Market.Api.Modules.Requests;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Knock.UnitTest.Assistant;

/// <summary>Spec 052, R-09 y R-20: el puerto real de la referencia de mercado usa el contrato público de Requests (spec 048), solo con el asistente encendido.</summary>
public sealed class Spec052ReferenciaRealTests
{
    private sealed class FakeRequestsApi : IRequestsApi
    {
        public (string Origen, int P25, int P75, int Muestras)? Range { get; set; }

        public long PriceReferenceVersion { get; set; }

        public List<(string Oficio, string? Tipo)> Asked { get; } = [];

        public string ModuleName => "Requests";

        public Task<(string Origen, int P25, int P75, int Muestras)?> GetPriceRangeAsync(string oficio, string? tipoTrabajo, CancellationToken cancellationToken)
        {
            Asked.Add((oficio, tipoTrabajo));
            return Task.FromResult(Range);
        }

        public bool CanArrive(string state, string modality, string day, bool blocked, bool codeUsed, DateTime? expiresAtUtc, DateTime nowUtc) => false;

        public Task<(bool Participates, DateTime? ClosedAtUtc)> GetTechnicianAccessAsync(string solicitudId, string userId, CancellationToken cancellationToken) => Task.FromResult((false, (DateTime?)null));

        public Task<IReadOnlyDictionary<string, DateTime>> GetClosedAtAsync(IReadOnlyCollection<string> solicitudIds, CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyDictionary<string, DateTime>>(new Dictionary<string, DateTime>());

        public Task<IReadOnlySet<string>> BlockedWithAsync(string person, IEnumerable<string> others, CancellationToken cancellationToken) => Task.FromResult<IReadOnlySet<string>>(new HashSet<string>());
    }

    private static AsistenteReferenciaReal Port(IRequestsApi? api)
    {
        var services = new ServiceCollection();
        if (api is not null)
        {
            services.AddScoped(_ => api);
        }

        return new AsistenteReferenciaReal(services.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>());
    }

    private static Type? Registered<TPort>(bool enabled)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Asistente:Habilitado"] = enabled ? "true" : "false" }).Build();
        return new ServiceCollection().AddAssistantModule(configuration).Last(d => d.ServiceType == typeof(TPort)).ImplementationType;
    }

    [Fact]
    public async Task Rango_Es_El_Percentil_25_Al_75_De_La_Referencia_048_CA_052_33()
    {
        var api = new FakeRequestsApi { Range = ("categoria", 375, 925, 12) };

        var range = await Port(api).GetRangeAsync("Plo", "Fijo", CancellationToken.None);

        range.Should().Be(new PriceRange(375, 925, 12, "categoria"));
        api.Asked.Should().ContainSingle().Which.Should().Be(("plo", "fijo"));
    }

    [Fact]
    public async Task Sin_Cotizaciones_Suficientes_O_Sin_Contrato_No_Inventa_Un_Rango_CA_052_33()
    {
        (await Port(new FakeRequestsApi()).GetRangeAsync("plo", "fijo", CancellationToken.None)).Should().BeNull();
        (await Port(null).GetRangeAsync("plo", "fijo", CancellationToken.None)).Should().BeNull();
        (await Port(null).GetVersionAsync(CancellationToken.None)).Should().Be(0);
    }

    [Fact]
    public async Task Aceptar_Una_Cotizacion_Invalida_La_Cache_Del_Rango_CA_052_17()
    {
        var api = new FakeRequestsApi { Range = ("mercado", 100, 200, 10) };
        using var cache = new MemoryCache(new MemoryCacheOptions());
        var service = new RangoPrecioService(new FakeCuentas(), Port(api), cache);

        await service.GetAsync("sub-t", "plo", "fijo", default);
        await service.GetAsync("sub-t", "plo", "fijo", default);
        api.Asked.Should().ContainSingle();

        api.PriceReferenceVersion = 1;
        api.Range = ("mercado", 150, 250, 11);
        var after = await service.GetAsync("sub-t", "plo", "fijo", default);

        after.Value.Should().Be(new RangoPrecioResponse(150, 250, 11, "mercado"));
        api.Asked.Should().HaveCount(2);
    }

    [Fact]
    public void La_Referencia_Real_Solo_Se_Registra_Con_El_Asistente_Encendido_CA_052_29_CA_052_13()
    {
        Registered<IReferenciaMercado>(enabled: true).Should().Be<AsistenteReferenciaReal>();
        Registered<IReferenciaMercado>(enabled: false).Should().Be<UnavailableReferenciaMercado>();
    }

    [Fact]
    public void La_Conversacion_Sigue_Cerrada_Hasta_Que_Una_Spec_Defina_La_Ruta_Interna_CA_052_29()
    {
        Registered<IConversacionesAsistente>(enabled: true).Should().Be<UnavailableConversaciones>();
    }
}

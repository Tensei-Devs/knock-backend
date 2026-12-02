using AwesomeAssertions;
using Knock.Identity.Api.Modules.Usuarios.Data;
using Knock.Identity.Api.Modules.Usuarios.Domain;
using Knock.Identity.Api.Modules.Usuarios.Services;
using Xunit;

namespace Knock.UnitTest.Identity;

/// <summary>Spec 046 (R-39): al registrarse como técnico, Mercado avisa y Identidad marca <c>usuarios.esTecnico</c>. Con dobles de MongoDB y Redis; solo datos ficticios.</summary>
public sealed class Spec046MarcaDeTecnicoTests
{
    private const string _sub = "0f8e7d6c-5b4a-8392-a1b0-c9d8e7f6a5b4";

    private static TechnicianRegisteredEventBody Body(string? id = "TecnicoRegistrado:abc", string? type = "TecnicoRegistrado", string? user = _sub) => new(id, type, user);

    [Fact]
    public void Cuerpo_Valido_No_Tiene_Errores_CA_046_79() =>
        new TechnicianRegisteredEventBodyValidator().Validate(Body()).Errors.Should().BeEmpty();

    [Theory]
    [InlineData(null, "TecnicoRegistrado", _sub, "EventoId")]
    [InlineData("TecnicoRegistrado:abc", "OtroTipo", _sub, "Tipo")]
    [InlineData("TecnicoRegistrado:abc", "TecnicoRegistrado", "no-es-un-sub", "UsuarioId")]
    [InlineData("TecnicoRegistrado:abc", "TecnicoRegistrado", null, "UsuarioId")]
    public void Cuerpo_Mal_Formado_Se_Rechaza_Sin_Repetir_El_Valor_CA_046_79(string? id, string? type, string? user, string field)
    {
        var errors = new TechnicianRegisteredEventBodyValidator().Validate(Body(id, type, user)).Errors;

        errors.Should().ContainSingle().Which.PropertyName.Should().Be(field);
        errors.Single().ErrorMessage.Should().Be(TechnicianRegisteredEventBodyValidator.FormatReason);
    }

    [Fact]
    public void Un_Campo_De_Mas_Se_Rechaza_CA_046_79()
    {
        var body = Body() with { Extra = new Dictionary<string, System.Text.Json.JsonElement> { ["telefono"] = default } };

        new TechnicianRegisteredEventBodyValidator().Validate(body).Errors.Should().ContainSingle().Which.PropertyName.Should().Be("Extra");
    }

    [Fact]
    public async Task Consumir_Marca_La_Cuenta_Y_Borra_Su_Perfil_De_La_Cache_CA_046_79()
    {
        var store = new FakeStore();
        var cache = new FakeCache();

        await new TechnicianRegisteredConsumer(store, new ProfileCacheInvalidator(cache), new FixedClock()).ConsumeAsync(Body(), CancellationToken.None);

        store.Marked.Should().Equal(_sub);
        cache.Removed.Should().Equal(_sub);
    }

    [Fact]
    public async Task Un_Aviso_Repetido_No_Falla_Y_Una_Cache_Caida_Tampoco_CA_046_79()
    {
        var store = new FakeStore();
        var consumer = new TechnicianRegisteredConsumer(store, new ProfileCacheInvalidator(new FakeCache { Fails = true }), new FixedClock());

        await consumer.ConsumeAsync(Body(), CancellationToken.None);
        await consumer.ConsumeAsync(Body(), CancellationToken.None);

        store.Marked.Should().Equal(_sub, _sub);
    }

    [Fact]
    public async Task Consumir_TecnicoEliminado_Deja_La_Cuenta_Sin_Marca_Y_Sin_Tocar_Sesiones_CA_046_E02()
    {
        var store = new FakeStore();
        var cache = new FakeCache();
        var body = new TechnicianDeletedEventBody("TecnicoEliminado:abc", "TecnicoEliminado", _sub);

        (await new TechnicianDeletedEventBodyValidator().ValidateAsync(body)).Errors.Should().BeEmpty();
        await new TechnicianDeletedConsumer(store, new ProfileCacheInvalidator(cache), new FixedClock()).ConsumeAsync(body, CancellationToken.None);

        store.Unmarked.Should().Equal(_sub);
        store.Marked.Should().BeEmpty();
        cache.Removed.Should().Equal(_sub);
    }

    [Fact]
    public void QuienSoloEliminaSuPerfilDeTecnico_NuncaTocaFirebase_CA_039_E10()
    {
        var dependencies = typeof(TechnicianDeletedConsumer).GetConstructors().Single().GetParameters().Select(p => p.ParameterType.Name);

        dependencies.Should().NotContain(name => name.Contains("Firebase", StringComparison.Ordinal), "dejar de ser técnico conserva el usuario de Firebase y el acceso como cliente (spec 046, PRO-D01)");
    }

    [Theory]
    [InlineData("TecnicoEliminado:abc", "TecnicoRegistrado", _sub)]
    [InlineData("TecnicoEliminado:abc", "TecnicoEliminado", "no-es-un-sub")]
    [InlineData(null, "TecnicoEliminado", _sub)]
    public void TecnicoEliminado_Mal_Formado_Se_Rechaza_Sin_Repetir_El_Valor_CA_046_E02(string? id, string type, string user)
    {
        new TechnicianDeletedEventBodyValidator().Validate(new TechnicianDeletedEventBody(id, type, user)).Errors
            .Should().OnlyContain(e => e.ErrorMessage == TechnicianDeletedEventBodyValidator.FormatReason);
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 11, 30, 18, 0, 0, TimeSpan.Zero);
    }

    private sealed class FakeStore : ITechnicianMarkStore
    {
        public List<string> Marked { get; } = [];

        public Task MarkTechnicianAsync(string sub, DateTime now, CancellationToken cancellationToken)
        {
            Marked.Add(sub);
            return Task.CompletedTask;
        }

        public List<string> Unmarked { get; } = [];

        public Task UnmarkTechnicianAsync(string sub, DateTime now, CancellationToken cancellationToken)
        {
            Unmarked.Add(sub);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeCache : IProfileCache
    {
        public bool Fails { get; set; }

        public List<string> Removed { get; } = [];

        public Task<UserProfile?> GetAsync(string sub, CancellationToken cancellationToken) => Task.FromResult<UserProfile?>(null);

        public Task SetAsync(UserProfile profile, CancellationToken cancellationToken) => Task.CompletedTask;

        public Task RemoveAsync(string sub, CancellationToken cancellationToken)
        {
            if (Fails) throw new TimeoutException();
            Removed.Add(sub);
            return Task.CompletedTask;
        }
    }
}

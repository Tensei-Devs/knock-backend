// jscpd:ignore-start -- EXC-015
using Knock.Identity.Api.Hosting.Procesos;
using Knock.Identity.Api.Modules.Account;
using Knock.Identity.Api.Modules.Addresses;
using Knock.Identity.Api.Modules.HomeAndCar;
using Knock.Identity.Api.Modules.Moderation;
using Knock.Identity.Api.Modules.Panel;
using Knock.Identity.Api.Modules.Safety;
using Knock.Identity.Api.Modules.Sesiones;
using Knock.Identity.Api.Modules.Trust;
using Knock.Identity.Api.Modules.Usuarios;

namespace Knock.Identity.Api.Hosting;

internal static class ModulesExtensions
{
    /// <summary>Registra los módulos del servicio de Identidad.</summary>
    public static IServiceCollection AddKnockModules(this IServiceCollection services, IConfiguration configuration) => services.AddIdentityTextModeration(configuration).AddSesionesModule().AddUsuariosModule().AddSafetyModule().AddAccountModule().AddAddressesModule().AddHomeAndCarModule().AddPanelModule().AddTrustModule().AddModerationModule().AddProcesosDeFondo();
}
// jscpd:ignore-end

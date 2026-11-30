// El código de moderación se compila en Mercado y en Mensajería (spec 031): un solo lugar elige el espacio de nombres de sus almacenes.
#if KNOCK_MESSAGING
global using Knock.Messaging.Api.Modules.Moderation.Data;
#else
global using Knock.Market.Api.Modules.Moderation.Data;
#endif

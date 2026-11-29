# Mantenibilidad rápida según SonarCloud (KNOCK-297)

## Qué cambió
En `src/`: se quitan los valores por omisión redundantes del versionado (AV0011, AV0017), `AddAuthorizationBuilder` en el gateway y Mensajería (ASP0025) y una colección vacía en `ChoiceStore` (IDE0028). En `tests/`: arreglos automáticos de `dotnet format --severity info` (IDE0007 y IDE0028), sin las propuestas que usan `[with(...)]`.

## Por qué
SonarCloud importa estas sugerencias de Roslyn; ninguna cambia el comportamiento.

## A evitar
No aceptar sin revisar las conversiones a `[with(comparador)]`: son sintaxis nueva y menos legible. ASP0015 no tiene arreglo automático y se deja.

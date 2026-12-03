# KNOCK-288 · Firma de las imágenes publicadas y verificación al desplegar

## Qué cambió

- `ci-deploy` firma cada imagen publicada sin llave (cosign con el OIDC de GitHub), por digest, y atesta la SBOM CycloneDX de esa misma imagen.
- `deploy` verifica la firma de las imágenes que va a actualizar; `redeploy` verifica las cuatro. Para volver a una imagen anterior a la firma se define `PERMITIR_REVERSION_SIN_FIRMA=true` y se quita después.
- Autorizado por José Julián Hernández Hernández el 2026-12-02.

## Por qué

- La SBOM del CI no era la de la imagen publicada y nada comprobaba el origen de lo que se desplegaba.

## A evitar

- Dar el control por cumplido sin una corrida real de `ci-deploy` con firma, atestación y verificación en verde.
- Container Apps no verifica firmas: un despliegue hecho fuera del flujo no pasa por esta comprobación.

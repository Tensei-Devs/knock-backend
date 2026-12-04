variable "subscription_id" {
  type = string
}

variable "use_oidc" {
  type    = bool
  default = false
}

variable "environment" {
  type    = string
  default = "dev"
}

variable "location" {
  type    = string
  default = "westus"
}

variable "resource_group_name" {
  type = string
}

variable "image_tag" {
  description = "Etiqueta de las imágenes en el ACR (la publica el pipeline, spec 007). Usa el SHA del commit, no `latest`."
  type        = string
}

variable "panel_origin" {
  description = "Origen exacto del panel interno para CORS (spec 033, R-27): `https://host[:puerto]` sin ruta ni barra final. Vacío = ningún origen permitido. No es un secreto."
  type        = string
  default     = ""
}

variable "replicas" {
  description = <<-EOT
    Réplicas por servicio (ADR-006, spec 006 R-01 y R-06). Por defecto una réplica por servicio, sin autoescalado, para cuidar
    el costo (R-06). Para la ventana de evaluación (25-nov al 5-dic de 2026) se suben a min = max = 2 con el tfvars de ese
    entorno o con `-var 'replicas={gateway={min=2,max=2},identity={min=2,max=2},messaging={min=2,max=2},market={min=2,max=2}}'`.
    Redis siempre 1 (se fija en main.tf).
  EOT
  type = map(object({
    min = number
    max = number
  }))
  default = {
    gateway   = { min = 1, max = 1 }
    identity  = { min = 1, max = 1 }
    messaging = { min = 1, max = 1 }
    market    = { min = 1, max = 1 }
  }

  validation {
    condition     = alltrue([for k, v in var.replicas : v.min >= 0 && v.max >= v.min && v.max <= 10])
    error_message = "Cada servicio necesita 0 <= min <= max <= 10."
  }
}

variable "redis_image" {
  description = "Imagen de Redis (spec 003, R-07): una réplica, sin persistencia. 7.2 es la última con licencia BSD-3; no subir a 7.4 o posterior (RSAL/SSPL)."
  type        = string
  default     = "docker.io/library/redis:7.2-alpine@sha256:2c933526722b4126a61d5c170f766dc159adf97682f0b1cbbc27b1666ba96d84"
}

variable "container_apps_ingress_cidr" {
  description = <<-EOT
    Red desde la que se conecta el proxy de entrada de Container Apps (espacio compartido RFC 6598). Sin ella los servicios
    no leen `X-Forwarded-For` y todos los clientes comparten el cubo del límite por IP (spec 035, enmienda del 2026-12-04).
  EOT
  type        = string
  default     = "100.100.0.0/16"

  validation {
    condition     = can(cidrnetmask(var.container_apps_ingress_cidr)) && can(regex("^100\\.(6[4-9]|[7-9][0-9]|1[01][0-9]|12[0-7])\\.", var.container_apps_ingress_cidr)) && try(tonumber(split("/", var.container_apps_ingress_cidr)[1]) >= 16, false)
    error_message = "container_apps_ingress_cidr debe estar en 100.64.0.0/10 con prefijo /16 o más estrecho (spec 035, R-10)."
  }
}

variable "container_apps_subnet_cidr" {
  description = <<-EOT
    Subred del entorno de Container Apps (la misma que `container_apps_subnet_cidr` del módulo compartido). Los servicios
    la declaran como red de confianza para leer `X-Forwarded-For`: sin ella, todos los clientes llegarían con la IP del
    ingreso y compartirían un solo cubo del límite de peticiones por IP. Nunca pongas 0.0.0.0/0: permitiría suplantar la IP.
  EOT
  type        = string
  default     = "10.20.0.0/23"

  validation {
    condition     = can(cidrnetmask(var.container_apps_subnet_cidr)) && can(regex("^(10\\.|172\\.(1[6-9]|2[0-9]|3[01])\\.|192\\.168\\.)", var.container_apps_subnet_cidr)) && try(tonumber(split("/", var.container_apps_subnet_cidr)[1]) >= 16, false)
    error_message = "container_apps_subnet_cidr debe ser una red IPv4 privada (10/8, 172.16/12 o 192.168/16) con prefijo /16 o más estrecho (spec 035, R-10)."
  }
}

variable "aspnetcore_environment" {
  description = <<-EOT
    Entorno de ASP.NET de los cuatro servicios. Los Dockerfile fijan `Production` y ese es el valor por omisión (evaluación y producción).
    Solo el tfvars de dev lo pone en `Development` (decisión de José, camino A de moderación: con `Development` el chat puede operar sin moderación
    y las llaves que faltan se generan al azar). Aun así, `Errores__ExponerDetalle=false` se manda siempre para que ninguna respuesta lleve mensajes ni trazas de excepciones.
  EOT
  type        = string
  default     = "Production"

  validation {
    condition     = contains(["Production", "Development"], var.aspnetcore_environment)
    error_message = "aspnetcore_environment solo puede ser Production o Development."
  }
}

variable "resources" {
  description = <<-EOT
    CPU (vCPU) y memoria por servicio. El crédito de Azure es limitado y el gasto es sobre todo Container Apps, así que el valor por omisión es el mínimo
    razonable: 0.25 vCPU y 0.5 GiB por servicio. Súbelos solo si un servicio se queda sin memoria. Combinaciones válidas de Container Apps: 0.25 vCPU con 0.5Gi, 0.5 con 1Gi, 0.75 con 1.5Gi, 1 con 2Gi.
  EOT
  type = map(object({
    cpu    = number
    memory = string
  }))
  default = {
    gateway   = { cpu = 0.25, memory = "0.5Gi" }
    identity  = { cpu = 0.25, memory = "0.5Gi" }
    messaging = { cpu = 0.25, memory = "0.5Gi" }
    market    = { cpu = 0.25, memory = "0.5Gi" }
  }
}

variable "seed_demo" {
  description = "Enciende la carga de datos de demostración (`Seed:Demo`) en Identity y Market. Apagado por omisión: solo se enciende si el humo de dev lo necesita (ver deploy/README.md)."
  type        = bool
  default     = false
}

variable "enable_curp_keyvault" {
  description = "Enciende la verificación real de CURP con Key Vault (`Verificacion:KeyVault:Habilitado`, spec 025 R-11) y da a Identidad el rol sobre la llave `curp-kek`. Apagado por omisión: Identidad falla cerrado (503) al guardar verificaciones."
  type        = bool
  default     = false
}

variable "curp_kek_version" {
  description = "Versión de la llave `curp-kek` (32 caracteres hexadecimales) con la que se envuelve lo nuevo. Solo se lee con `enable_curp_keyvault = true`."
  type        = string
  default     = ""

  validation {
    condition     = var.curp_kek_version == "" || can(regex("^[0-9a-f]{32}$", var.curp_kek_version))
    error_message = "curp_kek_version debe ser los 32 caracteres hexadecimales de la versión de la llave."
  }
}

variable "enable_export_storage" {
  description = "Enciende la descarga de datos propios (`Exportaciones:Blob:Habilitado`, spec 039 R-22): Identidad guarda el ZIP en el contenedor privado `exportaciones` y firma el enlace de 24 horas. Apagado por omisión: la exportación no se completa."
  type        = bool
  default     = false
}

variable "enable_oleadas" {
  description = "Enciende el reparto por oleadas de solicitudes (`Oleadas:Habilitado`, spec 028) en Market. Sin esto no corre."
  type        = bool
  default     = true
}

variable "enable_push" {
  description = "Enciende el envío de avisos push por FCM en Mensajería (`Notificaciones:PushHabilitado`, spec 037). Requiere el secreto `fcm-service-account` en Key Vault. Apagado por omisión."
  type        = bool
  default     = false
}

variable "enable_firebase_user_deletion" {
  description = "Enciende el borrado del usuario en Firebase Authentication al eliminar una cuenta (spec 039, FIR-04): entrega a Identidad el secreto `fcm-service-account` (el mismo de Mensajería) como `Firebase__ServiceAccount` y su permiso de lectura. Requiere que esa cuenta de servicio tenga el rol «Firebase Authentication Admin». Apagado por omisión: la eliminación completa responde 503 `firebase_unavailable` antes de borrar nada."
  type        = bool
  default     = false
}

variable "enable_verification_storage" {
  description = "Enciende el almacenamiento de las fotos de verificación (`Verificacion:Blob:Habilitado`, spec 025 R-08 y ADR-007) y da a Identidad `Storage Blob Data Contributor` solo sobre `verificaciones-cuarentena` y `verificaciones`. Requiere esos contenedores aplicados en `deploy/infra`. Apagado por omisión: Identidad falla cerrado (503)."
  type        = bool
  default     = false
}

variable "enable_content_safety" {
  description = "Enciende la moderación con Content Safety en Market y Mensajería (`Moderacion:Habilitado`, spec 031): da el endpoint del recurso y el rol `Cognitive Services User`. Debe valer lo mismo que `enable_content_safety` de `deploy/infra` (que crea el recurso). Apagado por omisión."
  type        = bool
  default     = false
}

variable "enable_azure_vision" {
  description = "Enciende la sugerencia de oficio con la foto en Market (`SugerenciaOficio:Habilitado`, spec 067): da el endpoint del recurso y el rol `Cognitive Services User`. Debe valer lo mismo que `enable_azure_vision` de `deploy/infra` (que crea el recurso F0). Apagado por omisión."
  type        = bool
  default     = false
}

variable "enable_azure_openai" {
  description = "Enciende el asistente con Azure OpenAI en Market (`Asistente:Habilitado`, spec 024): da el endpoint y el despliegue de la cuenta y el rol `Cognitive Services OpenAI User`. Debe valer lo mismo que `enable_azure_openai` de `deploy/infra` (que crea la cuenta; cuesta por token). Apagado por omisión."
  type        = bool
  default     = false
}

variable "enable_app_check_observe" {
  description = "Enciende la observación de Firebase App Check en la puerta de entrada (`AppCheck:Modo=observe`, spec 065 R-12): solo cuenta, nunca rechaza (salvo con `enforce_app_check`). Apagado por omisión: no se define la variable y rige `off`."
  type        = bool
  default     = false
}

variable "enforce_app_check" {
  description = "Exige el token de App Check en las rutas de la app (`AppCheck:Modo=enforce`, spec 065 R-14): sin token válido responde 403. Requiere `enable_app_check_observe`. No encender sin comprobar antes la compatibilidad de la app publicada y de la web."
  type        = bool
  default     = false

  validation {
    condition     = !var.enforce_app_check || var.enable_app_check_observe
    error_message = "enforce_app_check requiere enable_app_check_observe."
  }
}

variable "app_check_project_number" {
  description = "Número del proyecto de Firebase (solo dígitos) para `AppCheck:NumeroDeProyecto`. Identificador público, no secreto. Obligatorio con `enable_app_check_observe = true`."
  type        = string
  default     = ""

  validation {
    condition     = var.app_check_project_number == "" ? !var.enable_app_check_observe : can(regex("^[0-9]+$", var.app_check_project_number))
    error_message = "app_check_project_number son solo dígitos y es obligatorio con enable_app_check_observe."
  }
}

variable "app_check_allowed_app_ids" {
  description = "Identificadores de las apps de Firebase admitidas (`AppCheck:AppsPermitidas`). Públicos, no secretos. Al menos uno con `enable_app_check_observe = true`."
  type        = list(string)
  default     = []

  validation {
    condition     = alltrue([for id in var.app_check_allowed_app_ids : trimspace(id) != ""]) && (!var.enable_app_check_observe || length(var.app_check_allowed_app_ids) > 0)
    error_message = "app_check_allowed_app_ids no admite valores vacíos y necesita al menos uno con enable_app_check_observe."
  }
}

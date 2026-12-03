# Entorno de desarrollo (crédito de Azure limitado: el gasto es sobre todo Container Apps).
# Una réplica fija por servicio (mínimo y máximo 1): con escala a cero el primer pedido fallaba al arrancar (recorrido del 30-nov).
# Redis siempre 1 (se fija en main.tf).
replicas = {
  gateway   = { min = 1, max = 1 }
  identity  = { min = 1, max = 1 }
  messaging = { min = 1, max = 1 }
  market    = { min = 1, max = 1 }
}

# CPU y memoria mínimas por servicio (0.25 vCPU y 0.5 GiB); súbelas solo si un servicio se queda sin memoria.
resources = {
  gateway   = { cpu = 0.25, memory = "0.5Gi" }
  identity  = { cpu = 0.25, memory = "0.5Gi" }
  messaging = { cpu = 0.25, memory = "0.5Gi" }
  market    = { cpu = 0.25, memory = "0.5Gi" }
}

# Camino A de moderación (decisión de José): solo el entorno de dev corre como Development. Evaluación y producción siguen en Production.
# Las llaves explícitas (Jwt, búsqueda, panel) vienen de Key Vault y ganan sobre las generadas al azar; ver deploy/README.md, «Entorno de dev».
aspnetcore_environment = "Development"

# Datos de demostración apagados: solo se encienden si el humo de dev los necesita.
seed_demo = false

# Funciones encendidas en dev (configuración viva, KNOCK-296). Con este archivo un plan no apaga nada.
enable_content_safety       = true
enable_azure_openai         = true
enable_azure_vision         = true
enable_push                 = true
enable_verification_storage = true
enable_export_storage       = true
enable_curp_keyvault        = true
curp_kek_version            = "949eccb8002b446a8d096aca9fe8af76"

# Borrado del usuario de Firebase al eliminar una cuenta (spec 039, FIR-04): ya aplicado en dev; sin esta línea un plan quitaría el secreto.
enable_firebase_user_deletion = true

# App Check en observación (solo cuenta, nunca rechaza). Identificadores públicos de Firebase, no secretos.
enable_app_check_observe  = true
app_check_project_number  = "242022366694"
app_check_allowed_app_ids = ["1:242022366694:android:1aa48cc4a3698c5aeaea27"]

# Origen del panel interno para CORS (spec 033, R-27). No es secreto.
panel_origin = "https://knock-frontend-panel-production.up.railway.app"

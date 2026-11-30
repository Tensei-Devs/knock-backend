# Spec 039, R-22 y CA-35: el interruptor del almacenamiento de exportaciones nace apagado; encendido, Identidad recibe la dirección de la cuenta privada. Los roles ya existen sobre `exportaciones`.
#   terraform -chdir=deploy/apps init -backend=false
#   terraform -chdir=deploy/apps test -filter=tests/exports.tftest.hcl
# No usa tfvars ni credenciales: el proveedor es simulado.

variables {
  resource_group_name = "rg-prueba"
  subscription_id     = "00000000-0000-0000-0000-000000000000"
  image_tag           = "prueba"
}

mock_provider "azurerm" {}

override_data {
  target = data.terraform_remote_state.infra
  values = {
    outputs = {
      application_insights_connection_string = "InstrumentationKey=00000000-0000-0000-0000-000000000000"
      container_app_environment_id           = "/subscriptions/0/resourceGroups/rg-prueba/providers/Microsoft.App/managedEnvironments/cae"
      content_safety_endpoint                = "https://cs.example.invalid/"
      content_safety_id                      = "/subscriptions/0/resourceGroups/rg-prueba/providers/Microsoft.CognitiveServices/accounts/cs"
      exports_container_id                   = "/subscriptions/0/resourceGroups/rg-prueba/providers/Microsoft.Storage/storageAccounts/st/blobServices/default/containers/exportaciones"
      key_vault_id                           = "/subscriptions/0/resourceGroups/rg-prueba/providers/Microsoft.KeyVault/vaults/kv"
      key_vault_uri                          = "https://kv.vault.azure.net/"
      media_files_container_id               = "/subscriptions/0/resourceGroups/rg-prueba/providers/Microsoft.Storage/storageAccounts/st/blobServices/default/containers/archivos"
      media_quarantine_container_id          = "/subscriptions/0/resourceGroups/rg-prueba/providers/Microsoft.Storage/storageAccounts/st/blobServices/default/containers/cuarentena"
      public_images_account_id               = "/subscriptions/0/resourceGroups/rg-prueba/providers/Microsoft.Storage/storageAccounts/stpub"
      public_images_base_url                 = "https://stpub.blob.core.windows.net/imagenes-publicas"
      public_images_container_id             = "/subscriptions/0/resourceGroups/rg-prueba/providers/Microsoft.Storage/storageAccounts/stpub/blobServices/default/containers/imagenes-publicas"
      quarantine_container_id                = "/subscriptions/0/resourceGroups/rg-prueba/providers/Microsoft.Storage/storageAccounts/stpub/blobServices/default/containers/imagenes-cuarentena"
      registry_id                            = "/subscriptions/0/resourceGroups/rg-prueba/providers/Microsoft.ContainerRegistry/registries/acr"
      registry_login_server                  = "acr.azurecr.io"
      storage_account_blob_endpoint          = "https://st.blob.core.windows.net/"
      storage_account_id                     = "/subscriptions/0/resourceGroups/rg-prueba/providers/Microsoft.Storage/storageAccounts/st"
    }
  }
}

run "apagado_no_configura_las_exportaciones_CA_039_35" {
  command = plan

  assert {
    condition     = var.enable_export_storage == false && length([for k, v in local.services.identity.env : k if startswith(k, "Exportaciones__")]) == 0
    error_message = "Con el interruptor apagado Identidad no recibe ninguna variable de exportaciones."
  }
}

run "encendido_apunta_identidad_a_la_cuenta_privada_CA_039_35" {
  command = plan

  variables {
    enable_export_storage = true
  }

  assert {
    condition     = local.services.identity.env["Exportaciones__Blob__Habilitado"] == "true" && local.services.identity.env["Exportaciones__Blob__CuentaUrl"] == "https://st.blob.core.windows.net"
    error_message = "Con el interruptor encendido Identidad recibe Habilitado y la dirección de la cuenta privada."
  }

  assert {
    condition     = length([for s in ["gateway", "messaging", "market"] : s if length([for k, v in local.services[s].env : k if startswith(k, "Exportaciones__")]) > 0]) == 0
    error_message = "Solo Identidad usa el contenedor de exportaciones."
  }

  assert {
    condition     = azurerm_role_assignment.identity_exports.role_definition_name == "Storage Blob Data Contributor" && azurerm_role_assignment.identity_exports.scope == local.infra.exports_container_id && azurerm_role_assignment.identity_exports_delegator.role_definition_name == "Storage Blob Delegator"
    error_message = "Identidad escribe solo en `exportaciones` y firma con delegación de usuario (R-22)."
  }
}

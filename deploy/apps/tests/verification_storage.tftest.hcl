# Spec 025, R-08 y T-04: el interruptor del almacenamiento de las fotos de verificación nace apagado; encendido, Identidad recibe la cuenta privada y el rol solo sobre sus dos contenedores.
#   terraform -chdir=deploy/apps init -backend=false
#   terraform -chdir=deploy/apps test -filter=tests/verification_storage.tftest.hcl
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
      verification_files_container_id        = "/subscriptions/0/resourceGroups/rg-prueba/providers/Microsoft.Storage/storageAccounts/st/blobServices/default/containers/verificaciones"
      verification_quarantine_container_id   = "/subscriptions/0/resourceGroups/rg-prueba/providers/Microsoft.Storage/storageAccounts/st/blobServices/default/containers/verificaciones-cuarentena"
      storage_account_id                     = "/subscriptions/0/resourceGroups/rg-prueba/providers/Microsoft.Storage/storageAccounts/st"
    }
  }
}

run "apagado_no_configura_las_fotos_de_verificacion" {
  command = plan

  assert {
    condition     = var.enable_verification_storage == false && length([for k, v in local.services.identity.env : k if startswith(k, "Verificacion__Blob__")]) == 0 && length(azurerm_role_assignment.identity_verification) == 0
    error_message = "Con el interruptor apagado Identidad no recibe variables ni roles de las fotos de verificación."
  }
}

run "encendido_da_a_identidad_la_cuenta_privada_y_los_dos_contenedores" {
  command = plan

  variables {
    enable_verification_storage = true
  }

  assert {
    condition     = local.services.identity.env["Verificacion__Blob__Habilitado"] == "true" && local.services.identity.env["Verificacion__Blob__CuentaUrl"] == "https://st.blob.core.windows.net"
    error_message = "Con el interruptor encendido Identidad recibe Habilitado y la dirección de la cuenta privada."
  }

  assert {
    condition     = length([for s in ["gateway", "messaging", "market"] : s if length([for k, v in local.services[s].env : k if startswith(k, "Verificacion__")]) > 0]) == 0
    error_message = "Solo Identidad usa las fotos de verificación."
  }

  assert {
    condition = length(azurerm_role_assignment.identity_verification) == 2 && alltrue([for r in azurerm_role_assignment.identity_verification : r.role_definition_name == "Storage Blob Data Contributor"]) && toset([for r in azurerm_role_assignment.identity_verification : r.scope]) == toset([
      local.infra.verification_quarantine_container_id,
      local.infra.verification_files_container_id,
    ])
    error_message = "Identidad escribe solo en los dos contenedores de verificación, nunca sobre la cuenta."
  }

  assert {
    condition     = azurerm_role_assignment.identity_exports_delegator.role_definition_name == "Storage Blob Delegator" && azurerm_role_assignment.identity_exports_delegator.scope == local.infra.storage_account_id
    error_message = "Los enlaces se firman con delegación de usuario en la cuenta privada."
  }
}

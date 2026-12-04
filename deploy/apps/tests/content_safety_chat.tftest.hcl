# Spec 031, R-02 y R-16: el interruptor de Content Safety nace apagado; encendido, Mensajería recibe el punto de conexión y el rol para su identidad.
#   terraform -chdir=deploy/apps init -backend=false
#   terraform -chdir=deploy/apps test -filter=tests/content_safety_chat.tftest.hcl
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

run "apagado_no_configura_la_moderacion_del_chat_CA_031_13" {
  command = plan

  assert {
    condition     = var.enable_content_safety == false && length(azurerm_role_assignment.messaging_content_safety) == 0 && length([for k, v in local.services.messaging.env : k if startswith(k, "Moderacion__")]) == 0
    error_message = "Con el interruptor apagado Mensajería no recibe moderación ni rol."
  }
}

run "encendido_configura_el_chat_CA_031_13" {
  command = plan

  variables {
    enable_content_safety = true
  }

  assert {
    condition     = local.services.messaging.env["Moderacion__Habilitado"] == "true" && local.services.messaging.env["Moderacion__ContentSafety__Endpoint"] == "https://cs.example.invalid/"
    error_message = "Con el interruptor encendido Mensajería recibe Habilitado y el punto de conexión."
  }

  assert {
    condition     = length(azurerm_role_assignment.messaging_content_safety) == 1 && azurerm_role_assignment.messaging_content_safety[0].role_definition_name == "Cognitive Services User"
    error_message = "Mensajería necesita el rol Cognitive Services User solo sobre el recurso."
  }
}

run "encendido_configura_los_reportes_de_identidad_CA_031_13" {
  command = plan

  variables {
    enable_content_safety = true
  }

  assert {
    condition     = local.services.identity.env["Moderacion__Habilitado"] == "true" && local.services.identity.env["Moderacion__ContentSafety__Endpoint"] == "https://cs.example.invalid/"
    error_message = "Con el interruptor encendido Identidad recibe Habilitado y el punto de conexión."
  }

  assert {
    condition     = length(azurerm_role_assignment.identity_content_safety) == 1 && azurerm_role_assignment.identity_content_safety[0].role_definition_name == "Cognitive Services User"
    error_message = "Identidad necesita el rol Cognitive Services User solo sobre el recurso."
  }
}

run "apagado_no_configura_identidad_CA_031_13" {
  command = plan

  assert {
    condition     = length(azurerm_role_assignment.identity_content_safety) == 0 && length([for k, v in local.services.identity.env : k if startswith(k, "Moderacion__")]) == 0
    error_message = "Con el interruptor apagado Identidad no recibe moderación ni rol."
  }
}

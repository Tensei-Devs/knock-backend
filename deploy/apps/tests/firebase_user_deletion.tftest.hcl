# Spec 039, FIR-04 y CA-E11: el borrado del usuario en Firebase Authentication nace apagado; encendido, Identidad recibe el secreto `fcm-service-account` (el mismo de Mensajería) como `Firebase__ServiceAccount`.
#   terraform -chdir=deploy/apps init -backend=false
#   terraform -chdir=deploy/apps test -filter=tests/firebase_user_deletion.tftest.hcl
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

run "apagado_no_entrega_la_cuenta_de_servicio_a_identidad_CA_039_E11" {
  command = plan

  assert {
    condition     = var.enable_firebase_user_deletion == false && !contains(keys(local.services.identity.secret_env), "Firebase__ServiceAccount")
    error_message = "Con el interruptor apagado Identidad no recibe la cuenta de servicio de Firebase."
  }
}

run "encendido_entrega_el_mismo_secreto_de_mensajeria_solo_a_identidad_FIR_04" {
  command = plan

  variables {
    enable_firebase_user_deletion = true
  }

  assert {
    condition     = local.services.identity.secret_env["Firebase__ServiceAccount"] == "fcm-service-account" && local.services.messaging.secret_env["Notificaciones__Fcm__ServiceAccount"] == "fcm-service-account"
    error_message = "Identidad lee el mismo secreto de Key Vault que Mensajería usa para FCM, sin copias."
  }

  assert {
    condition     = length([for s in ["gateway", "market", "messaging"] : s if contains(keys(local.services[s].secret_env), "Firebase__ServiceAccount")]) == 0
    error_message = "Solo Identidad recibe Firebase__ServiceAccount."
  }
}

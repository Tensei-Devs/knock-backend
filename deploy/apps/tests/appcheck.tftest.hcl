# Spec 065, R-12 y CA-10: el interruptor de App Check nace apagado y solo puede poner `observe`.
#   terraform -chdir=deploy/apps init -backend=false
#   terraform -chdir=deploy/apps test -filter=tests/appcheck.tftest.hcl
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

run "apagado_no_define_el_modo_CA_065_10" {
  command = plan

  assert {
    condition     = var.enable_app_check_observe == false && length([for k, v in local.services.gateway.env : k if startswith(k, "AppCheck__")]) == 0
    error_message = "Con el interruptor apagado la puerta de entrada no recibe ninguna variable AppCheck__."
  }
}

run "encendido_define_observe_CA_065_10" {
  command = plan

  variables {
    enable_app_check_observe  = true
    app_check_project_number  = "000000000001"
    app_check_allowed_app_ids = ["1:000000000001:android:aaaaaaaaaaaaaaaa"]
  }

  assert {
    condition     = local.services.gateway.env["AppCheck__Modo"] == "observe" && local.services.gateway.env["AppCheck__NumeroDeProyecto"] == "000000000001" && local.services.gateway.env["AppCheck__AppsPermitidas__0"] == "1:000000000001:android:aaaaaaaaaaaaaaaa"
    error_message = "Con el interruptor encendido la puerta de entrada recibe observe, el número de proyecto y las apps."
  }

  assert {
    condition     = alltrue([for s in ["identity", "messaging", "market"] : length([for k, v in local.services[s].env : k if startswith(k, "AppCheck__")]) == 0])
    error_message = "Los servicios internos no reciben configuración de App Check."
  }
}

run "encendido_sin_datos_falla_CA_065_10" {
  command = plan

  variables {
    enable_app_check_observe = true
  }

  expect_failures = [var.app_check_project_number, var.app_check_allowed_app_ids]
}

run "exigir_define_enforce_CA_065_10" {
  command = plan

  variables {
    enable_app_check_observe  = true
    enforce_app_check         = true
    app_check_project_number  = "000000000001"
    app_check_allowed_app_ids = ["1:000000000001:android:aaaaaaaaaaaaaaaa"]
  }

  assert {
    condition     = local.services.gateway.env["AppCheck__Modo"] == "enforce"
    error_message = "Con los dos interruptores la puerta de entrada recibe enforce."
  }
}

run "exigir_sin_observar_falla_CA_065_10" {
  command = plan

  variables {
    enforce_app_check = true
  }

  expect_failures = [var.enforce_app_check]
}

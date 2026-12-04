# Spec 035, enmienda del 2026-12-04 (CA-14 y CA-16): redes de confianza y saltos. No usa tfvars ni credenciales.
#   terraform -chdir=deploy/apps test -filter=tests/forwarded.tftest.hcl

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

run "la_puerta_de_entrada_confia_en_el_ingreso_CA_035_16" {
  command = plan

  assert {
    condition     = local.services.gateway.env["ForwardedHeaders__KnownNetworks__1"] == "100.100.0.0/16" && !contains(keys(local.services.gateway.env), "ForwardedHeaders__ForwardLimit")
    error_message = "La puerta de entrada confia en el ingreso y conserva un solo salto."
  }

  assert {
    condition     = alltrue([for s in ["identity", "messaging", "market"] : local.services[s].env["ForwardedHeaders__ForwardLimit"] == "2" && local.services[s].env["ForwardedHeaders__KnownNetworks__1"] == "100.100.0.0/16"])
    error_message = "Los servicios confian en el ingreso y leen dos saltos."
  }
}

run "una_red_publica_no_se_acepta_CA_035_14" {
  command = plan

  variables {
    container_apps_ingress_cidr = "100.0.0.0/16"
  }

  expect_failures = [var.container_apps_ingress_cidr]
}

# Spec 067, CA-12: con `enable_azure_vision = false` no hay recurso de Vision; con `true`, uno solo de tipo ComputerVision, nivel F0 y sin llaves. El rol se prueba en `deploy/apps`.
#   terraform -chdir=deploy/infra init -backend=false
#   terraform -chdir=deploy/infra test

mock_provider "azurerm" {}

override_module {
  target = module.shared
}

variables {
  subscription_id     = "00000000-0000-0000-0000-000000000000"
  environment         = "dev"
  name_suffix         = "prueba"
  resource_group_name = "rg-prueba"
}

run "apagado_no_define_vision_CA_067_12" {
  command = plan

  assert {
    condition     = !var.enable_azure_vision && length(azurerm_cognitive_account.vision) == 0
    error_message = "Por omision no se define ningun recurso de Vision (spec 067 R-10)."
  }
}

run "encendido_define_una_cuenta_F0_sin_llaves_CA_067_12" {
  command = plan

  variables {
    enable_azure_vision = true
  }

  assert {
    condition     = length(azurerm_cognitive_account.vision) == 1 && azurerm_cognitive_account.vision[0].kind == "ComputerVision" && azurerm_cognitive_account.vision[0].sku_name == "F0"
    error_message = "Debe ser una sola cuenta ComputerVision en F0 (spec 067 R-10)."
  }

  assert {
    condition     = !azurerm_cognitive_account.vision[0].local_auth_enabled && azurerm_cognitive_account.vision[0].location == "westus"
    error_message = "Sin llaves locales y en westus por omision (spec 067 R-10)."
  }
}

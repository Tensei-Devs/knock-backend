# Entorno de desarrollo (KNOCK-296): recursos de IA y moderación encendidos y la llave de CURP. Con este archivo un plan no apaga nada.
# subscription_id, resource_group_name y secret_admin_object_ids se pasan con -var (no se versionan).
name_suffix                 = "tn01"
enable_content_safety       = true
enable_azure_vision         = true
enable_azure_openai         = true
enable_curp_kek             = true
azure_openai_model          = "gpt-5.1"
azure_openai_model_version  = "2025-11-13"
azure_openai_capacity_k_tpm = 10

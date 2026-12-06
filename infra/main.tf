locals {
  name_prefix = "${var.project}-${var.environment}"
  # Для ресурсів, де дефіси заборонені і ім'я має бути глобально унікальним
  name_compact = "${var.project}${var.environment}${random_string.suffix.result}"

  tags = {
    project     = var.project
    environment = var.environment
  }

  # UID/GID користувача app з образу mcr.microsoft.com/dotnet/aspnet ($APP_UID)
  app_uid = 1654
}

# Випадковий суфікс для глобально унікальних імен (ACR, Storage, Key Vault)
resource "random_string" "suffix" {
  length  = 6
  upper   = false
  special = false
}

# Ключ підпису JWT; потрапляє лише в Key Vault і в локальний state
resource "random_password" "jwt_key" {
  length  = 64
  special = false
}

# Дані про того, хто запускає Terraform (tenant і object id), для ролей у Key Vault
data "azurerm_client_config" "current" {}

# Група ресурсів: спільний контейнер і життєвий цикл для всієї інфраструктури
resource "azurerm_resource_group" "main" {
  name     = "rg-${local.name_prefix}"
  location = var.location
  tags     = local.tags
}

# Log Analytics: сюди Container Apps environment пише логи контейнерів
resource "azurerm_log_analytics_workspace" "main" {
  name                = "log-${local.name_prefix}"
  location            = azurerm_resource_group.main.location
  resource_group_name = azurerm_resource_group.main.name
  sku                 = "PerGB2018"
  retention_in_days   = 30
  tags                = local.tags
}

# User-assigned identity застосунку. Створюється до Container App, тож ролі
# AcrPull і Key Vault Secrets User вже діють, коли стартує перша ревізія
resource "azurerm_user_assigned_identity" "app" {
  name                = "id-${local.name_prefix}"
  location            = azurerm_resource_group.main.location
  resource_group_name = azurerm_resource_group.main.name
  tags                = local.tags
}

# Container Registry для образу blogapi; admin-користувач вимкнений, доступ лише через RBAC
resource "azurerm_container_registry" "main" {
  name                = "acr${local.name_compact}"
  location            = azurerm_resource_group.main.location
  resource_group_name = azurerm_resource_group.main.name
  sku                 = "Basic"
  admin_enabled       = false
  tags                = local.tags
}

# Дозвіл identity застосунку тягнути образи з ACR без паролів
resource "azurerm_role_assignment" "acr_pull" {
  scope                = azurerm_container_registry.main.id
  role_definition_name = "AcrPull"
  principal_id         = azurerm_user_assigned_identity.app.principal_id
  principal_type       = "ServicePrincipal"
}

# Storage Account, що містить файлову шару з базою SQLite
resource "azurerm_storage_account" "main" {
  name                       = "st${local.name_compact}"
  location                   = azurerm_resource_group.main.location
  resource_group_name        = azurerm_resource_group.main.name
  account_kind               = "StorageV2"
  account_tier               = "Standard"
  account_replication_type   = "LRS"
  min_tls_version            = "TLS1_2"
  https_traffic_only_enabled = true
  tags                       = local.tags
}

# Файлова шара Azure Files (SMB), монтується в контейнер як /data
resource "azurerm_storage_share" "data" {
  name               = "data"
  storage_account_id = azurerm_storage_account.main.id
  quota              = var.file_share_quota_gb
  enabled_protocol   = "SMB"
}

# Key Vault для секретів застосунку; доступ через Azure RBAC, без access policies
resource "azurerm_key_vault" "main" {
  name                       = "kv-${local.name_compact}"
  location                   = azurerm_resource_group.main.location
  resource_group_name        = azurerm_resource_group.main.name
  tenant_id                  = data.azurerm_client_config.current.tenant_id
  sku_name                   = "standard"
  rbac_authorization_enabled = true
  soft_delete_retention_days = 7
  # Для навчального проєкту: дозволяє повністю видалити vault після destroy
  purge_protection_enabled = false
  tags                     = local.tags
}

# Роль для того, хто запускає Terraform: без неї не вийде записати секрет у RBAC-vault
resource "azurerm_role_assignment" "kv_secrets_officer_deployer" {
  scope                = azurerm_key_vault.main.id
  role_definition_name = "Key Vault Secrets Officer"
  principal_id         = data.azurerm_client_config.current.object_id
}

# Дозвіл identity застосунку лише читати секрети з Key Vault
resource "azurerm_role_assignment" "kv_secrets_user_app" {
  scope                = azurerm_key_vault.main.id
  role_definition_name = "Key Vault Secrets User"
  principal_id         = azurerm_user_assigned_identity.app.principal_id
  principal_type       = "ServicePrincipal"
}

# Секрет із ключем підпису JWT; Container App читає його як Jwt__Key
resource "azurerm_key_vault_secret" "jwt_key" {
  name         = "jwt-key"
  value        = random_password.jwt_key.result
  key_vault_id = azurerm_key_vault.main.id
  content_type = "text/plain"
  tags         = local.tags

  depends_on = [azurerm_role_assignment.kv_secrets_officer_deployer]
}

# Container Apps environment (план consumption): спільна мережа і логи для застосунків
resource "azurerm_container_app_environment" "main" {
  name                       = "cae-${local.name_prefix}"
  location                   = azurerm_resource_group.main.location
  resource_group_name        = azurerm_resource_group.main.name
  log_analytics_workspace_id = azurerm_log_analytics_workspace.main.id
  tags                       = local.tags
}

# Реєстрація файлової шари в environment. Azure Files у Container Apps монтується
# лише за ключем storage account: managed identity тут не підтримується
resource "azurerm_container_app_environment_storage" "data" {
  name                         = "blog-data"
  container_app_environment_id = azurerm_container_app_environment.main.id
  account_name                 = azurerm_storage_account.main.name
  share_name                   = azurerm_storage_share.data.name
  access_key                   = azurerm_storage_account.main.primary_access_key
  access_mode                  = "ReadWrite"
}

# Сам API. Максимум одна репліка: SQLite не розрахований на кількох записувачів
resource "azurerm_container_app" "api" {
  name                         = "ca-${local.name_prefix}"
  resource_group_name          = azurerm_resource_group.main.name
  container_app_environment_id = azurerm_container_app_environment.main.id
  revision_mode                = "Single"
  tags                         = local.tags

  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.app.id]
  }

  # Образ тягнеться з ACR через managed identity (роль AcrPull)
  registry {
    server   = azurerm_container_registry.main.login_server
    identity = azurerm_user_assigned_identity.app.id
  }

  # Посилання на секрет у Key Vault без версії: береться найновіша версія
  secret {
    name                = "jwt-key"
    key_vault_secret_id = azurerm_key_vault_secret.jwt_key.versionless_id
    identity            = azurerm_user_assigned_identity.app.id
  }

  ingress {
    external_enabled = true
    target_port      = 8080

    traffic_weight {
      latest_revision = true
      percentage      = 100
    }
  }

  template {
    min_replicas = 0
    max_replicas = 1

    volume {
      name         = "data"
      storage_type = "AzureFile"
      storage_name = azurerm_container_app_environment_storage.data.name
      # uid/gid: контейнер працює не від root; nobrl: SQLite і byte-range locks на SMB
      mount_options = "uid=${local.app_uid},gid=${local.app_uid},dir_mode=0750,file_mode=0640,nobrl"
    }

    container {
      name   = "blogapi"
      image  = "${azurerm_container_registry.main.login_server}/blogapi:${var.image_tag}"
      cpu    = var.container_cpu
      memory = var.container_memory

      env {
        name  = "ConnectionStrings__Default"
        value = "Data Source=/data/blog.db"
      }

      env {
        name        = "Jwt__Key"
        secret_name = "jwt-key"
      }

      volume_mounts {
        name = "data"
        path = "/data"
      }
    }
  }

  depends_on = [
    azurerm_role_assignment.acr_pull,
    azurerm_role_assignment.kv_secrets_user_app,
  ]
}

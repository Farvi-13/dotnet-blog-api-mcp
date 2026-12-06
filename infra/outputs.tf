output "resource_group_name" {
  description = "Група ресурсів з усією інфраструктурою."
  value       = azurerm_resource_group.main.name
}

output "app_url" {
  description = "Публічна адреса API."
  value       = "https://${azurerm_container_app.api.latest_revision_fqdn}"
}

output "acr_login_server" {
  description = "Адреса ACR, куди пушити образ blogapi."
  value       = azurerm_container_registry.main.login_server
}

output "acr_name" {
  description = "Ім'я ACR для `az acr build --registry`."
  value       = azurerm_container_registry.main.name
}

output "key_vault_name" {
  description = "Key Vault із секретом jwt-key."
  value       = azurerm_key_vault.main.name
}

output "storage_account_name" {
  description = "Storage Account з файловою шарою для SQLite."
  value       = azurerm_storage_account.main.name
}

output "managed_identity_client_id" {
  description = "Client ID user-assigned identity застосунку."
  value       = azurerm_user_assigned_identity.app.client_id
}

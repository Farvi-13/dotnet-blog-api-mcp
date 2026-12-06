terraform {
  required_version = ">= 1.9"

  required_providers {
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "~> 4.42"
    }
    random = {
      source  = "hashicorp/random"
      version = "~> 3.6"
    }
  }

  # Backend не задано, тому state зберігається локально (terraform.tfstate).
  # Для навчального проєкту без передплати цього достатньо; у команді варто
  # перейти на backend "azurerm" (Storage Account з блокуванням state).
}

# Підписка береться з ARM_SUBSCRIPTION_ID або з `az login`.
provider "azurerm" {
  features {}
}

variable "project" {
  description = "Назва проєкту: префікс імен ресурсів і тег project."
  type        = string
  default     = "blogapi"

  validation {
    # Імена Storage Account і ACR дозволяють лише малі літери та цифри,
    # а Storage Account обмежений 24 символами
    condition     = can(regex("^[a-z0-9]{2,10}$", var.project))
    error_message = "project має містити 2-10 малих латинських літер або цифр."
  }
}

variable "environment" {
  description = "Середовище: суфікс імен ресурсів і тег environment."
  type        = string
  default     = "dev"

  validation {
    condition     = contains(["dev", "staging", "prod"], var.environment)
    error_message = "environment має бути одним із: dev, staging, prod."
  }
}

variable "location" {
  description = "Регіон Azure для всіх ресурсів."
  type        = string
  default     = "denmarkeast"
}

variable "image_tag" {
  description = "Тег образу blogapi в ACR: версія (1.0.0) або хеш коміту. latest заборонено."
  type        = string

  validation {
    # З latest Terraform не бачить змін образу (нова ревізія не створюється)
    # і відкотитися на попередню версію неможливо
    condition     = trimspace(var.image_tag) != "" && lower(var.image_tag) != "latest"
    error_message = "image_tag має бути версією або хешем коміту, не порожнім рядком і не latest."
  }
}

variable "container_cpu" {
  description = "Кількість vCPU для контейнера (consumption: 0.25-2)."
  type        = number
  default     = 0.5
}

variable "container_memory" {
  description = "Пам'ять контейнера; має відповідати CPU (0.5 vCPU -> 1Gi)."
  type        = string
  default     = "1Gi"
}

variable "file_share_quota_gb" {
  description = "Розмір файлової шари для SQLite, ГБ."
  type        = number
  default     = 1
}

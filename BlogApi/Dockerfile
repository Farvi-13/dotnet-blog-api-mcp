# ===== Етап 1: збірка =====
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Спершу лише .csproj і відновлення пакетів, заради кешування
COPY BlogApi.csproj .
RUN dotnet restore

# Потім увесь код і збірка
COPY . .
RUN dotnet publish -c Release -o /app/publish --no-restore

# ===== Етап 2: запуск =====
FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app

# Папка для файлу бази даних, доступна для запису непривілейованому користувачу
RUN mkdir /data && chown $APP_UID /data

COPY --from=build /app/publish .

# Запускаємо не від root
USER $APP_UID

ENTRYPOINT ["dotnet", "BlogApi.dll"]
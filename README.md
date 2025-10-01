# Beauty Microservices

Веб-приложение для бьюти-сферы с микросервисной архитектурой.

## 🏗️ Архитектура

- **API Gateway**: YARP для маршрутизации
- **Identity Service**: OAuth 2.0 + JWT аутентификация
- **UserProfile Service**: Управление профилями пользователей
- **Booking Service**: Система бронирования
- **ServiceCatalog Service**: Каталог услуг
- **Notification Service**: Уведомления
- **Analytics Service**: Аналитика и статистика

## 🛠️ Технологии

- .NET 8
- PostgreSQL
- Redis
- Kafka
- gRPC
- Docker & Docker Compose
- YARP

## 🚀 Запуск

### Разработка
```bash
# Запуск инфраструктуры
docker-compose -f docker-compose.dev.yml up -d

# Запуск микросервисов
dotnet run --project src/ApiGateway
dotnet run --project src/Services/Identity
# ... и т.д.

# Разработка корпоративных приложений — лабораторная работа №4

## «Инфраструктура» — генерация заказов на ремонт

На базе третьей лабораторной работы добавлен отдельный генератор заказов на ремонт. Он отправляет контракты `UpsertRepairOrderDto` через **RabbitMQ**. API принимает сообщения и сохраняет заказы в **MySQL** через Entity Framework Core.

Вариант: 57.

---

## Предметная область

Проект моделирует работу автомобильного сервиса.

### Основные сущности

| Класс | Назначение |
|---|---|
| `Client` | Клиент автосервиса |
| `Car` | Автомобиль клиента |
| `Mechanic` | Механик автосервиса |
| `WorkType` | Вид выполняемой работы |
| `RepairOrder` | Заказ на ремонт |
| `OrderWork` | Связь заказа с выполняемой работой |
| `OrderMechanic` | Связь заказа с механиком |

## Архитектура решения

| Проект | Назначение |
|---|---|
| `AutoService.Api` | HTTP-контроллеры и обработчики сообщений RabbitMQ |
| `AutoService.Generator` | Фоновое приложение для генерации заказов и отправки через MassTransit |
| `AutoService.AppHost` | Запуск API, генератора, MySQL и RabbitMQ |
| `AutoService.ServiceDefaults` | Общие настройки Aspire: OpenTelemetry, health checks, service discovery и HTTP resilience |
| `AutoService.Application` | Сервисы и бизнес-логика приложения |
| `AutoService.Contracts` | DTO, интерфейсы сервисов и контракты обмена справочными данными |
| `AutoService.Domain` | Сущности предметной области и интерфейсы репозиториев |
| `AutoService.Domain.Shared` | Общие перечисления и типы |
| `AutoService.Infrastructure.EfCore` | `DbContext`, конфигурации EF Core, миграции и реализации репозиториев для MySQL |
| `AutoService.Infrastructure.InMemory` | InMemory-реализация репозиториев, сохранённая с лабораторной №2 |
| `AutoService.Tests` | Модульные тесты предметной области и сервисных запросов |

### Как генерируется заказ

1. Генератор запрашивает через RabbitMQ доступные пары «автомобиль — владелец» и «вид работы — механик подходящей специализации». На запрос отвечает `RepairOrderReferencesConsumer`. Единственная прямая ссылка генератора на другой проект решения — `AutoService.Contracts`.
2. Генератор выбирает по одной паре, задаёт дату приёмки и формирует `UpsertRepairOrderDto`. Для открытого заказа дата выдачи остаётся пустой. Контракт отправляется в очередь `generated-repair-orders`. После успешной отправки генератор ждёт 10 секунд.
3. `RepairOrderConsumer` проверяет контракт и вызывает `RepairOrderService`. Заказ, назначенный механик, вид работы и идентификатор сообщения сохраняются в одной транзакции. При повторной доставке запись в `received_repair_orders` позволяет распознать уже обработанное сообщение.

MassTransit повторяет попытки подключения при недоступности брокера. При ошибке запроса справочных данных или отправки генератор повторяет попытку через 5 секунд. Для повторной отправки готового заказа используется тот же идентификатор сообщения.

### Хранение данных

При запуске API используется `AutoService.Infrastructure.EfCore`. Регистрация `AutoServiceDbContext` и EF Core-репозиториев выполняется методом `AddEfCoreInfrastructure()`.

InMemory-инфраструктура не удалена: она сохранена для совместимости с предыдущей лабораторной работой и использования в тестах.

### Entity Framework Core

Контекст `AutoServiceDbContext` содержит наборы сущностей:

- `Clients`;
- `Cars`;
- `Mechanics`;
- `WorkTypes`;
- `RepairOrders`;
- `OrderMechanics`;
- `OrderWorks`.

Конфигурации сущностей вынесены в отдельные классы `IEntityTypeConfiguration<T>`. Для таблиц и столбцов MySQL используются имена в стиле `snake_case` (например, `repair_orders`, `full_name`, `client_id`). Продолжительность работ хранится в БД в минутах и преобразуется в `TimeSpan` на уровне EF Core.

Миграции в `AutoService.Infrastructure.EfCore/Migrations` создают схему, добавляют начальные виды работ и задают ограничения базы данных.

При запуске API вызывается `Database.MigrateAsync()`, поэтому миграции применяются автоматически. После этого `EfCoreDataSeeder` создаёт дополнительные тестовые данные с помощью Bogus, если таблица клиентов ещё пуста.

### Начальные тестовые данные

Начальная миграция добавляет десять предопределённых видов работ. `EfCoreDataSeeder` дополняет базу следующими данными:

- 10 клиентов;
- 10 автомобилей;
- 10 механиков — по два механика каждой специализации;
- 20 заказов на ремонт с работами и назначенными механиками.

Для категорий `Engine`, `Transmission`, `Electrical`, `Diagnostics` и `BodyRepair` выбирается механик соответствующей специализации. Для общих работ категории `Maintenance` может быть выбран любой механик.

## Связи между сущностями

```text
Client
 └── Car
      └── RepairOrder
           ├── OrderWork ─── WorkType
           └── OrderMechanic ─── Mechanic
```

- один `Client` может иметь несколько автомобилей;
- один `Car` может иметь несколько заказов на ремонт;
- `RepairOrder` связан с клиентом и автомобилем;
- заказ может содержать несколько работ через `OrderWork`;
- заказ может быть связан с несколькими механиками через `OrderMechanic`.

---

## REST API

Для основных сущностей реализован полный CRUD.

### Clients

```text
GET    /api/clients
GET    /api/clients/{id}
POST   /api/clients
PUT    /api/clients/{id}
DELETE /api/clients/{id}
```

Дополнительные запросы:

```text
GET /api/clients/{clientId}/cars
GET /api/clients/{clientId}/repairorders
GET /api/clients/repeated
```

### Cars

```text
GET    /api/cars
GET    /api/cars/{id}
POST   /api/cars
PUT    /api/cars/{id}
DELETE /api/cars/{id}
```

### Mechanics

```text
GET    /api/mechanics
GET    /api/mechanics/{id}
POST   /api/mechanics
PUT    /api/mechanics/{id}
DELETE /api/mechanics/{id}
```

Дополнительные запросы:

```text
GET /api/mechanics/{mechanicId}/clients
GET /api/mechanics/{mechanicId}/repairorders
GET /api/worktypes/{workTypeId}/mechanics
GET /api/mechanics/by-specialization?specialization=Engine
```

### WorkTypes

```text
GET    /api/worktypes
GET    /api/worktypes/{id}
POST   /api/worktypes
PUT    /api/worktypes/{id}
DELETE /api/worktypes/{id}
```

Дополнительные запросы:

```text
GET /api/worktypes/{workTypeId}/repairorders
GET /api/worktypes/top5
```

### RepairOrders

```text
GET    /api/repairorders
GET    /api/repairorders/{id}
POST   /api/repairorders
PUT    /api/repairorders/{id}
DELETE /api/repairorders/{id}
```

Дополнительные запросы:

```text
GET /api/clients/{clientId}/repairorders
GET /api/cars/{carId}/repairorders
GET /api/mechanics/{mechanicId}/repairorders
GET /api/worktypes/{workTypeId}/repairorders
GET /api/repairorders/{id}/totalcost
```

---

## Aspire и телеметрия

`AutoService.AppHost` создаёт базу `autoservice` в MySQL и запускает RabbitMQ с плагином управления (`WithManagementPlugin()`). API ожидает готовности базы и брокера. Генератор запускается, когда брокер готов и проверка API по адресу `/health` прошла успешно. Строки подключения передаёт Aspire.

В `AutoService.Api` вызывается `builder.AddServiceDefaults()`. Общие настройки включают OpenTelemetry (логи, метрики и трассировки), health checks, service discovery и HTTP resilience. В среде разработки доступны health endpoints `/health` и `/alive`.

## Запуск проекта

Для запуска необходимы .NET SDK 10 и Docker-совместимая среда контейнеров.

Из корня решения выполните:

```powershell
dotnet run --project .\AutoService.AppHost
```

В Aspire Dashboard появятся ресурсы MySQL, RabbitMQ, API и генератора. Через ресурс RabbitMQ можно открыть интерфейс управления и посмотреть очередь `generated-repair-orders`.

### Проверка сохранения заказа

1. Откройте логи ресурса `generator` и дождитесь строки `Sent repair order`. В ней указаны идентификатор сообщения и номер автомобиля.
2. В логах ресурса `api` найдите строку `Created repair order` и запомните числовой ID заказа.
3. Откройте `/swagger` по адресу API и выполните `GET /api/RepairOrders/{id}` с ID из лога API. В ответе `200 OK` будут данные сохранённого заказа, включая `carId`, `mechanicIds` и `workTypeIds`.

## Unit-тесты

Тесты находятся в проекте `AutoService.Tests`.

### `DomainTests`

Проверяют корректность тестовых данных и основных связей предметной области.

### `QueriesTests`

Сравнивают результаты аналитических LINQ-запросов и результаты их реализации через сервисы.

# Media Studio Booking

Учебная микросервисная система бронирования оборудования медиастудии.

## Сервисы
- EquipmentService — каталог оборудования.
- BookingService — бронирования и проверка пересечения дат.
- NotificationService — журнал имитированных уведомлений.
- ApiGateway — единая точка входа на YARP.
- PostgreSQL — хранение данных.

## Запуск
Нужен Docker Desktop. В терминале из корня проекта:

```bash
docker compose up --build -d
docker compose ps
```

Gateway: http://localhost:8080

Остановить:
```bash
docker compose down
```

## Проверка
Получить оборудование:
```bash
curl http://localhost:8080/api/equipment
```

Создать бронирование (используйте будущие даты):
```bash
curl -X POST http://localhost:8080/api/bookings -H "Content-Type: application/json" -d "{\"equipmentId\":1,\"borrowerName\":\"Munir\",\"startAt\":\"2027-01-10T09:00:00Z\",\"endAt\":\"2027-01-10T17:00:00Z\"}"
```

Посмотреть бронирования:
```bash
curl http://localhost:8080/api/bookings
```

Посмотреть журнал уведомлений:
```bash
curl http://localhost:8080/api/notifications
```

Отменить:
```bash
curl -X DELETE http://localhost:8080/api/bookings/ВСТАВЬТЕ_GUID
```

## Проверка сохранения
Создайте бронь, выполните `docker compose restart`, затем снова запросите `/api/bookings`. Данные должны сохраниться благодаря Docker volume `db_data`.

## Архитектура
Откройте `docs/architecture.drawio` на https://app.diagrams.net/ и при необходимости экспортируйте PNG.

## Важные учебные упрощения
Это демонстрационный проект: нет регистрации/авторизации, уведомления только записываются в журнал, а сервисы используют одну учебную БД PostgreSQL с отдельными таблицами. Для production потребовались бы отдельные БД, секреты, миграции, аутентификация, мониторинг и более строгая обработка ошибок.

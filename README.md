# ProjectManager.Web

Навчальна система керування проєктами для IT STEP. Студент: **Скіденець Єгор**, група **PV411**.

Назви карток «Shop 1», «Shop 2» та «Shop_Api» залишено в тегах для здачі. Це не інтернет-магазин: у системі ведуть проєкти, команди, завдання, строки та сповіщення.

## Можливості

- Дашборд із реальними підрахунками з SQL Server, прогресом та найближчими строками.
- CRUD проєктів і завдань, пошук, фільтри та сортування. Власник додає учасників та призначає виконавців. Виконавець може змінити статус свого завдання.
- ASP.NET Core Identity: власні Razor-форми, HttpOnly cookie, блокування після невдалих спроб, профіль і панель ролей.
- API для партнерів із короткостроковим JWT. Партнер бачить лише проєкти, якими володіє або в яких бере участь. Адміністратор керує ролями, але не отримує автоматичного доступу до чужого проєкту.
- Адаптивний MVC-інтерфейс на Bootstrap 5 та робочий простір, який викликає те саме API через Fetch, не зберігаючи JWT у браузері.
- Сповіщення про призначення, зміни проєкту та строки. Для списку та лічильника використовуються лише дані поточного користувача.

## Запуск

Встановіть .NET SDK 10 і SQL Server. Для локальної БД можна запустити `docker compose up -d sqlserver` після встановлення змінної `MSSQL_SA_PASSWORD` у власному терміналі. Див. [деталі запуску SQL Server](docs/sql-local.md). Використовуйте випадкові секрети поза Git.

З кореня репозиторію налаштуйте User Secrets (підставте свої значення, не копіюйте їх у файли проєкту):

```powershell
$p = 'src/ProjectManager.Web'
dotnet user-secrets set 'ConnectionStrings:DefaultConnection' '<рядок підключення до локальної бази>' --project $p
dotnet user-secrets set 'Jwt:Key' '<випадковий ключ не менше 32 байтів>' --project $p
dotnet user-secrets set 'Seed:AdminEmail' 'admin@projectdesk.test' --project $p
dotnet user-secrets set 'Seed:AdminPassword' '<унікальний пароль щонайменше 12 символів>' --project $p
dotnet user-secrets set 'Seed:DemoData' 'true' --project $p
$env:ASPNETCORE_ENVIRONMENT = 'Development'
dotnet run --project $p --urls http://127.0.0.1:5080
```

Ключ можна згенерувати через `openssl rand -base64 48`. Для контейнера або сервера використовуйте `ConnectionStrings__DefaultConnection`, `Jwt__Key`, `Seed__AdminEmail`, `Seed__AdminPassword` та `Seed__DemoData`. Немає стандартного пароля. Параметри TLS із довірою до сертифіката призначені тільки для локальної розробки. У production потрібні HTTPS, перевірений сертифікат SQL, явний список хостів і постійне захищене сховище Data Protection.

Під час старту застосунок виконує міграції та ініціалізацію ролей. Для окремого застосування міграцій: `dotnet tool restore`, потім `dotnet ef database update --project src/ProjectManager.Web` при заданому рядку підключення. Для перевірки БД відкрийте `/health/ready`; документація Swagger у Development: `/swagger`.

## API

| Запит | Призначення |
|---|---|
| `POST /api/users/register` | Створити обліковий запис із роллю Team Member |
| `POST /api/users/login` | Отримати JWT |
| `GET /api/users/me` | Профіль і ролі поточного клієнта |
| `GET/POST /api/projects` | Перелік доступних проєктів / створення |
| `GET/PUT/DELETE /api/projects/{id}` | Читання / редагування / видалення |
| `GET/POST /api/projects/{id}/tasks` | Перелік завдань / створення |
| `GET/PUT/DELETE /api/projects/{id}/tasks/{taskId}` | Операції із завданням |
| `PATCH /api/projects/{id}/tasks/{taskId}/status` | Змінити стан завдання |
| `POST /api/users/roles` | Створити роль (Admin) |
| `POST /api/users/roles/assign` | Призначити роль (Admin) |

Після призначення ролі Partner клієнт повторно входить, щоб отримати JWT з актуальною роллю. У Swagger використовуйте **Authorize**, але не публікуйте значення токена. Браузерні запити на зміну даних потребують заголовка `X-CSRF-TOKEN`. JWT та cookie не передаються в URL.

## Перевірки

```bash
dotnet restore ProjectManager.sln
dotnet build ProjectManager.sln -c Release
dotnet test ProjectManager.sln -c Release --no-build
```

- `scripts/check-api.py --url http://127.0.0.1:5080`: інтеграційні HTTP-сценарії (використовуйте тільки окрему тестову БД). Для перевірки фактичного завершення дії JWT задайте `Jwt__LifetimeMinutes=1` та передайте `--expiry`.
- `scripts/browser-check.py`: Chromium, форми та Fetch, доступи, адаптивність і справжні знімки екрана. Потрібні Python Playwright та вказані у скрипті параметри середовища.
- Підсумок виконаних перевірок: [docs/verification.md](docs/verification.md).

[Архітектура](docs/architecture.md) · [Скріншоти](Screenshots/) · [Презентація PPTX](ProjectManager_Presentation.pptx) · [Презентація PDF](ProjectManager_Presentation.pdf) · [Картки MyStat](SUBMISSION.md)

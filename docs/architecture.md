# Архітектура ProjectManager.Web

## Межі системи

- **Вебінтерфейс:** ASP.NET Core MVC, Razor Views, Bootstrap 5 і Fetch. MVC-сторінки використовують браузерну сесію Identity. Запити Fetch у цій сесії не потребують JWT у JavaScript.
- **REST:** контролери приймають DTO і повертають їх замість сутностей Identity. Зовнішній API-клієнт надсилає `Authorization: Bearer <token>`. Swagger описує маршрути й формати.
- **Дані:** `ApplicationDbContext` на основі IdentityDbContext. EF Core транслює LINQ-запити в параметризований SQL. Міграції створюють таблиці застосунку та Identity в Microsoft SQL Server.

```mermaid
flowchart LR
    Browser["Razor / Fetch"] -->|"Identity cookie, CSRF для змін"| MVC["MVC і REST"]
    Partner["API-клієнт"] -->|"Bearer JWT"| MVC
    MVC --> Policies["Роль, членство та доступ до ресурсу"]
    Policies --> EF["ApplicationDbContext / EF Core"]
    EF --> DB[("SQL Server")]
```

## Дані та зв’язки

```mermaid
erDiagram
    ApplicationUser ||--o{ Project : owns
    Project ||--o{ ProjectTask : contains
    ApplicationUser o|--o{ ProjectTask : performs
    Project ||--o{ ProjectMember : includes
    ApplicationUser ||--o{ ProjectMember : joins
    ApplicationUser ||--o{ Notification : receives
```

| Сутність | Призначення |
|---|---|
| `ApplicationUser` | Обліковий запис, відображуване ім’я та налаштування сповіщень |
| `Project` | Назва, опис, власник, час створення й оновлення |
| `ProjectTask` | Задача проєкту, опис, строк, стан виконання й виконавець |
| `ProjectMember` | Зв’язок між доступним проєктом та його учасником |
| `Notification` | Повідомлення конкретному користувачу та його стан прочитання |

## Межі доступу

| Дія | Хто має право |
|---|---|
| Переглянути проєкт | Власник або доданий учасник |
| Редагувати або видалити проєкт | Власник проєкту |
| Призначити задачу | Власник проєкту. Виконавець має бути учасником проєкту |
| Змінити стан виконання | Власник або призначений виконавець |
| Створити або призначити роль | Адміністратор |
| Доступ партнера | Обмежений дозволом і правами на конкретний ресурс |

Жоден ідентифікатор у URL не замінює перевірку власника чи членства. Реєстрація не приймає роль із запиту. Для cookie-запитів зі зміною стану потрібен токен анти-CSRF; JWT не зберігається у `localStorage`.

## Робота із секретами

Локально можна використовувати .NET User Secrets або змінні середовища: `ConnectionStrings__DefaultConnection`, `Jwt__Key`, `Seed__AdminEmail`, `Seed__AdminPassword`. Не зберігайте паролі, рядки підключення з обліковими даними або ключ підпису в репозиторії. Не додавайте до демонстрацій повні Bearer-токени або знімки екрана зі значеннями секретів. Для зовнішнього розгортання використовуйте HTTPS і окремі облікові дані з мінімальними правами.

## Відтворення презентації

```bash
python -m pip install -r scripts/presentation-requirements.txt
python scripts/make-presentation.py
```

Для PDF додатково потрібен LibreOffice (`soffice` у PATH). За замовчуванням генератор вимагає всі скриншоти, зазначені в сценарії презентації. Режим `--allow-missing` створює лише чернетку з явними повідомленнями про відсутні знімки; її не можна видавати за фінальний доказ перевірок.

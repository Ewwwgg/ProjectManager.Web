# ProjectManager.Web

Етап: **jwt-token**. Захистити створення та призначення ролей через JWT.

Навчальний проєкт IT STEP, Скіденець Єгор (PV411).

Для запуску потрібні .NET 10, SQL Server і рядок підключення в `ConnectionStrings__DefaultConnection`. Налаштуйте `Seed__AdminEmail`, `Seed__AdminPassword`, `Seed__DemoData=true` для демонстрації. Для JWT задайте власний ключ Jwt__Key (щонайменше 32 байти). Виконайте `dotnet run --project src/ProjectManager.Web` із `ASPNETCORE_ENVIRONMENT=Development`.

# Локальний SQL Server

Запускайте Docker із Linux-контейнерами на x86-64. SQL Server Developer призначений для розробки й тестування, не для продуктивного використання. База слухає лише локальний порт 14339. Docker-том зберігає дані після перезапуску.

PowerShell:

```powershell
$secret = Read-Host "Локальний пароль SQL Server" -AsSecureString
$env:MSSQL_SA_PASSWORD = [Net.NetworkCredential]::new('', $secret).Password
docker compose up -d --wait sql
$env:ConnectionStrings__DefaultConnection = "Server=localhost,14339;Database=ProjectManager;User ID=sa;Password=$($env:MSSQL_SA_PASSWORD);Encrypt=True;TrustServerCertificate=True"
```

Використовуйте унікальний складний пароль локально. `TrustServerCertificate=True` призначено лише для локального сервера з власним сертифікатом. У спільному середовищі налаштуйте дійсний сертифікат та окремого користувача з мінімальними привілеями замість `sa`.

`docker compose stop sql` зупиняє сервер без видалення даних. Не видаляйте том, якщо в ньому ще є потрібні дані. Після завершення приберіть змінні з поточного сеансу:

```powershell
Remove-Item Env:MSSQL_SA_PASSWORD,Env:ConnectionStrings__DefaultConnection
```

Для перевірки міграцій, зв’язків і збережених записів виконайте `scripts/sql-evidence.sql` у своїй локальній навчальній базі. Запит лише читає дані й не виводить облікові дані.

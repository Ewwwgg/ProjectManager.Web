-- Запускати в навчальній базі ProjectManager. Скрипт лише читає дані.
SELECT CAST(SERVERPROPERTY('ProductVersion') AS nvarchar(128)) AS SqlServerVersion,
       CAST(SERVERPROPERTY('Edition') AS nvarchar(128)) AS SqlServerEdition,
       DB_NAME() AS DatabaseName;
SELECT MigrationId FROM dbo.__EFMigrationsHistory ORDER BY MigrationId;
SELECT p.ProjectId, p.Name, COUNT(t.TaskId) AS TaskCount
FROM dbo.Projects AS p
LEFT JOIN dbo.ProjectTasks AS t ON t.ProjectId = p.ProjectId
GROUP BY p.ProjectId, p.Name
ORDER BY p.ProjectId;
SELECT COUNT(*) AS DomainForeignKeys FROM sys.foreign_keys
WHERE parent_object_id IN (OBJECT_ID('dbo.Projects'), OBJECT_ID('dbo.ProjectTasks'),
                           OBJECT_ID('dbo.ProjectMembers'), OBJECT_ID('dbo.Notifications'));

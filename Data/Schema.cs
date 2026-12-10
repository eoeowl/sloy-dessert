using Microsoft.Data.Sqlite;
namespace Sloy.Data;

/// <summary>Версионированное обновление v1 (4 таблицы) → v2 (13 таблиц).</summary>
public static class Schema
{
    public static void Ensure(SqliteConnection c)
    {
        using var version = c.CreateCommand(); version.CommandText = "PRAGMA user_version";
        var v = Convert.ToInt32(version.ExecuteScalar());
        if (v == 2) return;
        if (v > 2) throw new InvalidOperationException("База создана более новой версией приложения.");
        using var exists = c.CreateCommand(); exists.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='Users'";
        var legacy = Convert.ToInt32(exists.ExecuteScalar()) > 0;
        if (legacy)
        {
            var backup = c.DataSource + ".before-v2-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff") + ".bak";
            using var dest = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = backup }.ToString());
            dest.Open(); c.BackupDatabase(dest);
        }
        using (var fk = c.CreateCommand()) { fk.CommandText = "PRAGMA foreign_keys=OFF"; fk.ExecuteNonQuery(); }
        try
        {
            using var tx = c.BeginTransaction();
            void Run(string sql) { using var cmd = c.CreateCommand(); cmd.Transaction = tx; cmd.CommandText = sql; cmd.ExecuteNonQuery(); }
            if (legacy) Run("DROP INDEX IF EXISTS IX_Orders_User; DROP INDEX IF EXISTS IX_Orders_Pickup; ALTER TABLE Users RENAME TO LegacyUsers; ALTER TABLE Products RENAME TO LegacyProducts; ALTER TABLE Fillings RENAME TO LegacyFillings; ALTER TABLE Orders RENAME TO LegacyOrders;");
            using var stream = typeof(Schema).Assembly.GetManifestResourceStream("Sloy.Data.schema-v2.sql")!;
            using var reader = new StreamReader(stream); Run(reader.ReadToEnd());
            if (legacy) Run("""
INSERT INTO Users SELECT Id,Name,Email,Phone,PasswordHash FROM LegacyUsers;
INSERT INTO UserRoles SELECT u.Id,r.Id FROM LegacyUsers u JOIN Roles r ON r.Code=u.Role;
INSERT OR IGNORE INTO Categories(Name) SELECT DISTINCT Category FROM LegacyProducts;
INSERT INTO Products SELECT p.Id,p.Name,p.Description,p.Ingredients,c.Id,p.Price,p.Unit,p.MinWeight,p.LeadDays,p.Active FROM LegacyProducts p JOIN Categories c ON c.Name=p.Category;
INSERT INTO ProductImages(ProductId,Path,AltText,IsPrimary) SELECT Id,Image,Name,1 FROM LegacyProducts;
INSERT INTO Fillings SELECT Id,Name,ExtraPrice,Active FROM LegacyFillings;
INSERT OR IGNORE INTO Fillings(Name,ExtraPrice,Active) SELECT DISTINCT Filling,0,0 FROM LegacyOrders;
INSERT INTO ProductFillings SELECT p.Id,f.Id FROM Products p CROSS JOIN Fillings f;
INSERT OR IGNORE INTO PickupSlots(Label) SELECT DISTINCT PickupTime FROM LegacyOrders;
INSERT INTO Orders SELECT o.Id,o.UserId,o.CustomerName,o.Email,o.Phone,o.PickupDate,p.Id,s.Id,o.Total,o.Comment,o.AdminNote,o.CreatedAt,o.RequestKey FROM LegacyOrders o JOIN PickupSlots p ON p.Label=o.PickupTime JOIN OrderStatuses s ON s.Name=o.Status;
INSERT INTO OrderItems(OrderId,ProductId,FillingId,ProductName,Image,FillingName,WeightGrams,Unit,UnitPrice,Total,Inscription) SELECT o.Id,o.ProductId,f.Id,o.ProductName,o.Image,o.Filling,o.WeightGrams,o.Unit,o.UnitPrice,o.Total,o.Inscription FROM LegacyOrders o JOIN Fillings f ON f.Name=o.Filling;
INSERT INTO OrderStatusHistory(OrderId,StatusId,ChangedAt,Reason) SELECT Id,StatusId,CreatedAt,'Импорт текущего статуса из версии 1; время прежних переходов не сохранялось' FROM Orders;
DROP TABLE LegacyOrders; DROP TABLE LegacyProducts; DROP TABLE LegacyFillings; DROP TABLE LegacyUsers;
""");
            using (var check = c.CreateCommand())
            {
                check.Transaction = tx; check.CommandText = "PRAGMA foreign_key_check";
                using var errors = check.ExecuteReader(); if (errors.Read()) throw new InvalidOperationException("Обновление базы отменено: нарушены внешние ключи.");
            }
            Run("PRAGMA user_version=2"); tx.Commit();
        }
        finally { using var fk = c.CreateCommand(); fk.CommandText = "PRAGMA foreign_keys=ON"; fk.ExecuteNonQuery(); }
    }
}

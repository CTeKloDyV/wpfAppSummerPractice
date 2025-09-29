using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SQLite;
using System.IO;

namespace AvioCore
{
    public static class DatabaseHelper
    {
        // Событие для оповещения об изменении БД
        public static event EventHandler? DataChanged;

        // Путь к файлу БД в %AppData%\AvioCore\aviocore.db
        public static string DbFilePath
        {
            get
            {
                var folder = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "AvioCore");
                if (!Directory.Exists(folder))
                    Directory.CreateDirectory(folder);
                return Path.Combine(folder, "aviocore.db");
            }
        }

        /// <summary>
        /// Создаёт файл базы, таблицы, триггеры, внешние ключи и audit-лог, а затем оповещает подписчиков.
        /// </summary>
        public static void InitializeDatabase()
        {
            var path = DbFilePath;
            var needCreate = !File.Exists(path);
            if (needCreate)
                SQLiteConnection.CreateFile(path);

            using var conn = new SQLiteConnection($"Data Source={path};Version=3;");
            conn.Open();

            // Включаем поддержку внешних ключей
            using (var pragma = conn.CreateCommand())
            {
                pragma.CommandText = "PRAGMA foreign_keys = ON;";
                pragma.ExecuteNonQuery();
            }

            using var tx = conn.BeginTransaction();
            using var cmd = conn.CreateCommand();

            // 1) DetailTests
            cmd.CommandText = @"
CREATE TABLE IF NOT EXISTS DetailTests(
    TestNumber   INTEGER PRIMARY KEY,
    Name         TEXT,
    Material     TEXT,
    Weight       REAL,
    Dimensions   TEXT,
    LoadValue    REAL,
    Cycles       INTEGER,
    Hardness     TEXT,
    Cost         REAL,
    FinalRating  INTEGER,
    PhotoPath    TEXT,
    CreatedAt    DATETIME DEFAULT CURRENT_TIMESTAMP,
    UpdatedAt    DATETIME DEFAULT CURRENT_TIMESTAMP
);";
            cmd.ExecuteNonQuery();

            // 2) ConstructionTests
            cmd.CommandText = @"
CREATE TABLE IF NOT EXISTS ConstructionTests(
    TestNumber   INTEGER PRIMARY KEY,
    Name         TEXT,
    Material     TEXT,
    LoadValue    REAL,
    BendAngle    REAL,
    Temperature  REAL,
    Stiffness    REAL,
    Cost         REAL,
    FinalRating  INTEGER,
    PhotoPath    TEXT,
    CreatedAt    DATETIME DEFAULT CURRENT_TIMESTAMP,
    UpdatedAt    DATETIME DEFAULT CURRENT_TIMESTAMP,
    FOREIGN KEY(TestNumber) REFERENCES DetailTests(TestNumber) ON DELETE CASCADE
);";
            cmd.ExecuteNonQuery();

            // 3) ModuleTests
            cmd.CommandText = @"
CREATE TABLE IF NOT EXISTS ModuleTests(
    TestNumber   INTEGER PRIMARY KEY,
    Name         TEXT,
    Model        TEXT,
    Speed        REAL,
    Voltage      REAL,
    Current      REAL,
    Temperature  REAL,
    Vibration    REAL,
    Cost         REAL,
    FinalRating  INTEGER,
    PhotoPath    TEXT,
    CreatedAt    DATETIME DEFAULT CURRENT_TIMESTAMP,
    UpdatedAt    DATETIME DEFAULT CURRENT_TIMESTAMP,
    FOREIGN KEY(TestNumber) REFERENCES DetailTests(TestNumber) ON DELETE CASCADE
);";
            cmd.ExecuteNonQuery();

            // 4) TestExtras
            cmd.CommandText = @"
CREATE TABLE IF NOT EXISTS TestExtras(
    Id          INTEGER PRIMARY KEY AUTOINCREMENT,
    TestNumber  INTEGER NOT NULL,
    ExtraInfo   TEXT,
    CreatedAt   DATETIME DEFAULT CURRENT_TIMESTAMP,
    FOREIGN KEY(TestNumber) REFERENCES DetailTests(TestNumber) ON DELETE CASCADE
);";
            cmd.ExecuteNonQuery();

            // 5) AuditLog
            cmd.CommandText = @"
CREATE TABLE IF NOT EXISTS AuditLog(
    Id           INTEGER PRIMARY KEY AUTOINCREMENT,
    TableName    TEXT    NOT NULL,
    TestNumber   INTEGER,
    Operation    TEXT    NOT NULL,
    OperationAt  DATETIME DEFAULT CURRENT_TIMESTAMP
);";
            cmd.ExecuteNonQuery();

            // 6) Триггеры UpdatedAt
            var triggers = new[]
            {
                ("DetailTests",       "trg_DetailTests_Update"),
                ("ConstructionTests", "trg_ConstructionTests_Update"),
                ("ModuleTests",       "trg_ModuleTests_Update")
            };
            foreach (var (table, trg) in triggers)
            {
                cmd.CommandText = $@"
CREATE TRIGGER IF NOT EXISTS {trg}
AFTER UPDATE ON {table}
BEGIN
  UPDATE {table}
    SET UpdatedAt = CURRENT_TIMESTAMP
  WHERE TestNumber = NEW.TestNumber;
END;";
                cmd.ExecuteNonQuery();
            }

            // 7) Триггеры INSERT/DELETE на DetailTests → AuditLog
            var auditTriggers = new[]
            {
                ("Insert", "trg_DetailTests_InsertAudit", "AFTER INSERT"),
                ("Delete", "trg_DetailTests_DeleteAudit", "AFTER DELETE")
            };
            foreach (var (op, trg, timing) in auditTriggers)
            {
                var val = op == "Insert" ? "NEW.TestNumber" : "OLD.TestNumber";
                cmd.CommandText = $@"
CREATE TRIGGER IF NOT EXISTS {trg}
{timing} ON DetailTests
BEGIN
  INSERT INTO AuditLog(TableName, TestNumber, Operation)
  VALUES('DetailTests', {val}, '{op.ToUpper()}');
END;";
                cmd.ExecuteNonQuery();
            }

            tx.Commit();
            RaiseDataChanged();
        }

        /// <summary>
        /// Возвращает имена всех пользовательских таблиц (без sqlite_*).
        /// </summary>
        public static List<string> GetTableNames()
        {
            var names = new List<string>();
            using var conn = new SQLiteConnection($"Data Source={DbFilePath};Version=3;");
            conn.Open();
            using var cmd = conn.CreateCommand();
            cmd.CommandText = @"
SELECT name 
  FROM sqlite_master
 WHERE type='table'
   AND name NOT LIKE 'sqlite_%';";
            using var rdr = cmd.ExecuteReader();
            while (rdr.Read())
                names.Add(rdr.GetString(0));
            return names;
        }

        /// <summary>
        /// Загружает все строки из указанной таблицы в DataTable.
        /// </summary>
        public static DataTable GetTableData(string tableName)
        {
            var dt = new DataTable(tableName);
            using var conn = new SQLiteConnection($"Data Source={DbFilePath};Version=3;");
            conn.Open();
            using var da = new SQLiteDataAdapter($"SELECT * FROM [{tableName}]", conn);
            da.Fill(dt);
            return dt;
        }

        /// <summary>
        /// Объединяет данные всех таблиц (DetailTests, ConstructionTests, ModuleTests, TestExtras)
        /// в один DataTable с дополнительным столбцом Category.
        /// </summary>
        public static DataTable GetAllTests()
        {
            // итоговый DataTable
            DataTable all = new DataTable("AllTests");
            var tables = GetTableNames();

            using var conn = new SQLiteConnection($"Data Source={DbFilePath};Version=3;");
            conn.Open();

            bool first = true;
            foreach (var tbl in tables)
            {
                // 1) Явно приводим литерал к TEXT
                string sql = $@"
SELECT t.*, CAST('{tbl}' AS TEXT) AS Category 
  FROM [{tbl}] t;";

                using var da = new SQLiteDataAdapter(sql, conn);
                var temp = new DataTable();
                da.Fill(temp);

                if (first)
                {
                    // 2) Клонируем схему из temp
                    all = temp.Clone();
                    // 3) Принудительно устанавливаем тип столбца Category
                    all.Columns["Category"].DataType = typeof(string);
                    first = false;
                }

                // 4) Вставляем все строки вручную
                foreach (DataRow r in temp.Rows)
                {
                    all.ImportRow(r);
                }
            }

            return all;
        }


        /// <summary>
        /// Оповещает подписчиков, что структура или содержимое БД изменились.
        /// </summary>
        public static void RaiseDataChanged()
            => DataChanged?.Invoke(null, EventArgs.Empty);
    }
}

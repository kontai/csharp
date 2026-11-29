using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Extensions.Configuration;
using NpgsqlTypes;

namespace AutoLot.Dal.BulkImport
{
    public class ProcessBulkImport
    {
        private const string ConnectionString =
            "Host=127.0.0.1;Port=5432;Database=autolot;Username=postgres";
        private static NpgsqlConnection? _connection; // 對應 SqlConnection

        private static void OpenConnection()
        {
            IConfiguration config = new ConfigurationBuilder().AddEnvironmentVariables().Build();

            NpgsqlConnectionStringBuilder builder = new NpgsqlConnectionStringBuilder(
                ConnectionString
            );
            builder.Password = config["Postgres:Password"];
            _connection = new NpgsqlConnection(builder.ConnectionString);
            _connection.Open();
        }

        private static void CloseConnection()
        {
            if (_connection?.State != ConnectionState.Closed)
            {
                _connection?.Close();
            }
        }

        public static ulong ExecuteBulkImport<T>(
            IEnumerable<T> records,
            string tableName,
            params string[] columns
        )
        {
            OpenConnection();
            using NpgsqlConnection conn = _connection!;

            // 依欄位名稱（不分大小寫）找出對應的 C# 屬性，只做一次，避免每列都反映
            PropertyInfo[] props = columns
                .Select(c =>
                    typeof(T).GetProperty(
                        c,
                        BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase
                    ) ?? throw new ArgumentException($"{typeof(T).Name} 沒有對應欄位 {c} 的屬性")
                )
                .ToArray();

            // COPY 必須明確列出欄位；自動編號的 id 不要列出，讓資料庫自己產生
            string copySql =
                $"COPY {tableName} ({string.Join(", ", columns)}) FROM STDIN (FORMAT BINARY)";
            try
            {
                using NpgsqlBinaryImporter writer = conn.BeginBinaryImport(copySql);
                foreach (T record in records)
                {
                    writer.StartRow(); // 開始一列
                    foreach (PropertyInfo p in props)
                    {
                        object? value = p.GetValue(record);
                        if (value is null)
                            writer.WriteNull(); // 對應資料庫 NULL
                        else
                            writer.Write(value, ToNpgsqlDbType(p.PropertyType)); // 二進位格式必須給明確型別
                    }
                }
                return writer.Complete(); // ⚠ 沒呼叫 Complete()，Dispose 時整批會被取消
            }
            finally
            {
                CloseConnection();
            }
        }

        // 把 C# 型別對應到 PostgreSQL 型別（依需要擴充）
        private static NpgsqlDbType ToNpgsqlDbType(Type t) =>
            (Nullable.GetUnderlyingType(t) ?? t) switch
            {
                var x when x == typeof(int) => NpgsqlDbType.Integer,
                var x when x == typeof(long) => NpgsqlDbType.Bigint,
                var x when x == typeof(string) => NpgsqlDbType.Varchar,
                var x when x == typeof(decimal) => NpgsqlDbType.Numeric,
                var x when x == typeof(bool) => NpgsqlDbType.Boolean,
                var x when x == typeof(byte[]) => NpgsqlDbType.Bytea,
                var x when x == typeof(DateTime) => NpgsqlDbType.TimestampTz, // Npgsql 6 起需傳入 DateTimeKind.Utc
                _ => throw new NotSupportedException($"尚未支援的型別：{t.Name}"),
            };
    }
}

using System;
using System.Collections.Generic;
using System.Text;
using Npgsql;

namespace AutoLot.Dal.BulkImport
{
    internal class MyDataReader<T>
    {
        public List<T> Records { get; set; }
        private readonly NpgsqlConnection _connection;
        private readonly string _schema;
        private readonly string _tableName; //PostgreSQL 預設schema是 "public"，不是 "dbo"
        private readonly PropertyInfo[] _propertyInfos;
        private readonly Dictionary<int, string> _nameDictionary;

        public MyDataReader(List<T> records)
        {
            Records = records;
            _propertyInfos = typeof(T).GetProperties();
            _nameDictionary = new Dictionary<int, string>();
        }

        public MyDataReader(
            List<T> records,
            NpgsqlConnection connection,
            string schema,
            string tableName
        )
        {
            Records = records;
            _propertyInfos = typeof(T).GetProperties();
            _connection = connection;
            _nameDictionary = new Dictionary<int, string>();
            _schema = schema;
            _tableName = tableName;
            DataTable schemaTable = GetSchemaTable();
            for (int x = 0; x < schemaTable?.Rows.Count; x++)
            {
                DataRow col = schemaTable.Rows[x];
                // PostgreSQL 傳回的欄位名稱是小寫（例如 "petname"），
                // 下方 GetValue 用 OrdinalIgnoreCase 比對屬性名稱，所以仍對得上 PetName 屬性
                var columnName = col.Field<string>("ColumnName");
                _nameDictionary.Add(x, columnName!);
            }
        }

        public DataTable GetSchemaTable()
        {
            using var schemaCommand = new NpgsqlCommand(
                $"SELECT * FROM {_schema}.{_tableName} ",
                _connection
            );
            using var reader = schemaCommand.ExecuteReader(CommandBehavior.SchemaOnly); // CommandBehavior.SchemaOnly：只取欄位資訊，不取資料
            return reader.GetSchemaTable()!;
        }
    }
}

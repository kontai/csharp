using System.Security.Cryptography;
using Microsoft.Extensions.Configuration;
using NpgsqlTypes;

namespace AutoLot.Dal.DataOperations; // 修正拼字：AutoLot

public class InventoryDal
{
    private readonly string _connectionString;
    private readonly NpgsqlDataSource _dataSource;

    // 不提供「寫死密碼」的無參數建構函式，強迫呼叫端傳入連線字串
    public InventoryDal(string connectionString) =>
        _connectionString =
            connectionString ?? throw new ArgumentNullException(nameof(connectionString));

    public InventoryDal(NpgsqlDataSource dataSource) => _dataSource = dataSource;

    private const string SelectSql =
        @"SELECT i.Id, i.MakeId, i.Color, i.PetName, m.Name AS Make
          FROM Inventory i
          INNER JOIN Makes m ON m.Id = i.MakeId";

    public List<CarViewModel> GetAllInventory()
    {
        // 每個方法自己建立、自己釋放連線；連線集區會重複利用底層連線，不會變慢
        //using var connection = new NpgsqlConnection(_connectionString);
        //connection.Open();
        //using var command = new NpgsqlCommand(SelectSql + " ORDER BY i.Id", connection);

        using var command = _dataSource.CreateCommand(SelectSql + " ORDER BY i.Id");
        using NpgsqlDataReader reader = command.ExecuteReader(); // 出例外也會被 using 關閉

        var inventory = new List<CarViewModel>();
        while (reader.Read())
        {
            inventory.Add(MapCar(reader));
        }
        return inventory;
    }

    public CarViewModel? GetCar(int id) // 找不到時回傳 null，所以標成 CarViewModel?
    {
        //using var connection = new NpgsqlConnection(_connectionString);
        //connection.Open();
        //using var command = new NpgsqlCommand(SelectSql + " WHERE i.Id = @id", connection);
        using var command = _dataSource.CreateCommand(SelectSql + " WHERE i.Id = @id");
        command.Parameters.Add("@id", NpgsqlDbType.Integer).Value = id; // 參數化查詢

        using NpgsqlDataReader reader = command.ExecuteReader();
        return reader.Read() ? MapCar(reader) : null; // 只讀一筆，用 if 不用 while
    }

    public int InsertAuto(Car car)
    {
        //using var connection = new NpgsqlConnection(_connectionString);
        //connection.Open();
        const string sql =
            @"INSERT INTO Inventory (MakeId, Color, PetName)
              VALUES (@makeId, @color, @petName)
                RETURNING Id";
        //using var command = new NpgsqlCommand(sql, connection);
        using var command = _dataSource.CreateCommand(sql);
        command.Parameters.Add("@makeId", NpgsqlDbType.Integer).Value = car.MakeId;
        command.Parameters.Add("@color", NpgsqlDbType.Varchar, 50).Value = car.Color;
        command.Parameters.Add("@petName", NpgsqlDbType.Varchar, 50).Value = car.PetName;

        return (int)command.ExecuteScalar()!; // 有 OUTPUT，所以用 ExecuteScalar 取新 Id
    }

    // 保留書中「三個參數」的版本，內部轉呼叫強型別版本
    public int InsertAuto(string color, int makeId, string petName) =>
        InsertAuto(
            new Car
            {
                Color = color,
                MakeId = makeId,
                PetName = petName,
            }
        );

    // 把「讀取器的一列」轉成 CarViewModel，避免在每個方法重複寫
    private static CarViewModel MapCar(NpgsqlDataReader reader) =>
        new()
        {
            Id = reader.GetInt32(reader.GetOrdinal("Id")),
            MakeId = reader.GetInt32(reader.GetOrdinal("MakeId")),
            Color = reader.GetString(reader.GetOrdinal("Color")),
            PetName = reader.GetString(reader.GetOrdinal("PetName")),
            Make = reader.GetString(reader.GetOrdinal("Make")),
        };

    public bool DeleteCar(int id)
    {
        //using var connection = new NpgsqlConnection(_connectionString);
        //connection.Open();
        //using var command = new NpgsqlCommand(sql, connection);
        using var command = _dataSource.CreateCommand("DELETE FROM inventory WHERE id=@id");
        command.Parameters.Add(new NpgsqlParameter<int>("id", id));
        try
        {
            return command.ExecuteNonQuery() > 0;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            throw new InvalidOperationException($"車子 {id} 已有訂單，無法刪除。", ex);
        }
        catch (PostgresException ex)
        {
            // 其他資料庫端錯誤
            Console.WriteLine($"Postgres 錯誤 [{ex.SqlState}]: {ex.MessageText}");
        }
        catch (NpgsqlException ex)
        {
            // 網路中斷、連線超時等非資料庫回傳的連線層級錯誤
            Console.WriteLine($"網路或連線層錯誤: {ex.Message}");
        }
        return false;
    }

    public void UpdateCarPetName(int id, string newPetName)
    {
        //var connection = new NpgsqlConnection(_connectionString);
        //connection.Open();

        //var command = new NpgsqlCommand(sql, connection);
        using var command = _dataSource.CreateCommand(
            "UPDATE inventory SET petname=@newPetName WHERE Id=@id"
        );
        //command.Parameters.AddWithValue("id", id);    //包裝成object
        //command.Parameters.AddWithValue("petname", newPetName); //包裝成object
        command.Parameters.Add(new NpgsqlParameter<int>("id", id));
        command.Parameters.Add(new NpgsqlParameter<string>("newPetName", newPetName));
        command.ExecuteNonQuery();
    }

    public string LookUpPetName(int carId)
    {
        var command = _dataSource.CreateCommand("CALL getpetname(@carId, NULL)");
        command.Parameters.Add(new NpgsqlParameter<int>("carId", carId));
        return command.ExecuteScalar() as string ?? "(查無此車)";
    }

    public async Task ProcessCreditRisk(bool throwEx, int customerId)
    {
        //開啟連線
        //await using var connection = new NpgsqlConnection(_connectionString);
        //connection.Open();

        await using var connection = _dataSource.OpenConnection();
        await connection.OpenAsync();

        // 首先，依據客戶 ID 查詢目前的姓名（識別字改小寫）
        string fName;
        string lName;
        string sql = "SELECT firstname, lastname FROM customers WHERE id = @customerId";
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = sql;
            command.Parameters.Add(
                new NpgsqlParameter
                {
                    ParameterName = "customerId",
                    Value = customerId,
                    NpgsqlDbType = NpgsqlDbType.Integer,
                    Direction = ParameterDirection.Input,
                }
            );

            using var dataReader = await command.ExecuteReaderAsync();
            if (!dataReader.Read())
            {
                //throw new InvalidOperationException($"查無客戶 {customerId}。");
                return; // 找不到客戶，直接回傳
            }
            fName = dataReader.GetString(0);
            lName = dataReader.GetString(1);
        } // ⚠ 讀取器必須在這裡關閉：Npgsql 沒有 MARS，同一條連線上不能讀取器還開著就執行下一個命令

        // 建立代表操作中每個步驟的命令物件
        using var cmdUpdate = new NpgsqlCommand(
            "UPDATE customers SET lastname = lastname || ' (CreditRisk) ' WHERE id = @customerId",
            connection
        );
        // 每個命令各自建立新的參數物件（一個參數物件不能同時屬於兩個參數集合）
        cmdUpdate.Parameters.Add(new NpgsqlParameter<int>("customerId", customerId));

        using var cmdInsert = new NpgsqlCommand(
            "INSERT INTO creditrisks (customerid, firstname, lastname) VALUES (@CustomerId, @FirstName, @LastName)",
            connection
        );
        cmdInsert.Parameters.Add(
            new NpgsqlParameter
            {
                ParameterName = "CustomerId",
                NpgsqlDbType = NpgsqlDbType.Integer,
                Value = customerId,
                Direction = ParameterDirection.Input,
            }
        );
        cmdInsert.Parameters.Add(
            new NpgsqlParameter
            {
                ParameterName = "FirstName",
                NpgsqlDbType = NpgsqlDbType.Varchar,
                Size = 50,
                Value = fName,
                Direction = ParameterDirection.Input,
            }
        );
        cmdInsert.Parameters.Add(
            new NpgsqlParameter
            {
                ParameterName = "LastName",
                NpgsqlDbType = NpgsqlDbType.Varchar,
                Size = 50,
                Value = lName,
                Direction = ParameterDirection.Input,
            }
        );

        /*

          隔離等級（Isolation Level）白話版

            等級	            白話	                    SQL Server 預設	PostgreSQL 預設
            ReadUncommitted	可以偷看別人還沒存檔的草稿		（PostgreSQL 會當成 ReadCommitted 處理）
            ReadCommitted	只看得到別人已經存檔的內容	✅           	✅
            RepeatableRead	我讀過的資料，交易結束前別人不能改
            Serializable	好像大家排隊一個一個執行
         *
         */
        await using NpgsqlTransaction? tx = await connection.BeginTransactionAsync();

        //新增儲有掀點
        // 步驟 1：一定要做
        using var insertMake = new NpgsqlCommand(
            "INSERT INTO Makes (Name) VALUES (N'Tesla')",
            connection,
            tx
        );
        await insertMake.ExecuteNonQueryAsync();
        await tx?.SaveAsync("insertMake"); // 儲存點
        try
        {
            // 把命令加入這個交易（Npgsql 不強制設定，但寫上可讀性較好)
            cmdInsert.Transaction = tx;
            cmdUpdate.Transaction = tx;

            //執行命今
            await cmdInsert.ExecuteNonQueryAsync();
            await cmdUpdate.ExecuteNonQueryAsync();

            //模擬錯誤
            if (throwEx)
            {
                throw new Exception("Sorry!  Database error! Tx failed...");
            }
            await tx.CommitAsync(); //認可交易
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.Message);
            // 任何錯誤都會復原交易
            // PostgreSQL 的交易一旦出錯就進入「已中止」狀態，必須 Rollback 才能繼續使用這條連線
            await tx?.RollbackAsync("insertMake"); // 只退回到旗子的位置：Rivian 取消，Tesla 保留
            await tx.CommitAsync(); // ← 記得補上這行：把「退回儲存點後的狀態」真正提交

            /*
             * await using 自動 DisposeAsync() → 因為這個交易從未被 Commit，
             * Npgsql 對整個交易做一次完整 Rollback → 連退回儲存點後還殘留的 Tesla 新增，也一起被撤銷了。
            */
        }
    }
}

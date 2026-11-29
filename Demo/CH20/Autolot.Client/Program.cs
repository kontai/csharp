using AutoLot.Dal.BulkImport;
using AutoLot.Dal.DataOperations;
using AutoLot.Dal.Models;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
// using AutoLot.Dal.BulkImport;   // 本章後面才會建立，先註解掉
using Npgsql;

// ── 主流程 ──────────────────────────────────────────────
var config = BuildConfiguration();
InventoryDal dal = CreateDal(config);

List<CarViewModel> cars = ShowAllCars(dal); // ① 列出所有車

CarViewModel? firstCar = ShowFirstCarByColor(dal, cars); // ② 找顏色排第一的車
if (firstCar is null)
{
    return;
}

TryDeleteCar(dal, 5); // ③ 刪除 5 號車：應該會失敗（Orders 有相關資料）
InsertAndDeleteTestCar(dal); // ④⑤ 新增測試車後再刪除，資料庫恢復原狀
ShowPetName(dal, firstCar.Id); // ⑥ 呼叫預存程序查暱稱
await FlagCustomer(dal); // ⑦ 模擬交易,標記顧客

Console.Write("Press enter to continue...");

// ── 設定與建立 DAL ──────────────────────────────────────

// 讀取 appsettings.json + 環境變數（密碼放在環境變數 Postgres__Password 或 SqlServer__Password）
static IConfiguration BuildConfiguration() =>
    new ConfigurationBuilder()
        .SetBasePath(AppContext.BaseDirectory)
        .AddJsonFile("appsettings.json", optional: false)
        .AddEnvironmentVariables()
        .Build();

// 依照你的 DAL 版本選擇其中一種寫法：
static InventoryDal CreateDal(IConfiguration config)
{
    // ── PostgreSQL 版 DAL（建構函式接受連線字串）──
    var csb = new Npgsql.NpgsqlConnectionStringBuilder(config["Postgres:ConnectionString"])
    {
        Password = config["Postgres:Password"],
    };
    //return new InventoryDal(csb.ConnectionString);

    // ── 如果你的 PostgreSQL 版 DAL 改成接受 NpgsqlDataSource（Npgsql 7 以上）──
    var dataSource = Npgsql.NpgsqlDataSource.Create(csb.ConnectionString);
    return new InventoryDal(dataSource); // dataSource 整個程式只建立一次

    //── SQL Server 版 DAL ──
    //var csb = new Microsoft.Data.SqlClient.SqlConnectionStringBuilder(config["SqlServer:ConnectionString"])
    //{ Password = config["SqlServer:Password"] };
    //return new InventoryDal(csb.ConnectionString);
}

// ── 輸出輔助 ────────────────────────────────────────────

static void PrintHeader(string title) =>
    Console.WriteLine($" ************** {title} ************** ");

static void PrintCar(CarViewModel? car) =>
    Console.WriteLine($"{car?.Id, -4}{car?.Make, -8}{car?.Color, -10}{car?.PetName}");

// ── 各功能 ──────────────────────────────────────────────

// ① 列出所有車
static List<CarViewModel> ShowAllCars(InventoryDal dal)
{
    List<CarViewModel> list = dal.GetAllInventory();
    PrintHeader("All Cars");
    Console.WriteLine($"{"Id", -4}{"Make", -8}{"Color", -10}Pet Name"); // 用對齊格式取代 \t
    foreach (var car in list)
    {
        PrintCar(car);
    }
    Console.WriteLine();
    return list;
}

// ② 找顏色排第一的車；顏色相同時再依 Id 排序，結果才固定
static CarViewModel? ShowFirstCarByColor(InventoryDal dal, List<CarViewModel> list)
{
    int firstId = list.OrderBy(x => x.Color).ThenBy(x => x.Id).Select(x => x.Id).First();
    CarViewModel? car = dal.GetCar(firstId);
    if (car is null)
    {
        Console.WriteLine($"找不到 Id = {firstId} 的車");
        return null;
    }
    PrintHeader("First Car By Color");
    PrintCar(car);
    return car;
}

// ③ 刪除指定車輛，失敗時印出錯誤訊息
static void TryDeleteCar(InventoryDal dal, int id)
{
    try
    {
        dal.DeleteCar(id);
        Console.WriteLine("Car deleted.");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"An exception occurred: {ex.Message}");
    }
}

// ④⑤ 新增：InsertAuto 直接傳回新 Id，不必再用暱稱回頭找；顯示後刪掉，資料庫恢復原狀
static void InsertAndDeleteTestCar(InventoryDal dal)
{
    int newId = dal.InsertAuto(
        new Car
        {
            Color = "Blue",
            MakeId = 5,
            PetName = "TowMonster",
        }
    );
    PrintHeader("New Car");
    PrintCar(dal.GetCar(newId));

    dal.DeleteCar(newId);
}

// ⑥ 呼叫預存程序查暱稱
static void ShowPetName(InventoryDal dal, int carId)
{
    var petName = dal.LookUpPetName(carId);
    PrintHeader("Look Up Pet Name");
    Console.WriteLine($"Car pet name: {petName}");
}

// 交易範例（目前主流程未呼叫）
static async Task FlagCustomer(InventoryDal dal)
{
    Console.WriteLine("***** Simple Transaction Example *****\n");
    // 一個讓交易成功或失敗的簡單方法。
    bool throwEx = true;
    Console.Write("Do you want to throw an exception (Y or N): ");
    var userAnswer = Console.ReadLine();
    if (
        string.IsNullOrEmpty(userAnswer)
        || userAnswer.Equals("N", StringComparison.OrdinalIgnoreCase)
    )
    {
        throwEx = false;
    }
    // 處理客戶 1 —— 輸入要移動的客戶 id。
    await dal.ProcessCreditRisk(throwEx, 1);
    Console.WriteLine("Check CreditRisk table for results");
}
void DoBulkCopy(InventoryDal dal)
{
    Console.WriteLine(" ************** Do Bulk Copy ************** ");
    var cars = new List<Car>
    {
        new Car()
        {
            Color = "Blue",
            MakeId = 1,
            PetName = "MyCar1",
        },
        new Car()
        {
            Color = "Red",
            MakeId = 2,
            PetName = "MyCar2",
        },
        new Car()
        {
            Color = "White",
            MakeId = 3,
            PetName = "MyCar3",
        },
        new Car()
        {
            Color = "Yellow",
            MakeId = 4,
            PetName = "MyCar4",
        },
    };
    ProcessBulkImport.ExecuteBulkImport(cars, "Inventory");
    List<CarViewModel> list = dal.GetAllInventory();
    Console.WriteLine(" ************** All Cars ************** ");
    Console.WriteLine("CarId\tMake\tColor\tPet Name");
    foreach (var itm in list)
    {
        Console.WriteLine($"{itm.Id}\t{itm.Make}\t{itm.Color}\t{itm.PetName}");
    }
    Console.WriteLine();
}

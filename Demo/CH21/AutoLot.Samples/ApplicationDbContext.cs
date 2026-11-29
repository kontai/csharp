using System;
using System.Collections.Generic;
using System.Text;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace AutoLot.Samples
{
    public class ApplicationDbContext : DbContext
    {
        //執行時期改用 DbContextOptions 設定 DbContext 實例，設計時期則用 IDesignTimeDbContextFactory 的實例
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> option)
            : base(option)
        {
            //在建構式裡訂閱事件
            SavingChanges += (sender, e) => Console.WriteLine("準備存檔");
            SavedChanges += (sender, e) => Console.WriteLine($"已儲存{e.EntitiesSavedCount}筆");
            SaveChangesFailed += (sender, e) => Console.WriteLine($"存檔失敗{e.Exception.Message}");

            SavingChanges += (sender, args) =>
            {
                Console.WriteLine(
                    $"Saving changes for {((DbContext)sender).Database.GetConnectionString()}"
                );
            };
            SavedChanges += (sender, args) =>
            {
                Console.WriteLine($"Saved {args.EntitiesSavedCount} entities");
            };
            SaveChangesFailed += (sender, args) =>
            {
                Console.WriteLine($"An exception occurred! {args.Exception.Message} entities");
            };
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Fluent API 的呼叫放在這裡
        }
    }

    public class ApplicationDbContextFactory : IDesignTimeDbContextFactory<ApplicationDbContext>
    {
        public ApplicationDbContext CreateDbContext(string[] args)
        {
            var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>();
            // PostgreSQL 連線字串格式；帳密為佔位值，請換成自己的開發環境設定
            var connectionString =
                "Host=localhost;Port=5432;Database=autolot_samples;Username=postgres";
            IConfiguration config = new ConfigurationBuilder().AddEnvironmentVariables().Build();
            NpgsqlConnectionStringBuilder connBuiler = new NpgsqlConnectionStringBuilder(
                connectionString
            );
            connBuiler.Password = config["Postgres:Password"];
            optionsBuilder.UseNpgsql(connBuiler.ConnectionString); // 對應 UseSqlServer(...)
            Console.WriteLine(connectionString);
            return new ApplicationDbContext(optionsBuilder.Options);
        }
    }
}

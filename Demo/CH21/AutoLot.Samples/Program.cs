Console.WriteLine("Fun with Entity Framework Core");
static void SampleSaveChanges()
{
    //工廠本來不是設計成這樣用的，不過這是示範程式碼 :-)
    var context = new ApplicationDbContextFactory().CreateDbContext(null);
    //做一些變更
    context.SaveChanges();
}

/*
 * EF Core 會把每次呼叫 SaveChanges() / SaveChangesAsync() 包在一個隱含交易中
 * 預設情況下，這個交易使用資料庫本身的隔離層級。如果需要更多控制，你可以讓衍生dbContext加入一個明確交易
 * */

static void TransactedSaveChanges()
{
    //工廠本來不是設計成這樣用的，不過這是示範程式碼 :-)
    var context = new ApplicationDbContextFactory().CreateDbContext(null);
    using var trans = context.Database.BeginTransaction();
    try
    {
        //新增、修改、刪除資料
        context.SaveChanges();
        trans.Commit();
    }
    catch (Exception ex)
    {
        trans.Rollback();
    }
}
static void UsingSavePoints()
{
    //工廠本來不是設計成這樣用的，不過這是示範程式碼 :-)
    var context = new ApplicationDbContextFactory().CreateDbContext(null);
    using var trans = context.Database.BeginTransaction();
    try
    {
        //新增、修改、刪除資料
        trans.CreateSavepoint("check point 1");
        context.SaveChanges();
        trans.Commit();
    }
    catch (Exception ex)
    {
        trans.RollbackToSavepoint("check point 1");
    }
}

//執行策略
static void TransactionWithExecutionStrategies()
{
    //工廠本來不是設計成這樣用的，不過這是示範程式碼 :-)
    var context = new ApplicationDbContextFactory().CreateDbContext(null);
    var strategy = context.Database.CreateExecutionStrategy();
    strategy.Execute(() =>
    {
        using var trans = context.Database.BeginTransaction();
        try
        {
            //actionToExecute();  // 要執行的動作
            trans.Commit();
            Console.WriteLine("Insert succeeded");
        }
        catch (Exception ex)
        {
            trans.Rollback();
            Console.WriteLine($"Insert failed: {ex.Message}");
        }
    });
}

global using System.ComponentModel.DataAnnotations;
global using System.ComponentModel.DataAnnotations.Schema;
global using AutoLot.Samples;
global using Microsoft.EntityFrameworkCore;
global using Microsoft.EntityFrameworkCore.ChangeTracking;
global using Microsoft.EntityFrameworkCore.Design;
global using Microsoft.EntityFrameworkCore.Metadata;
global using Microsoft.EntityFrameworkCore.Metadata.Builders;

/*
 Microsoft.EntityFrameworkCore：DbContext、DbSet
...ChangeTracking：EntityEntry、變更追蹤相關型別
...Design：IDesignTimeDbContextFactory（讓 CLI 工具能建立 DbContext）
...Metadata / ...Metadata.Builders：Fluent API 設定，例如 EntityTypeBuilder<T>
System.ComponentModel.DataAnnotations / ...Schema：屬性標註，例如 [Key]、[Required]、[Table]、[Column]

*/

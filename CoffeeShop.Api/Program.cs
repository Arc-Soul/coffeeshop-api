using CoffeeShop.Api.Data;
using CoffeeShop.Api.Services;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// 連線字串不寫在程式碼或 appsettings.json，開發時放在 user-secrets（不會進 Git）
var connectionString = builder.Configuration.GetConnectionString("CoffeeShop");
if (string.IsNullOrWhiteSpace(connectionString) && !EF.IsDesignTime)
{
    throw new InvalidOperationException(
        "找不到連線字串 ConnectionStrings:CoffeeShop。請用 dotnet user-secrets set 設定。");
}

builder.Services.AddDbContext<CoffeeShopDbContext>(options => options.UseSqlServer(connectionString));

// 快取：有設定 Redis 連線字串就用 Redis；沒有（例如本機 dotnet run）就退回記憶體快取，程式照樣能跑
var redisConnectionString = builder.Configuration.GetConnectionString("Redis");
if (!string.IsNullOrWhiteSpace(redisConnectionString))
{
    builder.Services.AddStackExchangeRedisCache(options => options.Configuration = redisConnectionString);
}
else
{
    builder.Services.AddDistributedMemoryCache();
}

// Scoped：每個 HTTP request 一個新的 OrderService（和 DbContext 的生命週期一致）
builder.Services.AddScoped<OrderService>();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();

var app = builder.Build();

// 只有 docker-compose 會打開這個設定：容器裡的資料庫是全新的，啟動時自動跑 Migration 建表
// 平常 dotnet run 和測試都不會執行（預設 false）
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    scope.ServiceProvider.GetRequiredService<CoffeeShopDbContext>().Database.Migrate();
}

// 放在流水線最前面：後面任何一關丟出沒預期到的例外，都會被它接住，轉成 ProblemDetails 格式的 500
// 開發環境不加，保留 .NET 自動開啟的詳細錯誤頁面，方便除錯
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler();
}

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                       // API 規格：/openapi/v1.json
    app.UseSwaggerUI(options =>             // 測試用網頁：/swagger
    {
        options.SwaggerEndpoint("/openapi/v1.json", "CoffeeShop API v1");
    });
}

// 每個回應都加上版本號，滾動更新時看得出這個請求是哪一版處理的
// 版本號由 Dockerfile 的 APP_VERSION 環境變數提供（docker build --build-arg APP_VERSION=1.1），沒設定就是 dev
var appVersion = app.Configuration["APP_VERSION"] ?? "dev";
app.Use(async (context, next) =>
{
    context.Response.Headers["X-App-Version"] = appVersion;
    await next();
});

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapControllers();

app.Run();

// 讓第 4 階段的整合測試（WebApplicationFactory）可以存取這個類別
public partial class Program;

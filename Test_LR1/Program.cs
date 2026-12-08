using System.Data.Common;
using Microsoft.AspNetCore.Authentication;
using Test_LR1.Game;
using Test_LR1.Hubs;
using Test_LR1.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Test_LR1.Data;

var builder = WebApplication.CreateBuilder(args);


var connectionString = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(connectionString))
{
    throw new InvalidOperationException(
        "Строка подключения ConnectionStrings:DefaultConnection не настроена. " +
        "Укажите её в appsettings, переменных окружения или user secrets.");
}

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseNpgsql(connectionString));

builder.Services.AddDefaultIdentity<IdentityUser>(options =>
{
    options.Password.RequireDigit = false;
    options.Password.RequiredLength = 6;
})
.AddEntityFrameworkStores<ApplicationDbContext>();

builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.HttpOnly = true;
    options.ExpireTimeSpan = TimeSpan.FromDays(7);
    options.SlidingExpiration = true;

    // Используется собственный RegistrationController, а не Razor Pages Identity.
    options.LoginPath = "/Registration/Login";
    options.LogoutPath = "/Registration/Logout";
    options.AccessDeniedPath = "/Registration/Login";
});

// Сбой одного background service не должен останавливать всё приложение.
// Ошибки при этом логируются внутри сервисов.
builder.Services.Configure<HostOptions>(options =>
{
    options.BackgroundServiceExceptionBehavior = BackgroundServiceExceptionBehavior.Ignore;
});

builder.Services.AddSignalR();

builder.Services.AddSingleton<IPlayerService, PlayerService>();
builder.Services.AddScoped<IPlayerRepository, PlayerRepositoryPostgress>();
builder.Services.AddHostedService<PlayerFlushService>();

builder.Services.AddSingleton<GameService>();
builder.Services.AddHostedService(sp => sp.GetRequiredService<GameService>());

// Add services to the container.
builder.Services.AddControllersWithViews();

builder.WebHost.UseUrls("http://0.0.0.0:7000", "https://0.0.0.0:7001");

// Cross-origin доступ выключен по умолчанию. При необходимости его можно
// включить явным списком origin-ов в конфигурации Cors:AllowedOrigins.
string[] allowedOrigins = builder.Configuration
    .GetSection("Cors:AllowedOrigins")
    .Get<string[]>() ?? Array.Empty<string>();

if (allowedOrigins.Length > 0)
{
    builder.Services.AddCors(options =>
    {
        options.AddPolicy("Configured", policy =>
        {
            policy.WithOrigins(allowedOrigins)
                  .AllowAnyMethod()
                  .AllowAnyHeader()
                  .AllowCredentials();
        });
    });
}

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

if (allowedOrigins.Length > 0)
{
    app.UseCors("Configured");
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

// Если PostgreSQL недоступен, cookie-аутентификация может выбросить
// исключение при проверке SecurityStamp ещё до контроллера. Не показываем
// 500, а аккуратно сбрасываем недействительную cookie и возвращаем на вход.
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex) when (IsDatabaseFailure(ex))
    {
        app.Logger.LogError(ex, "Операция прервана: база данных недоступна.");

        if (context.Response.HasStarted)
        {
            throw;
        }

        await context.SignOutAsync(IdentityConstants.ApplicationScheme);
        context.Response.Redirect("/Registration/Login?databaseUnavailable=1");
    }
});

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.MapHub<MouseControllerHub>("/MouseControllerHub");
app.MapHub<GameHub>("/GameHub");

static bool IsDatabaseFailure(Exception exception)
{
    return exception is DbException
        or DbUpdateException
        or TimeoutException
        || exception.InnerException is DbException;
}

app.Run();

public partial class Program { }

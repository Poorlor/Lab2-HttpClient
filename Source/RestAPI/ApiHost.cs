using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.IdentityModel.Tokens;
using OfficeOpenXml;
using RestAPI.Models;
using RestAPI.Abstractions;
using RestAPI.Models.Data;
using RestAPI.Models.Services;

namespace RestAPI;

public static class ApiHost
{
    public const string Address = "http://localhost:5251";

    public static WebApplication Build(string[]? args = null, string? contentRoot = null, string? url = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ApplicationName = typeof(ApiHost).Assembly.GetName().Name,
            ContentRootPath = contentRoot
        });
        if (url != null || string.IsNullOrEmpty(builder.Configuration["urls"]))
            builder.WebHost.UseUrls(url ?? Address);

        builder.Services.AddAuthorization();
        builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = AuthOptions.ISSUER,
                    ValidateAudience = true,
                    ValidAudience = AuthOptions.AUDIENCE,
                    ValidateLifetime = true,
                    IssuerSigningKey = AuthOptions.GetSymmetricSecurityKey(),
                    ValidateIssuerSigningKey = true
                };
            });

        builder.Services.AddSwaggerGen();
        builder.Services.AddControllers().AddApplicationPart(typeof(ApiHost).Assembly);
        builder.Services.AddEndpointsApiExplorer();
        builder.Services.AddSingleton<IMemoryCache>(new MemoryCache(new MemoryCacheOptions
        {
            TrackStatistics = true,
            SizeLimit = 50
        }));
        builder.Services.AddSingleton<CacheVersion>();

        builder.Services.AddDbContext<AppDbContext>(opt =>
            opt.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

        builder.Services.AddScoped<ICommonService<Employee, int>, EmployeesService>();
        builder.Services.AddScoped<ICommonService<Contract, string>, ContractsService>();
        builder.Services.AddScoped<ICommonService<Organization, (string, int)>, OrganizationsService>();
        builder.Services.AddScoped<EmployeesService>();
        builder.Services.AddScoped<ContractsService>();
        builder.Services.AddScoped<DeliveriesService>();
        builder.Services.AddScoped<OrganizationsService>();
        builder.Services.AddScoped<AuthService>();
        builder.Services.AddScoped<ReportsService, ReportsService>();
        builder.Services.AddScoped<ImportService, ImportService>();

        builder.Services.AddResponseCaching();

        ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
        var app = builder.Build();
        app.Use(async (http, next) =>
        {
            try
            {
                await next();
                if (http.Response.StatusCode < 300 && http.Request.Method is "POST" or "PUT" or "DELETE")
                    app.Services.GetRequiredService<CacheVersion>().Reset();
            }
            catch (Exception ex) when (ex is RuleException or DbUpdateException)
            {
                string message = ex is RuleException ? ex.Message : "Проверьте уникальность ключей и связанные записи.";
                app.Logger.LogWarning("Ошибка обработки данных {Message}", message);
                http.Response.StatusCode = ex is RuleException rule ? rule.Status : 409;
                await http.Response.WriteAsJsonAsync(new { message });
            }
        });
        app.UseRouting();
        app.UseAuthentication();
        app.UseAuthorization();
        app.UseResponseCaching();
        app.UseSwagger();
        app.UseSwaggerUI();
        app.MapControllers();
        app.MapGet("/", () => Results.Redirect("/swagger")).ExcludeFromDescription();
        return app;
    }

    public static async Task StartAsync(WebApplication app)
    {
        using (var scope = app.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await Bootstrap.Initialize(db);
        }

        await app.StartAsync();
    }
}

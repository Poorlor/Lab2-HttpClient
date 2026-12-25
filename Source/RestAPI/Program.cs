using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using OfficeOpenXml;
using RestAPI.Models;
using RestAPI.Models.Abstractions;
using RestAPI.Models.Data;
using RestAPI.Models.Services;

var builder = WebApplication.CreateBuilder(args);
System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("ru-RU");
if (string.IsNullOrEmpty(builder.Configuration["urls"]))
    builder.WebHost.UseUrls("http://localhost:5251");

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

builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "RestAPI — Научно-производственное предприятие", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });
    options.AddSecurityRequirement(doc => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", doc)] = []
    });
});
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSingleton<IMemoryCache>(new MemoryCache(new MemoryCacheOptions
{
    TrackStatistics = true,
    SizeLimit = 50
}));
builder.Services.AddSingleton<CacheVersion>();

var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Npp22");
Directory.CreateDirectory(folder);
var connection = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder
{
    DataSource = Path.Combine(folder, "enterprise.db"),
    ForeignKeys = true
};
builder.Services.AddDbContext<FirstDbContext>(opt => opt.UseSqlite(connection.ToString()));
builder.Services.AddScoped<ICommonService<Employee, int>, EmployeesService>();
builder.Services.AddScoped<ICommonService<Contract, string>, ContractsService>();
builder.Services.AddScoped<ICommonService<Organization, (string, int)>, OrganizationsService>();
builder.Services.AddScoped<AuthService, AuthService>();
builder.Services.AddScoped<ReportsService, ReportsService>();
builder.Services.AddScoped<ImportService, ImportService>();

builder.Services.AddResponseCaching();

ExcelPackage.LicenseContext = LicenseContext.NonCommercial;
var app = builder.Build();
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<FirstDbContext>();
    await Bootstrap.Initialize(db);
}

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
app.Run();

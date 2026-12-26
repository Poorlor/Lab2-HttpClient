using System.Globalization;
using Avalonia;
using Microsoft.AspNetCore.Builder;
using RestAPI;

namespace Npp;

internal static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
        using var client = new HttpClient { BaseAddress = new Uri(ApiHost.Address + "/api/") };
        WebApplication? server = null;
        bool started = false;

        try
        {
            try
            {
                server = ApiHost.Build(contentRoot: AppContext.BaseDirectory, url: ApiHost.Address);
                ApiHost.StartAsync(server).GetAwaiter().GetResult();
                started = true;
                App.Api = new ApiClient(client);
            }
            catch (Exception ex)
            {
                App.StartupError = ex.GetBaseException().Message;
            }

            AppBuilder.Configure<App>().UsePlatformDetect().WithInterFont().StartWithClassicDesktopLifetime(args);
        }
        finally
        {
            if (server != null)
                Task.Run(async () =>
                {
                    await using var app = server;
                    if (started) await app.StopAsync();
                }).GetAwaiter().GetResult();
        }
    }
}

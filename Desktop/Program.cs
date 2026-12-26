using System.Globalization;
using Microsoft.AspNetCore.Builder;
using RestAPI;

namespace Npp
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
            ApplicationConfiguration.Initialize();

            WebApplication? server = null;
            try
            {
                server = ApiHost.Build(contentRoot: AppContext.BaseDirectory, url: ApiHost.Address);
                Task.Run(() => ApiHost.StartAsync(server)).GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось запустить REST API.\r\n\r\n" + ex.Message,
                    "Учёт поставок", MessageBoxButtons.OK, MessageBoxIcon.Error);
                if (server != null)
                    Task.Run(async () => await server.DisposeAsync()).GetAwaiter().GetResult();
                return;
            }

            try
            {
                using var client = new HttpClient { BaseAddress = new Uri(ApiHost.Address + "/api/") };
                Application.Run(new MainForm(new ApiClient(client)));
            }
            finally
            {
                Task.Run(async () =>
                {
                    await using var app = server;
                    await app.StopAsync();
                }).GetAwaiter().GetResult();
            }
        }
    }
}

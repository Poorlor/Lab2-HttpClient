using System.Globalization;

namespace Npp
{
    internal static class Program
    {
        [STAThread]
        static void Main()
        {
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
            ApplicationConfiguration.Initialize();
            using var client = new HttpClient { BaseAddress = new Uri("http://localhost:5251/api/") };
            Application.Run(new MainForm(new ApiClient(client)));
        }
    }
}

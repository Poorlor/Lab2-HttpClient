using RestAPI;

System.Globalization.CultureInfo.DefaultThreadCurrentCulture = System.Globalization.CultureInfo.GetCultureInfo("ru-RU");
await using var app = ApiHost.Build(args);
await ApiHost.StartAsync(app);
await app.WaitForShutdownAsync();

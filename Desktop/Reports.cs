using Avalonia.Controls;
using Avalonia.Platform.Storage;
using RestAPI.Models;

namespace Npp;

public sealed partial class MainWindow
{
    readonly ComboBox table = new() { Width = 280 }, report = new() { Width = 280 }, chart = new() { Width = 350 };
    readonly TextBox log = new() { AcceptsReturn = true, IsReadOnly = true };
    readonly Border drawing = new();
    readonly TextBlock total = new(), prediction = new();

    void SetupReports()
    {
        SetPage(4, grids[4], Bar(report, ButtonOf("Сохранить PDF", () => Save("pdf", 1)),
            ButtonOf("Сохранить CSV", () => Save("csv", report.SelectedIndex + 5))), total);
        report.SelectionChanged += (_, _) => ShowReport();
        SetPage(5, drawing, Bar(chart, ButtonOf("Сохранить PNG", SaveImage)), prediction);
        chart.SelectionChanged += async (_, _) => await Redraw();
        Sections.SelectionChanged += async (_, e) => { if (e.Source == Sections) await Redraw(); };
        var exchange = new StackPanel
        {
            Children =
            {
                Bar(ButtonOf("Загрузить файлы…", Import), Label("CSV, Excel, JSON или XML")),
                Bar(Label("Выгрузить данные"), ButtonOf("Excel", () => Save("xlsx", 1)),
                    ButtonOf("JSON", () => Save("json", 1)), ButtonOf("XML", () => Save("xml", 1))),
                Bar(Label("Таблица"), table, ButtonOf("Сохранить CSV", () => Save("csv", table.SelectedIndex + 1))),
                Bar(Label("Журнал операций"))
            }
        };
        SetPage(6, log, exchange);
    }

    void SetupChoices(Overview overview)
    {
        report.ItemsSource = overview.Reports.Select(r => r.Name).ToArray();
        chart.ItemsSource = overview.Charts.Select(c => c.Title).ToArray();
        table.ItemsSource = new[] { "Сотрудники", "Договоры", "Поставки", "Организации" }.Concat(overview.Reports.Select(r => r.Name)).ToArray();
        report.SelectedIndex = chart.SelectedIndex = table.SelectedIndex = 0;
    }

    void ShowReport()
    {
        if (data is not { } current || report.SelectedIndex < 0) return;
        var selected = current.Reports[report.SelectedIndex];
        total.Text = selected.Total;
        SetColumns(4, selected.Headers);
        rows[4].AddRange(selected.Rows.Select(r => new Row(r, r)));
        ShowRows(4);
    }

    Task Redraw() => Safe(() =>
    {
        Draw();
        return Task.CompletedTask;
    });

    void Draw()
    {
        if (data is not { } current || Sections.SelectedIndex != 5 || chart.SelectedIndex < 0) return;
        int n = chart.SelectedIndex;
        drawing.Child = Charts.Build(current.Charts[n], n);
        prediction.Text = n == 2 && current.Contracts.Count > 0
            ? $"Прогноз на {current.ForecastMonth} по среднему за последние три месяца ряда — {current.Forecast} дог."
            : n == 3 ? "Интервалы окладов включают левую границу." : "";
    }

    async Task SaveImage()
    {
        if (data == null || drawing.Child is not { } view) return;
        string? path = await PickSave("png", (string?)chart.SelectedItem ?? "График");
        if (path != null) Charts.Save(view, path);
    }

    void Log(string message)
    {
        var line = $"{DateTime.Now:dd.MM.yyyy HH:mm:ss}   {message}{Environment.NewLine}";
        log.Text += line;
        var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Npp22");
        Directory.CreateDirectory(dir);
        File.AppendAllText(Path.Combine(dir, "exchange.log"), line);
    }

    async Task Import()
    {
        var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            AllowMultiple = true,
            FileTypeFilter = [new FilePickerFileType("Данные") { Patterns = ["*.csv", "*.xlsx", "*.json", "*.xml"] }]
        });
        if (files.Count == 0) return;
        if (!await Dialogs.Show(this, "Импорт", "Записи с совпадающими ключами обновятся. Контакты загруженных поставок заменят прежние. Продолжить?", true)) return;
        try
        {
            var paths = files.Select(f => f.TryGetLocalPath() ?? throw new InvalidOperationException("Выберите локальный файл.")).ToArray();
            Log(await api.Import(paths));
            await ResetFilters();
        }
        catch (Exception ex) { Log(ex.Message); throw; }
    }

    async Task<string?> PickSave(string format, string name)
    {
        var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            SuggestedFileName = name,
            DefaultExtension = format,
            FileTypeChoices = [new FilePickerFileType(format.ToUpperInvariant()) { Patterns = ["*." + format] }]
        });
        if (file == null) return null;
        return file.TryGetLocalPath() ?? throw new InvalidOperationException("Выберите локальный путь сохранения.");
    }

    async Task Save(string format, int number)
    {
        if (data == null || report.SelectedIndex < 0 || number < 1) return;
        var name = format == "pdf" ? report.SelectedItem : format == "csv" ? table.Items[number - 1] : "НПП";
        string? path = await PickSave(format, (string?)name ?? "НПП");
        if (path == null) return;
        await api.Export(format, number, report.SelectedIndex + 1, Query(), path);
        Log("Сохранён файл " + path);
    }

    string Query()
    {
        var fields = new List<string>();
        if (active.From.HasValue) fields.Add("from=" + active.From.Value.ToString("yyyy-MM-dd"));
        if (active.To.HasValue) fields.Add("to=" + active.To.Value.ToString("yyyy-MM-dd"));
        if (active.Equipment != null) fields.Add("equipment=" + Uri.EscapeDataString(active.Equipment));
        if (active.Country != null) fields.Add("country=" + Uri.EscapeDataString(active.Country));
        return string.Join("&", fields);
    }
}

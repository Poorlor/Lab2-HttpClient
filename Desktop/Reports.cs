using System.Globalization;
using RestAPI.Models;

namespace Npp
{
    public sealed partial class MainForm
    {
        readonly ComboBox table = ListBoxOf(285);
        readonly TextBox log = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill, BackColor = SystemColors.Window };
        void ShowReport()
        {
            if (!loaded) return;
            var current = data.Reports[report.SelectedIndex];
            total.Text = current.Total;
            SetColumns(grids[4], current.Headers);
            foreach (var row in current.Rows)
            {
                object[] values = row.Cast<object>().ToArray();
                for (int i = 0; i < values.Length; i++)
                    if (current.Headers[i] is "Оклад" or "Премия" or "Итого")
                        values[i] = decimal.Parse(row[i], CultureInfo.InvariantCulture);
                Add(grids[4], row, values);
            }
        }

        void Draw()
        {
            if (!loaded || tabs.SelectedIndex != 5) return;
            while (drawing.Controls.Count > 0) drawing.Controls[0].Dispose();
            int n = chart.SelectedIndex;
            drawing.Controls.Add(Charts.Build(data.Charts[n], n));
            prediction.Text = n == 2 && data.Contracts.Count > 0
                ? $"Прогноз на {data.ForecastMonth} по среднему за последние три месяца ряда — {data.Forecast} дог."
                : n == 3 ? "Интервалы окладов включают левую границу." : "";
        }
        void SaveImage()
        {
            using var dlg = new SaveFileDialog { FileName = chart.Text + ".png", Filter = "PNG (*.png)|*.png" };
            if (dlg.ShowDialog(this) == DialogResult.OK) Charts.Save(drawing.Controls[0], dlg.FileName);
        }
        void SetupExchange()
        {
            var page = tabs.TabPages[6];
            page.Controls.Add(log);
            page.Controls.Add(Bar(LabelOf("Журнал операций")));
            page.Controls.Add(Bar(LabelOf("Выгрузить данные"), ButtonOf("Excel", () => Save("xlsx", 1)),
                ButtonOf("JSON", () => Save("json", 1)), ButtonOf("XML", () => Save("xml", 1))));
            page.Controls.Add(Bar(LabelOf("Таблица"), table, ButtonOf("Сохранить CSV", () => Save("csv", table.SelectedIndex + 1))));
            page.Controls.Add(Bar(ButtonOf("Загрузить файлы…", Import), LabelOf("CSV, Excel, JSON или XML. Связанные файлы можно выбрать вместе.")));
        }
        void Log(string message)
        {
            var line = $"{DateTime.Now:dd.MM.yyyy HH:mm:ss}   {message}\r\n";
            log.AppendText(line);
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Npp22");
            Directory.CreateDirectory(dir);
            File.AppendAllText(Path.Combine(dir, "exchange.log"), line);
        }
        async Task Import()
        {
            using var dlg = new OpenFileDialog { Multiselect = true, Filter = "Данные (*.csv, *.xlsx, *.json, *.xml)|*.csv;*.xlsx;*.json;*.xml" };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            if (MessageBox.Show(this, "Записи с совпадающими ключами обновятся. Контакты загруженных поставок из таблицы организаций заменят прежние. Продолжить?",
                "Импорт", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
            try
            {
                string result = await api.Import(dlg.FileNames);
                Log(result);
                await ResetFilters();
            }
            catch (Exception ex) { Log(ex.Message); throw; }
        }
        async Task Save(string format, int number)
        {
            if (!loaded) return;
            var name = format == "pdf" ? report.Text : format == "csv" ? table.Items[number - 1]?.ToString() : "НПП";
            using var dlg = new SaveFileDialog { FileName = name + "." + format, Filter = $"{format.ToUpper()} (*.{format})|*.{format}" };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            await api.Export(format, number, report.SelectedIndex + 1, Query(), dlg.FileName);
            Log("Сохранён файл " + dlg.FileName);
        }
    }
}

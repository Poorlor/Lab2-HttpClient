using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using RestAPI.Models;

namespace Npp;

public sealed partial class MainWindow : Window
{
    public sealed record Row(object Item, object?[] Values);

    readonly ApiClient api = null!;
    readonly string[] equipmentTypes = ["АЦП NM с AM1", "АЦП NM без усилителя", "АЦП NM с U2", "АЦП NM с AM2"];
    readonly DataGrid[] grids = Enumerable.Range(0, 5).Select(_ => new DataGrid
    {
        IsReadOnly = true,
        AutoGenerateColumns = false,
        HeadersVisibility = DataGridHeadersVisibility.Column,
        SelectionMode = DataGridSelectionMode.Single,
        GridLinesVisibility = DataGridGridLinesVisibility.Horizontal
    }).ToArray();
    readonly List<Row>[] rows = Enumerable.Range(0, 5).Select(_ => new List<Row>()).ToArray();
    readonly TextBox[] searches = Enumerable.Range(0, 4).Select(_ => new TextBox { PlaceholderText = "Поиск по таблице", Width = 235 }).ToArray();
    readonly CalendarDatePicker from = new() { Width = 130, PlaceholderText = "Дата начала" };
    readonly CalendarDatePicker to = new() { Width = 130, PlaceholderText = "Дата конца" };
    readonly ComboBox equipment = new() { Width = 225 }, country = new() { Width = 90 };
    Filter active = new();
    Overview? data;
    bool loading;

    public MainWindow() => InitializeComponent();

    internal MainWindow(ApiClient api) : this()
    {
        this.api = api;
        FiltersHost.Content = Bar(Label("С"), from, Label("по"), to, Label("Оборудование"), equipment,
            Label("Страна"), country, ButtonOf("Применить", Apply), ButtonOf("Сбросить", ResetFilters));
        SwaggerButton.Click += async (_, _) => await Safe(() =>
        {
            Process.Start(new ProcessStartInfo(api.Swagger) { UseShellExecute = true });
            return Task.CompletedTask;
        });
        AlertsButton.Click += async (_, _) =>
        {
            if (data != null)
                await Dialogs.Show(this, "Срок исполнения в ближайшие 7 дней", string.Join(Environment.NewLine, data.Alerts));
        };
        for (int i = 0; i < 4; i++) SetupList(i);
        SetupReports();
        Opened += async (_, _) => await Safe(() => LoadData());
    }

    static TextBlock Label(string text) => new() { Text = text, VerticalAlignment = VerticalAlignment.Center };
    static WrapPanel Bar(params Control[] controls)
    {
        var panel = new WrapPanel { ItemSpacing = 8, LineSpacing = 4, Margin = new Thickness(0, 0, 0, 8) };
        panel.Children.AddRange(controls);
        return panel;
    }

    void SetPage(int index, Control body, Control toolbar, Control? footer = null)
    {
        var panel = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
        DockPanel.SetDock(toolbar, Dock.Top);
        panel.Children.Add(toolbar);
        if (footer != null)
        {
            DockPanel.SetDock(footer, Dock.Bottom);
            panel.Children.Add(footer);
        }
        panel.Children.Add(body);
        ((TabItem)Sections.Items[index]!).Content = panel;
    }

    async Task Safe(Func<Task> action)
    {
        try { await action(); }
        catch (Exception e)
        {
            if (IsVisible) await Dialogs.Show(this, "Учёт поставок", ApiClient.Describe(e));
        }
    }

    Button ButtonOf(string caption, Func<Task> action)
    {
        var button = new Button { Content = caption };
        button.Click += async (_, _) =>
        {
            button.IsEnabled = false;
            try { await Safe(action); }
            finally { button.IsEnabled = true; }
        };
        return button;
    }

    void SetupList(int index)
    {
        searches[index].TextChanged += (_, _) => ShowRows(index);
        grids[index].DoubleTapped += async (_, e) =>
        {
            if (e.Source is Control source && HasRowParent(source) && grids[index].SelectedItem is Row)
                await Safe(() => Edit(index, false));
        };
        SetPage(index, grids[index], Bar(ButtonOf(index == 2 ? "Новый договор" : "Добавить", () => Edit(index, true)),
            ButtonOf("Изменить", () => Edit(index, false)), ButtonOf("Удалить", () => Delete(index)),
            ButtonOf("Обновить", () => LoadData()), searches[index]));
    }

    static bool HasRowParent(Control source)
    {
        return Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<DataGridRow>(source, includeSelf: true) != null;
    }

    void ShowRows(int index)
    {
        string query = index < searches.Length ? searches[index].Text?.Trim() ?? "" : "";
        grids[index].ItemsSource = rows[index].Where(r => query.Length == 0 ||
            r.Values.Any(v => (v?.ToString() ?? "").Contains(query, StringComparison.CurrentCultureIgnoreCase))).ToList();
    }

    void SetColumns(int index, params string[] headers)
    {
        rows[index].Clear();
        var grid = grids[index];
        grid.ItemsSource = null;
        grid.Columns.Clear();
        for (int i = 0; i < headers.Length; i++)
        {
            string header = headers[i];
            bool wide = header is "Ф. И. О." or "Организация" or "Наименование" or "Сотрудник" or "Должность"
                or "Комментарий" or "Тип оборудования" or "Эл. почта" or "Адрес" or "Сайт" or "Телефон";
            var binding = new Binding($"Values[{i}]");
            if (header is "Оклад" or "Премия" or "Итого" or "За разработку") binding.StringFormat = "{0:N2}";
            grid.Columns.Add(new DataGridTextColumn
            {
                Header = header,
                Binding = binding,
                MinWidth = wide ? 150 : 84,
                Width = new DataGridLength(wide ? 2 : 1, DataGridLengthUnitType.Star)
            });
        }
    }

    void RefreshTables(Overview overview)
    {
        SetColumns(0, "Код", "Отдел", "Ф. И. О.", "Должность", "Оклад", "Премия", "Месяц");
        SetColumns(1, "Номер", "Организация", "Дата", "Срок", "Сотрудник", "Тип оборудования");
        SetColumns(2, "Договор", "Тип оборудования", "Комментарий", "Сотрудник", "За разработку");
        SetColumns(3, "Договор", "Страна", "Город", "Адрес", "Телефон", "Эл. почта", "Сайт");
        var names = overview.Employees.ToDictionary(e => e.Id, e => e.FullName);
        foreach (var e in overview.Employees)
            rows[0].Add(new Row(e, [e.Id, e.Department, e.FullName, e.Position, e.Salary, e.Bonus, e.Month]));
        foreach (var c in overview.Contracts)
        {
            var d = c.Delivery;
            rows[1].Add(new Row(c, [c.Number, c.Company, c.Signed, c.Due, names[d.EmployeeId], d.Equipment]));
            rows[2].Add(new Row(c, [c.Number, d.Equipment, d.Comment, names[d.EmployeeId], d.Award]));
            foreach (var o in d.Organizations.Where(x => active.Country == null || x.Country == active.Country))
                rows[3].Add(new Row(o, [o.Number, o.Country, o.City, o.Address, o.Phone, o.Email, o.Website]));
        }
        for (int i = 0; i < 4; i++) ShowRows(i);
        ShowReport();
        Draw();
        StatusLine.Text = $"Сотрудников {rows[0].Count}     Договоров {rows[1].Count}     Поставок {rows[2].Count}     Организаций {rows[3].Count}";
        AlertsButton.Content = $"Срок до 7 дней ({overview.Alerts.Length})";
        AlertsButton.IsVisible = overview.Alerts.Length > 0;
    }

    async Task LoadData(Filter? selection = null)
    {
        if (loading) return;
        loading = true;
        FiltersHost.IsEnabled = Sections.IsEnabled = false;
        StatusLine.Text = "Загрузка данных через REST API…";
        try
        {
            var next = selection ?? active;
            var result = await api.Read(next);
            if (!IsVisible) return;
            if (data == null) SetupChoices(result);
            data = result;
            active = next;
            if (active == new Filter())
            {
                equipment.ItemsSource = new[] { "Все типы" }.Concat(equipmentTypes.Concat(result.Contracts.Select(c => c.Delivery.Equipment)).Distinct()).ToArray();
                country.ItemsSource = new[] { "Все" }.Concat(result.Contracts.SelectMany(c => c.Delivery.Organizations).Select(o => o.Country).Distinct().Order()).ToArray();
                equipment.SelectedIndex = country.SelectedIndex = 0;
            }
            RefreshTables(result);
        }
        catch
        {
            StatusLine.Text = "Данные не обновлены. Нажмите «Обновить» для повторной загрузки.";
            throw;
        }
        finally
        {
            loading = false;
            FiltersHost.IsEnabled = Sections.IsEnabled = true;
        }
    }

    async Task Apply()
    {
        var start = ToDate(from.SelectedDate);
        var end = ToDate(to.SelectedDate);
        if (start > end) throw new InvalidOperationException("Проверьте границы периода.");
        await LoadData(new Filter(start, end,
            equipment.SelectedIndex > 0 ? (string?)equipment.SelectedItem : null,
            country.SelectedIndex > 0 ? (string?)country.SelectedItem : null));
    }

    internal static DateOnly? ToDate(DateTime? date) => date.HasValue ? DateOnly.FromDateTime(date.Value) : null;

    async Task ResetFilters()
    {
        await LoadData(new Filter());
        from.SelectedDate = to.SelectedDate = null;
    }

    object Selected(int i) => grids[i].SelectedItem is Row row ? row.Item : throw new InvalidOperationException("Выберите строку в таблице.");

    async Task Edit(int i, bool add)
    {
        if (data is not { } current) return;
        var item = add ? null : Selected(i);
        bool changed = i switch
        {
            0 => await Editor.EmployeeForm(this, api, (Employee?)item, current.Employees.Select(e => e.Id).DefaultIfEmpty().Max() + 1),
            3 => await Editor.OrganizationForm(this, api, current.Contracts, (Organization?)item),
            _ => await Editor.ContractForm(this, api, current, (Contract?)item, ((IEnumerable<string>?)equipment.ItemsSource ?? equipmentTypes).Skip(1).ToArray())
        };
        if (changed) await LoadData();
    }

    async Task Delete(int i)
    {
        var (path, question) = Selected(i) switch
        {
            Employee e => ("Employee/" + e.Id, $"Удалить сотрудника «{e.FullName}»?"),
            Contract c => ("Contract/" + Uri.EscapeDataString(c.Number), $"Удалить договор {c.Number}, его поставку и все связанные контакты?"),
            Organization o => ($"Organization/{Uri.EscapeDataString(o.Number)}/{o.SiteId}", $"Удалить организацию по адресу {o.City}, {o.Address}?"),
            _ => throw new InvalidOperationException("Выберите строку.")
        };
        if (!await Dialogs.Show(this, "Удаление", question, confirm: true)) return;
        await api.Send(path);
        await LoadData();
    }
}

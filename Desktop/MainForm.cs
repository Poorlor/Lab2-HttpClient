using System.Diagnostics;
using RestAPI.Models;
using RestAPI.Models.Services;

namespace Npp
{
    public sealed partial class MainForm : Form
    {
        readonly ApiClient api;
        Overview data = null!;
        readonly string[] equipmentTypes = ["АЦП NM с AM1", "АЦП NM без усилителя", "АЦП NM с U2", "АЦП NM с AM2"];
        readonly TabControl tabs = new() { Dock = DockStyle.Fill, Padding = new Point(13, 6) };
        readonly DataGridView[] grids = Enumerable.Range(0, 5).Select(_ => Grid()).ToArray();
        readonly ComboBox report = ListBoxOf(285), chart = ListBoxOf(355), equipment = ListBoxOf(220), country = ListBoxOf(82);
        readonly DateTimePicker from = Picker(), to = Picker();
        readonly Panel drawing = new() { Dock = DockStyle.Fill, BackColor = Color.White };
        readonly ToolStripStatusLabel status = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        readonly ToolStripStatusLabel alerts = new() { IsLink = true };
        readonly Label total = new() { Dock = DockStyle.Bottom, Height = 35, TextAlign = ContentAlignment.MiddleLeft };
        readonly Label prediction = new() { Dock = DockStyle.Bottom, Height = 34, TextAlign = ContentAlignment.MiddleLeft };
        Filter active = new();
        readonly FlowLayoutPanel filters;
        bool loading;
        string Query()
        {
            var fields = new List<string>();
            if (active.From.HasValue) fields.Add("from=" + active.From.Value.ToString("yyyy-MM-dd"));
            if (active.To.HasValue) fields.Add("to=" + active.To.Value.ToString("yyyy-MM-dd"));
            if (active.Equipment != null) fields.Add("equipment=" + Uri.EscapeDataString(active.Equipment));
            if (active.Country != null) fields.Add("country=" + Uri.EscapeDataString(active.Country));
            return string.Join("&", fields);
        }
        bool loaded;

        public MainForm(ApiClient api)
        {
            this.api = api;
            Text = "Новые аналитические системы — Учёт поставок ПО";
            Font = new Font("Segoe UI", 10);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(1140, 660);
            MinimumSize = new Size(990, 545);
            StartPosition = FormStartPosition.CenterScreen;
            var strip = new StatusStrip { SizingGrip = false };
            var swagger = new ToolStripStatusLabel("Swagger") { IsLink = true, Margin = new Padding(16, 3, 10, 3) };
            swagger.Click += (_, _) => Run(() => Process.Start(new ProcessStartInfo(api.Swagger) { UseShellExecute = true }));
            alerts.Click += (_, _) => ShowAlerts();
            strip.Items.AddRange([status, alerts, swagger]);
            foreach (string name in new[] { "Сотрудники", "Договоры", "Поставки", "Организации", "Отчёты", "Графики", "Импорт/Экспорт" })
                tabs.TabPages.Add(new TabPage(name) { Padding = new Padding(8), UseVisualStyleBackColor = true });
            for (int i = 0; i < 4; i++) SetupList(i);
            var reports = tabs.TabPages[4];
            reports.Controls.Add(grids[4]);
            reports.Controls.Add(total);
            reports.Controls.Add(Bar(report, ButtonOf("Сохранить PDF", () => Save("pdf", 1)),
                ButtonOf("Сохранить CSV", () => Save("csv", report.SelectedIndex + 5))));
            report.SelectedIndexChanged += (_, _) => ShowReport();
            var graphs = tabs.TabPages[5];
            graphs.Controls.Add(drawing);
            graphs.Controls.Add(prediction);
            graphs.Controls.Add(Bar(chart, ButtonOf("Сохранить PNG", () => { SaveImage(); return Task.CompletedTask; })));
            chart.SelectedIndexChanged += (_, _) => Run(Draw);
            tabs.SelectedIndexChanged += (_, _) => { if (loaded && tabs.SelectedIndex == 5) Run(Draw); };
            SetupExchange();
            filters = Bar(LabelOf("С"), from, LabelOf("по"), to, LabelOf("Оборудование"), equipment,
                LabelOf("Страна"), country, ButtonOf("Применить", Apply), ButtonOf("Сбросить", ResetFilters));
            filters.Padding = new Padding(6, 5, 0, 4);
            Controls.Add(tabs);
            Controls.Add(filters);
            Controls.Add(strip);
            Shown += async (_, _) => await Safe(() => LoadData(waitForServer: true));
        }

        static DateTimePicker Picker() => new() { Format = DateTimePickerFormat.Short, Width = 132, ShowCheckBox = true, Checked = false };
        static ComboBox ListBoxOf(int width) => new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = width };
        static Label LabelOf(string text) => new() { Text = text, AutoSize = true, Margin = new Padding(6, 7, 4, 0) };
        static FlowLayoutPanel Bar(params Control[] controls)
        {
            var panel = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = true, Padding = new Padding(0, 0, 0, 5) };
            panel.Controls.AddRange(controls);
            return panel;
        }
        static void Error(Exception e) => MessageBox.Show(ApiClient.Describe(e), "Учёт поставок", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        static void Run(Action action) { try { action(); } catch (Exception e) { Error(e); } }
        async Task Safe(Func<Task> action)
        {
            try { await action(); }
            catch (Exception e) { Error(e); }
        }
        Button ButtonOf(string name, Func<Task> action)
        {
            var b = new Button { Text = name, AutoSize = true, MinimumSize = new Size(85, 30), UseVisualStyleBackColor = true };
            b.Click += async (_, _) =>
            {
                b.Enabled = false;
                try { await Safe(action); }
                finally { b.Enabled = true; }
            };
            return b;
        }
        static DataGridView Grid()
        {
            var g = new DataGridView
            {
                Dock = DockStyle.Fill,
                AllowUserToAddRows = false,
                AllowUserToDeleteRows = false,
                ReadOnly = true,
                RowHeadersVisible = false,
                MultiSelect = false,
                SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                ColumnHeadersHeight = 34,
                BackgroundColor = SystemColors.Window,
                BorderStyle = BorderStyle.FixedSingle,
                GridColor = Color.FromArgb(224, 226, 228),
                CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal
            };
            g.RowTemplate.Height = 32;
            g.DefaultCellStyle.Padding = new Padding(4, 0, 4, 0);
            return g;
        }
        void SetupList(int index)
        {
            var tab = tabs.TabPages[index];
            var g = grids[index];
            var search = new TextBox { PlaceholderText = "Поиск по таблице", Width = 235 };
            search.TextChanged += (_, _) =>
            {
                g.CurrentCell = null;
                foreach (DataGridViewRow row in g.Rows)
                    row.Visible = row.Cells.Cast<DataGridViewCell>().Any(c => (c.Value?.ToString() ?? "").Contains(search.Text.Trim(), StringComparison.CurrentCultureIgnoreCase));
            };
            g.CellDoubleClick += async (_, e) => { if (e.RowIndex >= 0) await Safe(() => Edit(index, false)); };
            tab.Controls.Add(g);
            tab.Controls.Add(Bar(ButtonOf(index == 2 ? "Новый договор" : "Добавить", () => Edit(index, true)),
                ButtonOf("Изменить", () => Edit(index, false)), ButtonOf("Удалить", () => Delete(index)),
                ButtonOf("Обновить", () => LoadData()), search));
            g.Tag = search;
        }
        static void SetColumns(DataGridView grid, params string[] headers)
        {
            if (grid.Tag is TextBox search) search.Clear();
            grid.Rows.Clear();
            grid.Columns.Clear();
            foreach (var h in headers)
            {
                var col = new DataGridViewTextBoxColumn { HeaderText = h, Name = h, MinimumWidth = 80, SortMode = DataGridViewColumnSortMode.Automatic };
                if (h is "Ф. И. О." or "Организация" or "Наименование" or "Сотрудник" or "Должность" or "Комментарий" or "Тип оборудования" or "Эл. почта" or "Адрес")
                { col.MinimumWidth = 170; col.FillWeight = 195; }
                if (h is "Телефон" or "Сайт") col.MinimumWidth = 155;
                if (h is "Дата" or "Срок") col.MinimumWidth = 110;
                if (h is "Оклад" or "Премия" or "Итого" or "За разработку")
                { col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleRight; col.DefaultCellStyle.Format = "N2"; col.MinimumWidth = 104; }
                grid.Columns.Add(col);
            }
        }
        static void Add(DataGridView g, object item, params object[] values) => g.Rows[g.Rows.Add(values)].Tag = item;
        void RefreshTables()
        {
            SetColumns(grids[0], "Код", "Отдел", "Ф. И. О.", "Должность", "Оклад", "Премия", "Месяц");
            SetColumns(grids[1], "Номер", "Организация", "Дата", "Срок", "Сотрудник", "Тип оборудования");
            SetColumns(grids[2], "Договор", "Тип оборудования", "Комментарий", "Сотрудник", "За разработку");
            SetColumns(grids[3], "Договор", "Страна", "Город", "Адрес", "Телефон", "Эл. почта", "Сайт");
            var names = data.Employees.ToDictionary(e => e.Id, e => e.FullName);
            foreach (var e in data.Employees) Add(grids[0], e, e.Id, e.Department, e.FullName, e.Position, e.Salary, e.Bonus, e.Month);
            foreach (var c in data.Contracts)
            {
                var d = c.Delivery;
                Add(grids[1], c, c.Number, c.Company, c.Signed, c.Due.HasValue ? (object)c.Due.Value : null!, names[d.EmployeeId], d.Equipment);
                Add(grids[2], c, c.Number, d.Equipment, d.Comment ?? "", names[d.EmployeeId], d.Award);
                foreach (var o in d.Organizations.Where(x => active.Country == null || x.Country == active.Country))
                    Add(grids[3], o, o.Number, o.Country, o.City, o.Address, o.Phone, o.Email, o.Website ?? "");
            }
            ShowReport();
            if (tabs.SelectedIndex == 5) Run(Draw);
            status.Text = $"Сотрудников {data.Employees.Count}     Договоров {data.Contracts.Count}     Поставок {grids[2].RowCount}     Организаций {grids[3].RowCount}" +
                (active == new Filter() ? "" : "     Применён фильтр");
            alerts.Text = data.Alerts.Length > 0 ? "Срок до 7 дней (" + data.Alerts.Length + ")" : "";
        }
        void ShowAlerts()
        {
            if (data.Alerts.Length > 0) MessageBox.Show(this, string.Join(Environment.NewLine, data.Alerts), "Срок исполнения в ближайшие 7 дней", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        async Task LoadData(Filter? selection = null, bool waitForServer = false)
        {
            if (loading) return;
            loading = true;
            filters.Enabled = tabs.Enabled = false;
            UseWaitCursor = true;
            status.Text = "Загрузка данных через REST API…";
            try
            {
                var next = selection ?? active;
                var result = await api.Read(next, waitForServer);
                if (IsDisposed) return;
                data = result;
                active = next;
                if (!loaded)
                {
                    report.Items.AddRange(data.Reports.Select(r => r.Name).ToArray());
                    report.SelectedIndex = 0;
                    chart.Items.AddRange(data.Charts.Select(c => c.Title).ToArray());
                    chart.SelectedIndex = 0;
                    table.Items.AddRange(new[] { "Сотрудники", "Договоры", "Поставки", "Организации" }.Concat(data.Reports.Select(r => r.Name)).ToArray());
                    table.SelectedIndex = 0;
                    loaded = true;
                }
                if (active == new Filter())
                {
                    equipment.Items.Clear();
                    equipment.Items.Add("Все типы");
                    equipment.Items.AddRange(equipmentTypes.Concat(data.Contracts.Select(c => c.Delivery.Equipment)).Distinct().ToArray());
                    equipment.SelectedIndex = 0;
                    country.Items.Clear();
                    country.Items.Add("Все");
                    country.Items.AddRange(data.Contracts.SelectMany(c => c.Delivery.Organizations).Select(o => o.Country).Distinct().Order().ToArray());
                    country.SelectedIndex = 0;
                }
                RefreshTables();
            }
            catch
            {
                if (!IsDisposed) status.Text = "Данные не обновлены. Проверьте соединение и нажмите «Обновить».";
                throw;
            }
            finally
            {
                loading = false;
                if (!IsDisposed)
                {
                    filters.Enabled = tabs.Enabled = true;
                    UseWaitCursor = false;
                }
            }
        }

        async Task Apply()
        {
            if (from.Checked && to.Checked && from.Value.Date > to.Value.Date) throw new Exception("Проверьте границы периода.");
            await LoadData(new Filter(
                from.Checked ? DateOnly.FromDateTime(from.Value) : null,
                to.Checked ? DateOnly.FromDateTime(to.Value) : null,
                equipment.SelectedIndex > 0 ? equipment.Text : null,
                country.SelectedIndex > 0 ? country.Text : null));
        }
        async Task ResetFilters()
        {
            await LoadData(new Filter());
            from.Checked = to.Checked = false;
        }
        object Selected(int i) => grids[i].SelectedRows.Count > 0 ? grids[i].SelectedRows[0].Tag! : throw new Exception("Выберите строку в таблице.");
        async Task Edit(int i, bool add)
        {
            if (!loaded) return;
            var item = add ? null : Selected(i);
            var changed = i switch
            {
                0 => Editor.EmployeeForm(this, api, (Employee?)item, data.Employees.Select(e => e.Id).DefaultIfEmpty().Max() + 1),
                3 => Editor.OrganizationForm(this, api, data.Contracts, (Organization?)item),
                _ => Editor.ContractForm(this, api, data, (Contract?)item, equipment.Items.Cast<string>().Skip(1).ToArray())
            };
            if (changed) await LoadData();
        }
        async Task Delete(int i)
        {
            var item = Selected(i);
            var (path, question) = item switch
            {
                Employee e => ("Employee/" + e.Id, $"Удалить сотрудника «{e.FullName}»?"),
                Contract c => ("Contract/" + Uri.EscapeDataString(c.Number), $"Удалить договор {c.Number}, его поставку и все связанные контакты?"),
                Organization o => ($"Organization/{Uri.EscapeDataString(o.Number)}/{o.SiteId}", $"Удалить организацию по адресу {o.City}, {o.Address}?"),
                _ => throw new Exception("Выберите строку.")
            };
            if (MessageBox.Show(this, question, "Удаление", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            await api.Send(path);
            await LoadData();
        }
    }
}

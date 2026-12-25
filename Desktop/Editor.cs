using RestAPI.Models;
using RestAPI.Models.Services;

namespace Npp
{
    internal sealed class Editor : Form
    {
        readonly TableLayoutPanel fields = new() { AutoSize = true, Dock = DockStyle.Top, ColumnCount = 2, Padding = new Padding(8, 6, 8, 6) };
        readonly Panel scroll = new() { Dock = DockStyle.Fill, AutoScroll = true };
        readonly Button save = new() { Text = "Сохранить", AutoSize = true, MinimumSize = new Size(110, 32) };
        public Editor(string caption)
        {
            Text = caption;
            Font = new Font("Segoe UI", 10);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            fields.ColumnStyles.Add(new(SizeType.Absolute, 206));
            fields.ColumnStyles.Add(new(SizeType.Percent, 100));
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(6) };
            var cancel = new Button { Text = "Отмена", DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(96, 32) };
            buttons.Controls.AddRange([cancel, save]);
            AcceptButton = save;
            CancelButton = cancel;
            scroll.Controls.Add(fields);
            Controls.Add(scroll);
            Controls.Add(buttons);
            MinimumSize = new Size(520, 260);
            ClientSize = new Size(625, 440);
        }
        T Field<T>(string text, T input) where T : Control
        {
            var label = new Label { Text = text, AutoSize = true, Anchor = AnchorStyles.Left };
            input.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            input.Margin = new Padding(3, 4, 3, 4);
            fields.Controls.Add(label);
            fields.Controls.Add(input);
            return input;
        }
        TextBox Box(string name, string? value = "", bool readOnly = false) =>
            Field(name, new TextBox { Text = value ?? "", ReadOnly = readOnly });
        NumericUpDown Num(string name, decimal value, bool money = false, bool locked = false) =>
            Field(name, new NumericUpDown
            {
                Maximum = money ? 999999999999.99m : int.MaxValue,
                Minimum = money ? 0 : 1,
                Value = value,
                DecimalPlaces = money ? 2 : 0,
                ThousandsSeparator = money,
                Enabled = !locked
            });
        ComboBox Select(string name, string[] items, int selected, bool edit = false)
        {
            var result = Field(name, new ComboBox { DropDownStyle = edit ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList });
            result.Items.AddRange(items);
            if (items.Length > 0) result.SelectedIndex = Math.Max(0, selected);
            return result;
        }
        public bool Submit(IWin32Window owner, Func<Task> action)
        {
            ClientSize = new Size(645, Math.Min(WorkingAreaHeight(), Math.Max(225, fields.GetPreferredSize(new Size(618, 0)).Height + 75)));
            save.Click += async (_, _) =>
            {
                save.Enabled = false;
                try { await action(); DialogResult = DialogResult.OK; }
                catch (Exception e) { MessageBox.Show(this, ApiClient.Describe(e), "Проверьте данные", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                finally { save.Enabled = true; }
            };
            return ShowDialog(owner) == DialogResult.OK;
        }
        static int WorkingAreaHeight() => Math.Max(350, (Screen.PrimaryScreen?.WorkingArea.Height ?? 768) - 125);

        public static bool EmployeeForm(IWin32Window owner, ApiClient api, Employee? e, int next)
        {
            using var form = new Editor(e == null ? "Новый сотрудник" : "Изменение сотрудника");
            var id = form.Num("Код сотрудника", e?.Id ?? next, locked: e != null);
            var dept = form.Num("Код отдела", e?.Department ?? 101);
            var name = form.Box("Ф. И. О.", e?.FullName);
            var job = form.Box("Должность", e?.Position);
            var salary = form.Num("Оклад, ₽", e?.Salary ?? 0, true);
            var bonus = form.Num("Премия за месяц, ₽", e?.Bonus ?? 0, true);
            var month = form.Field("Месяц", new DateTimePicker
            {
                Format = DateTimePickerFormat.Custom,
                CustomFormat = "yyyy-MM",
                ShowUpDown = true,
                Value = e == null ? DateTime.Today : DateTime.ParseExact(e.Month + "-01", "yyyy-MM-dd", null)
            });
            return form.Submit(owner, async () =>
            {
                var person = new Employee
                {
                    Id = (int)id.Value,
                    Department = (int)dept.Value,
                    FullName = name.Text.Trim(),
                    Position = job.Text.Trim(),
                    Salary = salary.Value,
                    Bonus = bonus.Value,
                    Month = month.Value.ToString("yyyy-MM")
                };
                Rules.Validate(person);
                await api.Send(e == null ? "Employee" : "Employee/" + e.Id, person, e == null);
            });
        }

        Func<Organization> Contact(Organization? o)
        {
            var country = Box("Код страны", o?.Country ?? "RU");
            var city = Box("Город", o?.City);
            var address = Box("Адрес", o?.Address);
            var phone = Box("Телефон", o?.Phone);
            var email = Box("Электронная почта", o?.Email);
            var web = Box("Сайт (необязательно)", o?.Website);
            return () =>
            {
                var row = new Organization
                {
                    Country = country.Text.Trim(),
                    City = city.Text.Trim(),
                    Address = address.Text.Trim(),
                    Phone = phone.Text.Trim(),
                    Email = email.Text.Trim(),
                    Website = web.Text.Trim() == "" ? null : web.Text.Trim()
                };
                Rules.Validate(row);
                return row;
            };
        }

        public static bool OrganizationForm(IWin32Window owner, ApiClient api, List<Contract> contracts, Organization? o)
        {
            if (contracts.Count == 0) throw new Exception("Сначала создайте договор с поставкой.");
            using var form = new Editor(o == null ? "Добавление организации" : "Изменение организации");
            var number = form.Select("Поставка", contracts.Select(c => c.Number + "   " + c.Company).ToArray(), contracts.FindIndex(c => c.Number == o?.Number));
            number.Enabled = o == null;
            var read = form.Contact(o);
            return form.Submit(owner, () => api.Send("Organization/" + Uri.EscapeDataString(contracts[number.SelectedIndex].Number)
                + (o == null ? "" : "/" + o.SiteId), read(), o == null));
        }

        public static bool ContractForm(IWin32Window owner, ApiClient api, Overview data, Contract? old, string[] equipment)
        {
            if (data.Employees.Count == 0) throw new Exception("Сначала добавьте сотрудника.");
            using var form = new Editor(old == null ? "Новый договор и поставка" : "Договор и поставка — " + old.Number);
            var no = form.Box("Номер договора", old?.Number, old != null);
            var company = form.Box("Наименование организации", old?.Company);
            var date = form.Field("Дата заключения", new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                MaxDate = DateTime.Today,
                Value = old?.Signed.ToDateTime(TimeOnly.MinValue) ?? DateTime.Today
            });
            var due = form.Field("Срок исполнения", new DateTimePicker
            {
                Format = DateTimePickerFormat.Short,
                ShowCheckBox = true,
                Value = old?.Due?.ToDateTime(TimeOnly.MinValue) ?? DateTime.Today.AddDays(30),
                Checked = old?.Due != null
            });
            var emp = form.Select("Сотрудник", data.Employees.Select(e => e.FullName + " (" + e.Id + ")").ToArray(),
                data.Employees.FindIndex(e => e.Id == old?.Delivery.EmployeeId));
            var type = form.Select("Тип оборудования", equipment, 0, true);
            if (old != null) type.Text = old.Delivery.Equipment;
            var comment = form.Box("Комментарий", old?.Delivery.Comment);
            var developer = form.Field("ПО создано сотрудником", new CheckBox { Checked = old?.Delivery.Award > 0, AutoSize = true });
            var award = form.Num("Премия за разработку, ₽", old?.Delivery.Award ?? 0, true);
            award.Enabled = developer.Checked;
            developer.CheckedChanged += (_, _) => award.Enabled = developer.Checked;
            var contact = form.Contact(old?.Delivery.Organizations.FirstOrDefault());
            return form.Submit(owner, async () =>
            {
                if (developer.Checked && award.Value <= 0) throw new Exception("Укажите сумму премии за разработку.");
                var c = new Contract
                {
                    Number = no.Text.Trim(),
                    Company = company.Text.Trim(),
                    Signed = DateOnly.FromDateTime(date.Value),
                    Due = due.Checked ? DateOnly.FromDateTime(due.Value) : null,
                    Delivery = new()
                    {
                        Equipment = type.Text.Trim(),
                        EmployeeId = data.Employees[emp.SelectedIndex].Id,
                        Comment = comment.Text.Trim() == "" ? null : comment.Text.Trim(),
                        Award = developer.Checked ? award.Value : 0,
                        Organizations = [contact()]
                    }
                };
                if (old != null) c.Delivery.Organizations.AddRange(old.Delivery.Organizations.Skip(1));
                Rules.Bundle(c);
                await api.Send(old == null ? "Contract" : "Contract/" + Uri.EscapeDataString(old.Number), c, old == null);
            });
        }
    }
}

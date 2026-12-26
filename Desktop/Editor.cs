using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using RestAPI.Models;
using RestAPI.Models.Services;

namespace Npp
{
    internal sealed class Editor : Window
    {
        readonly Grid fields = new() { ColumnDefinitions = new ColumnDefinitions("205,*") };
        readonly Button save = new() { Content = "Сохранить", IsDefault = true, MinWidth = 110 };

        Editor(string caption)
        {
            Title = caption;
            Width = 645;
            Height = 470;
            MinHeight = 250;
            MinWidth = 500;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            ShowInTaskbar = false;
            var cancel = new Button { Content = "Отмена", IsCancel = true, MinWidth = 96 };
            cancel.Click += (_, _) => Close(false);
            Content = new DockPanel
            {
                Margin = new Thickness(12),
                Children =
                {
                    new StackPanel
                    {
                        [DockPanel.DockProperty] = Dock.Bottom,
                        Orientation = Orientation.Horizontal,
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Margin = new Thickness(0, 10, 0, 0),
                        Spacing = 8,
                        Children = { save, cancel }
                    },
                    new ScrollViewer { Content = fields }
                }
            };
        }

        T Field<T>(string text, T input) where T : Control
        {
            int row = fields.RowDefinitions.Count;
            fields.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            var label = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 8, 0) };
            Grid.SetRow(label, row);
            Grid.SetRow(input, row);
            Grid.SetColumn(input, 1);
            input.HorizontalAlignment = HorizontalAlignment.Stretch;
            input.Margin = new Thickness(0, 3);
            fields.Children.Add(label);
            fields.Children.Add(input);
            return input;
        }

        TextBox Box(string name, string? value = "", bool readOnly = false) =>
            Field(name, new TextBox { Text = value ?? "", IsReadOnly = readOnly });

        static string? OptionalText(TextBox box) => string.IsNullOrWhiteSpace(box.Text) ? null : box.Text.Trim();

        NumericUpDown Num(string name, decimal value, bool money = false, bool locked = false) =>
            Field(name, new NumericUpDown
            {
                Maximum = money ? 999999999999.99m : int.MaxValue,
                Minimum = money ? 0 : 1,
                Value = value,
                FormatString = money ? "0.00" : "0",
                IsEnabled = !locked
            });

        ComboBox Select(string name, string[] items, int selected) =>
            Field(name, new ComboBox { ItemsSource = items, SelectedIndex = Math.Max(0, selected) });

        Task<bool> Submit(Window owner, Func<Task> action)
        {
            Height = Math.Clamp(fields.RowDefinitions.Count * 42 + 82, 240, 560);
            var form = (DockPanel)Content!;
            save.Click += async (_, _) =>
            {
                form.IsEnabled = false;
                try { await action(); Close(true); }
                catch (Exception e)
                {
                    if (IsVisible) await Dialogs.Show(this, "Проверьте данные", ApiClient.Describe(e));
                }
                finally { form.IsEnabled = true; }
            };
            return ShowDialog<bool>(owner);
        }

        public static Task<bool> EmployeeForm(Window owner, ApiClient api, Employee? e, int next)
        {
            var form = new Editor(e == null ? "Новый сотрудник" : "Изменение сотрудника");
            var id = form.Num("Код сотрудника", e?.Id ?? next, locked: e != null);
            var dept = form.Num("Код отдела", e?.Department ?? 101);
            var name = form.Box("Ф. И. О.", e?.FullName);
            var job = form.Box("Должность", e?.Position);
            var salary = form.Num("Оклад, ₽", e?.Salary ?? 0, true);
            var bonus = form.Num("Премия за месяц, ₽", e?.Bonus ?? 0, true);
            var month = form.Box("Месяц (ГГГГ-ММ)", e?.Month ?? DateTime.Today.ToString("yyyy-MM"));
            return form.Submit(owner, async () =>
            {
                var person = new Employee
                {
                    Id = (int)(id.Value ?? 0),
                    Department = (int)(dept.Value ?? 0),
                    FullName = name.Text?.Trim() ?? "",
                    Position = job.Text?.Trim() ?? "",
                    Salary = salary.Value ?? 0,
                    Bonus = bonus.Value ?? 0,
                    Month = month.Text?.Trim() ?? ""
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
                    Country = country.Text?.Trim() ?? "",
                    City = city.Text?.Trim() ?? "",
                    Address = address.Text?.Trim() ?? "",
                    Phone = phone.Text?.Trim() ?? "",
                    Email = email.Text?.Trim() ?? "",
                    Website = OptionalText(web)
                };
                Rules.Validate(row);
                return row;
            };
        }

        public static Task<bool> OrganizationForm(Window owner, ApiClient api, List<Contract> contracts, Organization? o)
        {
            if (contracts.Count == 0) throw new Exception("Сначала создайте договор с поставкой.");
            var form = new Editor(o == null ? "Добавление организации" : "Изменение организации");
            var number = form.Select("Поставка", contracts.Select(c => c.Number + "   " + c.Company).ToArray(), contracts.FindIndex(c => c.Number == o?.Number));
            number.IsEnabled = o == null;
            var read = form.Contact(o);
            return form.Submit(owner, () => api.Send("Organization/" + Uri.EscapeDataString(contracts[number.SelectedIndex].Number)
                + (o == null ? "" : "/" + o.SiteId), read(), o == null));
        }

        public static Task<bool> ContractForm(Window owner, ApiClient api, Overview data, Contract? old, string[] equipment)
        {
            if (data.Employees.Count == 0) throw new Exception("Сначала добавьте сотрудника.");
            var form = new Editor(old == null ? "Новый договор и поставка" : "Договор и поставка — " + old.Number);
            var no = form.Box("Номер договора", old?.Number, old != null);
            var company = form.Box("Наименование организации", old?.Company);
            var date = form.Field("Дата заключения", new CalendarDatePicker
            {
                DisplayDateEnd = DateTime.Today,
                SelectedDate = old?.Signed.ToDateTime(TimeOnly.MinValue) ?? DateTime.Today
            });
            var due = form.Field("Срок исполнения", new CalendarDatePicker
            {
                SelectedDate = old?.Due?.ToDateTime(TimeOnly.MinValue)
            });
            var emp = form.Select("Сотрудник", data.Employees.Select(e => e.FullName + " (" + e.Id + ")").ToArray(),
                data.Employees.FindIndex(e => e.Id == old?.Delivery.EmployeeId));
            var type = form.Field("Тип оборудования", new AutoCompleteBox
            {
                ItemsSource = equipment,
                Text = old?.Delivery.Equipment ?? equipment.FirstOrDefault(),
                MinimumPrefixLength = 0
            });
            var comment = form.Box("Комментарий", old?.Delivery.Comment);
            var developer = form.Field("ПО создано сотрудником", new CheckBox { IsChecked = old?.Delivery.Award > 0 });
            var award = form.Num("Премия за разработку, ₽", old?.Delivery.Award ?? 0, true);
            award.IsEnabled = developer.IsChecked == true;
            developer.IsCheckedChanged += (_, _) => award.IsEnabled = developer.IsChecked == true;
            var contact = form.Contact(old?.Delivery.Organizations.FirstOrDefault());
            return form.Submit(owner, async () =>
            {
                if (developer.IsChecked == true && (award.Value ?? 0) <= 0) throw new Exception("Укажите сумму премии за разработку.");
                var c = new Contract
                {
                    Number = no.Text?.Trim() ?? "",
                    Company = company.Text?.Trim() ?? "",
                    Signed = MainWindow.ToDate(date.SelectedDate) ?? throw new InvalidOperationException("Укажите дату заключения."),
                    Due = MainWindow.ToDate(due.SelectedDate),
                    Delivery = new()
                    {
                        Equipment = type.Text?.Trim() ?? "",
                        EmployeeId = data.Employees[emp.SelectedIndex].Id,
                        Comment = OptionalText(comment),
                        Award = developer.IsChecked == true ? award.Value ?? 0 : 0,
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

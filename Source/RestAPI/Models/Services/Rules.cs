using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace RestAPI.Models.Services
{
    public static class Rules
    {
        static void Check(object value)
        {
            var list = new List<ValidationResult>();
            if (!Validator.TryValidateObject(value, new ValidationContext(value), list, true))
            {
                var name = list[0].MemberNames.FirstOrDefault() switch
                {
                    "Id" => "Код сотрудника",
                    "Department" => "Код отдела",
                    "FullName" => "Ф. И. О.",
                    "Position" => "Должность",
                    "Month" => "Месяц",
                    "Number" => "Номер договора",
                    "Company" => "Наименование организации",
                    "EmployeeId" => "Сотрудник",
                    "Equipment" => "Тип оборудования",
                    "Country" => "Код страны",
                    "City" => "Город",
                    "Address" => "Адрес",
                    "Phone" => "Телефон",
                    "Email" => "Электронная почта",
                    "Website" => "Сайт",
                    "Comment" => "Комментарий",
                    _ => "Поставка"
                };
                throw new RuleException($"Заполните поле «{name}» и проверьте его формат.");
            }
        }

        static void Money(decimal amount, string name)
        {
            if (amount < 0 || amount >= 1_000_000_000_000m || decimal.Round(amount, 2) != amount)
                throw new RuleException(name + " должна быть неотрицательной суммой с точностью до копеек.");
        }

        public static void Validate(Employee e)
        {
            Check(e);
            if (e.Salary <= 0) throw new RuleException("Оклад должен быть больше нуля.");
            Money(e.Salary, "Сумма оклада");
            Money(e.Bonus, "Премия");
            if (!DateOnly.TryParseExact(e.Month + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                throw new RuleException("Месяц указывается в формате ГГГГ-ММ.");
        }
        public static void Validate(Organization o)
        {
            Check(o);
            o.Country = o.Country.ToUpperInvariant();
            if (!System.Text.RegularExpressions.Regex.IsMatch(o.Email, @"^[^@\s]+@[^@\s.]+(?:\.[^@\s.]+)+$"))
                throw new RuleException("Неверный адрес электронной почты.");
        }
        public static void Validate(Delivery d)
        {
            Check(d);
            Money(d.Award, "Премия за разработку");
        }
        public static void Validate(Contract c)
        {
            Check(c);
            if (c.Number is "." or "..") throw new RuleException("Проверьте номер договора.");
            if (c.Signed == default || c.Signed > DateOnly.FromDateTime(DateTime.Today))
                throw new RuleException("Задайте дату договора не позднее сегодняшней.");
            if (c.Due < c.Signed) throw new RuleException("Срок исполнения раньше даты заключения.");
        }
        public static void Bundle(Contract c)
        {
            Validate(c);
            var d = c.Delivery;
            Validate(d);
            if (d.Number != "" && d.Number != c.Number) throw new RuleException("Номера поставки и договора не совпадают.");
            d.Number = c.Number;
            if (d.Organizations.Count == 0) throw new RuleException("Поставка должна иметь хотя бы одну организацию.");
            int n = 0;
            foreach (var o in d.Organizations)
            {
                if (o == null) throw new RuleException("Пустая организация.");
                Validate(o);
                if (o.Number != "" && o.Number != c.Number) throw new RuleException("Организация относится к другой поставке.");
                o.Number = c.Number;
                o.SiteId = ++n;
            }
        }
    }
}

using System.Globalization;
using RestAPI.Models.Abstractions;

namespace RestAPI.Models.Services
{
    public class ReportsService
    {
        private readonly ICommonService<Employee, int> employees;
        private readonly ICommonService<Contract, string> contracts;

        public ReportsService(ICommonService<Employee, int> _employees, ICommonService<Contract, string> _contracts)
        {
            employees = _employees;
            contracts = _contracts;
        }

        static string Amount(decimal x) => x.ToString("0.00", CultureInfo.InvariantCulture);
        static string Date(DateOnly x) => x.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        static string Month(DateOnly x) => x.ToString("yyyy-MM", CultureInfo.InvariantCulture);

        public async Task<Overview> Get(Filter f)
        {
            var people = await employees.GetAll();
            var all = await contracts.GetAll();
            return Calculate(people.ToList(), all.ToList(), f);
        }

        public static Overview Calculate(List<Employee> people, List<Contract> all, Filter f)
        {
            if (f.From > f.To) throw new RuleException("Начало периода позже окончания.");
            var byId = people.ToDictionary(e => e.Id);
            bool Match(Organization o) => string.IsNullOrWhiteSpace(f.Country) ||
                string.Equals(o.Country, f.Country.Trim(), StringComparison.OrdinalIgnoreCase);
            var items = all.Where(c => !(c.Signed < f.From || c.Signed > f.To)
                && (string.IsNullOrWhiteSpace(f.Equipment) || c.Delivery.Equipment == f.Equipment)
                && c.Delivery.Organizations.Any(Match)).ToList();
            var groups = items.ToLookup(c => c.Delivery.EmployeeId);
            var orgs = items.SelectMany(c => c.Delivery.Organizations.Where(Match)).ToList();
            var types = items.GroupBy(c => c.Delivery.Equipment).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).ToList();
            var quiet = people.Where(e => !groups.Contains(e.Id)).ToList();
            var total = people.Sum(e => e.Salary + e.Bonus) + items.Sum(c => c.Delivery.Award);
            var reports = new List<Table>
            {
                new("Сводка по сотрудникам",["Ф. И. О.","Должность","Оклад","Премия","Договоры","Итого"],
                  people.Select(e=> {
                      var bonus=e.Bonus+groups[e.Id].Sum(c=>c.Delivery.Award);
                      return new[]{e.FullName,e.Position,Amount(e.Salary),Amount(bonus),groups[e.Id].Count().ToString(),Amount(e.Salary+bonus)};
                  }).ToList(),$"Сотрудников {people.Count}    •    Договоров {items.Count}    •    Всего {total:N2} ₽"),
                new("Сводка по поставкам",["Тип оборудования","Договоры","Организации"],
                  types.Select(g=>new[]{g.Key,g.Count().ToString(),g.Sum(c=>c.Delivery.Organizations.Count(Match)).ToString()}).ToList(),
                  $"Поставок {items.Count}    •    Организаций {orgs.Count}"),
                new("Реестр договоров",["Номер","Организация","Дата","Сотрудник","Тип оборудования","Комментарий"],
                  items.Select(c=>new[]{c.Number,c.Company,Date(c.Signed),byId[c.Delivery.EmployeeId].FullName,c.Delivery.Equipment,c.Delivery.Comment??""}).ToList(),
                  $"Всего договоров {items.Count}"),
                new("Неактивные сотрудники",["Код","Ф. И. О.","Отдел","Должность"],
                  quiet.Select(e=>new[]{e.Id.ToString(),e.FullName,e.Department.ToString(),e.Position}).ToList(),
                  $"Без договоров в выборке {quiet.Count} из {people.Count}"),
                new("География поставок",["Страна","Город","Договоры","Организации"],
                  orgs.GroupBy(o=>(o.Country,o.City)).OrderBy(g=>g.Key.Country).ThenBy(g=>g.Key.City)
                  .Select(g=>new[]{g.Key.Country,g.Key.City,g.Select(o=>o.Number).Distinct().Count().ToString(),g.Count().ToString()}).ToList(),
                  $"Стран {orgs.Select(o=>o.Country).Distinct().Count()}    •    Организаций {orgs.Count}")
            };
            var months = new SortedDictionary<string, int>();
            if (items.Count > 0)
            {
                var start = items.Min(c => c.Signed);
                var end = items.Max(c => c.Signed);
                for (var d = new DateOnly(start.Year, start.Month, 1); d <= end; d = d.AddMonths(1)) months[Month(d)] = 0;
                foreach (var c in items) months[Month(c.Signed)]++;
            }
            var forecast = months.Count == 0 ? 0 : (int)Math.Round(months.Values.TakeLast(3).Average(), MidpointRounding.AwayFromZero);
            var next = Month((items.Count > 0 ? items.Max(x => x.Signed) : DateOnly.FromDateTime(DateTime.Today)).AddMonths(1));
            var bins = new SortedDictionary<decimal, int>();
            if (people.Count > 0)
            {
                var min = people.Min(e => e.Salary);
                var max = people.Max(e => e.Salary);
                var step = Math.Max(5000, decimal.Ceiling((max - min) / 30000) * 5000);
                for (var n = decimal.Floor(min / step) * step; n <= max; n += step) bins[n] = 0;
                foreach (var e in people) bins[decimal.Floor(e.Salary / step) * step]++;
            }
            List<ChartData> charts = [
              new("Договоры по сотрудникам","Сотрудник","Договоры",people.Select(e=>e.FullName.Split(' ')[0]+" · "+e.Id).ToArray(),
                  people.Select(e=>(double)groups[e.Id].Count()).ToArray()),
              new("Доли поставок по типу оборудования","Оборудование","Доля, %",
                  types.Select(g=>g.Key).ToArray(),types.Select(g=>Math.Round(100d*g.Count()/items.Count,2)).ToArray()),
              new("Динамика заключения договоров","Месяц","Договоры",months.Keys.ToArray(),months.Values.Select(i=>(double)i).ToArray()),
              new("Распределение окладов","Нижняя граница интервала, ₽","Сотрудники",
                  bins.Keys.Select(x=>x.ToString("N0")).ToArray(),bins.Values.Select(x=>(double)x).ToArray())
            ];
            var today = DateOnly.FromDateTime(DateTime.Today);
            var alerts = all.Where(c => c.Due >= today && c.Due <= today.AddDays(7)).OrderBy(c => c.Due)
                .Select(c => $"{c.Number}   {c.Company}   до {c.Due:dd.MM.yyyy}").ToArray();
            return new(people, items, reports, charts, forecast, next, alerts);
        }

        public static List<Table> Data(Overview overview, string? country = null)
        {
            var items = overview.Contracts;
            return [
                new("Сотрудники",["код_сотрудника","код_отдела","фио","должность","оклад","премия","месяц"],
                    overview.Employees.Select(e=>new[]{e.Id.ToString(),e.Department.ToString(),e.FullName,e.Position,Amount(e.Salary),Amount(e.Bonus),e.Month}).ToList()),
                new("Договоры",["номер_договора","наименование_организации","дата_заключения","срок_исполнения"],
                    items.Select(c=>new[]{c.Number,c.Company,Date(c.Signed),c.Due.HasValue?Date(c.Due.Value):""}).ToList()),
                new("Поставки",["номер_договора","тип_оборудования","комментарий","код_сотрудника","премия_за_разработку"],
                    items.Select(c=>new[]{c.Number,c.Delivery.Equipment,c.Delivery.Comment??"",c.Delivery.EmployeeId.ToString(),Amount(c.Delivery.Award)}).ToList()),
                new("Организации",["номер_договора","код_страны","город","адрес","телефон","e_mail","web_site"],
                    items.SelectMany(c=>c.Delivery.Organizations).Where(o=>string.IsNullOrWhiteSpace(country)||o.Country==country.ToUpperInvariant())
                      .Select(o=>new[]{o.Number,o.Country,o.City,o.Address,o.Phone,o.Email,o.Website??""}).ToList())
            ];
        }
    }
}

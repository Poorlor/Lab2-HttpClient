using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Xml;
using System.Xml.Linq;
using Microsoft.EntityFrameworkCore;
using Microsoft.VisualBasic.FileIO;
using OfficeOpenXml;
using RestAPI.Models.Data;

namespace RestAPI.Models.Services
{
    public class ImportService
    {
        private readonly FirstDbContext db;

        public ImportService(FirstDbContext _db)
        {
            this.db = _db;
        }

        static readonly string[] Names = ["сотрудники", "договоры", "поставки", "организации"];
        readonly Dictionary<int, Employee> people = [];
        readonly Dictionary<string, Contract> contracts = [];
        readonly Dictionary<string, Delivery> deliveries = [];
        readonly Dictionary<string, List<Organization>> contacts = [];
        readonly Dictionary<string, string> source = [];
        readonly HashSet<string> keepDue = [], keepAward = [];
        readonly List<string> errors = [];
        string file = "";
        static string Key(string value) => value.Trim().ToLowerInvariant().Replace(' ', '_');
        static string Detect(IEnumerable<string> headers) =>
            headers.Contains("фио") ? Names[0] : headers.Contains("дата_заключения") ? Names[1] :
            headers.Contains("тип_оборудования") ? Names[2] : headers.Contains("код_страны") ? Names[3] :
            throw new RuleException("Неизвестный набор столбцов.");
        void Add(string group, int index, Dictionary<string, string> fields)
        {
            string loc = $"{file}, {group}, строка {index}";
            string S(string key) => fields.GetValueOrDefault(key, "").Trim();
            int I(string key) => int.TryParse(S(key), out var n) && n > 0 ? n : throw new RuleException($"Поле «{key}» должно быть целым положительным числом.");
            decimal M(string key) => decimal.TryParse(S(key).Replace(',', '.'), NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign,
                CultureInfo.InvariantCulture, out var m) ? m : throw new RuleException($"Неверная сумма в поле «{key}».");
            DateOnly D(string key) => DateOnly.TryParseExact(S(key), ["yyyy-MM-dd", "dd.MM.yyyy"], CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var d) ? d : throw new RuleException($"Неверная дата в поле «{key}».");
            string? Opt(string k) => S(k) == "" ? null : S(k);
            try
            {
                string no = S("номер_договора");
                if (group != Names[0] && no == "") throw new RuleException("Не указан номер договора.");
                var duplicate = new RuleException("Повтор ключа в загружаемых строках.");
                switch (group)
                {
                    case "сотрудники":
                        var e = new Employee
                        {
                            Id = I("код_сотрудника"),
                            Department = I("код_отдела"),
                            FullName = S("фио"),
                            Position = S("должность"),
                            Salary = M("оклад"),
                            Bonus = M("премия"),
                            Month = S("месяц")
                        };
                        Rules.Validate(e);
                        if (!people.TryAdd(e.Id, e)) throw duplicate;
                        break;
                    case "договоры":
                        var c = new Contract
                        {
                            Number = no,
                            Company = S("наименование_организации"),
                            Signed = D("дата_заключения"),
                            Due = Opt("срок_исполнения") == null ? null : D("срок_исполнения"),
                            Delivery = new()
                        };
                        Rules.Validate(c);
                        if (!contracts.TryAdd(no, c)) throw duplicate;
                        if (!fields.ContainsKey("срок_исполнения")) keepDue.Add(no);
                        break;
                    case "поставки":
                        var s = new Delivery
                        {
                            Number = no,
                            EmployeeId = I("код_сотрудника"),
                            Equipment = S("тип_оборудования"),
                            Comment = Opt("комментарий"),
                            Award = Opt("премия_за_разработку") == null ? 0 : M("премия_за_разработку")
                        };
                        Rules.Validate(s);
                        if (!deliveries.TryAdd(no, s)) throw duplicate;
                        if (!fields.ContainsKey("премия_за_разработку")) keepAward.Add(no);
                        break;
                    case "организации":
                        var o = new Organization
                        {
                            Number = no,
                            Country = S("код_страны"),
                            City = S("город"),
                            Address = S("адрес"),
                            Phone = S("телефон"),
                            Email = S("e_mail"),
                            Website = Opt("web_site")
                        };
                        Rules.Validate(o);
                        if (!contacts.ContainsKey(no)) contacts[no] = [];
                        contacts[no].Add(o);
                        break;
                    default: throw new RuleException("Неизвестная таблица.");
                }
                source[group + no] = loc;
            }
            catch (RuleException ex) { errors.Add(loc + " — " + ex.Message); }
        }
        public void Read(string name, Stream stream)
        {
            file = Path.GetFileName(name);
            try
            {
                switch (Path.GetExtension(file).ToLowerInvariant())
                {
                    case ".json":
                        using (var doc = JsonDocument.Parse(stream))
                        {
                            void ReadArray(string? table, JsonElement rows)
                            {
                                int i = 0;
                                foreach (var row in rows.EnumerateArray())
                                {
                                    var map = row.EnumerateObject().ToDictionary(p => Key(p.Name), p => p.Value.ToString());
                                    Add(table ?? Detect(map.Keys), ++i, map);
                                }
                            }
                            if (doc.RootElement.ValueKind == JsonValueKind.Array) ReadArray(null, doc.RootElement);
                            else foreach (var t in doc.RootElement.EnumerateObject()) ReadArray(Key(t.Name), t.Value);
                        }
                        break;
                    case ".xml":
                        using (var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, MaxCharactersInDocument = 16_000_000 }))
                        {
                            var root = XDocument.Load(reader).Root!;
                            void XmlTable(XElement t)
                            {
                                int i = 0;
                                foreach (var row in t.Elements())
                                    Add(Key(t.Name.LocalName), ++i, row.Elements().ToDictionary(x => Key(x.Name.LocalName), x => x.Value));
                            }
                            if (Names.Contains(Key(root.Name.LocalName))) XmlTable(root);
                            else foreach (var t in root.Elements()) XmlTable(t);
                        }
                        break;
                    case ".csv":
                        using (var input = new StreamReader(stream, Encoding.UTF8, true, 1024, true))
                        {
                            var text = input.ReadToEnd();
                            var delim = text.Split('\n')[0].Contains(';') ? ";" : ",";
                            using var parser = new TextFieldParser(new StringReader(text));
                            parser.SetDelimiters(delim);
                            var columns = parser.ReadFields()!.Select(Key).ToArray();
                            var table = Detect(columns);
                            while (!parser.EndOfData)
                            {
                                int index = (int)parser.LineNumber;
                                var values = parser.ReadFields()!;
                                if (table == "поставки" && columns.Length == 4 && columns[2] == "комментарий" && values.Length > 4)
                                    values = [values[0], values[1], string.Join(", ", values[2..^1]), values[^1]];
                                if (values.Length != columns.Length) { errors.Add($"{file}, строка {index} — неверное число полей."); continue; }
                                Add(table, index, columns.Zip(values).ToDictionary(p => p.First, p => p.Second));
                            }
                        }
                        break;
                    case ".xlsx":
                        using (var book = new ExcelPackage(stream))
                            foreach (var sheet in book.Workbook.Worksheets)
                            {
                                string table = Key(sheet.Name);
                                if (!Names.Contains(table) || sheet.Dimension == null) continue;
                                if (sheet.Dimension.End.Row > 100001 || sheet.Dimension.End.Column > 60) throw new RuleException("Превышен размер листа.");
                                var columns = Enumerable.Range(1, sheet.Dimension.End.Column).Select(i => Key(sheet.Cells[1, i].Text)).ToArray();
                                for (int row = 2; row <= sheet.Dimension.End.Row; row++)
                                {
                                    var map = new Dictionary<string, string>();
                                    for (int i = 0; i < columns.Length; i++)
                                    {
                                        var cell = sheet.Cells[row, i + 1];
                                        var pattern = columns[i] == "месяц" ? "yyyy-MM" : "yyyy-MM-dd";
                                        map[columns[i]] = cell.Value is DateTime d ? d.ToString(pattern, CultureInfo.InvariantCulture) :
                                            (columns[i] is "месяц" or "дата_заключения" or "срок_исполнения") && cell.Value is double days ?
                                            DateTime.FromOADate(days).ToString(pattern, CultureInfo.InvariantCulture) :
                                            Convert.ToString(cell.Value, CultureInfo.InvariantCulture) ?? "";
                                    }
                                    if (map.Values.Any(s => s != "")) Add(table, row, map);
                                }
                            }
                        break;
                    default: throw new RuleException("Допустимы CSV, JSON, XLSX и XML.");
                }
            }
            catch (Exception ex) { errors.Add($"{file} — {ex.Message}"); }
        }
        public async Task<string> Apply()
        {
            var service = new ContractsService(db);
            foreach (var e in people.Values)
            {
                var current = await db.Employees.FindAsync(e.Id);
                if (current == null) db.Add(e);
                else db.Entry(current).CurrentValues.SetValues(e);
            }
            var keys = contracts.Keys.Union(deliveries.Keys).Union(contacts.Keys).ToList();
            if (keys.Count + people.Count == 0 && errors.Count == 0) errors.Add("Нет записей. Проверьте имена листов и заголовки таблиц.");
            foreach (var no in keys)
            {
                var old = await service.Get(no);
                string loc = source.GetValueOrDefault("поставки" + no) ?? source.GetValueOrDefault("договоры" + no) ?? source["организации" + no];
                try
                {
                    var c = contracts.GetValueOrDefault(no) ?? old;
                    var d = deliveries.GetValueOrDefault(no) ?? old?.Delivery;
                    var list = contacts.GetValueOrDefault(no) ?? old?.Delivery.Organizations;
                    if (c == null || d == null || list == null) throw new RuleException($"Для {no} нужны договор, поставка и организация. Выберите связанные файлы вместе.");
                    if (await db.Employees.FindAsync(d.EmployeeId) == null) throw new RuleException($"Нет сотрудника с кодом {d.EmployeeId}.");
                    var item = new Contract
                    {
                        Number = no,
                        Company = c.Company,
                        Signed = c.Signed,
                        Due = c.Due,
                        Delivery = new()
                        {
                            Number = no,
                            EmployeeId = d.EmployeeId,
                            Equipment = d.Equipment,
                            Comment = d.Comment,
                            Award = d.Award,
                            Organizations = list.OrderBy(o => o.SiteId).ToList()
                        }
                    };
                    if (old != null && keepDue.Contains(no)) item.Due = old.Due;
                    if (old != null && keepAward.Contains(no)) item.Delivery.Award = old.Delivery.Award;
                    Rules.Bundle(item);
                    if (old == null) db.Add(item);
                    else service.Merge(old, item);
                }
                catch (RuleException ex) { errors.Add(loc + " — " + ex.Message); }
            }
            if (errors.Count > 0) throw new RuleException(string.Join(Environment.NewLine, errors.Take(100)));
            await db.SaveChangesAsync();
            return $"Обработано строк. Сотрудники — {people.Count}, договоры — {contracts.Count}, поставки — {deliveries.Count}, организации — {contacts.Values.Sum(x => x.Count)}.";
        }
    }
}

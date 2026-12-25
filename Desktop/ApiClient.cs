using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using RestAPI.Models;
using RestAPI.Models.Services;

namespace Npp
{
    public class ApiClient
    {
        private readonly HttpClient client;
        public ApiClient(HttpClient client)
        {
            this.client = client;
        }

        public string Swagger => new Uri(client.BaseAddress!, "/swagger").AbsoluteUri;

        public async Task<List<Employee>> GetEmployeesAsync(int page = 1)
        {
            var list = await client.GetFromJsonAsync<List<Employee>>($"Employee?page={page}");
            return list ?? [];
        }

        public async Task<List<Contract>> GetContractsAsync(int page = 1)
        {
            var list = await client.GetFromJsonAsync<List<Contract>>($"Contract?page={page}");
            return list ?? [];
        }

        public async Task<List<Delivery>> GetDeliveriesAsync()
        {
            var list = await client.GetFromJsonAsync<List<Delivery>>("Delivery");
            return list ?? [];
        }

        public async Task<List<Organization>> GetOrganizationsAsync()
        {
            var list = await client.GetFromJsonAsync<List<Organization>>("Organization");
            return list ?? [];
        }

        static async Task<List<T>> GetAllPages<T>(Func<int,Task<List<T>>> getPage)
        {
            var result = new List<T>();
            for (int page = 1; ; page++)
            {
                var rows = await getPage(page);
                result.AddRange(rows);
                if (rows.Count < 10) return result;
            }
        }

        public async Task<Overview> Read(Filter filter)
        {
            var employees = await GetAllPages<Employee>(GetEmployeesAsync);
            var contracts = await GetAllPages<Contract>(GetContractsAsync);
            var deliveries = await GetDeliveriesAsync();
            var organizations = await GetOrganizationsAsync();

            var byNumber = deliveries.ToDictionary(d => d.Number);
            var contacts = organizations.ToLookup(o => o.Number);
            var staff = employees.Select(e => e.Id).ToHashSet();
            const string changed = "Состав записей изменился во время загрузки. Нажмите «Обновить».";
            if (byNumber.Count != contracts.Count || staff.Count != employees.Count ||
                contracts.Select(c => c.Number).Distinct().Count() != contracts.Count ||
                organizations.Any(o => !byNumber.ContainsKey(o.Number)))
                throw new InvalidOperationException(changed);

            foreach (var contract in contracts)
            {
                if (!byNumber.TryGetValue(contract.Number, out var delivery) ||
                    !staff.Contains(delivery.EmployeeId) || !contacts.Contains(contract.Number))
                    throw new InvalidOperationException(changed);

                delivery.Organizations = contacts[contract.Number].OrderBy(o => o.SiteId).ToList();
                contract.Delivery = delivery;
            }
            return ReportsService.Calculate(employees, contracts, filter);
        }

        public async Task Authenticate(string login, string password, bool register)
        {
            var route = register ? "Autorize/register" : "Autorize/login";
            using var response = await client.PostAsJsonAsync(route, new { login, password });
            await Check(response);
            var result = await response.Content.ReadFromJsonAsync<JsonElement>();
            var token = result.GetProperty("token").GetString();
            if (string.IsNullOrEmpty(token)) throw new InvalidDataException("Сервер не вернул токен.");
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        public static string Describe(Exception e) => e switch
        {
            HttpRequestException { StatusCode: HttpStatusCode.Unauthorized } =>
                "Сеанс завершён. Откройте клиент заново и войдите в систему.",
            HttpRequestException { StatusCode: HttpStatusCode.NotFound } =>
                "Адрес API не найден. Проверьте адрес сервера и версию проекта.",
            HttpRequestException { StatusCode: null } =>
                "Нет соединения с REST API. Проверьте, запущен ли сервер, и совпадает ли адрес. Для HTTPS нужен доверенный сертификат.",
            TaskCanceledException => "Время ожидания ответа сервера истекло.",
            JsonException => "Сервер прислал данные в неожиданном формате.",
            _ => e.Message
        };

        static async Task Check(HttpResponseMessage response)
        {
            if (response.IsSuccessStatusCode) return;
            if (response.StatusCode == HttpStatusCode.Unauthorized && response.Content.Headers.ContentLength == 0)
                response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadAsStringAsync();
            var message = "Ошибка сервера " + (int)response.StatusCode;
            if (body.StartsWith('{'))
            {
                using var doc = JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty("message", out var text)) message = text.ToString();
                else if (doc.RootElement.TryGetProperty("errors", out var errors))
                    message = "Проверьте заполнение полей.\r\n" + string.Join("\r\n", errors.EnumerateObject().Select(e => e.Name + " — " + e.Value[0]));
            }
            throw new InvalidOperationException(message);
        }
        public async Task Send(string path, object? item = null, bool add = false)
        {
            using var response = item == null ? await client.DeleteAsync(path) :
                add ? await client.PostAsJsonAsync(path, item) : await client.PutAsJsonAsync(path, item);
            await Check(response);
        }
        public async Task<string> Import(string[] files)
        {
            using var data = new MultipartFormDataContent();
            foreach (var path in files) data.Add(new ByteArrayContent(await File.ReadAllBytesAsync(path)), "files", Path.GetFileName(path));
            using var response = await client.PostAsync("Exchange/import", data);
            await Check(response);
            return (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("message").ToString();
        }
        public async Task Export(string format, int table, int report, string filter, string path)
        {
            using var response = await client.GetAsync($"Exchange/export/{format}?table={table}&report={report}&{filter}");
            await Check(response);
            await File.WriteAllBytesAsync(path, await response.Content.ReadAsByteArrayAsync());
        }
    }
}

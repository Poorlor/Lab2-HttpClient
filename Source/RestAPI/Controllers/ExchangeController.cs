using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestAPI.Models.Services;
using RestAPI.Models;

namespace RestAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class ExchangeController : ControllerBase
    {
        private readonly ReportsService service;
        private readonly ImportService importer;

        public ExchangeController(ReportsService _service, ImportService _importer)
        {
            service = _service;
            importer = _importer;
        }

        [HttpPost("import"), RequestSizeLimit(25_000_000)]
        public async Task<IActionResult> Import(List<IFormFile> files)
        {
            foreach (var file in files)
            {
                await using var stream = file.OpenReadStream();
                importer.Read(file.FileName, stream);
            }
            return Ok(new { message = await importer.Apply() });
        }
        [HttpGet("export/{format}")]
        public async Task<IActionResult> Export(string format, [FromQuery] Filter filter, int table = 1, int report = 1)
        {
            if (table is < 1 or > 9 || report is < 1 or > 5) throw new RuleException("Неверный номер таблицы или отчёта.");
            var data = await service.Get(filter);
            var sheets = ReportsService.Data(data, filter.Country);
            var all = sheets.Concat(data.Reports).ToList();
            return format switch
            {
                "csv" => File(ExportService.Csv(all[table - 1]), "text/csv", "table.csv"),
                "json" => File(ExportService.Json(sheets), "application/json", "data.json"),
                "xml" => File(ExportService.Xml(sheets), "application/xml", "data.xml"),
                "xlsx" => File(ExportService.Excel(all), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "data.xlsx"),
                "pdf" => File(ExportService.Pdf(data, report - 1), "application/pdf", "report.pdf"),
                _ => throw new RuleException("Неизвестный формат выгрузки.")
            };
        }
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestAPI.Models;
using RestAPI.Models.Services;

namespace RestAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class ReportController : ControllerBase
    {
        private readonly ReportsService service;

        public ReportController(ReportsService _service)
        {
            service = _service;
        }

        [HttpGet]
        public async Task<ActionResult<Overview>> Get([FromQuery] Filter filter)
        {
            return Ok(await service.Get(filter));
        }

        [HttpGet("{id:int:range(1,5)}")]
        public async Task<ActionResult<Table>> Report(int id, [FromQuery] Filter filter)
        {
            var res = await service.Get(filter);
            return Ok(res.Reports[id - 1]);
        }
    }
}

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using RestAPI.Models;
using RestAPI.Models.Data;
using RestAPI.Models.Services;

namespace RestAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class EmployeeController : ControllerBase
    {
        private readonly ILogger<EmployeeController> logger;
        private readonly FirstDbContext db;
        private readonly EmployeesService service;
        private readonly IMemoryCache memoryCache;
        private readonly CacheVersion version;

        public EmployeeController(FirstDbContext _db, ILogger<EmployeeController> _logger,
            IMemoryCache _memoryCache, CacheVersion _version)
        {
            this.db = _db;
            this.service = new EmployeesService(this.db);
            logger = _logger;
            memoryCache = _memoryCache;
            version = _version;
        }

        [HttpGet]
        [Produces(typeof(Employee[]))]
        public async Task<ActionResult<IEnumerable<Employee>>> GetPage(int? page)
        {
            var key = (nameof(Employee), version.Id, page ?? 1);
            if (!memoryCache.TryGetValue(key, out IEnumerable<Employee>? cachedValue))
            {
                cachedValue = await service.GetPage(page);
                MemoryCacheEntryOptions cacheOptions = new()
                {
                    SlidingExpiration = TimeSpan.FromSeconds(5),
                    AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(5),
                    Size = Math.Max(1, cachedValue.Count())
                };
                memoryCache.Set(key, cachedValue, cacheOptions);
            }
            MemoryCacheStatistics? stats = memoryCache.GetCurrentStatistics();
            logger.LogInformation("Memory cache. Total hits: {Hits}. Estimated size: {Size}.",
                stats?.TotalHits, stats?.CurrentEstimatedSize);
            return Ok(cachedValue ?? Enumerable.Empty<Employee>());
        }

        [HttpGet("{id:int}")]
        [ResponseCache(Duration = 5, Location = ResponseCacheLocation.Client, VaryByHeader = "User-Agent")]
        public async Task<ActionResult<Employee>> GetById(int id)
        {
            var res = await service.Get(id);
            return res == null ? NotFound(new { message = "Сотрудник не найден." }) : Ok(res);
        }

        [HttpPost]
        public ActionResult<Employee> Create([FromBody] Employee model)
        {
            if (service.Create(model))
                return CreatedAtAction(nameof(GetById), new { id = model.Id }, model);
            return BadRequest();
        }

        [HttpDelete("{id}")]
        public ActionResult Delete(int id)
        {
            if (service.Delete(id))
                return NoContent();
            return NotFound();
        }

        [HttpPut("{id}")]
        public ActionResult<Employee> Update(int id, [FromBody] Employee model)
        {
            if (model.Id != id) return BadRequest();
            if (service.Update(id, model))
                return Ok(model);
            return NotFound();
        }
    }
}

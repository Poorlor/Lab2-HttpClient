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
    public class ContractController : ControllerBase
    {
        private readonly ILogger<ContractController> logger;
        private readonly FirstDbContext db;
        private readonly ContractsService service;
        private readonly IMemoryCache memoryCache;
        private readonly CacheVersion version;

        public ContractController(FirstDbContext _db, ILogger<ContractController> _logger,
            IMemoryCache _memoryCache, CacheVersion _version)
        {
            this.db = _db;
            this.service = new ContractsService(this.db);
            logger = _logger;
            memoryCache = _memoryCache;
            version = _version;
        }

        [HttpGet]
        [Produces(typeof(Contract[]))]
        public async Task<ActionResult<IEnumerable<Contract>>> GetPage(int? page)
        {
            var key = (nameof(Contract), version.Id, page ?? 1);
            if (!memoryCache.TryGetValue(key, out IEnumerable<Contract>? cachedValue))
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
            return Ok(cachedValue ?? Enumerable.Empty<Contract>());
        }

        [HttpGet("{id}")]
        [ResponseCache(Duration = 5, Location = ResponseCacheLocation.Client, VaryByHeader = "User-Agent")]
        public async Task<ActionResult<Contract>> GetById(string id)
        {
            var res = await service.Get(id);
            return res == null ? NotFound(new { message = "Договор не найден." }) : Ok(res);
        }

        [HttpPost]
        public ActionResult<Contract> Create([FromBody] Contract model)
        {
            if (service.Create(model))
                return CreatedAtAction(nameof(GetById), new { id = model.Number }, model);
            return BadRequest();
        }

        [HttpDelete("{id}")]
        public ActionResult Delete(string id)
        {
            if (service.Delete(id))
                return NoContent();
            return NotFound();
        }

        [HttpPut("{id}")]
        public ActionResult<Contract> Update(string id, [FromBody] Contract model)
        {
            if (model.Number != id) return BadRequest();
            if (service.Update(id, model))
                return Ok(model);
            return NotFound();
        }
    }
}

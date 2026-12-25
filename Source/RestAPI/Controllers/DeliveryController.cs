using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RestAPI.Models;
using RestAPI.Models.Data;
using RestAPI.Models.Services;

namespace RestAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class DeliveryController : ControllerBase
    {
        private readonly DeliveriesService service;

        public DeliveryController(FirstDbContext _db)
        {
            service = new DeliveriesService(_db);
        }

        [HttpGet]
        [Produces(typeof(Delivery[]))]
        public async Task<ActionResult<IEnumerable<Delivery>>> GetAll()
        {
            return Ok(await service.GetAll());
        }

        [HttpGet("{number}")]
        public async Task<ActionResult<Delivery>> GetById(string number)
        {
            var res = await service.Get(number);
            return res == null ? NotFound() : Ok(res);
        }

        [HttpPut("{number}")]
        public async Task<ActionResult<Delivery>> Update(string number, [FromBody] Delivery model)
        {
            if (model.Number != "" && model.Number != number) return BadRequest();
            if (service.Update(number, model))
                return Ok(await service.Get(number));
            return NotFound();
        }
    }
}

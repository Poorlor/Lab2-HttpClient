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
    public class OrganizationController : ControllerBase
    {
        private readonly OrganizationsService service;

        public OrganizationController(FirstDbContext _db)
        {
            service = new OrganizationsService(_db);
        }

        [HttpGet]
        [Produces(typeof(Organization[]))]
        public async Task<ActionResult<IEnumerable<Organization>>> GetAll(string? number = null)
        {
            return Ok(await service.GetAll(number));
        }

        [HttpGet("{number}/{site:int}")]
        public async Task<ActionResult<Organization>> GetById(string number, int site)
        {
            var res = await service.Get((number, site));
            return res == null ? NotFound() : Ok(res);
        }

        [HttpPost("{number}")]
        public ActionResult<Organization> Create(string number, [FromBody] Organization model)
        {
            model.Number = number;
            if (service.Create(model))
                return CreatedAtAction(nameof(GetById), new { number, site = model.SiteId }, model);
            return BadRequest();
        }

        [HttpDelete("{number}/{site:int}")]
        public ActionResult Delete(string number, int site)
        {
            if (service.Delete((number, site)))
                return NoContent();
            return NotFound();
        }

        [HttpPut("{number}/{site:int}")]
        public ActionResult<Organization> Update(string number, int site, [FromBody] Organization model)
        {
            model.Number = number;
            model.SiteId = site;
            if (service.Update((number, site), model))
                return Ok(model);
            return NotFound();
        }
    }
}

using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using RestAPI.Models;
using RestAPI.Models.Data;
using RestAPI.Models.Services;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace RestAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AutorizeController : ControllerBase
    {
        private readonly AuthService service;

        public AutorizeController(FirstDbContext _db)
        {
            service = new AuthService(_db);
        }

        [HttpPost("login")]
        public ActionResult Login([FromBody] Credentials model)
        {
            string login = model.Login.Trim();
            if (service.Login(login, model.Password) != null)
                return Ok(new { token = CreateToken(login) });
            return Unauthorized(new { message = "Неверный логин или пароль." });
        }

        [HttpPost("register")]
        public ActionResult Register([FromBody] Credentials model)
        {
            model.Login = model.Login.Trim();
            if (service.Register(model))
                return Ok(new { token = CreateToken(model.Login) });
            return BadRequest();
        }

        [NonAction]
        public static string CreateToken(string login, int minutes = 120)
        {
            var claims = new List<Claim> { new Claim(ClaimTypes.Name, login) };
            var jwt = new JwtSecurityToken(
                issuer: AuthOptions.ISSUER,
                audience: AuthOptions.AUDIENCE,
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(minutes),
                signingCredentials: new SigningCredentials(AuthOptions.GetSymmetricSecurityKey(), SecurityAlgorithms.HmacSha256));
            return new JwtSecurityTokenHandler().WriteToken(jwt);
        }
    }
}

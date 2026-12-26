using Microsoft.IdentityModel.Tokens;
using System.Security.Cryptography;

namespace RestAPI.Models.Services
{
    public class AuthOptions
    {
        public const string ISSUER = "RestAPI";
        public const string AUDIENCE = "Npp";
        private static readonly SymmetricSecurityKey key = new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32));

        public static SymmetricSecurityKey GetSymmetricSecurityKey()
        {
            return key;
        }
    }
}

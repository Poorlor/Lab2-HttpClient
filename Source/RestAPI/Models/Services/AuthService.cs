using Microsoft.AspNetCore.Identity;
using RestAPI.Models.Data;
using RestAPI.Models.Abstractions;

namespace RestAPI.Models.Services
{
    public class AuthService : AbstractionService
    {
        private readonly FirstDbContext db;
        private readonly PasswordHasher<Account> hasher = new PasswordHasher<Account>();

        public AuthService(FirstDbContext _db)
        {
            this.db = _db;
        }

        private void Check(string login, string password)
        {
            if (login.Length is < 1 or > 80 || password.Length is < 8 or > 120)
                throw new RuleException("Укажите логин и пароль от 8 до 120 символов.");
        }

        public Account? Login(string login, string password)
        {
            Check(login, password);
            Account? account = db.Accounts.FirstOrDefault(p => p.Login == login);
            if (account == null) return null;
            if (hasher.VerifyHashedPassword(account, account.PasswordHash, password) == PasswordVerificationResult.Failed)
                return null;
            return account;
        }

        public bool Register(Credentials model)
        {
            Check(model.Login, model.Password);
            if (db.Accounts.Any(p => p.Login == model.Login))
                throw new RuleException("Такой логин уже есть.", 409);

            bool result = DoAction(delegate ()
            {
                Account account = new Account { Login = model.Login };
                account.PasswordHash = hasher.HashPassword(account, model.Password);
                db.Accounts.Add(account);
                db.SaveChanges();
            });
            return result;
        }
    }
}

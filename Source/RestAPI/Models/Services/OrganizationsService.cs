using Microsoft.EntityFrameworkCore;
using RestAPI.Models.Abstractions;
using RestAPI.Models.Data;

namespace RestAPI.Models.Services
{
    public class OrganizationsService : AbstractionService, ICommonService<Organization, (string Number, int SiteId)>
    {
        private readonly FirstDbContext db;

        public OrganizationsService(FirstDbContext _db)
        {
            this.db = _db;
        }

        public bool Create(Organization model)
        {
            if (!db.Deliveries.Any(p => p.Number == model.Number))
                throw new RuleException("Поставка не найдена.", 404);
            Rules.Validate(model);

            bool result = DoAction(delegate ()
            {
                model.SiteId = 1 + (db.Organizations.Where(p => p.Number == model.Number)
                    .Max(p => (int?)p.SiteId) ?? 0);
                db.Organizations.Add(model);
                db.SaveChanges();
            });
            return result;
        }

        public bool Delete((string Number, int SiteId) id)
        {
            var rows = db.Organizations.Where(p => p.Number == id.Number).OrderBy(p => p.SiteId).ToList();
            int index = rows.FindIndex(p => p.SiteId == id.SiteId);
            if (index < 0) return false;
            if (rows.Count == 1)
                throw new RuleException("Нельзя удалить последнюю организацию поставки.", 409);

            bool result = DoAction(delegate ()
            {
                for (int i = index; i < rows.Count - 1; i++)
                    Copy(rows[i], rows[i + 1]);

                db.Organizations.Remove(rows.Last());
                db.SaveChanges();
            });
            return result;
        }

        public async Task<Organization> Get((string Number, int SiteId) id)
        {
            Organization? res = await db.Organizations.FirstOrDefaultAsync(
                p => p.Number == id.Number && p.SiteId == id.SiteId);
            return res!;
        }

        public async Task<IEnumerable<Organization>> GetAll()
        {
            return await GetAll(null);
        }

        public async Task<IEnumerable<Organization>> GetAll(string? number)
        {
            return await db.Organizations.AsNoTracking()
                .Where(p => number == null || p.Number == number)
                .OrderBy(p => p.Number).ThenBy(p => p.SiteId).ToListAsync();
        }

        public bool Update((string Number, int SiteId) id, Organization model)
        {
            Rules.Validate(model);
            Organization? res = db.Organizations.Find(id.Number, id.SiteId);
            if (res == null) return false;

            bool result = DoAction(delegate ()
            {
                Copy(res, model);
                db.SaveChanges();
            });
            return result;
        }

        private void Copy(Organization res, Organization model)
        {
            res.Country = model.Country;
            res.City = model.City;
            res.Address = model.Address;
            res.Phone = model.Phone;
            res.Email = model.Email;
            res.Website = model.Website;
        }
    }
}

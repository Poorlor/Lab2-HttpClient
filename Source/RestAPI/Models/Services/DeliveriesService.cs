using Microsoft.EntityFrameworkCore;
using RestAPI.Models.Abstractions;
using RestAPI.Models.Data;

namespace RestAPI.Models.Services
{
    public class DeliveriesService : AbstractionService
    {
        private readonly FirstDbContext db;

        public DeliveriesService(FirstDbContext _db)
        {
            this.db = _db;
        }

        public async Task<Delivery?> Get(string id)
        {
            return await db.Deliveries.Include(p => p.Organizations.OrderBy(o => o.SiteId))
                .FirstOrDefaultAsync(p => p.Number == id);
        }

        public async Task<IEnumerable<Delivery>> GetAll()
        {
            return await db.Deliveries.AsNoTracking().Include(p => p.Organizations.OrderBy(o => o.SiteId))
                .OrderBy(p => p.Number).ToListAsync();
        }

        public bool Update(string id, Delivery model)
        {
            Rules.Validate(model);
            Delivery? res = db.Deliveries.FirstOrDefault(p => p.Number == id);
            if (res == null) return false;
            if (!db.Employees.Any(p => p.Id == model.EmployeeId))
                throw new RuleException("Сотрудник не найден.");

            bool result = DoAction(delegate ()
            {
                res.Equipment = model.Equipment;
                res.EmployeeId = model.EmployeeId;
                res.Comment = model.Comment;
                res.Award = model.Award;
                db.SaveChanges();
            });
            return result;
        }
    }
}

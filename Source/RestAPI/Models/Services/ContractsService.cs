using Microsoft.EntityFrameworkCore;
using RestAPI.Models.Abstractions;
using RestAPI.Models.Data;

namespace RestAPI.Models.Services
{
    public class ContractsService : AbstractionService, ICommonService<Contract, string>
    {
        private readonly int pageSize = 10;
        private readonly FirstDbContext db;

        public ContractsService(FirstDbContext _db)
        {
            this.db = _db;
        }

        private IQueryable<Contract> WithDelivery()
        {
            return db.Contracts.Include(p => p.Delivery)
                .ThenInclude(p => p.Organizations.OrderBy(x => x.SiteId));
        }

        private void Check(Contract model)
        {
            Rules.Bundle(model);
            if (!db.Employees.Any(p => p.Id == model.Delivery.EmployeeId))
                throw new RuleException("Сотрудник не найден.");
        }

        public bool Create(Contract model)
        {
            Check(model);
            if (db.Contracts.Any(p => p.Number == model.Number))
                throw new RuleException("Такой номер договора уже существует.", 409);

            bool result = DoAction(delegate ()
            {
                db.Contracts.Add(model);
                db.SaveChanges();
            });
            return result;
        }

        public bool Delete(string id)
        {
            Contract? res = WithDelivery().FirstOrDefault(p => p.Number == id);
            if (res == null) return false;

            bool result = DoAction(delegate ()
            {
                db.Organizations.RemoveRange(res.Delivery.Organizations);
                db.Deliveries.Remove(res.Delivery);
                db.Contracts.Remove(res);
                db.SaveChanges();
            });
            return result;
        }

        public async Task<Contract> Get(string id)
        {
            Contract? contract = await WithDelivery().FirstOrDefaultAsync(p => p.Number == id);
            return contract!;
        }

        public async Task<IEnumerable<Contract>> GetAll()
        {
            return await WithDelivery().AsNoTracking()
                .OrderByDescending(p => p.Signed).ThenBy(p => p.Number).ToListAsync();
        }

        public bool Update(string id, Contract model)
        {
            if (id != model.Number) throw new RuleException("Изменение номера договора запрещено.");
            Check(model);
            Contract? res = WithDelivery().FirstOrDefault(p => p.Number == id);
            if (res == null) return false;

            bool result = DoAction(delegate ()
            {
                Merge(res, model);
                db.SaveChanges();
            });
            return result;
        }

        internal void Merge(Contract res, Contract model)
        {
            res.Company = model.Company;
            res.Signed = model.Signed;
            res.Due = model.Due;
            res.Delivery.Equipment = model.Delivery.Equipment;
            res.Delivery.EmployeeId = model.Delivery.EmployeeId;
            res.Delivery.Comment = model.Delivery.Comment;
            res.Delivery.Award = model.Delivery.Award;

            var old = res.Delivery.Organizations.ToArray();
            var rows = model.Delivery.Organizations;
            foreach (Organization org in old)
            {
                if (org.SiteId > rows.Count)
                    db.Organizations.Remove(org);
                else
                    db.Entry(org).CurrentValues.SetValues(rows[org.SiteId - 1]);
            }
            foreach (Organization org in rows.Skip(old.Length))
                db.Organizations.Add(org);
        }

        public async Task<IEnumerable<Contract>> GetPage(int? page)
        {
            if (page is < 1 or > 1000000) throw new RuleException("Некорректный номер страницы.");
            return await WithDelivery().AsNoTracking()
                .OrderByDescending(p => p.Signed).ThenBy(p => p.Number)
                .Skip(((page ?? 1) - 1) * pageSize)
                .Take(pageSize).ToListAsync();
        }
    }
}

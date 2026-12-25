using Microsoft.EntityFrameworkCore;
using RestAPI.Models.Abstractions;
using RestAPI.Models.Data;

namespace RestAPI.Models.Services
{
    public class EmployeesService : AbstractionService, ICommonService<Employee, int>
    {
        private readonly int pageSize = 10;
        private readonly FirstDbContext db;

        public EmployeesService(FirstDbContext _db)
        {
            this.db = _db;
        }

        public bool Create(Employee model)
        {
            Rules.Validate(model);
            if (db.Employees.Any(p => p.Id == model.Id))
                throw new RuleException("Такой код сотрудника уже существует.", 409);

            bool result = DoAction(delegate ()
            {
                db.Employees.Add(model);
                db.SaveChanges();
            });
            return result;
        }

        public bool Delete(int id)
        {
            Employee? res = db.Employees.FirstOrDefault(p => p.Id == id);
            if (res == null) return false;
            if (db.Deliveries.Any(p => p.EmployeeId == id))
                throw new RuleException("За сотрудником закреплены договоры. Сначала переназначьте их.", 409);

            bool result = DoAction(delegate ()
            {
                db.Employees.Remove(res);
                db.SaveChanges();
            });
            return result;
        }

        public async Task<Employee> Get(int id)
        {
            Employee? employee = await db.Employees.FirstOrDefaultAsync(p => p.Id == id);
            return employee!;
        }

        public async Task<IEnumerable<Employee>> GetAll()
        {
            return await db.Employees.AsNoTracking().OrderBy(p => p.Id).ToListAsync();
        }

        public bool Update(int id, Employee model)
        {
            if (id != model.Id) throw new RuleException("Код сотрудника менять нельзя.");
            Rules.Validate(model);
            Employee? res = db.Employees.FirstOrDefault(p => p.Id == id);
            if (res == null) return false;

            bool result = DoAction(delegate ()
            {
                res.Department = model.Department;
                res.FullName = model.FullName;
                res.Position = model.Position;
                res.Salary = model.Salary;
                res.Bonus = model.Bonus;
                res.Month = model.Month;
                db.Employees.Update(res);
                db.SaveChanges();
            });
            return result;
        }

        public async Task<IEnumerable<Employee>> GetPage(int? page)
        {
            if (page is < 1 or > 1000000) throw new RuleException("Некорректный номер страницы.");
            return await db.Employees.AsNoTracking().OrderBy(p => p.Id)
                .Skip(((page ?? 1) - 1) * pageSize)
                .Take(pageSize).ToListAsync();
        }
    }
}

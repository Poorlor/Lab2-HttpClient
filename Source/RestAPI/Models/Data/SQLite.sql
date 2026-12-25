CREATE TABLE employees (
    Id int PRIMARY KEY NOT NULL CHECK (Id > 0),
    Department int NOT NULL CHECK (Department > 0),
    FullName varchar(160) NOT NULL,
    Position varchar(120) NOT NULL,
    Salary decimal(14,2) NOT NULL CHECK (Salary > 0),
    Bonus decimal(14,2) NOT NULL CHECK (Bonus >= 0),
    Month varchar(7) NOT NULL
);
CREATE INDEX ix_employees_department ON employees(Department);
CREATE TABLE contracts (
    Number varchar(40) PRIMARY KEY NOT NULL,
    Company varchar(200) NOT NULL,
    Signed date NOT NULL,
    Due date NULL CHECK (Due IS NULL OR Due >= Signed),
    MainSite int NOT NULL DEFAULT 1 CHECK (MainSite = 1),
    CONSTRAINT must_have_delivery FOREIGN KEY (Number) REFERENCES deliveries(Number)
      DEFERRABLE INITIALLY DEFERRED,
    CONSTRAINT must_have_contact FOREIGN KEY (Number, MainSite) REFERENCES organizations(Number, SiteId)
      DEFERRABLE INITIALLY DEFERRED
);
CREATE INDEX ix_contracts_signed ON contracts(Signed);
CREATE TABLE deliveries (
    Number varchar(40) PRIMARY KEY NOT NULL REFERENCES contracts(Number) ON DELETE RESTRICT,
    EmployeeId int NOT NULL REFERENCES employees(Id) ON DELETE RESTRICT,
    Equipment varchar(150) NOT NULL,
    Comment varchar(2000) NULL,
    Award decimal(14,2) NOT NULL DEFAULT 0 CHECK (Award >= 0)
);
CREATE INDEX ix_deliveries_employee ON deliveries(EmployeeId);
CREATE INDEX ix_deliveries_equipment ON deliveries(Equipment);
CREATE TABLE organizations (
    Number varchar(40) NOT NULL REFERENCES deliveries(Number) ON DELETE RESTRICT,
    SiteId int NOT NULL CHECK (SiteId > 0),
    Country varchar(2) NOT NULL,
    City varchar(100) NOT NULL,
    Address varchar(250) NOT NULL,
    Phone varchar(50) NOT NULL,
    Email varchar(254) NOT NULL,
    Website varchar(250) NULL,
    PRIMARY KEY (Number, SiteId)
);
CREATE INDEX ix_geography ON organizations(Country,City);
CREATE TABLE accounts (
    Login varchar(80) PRIMARY KEY NOT NULL,
    PasswordHash varchar(512) NOT NULL
);

CREATE TRIGGER check_signed_insert BEFORE INSERT ON contracts
WHEN date(NEW.Signed) IS NULL OR date(NEW.Signed) <> NEW.Signed OR NEW.Signed > date('now','localtime')
BEGIN SELECT RAISE(ABORT,'Неверная дата договора'); END;
CREATE TRIGGER check_signed_update BEFORE UPDATE OF Signed ON contracts
WHEN date(NEW.Signed) IS NULL OR date(NEW.Signed) <> NEW.Signed OR NEW.Signed > date('now','localtime')
BEGIN SELECT RAISE(ABORT,'Неверная дата договора'); END;

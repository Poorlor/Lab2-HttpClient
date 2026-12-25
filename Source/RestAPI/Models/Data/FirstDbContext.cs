using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace RestAPI.Models.Data;

public partial class FirstDbContext : DbContext
{
    public FirstDbContext(DbContextOptions<FirstDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<Employee> Employees { get; set; }

    public virtual DbSet<Contract> Contracts { get; set; }

    public virtual DbSet<Delivery> Deliveries { get; set; }

    public virtual DbSet<Organization> Organizations { get; set; }

    public virtual DbSet<Account> Accounts { get; set; }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Employee>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.ToTable("employees");
            entity.HasIndex(e => e.Department, "ix_employees_department");

            entity.Property(e => e.Id).ValueGeneratedNever().HasColumnName("Id");
            entity.Property(e => e.Department).HasColumnName("Department");
            entity.Property(e => e.FullName).HasMaxLength(160).HasColumnName("FullName");
            entity.Property(e => e.Position).HasMaxLength(120).HasColumnName("Position");
            entity.Property(e => e.Salary).HasPrecision(14, 2).HasColumnName("Salary");
            entity.Property(e => e.Bonus).HasPrecision(14, 2).HasColumnName("Bonus");
            entity.Property(e => e.Month).HasMaxLength(7).HasColumnName("Month");
        });

        modelBuilder.Entity<Contract>(entity =>
        {
            entity.HasKey(e => e.Number);
            entity.ToTable("contracts");
            entity.HasIndex(e => e.Signed, "ix_contracts_signed");

            entity.Property(e => e.Number).HasMaxLength(40).HasColumnName("Number");
            entity.Property(e => e.Company).HasMaxLength(200).HasColumnName("Company");
            entity.Property(e => e.Signed).HasColumnName("Signed");
            entity.Property(e => e.Due).HasColumnName("Due");
        });

        modelBuilder.Entity<Delivery>(entity =>
        {
            entity.HasKey(e => e.Number);
            entity.ToTable("deliveries");
            entity.HasIndex(e => e.EmployeeId, "ix_deliveries_employee");
            entity.HasIndex(e => e.Equipment, "ix_deliveries_equipment");

            entity.Property(e => e.Number).HasMaxLength(40).HasColumnName("Number");
            entity.Property(e => e.EmployeeId).HasColumnName("EmployeeId");
            entity.Property(e => e.Equipment).HasMaxLength(150).HasColumnName("Equipment");
            entity.Property(e => e.Comment).HasMaxLength(2000).HasColumnName("Comment");
            entity.Property(e => e.Award).HasPrecision(14, 2).HasColumnName("Award");

            entity.HasOne(d => d.Contract).WithOne(p => p.Delivery)
                .HasForeignKey<Delivery>(d => d.Number)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(d => d.Employee).WithMany(p => p.Deliveries)
                .HasForeignKey(d => d.EmployeeId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Organization>(entity =>
        {
            entity.HasKey(e => new { e.Number, e.SiteId });
            entity.ToTable("organizations");
            entity.HasIndex(e => new { e.Country, e.City }, "ix_geography");

            entity.Property(e => e.Number).HasMaxLength(40).HasColumnName("Number");
            entity.Property(e => e.SiteId).HasColumnName("SiteId");
            entity.Property(e => e.Country).HasMaxLength(2).HasColumnName("Country");
            entity.Property(e => e.City).HasMaxLength(100).HasColumnName("City");
            entity.Property(e => e.Address).HasMaxLength(250).HasColumnName("Address");
            entity.Property(e => e.Phone).HasMaxLength(50).HasColumnName("Phone");
            entity.Property(e => e.Email).HasMaxLength(254).HasColumnName("Email");
            entity.Property(e => e.Website).HasMaxLength(250).HasColumnName("Website");

            entity.HasOne(d => d.Delivery).WithMany(p => p.Organizations)
                .HasForeignKey(d => d.Number)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Account>(entity =>
        {
            entity.HasKey(e => e.Login);
            entity.ToTable("accounts");

            entity.Property(e => e.Login).HasMaxLength(80).HasColumnName("Login");
            entity.Property(e => e.PasswordHash).HasMaxLength(512).HasColumnName("PasswordHash");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}

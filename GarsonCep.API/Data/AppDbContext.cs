using Microsoft.EntityFrameworkCore;
using GarsonCep.API.Models;

namespace GarsonCep.API.Data
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<Table> Tables { get; set; }
        public DbSet<Product> Products { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }
        public DbSet<User> Users { get; set; }
        public DbSet<Role> Roles { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Sistem temel rollerini tanımlıyoruz
            modelBuilder.Entity<Role>().HasData(
                new Role { Id = 1, Name = "Admin" },
                new Role { Id = 2, Name = "Garson" }
            );

            // Varsayılan yönetici hesabını ekliyoruz
            modelBuilder.Entity<User>().HasData(
                new User
                {
                    Id = 1,
                    Username = "admin",
                    FullName = "Sistem Yöneticisi",
                    PasswordHash = "123", // İlk giriş için geçici şifre
                    PinCode = "1234",
                    RoleId = 1, // 1 -> Admin Rolü
                    IsActive = true
                }
            );
        }
    }
}
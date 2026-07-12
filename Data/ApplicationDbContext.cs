using Exam_MT7.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Exam_MT7.Data
{
    public partial class ApplicationDbContext : IdentityDbContext<AspNetUser, AspNetRole, string>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        // Expose Identity tables as DbSets
        public virtual DbSet<AspNetUser> AspNetUsers { get; set; }
        public virtual DbSet<AspNetRole> AspNetRoles { get; set; }

        // Your application-specific DbSets
        public virtual DbSet<RolePermission> RolePermissions { get; set; }
        public virtual DbSet<Customer> Customers { get; set; }
        public virtual DbSet<Order> Orders { get; set; }
        public virtual DbSet<OrderDetail> OrderDetails { get; set; }
        public virtual DbSet<Product> Products { get; set; }
        public virtual DbSet<ProductCategory> ProductCategories { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            // Must call base to configure Identity tables
            base.OnModelCreating(modelBuilder);

            // Configure AspNetUserLogin composite key
            modelBuilder.Entity<AspNetUserLogin>(entity =>
            {
                entity.HasKey(l => new { l.LoginProvider, l.ProviderKey });
            });

            // Configure AspNetUserToken composite key
            modelBuilder.Entity<AspNetUserToken>(entity =>
            {
                entity.HasKey(t => new { t.UserId, t.LoginProvider, t.Name });
            });

            // Configure AspNetUserRole composite key
            modelBuilder.Entity<IdentityUserRole<string>>(entity =>
            {
                entity.HasKey(ur => new { ur.UserId, ur.RoleId });
            });

            // Configure Many-to-Many relationship between AspNetUser and AspNetRole
            modelBuilder.Entity<AspNetUser>()
                .HasMany(u => u.Roles)
                .WithMany(r => r.Users)
                .UsingEntity<IdentityUserRole<string>>(
                    j => j.HasOne<AspNetRole>().WithMany().HasForeignKey(ur => ur.RoleId),
                    j => j.HasOne<AspNetUser>().WithMany().HasForeignKey(ur => ur.UserId),
                    j =>
                    {
                        j.ToTable("AspNetUserRoles");
                        j.HasKey(ur => new { ur.UserId, ur.RoleId });
                    });

            // RolePermissions mapping
            modelBuilder.Entity<RolePermission>(entity =>
            {
                entity.Property(e => e.ActionName).HasMaxLength(100);
                entity.Property(e => e.ControllerName).HasMaxLength(100);
                entity.Property(e => e.RoleId).HasMaxLength(450);

                entity.HasOne(d => d.Role)
                      .WithMany(p => p.RolePermissions)
                      .HasForeignKey(d => d.RoleId);
            });

            // Customers
            modelBuilder.Entity<Customer>(entity =>
            {
                entity.HasKey(e => e.CustomerId).HasName("PK_dbo.Customers");
            });

            // Orders
            modelBuilder.Entity<Order>(entity =>
            {
                entity.HasKey(e => e.OrderId).HasName("PK_dbo.Orders");
                entity.Property(e => e.OrderDate).HasColumnType("datetime");
                entity.Property(e => e.TotalAmount).HasColumnType("decimal(18,2)");

                entity.HasOne(d => d.Customer)
                      .WithMany(p => p.Orders)
                      .HasForeignKey(d => d.CustomerId)
                      .HasConstraintName("FK_dbo.Orders_dbo.Customers_CustomerId");
            });

            // OrderDetails
            modelBuilder.Entity<OrderDetail>(entity =>
            {
                entity.HasKey(e => e.OrderDetailId).HasName("PK_dbo.OrderDetails");
                entity.Property(e => e.Amount).HasColumnType("decimal(18,2)");
                entity.Property(e => e.UnitPrice).HasColumnType("decimal(18,2)");

                entity.HasOne(d => d.Order)
                      .WithMany(p => p.OrderDetails)
                      .HasForeignKey(d => d.OrderId)
                      .HasConstraintName("FK_dbo.OrderDetails_dbo.Orders_OrderId");

                entity.HasOne(d => d.ProductCategory)
                      .WithMany(p => p.OrderDetails)
                      .HasForeignKey(d => d.ProductCategoryId)
                      .HasConstraintName("FK_dbo.OrderDetails_dbo.ProductCategories_ProductCategoryId");

                entity.HasOne(d => d.Product)
                      .WithMany(p => p.OrderDetails)
                      .HasForeignKey(d => d.ProductId)
                      .HasConstraintName("FK_dbo.OrderDetails_dbo.Products_ProductId");
            });

            // Products
            modelBuilder.Entity<Product>(entity =>
            {
                entity.HasKey(e => e.ProductId).HasName("PK_dbo.Products");
                entity.Property(e => e.UnitPrice).HasColumnType("decimal(18,2)");

                entity.HasOne(d => d.ProductCategory)
                      .WithMany(p => p.Products)
                      .HasForeignKey(d => d.ProductCategoryId)
                      .HasConstraintName("FK_dbo.Products_dbo.ProductCategories_ProductCategoryId");
            });

            // ProductCategories
            modelBuilder.Entity<ProductCategory>(entity =>
            {
                entity.HasKey(e => e.ProductCategoryId).HasName("PK_dbo.ProductCategories");
            });

            OnModelCreatingPartial(modelBuilder);
        }

        partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
    }
}
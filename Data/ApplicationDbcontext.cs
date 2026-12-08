using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using DemoMVC.Models.Entities;

namespace DemoMVC.Data
{
    public class ApplicationDbContext
        : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        public DbSet<Student> Students { get; set; }
        public DbSet<Faculty> Faculties { get; set; }
        public DbSet<RolePermission> RolePermissions { get; set; }
        public DbSet<PermissionSeedState> PermissionSeedStates { get; set; }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<RolePermission>(entity =>
            {
                entity.HasKey(permission => new
                {
                    permission.RoleId,
                    permission.ControllerName,
                    permission.ActionName,
                    permission.HttpMethod
                });

                entity.Property(permission => permission.RoleId)
                    .HasMaxLength(450);
                entity.Property(permission => permission.ControllerName)
                    .HasMaxLength(128);
                entity.Property(permission => permission.ActionName)
                    .HasMaxLength(128);
                entity.Property(permission => permission.HttpMethod)
                    .HasMaxLength(16);

                entity.HasOne<IdentityRole>()
                    .WithMany()
                    .HasForeignKey(permission => permission.RoleId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            modelBuilder.Entity<PermissionSeedState>(entity =>
            {
                entity.HasKey(state => state.Key);
                entity.Property(state => state.Key)
                    .HasMaxLength(64);
            });

            modelBuilder.Entity<Student>()
                .HasOne(s => s.Faculty)
                .WithMany(f => f.Students)
                .HasForeignKey(s => s.FacultyId)
                .OnDelete(DeleteBehavior.Restrict);
        }
    }
}
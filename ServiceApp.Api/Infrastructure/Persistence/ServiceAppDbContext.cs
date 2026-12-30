using Microsoft.EntityFrameworkCore;
using ServiceApp.Api.Domain.Entities;

namespace ServiceApp.Api.Infrastructure.Persistence;

public sealed class ServiceAppDbContext(DbContextOptions<ServiceAppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<ServiceRequest> ServiceRequests => Set<ServiceRequest>();
    public DbSet<Report> Reports => Set<Report>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(user => user.Id);
            entity.HasIndex(user => user.Login).IsUnique();
            entity.Property(user => user.Login).HasMaxLength(100).IsRequired();
            entity.Property(user => user.Name).HasMaxLength(200).IsRequired();
            entity.Property(user => user.PasswordHash).IsRequired();
        });

        modelBuilder.Entity<ServiceRequest>(entity =>
        {
            entity.HasKey(request => request.Id);
            entity.Property(request => request.ClientName).HasMaxLength(200).IsRequired();
            entity.Property(request => request.ProblemDescription).HasMaxLength(2000).IsRequired();
            entity.Property(request => request.Vehicle).HasMaxLength(200).IsRequired();
            entity.Property(request => request.Status).HasConversion<string>().HasMaxLength(30).IsRequired();
        });

        modelBuilder.Entity<Report>(entity =>
        {
            entity.HasKey(report => report.Id);
            entity.Property(report => report.EmployeeName).HasMaxLength(200).IsRequired();
            entity.Property(report => report.Services).HasMaxLength(4000).IsRequired();
            entity.HasOne<ServiceRequest>().WithMany().HasForeignKey(report => report.ServiceRequestId)
                .OnDelete(DeleteBehavior.NoAction);
        });
    }
}

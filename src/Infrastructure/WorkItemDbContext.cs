using Enterprise.Domain;
using Microsoft.EntityFrameworkCore;

namespace Enterprise.Infrastructure;

public sealed class WorkItemDbContext(DbContextOptions<WorkItemDbContext> options) : DbContext(options)
{
    public DbSet<WorkItem> WorkItems => Set<WorkItem>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<WorkItem>(item =>
        {
            item.ToTable("WorkItems", table =>
                table.HasCheckConstraint("CK_WorkItems_Status", "[Status] IN (0, 1)"));
            item.HasKey(entity => entity.Id);
            item.Property(entity => entity.Id).ValueGeneratedNever();
            item.Property(entity => entity.Title).HasMaxLength(WorkItem.MaximumTitleLength).IsRequired();
            item.Property(entity => entity.Status).HasConversion<int>();
        });
    }
}

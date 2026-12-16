using Microsoft.EntityFrameworkCore;

namespace MyApp.Projects;

/// <summary>The module's own tables, in the schema <see cref="Schema"/>.</summary>
internal sealed class ProjectsDbContext(DbContextOptions<ProjectsDbContext> options) : DbContext(options)
{
    public const string Schema = "projects";

    public DbSet<Project> Projects => Set<Project>();

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.Entity<Project>(project =>
        {
            project.ToTable("projects");
            project.Property(p => p.Id).HasColumnName("id").ValueGeneratedNever();
            project.Property(p => p.Name).HasColumnName("name").HasMaxLength(ProjectLimits.Name);
            project.Property(p => p.Description).HasColumnName("description").HasMaxLength(ProjectLimits.Description);
            project.Property(p => p.Status).HasColumnName("status").HasMaxLength(20);
            project.Property(p => p.DueDate).HasColumnName("due_date");
            project.Property(p => p.CreatedAt).HasColumnName("created_at");
            project.HasIndex(p => p.Name);
        });
}

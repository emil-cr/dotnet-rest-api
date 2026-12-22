using Microsoft.EntityFrameworkCore;
using org.company.data.Entities;

namespace org.company.data;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public const string ProjectNameUniqueIndex = "IX_Projects_NormalizedName";
    public const string SprintNameUniqueIndex = "IX_Sprints_ProjectId_NormalizedName";
    public const string SprintProjectForeignKey = "FK_Sprints_Projects_ProjectId";

    public DbSet<ProjectEntity> Projects => Set<ProjectEntity>();
    public DbSet<SprintEntity> Sprints => Set<SprintEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var projects = modelBuilder.Entity<ProjectEntity>();
        projects.ToTable("Projects");
        projects.HasKey(project => project.Id);
        projects.Property(project => project.Name).HasMaxLength(200).IsRequired();
        projects.Property(project => project.Description).IsRequired();
        projects.Property(project => project.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("now()");
        projects.Property<string>("NormalizedName")
            .HasComputedColumnSql("lower(\"Name\")", stored: true);
        projects.HasIndex("NormalizedName").IsUnique().HasDatabaseName(ProjectNameUniqueIndex);

        var sprints = modelBuilder.Entity<SprintEntity>();
        sprints.ToTable("Sprints", table =>
        {
            table.HasCheckConstraint("CK_Sprints_State", "\"State\" IN ('New', 'Active', 'Closed')");
            table.HasCheckConstraint("CK_Sprints_Dates", "\"EndDate\" >= \"StartDate\"");
        });
        sprints.HasKey(sprint => sprint.Id);
        sprints.Property(sprint => sprint.Name).HasMaxLength(200).IsRequired();
        sprints.Property(sprint => sprint.State).HasMaxLength(6).IsRequired();
        sprints.Property<string>("NormalizedName")
            .HasComputedColumnSql("lower(\"Name\")", stored: true);
        sprints.HasIndex(nameof(SprintEntity.ProjectId), "NormalizedName")
            .IsUnique().HasDatabaseName(SprintNameUniqueIndex);
        sprints.HasOne<ProjectEntity>().WithMany()
            .HasForeignKey(sprint => sprint.ProjectId)
            .HasConstraintName(SprintProjectForeignKey)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
using Microsoft.EntityFrameworkCore;
using org.company.data.Entities;

namespace org.company.data;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public const string ProjectNameUniqueIndex = "IX_Projects_NormalizedName";
    public const string ProjectKeyUniqueIndex = "IX_Projects_Key";
    public const string SprintNameUniqueIndex = "IX_Sprints_ProjectId_NormalizedName";
    public const string SprintActiveUniqueIndex = "IX_Sprints_ProjectId_Active";
    public const string SprintProjectForeignKey = "FK_Sprints_Projects_ProjectId";
    public const string StoryProjectForeignKey = "fk_stories_project";
    public const string StorySprintForeignKey = "fk_stories_sprint";

    public DbSet<ProjectEntity> Projects => Set<ProjectEntity>();
    public DbSet<SprintEntity> Sprints => Set<SprintEntity>();
    public DbSet<StoryEntity> Stories => Set<StoryEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var projects = modelBuilder.Entity<ProjectEntity>();
        projects.ToTable("Projects", table =>
            table.HasCheckConstraint("CK_Projects_Key", "\"Key\" ~ '^[A-Z]{5}$'"));
        projects.HasKey(project => project.Id);
        projects.Property(project => project.Key).HasMaxLength(5).IsRequired();
        projects.HasIndex(project => project.Key).IsUnique().HasDatabaseName(ProjectKeyUniqueIndex);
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
        sprints.HasAlternateKey(sprint => new { sprint.Id, sprint.ProjectId });
        sprints.Property(sprint => sprint.Name).HasMaxLength(200).IsRequired();
        sprints.Property(sprint => sprint.State).HasMaxLength(6)
            .HasConversion(state => SprintStateValues.Format(state), value => SprintStateValues.Parse(value))
            .IsRequired();
        sprints.Property<string>("NormalizedName")
            .HasComputedColumnSql("lower(\"Name\")", stored: true);
        sprints.HasIndex(nameof(SprintEntity.ProjectId), "NormalizedName")
            .IsUnique().HasDatabaseName(SprintNameUniqueIndex);
        sprints.HasIndex(sprint => sprint.ProjectId).IsUnique()
            .HasFilter("\"State\" = 'Active'").HasDatabaseName(SprintActiveUniqueIndex);
        sprints.HasOne<ProjectEntity>().WithMany()
            .HasForeignKey(sprint => sprint.ProjectId)
            .HasConstraintName(SprintProjectForeignKey)
            .OnDelete(DeleteBehavior.Restrict);

        var stories = modelBuilder.Entity<StoryEntity>();
        stories.ToTable("stories", table =>
        {
            table.HasCheckConstraint("stories_valid_status", "status IN ('New', 'In preparation', 'Ready', 'Development', 'Test', 'Completed', 'Closed')");
            table.HasCheckConstraint("stories_valid_points", "story_points IN (1, 2, 3, 5, 8, 13, 20)");
        });
        stories.HasKey(story => story.Id);
        stories.Property(story => story.Id).HasColumnName("id").UseIdentityAlwaysColumn();
        stories.Property(story => story.Name).HasColumnName("name").HasMaxLength(200).IsRequired();
        stories.Property(story => story.Description).HasColumnName("description").IsRequired();
        stories.Property(story => story.Status).HasColumnName("status").HasMaxLength(20)
            .HasConversion(status => StoryStatusValues.Format(status), value => StoryStatusValues.Parse(value))
            .HasDefaultValue(StoryStatus.New).IsRequired();
        stories.Property(story => story.ProjectId).HasColumnName("project_id");
        stories.Property(story => story.SprintId).HasColumnName("sprint_id");
        stories.Property(story => story.StoryPoints).HasColumnName("story_points");
        stories.HasOne<ProjectEntity>().WithMany()
            .HasForeignKey(story => story.ProjectId)
            .HasConstraintName(StoryProjectForeignKey)
            .OnDelete(DeleteBehavior.Restrict);
        stories.HasOne<SprintEntity>().WithMany()
            .HasForeignKey(story => new { story.SprintId, story.ProjectId })
            .HasPrincipalKey(sprint => new { sprint.Id, sprint.ProjectId })
            .HasConstraintName(StorySprintForeignKey)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
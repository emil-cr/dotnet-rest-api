using Microsoft.EntityFrameworkCore;
using org.company.data.Entities;

namespace org.company.data;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public const string ProductNameUniqueIndex = "IX_Products_NormalizedName";
    public const string ProjectNameUniqueIndex = "IX_Projects_NormalizedName";
    public const string SprintNameUniqueIndex = "IX_Sprints_ProjectId_NormalizedName";
    public const string SprintProjectForeignKey = "FK_Sprints_Projects_ProjectId";

    public DbSet<ProductEntity> Products => Set<ProductEntity>();
    public DbSet<CategoryEntity> Categories => Set<CategoryEntity>();
    public DbSet<ProjectEntity> Projects => Set<ProjectEntity>();
    public DbSet<SprintEntity> Sprints => Set<SprintEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        var products = modelBuilder.Entity<ProductEntity>();
        products.ToTable("Products");
        products.HasKey(product => product.Id);
        products.Property(product => product.Name).HasMaxLength(200).IsRequired();
        products.Property<string>("NormalizedName")
            .HasComputedColumnSql("lower(\"Name\")", stored: true);
        products.HasIndex("NormalizedName").IsUnique().HasDatabaseName(ProductNameUniqueIndex);
        products.Property(product => product.Price).HasPrecision(18, 2);
        products.Property(product => product.CreatedBy).HasColumnName("created_by");
        products.Property(product => product.ChangedBy).HasColumnName("changed_by");
        products.HasData(
            new ProductEntity { Id = 1, Name = "Notebook", Price = 4.99m },
            new ProductEntity { Id = 2, Name = "Pen", Price = 1.49m },
            new ProductEntity { Id = 3, Name = "Desk Lamp", Price = 24.99m });

        var categories = modelBuilder.Entity<CategoryEntity>();
        categories.ToTable("Categories");
        categories.HasKey(category => category.Id);
        categories.Property(category => category.Name).HasMaxLength(200).IsRequired();
        categories.HasData(
            new CategoryEntity { Id = 1, Name = "Stationery" },
            new CategoryEntity { Id = 2, Name = "Lighting" });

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
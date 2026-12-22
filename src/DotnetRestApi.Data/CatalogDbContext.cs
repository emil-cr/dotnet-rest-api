using Microsoft.EntityFrameworkCore;
using org.company.data.Entities;

namespace org.company.data;

public sealed class CatalogDbContext(DbContextOptions<CatalogDbContext> options) : DbContext(options)
{
    public const string ProductNameUniqueIndex = "IX_Products_NormalizedName";
    public const string ProjectNameUniqueIndex = "IX_Projects_NormalizedName";

    public DbSet<ProductEntity> Products => Set<ProductEntity>();
    public DbSet<CategoryEntity> Categories => Set<CategoryEntity>();
    public DbSet<ProjectEntity> Projects => Set<ProjectEntity>();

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
    }
}
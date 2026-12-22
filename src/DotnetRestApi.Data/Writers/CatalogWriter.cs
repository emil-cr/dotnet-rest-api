using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;
using org.company.data.Entities;
using org.company.data.Exceptions;

namespace org.company.data.Writers;

public sealed class CatalogWriter(CatalogDbContext context, ILogger<CatalogWriter> logger) : ICatalogWriter
{
    public async Task<ProductEntity> AddProductAsync(string name, decimal price, string email, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        var product = new ProductEntity { Name = name, Price = price, CreatedBy = email, ChangedBy = email };
        context.Products.Add(product);
        await SaveProductChangesAsync(cancellationToken);
        logger.LogDebug("Inserted product {ProductId} into PostgreSQL", product.Id);
        return product;
    }

    public async Task<ProductEntity?> UpdateProductAsync(
        int id, string name, decimal price, string email, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(email);
        var product = await context.Products.SingleOrDefaultAsync(product => product.Id == id, cancellationToken);
        if (product is null)
        {
            return null;
        }

        product.Name = name;
        product.Price = price;
        product.ChangedBy = email;
        await SaveProductChangesAsync(cancellationToken);
        logger.LogDebug("Updated product {ProductId} in PostgreSQL", id);
        return product;
    }

    public async Task<bool> DeleteProductAsync(int id, CancellationToken cancellationToken)
    {
        var deleted = await context.Products.Where(product => product.Id == id)
            .ExecuteDeleteAsync(cancellationToken);
        logger.LogDebug("PostgreSQL product delete for {ProductId} removed {RowCount} rows", id, deleted);
        return deleted > 0;
    }

    public async Task<CategoryEntity> AddCategoryAsync(string name, CancellationToken cancellationToken)
    {
        var category = new CategoryEntity { Name = name };
        context.Categories.Add(category);
        await context.SaveChangesAsync(cancellationToken);
        logger.LogDebug("Inserted category {CategoryId} into PostgreSQL", category.Id);
        return category;
    }

    public async Task<CategoryEntity?> UpdateCategoryAsync(int id, string name, CancellationToken cancellationToken)
    {
        var category = await context.Categories.SingleOrDefaultAsync(category => category.Id == id, cancellationToken);
        if (category is null)
        {
            return null;
        }

        category.Name = name;
        await context.SaveChangesAsync(cancellationToken);
        logger.LogDebug("Updated category {CategoryId} in PostgreSQL", id);
        return category;
    }

    public async Task<bool> DeleteCategoryAsync(int id, CancellationToken cancellationToken)
    {
        var deleted = await context.Categories.Where(category => category.Id == id)
            .ExecuteDeleteAsync(cancellationToken);
        logger.LogDebug("PostgreSQL category delete for {CategoryId} removed {RowCount} rows", id, deleted);
        return deleted > 0;
    }

    public async Task<ProjectEntity> AddProjectAsync(string name, string description, CancellationToken cancellationToken)
    {
        var project = new ProjectEntity { Name = name, Description = description };
        context.Projects.Add(project);
        await SaveProjectChangesAsync(cancellationToken);
        logger.LogDebug("Inserted project {ProjectId} into PostgreSQL", project.Id);
        return project;
    }

    public async Task<ProjectEntity?> UpdateProjectAsync(int id, string name, string description, CancellationToken cancellationToken)
    {
        var project = await context.Projects.SingleOrDefaultAsync(project => project.Id == id, cancellationToken);
        if (project is null)
        {
            return null;
        }

        project.Name = name;
        project.Description = description;
        await SaveProjectChangesAsync(cancellationToken);
        logger.LogDebug("Updated project {ProjectId} in PostgreSQL", id);
        return project;
    }

    public async Task<bool> DeleteProjectAsync(int id, CancellationToken cancellationToken)
    {
        var deleted = await context.Projects.Where(project => project.Id == id)
            .ExecuteDeleteAsync(cancellationToken);
        logger.LogDebug("PostgreSQL project delete for {ProjectId} removed {RowCount} rows", id, deleted);
        return deleted > 0;
    }

    private async Task SaveProjectChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: CatalogDbContext.ProjectNameUniqueIndex
            })
        {
            throw new DuplicateProjectNameException(exception);
        }
    }

    private async Task SaveProductChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (
            exception.InnerException is PostgresException
            {
                SqlState: PostgresErrorCodes.UniqueViolation,
                ConstraintName: CatalogDbContext.ProductNameUniqueIndex
            })
        {
            throw new DuplicateProductNameException(exception);
        }
    }
}

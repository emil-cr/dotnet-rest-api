namespace org.company.data.Entities;

public sealed class ProductEntity
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public decimal Price { get; set; }
}
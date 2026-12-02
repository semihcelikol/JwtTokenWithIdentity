namespace JwtTokenWithIdentity.Data;

public sealed class Product
{
    public const int NameMaxLength = 60;

    public int Id { get; init; }

    public required string Name { get; set; }

    public decimal UnitPrice { get; set; }
}

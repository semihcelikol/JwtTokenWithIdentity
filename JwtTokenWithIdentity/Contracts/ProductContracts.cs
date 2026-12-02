using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using JwtTokenWithIdentity.Data;

namespace JwtTokenWithIdentity.Contracts;

public sealed record ProductResponse(int Id, string Name, decimal UnitPrice)
{
    /// <summary>Single mapping, used both in database projections and for in-memory entities.</summary>
    public static Expression<Func<Product, ProductResponse>> Projection { get; } =
        product => new ProductResponse(product.Id, product.Name, product.UnitPrice);

    private static readonly Func<Product, ProductResponse> CompiledProjection = Projection.Compile();

    public static ProductResponse From(Product product) => CompiledProjection(product);
}

public sealed record SaveProductRequest(
    [Required, StringLength(Product.NameMaxLength)] string Name,
    [Range(typeof(decimal), "0", "1000000")] decimal UnitPrice);

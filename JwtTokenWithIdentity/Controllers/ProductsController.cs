using JwtTokenWithIdentity.Authentication;
using JwtTokenWithIdentity.Contracts;
using JwtTokenWithIdentity.Data;
using JwtTokenWithIdentity.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace JwtTokenWithIdentity.Controllers;

/// <summary>Any signed-in user can read; only admins and managers can change products.</summary>
[ApiController]
[Authorize]
[Route("api/products")]
public sealed class ProductsController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<PagedResponse<ProductResponse>>(StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll([FromQuery] PageRequest pagination, CancellationToken cancellationToken) =>
        Ok(await db.Products
            .AsNoTracking()
            .OrderBy(product => product.Name)
            .Select(ProductResponse.Projection)
            .ToPagedResponseAsync(pagination, cancellationToken));

    [HttpGet("{id:int}")]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(int id, CancellationToken cancellationToken)
    {
        var product = await db.Products
            .AsNoTracking()
            .Where(candidate => candidate.Id == id)
            .Select(ProductResponse.Projection)
            .SingleOrDefaultAsync(cancellationToken);

        return product is null ? NotFound() : Ok(product);
    }

    [HttpPost]
    [Authorize(Policy = Policies.ManageProducts)]
    [ProducesResponseType<ProductResponse>(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Create(SaveProductRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        if (await NameIsTakenAsync(name, exceptId: null, cancellationToken))
        {
            return NameConflict(name);
        }

        var product = new Product { Name = name, UnitPrice = request.UnitPrice };
        db.Products.Add(product);
        await db.SaveChangesAsync(cancellationToken);

        return CreatedAtAction(nameof(GetById), new { id = product.Id }, ProductResponse.From(product));
    }

    [HttpPut("{id:int}")]
    [Authorize(Policy = Policies.ManageProducts)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(int id, SaveProductRequest request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();
        if (await NameIsTakenAsync(name, exceptId: id, cancellationToken))
        {
            return NameConflict(name);
        }

        var updated = await db.Products
            .Where(product => product.Id == id)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(product => product.Name, name)
                                  .SetProperty(product => product.UnitPrice, request.UnitPrice),
                cancellationToken);

        return updated == 0 ? NotFound() : NoContent();
    }

    [HttpDelete("{id:int}")]
    [Authorize(Policy = Policies.ManageProducts)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var deleted = await db.Products.Where(product => product.Id == id).ExecuteDeleteAsync(cancellationToken);
        return deleted == 0 ? NotFound() : NoContent();
    }

    private Task<bool> NameIsTakenAsync(string name, int? exceptId, CancellationToken cancellationToken) =>
        db.Products.AnyAsync(product => product.Name == name && product.Id != exceptId, cancellationToken);

    private ObjectResult NameConflict(string name) =>
        Problem(statusCode: StatusCodes.Status409Conflict, title: $"A product named '{name}' already exists.");
}

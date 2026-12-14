using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Products.Commands.UpdateProductCategory;

/// <summary>Renames a category. 404 for an unknown id, 409 when the name is taken.</summary>
public sealed record UpdateProductCategoryCommand(Guid Id, string Name) : IRequest<ProductCategoryDto>;

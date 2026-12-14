using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Products.Commands.CreateProductCategory;

/// <summary>Adds a category at the end of the list. 409 when the name is taken.</summary>
public sealed record CreateProductCategoryCommand(string Name) : IRequest<ProductCategoryDto>;

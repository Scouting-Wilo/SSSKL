using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Products.Commands.ReorderProductCategories;

/// <summary>Puts the categories in the order of <paramref name="OrderedIds"/>; returns them in the new order.</summary>
public sealed record ReorderProductCategoriesCommand(IReadOnlyList<Guid> OrderedIds) : IRequest<IReadOnlyList<ProductCategoryDto>>;

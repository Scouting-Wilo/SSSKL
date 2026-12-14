using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Products.Queries.GetProductCategories;

/// <summary>The product categories in POS order.</summary>
public sealed record GetProductCategoriesQuery : IRequest<IReadOnlyList<ProductCategoryDto>>;

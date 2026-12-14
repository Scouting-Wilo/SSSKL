using Mediator;

namespace SSSKL.Application.Features.Products.Commands.DeleteProductCategory;

/// <summary>Deletes a category; its products move to "no category". 404 for an unknown id.</summary>
public sealed record DeleteProductCategoryCommand(Guid Id) : IRequest;

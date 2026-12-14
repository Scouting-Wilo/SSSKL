using Mediator;

namespace SSSKL.Application.Features.Products.Commands.DeleteProductImage;

/// <summary>Removes the product's picture; a no-op when it has none.</summary>
public sealed record DeleteProductImageCommand(Guid Id) : IRequest;

using Mediator;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Application.Features.Products.Commands.UpdateProductImage;

/// <summary>Replaces the product's picture: re-encoded to a square JPEG of at most <see cref="UpdateProductImageHandler.Size"/> px.</summary>
public sealed record UpdateProductImageCommand(Guid Id, Stream ImageContent, string ContentType) : IRequest<ProductDto>;

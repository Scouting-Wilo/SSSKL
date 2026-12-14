using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SSSKL.Application.Features.Products.Commands.CreateProduct;
using SSSKL.Application.Features.Products.Commands.DeleteProduct;
using SSSKL.Application.Features.Products.Commands.DeleteProductImage;
using SSSKL.Application.Features.Products.Commands.UpdateProduct;
using SSSKL.Application.Features.Products.Commands.UpdateProductImage;
using SSSKL.Application.Features.Products.Queries.GetAllProducts;
using SSSKL.Application.Features.Products.Queries.GetProductById;
using SSSKL.Application.Features.Products.Queries.GetProducts;
using SSSKL.Application.Util;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Web.Controllers.v1;

[Authorize]
[Route("v1/[controller]")]
[ApiController]
public class ProductController(ISender sender) : ControllerBase
{
    // GET v1/product
    [AllowAnonymous]
    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] int skip = 0, [FromQuery] int take = 15, [FromQuery] bool all = false)
    {
        if (all)
        {
            return Ok(await sender.Send(new GetAllProductsQuery()));
        }

        return Ok(await sender.Send(new GetProductsQuery(skip, take)));
    }

    // GET v1/product/{id}
    [AllowAnonymous]
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ProductDto>> GetById(Guid id)
    {
        return Ok(await sender.Send(new GetProductByIdQuery(id)));
    }

    // POST v1/product
    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<ProductDto>> Create([FromBody] ProductCreateDto? dto)
    {
        if (dto == null) return BadRequest();

        if (ModelState.Values.SelectMany(v => v.Errors).Any())
        {
            return BadRequest(ModelState);
        }

        var product = await sender.Send(new CreateProductCommand(dto));
        return CreatedAtAction(nameof(GetById), new { id = product.Id }, product);
    }

    // PUT v1/product/{id}
    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] ProductUpdateDto dto)
    {
        if (ModelState.Values.SelectMany(v => v.Errors).Any())
        {
            return BadRequest(ModelState);
        }

        await sender.Send(new UpdateProductCommand(id, dto));
        return NoContent();
    }

    // POST v1/product/{id}/image: the POS picture, re-encoded to a square JPEG. JSON base64 like the event image,
    // because iOS PWAs with a service worker can drop multipart bodies.
    [Authorize(Roles = "Admin")]
    [HttpPost("{id:guid}/image")]
    public async Task<ActionResult<ProductDto>> UpdateImage(Guid id, [FromBody] Base64FileUploadDto? image)
    {
        if (image == null || !Base64FileDecoder.TryDecode(image.Base64Content, out var bytes))
        {
            return BadRequest("Image file is required.");
        }

        var contentType = ContentTypeToExtensionMapper.NormalizeContentType(image.ContentType, image.FileName);
        if (contentType == null) return BadRequest(WebImage.UnreadableMessage);
        if (WebImage.IsHeic(contentType)) return BadRequest(WebImage.HeicMessage);

        try
        {
            using var stream = new MemoryStream(bytes);
            return Ok(await sender.Send(new UpdateProductImageCommand(id, stream, contentType)));
        }
        catch (ArgumentException ex) when (ex.Message is WebImage.UnreadableMessage or WebImage.HeicMessage)
        {
            return BadRequest(ex.Message);
        }
    }

    // DELETE v1/product/{id}/image
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:guid}/image")]
    public async Task<IActionResult> DeleteImage(Guid id)
    {
        await sender.Send(new DeleteProductImageCommand(id));
        return NoContent();
    }

    // DELETE v1/product/{id}
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        await sender.Send(new DeleteProductCommand(id));
        return NoContent();
    }
}

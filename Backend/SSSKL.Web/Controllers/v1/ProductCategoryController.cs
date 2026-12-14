using Mediator;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SSSKL.Application.Features.Products.Commands.CreateProductCategory;
using SSSKL.Application.Features.Products.Commands.DeleteProductCategory;
using SSSKL.Application.Features.Products.Commands.ReorderProductCategories;
using SSSKL.Application.Features.Products.Commands.UpdateProductCategory;
using SSSKL.Application.Features.Products.Queries.GetProductCategories;
using SSSKL.Contracts.Dto.Api.v1;

namespace SSSKL.Web.Controllers.v1;

/// <summary>The POS product categories. Everyone signed in reads them; admins manage them.</summary>
[Authorize]
[Route("v1/[controller]")]
[ApiController]
public class ProductCategoryController(ISender sender) : ControllerBase
{
    // GET v1/productcategory
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<ProductCategoryDto>>> GetAll()
    {
        return Ok(await sender.Send(new GetProductCategoriesQuery()));
    }

    // POST v1/productcategory
    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<ProductCategoryDto>> Create([FromBody] ProductCategorySaveDto? dto)
    {
        if (dto == null) return BadRequest();
        var category = await sender.Send(new CreateProductCategoryCommand(dto.Name));
        return Created($"/api/v1/productcategory/{category.Id}", category);
    }

    // PUT v1/productcategory/{id}: rename
    [Authorize(Roles = "Admin")]
    [HttpPut("{id:guid}")]
    public async Task<ActionResult<ProductCategoryDto>> Update(Guid id, [FromBody] ProductCategorySaveDto? dto)
    {
        if (dto == null) return BadRequest();
        return Ok(await sender.Send(new UpdateProductCategoryCommand(id, dto.Name)));
    }

    // PUT v1/productcategory/order: the new order, every category id first one first
    [Authorize(Roles = "Admin")]
    [HttpPut("order")]
    public async Task<ActionResult<IReadOnlyList<ProductCategoryDto>>> Reorder([FromBody] ProductCategoryOrderDto? dto)
    {
        if (dto == null) return BadRequest();
        return Ok(await sender.Send(new ReorderProductCategoriesCommand(dto.Ids.ToList())));
    }

    // DELETE v1/productcategory/{id}: its products move to "no category"
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        await sender.Send(new DeleteProductCategoryCommand(id));
        return NoContent();
    }
}

using MediatR;
using Microsoft.AspNetCore.Mvc;
using Reward.Application.Features.InventoryUseCase.AddItemToInventory;
using Reward.Application.Features.InventoryUseCase.ConsumeConsumable;
using Reward.Application.Features.InventoryUseCase.EquipItem;
using Reward.Application.Features.InventoryUseCase.GetHeroInventory;
using Reward.Application.Features.InventoryUseCase.RemoveItemFromInventory;
using Reward.Application.Features.InventoryUseCase.UnequipItem;
using Reward.Presentation.DTO;

namespace Reward.Presentation.Controllers;

[ApiController]
[Route("api/rewards/v1/heroes/{heroId:guid}/inventory")]
public sealed class InventoryController(ISender sender) : ControllerBase
{
    [HttpPost("items")]
    public async Task<IActionResult> AddItemAsync(
        Guid heroId,
        AddItemToInventoryRequest request,
        CancellationToken cancellationToken
    )
    {
        AddItemToInventoryResult result = await sender.Send<AddItemToInventoryResult>(
            new AddItemToInventoryCommand(heroId, request.ItemId, request.IdempotencyKey),
            cancellationToken
        );

        return result.AlreadyExists
            ? Ok(result)
            : Created($"/api/rewards/v1/heroes/{heroId}/inventory", result);
    }

    [HttpGet]
    public async Task<IActionResult> GetByHeroIdAsync(
        Guid heroId,
        CancellationToken cancellationToken
    )
    {
        HeroInventory? inventory = await sender.Send(
            new GetHeroInventoryQuery(heroId),
            cancellationToken
        );
        return inventory is null
            ? NotFound(
                new { code = "INVENTORY_NOT_CREATED", message = "This hero has no bag yet." }
            )
            : Ok(inventory);
    }

    [HttpDelete("items/{itemInstanceId:guid}")]
    public async Task<IActionResult> RemoveItemAsync(
        Guid heroId,
        Guid itemInstanceId,
        CancellationToken cancellationToken
    )
    {
        await sender.Send(
            new RemoveItemFromInventoryCommand(heroId, itemInstanceId),
            cancellationToken
        );

        return NoContent();
    }

    [HttpPut("items/{itemInstanceId:guid}/equipment")]
    public async Task<IActionResult> EquipItemAsync(
        Guid heroId,
        Guid itemInstanceId,
        EquipItemRequest request,
        CancellationToken cancellationToken
    )
    {
        await sender.Send(
            new EquipItemCommand(heroId, itemInstanceId, request.SlotId),
            cancellationToken
        );

        return NoContent();
    }

    [HttpDelete("items/{itemInstanceId:guid}/equipment")]
    public async Task<IActionResult> UnequipItemAsync(
        Guid heroId,
        Guid itemInstanceId,
        CancellationToken cancellationToken
    )
    {
        await sender.Send(new UnequipItemCommand(heroId, itemInstanceId), cancellationToken);

        return NoContent();
    }

    [HttpPost("items/{itemInstanceId:guid}/consume")]
    public async Task<IActionResult> ConsumeAsync(
        Guid heroId,
        Guid itemInstanceId,
        ConsumeConsumableRequest request,
        CancellationToken cancellationToken
    )
    {
        ConsumeConsumableResult result = await sender.Send<ConsumeConsumableResult>(
            new ConsumeConsumableCommand(heroId, itemInstanceId, request.IdempotencyKey),
            cancellationToken
        );

        return Ok(result);
    }
}

using MediatR;
using Microsoft.Extensions.Logging;
using Reward.Domain.Entities;
using Reward.Domain.Repositories;
using Reward.Domain.Services;

namespace Reward.Application.Features.InventoryUseCase.RefillRunFlasks;

public sealed class RefillRunFlasksCommandHandler(
    IInventoryRepository repository,
    IClock clock,
    ILogger<RefillRunFlasksCommandHandler> logger
) : IRequestHandler<RefillRunFlasksCommand, bool>
{
    public async Task<bool> Handle(
        RefillRunFlasksCommand request,
        CancellationToken cancellationToken
    )
    {
        DateTimeOffset now = clock.UtcNow;
        // Every hero has a bag: one that never received an item gets its empty bag here.
        Inventory? inventory = await repository.GetByHeroIdForUpdateAsync(
            request.HeroId,
            cancellationToken
        );
        if (inventory is null)
        {
            inventory = Inventory.CreateEmpty(request.HeroId, now);
            repository.AddInventory(inventory);
        }

        var charges = new Dictionary<Item, int>();
        foreach ((Guid flaskId, int count) in Flasks.ChargesFor(request.ClassCode))
        {
            Item flask = await repository.GetItemByIdAsync(flaskId, cancellationToken)
                ?? throw new KeyNotFoundException($"Flask '{flaskId}' is not in the catalogue.");
            charges.Add(flask, count);
        }

        IReadOnlyList<ItemInstance>? stacks = inventory.RefillFlasks(request.RunId, charges, now);
        if (stacks is null)
        {
            return false;
        }

        foreach (ItemInstance stack in stacks)
        {
            repository.AddItemInstance(stack);
        }

        foreach (Item skipped in charges.Keys.Where(flask => stacks.All(s => s.ItemId != flask.Id)))
        {
            logger.LogWarning(
                "No free potion slot for the {Flask} of hero {HeroId} entering run {RunId}",
                skipped.Name,
                request.HeroId,
                request.RunId
            );
        }

        return true;
    }
}

using FluentAssertions;
using Moq;
using Reward.Application.Authorization;
using Reward.Application.Features.InventoryUseCase.ConsumeConsumable;
using Reward.Application.Features.InventoryUseCase.EquipItem;
using Reward.Application.Features.InventoryUseCase.UnequipItem;
using Reward.Application.Messaging;
using Reward.Application.Ports;
using Reward.Contracts.Events.V1;
using Reward.Domain.Entities;
using Reward.Domain.Enums;
using Reward.Domain.Exceptions;
using Reward.Domain.Repositories;
using Reward.Domain.Services;

namespace Reward.Test.Features.InventoryUseCase;

/// <summary>
/// Transactional outbox for inventory changes: every committed equip, unequip and
/// consumption enqueues exactly one integration event in the same unit of work, and a
/// refused, no-op or replayed command enqueues none.
/// </summary>
public sealed class InventoryOutboxEventsTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 26, 12, 0, 0, TimeSpan.Zero);

    private static readonly EquipmentSlot RightHand = new()
    {
        Id = Guid.NewGuid(),
        Name = "RIGHT_HAND",
    };

    private static readonly EquipmentSlot LeftHand = new()
    {
        Id = Guid.NewGuid(),
        Name = "LEFT_HAND",
    };

    private readonly Guid _heroId = Guid.NewGuid();
    private readonly Mock<IInventoryRepository> _repository = new();
    private readonly List<OutboxMessage> _outbox = [];

    public InventoryOutboxEventsTests()
    {
        _repository
            .Setup(repository => repository.AddOutboxMessage(It.IsAny<OutboxMessage>()))
            .Callback<OutboxMessage>(_outbox.Add);
        _repository
            .Setup(repository =>
                repository.GetEquipmentSlotsByNamesAsync(
                    It.IsAny<IReadOnlyCollection<string>>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                (IReadOnlyCollection<string> names, CancellationToken _) =>
                    new[] { RightHand, LeftHand }.Where(slot => names.Contains(slot.Name)).ToList()
            );
        _repository
            .Setup(repository =>
                repository.GetConsumableUseByIdempotencyKeyAsync(
                    It.IsAny<string>(),
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync((ConsumableUse?)null);
    }

    [Fact]
    public async Task Equip_Committed_EnqueuesOneEquipmentChangedEventWithDisplacedItems()
    {
        ItemInstance worn = CreateItem("SWORD", ItemInstanceStatus.Equipped);
        worn.Equipment = [new Equipment { HeroId = _heroId, SlotId = RightHand.Id }];
        ItemInstance greatsword = CreateItem("TWO_HANDED_SWORD");
        GivenInventory(worn, greatsword);

        await CreateEquipHandler()
            .Handle(
                new EquipItemCommand(_heroId, greatsword.Id, RightHand.Id),
                TestContext.Current.CancellationToken
            );

        OutboxMessage message = _outbox.Should().ContainSingle().Subject;
        message.Type.Should().Be("rewards.equipment-changed");
        message.Version.Should().Be(1);
        message.CorrelationId.Should().Be(_heroId.ToString());
        EquipmentChanged payload = EquipmentChanged.Parser.ParseFrom(message.Payload);
        payload.Change.Should().Be(InventoryOutboxMessages.Equipped);
        payload.ItemInstanceId.Should().Be(greatsword.Id.ToString());
        payload.ItemId.Should().Be(greatsword.ItemId.ToString());
        payload.SlotCodes.Should().BeEquivalentTo("RIGHT_HAND", "LEFT_HAND");
        payload.DisplacedItemInstanceIds.Should().Equal(worn.Id.ToString());
    }

    [Fact]
    public async Task Equip_Refused_EnqueuesNothing()
    {
        ItemInstance reserved = CreateItem("SWORD", ItemInstanceStatus.Reserved);
        GivenInventory(reserved);

        Func<Task> act = () =>
            CreateEquipHandler()
                .Handle(
                    new EquipItemCommand(_heroId, reserved.Id, RightHand.Id),
                    TestContext.Current.CancellationToken
                );

        await act.Should().ThrowAsync<ItemUnavailableException>();
        _outbox.Should().BeEmpty();
    }

    [Fact]
    public async Task Unequip_Committed_EnqueuesUnequippedEventWithFreedSlots()
    {
        ItemInstance worn = CreateItem("SWORD", ItemInstanceStatus.Equipped);
        worn.Equipment = [new Equipment { HeroId = _heroId, SlotId = RightHand.Id }];
        GivenInventory(worn);

        await new UnequipItemCommandHandler(_repository.Object, new FixedClock()).Handle(
            new UnequipItemCommand(_heroId, worn.Id),
            TestContext.Current.CancellationToken
        );

        EquipmentChanged payload = EquipmentChanged.Parser.ParseFrom(
            _outbox.Should().ContainSingle().Subject.Payload
        );
        payload.Change.Should().Be(InventoryOutboxMessages.Unequipped);
        payload.SlotCodes.Should().Equal("RIGHT_HAND");
        payload.DisplacedItemInstanceIds.Should().BeEmpty();
    }

    [Fact]
    public async Task Unequip_ItemNotEquipped_IsANoOpAndEnqueuesNothing()
    {
        ItemInstance inBag = CreateItem("SWORD");
        GivenInventory(inBag);

        await new UnequipItemCommandHandler(_repository.Object, new FixedClock()).Handle(
            new UnequipItemCommand(_heroId, inBag.Id),
            TestContext.Current.CancellationToken
        );

        _outbox.Should().BeEmpty();
    }

    [Fact]
    public async Task Consume_Committed_EnqueuesOneConsumedEventCausedByTheIdempotencyKey()
    {
        ItemInstance potion = CreateItem("POTION", quantity: 3);
        potion.Item.Effects.Add(
            new ItemEffect(ConsumableEffectCode.RestoreHp, CombatModifierType.Percent, 25, 0)
        );
        GivenInventory(potion);

        await new ConsumeConsumableCommandHandler(_repository.Object, new FixedClock()).Handle(
            new ConsumeConsumableCommand(
                _heroId,
                potion.Id,
                "use-42",
                [ConsumableEffectCode.RestoreHp]
            ),
            TestContext.Current.CancellationToken
        );

        OutboxMessage message = _outbox.Should().ContainSingle().Subject;
        message.Type.Should().Be("rewards.inventory-item-consumed");
        message.CausationId.Should().Be("use-42");
        InventoryItemConsumed payload = InventoryItemConsumed.Parser.ParseFrom(message.Payload);
        payload.HeroId.Should().Be(_heroId.ToString());
        payload.IdempotencyKey.Should().Be("use-42");
        payload.RemainingQuantity.Should().Be(2);
    }

    [Fact]
    public async Task Consume_Replay_PublishesNothingSoTheUseIsNeverCountedTwice()
    {
        Guid itemInstanceId = Guid.NewGuid();
        _repository
            .Setup(repository =>
                repository.GetConsumableUseByIdempotencyKeyAsync(
                    "use-42",
                    It.IsAny<CancellationToken>()
                )
            )
            .ReturnsAsync(
                new ConsumableUse
                {
                    HeroId = _heroId,
                    ItemInstanceId = itemInstanceId,
                    RemainingQuantity = 2,
                }
            );

        ConsumeConsumableResult result = await new ConsumeConsumableCommandHandler(
            _repository.Object,
            new FixedClock()
        ).Handle(
            new ConsumeConsumableCommand(
                _heroId,
                itemInstanceId,
                "use-42",
                [ConsumableEffectCode.RestoreHp]
            ),
            TestContext.Current.CancellationToken
        );

        result.AlreadyConsumed.Should().BeTrue();
        _outbox.Should().BeEmpty();
    }

    private EquipItemCommandHandler CreateEquipHandler()
    {
        var heroAccess = new HeroAccessContext
        {
            VerifiedHero = new HeroProfile(_heroId, 10, new HashSet<string>()),
        };
        return new EquipItemCommandHandler(_repository.Object, heroAccess, new FixedClock());
    }

    private void GivenInventory(params ItemInstance[] items) =>
        _repository
            .Setup(repository =>
                repository.GetByHeroIdForUpdateAsync(_heroId, It.IsAny<CancellationToken>())
            )
            .ReturnsAsync(new Inventory { HeroId = _heroId, ItemInstances = items.ToList() });

    private static ItemInstance CreateItem(
        string category,
        ItemInstanceStatus status = ItemInstanceStatus.Available,
        int quantity = 1
    ) =>
        new()
        {
            Id = Guid.NewGuid(),
            ItemId = Guid.NewGuid(),
            Status = status,
            Quantity = quantity,
            Item = new Item
            {
                Name = category,
                Category = new Category { Label = category },
                LevelRequired = 1,
            },
        };

    private sealed class FixedClock : IClock
    {
        public DateTimeOffset UtcNow => Now;
    }
}

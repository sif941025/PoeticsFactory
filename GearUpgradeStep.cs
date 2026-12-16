namespace PoeticsFactory;

/// <summary>
/// One planned gear replacement. TargetGearsetSlotIndex is the native
/// RaptureGearsetModule slot index used by InventoryManager.MoveItemSlot.
/// </summary>
internal sealed record GearUpgradeStep(
    uint ItemId,
    string SheetSlotName,
    int TargetGearsetSlotIndex,
    int TargetItemLevel);

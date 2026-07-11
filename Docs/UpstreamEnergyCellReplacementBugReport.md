# `EnergyCellSocket.AttemptReplaceCell` can report success after installation fails

## Summary

The non-interactive `ObjectTarget` path of `EnergyCellSocket.AttemptReplaceCell` can remove the old cell, fail to remove the requested replacement from the actor's inventory, leave the socket empty, and still return `true`.

Because the enclosing `InventoryActionEvent.Check(...)` sees a successful result, it can subsequently emit its normal after-action notifications even though the requested replacement was not installed.

This report is based on static inspection of the current game assembly. It does not depend on QudAutopilot's implementation.

## Environment

- Game: Caves of Qud `2.0.211.50`
- Platform inspected: macOS Steam build
- `Assembly-CSharp.dll` SHA-256: `e1b44f36566b03811d138c30e8e20175b6463e2f6f8c2be30069688ed8dd651d`
- Relevant types:
  - `XRL.World.Parts.EnergyCellSocket`
  - `XRL.World.InventoryActionEvent`

## Affected call shape

```csharp
InventoryActionEvent.Check(
    device,
    actor,
    device,
    EnergyCellSocket.REPLACE_CELL_INTERACTION,
    Auto: true,
    Silent: true,
    ObjectTarget: replacementCell);
```

This is the useful API shape for an AI or QoL feature that has already selected a concrete replacement cell and does not want to open the cell picker.

## Minimal reproduction scenario

1. Give the actor a device whose `EnergyCellSocket` contains an old cell.
2. Put a compatible replacement cell in the actor's inventory.
3. Add a handler that allows the old cell to be removed but rejects removal of the replacement from the actor's inventory. In this build, a test part can return `false` from the actor's `BeginDrop` event when its `Object` is the replacement, or from the replacement's `BeginBeingDropped` event.
4. Invoke the inventory action above with the replacement as `ObjectTarget`.
5. Inspect the socket, both cell contexts, the returned result, and after-inventory-action notifications.

An exception from the replacement-removal event chain demonstrates the same already-committed old-cell removal, but it is a distinct outcome: the exception propagates before the normal success tail, so that case should not be expected to return `true`, send `CellChangedEvent`, or reach the enclosing after-inventory-action notifications.

## Expected behavior

If the replacement cannot be removed from inventory, the replacement request should fail as one coherent action:

- the old cell remains installed, or is restored before the method returns;
- the replacement remains in its original inventory context and count;
- the method returns `false`;
- no success-side cell-change or after-inventory-action notification describes a completed replacement;
- action energy is not charged for a replacement that never begins or completes.

## Current control flow

The current method effectively follows this order:

```text
BeforeReplaceCell
  -> AttemptRemoveCell(old cell)
     -> old cell enters actor inventory
     -> socket becomes empty
     -> oldCellRemoved = true
  -> replacement.RemoveOne()
  -> CommandRemoveObject(replacement)
     -> veto / failure
     -> replacement is not installed
  -> because oldCellRemoved is true:
       send CellChanged(old cell -> current socket cell, usually null)
       return true
```

The final return value is based on `oldCellRemoved || newCellInstalled`. That is appropriate for the interactive “remove cell” menu choice, but not for a request that supplied a non-null replacement and expected a replacement operation.

The enclosing inventory action treats this `true` as action success and may send its standard after-action events.

## Observable consequences

- The requested device can be left with an empty socket.
- Callers can receive `true` even though the requested new cell is not installed.
- `CellChangedEvent` can describe an old-cell-to-null transition during a replace request.
- `AfterInventoryAction`/owner-after listeners can observe success for a partially completed request.
- A stack replacement decrements the source stack before the removal veto and produces a detached unit. The subsequent `CheckStack` has no inventory or cell context from which to merge that unit, so the source inventory stack can remain one unit short while the detached unit is left outside the expected context.
- With an initially empty socket, action energy is spent before replacement inventory removal is known to succeed.

## Related `ObjectTarget` inconsistency

The interactive picker filters candidates through `CanBeSlottedEvent.Check(...)`. The direct non-null `ObjectTarget` branch only checks `CompatibleCell(...)` before proceeding. As a result, a caller-supplied target can bypass a `CanBeSlottedEvent` veto unless the caller performs that check separately.

## Suggested fix direction

The most robust direction is to stage or acquire the replacement before committing removal of the old cell:

1. Validate compatibility and run `CanBeSlottedEvent` for a supplied `ObjectTarget`.
2. Acquire one replacement unit through the normal inventory removal event.
3. Only after acquisition succeeds, remove the old cell.
4. If old-cell removal fails, return the acquired replacement through a normal inventory path.
5. Install the replacement.
6. Spend replacement energy and emit `CellChangedEvent`/success-side inventory events only after the final socket state is known.

If reordering is not practical, the minimum behavioral correction would be to distinguish an explicit remove request from a failed replace request. A non-null replacement request should not return success merely because the old cell was removed. That minimum change would fix the misleading return and after-action notifications, although it would not by itself restore atomicity.

## Suggested regression tests

- occupied socket + normal replacement;
- occupied socket + `BeforeReplaceCell` veto;
- occupied socket + `BeforeRemoveCell` veto;
- occupied socket + single replacement + actor `BeginDrop` or replacement `BeginBeingDropped` veto, asserting the empty socket, misleading `true`, `CellChangedEvent`, and enclosing after-action notifications;
- occupied socket + stacked replacement + the same veto, additionally asserting the source stack count and detached unit's inventory/cell context;
- occupied socket + exception during replacement removal, expecting propagation and partial state but no `true`, `CellChangedEvent`, or enclosing after-action notifications;
- empty socket + replacement removal veto, including actor energy;
- `CanBeSlottedEvent` veto with a direct `ObjectTarget`;
- assertions for final socket reference, old/new cell context and count, return value, energy, `CellChangedEvent`, and after-inventory-action event counts.

## QudAutopilot compatibility note

QudAutopilot can still call the original action for vanilla-equivalent behavior, but it cannot repair already-delivered third-party event side effects after the method returns. An upstream fix would make non-interactive replacement safer for AI, automation, and other mods without requiring them to reproduce the game's cell interaction logic.

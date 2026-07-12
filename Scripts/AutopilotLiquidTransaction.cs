using System;
using XRL.Liquids;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    /// <summary>
    /// A narrow wrapper around the original LiquidVolume transfer. The mod
    /// performs one vanilla MixWith call, observes the result, and never edits
    /// liquid fields or attempts a compensating transaction.
    /// </summary>
    internal static class AutopilotLiquidTransaction
    {
        public static bool TryTransfer(
            AutopilotSafetyContext context,
            GameObject sourceItem,
            LiquidVolume source,
            int expectedSourceVolume,
            bool sourceIsLiquidFueledCell,
            GameObject targetItem,
            LiquidVolume target,
            int expectedTargetVolume,
            int amount,
            string liquidId,
            out string failure,
            out bool possiblePartial)
        {
            failure = string.Empty;
            possiblePartial = false;

            string reason;
            try
            {
                if (!Preflight(
                    context,
                    sourceItem,
                    source,
                    expectedSourceVolume,
                    sourceIsLiquidFueledCell,
                    targetItem,
                    target,
                    expectedTargetVolume,
                    amount,
                    liquidId,
                    out reason))
                {
                    failure = "preflight rejected transfer: " + reason;
                    return false;
                }
            }
            catch (Exception exception)
            {
                failure = "preflight threw before the vanilla transfer: "
                    + exception.GetType().Name + ": " + exception.Message;
                return false;
            }

            GameObject actor = context.Actor;
            try
            {
                if (!AllowLiquidCollectionEvent.Check(targetItem, actor, liquidId))
                {
                    possiblePartial = true;
                    failure = "possible-partial: target rejected AllowLiquidCollectionEvent for " + liquidId;
                    return false;
                }

                // The vanilla veto is an extension point. Recheck only the live
                // state needed by the one MixWith call after it returns.
                if (!ValidateLiveTransfer(
                    actor,
                    sourceItem,
                    source,
                    expectedSourceVolume,
                    sourceIsLiquidFueledCell,
                    targetItem,
                    target,
                    expectedTargetVolume,
                    amount,
                    liquidId,
                    out reason))
                {
                    possiblePartial = true;
                    failure = "possible-partial: state changed during AllowLiquidCollectionEvent: " + reason;
                    return false;
                }

                bool requestInterfaceExit = false;
                bool mixed = target.MixWith(
                    source,
                    ref requestInterfaceExit,
                    PouredFrom: sourceItem,
                    PouredBy: actor,
                    Amount: amount,
                    UseTempSplit: false);
                if (!mixed)
                {
                    possiblePartial = true;
                    failure = "possible-partial: original LiquidVolume.MixWith returned false";
                    return false;
                }

                if (!Postcondition(
                    sourceItem,
                    source,
                    expectedSourceVolume,
                    targetItem,
                    target,
                    expectedTargetVolume,
                    amount,
                    liquidId,
                    out reason))
                {
                    possiblePartial = true;
                    failure = "possible-partial: postcondition failed after MixWith: " + reason;
                    return false;
                }

                return true;
            }
            catch (Exception exception)
            {
                possiblePartial = true;
                failure = "possible-partial: original liquid transaction threw "
                    + exception.GetType().Name + ": " + exception.Message;
                return false;
            }
        }

        private static bool ValidateLiveTransfer(
            GameObject actor,
            GameObject sourceItem,
            LiquidVolume source,
            int expectedSourceVolume,
            bool sourceIsLiquidFueledCell,
            GameObject targetItem,
            LiquidVolume target,
            int expectedTargetVolume,
            int amount,
            string liquidId,
            out string reason)
        {
            if (!GameObject.Validate(actor) || !actor.IsPlayer() || actor.IsInStasis())
            {
                reason = "actor is no longer a valid, active player";
                return false;
            }
            if (!actor.CheckFrozen(Telepathic: false, Telekinetic: true, Silent: true))
            {
                reason = "actor is frozen and cannot manipulate liquid containers";
                return false;
            }
            if (!GameObject.Validate(sourceItem)
                || !GameObject.Validate(targetItem)
                || ReferenceEquals(sourceItem, targetItem))
            {
                reason = "source/target object became invalid or identical";
                return false;
            }
            if (source == null
                || target == null
                || source.ComponentLiquids == null
                || target.ComponentLiquids == null
                || !ReferenceEquals(sourceItem.LiquidVolume, source)
                || !ReferenceEquals(targetItem.LiquidVolume, target)
                || !ReferenceEquals(source.ParentObject, sourceItem)
                || !ReferenceEquals(target.ParentObject, targetItem))
            {
                reason = "source/target LiquidVolume was removed or replaced";
                return false;
            }
            if (!IsSafeHeldContainer(actor, sourceItem, source, out reason))
            {
                reason = "source " + reason;
                return false;
            }
            if (!IsSafeHeldContainer(actor, targetItem, target, out reason))
            {
                reason = "target " + reason;
                return false;
            }
            if (!IsExecutionSourceAllowed(sourceItem)
                || !IsExecutionTargetAllowed(targetItem)
                || sourceIsLiquidFueledCell
                || sourceItem.HasPart<LiquidFueledEnergyCell>())
            {
                reason = "source/target execution role changed";
                return false;
            }
            if (!HasExpectedTransferState(
                sourceItem,
                source,
                expectedSourceVolume,
                targetItem,
                target,
                expectedTargetVolume,
                amount,
                liquidId,
                out reason))
            {
                return false;
            }
            if (!IsSafeContainerForLiquid(sourceItem, liquidId)
                || !IsSafeContainerForLiquid(targetItem, liquidId))
            {
                reason = "source or target stopped being a safe container for " + liquidId;
                return false;
            }
            LiquidFueledEnergyCell targetCell = targetItem.GetPart<LiquidFueledEnergyCell>();
            if (targetCell != null && !targetCell.IsLiquidCollectionCompatible(liquidId))
            {
                reason = "target liquid-fueled cell stopped accepting " + liquidId;
                return false;
            }
            return true;
        }

        private static bool Preflight(
            AutopilotSafetyContext context,
            GameObject sourceItem,
            LiquidVolume source,
            int expectedSourceVolume,
            bool sourceIsLiquidFueledCell,
            GameObject targetItem,
            LiquidVolume target,
            int expectedTargetVolume,
            int amount,
            string liquidId,
            out string reason)
        {
            reason = string.Empty;
            GameObject actor = context == null ? null : context.Actor;
            if (context == null || context.Blocked || !context.Execute)
            {
                reason = context == null
                    ? "missing safety context"
                    : context.Blocked ? context.BlockReason : "preview context cannot execute a transfer";
                return false;
            }
            return ValidateLiveTransfer(
                actor,
                sourceItem,
                source,
                expectedSourceVolume,
                sourceIsLiquidFueledCell,
                targetItem,
                target,
                expectedTargetVolume,
                amount,
                liquidId,
                out reason);
        }

        private static bool HasExpectedTransferState(
            GameObject sourceItem,
            LiquidVolume source,
            int expectedSourceVolume,
            GameObject targetItem,
            LiquidVolume target,
            int expectedTargetVolume,
            int amount,
            string liquidId,
            out string reason)
        {
            reason = string.Empty;
            if (!AutopilotLiquids.IsSupportedCommonLiquid(liquidId)
                || !IsVanillaLiquid(liquidId))
            {
                reason = "liquid is outside the six common vanilla liquids";
                return false;
            }
            if (!GameObject.Validate(sourceItem)
                || !GameObject.Validate(targetItem)
                || source == null
                || target == null
                || !ReferenceEquals(sourceItem.LiquidVolume, source)
                || !ReferenceEquals(targetItem.LiquidVolume, target)
                || !ReferenceEquals(source.ParentObject, sourceItem)
                || !ReferenceEquals(target.ParentObject, targetItem))
            {
                reason = "source/target identity changed";
                return false;
            }
            if (amount <= 0
                || source.Volume != expectedSourceVolume
                || target.Volume != expectedTargetVolume)
            {
                reason = "planned volume is stale or amount is non-positive";
                return false;
            }
            if (source.Volume <= 0
                || target.Volume < 0
                || source.MaxVolume <= 0
                || target.MaxVolume <= 0
                || source.Volume > source.MaxVolume
                || target.Volume > target.MaxVolume
                || source.Volume < amount
                || target.MaxVolume - target.Volume < amount)
            {
                reason = "source amount or target capacity no longer permits the transfer";
                return false;
            }
            if (!IsCanonicalPureLiquid(source, liquidId)
                || (target.Volume > 0 && !IsCanonicalPureLiquid(target, liquidId))
                || (target.Volume == 0 && target.ComponentLiquids.Count != 0))
            {
                reason = "source/target is no longer empty or pure " + liquidId;
                return false;
            }
            return true;
        }

        private static bool Postcondition(
            GameObject sourceItem,
            LiquidVolume source,
            int sourceVolumeBefore,
            GameObject targetItem,
            LiquidVolume target,
            int targetVolumeBefore,
            int amount,
            string liquidId,
            out string reason)
        {
            reason = string.Empty;
            if (!GameObject.Validate(sourceItem)
                || !GameObject.Validate(targetItem)
                || source == null
                || target == null
                || !ReferenceEquals(sourceItem.LiquidVolume, source)
                || !ReferenceEquals(targetItem.LiquidVolume, target))
            {
                reason = "source/target identity changed";
                return false;
            }

            int expectedSource = sourceVolumeBefore - amount;
            int expectedTarget = targetVolumeBefore + amount;
            if (source.Volume != expectedSource || target.Volume != expectedTarget)
            {
                reason = "volume delta was not exactly -" + amount + "/+" + amount;
                return false;
            }
            if ((long)source.Volume + target.Volume != (long)sourceVolumeBefore + targetVolumeBefore)
            {
                reason = "combined volume is not conserved";
                return false;
            }
            if (expectedSource == 0)
            {
                if (source.ComponentLiquids == null || source.ComponentLiquids.Count != 0)
                {
                    reason = "empty source retained a composition";
                    return false;
                }
            }
            else if (!IsCanonicalPureLiquid(source, liquidId))
            {
                reason = "remaining source composition changed";
                return false;
            }
            if (!IsCanonicalPureLiquid(target, liquidId))
            {
                reason = "target composition changed";
                return false;
            }
            return true;
        }

        private static bool IsSafeHeldContainer(
            GameObject actor,
            GameObject item,
            LiquidVolume liquid,
            out string reason)
        {
            reason = string.Empty;
            if (item.Physics == null || !item.IsReal || item.IsCreature)
            {
                reason = "is not a real non-creature object";
                return false;
            }
            if (item.Count != 1)
            {
                reason = "is stacked; liquid transfer requires count 1";
                return false;
            }
            if (!ReferenceEquals(item.InInventory, actor) && !ReferenceEquals(item.Equipped, actor))
            {
                reason = "is not directly held by the player";
                return false;
            }
            if (!item.PhaseMatches(actor))
            {
                reason = "is out of phase with the player";
                return false;
            }
            if (item.IsOwned() || item.IsTemporary || item.IsInStasis())
            {
                reason = "is owned, temporary, or in stasis";
                return false;
            }
            if (!item.Understood())
            {
                reason = "is not understood";
                return false;
            }
            if (item.IsImportant() || item.HasTagOrProperty("QuestItem"))
            {
                reason = "is important or quest-related";
                return false;
            }
            if (liquid.MaxVolume <= 0 || liquid.IsOpenVolume())
            {
                reason = "is not a closed finite-capacity container";
                return false;
            }
            if (liquid.EffectivelySealed())
            {
                reason = "is sealed";
                return false;
            }
            return true;
        }

        private static bool IsVanillaLiquid(string liquidId)
        {
            if (!LiquidVolume.isValidLiquid(liquidId))
            {
                return false;
            }
            BaseLiquid definition = LiquidVolume.GetLiquid(liquidId);
            return definition != null && definition.GetType().Assembly == typeof(LiquidVolume).Assembly;
        }

        private static bool IsSafeContainerForLiquid(GameObject item, string liquidId)
        {
            try
            {
                if (!IsVanillaLiquid(liquidId))
                {
                    return false;
                }
                BaseLiquid definition = LiquidVolume.GetLiquid(liquidId);
                return definition != null && definition.SafeContainer(item);
            }
            catch
            {
                return false;
            }
        }

        internal static bool IsExecutionSourceAllowed(GameObject item)
        {
            return IsPlainLiquidStorage(item);
        }

        internal static bool IsExecutionTargetAllowed(GameObject item)
        {
            if (IsPlainLiquidStorage(item))
            {
                return true;
            }
            try
            {
                LiquidFueledEnergyCell cell = item == null ? null : item.GetPart<LiquidFueledEnergyCell>();
                return cell != null && cell.GetType().Assembly == typeof(LiquidVolume).Assembly;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsPlainLiquidStorage(GameObject item)
        {
            if (item == null)
            {
                return false;
            }
            try
            {
                return item.HasTagOrProperty("WaterContainer")
                    && item.GetPart<LiquidFueledEnergyCell>() == null
                    && !HasFunctionalLiquidPart(item);
            }
            catch
            {
                return false;
            }
        }

        private static bool HasFunctionalLiquidPart(GameObject item)
        {
            return item.HasPart("LiquidFueledPowerPlant")
                || item.HasPart("LiquidAmmoLoader")
                || item.HasPart("BioAmmoLoader")
                || item.HasPart("LiquidProducer")
                || item.HasPart("NeutronFluxContainment")
                || item.HasPart("Spraybottle")
                || item.HasPart("TattooGun")
                || item.HasPart("Applicator");
        }

        private static bool IsCanonicalPureLiquid(LiquidVolume liquid, string liquidId)
        {
            if (liquid == null
                || liquid.Volume <= 0
                || liquid.ComponentLiquids == null
                || liquid.ComponentLiquids.Count != 1)
            {
                return false;
            }
            int proportion;
            return liquid.ComponentLiquids.TryGetValue(liquidId, out proportion) && proportion == 1000;
        }
    }
}

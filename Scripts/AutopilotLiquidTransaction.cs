using System;
using System.Collections.Generic;
using XRL.Liquids;
using XRL.World;
using XRL.World.Anatomy;
using XRL.World.Effects;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal enum AutopilotLiquidFaultPoint
    {
        AfterSnapshot,
        BeforeAllowCollection,
        BeforeMix,
        AfterMix,
        BeforePostcondition,
        BeforeRollback
    }

    internal interface IAutopilotLiquidTransactionAdapter
    {
        void Inject(AutopilotLiquidFaultPoint point);
    }

    internal sealed class AutopilotVanillaLiquidTransactionAdapter : IAutopilotLiquidTransactionAdapter
    {
        public static readonly AutopilotVanillaLiquidTransactionAdapter Instance = new AutopilotVanillaLiquidTransactionAdapter();

        private AutopilotVanillaLiquidTransactionAdapter()
        {
        }

        public void Inject(AutopilotLiquidFaultPoint point)
        {
        }
    }

    /// <summary>
    /// A deliberately narrow adapter around the original LiquidVolume transfer
    /// transaction. It never performs a caller-side Split and never attempts a
    /// second MixWith as rollback.
    /// </summary>
    internal static class AutopilotLiquidTransaction
    {
        private sealed class ItemSnapshot
        {
            public readonly GameObject Actor;
            public readonly GameObject Item;
            public readonly LiquidVolume Liquid;
            public readonly int Volume;
            public readonly int Flags;
            public readonly int MaxVolume;
            public readonly string StartVolume;
            public readonly string NamePreposition;
            public readonly string UnknownNamePreposition;
            public readonly string AutoCollectLiquidType;
            public readonly string Primary;
            public readonly string Secondary;
            public readonly string SmearedName;
            public readonly string SmearedColor;
            public readonly string StainedName;
            public readonly string StainedColor;
            public readonly int LastPaintMask;
            public readonly Dictionary<string, int> ComponentDictionary;
            public readonly Dictionary<string, int> Components;

            public readonly int ItemCount;
            public readonly string Owner;
            public readonly bool Owned;
            public readonly bool Temporary;
            public readonly bool InStasis;
            public readonly int Phase;
            public readonly IPart[] Parts;
            public readonly Effect[] Effects;

            public readonly Physics Physics;
            public readonly int Temperature;
            public readonly int FlameTemperature;
            public readonly int VaporTemperature;
            public readonly int FreezeTemperature;
            public readonly int BrittleTemperature;
            public readonly int BaseElectricalConductivity;

            public readonly GameObject ObjectContext;
            public readonly Cell CellContext;
            public readonly BodyPart BodyPartContext;
            public readonly int ContextRelation;
            public readonly IContextRelationManager RelationManager;
            public readonly GameObject RawInventoryContext;
            public readonly GameObject RawEquippedContext;
            public readonly Cell RawCellContext;

            public ItemSnapshot(GameObject actor, GameObject item, LiquidVolume liquid)
            {
                Actor = actor;
                Item = item;
                Liquid = liquid;
                Volume = liquid.Volume;
                Flags = liquid.Flags;
                MaxVolume = liquid.MaxVolume;
                StartVolume = liquid.StartVolume;
                NamePreposition = liquid.NamePreposition;
                UnknownNamePreposition = liquid.UnknownNamePreposition;
                AutoCollectLiquidType = liquid.AutoCollectLiquidType;
                Primary = liquid.Primary;
                Secondary = liquid.Secondary;
                SmearedName = liquid._SmearedName;
                SmearedColor = liquid._SmearedColor;
                StainedName = liquid._StainedName;
                StainedColor = liquid._StainedColor;
                LastPaintMask = liquid.LastPaintMask;
                ComponentDictionary = liquid.ComponentLiquids;
                Components = new Dictionary<string, int>(liquid.ComponentLiquids, liquid.ComponentLiquids.Comparer);

                ItemCount = item.Count;
                Owner = item.Owner;
                Owned = item.IsOwned();
                Temporary = item.IsTemporary;
                InStasis = item.IsInStasis();
                Phase = item.GetPhase();
                Parts = new IPart[item.PartsList.Count];
                for (int i = 0; i < Parts.Length; i++)
                {
                    Parts[i] = item.PartsList[i];
                }
                int effectCount = item._Effects == null ? 0 : item._Effects.Count;
                Effects = new Effect[effectCount];
                for (int i = 0; i < effectCount; i++)
                {
                    Effects[i] = item._Effects[i];
                }

                Physics = item.Physics;
                Temperature = Physics._Temperature;
                FlameTemperature = Physics.FlameTemperature;
                VaporTemperature = Physics.VaporTemperature;
                FreezeTemperature = Physics.FreezeTemperature;
                BrittleTemperature = Physics.BrittleTemperature;
                BaseElectricalConductivity = Physics.BaseElectricalConductivity;
                RawInventoryContext = Physics._InInventory;
                RawEquippedContext = Physics._Equipped;
                RawCellContext = Physics._CurrentCell;

                item.GetContext(
                    out ObjectContext,
                    out CellContext,
                    out BodyPartContext,
                    out ContextRelation,
                    out RelationManager);
            }

            public bool HasExpectedContext(out string reason)
            {
                reason = string.Empty;
                if (!GameObject.Validate(Item))
                {
                    reason = "object became invalid";
                    return false;
                }
                if (!ReferenceEquals(Item.Physics, Physics) || !ReferenceEquals(Item.LiquidVolume, Liquid))
                {
                    reason = "physics or LiquidVolume part was replaced";
                    return false;
                }
                if (Item.Count != ItemCount
                    || !string.Equals(Item.Owner, Owner, StringComparison.Ordinal)
                    || Item.IsOwned() != Owned
                    || Item.IsTemporary != Temporary
                    || Item.IsInStasis() != InStasis
                    || Item.GetPhase() != Phase
                    || !Item.PhaseMatches(Actor))
                {
                    reason = "count, ownership, temporary/stasis state or phase changed";
                    return false;
                }
                if (!ReferenceSequenceMatches(Item.PartsList, Parts)
                    || !ReferenceSequenceMatches(Item._Effects, Effects))
                {
                    reason = "parts or effects changed";
                    return false;
                }
                if (!ReferenceEquals(Physics._InInventory, RawInventoryContext)
                    || !ReferenceEquals(Physics._Equipped, RawEquippedContext)
                    || !ReferenceEquals(Physics._CurrentCell, RawCellContext))
                {
                    reason = "raw inventory/equipment/cell context changed";
                    return false;
                }

                GameObject objectContext;
                Cell cellContext;
                BodyPart bodyPartContext;
                int relation;
                IContextRelationManager relationManager;
                try
                {
                    Item.GetContext(out objectContext, out cellContext, out bodyPartContext, out relation, out relationManager);
                }
                catch (Exception exception)
                {
                    reason = "context query threw " + exception.GetType().Name + ": " + exception.Message;
                    return false;
                }
                if (!ReferenceEquals(objectContext, ObjectContext)
                    || !ReferenceEquals(cellContext, CellContext)
                    || !ReferenceEquals(bodyPartContext, BodyPartContext)
                    || relation != ContextRelation
                    || !ReferenceEquals(relationManager, RelationManager))
                {
                    reason = "resolved object context changed";
                    return false;
                }
                return true;
            }

            public bool HasOriginalCoreState(out string reason)
            {
                if (!HasExpectedContext(out reason))
                {
                    return false;
                }
                if (!HasOriginalLiquidState())
                {
                    reason = "liquid volume or composition differs from snapshot";
                    return false;
                }
                if (Physics._Temperature != Temperature
                    || Physics.FlameTemperature != FlameTemperature
                    || Physics.VaporTemperature != VaporTemperature
                    || Physics.FreezeTemperature != FreezeTemperature
                    || Physics.BrittleTemperature != BrittleTemperature
                    || Physics.BaseElectricalConductivity != BaseElectricalConductivity)
                {
                    reason = "container physics differs from snapshot";
                    return false;
                }
                return true;
            }

            public bool HasUnchangedMetadataAndPhysics(out string reason)
            {
                reason = string.Empty;
                if (Liquid.Flags != Flags
                    || Liquid.MaxVolume != MaxVolume
                    || !string.Equals(Liquid.StartVolume, StartVolume, StringComparison.Ordinal)
                    || !string.Equals(Liquid.NamePreposition, NamePreposition, StringComparison.Ordinal)
                    || !string.Equals(Liquid.UnknownNamePreposition, UnknownNamePreposition, StringComparison.Ordinal)
                    || !string.Equals(Liquid.AutoCollectLiquidType, AutoCollectLiquidType, StringComparison.Ordinal))
                {
                    reason = "container liquid metadata changed";
                    return false;
                }
                if (Physics._Temperature != Temperature
                    || Physics.FlameTemperature != FlameTemperature
                    || Physics.VaporTemperature != VaporTemperature
                    || Physics.FreezeTemperature != FreezeTemperature
                    || Physics.BrittleTemperature != BrittleTemperature
                    || Physics.BaseElectricalConductivity != BaseElectricalConductivity)
                {
                    reason = "container physics changed";
                    return false;
                }
                return true;
            }

            public bool Restore(out string reason)
            {
                reason = string.Empty;
                try
                {
                    if (!GameObject.Validate(Item)
                        || !ReferenceEquals(Item.Physics, Physics)
                        || !ReferenceEquals(Item.LiquidVolume, Liquid))
                    {
                        reason = "source/target object or required part is no longer recoverable";
                        return false;
                    }

                    string contextReason;
                    if (!HasExpectedContext(out contextReason))
                    {
                        reason = "context rollback is intentionally unsupported: " + contextReason;
                        return false;
                    }

                    Liquid.Flags = Flags;
                    Liquid.MaxVolume = MaxVolume;
                    Liquid.StartVolume = StartVolume;
                    Liquid.NamePreposition = NamePreposition;
                    Liquid.UnknownNamePreposition = UnknownNamePreposition;
                    Liquid.AutoCollectLiquidType = AutoCollectLiquidType;
                    Liquid.Volume = Volume;
                    Liquid.ComponentLiquids = ComponentDictionary;
                    Liquid.ComponentLiquids.Clear();
                    foreach (KeyValuePair<string, int> component in Components)
                    {
                        Liquid.ComponentLiquids.Add(component.Key, component.Value);
                    }
                    Liquid.Primary = Primary;
                    Liquid.Secondary = Secondary;
                    Liquid._SmearedName = SmearedName;
                    Liquid._SmearedColor = SmearedColor;
                    Liquid._StainedName = StainedName;
                    Liquid._StainedColor = StainedColor;
                    Liquid.LastPaintMask = LastPaintMask;

                    // Update flushes weight/image caches after restoring the raw
                    // fields. Closed inventory containers cannot be destroyed by
                    // Empty(), which was enforced by preflight.
                    Liquid.Update();
                    Liquid.Primary = Primary;
                    Liquid.Secondary = Secondary;
                    Liquid._SmearedName = SmearedName;
                    Liquid._SmearedColor = SmearedColor;
                    Liquid._StainedName = StainedName;
                    Liquid._StainedColor = StainedColor;
                    Liquid.LastPaintMask = LastPaintMask;

                    Physics._Temperature = Temperature;
                    Physics.FlameTemperature = FlameTemperature;
                    Physics.VaporTemperature = VaporTemperature;
                    Physics.FreezeTemperature = FreezeTemperature;
                    Physics.BrittleTemperature = BrittleTemperature;
                    Physics.BaseElectricalConductivity = BaseElectricalConductivity;

                    if (!HasOriginalCoreState(out reason))
                    {
                        return false;
                    }
                    return true;
                }
                catch (Exception exception)
                {
                    reason = exception.GetType().Name + ": " + exception.Message;
                    return false;
                }
            }

            private bool HasOriginalLiquidState()
            {
                return Liquid.Volume == Volume
                    && ReferenceEquals(Liquid.ComponentLiquids, ComponentDictionary)
                    && Liquid.Flags == Flags
                    && Liquid.MaxVolume == MaxVolume
                    && string.Equals(Liquid.StartVolume, StartVolume, StringComparison.Ordinal)
                    && string.Equals(Liquid.NamePreposition, NamePreposition, StringComparison.Ordinal)
                    && string.Equals(Liquid.UnknownNamePreposition, UnknownNamePreposition, StringComparison.Ordinal)
                    && string.Equals(Liquid.AutoCollectLiquidType, AutoCollectLiquidType, StringComparison.Ordinal)
                    && string.Equals(Liquid.Primary, Primary, StringComparison.Ordinal)
                    && string.Equals(Liquid.Secondary, Secondary, StringComparison.Ordinal)
                    && string.Equals(Liquid._SmearedName, SmearedName, StringComparison.Ordinal)
                    && string.Equals(Liquid._SmearedColor, SmearedColor, StringComparison.Ordinal)
                    && string.Equals(Liquid._StainedName, StainedName, StringComparison.Ordinal)
                    && string.Equals(Liquid._StainedColor, StainedColor, StringComparison.Ordinal)
                    && Liquid.LastPaintMask == LastPaintMask
                    && DictionaryEquals(Liquid.ComponentLiquids, Components);
            }
        }

        private static bool ReferenceSequenceMatches(PartRack current, IPart[] expected)
        {
            if (current == null || expected == null || current.Count != expected.Length)
            {
                return false;
            }
            for (int i = 0; i < expected.Length; i++)
            {
                if (!ReferenceEquals(current[i], expected[i]))
                {
                    return false;
                }
            }
            return true;
        }

        private static bool ReferenceSequenceMatches(EffectRack current, Effect[] expected)
        {
            int count = current == null ? 0 : current.Count;
            if (expected == null || count != expected.Length)
            {
                return false;
            }
            for (int i = 0; i < expected.Length; i++)
            {
                if (!ReferenceEquals(current[i], expected[i]))
                {
                    return false;
                }
            }
            return true;
        }

        public static bool TryTransfer(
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
            out string failure,
            out bool rollbackFailed)
        {
            return TryTransferWithAdapter(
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
                AutopilotVanillaLiquidTransactionAdapter.Instance,
                out failure,
                out rollbackFailed);
        }

        /// <summary>
        /// Explicit disposable-save fault seam. Release callers cannot replace a
        /// process-global delegate; they always use the no-op vanilla adapter.
        /// </summary>
        internal static bool TryTransferWithAdapter(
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
            IAutopilotLiquidTransactionAdapter adapter,
            out string failure,
            out bool rollbackFailed)
        {
            failure = string.Empty;
            rollbackFailed = false;

            if (adapter == null)
            {
                failure = "no liquid transaction adapter";
                return false;
            }

            try
            {
                string preflightReason;
                if (!Preflight(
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
                    out preflightReason))
                {
                    failure = "preflight rejected transfer: " + preflightReason;
                    return false;
                }
            }
            catch (Exception exception)
            {
                failure = "preflight threw " + exception.GetType().Name + ": " + exception.Message;
                return false;
            }

            ItemSnapshot sourceBefore;
            ItemSnapshot targetBefore;
            int actorObjectCountBefore;
            try
            {
                sourceBefore = new ItemSnapshot(actor, sourceItem, source);
                targetBefore = new ItemSnapshot(actor, targetItem, target);
                actorObjectCountBefore = CountActorObjects(actor);
                if (actorObjectCountBefore < 0)
                {
                    failure = "could not establish actor inventory/equipment object-count baseline";
                    return false;
                }
                Inject(adapter, AutopilotLiquidFaultPoint.AfterSnapshot);
            }
            catch (Exception exception)
            {
                failure = "snapshot failed: " + exception.GetType().Name + ": " + exception.Message;
                return false;
            }

            try
            {
                Inject(adapter, AutopilotLiquidFaultPoint.BeforeAllowCollection);
                if (!AllowLiquidCollectionEvent.Check(targetItem, actor, liquidId))
                {
                    failure = "target rejected AllowLiquidCollectionEvent for " + liquidId;
                    return RollBackIfChanged(
                        sourceBefore,
                        targetBefore,
                        actorObjectCountBefore,
                        adapter,
                        failure,
                        out failure,
                        out rollbackFailed);
                }

                string revalidationReason;
                if (!Preflight(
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
                    out revalidationReason))
                {
                    failure = "post-veto revalidation rejected transfer: " + revalidationReason;
                    return RollBackIfChanged(
                        sourceBefore,
                        targetBefore,
                        actorObjectCountBefore,
                        adapter,
                        failure,
                        out failure,
                        out rollbackFailed);
                }
                string snapshotReason;
                if (!sourceBefore.HasOriginalCoreState(out snapshotReason)
                    || !targetBefore.HasOriginalCoreState(out snapshotReason)
                    || CountActorObjects(actor) != actorObjectCountBefore)
                {
                    failure = "AllowLiquidCollection changed transaction state: " + snapshotReason;
                    return RollBackIfChanged(
                        sourceBefore,
                        targetBefore,
                        actorObjectCountBefore,
                        adapter,
                        failure,
                        out failure,
                        out rollbackFailed);
                }

                Inject(adapter, AutopilotLiquidFaultPoint.BeforeMix);
                bool requestInterfaceExit = false;
                bool mixed = target.MixWith(
                    source,
                    ref requestInterfaceExit,
                    PouredFrom: sourceItem,
                    PouredBy: actor,
                    Amount: amount,
                    UseTempSplit: false);
                Inject(adapter, AutopilotLiquidFaultPoint.AfterMix);

                if (!mixed)
                {
                    failure = "original LiquidVolume.MixWith returned false";
                    return RollBackIfChanged(
                        sourceBefore,
                        targetBefore,
                        actorObjectCountBefore,
                        adapter,
                        failure,
                        out failure,
                        out rollbackFailed);
                }

                Inject(adapter, AutopilotLiquidFaultPoint.BeforePostcondition);
                string postconditionReason;
                if (!Postcondition(
                    actor,
                    sourceBefore,
                    targetBefore,
                    actorObjectCountBefore,
                    amount,
                    liquidId,
                    out postconditionReason))
                {
                    failure = "postcondition failed: " + postconditionReason;
                    return RollBack(
                        sourceBefore,
                        targetBefore,
                        actorObjectCountBefore,
                        adapter,
                        failure,
                        out failure,
                        out rollbackFailed);
                }
                return true;
            }
            catch (Exception exception)
            {
                string cause = "original liquid transaction threw " + exception.GetType().Name + ": " + exception.Message;
                return RollBackIfChanged(
                    sourceBefore,
                    targetBefore,
                    actorObjectCountBefore,
                    adapter,
                    cause,
                    out failure,
                    out rollbackFailed);
            }
        }

        private static bool Preflight(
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
            reason = string.Empty;
            if (!GameObject.Validate(actor) || !actor.IsPlayer())
            {
                reason = "actor is not the valid player";
                return false;
            }
            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.TidyPack, actor))
            {
                reason = "tidy pack gameplay gate is closed";
                return false;
            }
            AutopilotAutomationSettingsFile validatedSettings;
            string settingsError;
            if (!AutopilotAutomationSettings.TryGetValidated(out validatedSettings, out settingsError))
            {
                reason = "automation settings safe-paused: " + settingsError;
                return false;
            }
            if (AutopilotOption.IsSafeMode)
            {
                AutopilotSafetyReport safety = AutopilotSafety.Assess(actor);
                if (!safety.Safe)
                {
                    reason = "unsafe before transfer: " + safety.Summary;
                    return false;
                }
            }
            if (actor.IsInStasis())
            {
                reason = "actor is in stasis";
                return false;
            }
            if (!actor.CheckFrozen(Telepathic: false, Telekinetic: true, Silent: true))
            {
                reason = "actor is frozen and cannot manipulate liquid containers";
                return false;
            }
            if (!GameObject.Validate(sourceItem) || !GameObject.Validate(targetItem) || ReferenceEquals(sourceItem, targetItem))
            {
                reason = "source/target object is invalid or identical";
                return false;
            }
            if (source == null || target == null
                || source.ComponentLiquids == null
                || target.ComponentLiquids == null
                || !ReferenceEquals(sourceItem.LiquidVolume, source)
                || !ReferenceEquals(targetItem.LiquidVolume, target)
                || !ReferenceEquals(source.ParentObject, sourceItem)
                || !ReferenceEquals(target.ParentObject, targetItem))
            {
                reason = "source/target LiquidVolume is missing or was replaced";
                return false;
            }
            if (!IsSafeHeldContainer(actor, sourceItem, source, out reason))
            {
                reason = "source " + reason;
                return false;
            }
            if (!IsExecutionSourceAllowed(sourceItem))
            {
                reason = "source is a functional or nonstandard liquid object and is preview-only";
                return false;
            }
            if (!IsSafeHeldContainer(actor, targetItem, target, out reason))
            {
                reason = "target " + reason;
                return false;
            }
            if (!IsExecutionTargetAllowed(targetItem))
            {
                reason = "target is a functional or nonstandard liquid object and is preview-only";
                return false;
            }
            if (sourceIsLiquidFueledCell || sourceItem.HasPart<LiquidFueledEnergyCell>())
            {
                reason = "liquid-fueled energy cells are sink-only";
                return false;
            }
            if (amount <= 0 || source.Volume != expectedSourceVolume || target.Volume != expectedTargetVolume)
            {
                reason = "planned volume snapshot is stale or amount is non-positive";
                return false;
            }
            if (source.Volume <= 0
                || target.Volume < 0
                || source.Volume > source.MaxVolume
                || target.Volume > target.MaxVolume)
            {
                reason = "source/target volume is outside its declared container bounds";
                return false;
            }
            if (source.Volume < amount || target.MaxVolume - target.Volume < amount)
            {
                reason = "source amount or target capacity changed after preview";
                return false;
            }
            if (!IsCanonicalPureLiquid(source, liquidId)
                || (target.Volume > 0 && !IsCanonicalPureLiquid(target, liquidId))
                || (target.Volume == 0 && target.ComponentLiquids.Count != 0))
            {
                reason = "source/target liquid is no longer an empty-or-canonical-pure " + liquidId + " volume";
                return false;
            }
            if (!IsNonReactiveVanillaLiquid(liquidId, sourceItem, targetItem, out reason))
            {
                return false;
            }
            if (!IsSafeContainerForLiquid(sourceItem, liquidId) || !IsSafeContainerForLiquid(targetItem, liquidId))
            {
                reason = "source or target is not a safe vanilla container for " + liquidId;
                return false;
            }

            LiquidFueledEnergyCell targetCell = targetItem.GetPart<LiquidFueledEnergyCell>();
            if (targetCell != null && !targetCell.IsLiquidCollectionCompatible(liquidId))
            {
                reason = "target liquid-fueled cell rejects " + liquidId;
                return false;
            }

            // MixWith has post-mutation extension points. Known vanilla liquid
            // callbacks are constrained by the liquid allowlist in the caller;
            // arbitrary target callbacks cannot be rolled back safely, so skip
            // those containers before touching either volume.
            if (targetItem.HasRegisteredEvent("LiquidMixing")
                || targetItem.HasRegisteredEvent("LiquidMixed")
                || targetItem.WantEvent(PooledEvent<LiquidMixedEvent>.ID, MinEvent.CascadeLevel))
            {
                reason = "target has custom LiquidMixing/LiquidMixed callbacks and is preview-only";
                return false;
            }
            return true;
        }

        private static bool IsNonReactiveVanillaLiquid(
            string liquidId,
            GameObject sourceItem,
            GameObject targetItem,
            out string reason)
        {
            reason = string.Empty;
            try
            {
                if (!AutopilotLiquids.IsSupportedCommonLiquid(liquidId))
                {
                    reason = "liquid is outside the common-liquid allowlist";
                    return false;
                }
                if (!LiquidVolume.isValidLiquid(liquidId))
                {
                    reason = "liquid is not registered";
                    return false;
                }
                BaseLiquid definition = LiquidVolume.GetLiquid(liquidId);
                if (definition == null || definition.GetType().Assembly != typeof(LiquidVolume).Assembly)
                {
                    reason = "liquid is mod-provided or unknown";
                    return false;
                }
                if (definition.Temperature != 25
                    || sourceItem.Temperature != definition.Temperature
                    || targetItem.Temperature != definition.Temperature)
                {
                    reason = "liquid/container temperature could trigger non-rollbackable effects";
                    return false;
                }

                Type liquidType = definition.GetType();
                bool overridesMixing = liquidType.GetMethod("MixingWith").DeclaringType != typeof(BaseLiquid);
                bool overridesMixed = liquidType.GetMethod("MixedWith").DeclaringType != typeof(BaseLiquid);
                bool overridesFill = liquidType.GetMethod("FillingContainer").DeclaringType != typeof(BaseLiquid);
                if (overridesMixing || overridesMixed || (overridesFill && !(definition is LiquidAcid)))
                {
                    reason = "liquid has reactive transfer callbacks";
                    return false;
                }
                return true;
            }
            catch (Exception exception)
            {
                reason = "liquid callback metadata unavailable: " + exception.Message;
                return false;
            }
        }

        private static bool IsSafeHeldContainer(GameObject actor, GameObject item, LiquidVolume liquid, out string reason)
        {
            reason = string.Empty;
            if (item.Physics == null || !item.IsReal || item.IsCreature)
            {
                reason = "is not a real non-creature object";
                return false;
            }
            if (item.Count != 1)
            {
                reason = "is a stacked object; liquid mutation requires count 1";
                return false;
            }
            if (!ReferenceEquals(item.InInventory, actor) && !ReferenceEquals(item.Equipped, actor))
            {
                reason = "is not directly in the player's inventory or equipment";
                return false;
            }
            if (!item.PhaseMatches(actor))
            {
                reason = "is out of phase with the player";
                return false;
            }
            if (item.IsOwned())
            {
                reason = "still has an ownership claim";
                return false;
            }
            if (item.IsTemporary)
            {
                reason = "is temporary";
                return false;
            }
            if (item.IsInStasis())
            {
                reason = "is in stasis";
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

        private static bool IsSafeContainerForLiquid(GameObject item, string liquidId)
        {
            try
            {
                if (!LiquidVolume.isValidLiquid(liquidId))
                {
                    return false;
                }
                BaseLiquid definition = LiquidVolume.GetLiquid(liquidId);
                return definition != null
                    && definition.SafeContainer(item)
                    && item.IsSafeContainerForLiquid(liquidId)
                    && LiquidVolume.IsGameObjectSafeContainerForLiquid(item, liquidId);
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
            if (item == null)
            {
                return false;
            }
            try
            {
                if (IsPlainLiquidStorage(item))
                {
                    return true;
                }
                LiquidFueledEnergyCell cell = GetLiquidFueledEnergyCell(item);
                return cell != null
                    && cell.GetType().Assembly == typeof(LiquidVolume).Assembly
                    && HasOnlyAllowedLiquidBehavior(item, cell);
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
                if (!item.HasTagOrProperty("WaterContainer"))
                {
                    return false;
                }
                return GetLiquidFueledEnergyCell(item) == null
                    && !item.HasPart("LiquidFueledPowerPlant")
                    && !item.HasPart("LiquidAmmoLoader")
                    && !item.HasPart("BioAmmoLoader")
                    && !item.HasPart("LiquidProducer")
                    && !item.HasPart("NeutronFluxContainment")
                    && !item.HasPart("ElectricalPowerTransmission")
                    && !item.HasPart("GenericPowerTransmission")
                    && !item.HasPart("HydraulicPowerTransmission")
                    && !item.HasPart("MechanicalPowerTransmission")
                    && !item.HasPart("BiomechanicalPowerTransmission")
                    && !item.HasPart("Spraybottle")
                    && !item.HasPart("TattooGun")
                    && !item.HasPart("Applicator")
                    && HasOnlyAllowedLiquidBehavior(item, null);
            }
            catch
            {
                return false;
            }
        }

        private static LiquidFueledEnergyCell GetLiquidFueledEnergyCell(GameObject item)
        {
            if (item == null || item.PartsList == null)
            {
                return null;
            }
            for (int i = 0; i < item.PartsList.Count; i++)
            {
                LiquidFueledEnergyCell cell = item.PartsList[i] as LiquidFueledEnergyCell;
                if (cell != null)
                {
                    return cell;
                }
            }
            return null;
        }

        private static bool HasOnlyAllowedLiquidBehavior(GameObject item, LiquidFueledEnergyCell allowedCell)
        {
            try
            {
                if (item == null || item.PartsList == null || item.HasRegisteredEvent("AllowLiquidCollection"))
                {
                    return false;
                }
                for (int i = 0; i < item.PartsList.Count; i++)
                {
                    IPart part = item.PartsList[i];
                    if (part == null)
                    {
                        return false;
                    }
                    if (ReferenceEquals(part, item.LiquidVolume) || ReferenceEquals(part, allowedCell))
                    {
                        continue;
                    }
                    if (part.GetType().Assembly != typeof(LiquidVolume).Assembly
                        || part.WantEvent(AllowLiquidCollectionEvent.ID, AllowLiquidCollectionEvent.CascadeLevel))
                    {
                        return false;
                    }
                }
                if (item._Effects != null)
                {
                    for (int i = 0; i < item._Effects.Count; i++)
                    {
                        Effect effect = item._Effects[i];
                        if (effect == null
                            || effect.GetType().Assembly != typeof(LiquidVolume).Assembly
                            || effect.WantEvent(AllowLiquidCollectionEvent.ID, AllowLiquidCollectionEvent.CascadeLevel))
                        {
                            return false;
                        }
                    }
                }
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsCanonicalPureLiquid(LiquidVolume liquid, string liquidId)
        {
            if (liquid == null || liquid.Volume <= 0 || liquid.ComponentLiquids == null || liquid.ComponentLiquids.Count != 1)
            {
                return false;
            }
            int proportion;
            return liquid.ComponentLiquids.TryGetValue(liquidId, out proportion) && proportion == 1000;
        }

        private static bool Postcondition(
            GameObject actor,
            ItemSnapshot sourceBefore,
            ItemSnapshot targetBefore,
            int actorObjectCountBefore,
            int amount,
            string liquidId,
            out string reason)
        {
            reason = string.Empty;
            string contextReason;
            if (!sourceBefore.HasExpectedContext(out contextReason))
            {
                reason = "source context: " + contextReason;
                return false;
            }
            if (!targetBefore.HasExpectedContext(out contextReason))
            {
                reason = "target context: " + contextReason;
                return false;
            }
            if (CountActorObjects(actor) != actorObjectCountBefore)
            {
                reason = "actor inventory/equipment object count changed";
                return false;
            }

            int expectedSource = sourceBefore.Volume - amount;
            int expectedTarget = targetBefore.Volume + amount;
            if (sourceBefore.Liquid.Volume != expectedSource || targetBefore.Liquid.Volume != expectedTarget)
            {
                reason = "volume delta was not exactly -" + amount + "/+" + amount;
                return false;
            }
            if ((long)sourceBefore.Liquid.Volume + targetBefore.Liquid.Volume
                != (long)sourceBefore.Volume + targetBefore.Volume)
            {
                reason = "combined volume is not conserved";
                return false;
            }
            if (expectedSource == 0)
            {
                if (sourceBefore.Liquid.ComponentLiquids.Count != 0)
                {
                    reason = "empty source retained a composition";
                    return false;
                }
            }
            else if (!IsCanonicalPureLiquid(sourceBefore.Liquid, liquidId))
            {
                reason = "remaining source composition changed";
                return false;
            }
            if (!IsCanonicalPureLiquid(targetBefore.Liquid, liquidId))
            {
                reason = "target composition changed";
                return false;
            }
            if (sourceBefore.Liquid.Flags != sourceBefore.Flags
                || sourceBefore.Liquid.MaxVolume != sourceBefore.MaxVolume
                || targetBefore.Liquid.Flags != targetBefore.Flags
                || targetBefore.Liquid.MaxVolume != targetBefore.MaxVolume)
            {
                reason = "container liquid metadata changed";
                return false;
            }
            if (!sourceBefore.HasUnchangedMetadataAndPhysics(out reason)
                || !targetBefore.HasUnchangedMetadataAndPhysics(out reason))
            {
                return false;
            }
            if (!IsExecutionSourceAllowed(sourceBefore.Item)
                || !IsExecutionTargetAllowed(targetBefore.Item))
            {
                reason = "source/target left the allowed execution class";
                return false;
            }
            return true;
        }

        private static bool RollBackIfChanged(
            ItemSnapshot sourceBefore,
            ItemSnapshot targetBefore,
            int actorObjectCountBefore,
            IAutopilotLiquidTransactionAdapter adapter,
            string cause,
            out string failure,
            out bool rollbackFailed)
        {
            string sourceReason;
            string targetReason;
            bool unchanged = false;
            try
            {
                unchanged = sourceBefore.HasOriginalCoreState(out sourceReason)
                    && targetBefore.HasOriginalCoreState(out targetReason)
                    && CountActorObjects(sourceBefore.Actor) == actorObjectCountBefore;
            }
            catch
            {
                // An inability to prove that the snapshot is unchanged is itself
                // grounds to attempt rollback and, if that fails, process-lock.
            }
            if (unchanged)
            {
                failure = cause;
                rollbackFailed = false;
                return false;
            }
            return RollBack(
                sourceBefore,
                targetBefore,
                actorObjectCountBefore,
                adapter,
                cause,
                out failure,
                out rollbackFailed);
        }

        private static bool RollBack(
            ItemSnapshot sourceBefore,
            ItemSnapshot targetBefore,
            int actorObjectCountBefore,
            IAutopilotLiquidTransactionAdapter adapter,
            string cause,
            out string failure,
            out bool rollbackFailed)
        {
            rollbackFailed = false;
            try
            {
                Inject(adapter, AutopilotLiquidFaultPoint.BeforeRollback);
            }
            catch (Exception exception)
            {
                rollbackFailed = true;
                failure = cause + "; rollback fault: " + exception.GetType().Name + ": " + exception.Message;
                return false;
            }

            string targetReason;
            string sourceReason;
            bool targetRestored = targetBefore.Restore(out targetReason);
            bool sourceRestored = sourceBefore.Restore(out sourceReason);
            int objectCountAfter = CountActorObjects(sourceBefore.Actor);
            if (!targetRestored || !sourceRestored || objectCountAfter != actorObjectCountBefore)
            {
                rollbackFailed = true;
                failure = cause
                    + "; rollback failed (source=" + (sourceRestored ? "ok" : sourceReason)
                    + ", target=" + (targetRestored ? "ok" : targetReason)
                    + ", objectCount=" + objectCountAfter + "/" + actorObjectCountBefore + ")";
                return false;
            }

            failure = cause + "; snapshot restored and batch stopped";
            return false;
        }

        private static int CountActorObjects(GameObject actor)
        {
            try
            {
                return actor == null ? -1 : actor.GetInventoryAndEquipment().Count;
            }
            catch
            {
                return -1;
            }
        }

        private static bool DictionaryEquals(Dictionary<string, int> left, Dictionary<string, int> right)
        {
            if (left == null || right == null || left.Count != right.Count)
            {
                return false;
            }
            foreach (KeyValuePair<string, int> pair in right)
            {
                int value;
                if (!left.TryGetValue(pair.Key, out value) || value != pair.Value)
                {
                    return false;
                }
            }
            return true;
        }

        private static void Inject(IAutopilotLiquidTransactionAdapter adapter, AutopilotLiquidFaultPoint point)
        {
            adapter.Inject(point);
        }
    }
}

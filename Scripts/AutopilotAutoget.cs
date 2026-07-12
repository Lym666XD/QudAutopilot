using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using HarmonyLib;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Parts;
using XRL.World.Parts.Skill;

namespace QudAutopilot
{
    internal static class AutopilotAutoget
    {
        private static readonly object RulesGate = new object();
        private static AutogetRuleSnapshot _ruleSnapshot;
        private static DateTime _lastRuleWarningAt = DateTime.MinValue;
        private static DateTime _lastDecisionWarningAt = DateTime.MinValue;

        private sealed class AutogetRuleSnapshot
        {
            public readonly AutopilotPickupAutomationSettings PickupSettings;
            public readonly DateTime RulesTimestamp;
            public readonly long RulesLength;
            public readonly bool RulesExist;
            public readonly DateTime ProfileTimestamp;
            public readonly long ProfileLength;
            public readonly bool ProfileExists;
            public readonly List<AutopilotItemRule> AllowRules;
            public readonly List<AutopilotItemRule> DenyRules;
            public readonly bool Valid;
            public readonly DateTime RetryAfterUtc;

            public AutogetRuleSnapshot(
                AutopilotPickupAutomationSettings pickupSettings,
                DateTime rulesTimestamp,
                long rulesLength,
                bool rulesExist,
                DateTime profileTimestamp,
                long profileLength,
                bool profileExists,
                List<AutopilotItemRule> allowRules,
                List<AutopilotItemRule> denyRules,
                bool valid,
                DateTime retryAfterUtc)
            {
                PickupSettings = pickupSettings;
                RulesTimestamp = rulesTimestamp;
                RulesLength = rulesLength;
                RulesExist = rulesExist;
                ProfileTimestamp = profileTimestamp;
                ProfileLength = profileLength;
                ProfileExists = profileExists;
                AllowRules = allowRules;
                DenyRules = denyRules;
                Valid = valid;
                RetryAfterUtc = retryAfterUtc;
            }
        }

        public static bool ShouldAutogetByRules(GameObject item)
        {
            if (!AutopilotOption.IsEnabled
                || !AutopilotOption.IsPickupModule
                || !AutopilotLegacyOptionsMigration.IsReadyForOptionsSourcedBehavior())
            {
                return false;
            }

            AutopilotAutomationSettingsFile settings;
            string settingsError;
            if (!AutopilotAutomationSettings.TryGetValidated(out settings, out settingsError))
            {
                return false;
            }
            if (!settings.Pickup.HookVanillaAutoget)
            {
                return false;
            }

            AutogetRuleSnapshot ruleSnapshot = GetRuleSnapshot(settings.Pickup);
            return ShouldAutogetByRules(item, settings, ruleSnapshot, denyAlreadyChecked: false);
        }

        private static bool ShouldAutogetByRules(
            GameObject item,
            AutopilotAutomationSettingsFile settings,
            AutogetRuleSnapshot ruleSnapshot,
            bool denyAlreadyChecked)
        {
            if (!ruleSnapshot.Valid)
            {
                return false;
            }

            // Rules express preference only.  Vanilla and other-mod capability
            // vetoes remain authoritative at the final decision boundary.
            try
            {
                if (item == null || !item.CanAutoget())
                {
                    return false;
                }
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Could not confirm vanilla CanAutoget capability: " + exception.Message);
                return false;
            }

            string reason;
            if (!IsSafeAutogetCandidate(item, out reason))
            {
                return false;
            }

            string weightReason;
            if (!AutopilotCarryLimits.CanAddWeight(The.Player, item.Weight, settings.Pickup.OverweightAllowance, 0, out weightReason))
            {
                return false;
            }

            if (!denyAlreadyChecked && MatchesDenyRule(item, ruleSnapshot))
            {
                return false;
            }

            if (ShouldAutogetCopperWire(item))
            {
                return true;
            }

            List<AutopilotItemRule> rules = ruleSnapshot.AllowRules;
            for (int i = 0; i < rules.Count; i++)
            {
                if (rules[i].Matches(item, out reason))
                {
                    return true;
                }
            }

            return false;
        }

        public static bool IsDeniedByRules(GameObject item)
        {
            if (!AutopilotOption.IsEnabled
                || !AutopilotOption.IsPickupModule
                || !AutopilotLegacyOptionsMigration.IsReadyForOptionsSourcedBehavior())
            {
                return false;
            }

            AutopilotAutomationSettingsFile settings;
            string settingsError;
            if (!AutopilotAutomationSettings.TryGetValidated(out settings, out settingsError))
            {
                return true;
            }
            if (!settings.Pickup.HookVanillaAutoget)
            {
                return false;
            }

            AutogetRuleSnapshot ruleSnapshot = GetRuleSnapshot(settings.Pickup);
            return !ruleSnapshot.Valid || MatchesDenyRule(item, ruleSnapshot);
        }

        private static bool MatchesDenyRule(GameObject item, AutogetRuleSnapshot ruleSnapshot)
        {
            List<AutopilotItemRule> denyRules = ruleSnapshot.DenyRules;
            for (int i = 0; i < denyRules.Count; i++)
            {
                string reason;
                if (denyRules[i].Matches(item, out reason))
                {
                    return true;
                }
            }
            return false;
        }

        public static string NormalizeScrapToggleKey(GameObject item, string originalKey)
        {
            if (!AutopilotOption.IsEnabled || !AutopilotOption.IsNormalizeScrapToggleKeys || item == null || string.IsNullOrEmpty(originalKey))
            {
                return originalKey;
            }

            try
            {
                GameObjectBlueprint blueprint = item.GetBlueprint();
                if (blueprint != null && blueprint.InheritsFrom("RobotLimb"))
                {
                    return "ScrapToggle_RobotLimb";
                }

                string modProfile = Tinkering_Disassemble.ModProfile(item);
                if (!string.IsNullOrEmpty(modProfile))
                {
                    return originalKey.Replace(modProfile, string.Empty);
                }
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Could not normalize scrap toggle key for " + (item == null ? "<null>" : item.Blueprint) + ": " + exception.Message);
            }

            return originalKey;
        }

        private static AutogetRuleSnapshot GetRuleSnapshot(AutopilotPickupAutomationSettings pickupSettings)
        {
            lock (RulesGate)
            {
                bool rulesExist = false;
                DateTime rulesTimestamp = DateTime.MinValue;
                long rulesLength = -1;
                bool profileExists = false;
                DateTime profileTimestamp = DateTime.MinValue;
                long profileLength = -1;
                try
                {
                    FileInfo rulesFile = new FileInfo(AutopilotPaths.AutogetRulesFile);
                    rulesFile.Refresh();
                    rulesExist = rulesFile.Exists;
                    if (rulesExist)
                    {
                        rulesTimestamp = rulesFile.LastWriteTimeUtc;
                        rulesLength = rulesFile.Length;
                    }

                    FileInfo profileFile = new FileInfo(AutopilotPaths.ProfileFile);
                    profileFile.Refresh();
                    profileExists = profileFile.Exists;
                    if (profileExists)
                    {
                        profileTimestamp = profileFile.LastWriteTimeUtc;
                        profileLength = profileFile.Length;
                    }

                    if (_ruleSnapshot != null
                        && ReferenceEquals(_ruleSnapshot.PickupSettings, pickupSettings)
                        && _ruleSnapshot.RulesExist == rulesExist
                        && _ruleSnapshot.RulesTimestamp == rulesTimestamp
                        && _ruleSnapshot.RulesLength == rulesLength
                        && _ruleSnapshot.ProfileExists == profileExists
                        && _ruleSnapshot.ProfileTimestamp == profileTimestamp
                        && _ruleSnapshot.ProfileLength == profileLength
                        && (_ruleSnapshot.Valid || DateTime.UtcNow < _ruleSnapshot.RetryAfterUtc))
                    {
                        return _ruleSnapshot;
                    }

                    AutopilotLoadedRuleFile loaded;
                    string error;
                    if (!AutopilotRuleLoader.TryLoadFile(AutopilotPaths.AutogetRulesFile, out loaded, out error))
                    {
                        _ruleSnapshot = new AutogetRuleSnapshot(
                            pickupSettings,
                            rulesTimestamp,
                            rulesLength,
                            rulesExist,
                            profileTimestamp,
                            profileLength,
                            profileExists,
                            new List<AutopilotItemRule>(),
                            new List<AutopilotItemRule>(),
                            valid: false,
                            retryAfterUtc: DateTime.UtcNow.AddSeconds(2));
                        WarnRuleSnapshot("Autoget rules safe-paused: " + error);
                        return _ruleSnapshot;
                    }

                    List<AutopilotItemRule> allowRules = loaded.GetRules("pickup", false);
                    AutopilotAutomationSettings.AppendPickupRules(allowRules, pickupSettings);
                    _ruleSnapshot = new AutogetRuleSnapshot(
                        pickupSettings,
                        rulesTimestamp,
                        rulesLength,
                        rulesExist,
                        profileTimestamp,
                        profileLength,
                        profileExists,
                        allowRules,
                        loaded.GetRules("pickup", true),
                        valid: true,
                        retryAfterUtc: DateTime.MaxValue);
                    return _ruleSnapshot;
                }
                catch (Exception exception)
                {
                    WarnRuleSnapshot("Could not load cached autoget rules: " + exception.Message);
                    _ruleSnapshot = new AutogetRuleSnapshot(
                        pickupSettings,
                        rulesTimestamp,
                        rulesLength,
                        rulesExist,
                        profileTimestamp,
                        profileLength,
                        profileExists,
                        new List<AutopilotItemRule>(),
                        new List<AutopilotItemRule>(),
                        valid: false,
                        retryAfterUtc: DateTime.UtcNow.AddSeconds(2));
                    return _ruleSnapshot;
                }
            }
        }

        internal static void InvalidateRuleSnapshot()
        {
            lock (RulesGate)
            {
                _ruleSnapshot = null;
            }
        }

        private static void WarnRuleSnapshot(string message)
        {
            DateTime now = DateTime.UtcNow;
            if ((now - _lastRuleWarningAt).TotalSeconds < 30)
            {
                return;
            }
            _lastRuleWarningAt = now;
            try
            {
                AutopilotLog.Warn(message);
            }
            catch
            {
                // A diagnostic failure must not escape the fail-closed rule snapshot path.
            }
        }

        private static bool IsSafeAutogetCandidate(GameObject item, out string reason)
        {
            reason = string.Empty;

            if (item == null)
            {
                reason = "null item";
                return false;
            }
            if (!GameObject.Validate(ref item))
            {
                reason = "invalid item";
                return false;
            }
            if (item.CurrentCell == null)
            {
                reason = "not on map";
                return false;
            }
            if (item.InInventory != null)
            {
                reason = "inside inventory/container";
                return false;
            }
            if (!item.IsReal)
            {
                reason = "not real";
                return false;
            }
            if (!item.IsTakeable())
            {
                reason = "not takeable";
                return false;
            }
            // PickupPlayerDropped applies only to the explicit Nearby/Zone
            // confirmation path, never to vanilla autoget.
            if (AutopilotItemFacts.WasDroppedByPlayer(item))
            {
                reason = "dropped by player";
                return false;
            }
            if (!item.Owner.IsNullOrEmpty())
            {
                reason = "has owner";
                return false;
            }
            if (item.IsImportant())
            {
                reason = "important";
                return false;
            }
            if (item.IsCreature)
            {
                reason = "creature";
                return false;
            }
            if (item.IsInStasis())
            {
                reason = "in stasis";
                return false;
            }
            if (item.IsTemporary)
            {
                reason = "temporary";
                return false;
            }

            return true;
        }

        private static bool ShouldAutogetCopperWire(GameObject item)
        {
            string mode = AutopilotOption.CopperWireAutogetMode;
            if (mode.EqualsNoCase("Never"))
            {
                return false;
            }

            Wire wire = item.GetPart<Wire>();
            if (wire == null || wire.Length < AutopilotOption.CopperWireAutogetMinLength)
            {
                return false;
            }

            if (mode.EqualsNoCase("Always"))
            {
                return true;
            }

            try
            {
                return XRLCore.Core != null
                    && XRLCore.Core.Game != null
                    && XRLCore.Core.Game.HasUnfinishedQuest("Weirdwire Conduit.. Eureka!")
                    && !XRLCore.Core.Game.HasFinishedQuestStep("Weirdwire Conduit.. Eureka!", "Find 200 feet of copper wire");
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Copper wire quest check failed: " + exception.Message);
                return false;
            }
        }

        internal static string ApplyAutogetPreference(
            string originalCommand,
            bool denied,
            bool vanillaCapability,
            bool allowedByRules)
        {
            if (!string.IsNullOrEmpty(originalCommand) && !originalCommand.EqualsNoCase("Autoget"))
            {
                return originalCommand;
            }
            if (denied)
            {
                return null;
            }
            if (!string.IsNullOrEmpty(originalCommand))
            {
                return vanillaCapability ? originalCommand : null;
            }
            return vanillaCapability && allowedByRules ? "Autoget" : null;
        }

        internal static bool TryAdjustAutoexploreCommand(
            GameObject actor,
            GameObject item,
            ref string command,
            ref bool allowRetry)
        {
            string originalCommand = command;
            bool originalAllowRetry = allowRetry;
            try
            {
                return TryAdjustAutoexploreCommandCore(actor, item, ref command, ref allowRetry);
            }
            catch (Exception exception)
            {
                WarnDecisionFailure("Autoget rule decision failed closed: " + exception.Message);
                bool preserveOtherCommand = !string.IsNullOrEmpty(originalCommand)
                    && !originalCommand.EqualsNoCase("Autoget");
                string safeCommand = preserveOtherCommand
                    ? originalCommand
                    : null;
                bool safeAllowRetry = preserveOtherCommand && originalAllowRetry;
                bool changed = !string.Equals(safeCommand, command, StringComparison.Ordinal)
                    || safeAllowRetry != allowRetry;
                command = safeCommand;
                allowRetry = safeAllowRetry;
                return changed;
            }
        }

        private static bool TryAdjustAutoexploreCommandCore(
            GameObject actor,
            GameObject item,
            ref string command,
            ref bool allowRetry)
        {
            try
            {
                if (item == null || AutoAct.AutoexploreSuppressed(item))
                {
                    return false;
                }
            }
            catch (Exception exception)
            {
                throw new InvalidOperationException("could not read autoexplore suppression", exception);
            }

            if (!AutopilotFeatureGate.CanRun(
                    AutopilotFeature.Autoget,
                    actor,
                    AutopilotOption.IsPickupModule))
            {
                return false;
            }

            AutopilotAutomationSettingsFile settings;
            string settingsError;
            if (!AutopilotAutomationSettings.TryGetValidated(out settings, out settingsError)
                || !AutopilotLegacyOptionsMigration.IsReadyForOptionsSourcedBehavior()
                || !settings.Pickup.HookVanillaAutoget)
            {
                return false;
            }

            AutogetRuleSnapshot ruleSnapshot = GetRuleSnapshot(settings.Pickup);
            bool denied = !ruleSnapshot.Valid || MatchesDenyRule(item, ruleSnapshot);
            bool capability = false;
            bool allowed = false;
            if (!denied)
            {
                allowed = ShouldAutogetByRules(
                    item,
                    settings,
                    ruleSnapshot,
                    denyAlreadyChecked: true);
                try
                {
                    // This is deliberately the last capability read before the
                    // command decision, so a late vanilla/other-mod veto wins.
                    capability = item != null && item.CanAutoget();
                }
                catch (Exception exception)
                {
                    AutopilotLog.Debug("Could not confirm autoget capability: " + exception.Message);
                }
            }

            string adjusted = ApplyAutogetPreference(command, denied, capability, allowed);
            if (string.Equals(adjusted, command, StringComparison.Ordinal))
            {
                return false;
            }
            command = adjusted;
            allowRetry = false;
            return true;
        }

        internal static bool TryEvaluateAutoexploreCommand(
            GameObject item,
            string command,
            bool allowRetry,
            out bool ready)
        {
            ready = false;
            if (string.IsNullOrEmpty(command))
            {
                return true;
            }
            if (allowRetry)
            {
                ready = true;
                return true;
            }
            try
            {
                ready = AutoAct.GetAutoexploreActionProperty(item, command) <= 0;
                return true;
            }
            catch (Exception exception)
            {
                WarnDecisionFailure("Could not evaluate autoexplore command budget: " + exception.Message);
                return false;
            }
        }

        private static void WarnDecisionFailure(string message)
        {
            DateTime now = DateTime.UtcNow;
            if ((now - _lastDecisionWarningAt).TotalSeconds < 10.0)
            {
                return;
            }
            _lastDecisionWarningAt = now;
            try
            {
                AutopilotLog.Warn(message);
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(typeof(AutoexploreObjectEvent), nameof(AutoexploreObjectEvent.Check), new Type[]
    {
        typeof(GameObject), typeof(GameObject), typeof(string), typeof(OngoingAction)
    })]
    public static class AutopilotAutoexploreObjectCheckPatch
    {
        public static void Postfix(GameObject Actor, GameObject Object, ref bool __result)
        {
            string command = AutoexploreObjectEvent.Instance.Command;
            bool allowRetry = AutoexploreObjectEvent.Instance.AllowRetry;
            if (!AutopilotAutoget.TryAdjustAutoexploreCommand(Actor, Object, ref command, ref allowRetry))
            {
                return;
            }

            bool ready;
            if (!AutopilotAutoget.TryEvaluateAutoexploreCommand(Object, command, allowRetry, out ready))
            {
                command = null;
                allowRetry = false;
            }
            AutoexploreObjectEvent.Instance.Command = command;
            AutoexploreObjectEvent.Instance.AllowRetry = allowRetry;
            __result = ready && command != null;
        }
    }

    [HarmonyPatch]
    public static class AutopilotAutoexploreObjectCheckForAdjacentPatch
    {
        public static MethodBase TargetMethod()
        {
            return AccessTools.Method(
                typeof(AutoexploreObjectEvent),
                nameof(AutoexploreObjectEvent.CheckForAdjacent),
                new Type[]
                {
                    typeof(string).MakeByRefType(),
                    typeof(bool).MakeByRefType(),
                    typeof(GameObject),
                    typeof(GameObject),
                    typeof(string),
                    typeof(OngoingAction),
                    typeof(bool)
                });
        }

        public static void Postfix(
            ref string Command,
            ref bool AllowRetry,
            GameObject Actor,
            GameObject Object,
            ref bool __result)
        {
            if (AutopilotAutoget.TryAdjustAutoexploreCommand(Actor, Object, ref Command, ref AllowRetry))
            {
                bool ready;
                if (!AutopilotAutoget.TryEvaluateAutoexploreCommand(Object, Command, AllowRetry, out ready))
                {
                    Command = null;
                    AllowRetry = false;
                }
                __result = ready && Command != null;
            }
        }
    }

    [HarmonyPatch(typeof(AutoexploreObjectEvent), nameof(AutoexploreObjectEvent.GetAdjacentAction), new Type[]
    {
        typeof(GameObject), typeof(GameObject), typeof(string), typeof(OngoingAction)
    })]
    public static class AutopilotAutoexploreObjectGetAdjacentActionPatch
    {
        public static void Postfix(GameObject Actor, GameObject Object, ref string __result)
        {
            bool allowRetry = false;
            // Preserve an original command even when vanilla returned null only
            // because that command's retry/property budget is exhausted.
            string command = AutoexploreObjectEvent.Instance.Command;
            if (AutopilotAutoget.TryAdjustAutoexploreCommand(Actor, Object, ref command, ref allowRetry))
            {
                bool ready;
                if (!AutopilotAutoget.TryEvaluateAutoexploreCommand(Object, command, allowRetry, out ready))
                {
                    command = null;
                }
                __result = ready ? command : null;
            }
        }
    }

    [HarmonyPatch(typeof(Tinkering_Disassemble), "ToggleKey")]
    public static class AutopilotDisassembleToggleKeyPatch
    {
        public static void Postfix(GameObject obj, ref string __result)
        {
            __result = AutopilotAutoget.NormalizeScrapToggleKey(obj, __result);
        }
    }
}

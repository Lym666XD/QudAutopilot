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
        private static DateTime _rulesTimestamp = DateTime.MinValue;
        private static List<AutopilotItemRule> _cachedRules;
        private static List<AutopilotItemRule> _cachedDenyRules;
        private static bool _rulesConfigValid;
        private static DateTime _lastDecisionWarningAt = DateTime.MinValue;

        public static bool ShouldAutogetByRules(GameObject item)
        {
            if (!AutopilotOption.IsEnabled || !AutopilotOption.IsPickupModule || !AutopilotOption.IsHookAutoget)
            {
                return false;
            }

            AutopilotAutomationSettingsFile settings;
            string settingsError;
            if (!AutopilotAutomationSettings.TryGetValidated(out settings, out settingsError))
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

            GetRules();
            if (!_rulesConfigValid)
            {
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

            if (IsDeniedByRules(item))
            {
                return false;
            }

            if (ShouldAutogetCopperWire(item))
            {
                return true;
            }

            List<AutopilotItemRule> rules = GetRules();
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
            if (!AutopilotOption.IsEnabled || !AutopilotOption.IsPickupModule || !AutopilotOption.IsHookAutoget)
            {
                return false;
            }

            AutopilotAutomationSettingsFile settings;
            string settingsError;
            if (!AutopilotAutomationSettings.TryGetValidated(out settings, out settingsError))
            {
                return true;
            }
            GetRules();
            if (!_rulesConfigValid)
            {
                return true;
            }

            List<AutopilotItemRule> denyRules = GetDenyRules();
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

        private static List<AutopilotItemRule> GetRules()
        {
            try
            {
                DateTime timestamp = File.Exists(AutopilotPaths.AutogetRulesFile)
                    ? File.GetLastWriteTimeUtc(AutopilotPaths.AutogetRulesFile)
                    : DateTime.MinValue;
                DateTime settingsTimestamp = File.Exists(AutopilotPaths.AutomationSettingsFile)
                    ? File.GetLastWriteTimeUtc(AutopilotPaths.AutomationSettingsFile)
                    : DateTime.MinValue;
                if (settingsTimestamp > timestamp)
                {
                    timestamp = settingsTimestamp;
                }

                if (_cachedRules == null || timestamp != _rulesTimestamp)
                {
                    AutopilotLoadedRuleFile loaded;
                    string error;
                    if (!AutopilotRuleLoader.TryLoadFile(AutopilotPaths.AutogetRulesFile, out loaded, out error))
                    {
                        _cachedRules = new List<AutopilotItemRule>();
                        _cachedDenyRules = new List<AutopilotItemRule>();
                        _rulesConfigValid = false;
                        AutopilotLog.Warn("Autoget rules safe-paused: " + error);
                    }
                    else
                    {
                        _cachedRules = loaded.GetRules("pickup", false);
                        AutopilotAutomationSettings.AppendPickupRules(_cachedRules);
                        _cachedDenyRules = loaded.GetRules("pickup", true);
                        _rulesConfigValid = true;
                    }
                    _rulesTimestamp = timestamp;
                }
            }
            catch (Exception exception)
            {
                AutopilotLog.Warn("Could not load cached autoget rules: " + exception.Message);
                _cachedRules = new List<AutopilotItemRule>();
                _cachedDenyRules = new List<AutopilotItemRule>();
                _rulesConfigValid = false;
            }

            return _cachedRules ?? new List<AutopilotItemRule>();
        }

        private static List<AutopilotItemRule> GetDenyRules()
        {
            GetRules();
            return _cachedDenyRules ?? new List<AutopilotItemRule>();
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
                    AutopilotOption.IsPickupModule && AutopilotOption.IsHookAutoget))
            {
                return false;
            }

            bool denied = IsDeniedByRules(item);
            bool capability = false;
            bool allowed = false;
            if (!denied)
            {
                allowed = ShouldAutogetByRules(item);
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

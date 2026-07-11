using System;
using System.Collections.Generic;
using System.IO;
using HarmonyLib;
using XRL;
using XRL.Core;
using XRL.World;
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

            if (AutopilotProtectedStorage.ShouldSkipPickup(item, out reason))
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

            string protectedReason;
            if (AutopilotProtectedStorage.ShouldSkipPickup(item, out protectedReason))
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
            if (AutopilotItemFacts.WasDroppedByPlayer(item) && !AutopilotAutomationSettings.Current.Pickup.PickupPlayerDropped)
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
    }

    [HarmonyPatch(typeof(GameObject), nameof(GameObject.ShouldAutoget), new Type[] { })]
    public static class AutopilotShouldAutogetPatch
    {
        public static bool Prefix(GameObject __instance, ref bool __result)
        {
            if (AutopilotAutoget.IsDeniedByRules(__instance))
            {
                __result = false;
                return false;
            }
            return true;
        }

        public static void Postfix(GameObject __instance, ref bool __result)
        {
            if (!__result && AutopilotAutoget.ShouldAutogetByRules(__instance))
            {
                __result = true;
            }
        }
    }

    [HarmonyPatch(typeof(GameObject), nameof(GameObject.CanAutoget))]
    public static class AutopilotCanAutogetPatch
    {
        public static bool Prefix(GameObject __instance, ref bool __result)
        {
            if (AutopilotAutoget.IsDeniedByRules(__instance))
            {
                __result = false;
                return false;
            }
            return true;
        }

        public static void Postfix(GameObject __instance, ref bool __result)
        {
            if (!__result && AutopilotAutoget.ShouldAutogetByRules(__instance))
            {
                __result = true;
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

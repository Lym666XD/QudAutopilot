using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using XRL.Messages;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal static class AutopilotRuleEditor
    {
        public static void Show(GameObject actor)
        {
            GameObject target = PickTarget(actor);
            if (target == null)
            {
                return;
            }

            string[] actions =
            {
                "Allow pickup/autoget by blueprint",
                "Deny pickup/autoget by blueprint",
                "Disassemble by blueprint",
                "Cancel"
            };

            int choice = Popup.PickOption(
                Title: AutopilotUiText.Title("Rule Editor"),
                Intro: "Create an external JSON rule for " + AutopilotItemFacts.GetCleanDisplayName(target) + ".",
                Options: actions);

            if (choice < 0 || choice >= 3)
            {
                return;
            }

            if (choice == 2)
            {
                AddDisassembleBlueprint(actor, target);
                return;
            }

            RuleTarget ruleTarget = BuildRuleTarget(choice);
            if (!AutopilotConfigMigration.CanWriteActiveFile(ruleTarget.Path))
            {
                Popup.Show("Only this rule file is withheld by legacy migration review; unrelated rule files remain available.");
                return;
            }
            string profileName;
            string profileError;
            if (!AutopilotProfile.TryGetActiveName(out profileName, out profileError))
            {
                Popup.Show("Cannot add a rule while profile configuration is invalid: " + profileError);
                return;
            }
            string id = BuildRuleId(ruleTarget.Action, target);
            AppendRule(ruleTarget.Path, ruleTarget.ArrayName, BuildRule(id, target, ruleTarget.Action, profileName));

            string message = "Qud Autopilot added rule " + id + " to " + ruleTarget.Path;
            AutopilotLog.Info(message);
            MessageQueue.AddPlayerMessage(message);
        }

        public static void AddDisassembleBlueprintFromInventory(GameObject actor)
        {
            if (actor == null)
            {
                Popup.Show("No player inventory is available.");
                return;
            }

            AutopilotAutomationSettingsFile settings;
            string settingsError;
            if (!AutopilotAutomationSettings.TryGetValidated(out settings, out settingsError))
            {
                Popup.Show("Cannot add an exact disassembly blueprint while automation settings are invalid: "
                    + (settingsError ?? "restore or repair automation_settings.json first."));
                return;
            }

            HashSet<string> allowlistedBlueprints = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> allowlist = settings.Disassemble.Whitelist.Blueprint;
            for (int i = 0; i < allowlist.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(allowlist[i]))
                {
                    allowlistedBlueprints.Add(allowlist[i].Trim());
                }
            }

            Inventory inventory = actor.GetPart<Inventory>();
            List<GameObject> carried = inventory == null
                ? new List<GameObject>()
                : inventory.GetObjectsDirect();
            List<GameObject> objects = new List<GameObject>();
            int alreadyAllowlisted = 0;
            if (carried != null)
            {
                for (int i = 0; i < carried.Count; i++)
                {
                    string ignored;
                    if (AutopilotAutomationSettings.IsDisassembleBlueprintAddCandidate(
                        actor,
                        carried[i],
                        out ignored))
                    {
                        string blueprint = carried[i].Blueprint.Trim();
                        if (allowlistedBlueprints.Contains(blueprint))
                        {
                            alreadyAllowlisted++;
                        }
                        else
                        {
                            objects.Add(carried[i]);
                        }
                    }
                }
            }
            if (objects.Count == 0)
            {
                Popup.Show(alreadyAllowlisted > 0
                    ? "Every eligible non-Scrap blueprint in your direct inventory is already in the exact disassembly allowlist."
                    : "Your direct inventory has no eligible non-Scrap item that can create an exact disassembly rule.");
                return;
            }

            GameObject target = Popup.PickGameObject(
                Title: AutopilotUiText.Title("Add Exact Disassembly Blueprint"),
                Objects: objects,
                AllowEscape: true,
                ShowContext: true,
                UseYourself: false,
                ShortDisplayNames: true);
            if (target != null)
            {
                AddDisassembleBlueprint(actor, target);
            }
        }

        public static void ShowTradeLists(GameObject actor)
        {
            while (true)
            {
                int choice = Popup.PickOption(
                    Title: AutopilotUiText.Title("Exact Trade Lists"),
                    Intro: "Buy entries come only from a selected item in the current merchant's Trade list. Sell entries come only from a selected item in your direct inventory. Special, unique, quest, important, and other protected items cannot create rules.",
                    Options: new string[]
                    {
                        "Add exact buy blueprint from current merchant item",
                        "Add exact sell blueprint from inventory item",
                        "Manage/remove exact buy blueprint list",
                        "Manage/remove exact sell blueprint list",
                        "Back"
                    });

                switch (choice)
                {
                    case 0:
                        AddBuyBlueprintFromCurrentTrader(actor);
                        continue;
                    case 1:
                        AddSellBlueprintFromInventory(actor);
                        continue;
                    case 2:
                        AutopilotAutomationSettings.ManageBuyWhitelist();
                        continue;
                    case 3:
                        AutopilotAutomationSettings.ManageSellWhitelist();
                        continue;
                    default:
                        return;
                }
            }
        }

        public static void AddBuyBlueprintFromCurrentTrader(GameObject actor)
        {
            AutopilotAutomationSettingsFile settings;
            string settingsError;
            if (!AutopilotAutomationSettings.TryGetValidated(out settings, out settingsError))
            {
                Popup.Show("Cannot add an exact buy blueprint while automation settings are invalid: "
                    + (settingsError ?? "restore or repair automation_settings.json first."));
                return;
            }

            List<GameObject> merchantItems;
            string tradeError;
            if (!AutopilotTrade.TryGetCurrentMerchantItems(actor, out merchantItems, out tradeError))
            {
                Popup.Show("Cannot add an exact buy blueprint: " + tradeError + ".");
                return;
            }

            List<GameObject> choices = ExcludeListedBlueprints(
                merchantItems,
                settings.Trade.BuyWhitelist.Blueprint);
            if (choices.Count == 0)
            {
                Popup.Show(merchantItems.Count == 0
                    ? "The current merchant has no eligible understood item that can create an exact buy blueprint."
                    : "Every eligible merchant blueprint currently shown in Trade is already in the exact buy list.");
                return;
            }

            GameObject target = Popup.PickGameObject(
                Title: AutopilotUiText.Title("Add Exact Buy Blueprint"),
                Objects: choices,
                AllowEscape: true,
                ShowContext: true,
                UseYourself: false,
                ShortDisplayNames: true);
            if (target != null)
            {
                AddTradeBlueprint(actor, target, buy: true);
            }
        }

        public static void AddSellBlueprintFromInventory(GameObject actor)
        {
            if (actor == null)
            {
                Popup.Show("No player inventory is available.");
                return;
            }

            AutopilotAutomationSettingsFile settings;
            string settingsError;
            if (!AutopilotAutomationSettings.TryGetValidated(out settings, out settingsError))
            {
                Popup.Show("Cannot add an exact sell blueprint while automation settings are invalid: "
                    + (settingsError ?? "restore or repair automation_settings.json first."));
                return;
            }

            Inventory inventory = actor.GetPart<Inventory>();
            List<GameObject> carried = inventory == null
                ? new List<GameObject>()
                : inventory.GetObjectsDirect();
            List<GameObject> eligible = new List<GameObject>();
            HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < carried.Count; i++)
            {
                GameObject item = carried[i];
                string reason;
                if (AutopilotTrade.IsSafeSellCandidate(actor, item, out reason)
                    && !string.IsNullOrWhiteSpace(item.Blueprint)
                    && seen.Add(item.Blueprint.Trim()))
                {
                    eligible.Add(item);
                }
            }

            List<GameObject> choices = ExcludeListedBlueprints(
                eligible,
                settings.Trade.SellWhitelist.Blueprint);
            if (choices.Count == 0)
            {
                Popup.Show(eligible.Count == 0
                    ? "Your direct inventory has no eligible understood item that can create an exact sell blueprint."
                    : "Every eligible blueprint in your direct inventory is already in the exact sell list.");
                return;
            }

            GameObject target = Popup.PickGameObject(
                Title: AutopilotUiText.Title("Add Exact Sell Blueprint"),
                Objects: choices,
                AllowEscape: true,
                ShowContext: true,
                UseYourself: false,
                ShortDisplayNames: true);
            if (target != null)
            {
                AddTradeBlueprint(actor, target, buy: false);
            }
        }

        private static List<GameObject> ExcludeListedBlueprints(
            List<GameObject> items,
            List<string> listedBlueprints)
        {
            HashSet<string> listed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (listedBlueprints != null)
            {
                for (int i = 0; i < listedBlueprints.Count; i++)
                {
                    if (!string.IsNullOrWhiteSpace(listedBlueprints[i]))
                    {
                        listed.Add(listedBlueprints[i].Trim());
                    }
                }
            }

            List<GameObject> result = new List<GameObject>();
            for (int i = 0; i < items.Count; i++)
            {
                GameObject item = items[i];
                if (item != null
                    && !string.IsNullOrWhiteSpace(item.Blueprint)
                    && !listed.Contains(item.Blueprint.Trim()))
                {
                    result.Add(item);
                }
            }
            return result;
        }

        private static void AddTradeBlueprint(GameObject actor, GameObject target, bool buy)
        {
            string message;
            bool added = AutopilotAutomationSettings.AddTradeBlueprint(
                actor,
                target,
                buy,
                out message);
            if (added)
            {
                AutopilotLog.Info(message);
                MessageQueue.AddPlayerMessage(message);
            }
            else
            {
                Popup.Show(message ?? "The exact trade blueprint was not added.");
            }
        }

        private static void AddDisassembleBlueprint(GameObject actor, GameObject target)
        {
            string message;
            bool added = AutopilotAutomationSettings.AddDisassembleBlueprint(
                actor,
                target,
                out message);
            if (added)
            {
                AutopilotLog.Info(message);
                MessageQueue.AddPlayerMessage(message);
            }
            else
            {
                Popup.Show(message ?? "The exact disassembly blueprint was not added.");
            }
        }

        private static RuleTarget BuildRuleTarget(int choice)
        {
            switch (choice)
            {
                case 0:
                    return new RuleTarget(AutopilotPaths.AutogetRulesFile, "rules", "pickup");
                case 1:
                    return new RuleTarget(AutopilotPaths.AutogetRulesFile, "deny", "pickup");
                case 2:
                    return new RuleTarget(AutopilotPaths.DisassembleRulesFile, "rules", "disassemble");
                default:
                    return new RuleTarget(AutopilotPaths.AutogetRulesFile, "rules", "pickup");
            }
        }

        private static JObject BuildRule(string id, GameObject target, string action, string profileName)
        {
            JObject match = new JObject
            {
                ["blueprintEquals"] = new JArray(target.Blueprint)
            };

            JObject rule = new JObject
            {
                ["id"] = id,
                ["enabled"] = true,
                ["profiles"] = new JArray(profileName),
                ["match"] = match,
                ["action"] = action
            };

            return rule;
        }

        private static void AppendRule(string path, string arrayName, JObject rule)
        {
            AutopilotConfig.EnsureDefaultFile(path);
            AutopilotConfigSnapshot snapshot;
            string error;
            AutopilotConfigReadStatus status = AutopilotConfigRepository.ReadSnapshot(
                path,
                AutopilotConfigKind.Rule,
                out snapshot,
                out error);
            if (status != AutopilotConfigReadStatus.Valid)
            {
                throw new InvalidOperationException("Rule file safe-paused: " + error);
            }
            JObject root = JObject.Parse(snapshot.Content);
            JArray array = root[arrayName] as JArray;
            if (array == null)
            {
                array = new JArray();
                root[arrayName] = array;
            }

            array.Add(rule);
            bool written;
            if (!AutopilotConfigRepository.TryWriteValidatedJson(
                path,
                root.ToString(Formatting.Indented) + Environment.NewLine,
                AutopilotConfigKind.Rule,
                true,
                out written,
                out error))
            {
                throw new InvalidOperationException(error);
            }
        }

        private static string BuildRuleId(string action, GameObject target)
        {
            string blueprint = string.IsNullOrEmpty(target.Blueprint) ? "unknown" : target.Blueprint;
            return "ui_" + action + "_" + Sanitize(blueprint) + "_" + DateTime.Now.ToString("yyyyMMddHHmmss");
        }

        private static string Sanitize(string text)
        {
            char[] chars = text.ToLowerInvariant().ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                if (!char.IsLetterOrDigit(chars[i]))
                {
                    chars[i] = '_';
                }
            }
            return new string(chars).Trim('_');
        }

        private static GameObject PickTarget(GameObject actor)
        {
            List<GameObject> objects = new List<GameObject>();
            HashSet<GameObject> seen = new HashSet<GameObject>();
            AddObject(objects, seen, actor);

            if (actor != null)
            {
                List<GameObject> inventory = actor.GetInventoryDirectAndEquipment();
                for (int i = 0; i < inventory.Count; i++)
                {
                    AddObject(objects, seen, inventory[i]);
                }

                Cell cell = actor.CurrentCell;
                if (cell != null)
                {
                    cell.ForeachLocalAdjacentCellAndSelf(delegate(Cell localCell)
                    {
                        if (localCell == null)
                        {
                            return;
                        }

                        List<GameObject> local = localCell.GetObjects();
                        for (int i = 0; i < local.Count; i++)
                        {
                            AddObject(objects, seen, local[i]);
                        }
                    });
                }
            }

            if (objects.Count == 0)
            {
                Popup.Show("Qud Autopilot found no object to create a rule from.");
                return null;
            }

            return Popup.PickGameObject(
                Title: AutopilotUiText.Title("Rule Editor"),
                Objects: objects,
                AllowEscape: true,
                ShowContext: true,
                UseYourself: true,
                ShortDisplayNames: true);
        }

        private static void AddObject(List<GameObject> objects, HashSet<GameObject> seen, GameObject item)
        {
            if (item == null)
            {
                return;
            }

            if (seen.Add(item))
            {
                objects.Add(item);
            }
        }

        private sealed class RuleTarget
        {
            public readonly string Path;
            public readonly string ArrayName;
            public readonly string Action;

            public RuleTarget(string path, string arrayName, string action)
            {
                Path = path;
                ArrayName = arrayName;
                Action = action;
            }
        }
    }
}

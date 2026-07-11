using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using XRL.Messages;
using XRL.UI;
using XRL.World;

namespace QudAutopilot
{
    internal static class AutopilotRuleEditor
    {
        public static void Show(GameObject actor)
        {
            if (!AutopilotConfigMigration.IsReadyForActiveConfiguration())
            {
                Popup.Show("Rules cannot be changed until legacy migration is complete. Use Status / config → Review/approve pending legacy migration first.");
                return;
            }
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
                "Sell by blueprint",
                "Buy by blueprint",
                "Cancel"
            };

            int choice = Popup.PickOption(
                Title: "Qud Autopilot Rule Editor",
                Intro: "Create an external JSON rule for " + AutopilotItemFacts.GetCleanDisplayName(target) + ".",
                Options: actions);

            if (choice < 0 || choice >= 5)
            {
                return;
            }

            RuleTarget ruleTarget = BuildRuleTarget(choice);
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
                case 3:
                    return new RuleTarget(AutopilotPaths.SellRulesFile, "rules", "sell");
                case 4:
                    return new RuleTarget(AutopilotPaths.BuyRulesFile, "rules", "buy");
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
            AutopilotConfig.EnsureDefaultFiles(false);
            AutopilotConfigSnapshot snapshot;
            string error;
            AutopilotConfigReadStatus status = AutopilotConfigRepository.ReadSnapshot(
                path,
                AutopilotConfigKind.Rule,
                out snapshot,
                out error);
            if (status != AutopilotConfigReadStatus.Valid
                && status != AutopilotConfigReadStatus.ValidEmpty)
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
            HashSet<string> seen = new HashSet<string>();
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
                Title: "Qud Autopilot Rule Editor",
                Objects: objects,
                AllowEscape: true,
                ShowContext: true,
                UseYourself: true,
                ShortDisplayNames: true);
        }

        private static void AddObject(List<GameObject> objects, HashSet<string> seen, GameObject item)
        {
            if (item == null)
            {
                return;
            }

            string key = item.ID ?? item.Blueprint + ":" + objects.Count;
            if (seen.Add(key))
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

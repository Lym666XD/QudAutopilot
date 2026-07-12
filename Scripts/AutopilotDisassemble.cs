using System;
using System.Collections.Generic;
using System.Text;
using XRL.Messages;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Parts;
using XRL.World.Parts.Skill;

namespace QudAutopilot
{
    internal sealed class AutopilotDisassembleCandidate
    {
        public GameObject Item;
        public AutopilotItemRule Rule;
        public string Reason;
        public string ItemBits;
        public string BlueprintBitCost;
        public string ModProfile;

        public string YieldSummary
        {
            get
            {
                StringBuilder builder = new StringBuilder();
                builder.Append("item bits=");
                builder.Append(string.IsNullOrEmpty(ItemBits) ? "<none>" : ItemBits);
                builder.Append(", blueprint cost=");
                builder.Append(string.IsNullOrEmpty(BlueprintBitCost) ? "<unknown>" : BlueprintBitCost);
                if (!string.IsNullOrEmpty(ModProfile))
                {
                    builder.Append(", item mods=");
                    builder.Append(ModProfile);
                }
                return builder.ToString();
            }
        }
    }

    internal sealed class AutopilotDisassembleReport
    {
        public bool Executed;
        public bool Blocked;
        public string BlockReason;
        public int RulesLoaded;
        public int ItemsScanned;
        public int Matched;
        public int Submitted;
        public bool Interrupted;
        public string EstimatedBits;
        public int CandidatesWithModBits;
        public readonly List<AutopilotDisassembleCandidate> Candidates = new List<AutopilotDisassembleCandidate>();
        public readonly List<string> Skips = new List<string>();

        public string Summary
        {
            get
            {
                if (Blocked)
                {
                    return "blocked: " + BlockReason;
                }
                if (Executed)
                {
                    return "submitted " + Submitted + " item stack(s) for disassembly.";
                }
                return "matched " + Matched + " item stack(s) for disassembly.";
            }
        }

        public string ToLogText()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Disassemble " + (Executed ? "run" : "preview"));
            builder.AppendLine("Rules loaded: " + RulesLoaded);
            builder.AppendLine("Items scanned: " + ItemsScanned);
            builder.AppendLine("Matched: " + Matched);
            builder.AppendLine("Submitted: " + Submitted);
            builder.AppendLine("Interrupted: " + Interrupted);
            builder.AppendLine("Estimated item bits: " + (string.IsNullOrEmpty(EstimatedBits) ? "<none>" : EstimatedBits));
            builder.AppendLine("Candidates with item mod bits/profile: " + CandidatesWithModBits);
            if (Blocked)
            {
                builder.AppendLine("Blocked: " + BlockReason);
            }

            if (Candidates.Count > 0)
            {
                builder.AppendLine("Candidates:");
                for (int i = 0; i < Candidates.Count; i++)
                {
                    AutopilotDisassembleCandidate candidate = Candidates[i];
                    builder.AppendLine("- " + AutopilotItemFacts.Describe(candidate.Item) + " via " + candidate.Rule.Id + " (" + candidate.Reason + "; " + candidate.YieldSummary + ")");
                }
            }

            if (Skips.Count > 0)
            {
                builder.AppendLine("Skipped samples:");
                for (int i = 0; i < Skips.Count; i++)
                {
                    builder.AppendLine("- " + Skips[i]);
                }
            }

            return builder.ToString();
        }
    }

    internal static class AutopilotDisassemble
    {
        public static AutopilotDisassembleReport Preview(GameObject actor)
        {
            return BuildReport(
                AutopilotSafetyContext.Capture(
                    actor,
                    AutopilotFeature.GameplayCommand,
                    execute: false));
        }

        public static AutopilotDisassembleReport Run(GameObject actor)
        {
            return BuildReport(
                AutopilotSafetyContext.Capture(
                    actor,
                    AutopilotFeature.GameplayCommand,
                    execute: true));
        }

        private static AutopilotDisassembleReport BuildReport(AutopilotSafetyContext context)
        {
            bool execute = context != null && context.Execute;
            GameObject actor = context == null ? null : context.Actor;
            AutopilotDisassembleReport report = new AutopilotDisassembleReport
            {
                Executed = execute
            };

            if (context == null)
            {
                report.Blocked = true;
                report.BlockReason = "missing safety context";
                return report;
            }

            if (context.Blocked)
            {
                report.Blocked = true;
                report.BlockReason = context.BlockReason;
                return report;
            }

            AutopilotAutomationSettingsFile validatedSettings = context.Settings;

            AutopilotLoadedRuleFile loadedRules;
            string rulesError;
            if (!AutopilotRuleLoader.TryLoadFile(AutopilotPaths.DisassembleRulesFile, out loadedRules, out rulesError))
            {
                report.Blocked = true;
                report.BlockReason = "disassemble rules safe-paused: " + rulesError;
                return report;
            }
            List<AutopilotItemRule> rules = loadedRules.GetRules("disassemble", false);
            AutopilotAutomationSettings.AppendDisassembleRules(rules, validatedSettings.Disassemble);
            report.RulesLoaded = rules.Count;
            if (rules.Count == 0)
            {
                report.Blocked = true;
                report.BlockReason = "no enabled disassemble rules";
                return report;
            }

            List<GameObject> items = actor.GetInventoryDirectAndEquipment();
            report.ItemsScanned = items.Count;
            AutopilotDisassembleAutomationSettings settings = validatedSettings.Disassemble;

            for (int i = 0; i < items.Count; i++)
            {
                GameObject item = items[i];
                string skipReason;
                if (!IsSafeDisassembleCandidate(actor, item, settings, out skipReason))
                {
                    AddSkip(report, item, skipReason);
                    continue;
                }

                AutopilotItemRule matchedRule;
                string matchReason;
                if (!TryMatch(item, rules, out matchedRule, out matchReason))
                {
                    continue;
                }

                report.Matched++;
                AutopilotDisassembleCandidate candidate = BuildCandidate(item, matchedRule, matchReason);
                report.Candidates.Add(candidate);
                if (!string.IsNullOrEmpty(candidate.ModProfile))
                {
                    report.CandidatesWithModBits++;
                }
            }

            report.EstimatedBits = SummarizeEstimatedBits(report.Candidates);

            if (!execute)
            {
                return report;
            }

            if (report.Candidates.Count == 0)
            {
                return report;
            }

            for (int i = 0; i < report.Candidates.Count; i++)
            {
                if (!GameObject.Validate(actor) || !actor.IsPlayer())
                {
                    report.Interrupted = true;
                    report.Blocked = true;
                    report.BlockReason = "interrupted before item " + (i + 1) + ": actor is no longer a valid player";
                    break;
                }

                GameObject item = report.Candidates[i].Item;
                string revalidationReason;
                if (!IsSafeDisassembleCandidate(actor, item, settings, out revalidationReason))
                {
                    AddSkip(report, item, "stale before disassembly: " + revalidationReason);
                    continue;
                }
                AutopilotItemRule liveRule;
                string liveMatchReason;
                if (!TryMatch(item, rules, out liveRule, out liveMatchReason))
                {
                    AddSkip(report, item, "no longer matches the immutable rule snapshot");
                    continue;
                }
                try
                {
                    if (InventoryActionEvent.Check(item, actor, item, "DisassembleAll", Auto: true, Silent: true))
                    {
                        report.Submitted++;
                    }
                    else
                    {
                        AddSkip(report, item, "InventoryActionEvent rejected DisassembleAll");
                    }
                }
                catch (Exception exception)
                {
                    AddSkip(report, item, "exception while submitting disassembly: " + exception.Message);
                    AutopilotLog.Error("Failed to submit item for disassembly: " + AutopilotItemFacts.Describe(item), exception);
                }
            }

            if (report.Submitted > 0)
            {
                MessageQueue.AddPlayerMessage("Qud Autopilot submitted " + report.Submitted + " item stack(s) for disassembly.");
            }

            return report;
        }

        private static bool TryMatch(GameObject item, List<AutopilotItemRule> rules, out AutopilotItemRule matchedRule, out string reason)
        {
            for (int i = 0; i < rules.Count; i++)
            {
                if (rules[i].Matches(item, out reason))
                {
                    matchedRule = rules[i];
                    return true;
                }
            }

            matchedRule = null;
            reason = "no rule matched";
            return false;
        }

        private static AutopilotDisassembleCandidate BuildCandidate(GameObject item, AutopilotItemRule matchedRule, string matchReason)
        {
            return new AutopilotDisassembleCandidate
            {
                Item = item,
                Rule = matchedRule,
                Reason = matchReason,
                ItemBits = AutopilotItemFacts.GetTinkerBits(item),
                BlueprintBitCost = GetBlueprintBitCost(item),
                ModProfile = GetModProfile(item)
            };
        }

        private static string GetBlueprintBitCost(GameObject item)
        {
            if (item == null)
            {
                return string.Empty;
            }

            try
            {
                return TinkerItem.GetBitCostFor(item.Blueprint) ?? string.Empty;
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Could not estimate disassembly bit cost for " + item.Blueprint + ": " + exception.Message);
                return string.Empty;
            }
        }

        private static string GetModProfile(GameObject item)
        {
            if (item == null)
            {
                return string.Empty;
            }

            try
            {
                return Tinkering_Disassemble.ModProfile(item) ?? string.Empty;
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Could not read disassembly mod profile for " + item.Blueprint + ": " + exception.Message);
                return string.Empty;
            }
        }

        private static string SummarizeEstimatedBits(List<AutopilotDisassembleCandidate> candidates)
        {
            Dictionary<char, int> counts = new Dictionary<char, int>();
            for (int i = 0; i < candidates.Count; i++)
            {
                AddBits(counts, candidates[i].ItemBits, candidates[i].Item == null ? 1 : Math.Max(1, candidates[i].Item.Count));
            }

            if (counts.Count == 0)
            {
                return string.Empty;
            }

            List<char> keys = new List<char>(counts.Keys);
            keys.Sort();
            StringBuilder builder = new StringBuilder();
            for (int i = 0; i < keys.Count; i++)
            {
                if (i > 0)
                {
                    builder.Append(' ');
                }
                char key = keys[i];
                builder.Append(counts[key]);
                builder.Append(key);
            }
            return builder.ToString();
        }

        private static void AddBits(Dictionary<char, int> counts, string bits, int stackCount)
        {
            if (string.IsNullOrEmpty(bits))
            {
                return;
            }

            for (int i = 0; i < bits.Length; i++)
            {
                char bit = bits[i];
                if (char.IsWhiteSpace(bit) || bit == ',' || char.IsDigit(bit))
                {
                    continue;
                }

                int amount = 1;
                int start = i;
                while (i + 1 < bits.Length && char.IsDigit(bits[i + 1]))
                {
                    i++;
                }

                if (i > start)
                {
                    int parsed;
                    if (int.TryParse(bits.Substring(start + 1, i - start), out parsed))
                    {
                        amount = parsed;
                    }
                }

                int previous;
                counts.TryGetValue(bit, out previous);
                counts[bit] = previous + amount * stackCount;
            }
        }

        private static bool IsSafeDisassembleCandidate(GameObject actor, GameObject item, AutopilotDisassembleAutomationSettings settings, out string reason)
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
            if (!item.IsReal)
            {
                reason = "not real";
                return false;
            }
            if (item.Equipped != null)
            {
                reason = "equipped";
                return false;
            }
            if (item.Implantee != null)
            {
                reason = "implanted";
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
            if (!item.Owner.IsNullOrEmpty())
            {
                reason = "has owner";
                return false;
            }
            if (!item.Understood())
            {
                reason = "not understood";
                return false;
            }
            if (item.HasPart<LiquidVolume>() && item.GetPart<LiquidVolume>().Volume > 0)
            {
                reason = "contains liquid";
                return false;
            }
            if (settings != null && !settings.DisassemblePlayerCrafted)
            {
                string craftedReason;
                if (AutopilotItemFacts.IsLikelyPlayerCrafted(item, actor, out craftedReason))
                {
                    reason = "player-crafted item (" + craftedReason + ")";
                    return false;
                }
            }

            TinkerItem tinkerItem;
            if (!item.TryGetPart<TinkerItem>(out tinkerItem))
            {
                reason = "no TinkerItem part";
                return false;
            }
            if (settings != null && settings.MaxHighestBitTier >= 0)
            {
                int highestBitTier = AutopilotItemFacts.GetHighestBitTier(item);
                if (highestBitTier > settings.MaxHighestBitTier)
                {
                    reason = "highest bit tier " + highestBitTier + " above maximum " + settings.MaxHighestBitTier;
                    return false;
                }
            }
            if (!tinkerItem.CanBeDisassembled(actor))
            {
                reason = "TinkerItem refused disassembly";
                return false;
            }
            if (!Tinkering_Disassemble.CanBeConsideredScrap(item))
            {
                reason = "not eligible as scrap";
                return false;
            }
            if (TinkerItem.ConfirmBeforeDisassembling(item))
            {
                reason = "requires confirmation";
                return false;
            }

            return true;
        }

        private static void AddSkip(AutopilotDisassembleReport report, GameObject item, string reason)
        {
            if (report.Skips.Count >= 60)
            {
                return;
            }

            string label = item == null ? "<null>" : AutopilotItemFacts.Describe(item);
            report.Skips.Add(label + ": " + reason);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Text;
using HarmonyLib;
using XRL;
using XRL.Messages;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Parts;
using XRL.World.Parts.Skill;
using XRL.World.Tinkering;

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
        private static readonly AutopilotItemRule StandardScrapRule = new AutopilotItemRule
        {
            Id = "standard_scrap"
        };

        private static readonly AutopilotItemRule BlueprintAllowlistRule = new AutopilotItemRule
        {
            Id = "exact_blueprint_allowlist"
        };

        private static readonly AutopilotItemRule VanillaTreatAsScrapRule = new AutopilotItemRule
        {
            Id = "vanilla_treat_as_scrap"
        };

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

            List<GameObject> items = actor.GetInventoryDirectAndEquipment();
            report.ItemsScanned = items.Count;
            AutopilotDisassembleAutomationSettings settings = validatedSettings.Disassemble;
            report.RulesLoaded = 2 + CountExactBlueprints(settings);

            for (int i = 0; i < items.Count; i++)
            {
                GameObject item = items[i];
                AutopilotItemRule matchedRule;
                string matchReason;
                if (!TrySelectWithCompatibility(actor, item, settings, out matchedRule, out matchReason))
                {
                    AddSkip(report, item, matchReason);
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
                if (!GameObject.Validate(item) || !ReferenceEquals(item.InInventory, actor))
                {
                    AddSkip(report, item, "stale before disassembly: item is no longer carried directly in inventory");
                    continue;
                }
                AutopilotItemRule liveRule;
                string liveMatchReason;
                if (!TrySelectWithCompatibility(actor, item, settings, out liveRule, out liveMatchReason))
                {
                    AddSkip(report, item, "stale before disassembly: " + liveMatchReason);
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

        /// <summary>
        /// Applies the complete Qud Autopilot automatic-disassembly policy.
        /// Standard Scrap-tagged objects and the live vanilla Treat as Scrap
        /// toggle need no Qud Autopilot configuration. Every other object must
        /// match its exact runtime Blueprint in the simple external allowlist.
        /// Legacy advanced rules and bits/tier filters do not participate.
        /// </summary>
        internal static bool TrySelect(
            GameObject actor,
            GameObject item,
            AutopilotDisassembleAutomationSettings settings,
            out AutopilotItemRule matchedRule,
            out string reason)
        {
            matchedRule = null;
            if (!IsSafeDisassembleCandidate(actor, item, out reason))
            {
                return false;
            }

            if (TinkeringHelpers.ConsiderStandardScrap(item))
            {
                matchedRule = StandardScrapRule;
                reason = "standard Scrap tag/property";
                return true;
            }

            if (AutopilotVanillaScrap.IsTreatAsScrap(item))
            {
                matchedRule = VanillaTreatAsScrapRule;
                reason = "live vanilla Treat as Scrap";
                return true;
            }

            string blueprint = item.Blueprint;
            if (IsExactBlueprintAllowed(settings, blueprint))
            {
                matchedRule = BlueprintAllowlistRule;
                reason = "exact blueprint allowlist: " + blueprint;
                return true;
            }

            reason = string.IsNullOrEmpty(blueprint)
                ? "missing blueprint"
                : "not standard scrap, not Treat as Scrap, and blueprint is not allowlisted";
            return false;
        }

        /// <summary>
        /// Runtime entry used by the vanilla ConsiderScrap Harmony boundary. It only
        /// answers whether an item vanilla would not consider is on the exact-blueprint
        /// allowlist and passes every hard protection; standard Scrap and Treat as Scrap
        /// stay vanilla's decision. A missing/invalid settings generation never matches.
        /// </summary>
        internal static bool IsRuntimeAllowlistAddition(GameObject item, out string reason)
        {
            reason = string.Empty;
            AutopilotAutomationSettingsFile settingsFile;
            if (item == null
                || !AutopilotAutomationSettings.TryGetCachedValidated(out settingsFile)
                || settingsFile == null
                || !IsExactBlueprintAllowed(settingsFile.Disassemble, item.Blueprint))
            {
                return false;
            }

            return IsSafeDisassembleCandidate(The.Player, item, out reason);
        }

        /// <summary>
        /// Interactive/report consumers also pass through the fully patched
        /// ConsiderScrap method after the local snapshot accepts an item. This
        /// lets another mod's postfix narrow Qud Autopilot (for example,
        /// Sundries' decoration protection) without allowing it to widen the
        /// standard-Scrap/exact-blueprint policy. The Harmony prefix itself uses
        /// TrySelect, not this method, so the compatibility probe cannot recurse.
        /// </summary>
        internal static bool TrySelectWithCompatibility(
            GameObject actor,
            GameObject item,
            AutopilotDisassembleAutomationSettings settings,
            out AutopilotItemRule matchedRule,
            out string reason)
        {
            if (!TrySelect(actor, item, settings, out matchedRule, out reason))
            {
                return false;
            }

            try
            {
                if (!Tinkering_Disassemble.ConsiderScrap(item))
                {
                    matchedRule = null;
                    reason = "blocked by the live vanilla/other-mod ConsiderScrap policy";
                    return false;
                }
            }
            catch (Exception exception)
            {
                matchedRule = null;
                reason = "live ConsiderScrap compatibility check failed: " + exception.Message;
                return false;
            }
            return true;
        }

        private static bool IsExactBlueprintAllowed(
            AutopilotDisassembleAutomationSettings settings,
            string blueprint)
        {
            if (settings == null
                || settings.Whitelist == null
                || settings.Whitelist.Blueprint == null
                || string.IsNullOrEmpty(blueprint))
            {
                return false;
            }

            List<string> allowlist = settings.Whitelist.Blueprint;
            for (int i = 0; i < allowlist.Count; i++)
            {
                if (string.Equals(allowlist[i], blueprint, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        internal static int CountExactBlueprints(AutopilotDisassembleAutomationSettings settings)
        {
            if (settings == null
                || settings.Whitelist == null
                || settings.Whitelist.Blueprint == null)
            {
                return 0;
            }

            int count = 0;
            HashSet<string> unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> allowlist = settings.Whitelist.Blueprint;
            for (int i = 0; i < allowlist.Count; i++)
            {
                if (!string.IsNullOrWhiteSpace(allowlist[i]) && unique.Add(allowlist[i]))
                {
                    count++;
                }
            }
            return count;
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

        internal static bool IsSafeDisassembleCandidate(GameObject actor, GameObject item, out string reason)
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
            if (item.HasTagOrProperty("QuestItem"))
            {
                reason = "quest item";
                return false;
            }
            if (item.IsSpecialItem())
            {
                reason = "special or quest item";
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
            string craftedReason;
            if (AutopilotItemFacts.IsLikelyPlayerCrafted(item, actor, out craftedReason))
            {
                reason = "player-crafted item (" + craftedReason + ")";
                return false;
            }

            try
            {
                IList<GameObject> contents = item.GetContents();
                if (contents != null && contents.Count > 0)
                {
                    reason = "contains an item, ammunition, or socketed payload";
                    return false;
                }
            }
            catch (Exception exception)
            {
                reason = "could not verify contained payloads: " + exception.Message;
                return false;
            }

            TinkerItem tinkerItem;
            if (!item.TryGetPart<TinkerItem>(out tinkerItem))
            {
                reason = "no TinkerItem part";
                return false;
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

    /// <summary>
    /// Keep the original TookEvent/Autoexplore/WantToDisassemble action chain and
    /// only widen vanilla's membership decision: an item on the exact-blueprint
    /// allowlist that passes every hard protection is accepted; everything else,
    /// including standard Scrap and live Treat as Scrap, is left to vanilla. With
    /// an empty allowlist the game behaves exactly as without the mod.
    /// Options.AutoDisassembleScrap remains the sole master switch because vanilla
    /// WantToDisassemble owns that check.
    /// </summary>
    [HarmonyPatch(typeof(Tinkering_Disassemble), nameof(Tinkering_Disassemble.ConsiderScrap))]
    public static class AutopilotDisassembleConsiderScrapPatch
    {
        public static bool Prefix(GameObject obj, ref bool __result)
        {
            if (!AutopilotOption.IsEnabled || !AutopilotOption.IsDisassembleModule)
            {
                return true;
            }

            try
            {
                string reason;
                if (AutopilotDisassemble.IsRuntimeAllowlistAddition(obj, out reason))
                {
                    __result = true;
                    return false;
                }
            }
            catch (Exception exception)
            {
                AutopilotLog.Error("Automatic disassembly allowlist check failed; vanilla decides", exception);
            }
            return true;
        }
    }
}

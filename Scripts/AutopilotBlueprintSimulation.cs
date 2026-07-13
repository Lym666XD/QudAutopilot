using System;
using System.Collections.Generic;
using System.Text;
using XRL.Messages;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;
using XRL.World.Parts.Skill;

namespace QudAutopilot
{
    internal enum AutopilotSimulationMode
    {
        Pickup,
        Disassemble,
        Buy,
        Sell
    }

    internal sealed class AutopilotBlueprintSimulationEntry
    {
        public string Action;
        public string Blueprint;
        public string DisplayName;
        public int Tier;
        public string Bits;
        public int HighestBitTier;
        public int Weight;
        public double Value;
        public string RuleId;
        public string Reason;
        public string Caveat;
    }

    internal sealed class AutopilotBlueprintSimulationReport
    {
        public AutopilotSimulationMode Mode;
        public bool Blocked;
        public string BlockReason;
        public int RulesLoaded;
        public int BlueprintsScanned;
        public int SamplesCreated;
        public int SampleFailures;
        public int Matches;
        public readonly List<AutopilotBlueprintSimulationEntry> Entries = new List<AutopilotBlueprintSimulationEntry>();
        public readonly List<string> Skips = new List<string>();

        public string Summary
        {
            get
            {
                if (Blocked)
                {
                    return "blocked: " + BlockReason;
                }
                return "matched " + Matches + " blueprint(s) for " + Mode.ToString().ToLowerInvariant() + ".";
            }
        }
    }

    internal static class AutopilotBlueprintSimulation
    {
        public static void Show(GameObject actor, AutopilotSimulationMode mode)
        {
            AutopilotBlueprintSimulationReport report = Build(actor, mode);
            string text = BuildText(report);
            AutopilotLog.Info(text);
            AutopilotReportPopup.Show("Qud Autopilot: Blueprint Simulation", text);
            MessageQueue.AddPlayerMessage("Qud Autopilot blueprint simulation: " + report.Summary + " Details in popup/log.");
        }

        private static AutopilotBlueprintSimulationReport Build(GameObject actor, AutopilotSimulationMode mode)
        {
            AutopilotBlueprintSimulationReport report = new AutopilotBlueprintSimulationReport
            {
                Mode = mode
            };

            AutopilotAutomationSettingsFile settings;
            string settingsError;
            if (!AutopilotAutomationSettings.TryGetValidated(out settings, out settingsError))
            {
                report.Blocked = true;
                report.BlockReason = "automation settings invalid: " + settingsError;
                return report;
            }

            List<AutopilotItemRule> rules = LoadRules(mode, settings);
            report.RulesLoaded = mode == AutopilotSimulationMode.Disassemble
                ? 1 + AutopilotDisassemble.CountExactBlueprints(settings.Disassemble)
                : rules.Count;
            if (report.RulesLoaded == 0)
            {
                report.Blocked = true;
                report.BlockReason = "no enabled rules for " + ActionName(mode);
                return report;
            }

            try
            {
                List<GameObjectBlueprint> blueprints = GameObjectFactory.Factory.BlueprintList;
                report.BlueprintsScanned = blueprints == null ? 0 : blueprints.Count;
                if (blueprints == null || blueprints.Count == 0)
                {
                    report.Blocked = true;
                    report.BlockReason = "blueprint list unavailable";
                    return report;
                }

                for (int i = 0; i < blueprints.Count; i++)
                {
                    GameObjectBlueprint blueprint = blueprints[i];
                    if (!ShouldSample(blueprint))
                    {
                        continue;
                    }

                    GameObject sample = null;
                    try
                    {
                        sample = GameObjectFactory.Factory.CreateObject(blueprint.Name);
                        report.SamplesCreated++;
                        if (sample == null)
                        {
                            report.SampleFailures++;
                            AddSkip(report, blueprint.Name + ": sample creation returned null");
                            continue;
                        }

                        string eligibilityReason;
                        if (!LikelyEligible(sample, actor, mode, out eligibilityReason))
                        {
                            continue;
                        }

                        AutopilotItemRule matchedRule;
                        string matchReason;
                        bool matched = mode == AutopilotSimulationMode.Disassemble
                            ? AutopilotDisassemble.TrySelectWithCompatibility(
                                actor,
                                sample,
                                settings.Disassemble,
                                out matchedRule,
                                out matchReason)
                            : TryMatch(sample, rules, out matchedRule, out matchReason);
                        if (!matched)
                        {
                            continue;
                        }

                        report.Matches++;
                        report.Entries.Add(BuildEntry(sample, mode, matchedRule, matchReason, eligibilityReason));
                    }
                    catch (Exception exception)
                    {
                        report.SampleFailures++;
                        AddSkip(report, blueprint.Name + ": " + exception.Message);
                    }
                    finally
                    {
                        if (sample != null)
                        {
                            try
                            {
                                sample.Obliterate(null, false, null);
                            }
                            catch
                            {
                            }
                        }
                    }
                }
            }
            catch (Exception exception)
            {
                report.Blocked = true;
                report.BlockReason = exception.Message;
                AutopilotLog.Error("Blueprint simulation failed", exception);
            }

            report.Entries.Sort((a, b) =>
            {
                int action = string.Compare(a.Action, b.Action, StringComparison.OrdinalIgnoreCase);
                if (action != 0)
                {
                    return action;
                }
                int tier = a.Tier.CompareTo(b.Tier);
                if (tier != 0)
                {
                    return tier;
                }
                return string.Compare(a.Blueprint, b.Blueprint, StringComparison.OrdinalIgnoreCase);
            });
            return report;
        }

        private static List<AutopilotItemRule> LoadRules(
            AutopilotSimulationMode mode,
            AutopilotAutomationSettingsFile settings)
        {
            List<AutopilotItemRule> rules;
            switch (mode)
            {
                case AutopilotSimulationMode.Disassemble:
                    // The disassembly catalog uses the same standard-Scrap plus
                    // exact-blueprint selector as preview, manual run, and the
                    // vanilla automatic action chain. Legacy advanced JSON
                    // disassembly rules deliberately do not participate.
                    return new List<AutopilotItemRule>();
                case AutopilotSimulationMode.Buy:
                    rules = AutopilotRuleLoader.LoadRules(AutopilotPaths.BuyRulesFile, "buy");
                    AutopilotAutomationSettings.AppendBuyRules(rules, settings.Trade);
                    return rules;
                case AutopilotSimulationMode.Sell:
                    rules = AutopilotRuleLoader.LoadRules(AutopilotPaths.SellRulesFile, "sell");
                    AutopilotAutomationSettings.AppendSellRules(rules, settings.Trade);
                    return rules;
                default:
                    rules = AutopilotRuleLoader.LoadRules(AutopilotPaths.AutogetRulesFile, "pickup");
                    AutopilotAutomationSettings.AppendPickupRules(rules, settings.Pickup);
                    return rules;
            }
        }

        private static bool ShouldSample(GameObjectBlueprint blueprint)
        {
            if (blueprint == null || string.IsNullOrEmpty(blueprint.Name))
            {
                return false;
            }

            try
            {
                if (blueprint.IsBaseBlueprint())
                {
                    return false;
                }
            }
            catch
            {
            }

            return true;
        }

        private static bool LikelyEligible(GameObject sample, GameObject actor, AutopilotSimulationMode mode, out string reason)
        {
            reason = string.Empty;
            if (sample == null)
            {
                reason = "no sample";
                return false;
            }
            if (!sample.IsReal)
            {
                reason = "not real";
                return false;
            }
            if (sample.IsCreature)
            {
                reason = "creature";
                return false;
            }

            switch (mode)
            {
                case AutopilotSimulationMode.Pickup:
                    if (!sample.IsTakeable())
                    {
                        reason = "not takeable";
                        return false;
                    }
                    reason = "blueprint-only pickup match; map ownership/container/dropped checks happen at runtime";
                    return true;

                case AutopilotSimulationMode.Disassemble:
                    if (!sample.HasPart<TinkerItem>())
                    {
                        reason = "no TinkerItem part";
                        return false;
                    }
                    try
                    {
                        TinkerItem tinker = sample.GetPart<TinkerItem>();
                        if (actor != null && tinker != null && !tinker.CanBeDisassembled(actor))
                        {
                            reason = "TinkerItem refused disassembly";
                            return false;
                        }
                    }
                    catch
                    {
                    }
                    try
                    {
                        if (!Tinkering_Disassemble.CanBeConsideredScrap(sample))
                        {
                            reason = "not scrap-eligible";
                            return false;
                        }
                    }
                    catch
                    {
                    }
                    reason = "catalog sample passed the current standard-Scrap/exact-blueprint policy; direct-inventory state is checked by live preview/run";
                    return true;

                case AutopilotSimulationMode.Sell:
                    if (AutopilotItemFacts.IsBookOrDataDisk(sample))
                    {
                        reason = "book or data disk";
                        return false;
                    }
                    if (sample.LiquidVolume != null && sample.LiquidVolume.Volume > 0)
                    {
                        reason = "non-empty liquid container";
                        return false;
                    }
                    reason = "blueprint-only sell match; equipment, ownership, quest, and active trade checks happen at runtime";
                    return true;

                case AutopilotSimulationMode.Buy:
                    reason = "blueprint-only buy match; actual merchant stock, price, identification, and final trade value happen at runtime";
                    return true;
            }

            return true;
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

        private static AutopilotBlueprintSimulationEntry BuildEntry(GameObject sample, AutopilotSimulationMode mode, AutopilotItemRule rule, string matchReason, string caveat)
        {
            string bits = AutopilotItemFacts.GetTinkerBits(sample);
            return new AutopilotBlueprintSimulationEntry
            {
                Action = ActionName(mode),
                Blueprint = sample.Blueprint,
                DisplayName = AutopilotItemFacts.GetCleanDisplayName(sample),
                Tier = sample.GetTechTier(),
                Bits = bits,
                HighestBitTier = AutopilotItemFacts.GetHighestBitTier(bits),
                Weight = sample.Weight,
                Value = sample.Value,
                RuleId = rule == null ? string.Empty : rule.Id,
                Reason = matchReason,
                Caveat = caveat
            };
        }

        private static string BuildText(AutopilotBlueprintSimulationReport report)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Blueprint rule simulation");
            builder.AppendLine("Action: " + ActionName(report.Mode));
            builder.AppendLine("Rules loaded: " + report.RulesLoaded);
            builder.AppendLine("Blueprints scanned: " + report.BlueprintsScanned);
            builder.AppendLine("Samples created: " + report.SamplesCreated);
            builder.AppendLine("Sample failures: " + report.SampleFailures);
            builder.AppendLine("Matches: " + report.Matches);
            builder.AppendLine("Mode: read-only; samples are destroyed immediately and no save object/part/effect is created.");
            builder.AppendLine("Caveat: this is a blueprint catalog simulation, not a current-zone/current-trade preview.");
            if (report.Blocked)
            {
                builder.AppendLine("Blocked: " + report.BlockReason);
                return builder.ToString();
            }

            if (report.Entries.Count > 0)
            {
                builder.AppendLine();
                builder.AppendLine("Matched blueprints:");
                int limit = Math.Min(report.Entries.Count, 200);
                for (int i = 0; i < limit; i++)
                {
                    AutopilotBlueprintSimulationEntry entry = report.Entries[i];
                    builder.Append(i + 1);
                    builder.Append(". ");
                    builder.Append(entry.Blueprint);
                    builder.Append(" | ");
                    builder.Append(entry.DisplayName);
                    builder.Append(" | tier ");
                    builder.Append(entry.Tier);
                    builder.Append(" | bits ");
                    builder.Append(string.IsNullOrEmpty(entry.Bits) ? "-" : entry.Bits);
                    builder.Append(" | highest ");
                    builder.Append(entry.HighestBitTier);
                    builder.Append(" | w");
                    builder.Append(entry.Weight);
                    builder.Append(" v");
                    builder.Append(entry.Value.ToString("0.###"));
                    builder.Append(" | ");
                    builder.Append(entry.RuleId);
                    builder.Append(" | ");
                    builder.Append(entry.Caveat);
                    builder.AppendLine();
                }
                if (report.Entries.Count > limit)
                {
                    builder.AppendLine("- <" + (report.Entries.Count - limit) + " more matched blueprint(s) omitted from popup/log>");
                }
            }

            if (report.Skips.Count > 0)
            {
                builder.AppendLine();
                builder.AppendLine("Sample failures/skips:");
                for (int i = 0; i < report.Skips.Count; i++)
                {
                    builder.AppendLine("- " + report.Skips[i]);
                }
            }

            return builder.ToString();
        }

        private static string ActionName(AutopilotSimulationMode mode)
        {
            switch (mode)
            {
                case AutopilotSimulationMode.Disassemble:
                    return "disassemble";
                case AutopilotSimulationMode.Buy:
                    return "buy";
                case AutopilotSimulationMode.Sell:
                    return "sell";
                default:
                    return "pickup";
            }
        }

        private static void AddSkip(AutopilotBlueprintSimulationReport report, string line)
        {
            if (report.Skips.Count >= 80 || string.IsNullOrEmpty(line))
            {
                return;
            }
            report.Skips.Add(line);
        }
    }
}

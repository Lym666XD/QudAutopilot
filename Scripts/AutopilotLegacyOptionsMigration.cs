using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using XRL.UI;

namespace QudAutopilot
{
    internal static class AutopilotLegacyOptionsMigration
    {
        private static readonly AutopilotReadinessFileCache CompletionReadiness =
            new AutopilotReadinessFileCache();
        private static readonly Func<string> ResolveCompletionReportPath =
            () => AutopilotPaths.LegacyOptionsMigrationFile;
        private static readonly Func<string, bool> ValidateCompletionReport =
            IsValidCompletionReportContent;

        private static readonly string[] LegacyIds =
        {
            AutopilotOption.RuleEditorModule,
            AutopilotOption.DisassembleModule,
            AutopilotOption.PickupModule,
            AutopilotOption.ZonePickupModule,
            AutopilotOption.ReloadModule,
            AutopilotOption.ChargeModule,
            AutopilotOption.UnloadModule,
            AutopilotOption.SellModule,
            AutopilotOption.BuyModule,
            AutopilotOption.ZoneTradeModule,
            AutopilotOption.StructuredPreviewModule,
            AutopilotOption.InventoryAdvisorModule,
            AutopilotOption.SafeStackModule,
            AutopilotOption.LiquidsModule,
            AutopilotOption.BlueprintPanelModule,
            AutopilotOption.PsychometryModule,
            AutopilotOption.ImportantTargetsModule,
            AutopilotOption.LocationNotesModule,
            AutopilotOption.TestMatrixModule,
            AutopilotOption.ReactiveReload,
            AutopilotOption.AutoDisassembleAfterPickup,
            AutopilotOption.ChargeLowThresholdOption,
            AutopilotOption.ChargeMinGainOption,
            AutopilotOption.HookAutoget,
            AutopilotOption.CopperWireMode,
            AutopilotOption.CopperWireMinLength,
            AutopilotOption.NormalizeScrapToggleKeys,
            AutopilotOption.DisplayMarkers,
            AutopilotOption.BookMarkers,
            AutopilotOption.DataDiskMarkers,
            AutopilotOption.LiquidContainerMarkers,
            AutopilotOption.LowCellMarkers,
            AutopilotOption.ImportantTargetMarkers,
            AutopilotOption.LocalXmlItemAction,
            AutopilotOption.CookingIngredientHints,
            AutopilotOption.ImportantTargetJournalNotes,
            AutopilotOption.LocationNotes,
            AutopilotOption.LocationNoteRegional,
            AutopilotOption.AutoDigging,
            AutopilotOption.AutoexploreIgnoreDistantHostiles,
            AutopilotOption.AutoexploreIgnoreDistantHostileRangeOption,
            AutopilotOption.AutoexploreStopReasonMessages,
            AutopilotOption.AutoexplorePrep,
            AutopilotOption.AutoexplorePrepReload,
            AutopilotOption.AutoexplorePrepPickup,
            AutopilotOption.AutoexplorePrepInventoryHint,
            AutopilotOption.ProtectedStorage,
            AutopilotOption.AutoRecordProtectedStorage,
            AutopilotOption.ProtectedStorageRadiusOption
        };

        public static void RunOnce()
        {
            if (!AutopilotFeatureGate.OptionsReady
                || HasValidCompletionReport())
            {
                return;
            }

            JArray captureErrors;
            Dictionary<string, string> explicitValues = CaptureExplicitValues(out captureErrors);
            if (captureErrors.Count > 0)
            {
                AutopilotLog.Warn(
                    "Legacy option migration is incomplete and will be retried; option capture errors: "
                    + captureErrors.ToString(Formatting.None));
                return;
            }
            AutopilotAutomationSettingsFile settings;
            string settingsError;
            if (!AutopilotAutomationSettings.TryCreateEditableCopy(out settings, out settingsError))
            {
                AutopilotLog.Warn("Legacy option migration safe-paused: " + settingsError);
                return;
            }

            JArray mapped = new JArray();
            JArray retired = new JArray();
            bool changed = ApplySupportedValues(settings, explicitValues, mapped, retired);

            JObject captured = new JObject();
            foreach (KeyValuePair<string, string> pair in explicitValues)
            {
                captured[pair.Key] = pair.Value;
            }
            JObject report = new JObject
            {
                ["version"] = 1,
                ["migration"] = "legacy-options-v1",
                ["createdAtLocal"] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
                ["source"] = "Options.HasOptionValue only; fallback defaults were never migrated",
                ["explicitValues"] = captured,
                ["mapped"] = mapped,
                ["retiredOrUnmapped"] = retired,
                ["settingsChanged"] = false
            };

            if (HasInvalidMappedValue(mapped))
            {
                report["status"] = "incomplete-invalid-supported-value";
                report["wouldChangeIfValid"] = changed;
                AutopilotConfigRepository.WriteAllTextAtomic(
                    AutopilotPaths.LegacyOptionsMigrationIncompleteFile,
                    report.ToString(Formatting.Indented) + Environment.NewLine,
                    true);
                AutopilotLog.Warn(
                    "Legacy option migration is incomplete; invalid supported values were recorded without changing settings. "
                    + AutopilotPaths.LegacyOptionsMigrationIncompleteFile);
                return;
            }

            if (changed)
            {
                if (!AutopilotAutomationSettings.SaveMigrated(settings))
                {
                    AutopilotLog.Warn("Legacy option migration did not write settings and will be retried.");
                    return;
                }
            }
            report["status"] = "complete";
            report["settingsChanged"] = changed;
            AutopilotConfigRepository.WriteAllTextAtomic(
                AutopilotPaths.LegacyOptionsMigrationFile,
                report.ToString(Formatting.Indented) + Environment.NewLine,
                true);
            CompletionReadiness.Invalidate();
        }

        private static bool HasValidCompletionReport()
        {
            return CompletionReadiness.Read(
                ResolveCompletionReportPath,
                ValidateCompletionReport);
        }

        private static bool IsValidCompletionReportContent(string content)
        {
            try
            {
                JObject report = JObject.Parse(content);
                return report.Value<int?>("version") == 1
                    && string.Equals(report.Value<string>("migration"), "legacy-options-v1", StringComparison.Ordinal)
                    && string.Equals(report.Value<string>("status"), "complete", StringComparison.Ordinal);
            }
            catch
            {
                return false;
            }
        }

        public static bool IsReadyForOptionsSourcedBehavior()
        {
            return HasValidCompletionReport();
        }

        internal static void InvalidateReadinessCache()
        {
            CompletionReadiness.Invalidate();
        }

        private static Dictionary<string, string> CaptureExplicitValues(out JArray errors)
        {
            Dictionary<string, string> values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            errors = new JArray();
            for (int i = 0; i < LegacyIds.Length; i++)
            {
                string id = LegacyIds[i];
                try
                {
                    if (Options.HasOptionValue(id))
                    {
                        values[id] = Options.GetOption(id, string.Empty);
                    }
                }
                catch (Exception exception)
                {
                    errors.Add(new JObject
                    {
                        ["id"] = id,
                        ["error"] = exception.Message
                    });
                }
            }
            return values;
        }

        private static bool ApplySupportedValues(
            AutopilotAutomationSettingsFile settings,
            Dictionary<string, string> values,
            JArray mapped,
            JArray retired)
        {
            bool changed = false;
            // Only these three values were actually sourced from Options immediately before
            // settings v2. All other captured IDs were already external-settings fields,
            // phantom module switches, hard-coded values, or retired features; stale hidden
            // Options must never overwrite their authoritative external values.
            changed |= MapBool(values, AutopilotOption.HookAutoget, value => settings.Pickup.HookVanillaAutoget = value, mapped);
            changed |= MapBool(values, AutopilotOption.AutoDisassembleAfterPickup, value => settings.Disassemble.AutoDisassembleAfterPickup = value, mapped);
            changed |= MapBool(values, AutopilotOption.NormalizeScrapToggleKeys, value => settings.Disassemble.NormalizeScrapToggleKeys = value, mapped);

            foreach (KeyValuePair<string, string> pair in values)
            {
                if (!ContainsId(mapped, pair.Key))
                {
                    retired.Add(new JObject
                    {
                        ["id"] = pair.Key,
                        ["value"] = pair.Value,
                        ["reason"] = "not an Options-sourced behavior at the migration baseline, or a phantom/retired feature; recorded but not applied"
                    });
                }
            }
            return changed;
        }

        private static bool MapBool(
            Dictionary<string, string> values,
            string id,
            Action<bool> setter,
            JArray mapped)
        {
            string text;
            if (!values.TryGetValue(id, out text)) return false;
            bool value;
            if (string.Equals(text, "Yes", StringComparison.OrdinalIgnoreCase)
                || string.Equals(text, "true", StringComparison.OrdinalIgnoreCase))
            {
                value = true;
            }
            else if (string.Equals(text, "No", StringComparison.OrdinalIgnoreCase)
                || string.Equals(text, "false", StringComparison.OrdinalIgnoreCase))
            {
                value = false;
            }
            else
            {
                mapped.Add(new JObject
                {
                    ["id"] = id,
                    ["value"] = text,
                    ["status"] = "invalid; target setting was not changed"
                });
                return false;
            }
            setter(value);
            mapped.Add(new JObject { ["id"] = id, ["value"] = text });
            return true;
        }

        private static bool HasInvalidMappedValue(JArray mapped)
        {
            for (int i = 0; i < mapped.Count; i++)
            {
                JObject item = mapped[i] as JObject;
                if (item != null
                    && (item.Value<string>("status") ?? string.Empty)
                        .StartsWith("invalid", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        private static bool ContainsId(JArray mapped, string id)
        {
            for (int i = 0; i < mapped.Count; i++)
            {
                JObject entry = mapped[i] as JObject;
                if (entry != null && string.Equals(entry.Value<string>("id"), id, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }
    }
}

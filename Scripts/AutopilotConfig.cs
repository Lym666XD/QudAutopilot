using System;
using System.IO;
using System.Text;
using Newtonsoft.Json;

namespace QudAutopilot
{
    internal static class AutopilotConfig
    {
        public static int EnsureDefaultFiles(
            bool overwriteExisting,
            AutopilotConfigMigrationResult migration = null)
        {
            AutopilotPaths.EnsureDirectories();

            int written = 0;
            written += WriteIfAllowed(AutopilotPaths.AutogetRulesFile, BuildAutogetRules(), AutopilotConfigKind.Rule, overwriteExisting, migration);
            written += WriteIfAllowed(AutopilotPaths.DisassembleRulesFile, BuildDisassembleRules(), AutopilotConfigKind.Rule, overwriteExisting, migration);
            written += WriteIfAllowed(AutopilotPaths.SellRulesFile, BuildSellRules(), AutopilotConfigKind.Rule, overwriteExisting, migration);
            written += WriteIfAllowed(AutopilotPaths.BuyRulesFile, BuildBuyRules(), AutopilotConfigKind.Rule, overwriteExisting, migration);
            written += WriteIfAllowed(AutopilotPaths.UnloadRulesFile, BuildUnloadRules(), AutopilotConfigKind.Rule, overwriteExisting, migration);
            written += WriteIfAllowed(AutopilotPaths.ChargeRulesFile, BuildChargeRules(), AutopilotConfigKind.Rule, overwriteExisting, migration);
            written += WriteIfAllowed(AutopilotPaths.LiquidRulesFile, BuildLiquidRules(), AutopilotConfigKind.Liquids, overwriteExisting, migration);
            written += WriteIfAllowed(AutopilotPaths.AutomationSettingsFile, BuildAutomationSettings(), AutopilotConfigKind.AutomationSettings, overwriteExisting, migration);
            written += WriteIfAllowed(AutopilotPaths.ProfileFile, BuildProfile(), AutopilotConfigKind.Profile, overwriteExisting, migration);
            if (!string.IsNullOrEmpty(AutopilotPaths.ImportantTargetsFile))
            {
                written += WriteIfAllowed(AutopilotPaths.ImportantTargetsFile, BuildImportantTargets(), AutopilotConfigKind.State, overwriteExisting, migration);
            }
            written += WriteIfAllowed(AutopilotPaths.TestMatrixFile, BuildTestMatrix(), AutopilotConfigKind.State, overwriteExisting, migration);

            // combat.json is reserved and protected_storage.json is retired. Neither is created
            // or migrated into the active runtime tree.

            AutopilotLog.Info("Config check complete. Files written: " + written);
            return written;
        }

        public static int EnsureDefaultFile(string path, bool overwriteExisting = false)
        {
            if (PathEquals(path, AutopilotPaths.AutogetRulesFile))
                return WriteIfAllowed(path, BuildAutogetRules(), AutopilotConfigKind.Rule, overwriteExisting, null);
            if (PathEquals(path, AutopilotPaths.DisassembleRulesFile))
                return WriteIfAllowed(path, BuildDisassembleRules(), AutopilotConfigKind.Rule, overwriteExisting, null);
            if (PathEquals(path, AutopilotPaths.SellRulesFile))
                return WriteIfAllowed(path, BuildSellRules(), AutopilotConfigKind.Rule, overwriteExisting, null);
            if (PathEquals(path, AutopilotPaths.BuyRulesFile))
                return WriteIfAllowed(path, BuildBuyRules(), AutopilotConfigKind.Rule, overwriteExisting, null);
            if (PathEquals(path, AutopilotPaths.UnloadRulesFile))
                return WriteIfAllowed(path, BuildUnloadRules(), AutopilotConfigKind.Rule, overwriteExisting, null);
            if (PathEquals(path, AutopilotPaths.ChargeRulesFile))
                return WriteIfAllowed(path, BuildChargeRules(), AutopilotConfigKind.Rule, overwriteExisting, null);
            if (PathEquals(path, AutopilotPaths.LiquidRulesFile))
                return WriteIfAllowed(path, BuildLiquidRules(), AutopilotConfigKind.Liquids, overwriteExisting, null);
            if (PathEquals(path, AutopilotPaths.AutomationSettingsFile))
                return WriteIfAllowed(path, BuildAutomationSettings(), AutopilotConfigKind.AutomationSettings, overwriteExisting, null);
            if (PathEquals(path, AutopilotPaths.ProfileFile))
                return WriteIfAllowed(path, BuildProfile(), AutopilotConfigKind.Profile, overwriteExisting, null);
            throw new InvalidOperationException("No packaged default is registered for " + path);
        }

        private static bool PathEquals(string left, string right)
        {
            return !string.IsNullOrWhiteSpace(left)
                && !string.IsNullOrWhiteSpace(right)
                && Path.GetFullPath(left).Equals(
                    Path.GetFullPath(right),
                    StringComparison.OrdinalIgnoreCase);
        }

        public static string BuildSummary()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Config directory: " + AutopilotPaths.ConfigDirectory);
            builder.AppendLine("Rules directory: " + AutopilotPaths.RulesDirectory);
            builder.AppendLine("State directory: " + AutopilotPaths.StateDirectory);
            builder.AppendLine("Autoget rules: " + Exists(AutopilotPaths.AutogetRulesFile));
            builder.AppendLine("Disassemble rules: " + Exists(AutopilotPaths.DisassembleRulesFile));
            builder.AppendLine("Sell rules: " + Exists(AutopilotPaths.SellRulesFile));
            builder.AppendLine("Buy rules: " + Exists(AutopilotPaths.BuyRulesFile));
            builder.AppendLine("Unload rules: " + Exists(AutopilotPaths.UnloadRulesFile));
            builder.AppendLine("Charge rules: " + Exists(AutopilotPaths.ChargeRulesFile));
            builder.AppendLine("Liquid rules: " + Exists(AutopilotPaths.LiquidRulesFile));
            builder.AppendLine("Automation settings: " + Exists(AutopilotPaths.AutomationSettingsFile));
            builder.AppendLine("Profile: " + Exists(AutopilotPaths.ProfileFile));
            builder.AppendLine("Important targets: " + Exists(AutopilotPaths.ImportantTargetsFile));
            builder.AppendLine("Test matrix: " + Exists(AutopilotPaths.TestMatrixFile));
            builder.AppendLine("Retired combat/protected-storage files: inactive (legacy copies are backup-only)");
            return builder.ToString();
        }

        private static string Exists(string path)
        {
            if (string.IsNullOrEmpty(path))
            {
                return "unavailable (no current GameID)";
            }
            return File.Exists(path) ? "present" : "missing";
        }

        private static int WriteIfNeeded(
            string path,
            string content,
            AutopilotConfigKind kind,
            bool overwriteExisting)
        {
            bool written;
            string error;
            if (!AutopilotConfigRepository.TryWriteValidatedJson(
                path,
                content,
                kind,
                overwriteExisting,
                out written,
                out error))
            {
                throw new InvalidOperationException(error);
            }
            return written ? 1 : 0;
        }

        private static int WriteIfAllowed(
            string path,
            string content,
            AutopilotConfigKind kind,
            bool overwriteExisting,
            AutopilotConfigMigrationResult migration)
        {
            bool allowed = migration == null
                ? AutopilotConfigMigration.CanInitializeDefault(path)
                : migration.CanInitializeDefault(path);
            if (!allowed)
            {
                AutopilotLog.Warn(
                    "Default initialization skipped only for migration-withheld file: " + path);
                return 0;
            }

            try
            {
                return WriteIfNeeded(path, content, kind, overwriteExisting);
            }
            catch (Exception exception)
            {
                AutopilotLog.Warn(
                    "Default initialization failed for one file; unrelated defaults continue: "
                    + path + ": " + exception.Message);
                return 0;
            }
        }

        private static string BuildAutomationSettings()
        {
            return JsonConvert.SerializeObject(new AutopilotAutomationSettingsFile(), Formatting.Indented)
                + Environment.NewLine;
        }

        private static string BuildAutogetRules()
        {
            return Join(
                "{",
                "  \"version\": 1,",
                "  \"enabled\": true,",
                "  \"notes\": \"Nearby pickup and vanilla autoget use enabled rules with action=pickup. The deny array blocks pickup/autoget first. Match supports contains and fuzzy fields such as nameFuzzy, blueprintFuzzy, and textFuzzy. Examples are disabled by default.\",",
                "  \"rules\": [",
                "    {",
                "      \"id\": \"example_copper_wire\",",
                "      \"enabled\": false,",
                "      \"match\": {",
                "        \"nameContains\": [\"copper wire\"],",
                "        \"blueprintContains\": [\"Wire\"]",
                "      },",
                "      \"action\": \"pickup\"",
                "    },",
                "    {",
                "      \"id\": \"example_tinker_bits\",",
                "      \"enabled\": false,",
                "      \"match\": {",
                "        \"partsAny\": [\"TinkerItem\"],",
                "        \"bitsAny\": [\"ABC\"]",
                "      },",
                "      \"action\": \"pickup\"",
                "    },",
                "    {",
                "      \"id\": \"example_fuzzy_copper_wire\",",
                "      \"enabled\": false,",
                "      \"match\": {",
                "        \"textFuzzy\": [\"coper wire\"],",
                "        \"fuzzyMaxDistance\": 2",
                "      },",
                "      \"action\": \"pickup\"",
                "    }",
                "  ],",
                "  \"deny\": []",
                "}");
        }

        private static string BuildDisassembleRules()
        {
            return Join(
                "{",
                "  \"version\": 1,",
                "  \"enabled\": true,",
                "  \"notes\": \"Manual disassembly uses enabled rules with action=disassemble. Match supports contains and fuzzy fields such as nameFuzzy, blueprintFuzzy, and textFuzzy. Examples are disabled by default.\",",
                "  \"rules\": [",
                "    {",
                "      \"id\": \"example_low_tier_rifles\",",
                "      \"enabled\": false,",
                "      \"match\": {",
                "        \"nameFuzzy\": [\"rifles\"],",
                "        \"partsAny\": [\"TinkerItem\"],",
                "        \"maxTier\": 2",
                "      },",
                "      \"requireBitsAny\": [],",
                "      \"requireBitsAll\": [],",
                "      \"action\": \"disassemble\"",
                "    },",
                "    {",
                "      \"id\": \"example_items_with_low_tier_bits\",",
                "      \"enabled\": false,",
                "      \"match\": {",
                "        \"partsAny\": [\"TinkerItem\"],",
                "        \"bitsAny\": [\"ABC\"]",
                "      },",
                "      \"requireBitsAny\": [],",
                "      \"requireBitsAll\": [],",
                "      \"action\": \"disassemble\"",
                "    }",
                "  ]",
                "}");
        }

        private static string BuildSellRules()
        {
            return Join(
                "{",
                "  \"version\": 1,",
                "  \"enabled\": true,",
                "  \"notes\": \"Vendor junk preview uses enabled rules with action=sell. Execution selects trade UI entries only; it does not confirm trades by default. Match supports contains and fuzzy fields such as nameFuzzy, blueprintFuzzy, and textFuzzy.\",",
                "  \"rules\": [",
                "    {",
                "      \"id\": \"example_vendor_trash_names\",",
                "      \"enabled\": false,",
                "      \"match\": {",
                "        \"nameContains\": [\"ashes\", \"bones\", \"broken\"]",
                "      },",
                "      \"action\": \"sell\"",
                "    },",
                "    {",
                "      \"id\": \"example_low_tier_weapons\",",
                "      \"enabled\": false,",
                "      \"match\": {",
                "        \"partsAny\": [\"MeleeWeapon\", \"MissileWeapon\"],",
                "        \"maxTier\": 1",
                "      },",
                "      \"action\": \"sell\"",
                "    }",
                "  ]",
                "}");
        }

        private static string BuildBuyRules()
        {
            return Join(
                "{",
                "  \"version\": 1,",
                "  \"enabled\": true,",
                "  \"notes\": \"Trade UI buy selection uses enabled rules with action=buy. It selects matching merchant-side entries only; it does not confirm trades. Simple buy rules can also be configured from the in-game Qud Autopilot trade menu.\",",
                "  \"rules\": [",
                "    {",
                "      \"id\": \"example_buy_data_disks\",",
                "      \"enabled\": false,",
                "      \"match\": {",
                "        \"partsAny\": [\"DataDisk\"]",
                "      },",
                "      \"action\": \"buy\"",
                "    },",
                "    {",
                "      \"id\": \"example_buy_bits\",",
                "      \"enabled\": false,",
                "      \"match\": {",
                "        \"partsAny\": [\"TinkerItem\"],",
                "        \"bitsAny\": [\"ABCD\"]",
                "      },",
                "      \"action\": \"buy\"",
                "    }",
                "  ]",
                "}");
        }

        private static string BuildUnloadRules()
        {
            return Join(
                "{",
                "  \"version\": 1,",
                "  \"enabled\": true,",
                "  \"notes\": \"Unload All uses enabled rules with action=unload_ammo, unload_cell, or unload_equipped_container. If no ammo/cell rules are enabled, that type is not filtered. Equipped items are skipped unless the container matches unload_equipped_container. Match supports contains and fuzzy fields such as nameFuzzy, blueprintFuzzy, and textFuzzy.\",",
                "  \"rules\": [",
                "    {",
                "      \"id\": \"example_unload_lead_slugs_only\",",
                "      \"enabled\": false,",
                "      \"match\": {",
                "        \"nameContains\": [\"lead slug\"]",
                "      },",
                "      \"action\": \"unload_ammo\"",
                "    },",
                "    {",
                "      \"id\": \"example_unload_fidget_cells_only\",",
                "      \"enabled\": false,",
                "      \"match\": {",
                "        \"nameContains\": [\"fidget cell\"]",
                "      },",
                "      \"action\": \"unload_cell\"",
                "    },",
                "    {",
                "      \"id\": \"example_allow_equipped_spare_firearms\",",
                "      \"enabled\": false,",
                "      \"match\": {",
                "        \"partsAny\": [\"MissileWeapon\"]",
                "      },",
                "      \"action\": \"unload_equipped_container\"",
                "    }",
                "  ]",
                "}");
        }

        private static string BuildChargeRules()
        {
            return Join(
                "{",
                "  \"version\": 1,",
                "  \"enabled\": true,",
                "  \"notes\": \"Auto charge/replacement uses action=charge_target for devices with EnergyCellSocket and action=charge_cell for candidate cells. If no target or cell rules are enabled, all safe direct inventory/equipment targets and all compatible direct inventory cells are allowed.\",",
                "  \"rules\": [",
                "    {",
                "      \"id\": \"example_charge_energy_weapons\",",
                "      \"enabled\": false,",
                "      \"match\": {",
                "        \"partsAny\": [\"EnergyCellSocket\"]",
                "      },",
                "      \"action\": \"charge_target\"",
                "    },",
                "    {",
                "      \"id\": \"example_use_full_fidget_cells\",",
                "      \"enabled\": false,",
                "      \"match\": {",
                "        \"nameContains\": [\"fidget cell\"]",
                "      },",
                "      \"action\": \"charge_cell\"",
                "    }",
                "  ]",
                "}");
        }

        private static string BuildLiquidRules()
        {
            return Join(
                "{",
                "  \"version\": 1,",
                "  \"enabled\": true,",
                "  \"notes\": \"Manual liquid consolidation. Only pure liquids are handled. Reserve values are drams kept in a non-cell container when possible.\",",
                "  \"includeLiquids\": [\"water\", \"blood\", \"oil\", \"honey\", \"cider\", \"acid\"],",
                "  \"excludeLiquids\": [],",
                "  \"reserveDrams\": {",
                "    \"water\": 64,",
                "    \"blood\": 0,",
                "    \"oil\": 0,",
                "    \"honey\": 0,",
                "    \"cider\": 0,",
                "    \"acid\": 0",
                "  },",
                "  \"fillLiquidFueledCells\": true,",
                "  \"useEmptyContainers\": true,",
                "  \"includeEquipment\": true,",
                "  \"includeSocketedCells\": true,",
                "  \"maxTransfersPerRun\": 80",
                "}");
        }

        private static string BuildProfile()
        {
            return Join(
                "{",
                "  \"version\": 1,",
                "  \"profileName\": \"default\",",
                "  \"createdBy\": \"Qud Autopilot\",",
                "  \"createdAtLocal\": \"" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\",",
                "  \"availableProfiles\": [",
                "    \"default\",",
                "    \"minimal-safe\",",
                "    \"tinker\",",
                "    \"rifle-looter\",",
                "    \"merchant-run\"",
                "  ]",
                "}");
        }

        private static string BuildImportantTargets()
        {
            return Join(
                "{",
                "  \"version\": 1,",
                "  \"createdBy\": \"Qud Autopilot\",",
                "  \"records\": []",
                "}");
        }

        private static string BuildTestMatrix()
        {
            return Join(
                "{",
                "  \"version\": 2,",
                "  \"createdBy\": \"Qud Autopilot\",",
                "  \"notes\": \"Manual regression evidence. Records never edit milestone documentation and are external to Caves of Qud saves.\",",
                "  \"records\": []",
                "}");
        }

        private static string Join(params string[] lines)
        {
            return string.Join(Environment.NewLine, lines) + Environment.NewLine;
        }
    }
}

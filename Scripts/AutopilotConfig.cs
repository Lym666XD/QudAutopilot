using System;
using System.IO;
using System.Text;

namespace QudAutopilot
{
    internal static class AutopilotConfig
    {
        public static int EnsureDefaultFiles(bool overwriteExisting)
        {
            AutopilotPaths.EnsureDirectories();

            int written = 0;
            written += WriteIfNeeded(AutopilotPaths.AutogetRulesFile, BuildAutogetRules(), overwriteExisting);
            written += WriteIfNeeded(AutopilotPaths.DisassembleRulesFile, BuildDisassembleRules(), overwriteExisting);
            written += WriteIfNeeded(AutopilotPaths.SellRulesFile, BuildSellRules(), overwriteExisting);
            written += WriteIfNeeded(AutopilotPaths.BuyRulesFile, BuildBuyRules(), overwriteExisting);
            written += WriteIfNeeded(AutopilotPaths.UnloadRulesFile, BuildUnloadRules(), overwriteExisting);
            written += WriteIfNeeded(AutopilotPaths.ChargeRulesFile, BuildChargeRules(), overwriteExisting);
            written += WriteIfNeeded(AutopilotPaths.LiquidRulesFile, BuildLiquidRules(), overwriteExisting);
            written += WriteIfNeeded(AutopilotPaths.CombatRulesFile, BuildCombatRules(), overwriteExisting);
            written += AutopilotAutomationSettings.EnsureDefaultFile(overwriteExisting);
            written += WriteIfNeeded(AutopilotPaths.ProfileFile, BuildProfile(), overwriteExisting);
            written += WriteIfNeeded(AutopilotPaths.ProtectedStorageFile, BuildProtectedStorage(), overwriteExisting);
            written += WriteIfNeeded(AutopilotPaths.ImportantTargetsFile, BuildImportantTargets(), overwriteExisting);
            written += WriteIfNeeded(AutopilotPaths.TestMatrixFile, BuildTestMatrix(), overwriteExisting);

            AutopilotLog.Info("Config check complete. Files written: " + written);
            return written;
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
            builder.AppendLine("Combat rules: " + Exists(AutopilotPaths.CombatRulesFile));
            builder.AppendLine("Automation settings: " + Exists(AutopilotPaths.AutomationSettingsFile));
            builder.AppendLine("Profile: " + Exists(AutopilotPaths.ProfileFile));
            builder.AppendLine("Protected storage: " + Exists(AutopilotPaths.ProtectedStorageFile));
            builder.AppendLine("Important targets: " + Exists(AutopilotPaths.ImportantTargetsFile));
            builder.AppendLine("Test matrix: " + Exists(AutopilotPaths.TestMatrixFile));
            return builder.ToString();
        }

        private static string Exists(string path)
        {
            return File.Exists(path) ? "present" : "missing";
        }

        private static int WriteIfNeeded(string path, string content, bool overwriteExisting)
        {
            if (!overwriteExisting && File.Exists(path))
            {
                return 0;
            }

            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path));
            File.WriteAllText(path, content);
            return 1;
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
                "      \"action\": \"pickup\",",
                "      \"safety\": \"manual_or_safe_idle\"",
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

        private static string BuildCombatRules()
        {
            return Join(
                "{",
                "  \"version\": 1,",
                "  \"enabled\": false,",
                "  \"notes\": \"Initial schema. Combat automation will be one-step and conservative by default.\",",
                "  \"minimumHpPercent\": 75,",
                "  \"allowFriendlyFire\": false,",
                "  \"skills\": []",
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
                "  \"includeLiquids\": [\"water\", \"blood\", \"oil\", \"honey\", \"cider\", \"acid\", \"lava\", \"other\"],",
                "  \"excludeLiquids\": [\"neutronflux\", \"neutron flux\"],",
                "  \"reserveDrams\": {",
                "    \"water\": 64,",
                "    \"blood\": 0,",
                "    \"oil\": 0,",
                "    \"honey\": 0,",
                "    \"cider\": 0,",
                "    \"acid\": 0,",
                "    \"lava\": 0,",
                "    \"other\": 0",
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

        private static string BuildProtectedStorage()
        {
            return Join(
                "{",
                "  \"version\": 1,",
                "  \"createdBy\": \"Qud Autopilot\",",
                "  \"records\": []",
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
                "  \"version\": 1,",
                "  \"createdBy\": \"Qud Autopilot\",",
                "  \"notes\": \"Manual in-game validation records. This file is external to Caves of Qud saves.\",",
                "  \"records\": []",
                "}");
        }

        private static string Join(params string[] lines)
        {
            return string.Join(Environment.NewLine, lines) + Environment.NewLine;
        }
    }
}

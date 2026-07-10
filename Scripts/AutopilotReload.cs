using System;
using System.Collections.Generic;
using System.Text;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal sealed class AutopilotReloadReport
    {
        public bool Executed;
        public bool Blocked;
        public string BlockReason;
        public int WeaponsScanned;
        public int WeaponsNeedingReload;
        public int LowAmmoAlerts;
        public int LowChargeAlerts;
        public bool ReloadCommandAccepted;
        public readonly List<string> Weapons = new List<string>();

        public string Summary
        {
            get
            {
                if (Blocked)
                {
                    return "blocked: " + BlockReason;
                }
                if (!Executed)
                {
                    return WeaponsNeedingReload + " equipped missile weapon(s) need reload; low ammo " + LowAmmoAlerts + ", low charge " + LowChargeAlerts + ".";
                }
                return ReloadCommandAccepted ? "reload command accepted." : "reload command did not run.";
            }
        }

        public string ToLogText()
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("Reload " + (Executed ? "run" : "preview"));
            builder.AppendLine("Weapons scanned: " + WeaponsScanned);
            builder.AppendLine("Weapons needing reload: " + WeaponsNeedingReload);
            builder.AppendLine("Low ammo alerts: " + LowAmmoAlerts);
            builder.AppendLine("Low charge alerts: " + LowChargeAlerts);
            builder.AppendLine("Reload command accepted: " + ReloadCommandAccepted);
            if (Blocked)
            {
                builder.AppendLine("Blocked: " + BlockReason);
            }
            for (int i = 0; i < Weapons.Count; i++)
            {
                builder.AppendLine("- " + Weapons[i]);
            }
            return builder.ToString();
        }
    }

    internal static class AutopilotReload
    {
        public static AutopilotReloadReport Preview(GameObject actor)
        {
            return BuildReport(actor, execute: false);
        }

        public static AutopilotReloadReport Run(GameObject actor)
        {
            return BuildReport(actor, execute: true);
        }

        private static AutopilotReloadReport BuildReport(GameObject actor, bool execute)
        {
            AutopilotReloadReport report = new AutopilotReloadReport
            {
                Executed = execute
            };

            if (actor == null)
            {
                report.Blocked = true;
                report.BlockReason = "no actor";
                return report;
            }

            if (execute && AutopilotOption.IsSafeMode)
            {
                AutopilotSafetyReport safety = AutopilotSafety.Assess(actor);
                if (!safety.Safe)
                {
                    report.Blocked = true;
                    report.BlockReason = safety.Summary;
                    return report;
                }
            }

            List<GameObject> weapons = actor.GetMissileWeapons();
            if (weapons == null)
            {
                weapons = new List<GameObject>();
            }

            report.WeaponsScanned = weapons.Count;
            for (int i = 0; i < weapons.Count; i++)
            {
                GameObject weapon = weapons[i];
                MissileWeapon missileWeapon;
                if (weapon == null || !weapon.TryGetPart<MissileWeapon>(out missileWeapon))
                {
                    continue;
                }

                bool ready = false;
                string status = null;
                try
                {
                    ready = missileWeapon.ReadyToFire();
                    status = missileWeapon.GetNotReadyToFireMessage();
                }
                catch (Exception exception)
                {
                    status = "status check failed: " + exception.Message;
                    AutopilotLog.Warn("Reload readiness check failed for " + AutopilotItemFacts.Describe(weapon) + ": " + exception.Message);
                }

                if (!ready)
                {
                    report.WeaponsNeedingReload++;
                    report.Weapons.Add(AutopilotItemFacts.Describe(weapon) + " needs reload: " + (status ?? "not ready") + BuildWeaponSupplyStatus(weapon, report));
                }
                else
                {
                    report.Weapons.Add(AutopilotItemFacts.Describe(weapon) + " ready" + BuildWeaponSupplyStatus(weapon, report));
                }
            }

            if (!execute)
            {
                return report;
            }

            if (report.WeaponsNeedingReload <= 0)
            {
                return report;
            }

            try
            {
                report.ReloadCommandAccepted = CommandReloadEvent.Execute(actor, FreeAction: false);
            }
            catch (Exception exception)
            {
                report.Blocked = true;
                report.BlockReason = "reload exception; see log";
                AutopilotLog.Error("Reload command failed.", exception);
            }

            return report;
        }

        private static string BuildWeaponSupplyStatus(GameObject weapon, AutopilotReloadReport report)
        {
            if (weapon == null)
            {
                return string.Empty;
            }

            StringBuilder builder = new StringBuilder();
            AppendAmmoStatus(builder, weapon, report);
            AppendCellStatus(builder, weapon, report);
            return builder.Length == 0 ? string.Empty : " [" + builder.ToString() + "]";
        }

        private static void AppendAmmoStatus(StringBuilder builder, GameObject weapon, AutopilotReloadReport report)
        {
            MagazineAmmoLoader loader = weapon.GetPart<MagazineAmmoLoader>();
            if (loader == null || loader.MaxAmmo <= 0)
            {
                return;
            }

            int loaded = 0;
            try
            {
                loaded = loader.Ammo == null ? 0 : Math.Max(1, loader.Ammo.Count);
            }
            catch
            {
                loaded = loader.Ammo == null ? 0 : 1;
            }

            int percent = Math.Max(0, Math.Min(100, loaded * 100 / Math.Max(1, loader.MaxAmmo)));
            bool low = percent <= 25;
            if (low)
            {
                report.LowAmmoAlerts++;
            }

            AppendSeparator(builder);
            builder.Append("ammo=");
            builder.Append(loaded);
            builder.Append("/");
            builder.Append(loader.MaxAmmo);
            builder.Append(" ");
            builder.Append(percent);
            builder.Append("%");
            if (low)
            {
                builder.Append(" LOW");
            }
        }

        private static void AppendCellStatus(StringBuilder builder, GameObject weapon, AutopilotReloadReport report)
        {
            EnergyCellSocket socket = weapon.GetPart<EnergyCellSocket>();
            if (socket == null || socket.Cell == null)
            {
                return;
            }

            EnergyCell cell = socket.Cell.GetPart<EnergyCell>();
            if (cell == null)
            {
                return;
            }

            int percent = 0;
            try
            {
                percent = EnergyStorage.GetChargePercentage(cell.Charge, cell.MaxCharge);
            }
            catch
            {
                percent = cell.MaxCharge <= 0 ? 0 : Math.Max(0, Math.Min(100, cell.Charge * 100 / Math.Max(1, cell.MaxCharge)));
            }

            bool low = percent <= 25;
            if (low)
            {
                report.LowChargeAlerts++;
            }

            AppendSeparator(builder);
            builder.Append("cell=");
            builder.Append(AutopilotItemFacts.GetCleanDisplayName(socket.Cell));
            builder.Append(" ");
            builder.Append(percent);
            builder.Append("%");
            if (low)
            {
                builder.Append(" LOW");
            }
        }

        private static void AppendSeparator(StringBuilder builder)
        {
            if (builder.Length > 0)
            {
                builder.Append("; ");
            }
        }
    }
}

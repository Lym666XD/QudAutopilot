using System;
using HarmonyLib;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal static class AutopilotDisplayMarkers
    {
        public static void AddMarkers(GetDisplayNameEvent e, GameObject obj)
        {
            if (e == null || obj == null)
            {
                return;
            }

            try
            {
                AddImportantCreatureMarker(e, obj.GetPart<Brain>());
                AddBookMarker(e, obj.GetPart<Book>());
                AddBookMarker(e, obj.GetPart<Cookbook>());
                AddBookMarker(e, obj.GetPart<MarkovBook>());
                AddBookMarker(e, obj.GetPart<VillageHistoryBook>());
                AddBookMarker(e, obj.GetPart<MerchantRevealer>());
                AddDataDiskMarker(e, obj.GetPart<DataDisk>());
                AddQuestObjectMarker(e, obj);
                AddEnergyCellMarker(e, obj.GetPart<EnergyCell>());
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Could not apply display markers for " + SafeBlueprint(obj) + ": " + exception.Message);
            }
        }

        public static void AddBookMarker(GetDisplayNameEvent e, IPart part)
        {
            if (!CanMark(e, part) || !AutopilotOption.IsBookMarkers)
            {
                return;
            }

            try
            {
                bool unread = false;
                Book book = part as Book;
                if (book != null)
                {
                    unread = !book.GetHasBeenRead();
                }

                Cookbook cookbook = part as Cookbook;
                if (cookbook != null)
                {
                    unread = !cookbook.GetHasBeenRead();
                }

                MarkovBook markovBook = part as MarkovBook;
                if (markovBook != null)
                {
                    unread = !markovBook.GetHasBeenRead();
                }

                VillageHistoryBook villageHistoryBook = part as VillageHistoryBook;
                if (villageHistoryBook != null)
                {
                    unread = !villageHistoryBook.GetHasBeenRead();
                }

                MerchantRevealer merchantRevealer = part as MerchantRevealer;
                if (merchantRevealer != null)
                {
                    unread = merchantRevealer.merchantLoc == null || !merchantRevealer.merchantLoc.Revealed;
                }

                if (unread)
                {
                    e.AddAdjective("[{{G|unread}}]", 0);
                }
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Could not add unread marker for " + SafeBlueprint(part) + ": " + exception.Message);
            }
        }

        public static void AddDataDiskMarker(GetDisplayNameEvent e, DataDisk dataDisk)
        {
            if (!CanMark(e, dataDisk) || !AutopilotOption.IsDataDiskMarkers)
            {
                return;
            }

            try
            {
                if (dataDisk.Data != null && !dataDisk.Data.Known())
                {
                    e.AddAdjective("[{{G|unlearned}}]", 0);
                }
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Could not add data disk marker for " + SafeBlueprint(dataDisk) + ": " + exception.Message);
            }
        }

        public static void AddQuestObjectMarker(GetDisplayNameEvent e, GameObject obj)
        {
            if (!CanMarkObject(e, obj) || !AutopilotOption.IsImportantTargetMarkers || e.Reference || obj.IsCreature)
            {
                return;
            }

            try
            {
                if (AutopilotImportantTargets.IsQuestRelated(obj))
                {
                    e.AddAdjective("[{{G|quest}}]", 0);
                }
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Could not add quest marker for " + SafeBlueprint(obj) + ": " + exception.Message);
            }
        }

        public static void AddEnergyCellMarker(GetDisplayNameEvent e, EnergyCell cell)
        {
            if (!CanMark(e, cell) || !AutopilotOption.IsLowCellMarkers || e.Reference)
            {
                return;
            }

            try
            {
                if (cell.MaxCharge <= 0)
                {
                    return;
                }

                int percent = EnergyStorage.GetChargePercentage(cell.Charge, cell.MaxCharge);
                if (percent <= 25)
                {
                    e.AddTag("{{R|[low " + percent + "%]}}");
                }
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Could not add energy cell marker for " + SafeBlueprint(cell) + ": " + exception.Message);
            }
        }

        public static void AddImportantCreatureMarker(GetDisplayNameEvent e, Brain brain)
        {
            if (!CanMarkCreature(e, brain) || !AutopilotOption.IsImportantTargetMarkers || e.Reference)
            {
                return;
            }

            try
            {
                GameObject obj = brain.ParentObject;
                if (obj == null || !obj.IsCreature || obj.IsPlayer())
                {
                    return;
                }

                AutopilotImportantTargetKind kind = AutopilotImportantTargets.Classify(obj);
                bool legendary = (kind & AutopilotImportantTargetKind.Legendary) != 0;
                bool ritual = (kind & AutopilotImportantTargetKind.Ritual) != 0;
                bool merchant = (kind & AutopilotImportantTargetKind.Merchant) != 0;
                bool quest = (kind & AutopilotImportantTargetKind.Quest) != 0;
                bool trainer = (kind & AutopilotImportantTargetKind.Trainer) != 0;
                bool restocker = (kind & AutopilotImportantTargetKind.Restocker) != 0;

                if (kind != AutopilotImportantTargetKind.None)
                {
                    e.AddAdjective("[{{Y|important}}]", 0);
                }

                if (legendary)
                {
                    e.AddAdjective("[{{M|legendary}}]", 0);
                }

                if (ritual)
                {
                    e.AddAdjective("[{{C|ritual}}]", 0);
                }

                if (merchant)
                {
                    e.AddAdjective("[{{Y|merchant}}]", 0);
                }

                if (quest)
                {
                    e.AddAdjective("[{{G|quest}}]", 0);
                }

                if (trainer)
                {
                    e.AddAdjective("[{{B|trainer}}]", 0);
                }

                if (restocker)
                {
                    e.AddAdjective("[{{W|restocks}}]", 0);
                }

                if (kind != AutopilotImportantTargetKind.None)
                {
                    AutopilotImportantTargets.Observe(obj, kind, "display marker");
                }
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Could not add important creature marker for " + SafeBlueprint(brain) + ": " + exception.Message);
            }
        }

        private static bool CanMarkCreature(GetDisplayNameEvent e, IPart part)
        {
            return AutopilotOption.IsEnabled
                && e != null
                && part != null;
        }

        private static bool CanMark(GetDisplayNameEvent e, IPart part)
        {
            return AutopilotOption.IsEnabled
                && e != null
                && part != null
                && e.Understood();
        }

        private static bool CanMarkObject(GetDisplayNameEvent e, GameObject obj)
        {
            return AutopilotOption.IsEnabled
                && e != null
                && obj != null
                && e.Understood();
        }

        private static string SafeBlueprint(IPart part)
        {
            try
            {
                return part == null || part.ParentObject == null ? "<null>" : part.ParentObject.Blueprint;
            }
            catch
            {
                return "<unknown>";
            }
        }

        private static string SafeBlueprint(GameObject obj)
        {
            try
            {
                return obj == null ? "<null>" : obj.Blueprint;
            }
            catch
            {
                return "<unknown>";
            }
        }
    }

    [HarmonyPatch(typeof(Physics), nameof(Physics.HandleEvent), new Type[] { typeof(GetDisplayNameEvent) })]
    public static class AutopilotDisplayMarkerPhysicsPatch
    {
        public static void Postfix(Physics __instance, GetDisplayNameEvent E)
        {
            AutopilotDisplayMarkers.AddMarkers(E, __instance == null ? null : __instance.ParentObject);
        }
    }
}

using System;
using HarmonyLib;
using XRL;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal static class AutopilotDisplayMarkers
    {
        [ThreadStatic]
        private static int _displayDepth;

        public static void AddMarkers(GetDisplayNameEvent e, GameObject obj)
        {
            if (e == null || obj == null || _displayDepth != 0)
            {
                return;
            }

            try
            {
                _displayDepth++;
                if (!AutopilotFeatureGate.CanRun(AutopilotFeature.DisplayMarkers, The.Player))
                {
                    return;
                }

                AutopilotAutomationSettingsFile settings;
                if (!AutopilotAutomationSettings.TryGetCachedValidated(out settings)
                    || settings.Info == null)
                {
                    return;
                }

                AutopilotInfoAutomationSettings info = settings.Info;
                AddBookMarker(e, obj.GetPart<Book>(), info.BookImportanceMarkers);
                AddBookMarker(e, obj.GetPart<Cookbook>(), info.BookImportanceMarkers);
                AddBookMarker(e, obj.GetPart<MarkovBook>(), info.BookImportanceMarkers);
                AddBookMarker(e, obj.GetPart<VillageHistoryBook>(), info.BookImportanceMarkers);
                AddBookMarker(e, obj.GetPart<MerchantRevealer>(), info.BookImportanceMarkers);
                AddDataDiskMarker(e, obj.GetPart<DataDisk>(), info.DataDiskImportanceMarkers);
                AddEnergyCellMarker(e, obj.GetPart<EnergyCell>(), info.LowCellImportanceMarkers);

                if (info.ImportantTargetMarkers)
                {
                    AutopilotImportantTargetKind signals =
                        AutopilotImportantTargetSignals.Resolve(obj, The.Game);
                    AddImportantTargetMarkers(e, obj, signals);
                }
            }
            catch
            {
                // Display-name formatting must remain side-effect free, including failure paths.
            }
            finally
            {
                _displayDepth--;
            }
        }

        private static void AddBookMarker(GetDisplayNameEvent e, IPart part, bool enabled)
        {
            if (!enabled || !CanMark(e, part))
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
            catch
            {
            }
        }

        private static void AddDataDiskMarker(GetDisplayNameEvent e, DataDisk dataDisk, bool enabled)
        {
            if (!enabled || !CanMark(e, dataDisk))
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
            catch
            {
            }
        }

        private static void AddEnergyCellMarker(GetDisplayNameEvent e, EnergyCell cell, bool enabled)
        {
            if (!enabled || !CanMark(e, cell) || e.Reference)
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
            catch
            {
            }
        }

        private static void AddImportantTargetMarkers(
            GetDisplayNameEvent e,
            GameObject obj,
            AutopilotImportantTargetKind kind)
        {
            if (e == null
                || obj == null
                || kind == AutopilotImportantTargetKind.None
                || e.Reference)
            {
                return;
            }

            try
            {
                if (!obj.IsCreature)
                {
                    if (!e.Understood()) return;
                    if ((kind & AutopilotImportantTargetKind.Quest) != 0)
                    {
                        e.AddAdjective("[{{G|quest}}]", 0);
                    }
                    else if ((kind & AutopilotImportantTargetKind.QuestGiver) != 0)
                    {
                        e.AddAdjective("[{{G|quest-giver}}]", 0);
                    }
                    return;
                }
                if (obj.IsPlayer()) return;

                bool legendary = (kind & AutopilotImportantTargetKind.Legendary) != 0;
                bool ritual = (kind & AutopilotImportantTargetKind.Ritual) != 0;
                bool merchant = (kind & AutopilotImportantTargetKind.Merchant) != 0;
                bool quest = (kind & AutopilotImportantTargetKind.Quest) != 0;
                bool trainer = (kind & AutopilotImportantTargetKind.Trainer) != 0;
                bool restocker = (kind & AutopilotImportantTargetKind.Restocker) != 0;
                bool questGiver = !quest
                    && (kind & AutopilotImportantTargetKind.QuestGiver) != 0;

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
                if (questGiver)
                {
                    e.AddAdjective("[{{G|quest-giver}}]", 0);
                }
            }
            catch
            {
            }
        }

        private static bool CanMark(GetDisplayNameEvent e, IPart part)
        {
            return e != null
                && part != null
                && e.Understood();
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

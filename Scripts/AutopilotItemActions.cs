using System;
using HarmonyLib;
using XRL.UI;
using XRL.World;

namespace QudAutopilot
{
    internal static class AutopilotItemActions
    {
        public const string LocalXmlCommand = "QudAutopilot_LocalXmlWiki";
        private const string InventoryActionCountProperty = "InventoryActions";
        private const string LastInventoryActionCommandProperty = "LastInventoryActionCommand";
        private const string LastInventoryActionTurnProperty = "LastInventoryActionTurn";

        private static string LegacyCommandCountProperty => InventoryActionCountProperty + LocalXmlCommand;

        public static bool IsLocalXmlCommand(string command)
        {
            return string.Equals(command, LocalXmlCommand, StringComparison.OrdinalIgnoreCase);
        }

        public static void AddLocalXmlAction(OwnerGetInventoryActionsEvent e)
        {
            if (e == null || e.Actor == null || e.Object == null || !e.Actor.IsPlayer())
            {
                return;
            }
            AutopilotLocalWikiAccessSnapshot access;
            string denial;
            bool spoiler;
            if (!AutopilotLocalWikiAccess.TryCapture(e.Actor, out access, out denial)
                || !access.TryAuthorize(e.Object, out spoiler, out denial))
            {
                return;
            }

            e.AddAction(
                Name: "Qud Autopilot Local Wiki/XML",
                Display: spoiler
                    ? "open local wiki/XML panel [spoiler]"
                    : "open local wiki/XML panel",
                Command: LocalXmlCommand,
                PreferToHighlight: "local wiki",
                Key: 'X',
                FireOnActor: true,
                WorksAtDistance: true,
                WorksTelepathically: true,
                ReturnToModernUI: false);
        }

        public static void HandleRecognizedLocalXmlAction(InventoryActionEvent e, GameObject eventOwner)
        {
            // A real inventory action always identifies its item explicitly. Do not fall back
            // to ObjectTarget/eventOwner for a forged or malformed direct command, which could
            // otherwise turn the actor/owner into an unintended disclosure target.
            GameObject target = e == null ? null : e.Item;
            CleanupLegacyFootprint(target);
            if (!ReferenceEquals(target, eventOwner)) CleanupLegacyFootprint(eventOwner);

            if (e == null)
            {
                return;
            }
            if (e.Actor == null || !e.Actor.IsPlayer())
            {
                return;
            }
            if (target == null)
            {
                return;
            }

            AutopilotLocalWikiAccessSnapshot access;
            string denial;
            bool spoiler;
            if (!AutopilotLocalWikiAccess.TryCapture(e.Actor, out access, out denial)
                || !access.TryAuthorize(target, out spoiler, out denial))
            {
                Popup.Show(denial ?? "Local wiki/XML access was denied.");
                return;
            }

            AutopilotBootstrap.EnsureInitialized("item local XML action");
            AutopilotBlueprintPanel.Show(e.Actor, target);
        }

        public static bool CleanupLegacyFootprint(GameObject item)
        {
            if (item == null)
            {
                return true;
            }

            try
            {
                int commandCount = item.GetIntProperty(LegacyCommandCountProperty);
                if (commandCount > 0)
                {
                    int totalCount = item.GetIntProperty(InventoryActionCountProperty);
                    if (totalCount > commandCount)
                    {
                        item.SetIntProperty(InventoryActionCountProperty, totalCount - commandCount);
                    }
                    else
                    {
                        item.RemoveIntProperty(InventoryActionCountProperty);
                    }
                }
                item.RemoveIntProperty(LegacyCommandCountProperty);

                if (string.Equals(
                    item.GetStringProperty(LastInventoryActionCommandProperty),
                    LocalXmlCommand,
                    StringComparison.OrdinalIgnoreCase))
                {
                    item.RemoveStringProperty(LastInventoryActionCommandProperty);
                    // Vanilla stores this long-valued bookkeeping entry in the string
                    // Property dictionary via SetLongProperty, not IntProperty.
                    item.RemoveStringProperty(LastInventoryActionTurnProperty);
                }
                return true;
            }
            catch (Exception exception)
            {
                AutopilotLog.Warn("Could not clean legacy Local Wiki inventory-action footprint: " + exception.Message);
                return false;
            }
        }

        public static bool HasLegacyFootprint(GameObject item)
        {
            if (item == null)
            {
                return false;
            }
            try
            {
                return item.HasIntProperty(LegacyCommandCountProperty)
                    || string.Equals(
                        item.GetStringProperty(LastInventoryActionCommandProperty),
                        LocalXmlCommand,
                        StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }
    }

    [HarmonyPatch(typeof(GameObject), nameof(GameObject.HandleEvent), new Type[] { typeof(OwnerGetInventoryActionsEvent) })]
    internal static class AutopilotOwnerGetInventoryActionsPatch
    {
        public static void Postfix(OwnerGetInventoryActionsEvent E, ref bool __result)
        {
            if (!__result)
            {
                return;
            }

            try
            {
                AutopilotItemActions.AddLocalXmlAction(E);
            }
            catch (Exception exception)
            {
                // This is a postfix on vanilla action discovery: a mod failure must not
                // invalidate the actions vanilla (or another mod) already supplied.
                try
                {
                    AutopilotLog.Error("Local Wiki inventory-action discovery failed.", exception);
                }
                catch
                {
                }
            }
        }
    }

    [HarmonyPatch(typeof(GameObject), nameof(GameObject.HandleEvent), new Type[] { typeof(InventoryActionEvent) })]
    internal static class AutopilotInventoryActionPatch
    {
        public static bool Prefix(GameObject __instance, InventoryActionEvent E, ref bool __result)
        {
            if (E == null || !AutopilotItemActions.IsLocalXmlCommand(E.Command))
            {
                return true;
            }

            // Consume the custom command before the vanilla inventory-action handler.
            // Letting the original method see this command persists bookkeeping
            // properties on the item and creates an uninstall footprint.
            __result = true;
            try
            {
                AutopilotItemActions.HandleRecognizedLocalXmlAction(E, __instance);
            }
            catch (Exception exception)
            {
                AutopilotLog.Error("Local Wiki inventory action failed.", exception);
            }
            return false;
        }
    }
}

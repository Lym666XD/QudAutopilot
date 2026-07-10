using System;
using HarmonyLib;
using XRL.World;

namespace QudAutopilot
{
    internal static class AutopilotItemActions
    {
        public const string LocalXmlCommand = "QudAutopilot_LocalXmlWiki";

        public static void AddLocalXmlAction(OwnerGetInventoryActionsEvent e)
        {
            if (e == null || e.Actor == null || e.Object == null || !e.Actor.IsPlayer())
            {
                return;
            }
            if (!AutopilotOption.IsEnabled || !AutopilotOption.IsBlueprintPanelModule || !AutopilotOption.IsLocalXmlItemAction)
            {
                return;
            }

            e.AddAction(
                Name: "Qud Autopilot Local Wiki/XML",
                Display: "open local wiki/XML panel",
                Command: LocalXmlCommand,
                PreferToHighlight: "local wiki",
                Key: 'X',
                FireOnActor: true,
                WorksAtDistance: true,
                WorksTelepathically: true,
                ReturnToModernUI: true);
        }

        public static bool HandleLocalXmlAction(InventoryActionEvent e)
        {
            if (e == null || !string.Equals(e.Command, LocalXmlCommand, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
            if (!AutopilotOption.IsBlueprintPanelModule)
            {
                return false;
            }
            if (e.Actor == null || !e.Actor.IsPlayer())
            {
                return false;
            }

            GameObject target = e.Item ?? e.ObjectTarget;
            if (target == null)
            {
                return false;
            }

            AutopilotBootstrap.EnsureInitialized("item local XML action");
            e.RequestInterfaceExit();
            AutopilotBlueprintPanel.Show(e.Actor, target);
            return true;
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

            AutopilotItemActions.AddLocalXmlAction(E);
        }
    }

    [HarmonyPatch(typeof(GameObject), nameof(GameObject.HandleEvent), new Type[] { typeof(InventoryActionEvent) })]
    internal static class AutopilotInventoryActionPatch
    {
        public static void Postfix(InventoryActionEvent E, ref bool __result)
        {
            if (AutopilotItemActions.HandleLocalXmlAction(E))
            {
                __result = false;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal static class AutopilotAutoDigging
    {
        public static bool HasUsableDiggingTool(GameObject actor)
        {
            GameObject tool;
            return TryFindDiggingTool(actor, out tool);
        }

        public static bool TryHandleManualMove(GameObject actor, string command, Cell targetCell, out bool result)
        {
            result = false;
            string direction = DirectionFromMoveCommand(command);
            if (string.IsNullOrEmpty(direction))
            {
                return false;
            }

            if (!TryFindDiggingTool(actor, out GameObject tool))
            {
                return false;
            }

            if (actor == null || actor.CurrentCell == null)
            {
                return false;
            }

            if (targetCell == null)
            {
                targetCell = actor.CurrentCell.GetCellFromDirection(direction);
            }

            if (!IsManualDigTarget(actor, targetCell))
            {
                return false;
            }

            AutopilotLog.Debug("Auto-digging manual bump found " + AutopilotItemFacts.GetCleanDisplayName(tool)
                + " toward " + direction + ", but direct carried-tool digging is disabled until it can run without adding Digging to the player.");
            return false;
        }

        public static bool TryFindDiggingTool(GameObject actor, out GameObject tool)
        {
            tool = null;
            if (!AutopilotOption.IsEnabled || !AutopilotOption.IsAutoDigging)
            {
                return false;
            }
            if (actor == null || !actor.IsPlayer())
            {
                return false;
            }

            try
            {
                List<GameObject> items = actor.GetInventoryAndEquipment();
                for (int i = 0; i < items.Count; i++)
                {
                    GameObject item = items[i];
                    if (IsUsableDiggingTool(item))
                    {
                        tool = item;
                        return true;
                    }
                }
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Auto-digging tool scan failed: " + exception.Message);
            }

            return false;
        }

        private static bool IsUsableDiggingTool(GameObject item)
        {
            if (item == null || !item.IsValid() || !item.HasPart<Drill>())
            {
                return false;
            }

            try
            {
                Examiner examiner = item.GetPart<Examiner>();
                if (examiner != null)
                {
                    return examiner.GetEpistemicStatus() == 2;
                }

                return item.GetEpistemicStatus() == 2;
            }
            catch
            {
                return false;
            }
        }

        private static bool IsManualDigTarget(GameObject actor, Cell targetCell)
        {
            if (actor == null || targetCell == null)
            {
                return false;
            }

            List<GameObject> objects = targetCell.GetObjects();
            bool hasDiggable = false;
            for (int i = 0; i < objects.Count; i++)
            {
                GameObject obj = objects[i];
                if (obj == null)
                {
                    continue;
                }
                if (obj.IsCreature)
                {
                    return false;
                }
                if (obj.HasTagOrProperty("Diggable"))
                {
                    hasDiggable = true;
                }
            }

            return hasDiggable;
        }

        private static string DirectionFromMoveCommand(string command)
        {
            if (string.IsNullOrEmpty(command))
            {
                return null;
            }
            if (command.EqualsNoCase("CmdMoveN"))
            {
                return "N";
            }
            if (command.EqualsNoCase("CmdMoveNE"))
            {
                return "NE";
            }
            if (command.EqualsNoCase("CmdMoveE"))
            {
                return "E";
            }
            if (command.EqualsNoCase("CmdMoveSE"))
            {
                return "SE";
            }
            if (command.EqualsNoCase("CmdMoveS"))
            {
                return "S";
            }
            if (command.EqualsNoCase("CmdMoveSW"))
            {
                return "SW";
            }
            if (command.EqualsNoCase("CmdMoveW"))
            {
                return "W";
            }
            if (command.EqualsNoCase("CmdMoveNW"))
            {
                return "NW";
            }
            return null;
        }

    }
}

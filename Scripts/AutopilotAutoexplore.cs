using HarmonyLib;
using System;
using XRL.Messages;
using XRL.World;
using XRL.World.Capabilities;

namespace QudAutopilot
{
    internal static class AutopilotAutoexplore
    {
        private static DateTime _lastStopReportAt = DateTime.MinValue;
        private static string _lastStopReason;

        public static bool ShouldIgnoreDistantUnawareHostile(GameObject actor, GameObject hostile, out string reason)
        {
            reason = string.Empty;
            if (!AutopilotOption.IsEnabled || !AutopilotOption.IsAutoexploreIgnoreDistantHostiles)
            {
                return false;
            }
            if (actor == null || hostile == null || !actor.IsPlayer())
            {
                return false;
            }
            int distance = hostile.DistanceTo(actor);
            int threshold = AutopilotOption.AutoexploreIgnoreDistantHostileRange;
            if (!EvaluateIgnoreDecision(
                enabled: true,
                actorIsPlayer: true,
                hostilePresent: true,
                hostileHasBrain: hostile.Brain != null,
                hostileTargetsActor: hostile.Brain != null && hostile.Brain.Target == actor,
                distance: distance,
                threshold: threshold))
            {
                return false;
            }

            reason = AutopilotItemFacts.GetCleanDisplayName(hostile)
                + " at distance " + distance
                + " is not targeting the player";
            return true;
        }

        internal static bool EvaluateIgnoreDecision(
            bool enabled,
            bool actorIsPlayer,
            bool hostilePresent,
            bool hostileHasBrain,
            bool hostileTargetsActor,
            int distance,
            int threshold)
        {
            return enabled
                && actorIsPlayer
                && hostilePresent
                && hostileHasBrain
                && !hostileTargetsActor
                && threshold >= 1
                && distance > threshold;
        }

        public static void ReportHostilePerceptionStop(GameObject actor, GameObject hostile, string perceiveVerb)
        {
            if (!AutopilotOption.IsEnabled || !AutopilotOption.IsAutoexploreStopReasonMessages)
            {
                return;
            }
            if (actor == null || hostile == null || !actor.IsPlayer())
            {
                return;
            }

            string reason = BuildHostileStopReason(actor, hostile, perceiveVerb);
            DateTime now = DateTime.UtcNow;
            if (string.Equals(reason, _lastStopReason, StringComparison.OrdinalIgnoreCase)
                && (now - _lastStopReportAt).TotalSeconds < 3)
            {
                return;
            }

            _lastStopReason = reason;
            _lastStopReportAt = now;
            AutopilotLog.Info("Autoexplore stop reason: " + reason);
            if (AutopilotOption.IsVerbose)
            {
                MessageQueue.AddPlayerMessage("Qud Autopilot autoexplore: " + reason);
            }
        }

        private static string BuildHostileStopReason(GameObject actor, GameObject hostile, string perceiveVerb)
        {
            string name = AutopilotItemFacts.GetCleanDisplayName(hostile);
            int distance = 0;
            try
            {
                distance = hostile.DistanceTo(actor);
            }
            catch
            {
                distance = -1;
            }

            string verb = string.IsNullOrEmpty(perceiveVerb) ? "detected" : perceiveVerb;
            string prefix = verb + " " + name + (distance >= 0 ? " at distance " + distance : string.Empty);
            if (!AutopilotOption.IsAutoexploreIgnoreDistantHostiles)
            {
                return prefix + "; distant-hostile ignore option is off.";
            }
            if (hostile.Brain != null && hostile.Brain.Target == actor)
            {
                return prefix + "; hostile is targeting the player.";
            }
            int threshold = AutopilotOption.AutoexploreIgnoreDistantHostileRange;
            if (distance >= 0 && distance <= threshold)
            {
                return prefix + "; within ignore range " + threshold + ".";
            }
            return prefix + "; not eligible for Qud Autopilot ignore rule.";
        }
    }

    [HarmonyPatch(typeof(ExtraHostilePerceptionEvent), nameof(ExtraHostilePerceptionEvent.Check))]
    internal static class AutopilotExtraHostilePerceptionPatch
    {
        public static void Postfix(
            GameObject Actor,
            ref GameObject Hostile,
            ref string PerceiveVerb,
            ref bool TreatAsVisible,
            ref bool __result)
        {
            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.AutoexploreHostileFilter, Actor))
            {
                return;
            }
            try
            {
                // Includes vanilla autoexplore's temporary nested autoget segment
                // (Setting="g", ResumeSetting="?") without affecting standalone
                // autoget, butcher, harvest, or other AutoAct modes.
                if (!AutoAct.IsAnyExploration())
                {
                    return;
                }
            }
            catch
            {
                return;
            }

            string reason;
            if (!AutopilotAutoexplore.ShouldIgnoreDistantUnawareHostile(Actor, Hostile, out reason))
            {
                AutopilotAutoexplore.ReportHostilePerceptionStop(Actor, Hostile, PerceiveVerb);
                return;
            }

            Hostile = null;
            PerceiveVerb = null;
            TreatAsVisible = false;
            __result = false;
            AutopilotLog.Debug("Autoexplore ignored distant non-targeting hostile perception: " + reason + ".");
        }
    }
}

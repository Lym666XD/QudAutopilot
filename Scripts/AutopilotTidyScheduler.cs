using System;
using HarmonyLib;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal enum AutopilotTidyPendingReason
    {
        None = 0,
        RestCompleted = 1
    }

    internal static class AutopilotTidyScheduler
    {
        private static readonly object Gate = new object();

        private static XRLGame _game;
        private static string _gameId;
        private static string _activeRestSetting;
        private static bool _restAutoEnabledAtStart;
        private static bool _restAdvanced;
        private static bool _restThreatCanceled;
        private static AutopilotTidyPendingReason _pending;
        private static string _pendingRestReason;

        public static void ObserveAutoActSettingChange(
            string previous,
            string next)
        {
            if (string.Equals(previous, next, StringComparison.Ordinal))
            {
                return;
            }

            bool autoEnabled = IsAutoTriggerEnabled();
            lock (Gate)
            {
                if (!TryBindLiveGameLocked())
                {
                    return;
                }

                bool wasRest = IsTrackedRestSetting(previous);
                bool isRest = IsTrackedRestSetting(next);
                if (!wasRest && isRest)
                {
                    _activeRestSetting = next;
                    _restAutoEnabledAtStart = autoEnabled;
                    _restAdvanced = false;
                    _restThreatCanceled = false;
                    return;
                }
                if (wasRest && isRest)
                {
                    // Treat r <-> r+ (or a third-party tracked-rest transition) as the same
                    // session and retain the already observed PassTurn progress.
                    _activeRestSetting = next;
                    return;
                }
                if (!wasRest)
                {
                    return;
                }

                if (!_restThreatCanceled
                    && _restAutoEnabledAtStart
                    && autoEnabled
                    && _restAdvanced)
                {
                    _pending = AutopilotTidyPendingReason.RestCompleted;
                    _pendingRestReason = "rest "
                        + (string.IsNullOrEmpty(_activeRestSetting)
                            ? previous
                            : _activeRestSetting)
                        + " completed or was manually canceled after at least one turn";
                }
                ClearRestSessionLocked();
            }
        }

        public static void ObservePlayerPassTurn(GameObject actor)
        {
            lock (Gate)
            {
                if (!TryBindLiveGameLocked()
                    || string.IsNullOrEmpty(_activeRestSetting)
                    || actor == null
                    || !ReferenceEquals(actor, The.Player))
                {
                    return;
                }
                _restAdvanced = true;
            }
        }

        public static void CancelActiveRestForThreat(bool restWasActive)
        {
            if (!restWasActive)
            {
                return;
            }
            lock (Gate)
            {
                _restThreatCanceled = true;
                _pending = AutopilotTidyPendingReason.None;
                _pendingRestReason = null;
            }
        }

        public static void OnAutoToggleChanged(bool enabled)
        {
            if (enabled)
            {
                return;
            }

            lock (Gate)
            {
                // Turning the feature off is also a cancellation boundary. Do not
                // retain a rest occurrence that could run after it is re-enabled.
                _restAutoEnabledAtStart = false;
                ClearPendingLocked();
            }
        }

        public static void OnPlayerTurn(GameObject actor)
        {
            string reason = null;
            bool playable = false;
            lock (Gate)
            {
                if (!TryBindLiveGameLocked())
                {
                    return;
                }

                string actorZone = PlayableZoneId(actor == null ? null : actor.CurrentZone);
                playable = !string.IsNullOrEmpty(actorZone);

                if (_pending == AutopilotTidyPendingReason.None)
                {
                    return;
                }

                bool autoActIdle = false;
                try
                {
                    autoActIdle = string.IsNullOrEmpty(AutoAct.Setting);
                }
                catch
                {
                }

                AutopilotTidyPendingReason pending = _pending;
                string restReason = _pendingRestReason;
                ClearPendingLocked();

                if (!playable
                    || !autoActIdle
                    || pending != AutopilotTidyPendingReason.RestCompleted)
                {
                    reason = null;
                }
                else
                {
                    reason = restReason ?? "rest completed";
                }
            }

            // Pending is removed before any automation call. A closed settings/safety gate,
            // invalid actor, exception, or hostile therefore skips this occurrence instead of
            // quietly running later in a different context.
            if (!string.IsNullOrEmpty(reason)
                && AutopilotOption.IsAutoTidyAfterRest)
            {
                AutopilotTidyPack.TryRunScheduled(actor, reason);
            }
        }

        internal static bool IsTrackedRestSetting(string setting)
        {
            return string.Equals(setting, "r", StringComparison.Ordinal)
                || string.Equals(setting, "r+", StringComparison.Ordinal)
                || string.Equals(setting, "z", StringComparison.Ordinal);
        }

        private static bool IsAutoTriggerEnabled()
        {
            try
            {
                return AutopilotOption.IsAutoTidyAfterRest;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryBindLiveGameLocked()
        {
            XRLGame game = null;
            string gameId = null;
            try
            {
                game = The.Game;
                gameId = game == null ? null : game.GameID;
            }
            catch
            {
                game = null;
                gameId = null;
            }

            if (game == null || string.IsNullOrEmpty(gameId))
            {
                ResetAllLocked();
                return false;
            }
            if (!ReferenceEquals(_game, game)
                || !string.Equals(_gameId, gameId, StringComparison.Ordinal))
            {
                ResetAllLocked();
                _game = game;
                _gameId = gameId;
            }
            return true;
        }

        private static string PlayableZoneId(Zone zone)
        {
            if (zone == null)
            {
                return null;
            }
            try
            {
                if (zone.IsWorldMap() || string.IsNullOrEmpty(zone.ZoneID))
                {
                    return null;
                }
                return zone.ZoneID;
            }
            catch
            {
                return null;
            }
        }

        private static void ClearRestSessionLocked()
        {
            _activeRestSetting = null;
            _restAutoEnabledAtStart = false;
            _restAdvanced = false;
            _restThreatCanceled = false;
        }

        private static void ClearPendingLocked()
        {
            _pending = AutopilotTidyPendingReason.None;
            _pendingRestReason = null;
        }

        private static void ResetAllLocked()
        {
            _game = null;
            _gameId = null;
            ClearRestSessionLocked();
            ClearPendingLocked();
        }
    }

    [HarmonyPatch(typeof(GameObject), nameof(GameObject.PassTurn))]
    internal static class AutopilotTidyPassTurnPatch
    {
        private static string _lastFailure;

        [HarmonyPostfix]
        public static void Postfix(GameObject __instance)
        {
            try
            {
                if (__instance == null
                    || !ReferenceEquals(__instance, The.Player)
                    || !AutopilotTidyScheduler.IsTrackedRestSetting(AutoAct.Setting))
                {
                    return;
                }
                // Vanilla PassTurn discards UseEnergy's bool result. This postfix is the
                // least invasive stable signal that the tracked rest asked the player to
                // pass an action; proving the underlying energy transaction would require
                // a much broader UseEnergy patch.
                AutopilotTidyScheduler.ObservePlayerPassTurn(__instance);
                _lastFailure = null;
            }
            catch (Exception exception)
            {
                AutopilotRuntimeFailureBoundary.ReportOnce(
                    ref _lastFailure,
                    "Tidy rest-turn observation",
                    exception);
            }
        }
    }

    [HarmonyPatch(
        typeof(Physics),
        nameof(Physics.ProcessTakeDamage),
        new Type[] { typeof(Event) })]
    internal static class AutopilotTidyDamageInterruptPatch
    {
        [HarmonyPrefix]
        public static void Prefix(Physics __instance, out bool __state)
        {
            __state = false;
            try
            {
                __state = __instance != null
                    && ReferenceEquals(__instance.ParentObject, The.Player)
                    && AutopilotTidyScheduler.IsTrackedRestSetting(AutoAct.Setting);
            }
            catch
            {
            }
        }

        [HarmonyPostfix]
        public static void Postfix(Event __0, bool __result, bool __state)
        {
            if (!__state || !__result || __0 == null)
            {
                return;
            }
            try
            {
                Damage damage = __0.GetParameter("Damage") as Damage;
                AutopilotTidyScheduler.CancelActiveRestForThreat(
                    damage != null && damage.Amount > 0);
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(
        typeof(AutoAct),
        "set_Setting",
        new Type[] { typeof(string) })]
    internal static class AutopilotTidyAutoActSettingPatch
    {
        private static string _lastFailure;

        [HarmonyPrefix]
        public static void Prefix(string value)
        {
            try
            {
                AutopilotTidyScheduler.ObserveAutoActSettingChange(
                    AutoAct.Setting,
                    value);
                _lastFailure = null;
            }
            catch (Exception exception)
            {
                AutopilotRuntimeFailureBoundary.ReportOnce(
                    ref _lastFailure,
                    "Tidy rest-session observation",
                    exception);
            }
        }
    }

    [HarmonyPatch(
        typeof(AutoAct),
        nameof(AutoAct.CheckHostileInterrupt),
        new Type[] { typeof(bool) })]
    internal static class AutopilotTidyHostileInterruptPatch
    {
        [HarmonyPrefix]
        public static void Prefix(out bool __state)
        {
            __state = false;
            try
            {
                __state = AutopilotTidyScheduler.IsTrackedRestSetting(AutoAct.Setting);
            }
            catch
            {
            }
        }

        [HarmonyPostfix]
        public static void Postfix(bool __result, bool __state)
        {
            try
            {
                AutopilotTidyScheduler.CancelActiveRestForThreat(
                    __state && __result);
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(
        typeof(AutoAct),
        nameof(AutoAct.Interrupt),
        new Type[] { typeof(string), typeof(Cell), typeof(GameObject), typeof(bool) })]
    internal static class AutopilotTidyThreatInterruptPatch
    {
        [HarmonyPrefix]
        public static void Prefix(bool __3)
        {
            if (!__3)
            {
                return;
            }
            try
            {
                AutopilotTidyScheduler.CancelActiveRestForThreat(
                    AutopilotTidyScheduler.IsTrackedRestSetting(AutoAct.Setting));
            }
            catch
            {
            }
        }
    }

    [HarmonyPatch(
        typeof(AutoAct),
        nameof(AutoAct.Interrupt),
        new Type[] { typeof(GameObject), typeof(bool), typeof(bool) })]
    internal static class AutopilotTidyObjectInterruptPatch
    {
        [HarmonyPrefix]
        public static void Prefix(GameObject __0, bool __2)
        {
            if (__0 == null || !__2)
            {
                return;
            }
            try
            {
                AutopilotTidyScheduler.CancelActiveRestForThreat(
                    AutopilotTidyScheduler.IsTrackedRestSetting(AutoAct.Setting));
            }
            catch
            {
            }
        }
    }

}

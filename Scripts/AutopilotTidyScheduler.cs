using System;
using HarmonyLib;
using XRL;
using XRL.Core;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Parts;

namespace QudAutopilot
{
    [Flags]
    internal enum AutopilotTidyPendingReason
    {
        None = 0,
        ZoneChange = 1,
        RestCompleted = 2
    }

    internal static class AutopilotTidyScheduler
    {
        private static readonly object Gate = new object();

        private static XRLGame _game;
        private static string _gameId;
        private static string _lastPlayableZoneId;
        private static bool _zoneTriggersArmed;
        private static string _activeRestSetting;
        private static bool _restAutoEnabledAtStart;
        private static bool _restAdvanced;
        private static bool _restThreatCanceled;
        private static AutopilotTidyPendingReason _pending;
        private static string _pendingZoneReason;
        private static string _pendingRestReason;

        public static void ObserveZoneChange(Zone previous, Zone current)
        {
            bool autoEnabled = IsAutoTriggerEnabled();
            lock (Gate)
            {
                XRLGame game;
                string gameId;
                bool newlyBound;
                if (!TryBindLiveGameLocked(out game, out gameId, out newlyBound))
                {
                    return;
                }

                string previousPlayable = PlayableZoneId(previous);
                if (!string.IsNullOrEmpty(previousPlayable))
                {
                    // The ZoneManager argument is authoritative if this process missed an
                    // earlier callback (for example after a hot reload).
                    _lastPlayableZoneId = previousPlayable;
                }

                string currentPlayable = PlayableZoneId(current);
                if (string.IsNullOrEmpty(currentPlayable))
                {
                    // World-map activation is not itself a tidy trigger. Keep the last local
                    // zone so world -> local can distinguish travel from a same-zone rebuild.
                    return;
                }
                if (newlyBound || !_zoneTriggersArmed)
                {
                    // The first zone callback for a newly observed game may be load/setup.
                    // Establish a baseline even if ZoneManager already had an old object.
                    _lastPlayableZoneId = currentPlayable;
                    return;
                }
                if (string.IsNullOrEmpty(_lastPlayableZoneId))
                {
                    // First playable zone observed during load is a baseline, not a change.
                    _lastPlayableZoneId = currentPlayable;
                    return;
                }
                if (string.Equals(
                    _lastPlayableZoneId,
                    currentPlayable,
                    StringComparison.Ordinal))
                {
                    return;
                }

                string from = _lastPlayableZoneId;
                _lastPlayableZoneId = currentPlayable;
                if (The.Player == null || !autoEnabled)
                {
                    return;
                }

                _pending |= AutopilotTidyPendingReason.ZoneChange;
                _pendingZoneReason = "zone change " + from + " -> " + currentPlayable;
            }
        }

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
                XRLGame game;
                string gameId;
                bool newlyBound;
                if (!TryBindLiveGameLocked(out game, out gameId, out newlyBound))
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
                    _pending |= AutopilotTidyPendingReason.RestCompleted;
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
                XRLGame game;
                string gameId;
                bool newlyBound;
                if (!TryBindLiveGameLocked(out game, out gameId, out newlyBound)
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
                _pending &= ~AutopilotTidyPendingReason.RestCompleted;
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
                // retain a zone/rest occurrence that could run after it is re-enabled.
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
                XRLGame game;
                string gameId;
                bool newlyBound;
                if (!TryBindLiveGameLocked(out game, out gameId, out newlyBound))
                {
                    return;
                }

                string actorZone = PlayableZoneId(actor == null ? null : actor.CurrentZone);
                if (string.IsNullOrEmpty(_lastPlayableZoneId)
                    && !string.IsNullOrEmpty(actorZone))
                {
                    _lastPlayableZoneId = actorZone;
                }
                if (actor != null)
                {
                    try
                    {
                        _zoneTriggersArmed = actor.IsPlayer();
                    }
                    catch
                    {
                        _zoneTriggersArmed = false;
                    }
                }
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
                string zoneReason = _pendingZoneReason;
                string restReason = _pendingRestReason;
                ClearPendingLocked();

                if (!playable || !autoActIdle)
                {
                    reason = null;
                }
                else if (pending == AutopilotTidyPendingReason.ZoneChange)
                {
                    reason = zoneReason;
                }
                else if (pending == AutopilotTidyPendingReason.RestCompleted)
                {
                    reason = restReason;
                }
                else
                {
                    reason = (zoneReason ?? "zone change")
                        + "; "
                        + (restReason ?? "rest completed");
                }
            }

            // Pending is removed before any automation call. A closed settings/safety gate,
            // invalid actor, exception, or hostile therefore skips this occurrence instead of
            // quietly running later in a different context.
            if (!string.IsNullOrEmpty(reason)
                && AutopilotOption.IsAutoTidyAfterZoneOrRest)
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
                return AutopilotOption.IsAutoTidyAfterZoneOrRest;
            }
            catch
            {
                return false;
            }
        }

        private static bool TryBindLiveGameLocked(
            out XRLGame game,
            out string gameId,
            out bool newlyBound)
        {
            game = null;
            gameId = null;
            newlyBound = false;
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
                newlyBound = true;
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
            _pendingZoneReason = null;
            _pendingRestReason = null;
        }

        private static void ResetAllLocked()
        {
            _game = null;
            _gameId = null;
            _lastPlayableZoneId = null;
            _zoneTriggersArmed = false;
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

    [HarmonyPatch(typeof(ZoneManager))]
    internal static class AutopilotTidyZonePatch
    {
        private static string _lastFailure;

        [HarmonyPrefix]
        [HarmonyPatch("SetActiveZone", new Type[] { typeof(Zone) })]
        public static void Prefix(ZoneManager __instance, out Zone __state)
        {
            __state = null;
            try
            {
                __state = __instance == null ? null : __instance.ActiveZone;
            }
            catch
            {
            }
        }

        [HarmonyPostfix]
        [HarmonyPatch("SetActiveZone", new Type[] { typeof(Zone) })]
        public static void Postfix(Zone __result, Zone __state)
        {
            try
            {
                AutopilotTidyScheduler.ObserveZoneChange(__state, __result);
                _lastFailure = null;
            }
            catch (Exception exception)
            {
                AutopilotRuntimeFailureBoundary.ReportOnce(
                    ref _lastFailure,
                    "Tidy zone-change observation",
                    exception);
            }
        }
    }
}

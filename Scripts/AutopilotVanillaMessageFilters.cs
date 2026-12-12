using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using XRL;
using XRL.UI;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    [HasOptionFlagUpdate]
    internal static class AutopilotVanillaMessageOptions
    {
        private static bool _initialized;
        private static bool _masterEnabled;
        private static bool _hideRoutineWatervine;
        private static bool _deduplicateBlockedPath;
        private static bool _hideCompanionChatter;

        public static bool HideRoutineWatervine
        {
            get
            {
                EnsureInitialized();
                return _masterEnabled && _hideRoutineWatervine;
            }
        }

        public static bool DeduplicateBlockedPath
        {
            get
            {
                EnsureInitialized();
                return _masterEnabled && _deduplicateBlockedPath;
            }
        }

        public static bool HideCompanionChatter
        {
            get
            {
                EnsureInitialized();
                return _masterEnabled && _hideCompanionChatter;
            }
        }

        [OptionFlagUpdate]
        public static void Refresh()
        {
            bool master = false;
            bool watervine = false;
            bool blockedPath = false;
            bool companionChatter = false;
            try
            {
                master = IsYes(Options.GetOption(AutopilotOption.Enabled, "Yes"));
                watervine = IsYes(Options.GetOption(
                    AutopilotOption.HideRoutineWatervinePassBy,
                    "No"));
                blockedPath = IsYes(Options.GetOption(
                    AutopilotOption.DeduplicateBlockedPathMessages,
                    "No"));
                companionChatter = IsYes(Options.GetOption(
                    AutopilotOption.HideCompanionChatter,
                    "No"));
            }
            catch
            {
                // Options are a UI/runtime convenience. If they cannot be read, vanilla
                // messages remain untouched.
                master = false;
                watervine = false;
                blockedPath = false;
                companionChatter = false;
            }

            _masterEnabled = master;
            _hideRoutineWatervine = watervine;
            _deduplicateBlockedPath = blockedPath;
            _hideCompanionChatter = companionChatter;
            _initialized = true;
            if (!master || !blockedPath)
            {
                AutopilotVanillaMessageFilters.ResetBlockedPathWindow();
            }
        }

        private static void EnsureInitialized()
        {
            if (!_initialized)
            {
                Refresh();
            }
        }

        private static bool IsYes(string value)
        {
            return string.Equals(value, "Yes", StringComparison.OrdinalIgnoreCase);
        }
    }

    internal struct AutopilotBlockedMessageContextState
    {
        public GameObject PreviousBlocker;
        public GameObject PreviousMover;
    }

    internal static class AutopilotVanillaMessageFilters
    {
        internal const long BlockedPathWindowTurns = 3L;
        internal const string BlockedPathPrefix = "The way is blocked by ";

        private static readonly object BlockedPathGate = new object();

        [ThreadStatic]
        private static GameObject _currentBlocker;

        [ThreadStatic]
        private static GameObject _currentMover;

        private static WeakReference _lastBlocker;
        private static WeakReference _lastMover;
        private static string _lastGameId;
        private static string _lastZoneId;
        private static string _lastMessage;
        private static long _lastTurn = long.MinValue;

        public static bool ShouldHideRoutineWatervine(GameObject obj)
        {
            if (!AutopilotVanillaMessageOptions.HideRoutineWatervine || obj == null)
            {
                return false;
            }

            try
            {
                // Exact blueprint only: Gnawed/Chiliad/Bloody/other descendants may carry
                // quest or discovery meaning and remain in the vanilla pass-by list.
                return string.Equals(obj.Blueprint, "Watervine", StringComparison.Ordinal)
                    && !obj.HasProperty("SeenMessage")
                    && !obj.IsImportant()
                    && obj.Brain == null;
            }
            catch
            {
                return false;
            }
        }

        public static void BeginBlockedPathContext(
            Physics physics,
            ObjectEnteringCellEvent e,
            out AutopilotBlockedMessageContextState state)
        {
            state = new AutopilotBlockedMessageContextState
            {
                PreviousBlocker = _currentBlocker,
                PreviousMover = _currentMover
            };

            if (!AutopilotVanillaMessageOptions.DeduplicateBlockedPath)
            {
                return;
            }

            try
            {
                _currentBlocker = physics == null ? null : physics.ParentObject;
                _currentMover = e == null ? null : e.Object;
            }
            catch
            {
                _currentBlocker = null;
                _currentMover = null;
            }
        }

        public static void EndBlockedPathContext(AutopilotBlockedMessageContextState state)
        {
            _currentBlocker = state.PreviousBlocker;
            _currentMover = state.PreviousMover;
        }

        public static void AddBlockedPathMessage(
            string message,
            string color,
            bool capitalize)
        {
            bool suppress = false;
            try
            {
                suppress = ShouldSuppressBlockedPathMessage(
                    message,
                    _currentBlocker,
                    _currentMover);
            }
            catch
            {
                suppress = false;
            }

            if (!suppress)
            {
                IComponent<GameObject>.AddPlayerMessage(message, color, capitalize);
            }
        }

        internal static bool ShouldSuppressBlockedPathMessage(
            string message,
            GameObject blocker,
            GameObject mover)
        {
            if (!AutopilotVanillaMessageOptions.DeduplicateBlockedPath
                || string.IsNullOrEmpty(message)
                || !message.StartsWith(BlockedPathPrefix, StringComparison.Ordinal)
                || blocker == null
                || mover == null)
            {
                return false;
            }

            string gameId;
            string zoneId;
            long turn;
            try
            {
                if (!mover.IsPlayer() || !ReferenceEquals(mover, The.Player))
                {
                    return false;
                }
                XRLGame game = The.Game;
                Cell cell = mover.CurrentCell;
                gameId = game == null ? null : game.GameID;
                zoneId = cell == null || cell.ParentZone == null
                    ? null
                    : cell.ParentZone.ZoneID;
                turn = game == null ? long.MinValue : game.Turns;
            }
            catch
            {
                return false;
            }

            if (string.IsNullOrEmpty(gameId)
                || string.IsNullOrEmpty(zoneId)
                || turn == long.MinValue)
            {
                return false;
            }

            lock (BlockedPathGate)
            {
                bool sameContext = WeakReferenceMatches(_lastBlocker, blocker)
                    && WeakReferenceMatches(_lastMover, mover)
                    && string.Equals(gameId, _lastGameId, StringComparison.Ordinal)
                    && string.Equals(zoneId, _lastZoneId, StringComparison.Ordinal)
                    && string.Equals(message, _lastMessage, StringComparison.Ordinal)
                    && turn >= _lastTurn
                    && turn - _lastTurn <= BlockedPathWindowTurns;
                if (sameContext)
                {
                    // The window is measured from the last displayed line, not from the last
                    // suppressed attempt, so a long run still emits a sparse reminder.
                    return true;
                }

                _lastBlocker = new WeakReference(blocker);
                _lastMover = new WeakReference(mover);
                _lastGameId = gameId;
                _lastZoneId = zoneId;
                _lastMessage = message;
                _lastTurn = turn;
                return false;
            }
        }

        public static void ResetBlockedPathWindow()
        {
            lock (BlockedPathGate)
            {
                _lastBlocker = null;
                _lastMover = null;
                _lastGameId = null;
                _lastZoneId = null;
                _lastMessage = null;
                _lastTurn = long.MinValue;
            }
        }

        private static bool WeakReferenceMatches(
            WeakReference reference,
            GameObject value)
        {
            return reference != null && ReferenceEquals(reference.Target, value);
        }
    }

    /// <summary>
    /// Vanilla Preacher recites lines on a timer or trigger; several Pets of Harvest Dawn
    /// companions use it for unprompted remarks. Dialog=true is the conversation path and
    /// is never touched, and only the player's own followers are silenced.
    /// </summary>
    // PreacherHomily(bool) forwards to this overload, so patching it covers both.
    [HarmonyPatch(typeof(Preacher), nameof(Preacher.PreacherHomily), new Type[] { typeof(GameObject), typeof(bool) })]
    internal static class AutopilotCompanionChatterPatch
    {
        public static bool Prefix(Preacher __instance, bool Dialog)
        {
            try
            {
                if (Dialog || !AutopilotVanillaMessageOptions.HideCompanionChatter)
                {
                    return true;
                }
                GameObject speaker = __instance?.ParentObject;
                return speaker == null || speaker.IsPlayer() || !speaker.IsPlayerLed();
            }
            catch
            {
                return true;
            }
        }
    }

    [HarmonyPatch(typeof(Physics), "SkipInPassingBy")]
    internal static class AutopilotWatervinePassByPatch
    {
        [HarmonyPostfix]
        public static void Postfix(GameObject obj, ref bool __result)
        {
            if (__result)
            {
                return;
            }
            try
            {
                if (AutopilotVanillaMessageFilters.ShouldHideRoutineWatervine(obj))
                {
                    __result = true;
                }
            }
            catch
            {
                // Fail open to the original pass-by list.
            }
        }
    }

    [HarmonyPatch(
        typeof(Physics),
        nameof(Physics.HandleEvent),
        new Type[] { typeof(ObjectEnteringCellEvent) })]
    internal static class AutopilotBlockedPathMessagePatch
    {
        [HarmonyPrefix]
        public static void Prefix(
            Physics __instance,
            ObjectEnteringCellEvent E,
            out AutopilotBlockedMessageContextState __state)
        {
            AutopilotVanillaMessageFilters.BeginBlockedPathContext(
                __instance,
                E,
                out __state);
        }

        [HarmonyFinalizer]
        public static Exception Finalizer(
            Exception __exception,
            AutopilotBlockedMessageContextState __state)
        {
            AutopilotVanillaMessageFilters.EndBlockedPathContext(__state);
            return __exception;
        }

        [HarmonyTranspiler]
        public static IEnumerable<CodeInstruction> Transpiler(
            IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> original = new List<CodeInstruction>(instructions);
            try
            {
                int anchor = -1;
                int anchorCount = 0;
                for (int i = 0; i < original.Count; i++)
                {
                    if (original[i].opcode == OpCodes.Ldstr
                        && string.Equals(
                            original[i].operand as string,
                            AutopilotVanillaMessageFilters.BlockedPathPrefix,
                            StringComparison.Ordinal))
                    {
                        anchor = i;
                        anchorCount++;
                    }
                }
                if (anchorCount != 1)
                {
                    throw new InvalidOperationException(
                        "expected exactly one ordinary blocked-path string anchor, found "
                        + anchorCount);
                }

                int callIndex = -1;
                MethodInfo originalCall = null;
                int searchEnd = Math.Min(original.Count, anchor + 65);
                for (int i = anchor + 1; i < searchEnd; i++)
                {
                    MethodInfo method = original[i].operand as MethodInfo;
                    if ((original[i].opcode == OpCodes.Call
                            || original[i].opcode == OpCodes.Callvirt)
                        && method != null
                        && IsAddPlayerMessage(method))
                    {
                        callIndex = i;
                        originalCall = method;
                        break;
                    }
                }
                if (callIndex < 0 || originalCall == null)
                {
                    throw new InvalidOperationException(
                        "ordinary blocked-path AddPlayerMessage call was not found");
                }

                MethodInfo replacement = AccessTools.Method(
                    typeof(AutopilotVanillaMessageFilters),
                    nameof(AutopilotVanillaMessageFilters.AddBlockedPathMessage),
                    new Type[] { typeof(string), typeof(string), typeof(bool) });
                if (replacement == null)
                {
                    throw new MissingMethodException(
                        typeof(AutopilotVanillaMessageFilters).FullName,
                        nameof(AutopilotVanillaMessageFilters.AddBlockedPathMessage));
                }

                // Same three-argument void signature: replace only the call operand, preserving
                // labels/exception blocks and avoiding stack-shape changes.
                original[callIndex].opcode = OpCodes.Call;
                original[callIndex].operand = replacement;
                return original;
            }
            catch (Exception exception)
            {
                try
                {
                    MetricsManager.LogError(
                        "Qud Autopilot blocked-path message patch was not applied; vanilla behavior is preserved.",
                        exception);
                }
                catch
                {
                }
                return original;
            }
        }

        private static bool IsAddPlayerMessage(MethodInfo method)
        {
            if (method == null
                || method.Name != "AddPlayerMessage"
                || method.ReturnType != typeof(void))
            {
                return false;
            }
            ParameterInfo[] parameters = method.GetParameters();
            return parameters.Length == 3
                && parameters[0].ParameterType == typeof(string)
                && parameters[1].ParameterType == typeof(string)
                && parameters[2].ParameterType == typeof(bool);
        }
    }
}

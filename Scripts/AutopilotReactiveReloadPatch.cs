using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using HarmonyLib;
using XRL.Core;
using XRL.UI;
using XRL.World;

namespace QudAutopilot
{
    [HarmonyPatch(typeof(XRLCore))]
    [HarmonyPatch(nameof(XRLCore.PlayerTurn))]
    internal static class AutopilotReactiveReloadPatch
    {
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            CodeMatcher matcher = new CodeMatcher(instructions);

            matcher.Start().MatchEndForward(new CodeMatch[]
            {
                new CodeMatch(OpCodes.Ldloc_S),
                new CodeMatch(OpCodes.Ldstr, "CmdReload"),
                new CodeMatch(OpCodes.Call, AccessTools.Method(
                    typeof(string),
                    "op_Equality",
                    new Type[] { typeof(string), typeof(string) })),
                new CodeMatch(OpCodes.Brtrue)
            });

            if (matcher.IsInvalid)
            {
                AutopilotLog.Warn("Reactive reload patch could not find CmdReload branch.");
                return instructions;
            }

            Label reloadLabel = (Label)matcher.Operand;

            CodeMatch[] reloadWarning = new CodeMatch[]
            {
                new CodeMatch(OpCodes.Ldloc_S),
                new CodeMatch(OpCodes.Brtrue_S),

                new CodeMatch(OpCodes.Ldnull),
                new CodeMatch(OpCodes.Br_S),

                new CodeMatch(OpCodes.Ldloc_S),
                new CodeMatch(OpCodes.Ldstr, "NoAmmoSound"),
                new CodeMatch(OpCodes.Ldnull),
                new CodeMatch(OpCodes.Call, AccessTools.Method(
                    typeof(GameObject),
                    nameof(GameObject.GetSoundTag),
                    new Type[] { typeof(string), typeof(string) })),

                new CodeMatch(OpCodes.Ldc_R4, 0.0f),
                new CodeMatch(OpCodes.Ldc_R4, 1f),
                new CodeMatch(OpCodes.Ldc_R4, 1f),
                new CodeMatch(OpCodes.Ldc_I4_0),
                new CodeMatch(OpCodes.Ldc_R4, 0.0f),
                new CodeMatch(OpCodes.Call, AccessTools.Method(
                    typeof(SoundManager),
                    nameof(SoundManager.PlaySound),
                    new Type[] { typeof(string), typeof(float), typeof(float), typeof(float), typeof(SoundRequest.SoundEffectType), typeof(float) })),
                new CodeMatch(OpCodes.Ldloc_S),
                new CodeMatch(OpCodes.Dup),
                new CodeMatch(OpCodes.Brtrue_S),

                new CodeMatch(OpCodes.Pop),
                new CodeMatch(OpCodes.Ldstr, "You need to reload! ("),
                new CodeMatch(OpCodes.Ldstr, "CmdReload"),
                new CodeMatch(OpCodes.Ldsfld, AccessTools.Field(
                    typeof(Options),
                    nameof(Options.ModernUI))),
                new CodeMatch(OpCodes.Ldc_I4_0),
                new CodeMatch(OpCodes.Ldc_I4_3),
                new CodeMatch(OpCodes.Ldc_I4_0),
                new CodeMatch(OpCodes.Call, AccessTools.Method(
                    typeof(ControlManager),
                    nameof(ControlManager.getCommandInputDescription),
                    new Type[] { typeof(string), typeof(bool), typeof(bool), typeof(ControlManager.InputDeviceType), typeof(bool) })),
                new CodeMatch(OpCodes.Ldstr, ")"),
                new CodeMatch(OpCodes.Call, AccessTools.Method(
                    typeof(string),
                    nameof(string.Concat),
                    new Type[] { typeof(string), typeof(string), typeof(string) })),

                new CodeMatch(OpCodes.Ldc_I4_1),
                new CodeMatch(OpCodes.Ldc_I4_1),
                new CodeMatch(OpCodes.Ldc_I4_1),
                new CodeMatch(OpCodes.Call, AccessTools.Method(
                    typeof(Popup),
                    nameof(Popup.ShowFail),
                    new Type[] { typeof(string), typeof(bool), typeof(bool), typeof(bool) }))
            };

            matcher.Start().MatchStartForward(reloadWarning);
            if (matcher.IsInvalid)
            {
                AutopilotLog.Warn("Reactive reload patch could not find no-ammo warning block.");
                return instructions;
            }

            matcher.Insert(new CodeInstruction[]
            {
                new CodeInstruction(OpCodes.Call, AccessTools.Method(typeof(AutopilotReactiveReloadPatch), nameof(ShouldReactiveReload))),
                new CodeInstruction(OpCodes.Brtrue, reloadLabel)
            });

            AutopilotLog.Info("Reactive reload patch installed.");
            return matcher.InstructionEnumeration();
        }

        public static bool ShouldReactiveReload()
        {
            if (!AutopilotFeatureGate.CanRun(AutopilotFeature.ReactiveReload, XRL.The.Player))
            {
                return false;
            }
            bool enabled = AutopilotOption.IsReloadModule && AutopilotOption.IsReactiveReload;
            if (enabled)
            {
                AutopilotLog.Info("Reactive reload redirected empty-weapon warning to reload command.");
            }
            return enabled;
        }
    }
}

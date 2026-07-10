using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using XRL.World;
using XRL.World.Parts;

namespace QudAutopilot
{
    internal static class AutopilotCookingHints
    {
        public static string AppendCookingHint(string label, GameObject ingredient)
        {
            if (!AutopilotOption.IsEnabled || !AutopilotOption.IsCookingIngredientHints)
            {
                return label;
            }

            string hint = GetCookingHint(ingredient);
            if (string.IsNullOrEmpty(hint))
            {
                return label;
            }

            return label + " {{K|-}} {{rules|" + hint + "}}";
        }

        private static string GetCookingHint(GameObject ingredient)
        {
            if (ingredient == null)
            {
                return string.Empty;
            }

            try
            {
                GetShortDescriptionEvent descriptionEvent = new GetShortDescriptionEvent();
                PreparedCookingIngredient prepared = ingredient.GetPart<PreparedCookingIngredient>();
                if (prepared != null)
                {
                    prepared.HandleEvent(descriptionEvent);
                    return Simplify(descriptionEvent.Postfix.ToString());
                }

                LiquidVolume liquid = ingredient.LiquidVolume;
                if (liquid != null)
                {
                    liquid.HandleEvent(descriptionEvent);
                    return Simplify(descriptionEvent.Postfix.ToString());
                }
            }
            catch (Exception exception)
            {
                AutopilotLog.Debug("Cooking hint failed for " + AutopilotItemFacts.Describe(ingredient) + ": " + exception.Message);
            }

            return string.Empty;
        }

        private static string Simplify(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            string cleaned = text.Replace('\n', ' ').Replace('\r', ' ').Trim();
            int starts = cleaned.IndexOf("Adds ", StringComparison.OrdinalIgnoreCase);
            int ends = cleaned.IndexOf(" to cooked meals.", StringComparison.OrdinalIgnoreCase);
            if (starts >= 0 && ends > starts)
            {
                cleaned = cleaned.Substring(starts + 5, ends - starts - 5).Trim();
            }
            if (cleaned.Length == 0)
            {
                return string.Empty;
            }

            if (char.IsLower(cleaned[0]))
            {
                cleaned = char.ToUpperInvariant(cleaned[0]) + cleaned.Substring(1);
            }
            return cleaned;
        }
    }

    [HarmonyPatch(typeof(Campfire), nameof(Campfire.CookFromIngredients), new Type[] { typeof(bool) })]
    internal static class AutopilotCampfireCookFromIngredientsPatch
    {
        public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            List<CodeInstruction> codes = new List<CodeInstruction>(instructions);
            FieldInfo item2Field = AccessTools.Field(typeof(ValueTuple<int, GameObject, string>), "Item2");
            FieldInfo item3Field = AccessTools.Field(typeof(ValueTuple<int, GameObject, string>), "Item3");
            MethodInfo concat3 = AccessTools.Method(typeof(string), nameof(string.Concat), new Type[] { typeof(string), typeof(string), typeof(string) });
            MethodInfo appendHint = AccessTools.Method(typeof(AutopilotCookingHints), nameof(AutopilotCookingHints.AppendCookingHint));

            object ingredientLocal = null;
            object nameLocal = null;
            for (int i = 0; i < codes.Count; i++)
            {
                CodeInstruction code = codes[i];
                if (code.opcode == OpCodes.Ldfld && Equals(code.operand, item2Field) && i + 1 < codes.Count && IsStoreLocal(codes[i + 1]))
                {
                    ingredientLocal = codes[i + 1].operand;
                }
                if (code.opcode == OpCodes.Ldfld && Equals(code.operand, item3Field) && i + 1 < codes.Count && IsStoreLocal(codes[i + 1]))
                {
                    nameLocal = codes[i + 1].operand;
                }
            }

            if (ingredientLocal == null || nameLocal == null)
            {
                return codes;
            }

            List<CodeInstruction> patched = new List<CodeInstruction>(codes.Count + 4);
            for (int i = 0; i < codes.Count; i++)
            {
                patched.Add(codes[i]);
                if (IsLoadLocal(codes[i], nameLocal)
                    && i + 2 < codes.Count
                    && IsLoadLocal(codes[i + 1])
                    && codes[i + 2].Calls(concat3))
                {
                    patched.Add(new CodeInstruction(OpCodes.Ldloc_S, ingredientLocal));
                    patched.Add(new CodeInstruction(OpCodes.Call, appendHint));
                }
            }

            return patched;
        }

        private static bool IsStoreLocal(CodeInstruction instruction)
        {
            return instruction.opcode == OpCodes.Stloc
                || instruction.opcode == OpCodes.Stloc_S
                || instruction.opcode == OpCodes.Stloc_0
                || instruction.opcode == OpCodes.Stloc_1
                || instruction.opcode == OpCodes.Stloc_2
                || instruction.opcode == OpCodes.Stloc_3;
        }

        private static bool IsLoadLocal(CodeInstruction instruction)
        {
            return instruction.opcode == OpCodes.Ldloc
                || instruction.opcode == OpCodes.Ldloc_S
                || instruction.opcode == OpCodes.Ldloc_0
                || instruction.opcode == OpCodes.Ldloc_1
                || instruction.opcode == OpCodes.Ldloc_2
                || instruction.opcode == OpCodes.Ldloc_3;
        }

        private static bool IsLoadLocal(CodeInstruction instruction, object local)
        {
            if (!IsLoadLocal(instruction))
            {
                return false;
            }
            if (instruction.operand != null)
            {
                return Equals(instruction.operand, local);
            }

            LocalBuilder builder = local as LocalBuilder;
            if (builder == null)
            {
                return false;
            }

            if (instruction.opcode == OpCodes.Ldloc_0)
            {
                return builder.LocalIndex == 0;
            }
            if (instruction.opcode == OpCodes.Ldloc_1)
            {
                return builder.LocalIndex == 1;
            }
            if (instruction.opcode == OpCodes.Ldloc_2)
            {
                return builder.LocalIndex == 2;
            }
            if (instruction.opcode == OpCodes.Ldloc_3)
            {
                return builder.LocalIndex == 3;
            }
            return false;
        }
    }
}

using System.Text.RegularExpressions;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using QudAutopilot;
using XRL;
using XRL.Messages;
using XRL.UI;
using XRL.World;
using XRL.World.Capabilities;
using XRL.World.Parts;

namespace Batch8AHarness
{
    internal static class Program
    {
        private const int ExpectedAssertions = 53;
        private static int _passed;
        private static string _root;

        private static int Main(string[] args)
        {
            try
            {
                _root = args.Length > 0
                    ? Path.GetFullPath(args[0])
                    : Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../"));

                TestDirectionAndMoveShape();
                TestRuntimeGates();
                TestTargetBoundary();
                TestToolBoundary();
                TestVanillaEquipBoundary();
                TestSourceBoundaries();

                Require(_passed == ExpectedAssertions,
                    "Expected " + ExpectedAssertions + " assertions, observed " + _passed + ".");
                Console.WriteLine("Batch 8A harness: " + _passed + "/" + ExpectedAssertions
                    + " assertions passed.");
                return 0;
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("Batch 8A harness failed after " + _passed + " assertion(s):");
                Console.Error.WriteLine(exception);
                return 1;
            }
        }

        private static void TestDirectionAndMoveShape()
        {
            Check(new[] { "N", "NE", "E", "SE", "S", "SW", "W", "NW" }
                    .All(AutopilotAutoDigging.IsHorizontalDirection),
                "all eight horizontal player directions are accepted");
            Check(new[] { null, string.Empty, "U", "D", "n", "CmdMoveN", "?" }
                    .All(value => !AutopilotAutoDigging.IsHorizontalDirection(value)),
                "vertical, command-name, lower-case, empty, and unknown directions are rejected");

            Context context = ReadyContext();
            MoveArgs move = MoveArgs.Default();
            List<Func<MoveArgs, MoveArgs>> mutations = new List<Func<MoveArgs, MoveArgs>>
            {
                value => { value.Forced = true; return value; },
                value => { value.System = true; return value; },
                value => { value.IgnoreGravity = true; return value; },
                value => { value.NoStack = true; return value; },
                value => { value.AllowDashing = false; return value; },
                value => { value.DoConfirmations = false; return value; },
                value => { value.Dragging = new GameObject(); return value; },
                value => { value.Actor = context.Actor; return value; },
                value => { value.NearestAvailable = true; return value; },
                value => { value.EnergyCost = 1000; return value; },
                value => { value.Type = "Move"; return value; },
                value => { value.MoveSpeed = 100; return value; },
                value => { value.Peaceful = true; return value; },
                value => { value.IgnoreMobility = true; return value; },
                value => { value.ForceSwap = new GameObject(); return value; },
                value => { value.Ignore = new GameObject(); return value; },
                value => { value.CallDepth = 1; return value; }
            };
            bool allPassThrough = true;
            for (int i = 0; i < mutations.Count; i++)
            {
                bool ignored;
                allPassThrough &= Invoke(context.Actor, mutations[i](move), out ignored);
            }
            Check(allPassThrough && context.Actor.AutoEquipCalls == 0,
                "every non-default Move argument bypasses auto-dig without an equip attempt");
        }

        private static void TestRuntimeGates()
        {
            Context context = ReadyContext();
            AutopilotOption.IsEnabled = false;
            Check(Continues(context), "master switch off preserves original Move");

            context = ReadyContext();
            AutopilotOption.IsAutoDigging = false;
            Check(Continues(context), "auto-dig toggle off preserves original Move");

            context = ReadyContext();
            AutopilotFeatureGate.Result = false;
            Check(Continues(context), "closed gameplay feature gate preserves original Move");

            context = ReadyContext();
            The.Player = new GameObject { Player = true };
            Check(Continues(context), "a player-like object that is not The.Player is ignored");

            context = ReadyContext();
            context.Actor.Player = false;
            Check(Continues(context), "a non-player actor is ignored");

            context = ReadyContext();
            AutoAct.Active = true;
            Check(Continues(context), "active AutoAct is excluded even on the no-out Move overload");

            context = ReadyContext();
            AutoAct.Action = new object();
            Check(Continues(context), "an ongoing AutoAct action is excluded");

            context = ReadyContext();
            AutoAct.Attacking = true;
            Check(Continues(context), "calculated AutoAct attack movement is excluded");

            context = ReadyContext();
            Options.DigOnMove = false;
            Check(Continues(context), "vanilla DigOnMove off prevents assistance");

            context = ReadyContext();
            context.Actor.AddTestPart(new Digging());
            Check(Continues(context) && context.Actor.AutoEquipCalls == 0,
                "an actor that already has vanilla Digging proceeds directly to vanilla Move");
        }

        private static void TestTargetBoundary()
        {
            Context context = ReadyContext();
            context.Actor.CurrentCell.Neighbors.Clear();
            Check(Continues(context), "missing adjacent cell preserves original Move");

            context = ReadyContext();
            context.Target.Objects.Clear();
            Check(Continues(context), "empty adjacent cell is not a dig target");

            context = ReadyContext();
            context.Wall.Wall = false;
            Check(Continues(context), "Diggable tag without a vanilla wall is rejected");

            context = ReadyContext();
            context.Wall.Diggable = false;
            Check(Continues(context), "an indestructible wall is rejected");

            context = ReadyContext();
            context.Wall.Solid = false;
            Check(Continues(context), "a wall not solid for this actor is rejected");

            context = ReadyContext();
            context.Target.Objects.Add(new GameObject { Creature = true });
            Check(Continues(context), "any creature in the target cell prevents auto-equip");

            context = ReadyContext();
            context.Wall.AddTestPart(new Door());
            Check(Continues(context), "a Door is not reclassified as a digging bump");
        }

        private static void TestToolBoundary()
        {
            Context context = ReadyContext(includeTool: false);
            Check(Continues(context), "no digging tool preserves original Move");

            context = ReadyContext(includeTool: false);
            GameObject nestedOwner = new GameObject();
            AddTool(context.Actor, directOwner: nestedOwner);
            Check(Continues(context), "a nested-container tool is outside direct inventory scope");

            context = ReadyContext(includeTool: false);
            GameObject hidden = AddTool(context.Actor);
            hidden.Hidden = true;
            Check(Continues(context), "HiddenInInventory tools are excluded");

            context = ReadyContext(includeTool: false);
            GameObject invalid = AddTool(context.Actor);
            invalid.Valid = false;
            Check(Continues(context), "invalid tool objects are excluded");

            context = ReadyContext(includeTool: false);
            GameObject missingDrill = AddTool(context.Actor);
            missingDrill = ReplaceTool(context, includeDrill: false, includeDiggingTool: true, includeMelee: true);
            Check(Continues(context), "a DiggingTool without Drill is excluded");

            context = ReadyContext(includeTool: false);
            ReplaceTool(context, includeDrill: true, includeDiggingTool: false, includeMelee: true);
            Check(Continues(context), "a Drill without DiggingTool is excluded");

            context = ReadyContext(includeTool: false);
            ReplaceTool(context, includeDrill: true, includeDiggingTool: true, includeMelee: false);
            Check(Continues(context), "a non-melee Drill is excluded");

            context = ReadyContext(includeTool: false);
            GameObject unknown = AddTool(context.Actor);
            unknown.GetPart<Examiner>().Status = 1;
            Check(Continues(context), "an unidentified Examiner-backed tool is excluded");

            context = ReadyContext(includeTool: false);
            GameObject unknownWithoutExaminer = ReplaceTool(
                context,
                includeDrill: true,
                includeDiggingTool: true,
                includeMelee: true,
                includeExaminer: false);
            unknownWithoutExaminer.EpistemicStatus = 1;
            Check(Continues(context), "an unidentified tool without Examiner is excluded");

            context = ReadyContext(includeTool: false);
            GameObject unready = AddTool(context.Actor);
            unready.GetPart<Drill>().Ready = false;
            Check(Continues(context), "vanilla Drill readiness false prevents auto-equip");

            context = ReadyContext();
            Drill drill = context.Tool.GetPart<Drill>();
            bool result;
            bool continueOriginal = Invoke(context.Actor, MoveArgs.Default(), out result);
            Check(!continueOriginal && drill.ReadyCalls == 1
                && !drill.LastUseCharge && drill.LastIgnoreSubject,
                "backpack readiness uses non-consuming vanilla IsReady with only subject ignored");

            context = ReadyContext();
            context.Tool.EpistemicStatus = 0;
            context.Tool.GetPart<Examiner>().Status = 2;
            Check(!Continues(context), "Examiner status is the authoritative identification signal when present");

            context = ReadyContext();
            GameObject equipped = context.Tool;
            equipped.InInventory = null;
            equipped.Equipped = context.Actor;
            GameObject found;
            Check(AutopilotAutoDigging.TryFindDiggingTool(context.Actor, out found)
                && ReferenceEquals(found, equipped),
                "status scan can report a ready directly equipped vanilla tool");
        }

        private static void TestVanillaEquipBoundary()
        {
            Context context = ReadyContext();
            bool result;
            bool continueOriginal = Invoke(context.Actor, MoveArgs.Default(), out result);
            Check(!continueOriginal && !result && context.Actor.AutoEquipCalls == 1,
                "first wall bump replaces only this Move call with one AutoEquip attempt");
            Check(ReferenceEquals(context.Actor.LastAutoEquipTarget, context.Tool)
                && !context.Actor.LastForced
                && context.Actor.LastForceHeld
                && !context.Actor.LastSilent,
                "AutoEquip uses vanilla non-forced, force-held, visible-feedback arguments");
            Check(context.Actor.HasPart<Digging>()
                && ReferenceEquals(context.Tool.Equipped, context.Actor)
                && MessageQueue.Count == 1,
                "successful stub transaction leaves only vanilla equipment/Digging state");
            continueOriginal = Invoke(context.Actor, MoveArgs.Default(), out result);
            Check(continueOriginal && context.Actor.AutoEquipCalls == 1,
                "second bump passes through to vanilla Move instead of using a custom token");

            context = ReadyContext();
            context.Actor.AutoEquipResult = false;
            continueOriginal = Invoke(context.Actor, MoveArgs.Default(), out result);
            Check(!continueOriginal && !result && context.Actor.AutoEquipCalls == 1,
                "vanilla AutoEquip false still stops the triggering Move without retry or rollback");

            context = ReadyContext();
            context.Actor.AutoEquipThrows = true;
            continueOriginal = Invoke(context.Actor, MoveArgs.Default(), out result);
            Check(!continueOriginal && !result
                && context.Actor.AutoEquipCalls == 1
                && AutopilotRuntimeFailureBoundary.Reports == 1,
                "AutoEquip exception is fail-stop for this bump and reported once");

            context = ReadyContext();
            AutopilotLog.ThrowInfo = true;
            continueOriginal = Invoke(context.Actor, MoveArgs.Default(), out result);
            Check(!continueOriginal && !result && MessageQueue.Count == 1,
                "post-success external log failure cannot fall through and does not suppress the player hint");

            context = ReadyContext();
            MessageQueue.Throw = true;
            continueOriginal = Invoke(context.Actor, MoveArgs.Default(), out result);
            Check(!continueOriginal && !result && context.Actor.MoveCalls == 0,
                "post-success player-message failure cannot continue the triggering Move");

            context = ReadyContext();
            context.Actor.AutoEquipResult = false;
            AutopilotLog.ThrowDebug = true;
            continueOriginal = Invoke(context.Actor, MoveArgs.Default(), out result);
            Check(!continueOriginal && !result && context.Actor.MoveCalls == 0,
                "post-decline debug logging failure cannot continue the triggering Move");

            context = ReadyContext();
            context.Actor.AutoEquipThrows = true;
            AutopilotRuntimeFailureBoundary.Throw = true;
            continueOriginal = Invoke(context.Actor, MoveArgs.Default(), out result);
            Check(!continueOriginal && !result && context.Actor.MoveCalls == 0,
                "failure-reporter failure after AutoEquip starts still stops the triggering Move");
        }

        private static void TestSourceBoundaries()
        {
            string source = Read("Scripts/AutopilotAutoDigging.cs");
            string router = Read("Scripts/QudAutopilot.cs");
            string plan = Read("Docs/SafetyRefactorPlan.zh-CN.md");

            Check(source.Contains("nameof(XRLCore.PlayerTurn)", StringComparison.Ordinal)
                && source.Contains("HarmonyTranspiler", StringComparison.Ordinal)
                && source.Contains("HarmonyPriority(Priority.Last)", StringComparison.Ordinal)
                && source.Contains("nameof(GameObject.Move)", StringComparison.Ordinal)
                && source.Contains("typeof(int?)", StringComparison.Ordinal)
                && source.Contains("ExpectedDirectMoveCallSites = 12", StringComparison.Ordinal)
                && source.Contains("ManualMoveCallSites = 10", StringComparison.Ordinal),
                "PlayerTurn transpiler validates all twelve no-out calls and wraps only ten direct commands");
            Check(!router.Contains("TryHandleManualMove(Actor, Command", StringComparison.Ordinal)
                && router.Contains("Auto digging (equip tool; bump again)", StringComparison.Ordinal),
                "dead CommandEvent move hook is removed and the menu reports active behavior");
            Check(source.Contains("GetInventoryDirectAndEquipment", StringComparison.Ordinal)
                && source.Contains("ReferenceEquals(item.InInventory, actor)", StringComparison.Ordinal)
                && !source.Contains("GetInventoryAndEquipment()", StringComparison.Ordinal),
                "execution scans direct inventory/equipment and revalidates direct ownership");
            Check(source.Contains("drill.IsReady", StringComparison.Ordinal)
                && source.Contains("UseCharge: false", StringComparison.Ordinal)
                && source.Contains("IgnoreSubject: true", StringComparison.Ordinal)
                && !source.Contains("PathAsBurrower", StringComparison.Ordinal),
                "readiness reuses vanilla without charge use or PathAsBurrower probing");
            Check(source.Contains("obj.IsWall()", StringComparison.Ordinal)
                && source.Contains("obj.IsDiggable()", StringComparison.Ordinal)
                && source.Contains("obj.ConsiderSolidFor(actor)", StringComparison.Ordinal)
                && source.Contains("obj.HasPart<Door>()", StringComparison.Ordinal)
                && !source.Contains("OkayToDamageEvent.Check", StringComparison.Ordinal),
                "first bump performs structural wall checks without firing the future attack veto twice");
            Check(source.Contains("ForceHeld: true", StringComparison.Ordinal)
                && Regex.Matches(source, "actor\\.AutoEquip\\(").Count == 1,
                "there is exactly one vanilla AutoEquip call site and it targets a held weapon slot");
            Check(!source.Contains("AddPart", StringComparison.Ordinal)
                && !source.Contains("RequirePart", StringComparison.Ordinal)
                && !source.Contains("RemovePart", StringComparison.Ordinal)
                && !source.Contains("AddEffect", StringComparison.Ordinal)
                && !source.Contains("AddActivatedAbility", StringComparison.Ordinal)
                && !source.Contains("SetIntProperty", StringComparison.Ordinal),
                "auto-dig creates no custom or caller-managed persistent object state");
            Check(plan.Contains("GameObject.Move", StringComparison.Ordinal)
                && plan.Contains("Combat.AttackObject", StringComparison.Ordinal),
                "authoritative design documents the actual manual vanilla digging chain");

            MethodInfo move = typeof(GameObject).GetMethods(
                    BindingFlags.Public | BindingFlags.Instance)
                .Single(method => method.Name == nameof(GameObject.Move)
                    && method.GetParameters().Length == 18);
            List<CodeInstruction> twelveCalls = Enumerable.Range(0, 12)
                .Select(_ => new CodeInstruction(OpCodes.Callvirt, move))
                .ToList();
            List<CodeInstruction> patched = AutopilotManualAutoDigPlayerTurnPatch
                .Transpiler(twelveCalls)
                .ToList();
            int wrapperCalls = patched.Count(instruction =>
                instruction.operand is MethodInfo method
                && method.Name == nameof(AutopilotAutoDigging.HandlePlayerTurnMove));
            int untouchedMoveCalls = patched.Count(instruction => Equals(instruction.operand, move));
            Check(wrapperCalls == 10 && untouchedMoveCalls == 2,
                "synthetic current-shape IL wraps ten direct commands and preserves two autoattack moves");

            AutopilotLog.WarnCount = 0;
            List<CodeInstruction> drifted = Enumerable.Range(0, 11)
                .Select(_ => new CodeInstruction(OpCodes.Callvirt, move))
                .ToList();
            List<CodeInstruction> failedOpen = AutopilotManualAutoDigPlayerTurnPatch
                .Transpiler(drifted)
                .ToList();
            Check(failedOpen.All(instruction => Equals(instruction.operand, move))
                && AutopilotLog.WarnCount == 1,
                "PlayerTurn call-count drift leaves the complete original IL and emits one warning");
        }

        private static Context ReadyContext(bool includeTool = true)
        {
            AutopilotOption.IsEnabled = true;
            AutopilotOption.IsAutoDigging = true;
            AutopilotFeatureGate.Result = true;
            Options.DigOnMove = true;
            AutoAct.Active = false;
            AutoAct.Action = null;
            AutoAct.Attacking = false;
            AutopilotRuntimeFailureBoundary.Reports = 0;
            AutopilotRuntimeFailureBoundary.Throw = false;
            AutopilotLog.InfoCount = 0;
            AutopilotLog.DebugCount = 0;
            AutopilotLog.WarnCount = 0;
            AutopilotLog.ThrowInfo = false;
            AutopilotLog.ThrowDebug = false;
            MessageQueue.Count = 0;
            MessageQueue.Throw = false;

            Context context = new Context
            {
                Actor = new GameObject { Player = true, Name = "player", CurrentCell = new Cell() },
                Target = new Cell(),
                Wall = new GameObject { Wall = true, Diggable = true, Solid = true, Name = "wall" }
            };
            The.Player = context.Actor;
            context.Actor.CurrentCell.Neighbors["N"] = context.Target;
            context.Target.Objects.Add(context.Wall);
            if (includeTool)
            {
                context.Tool = AddTool(context.Actor);
            }
            return context;
        }

        private static GameObject AddTool(GameObject actor, GameObject directOwner = null)
        {
            GameObject tool = new GameObject
            {
                Name = "pickaxe",
                InInventory = directOwner ?? actor
            };
            tool.AddTestPart(new Drill());
            tool.AddTestPart(new DiggingTool());
            tool.AddTestPart(new MeleeWeapon());
            tool.AddTestPart(new Examiner());
            actor.DirectInventoryAndEquipment.Add(tool);
            return tool;
        }

        private static GameObject ReplaceTool(
            Context context,
            bool includeDrill,
            bool includeDiggingTool,
            bool includeMelee,
            bool includeExaminer = true)
        {
            context.Actor.DirectInventoryAndEquipment.Clear();
            GameObject tool = new GameObject { Name = "test tool", InInventory = context.Actor };
            if (includeDrill) tool.AddTestPart(new Drill());
            if (includeDiggingTool) tool.AddTestPart(new DiggingTool());
            if (includeMelee) tool.AddTestPart(new MeleeWeapon());
            if (includeExaminer) tool.AddTestPart(new Examiner());
            context.Actor.DirectInventoryAndEquipment.Add(tool);
            context.Tool = tool;
            return tool;
        }

        private static bool Continues(Context context)
        {
            bool result;
            return Invoke(context.Actor, MoveArgs.Default(), out result);
        }

        private static bool Invoke(GameObject actor, MoveArgs value, out bool result)
        {
            int moveCalls = actor.MoveCalls;
            result = AutopilotAutoDigging.HandlePlayerTurnMove(
                actor,
                value.Direction,
                value.Forced,
                value.System,
                value.IgnoreGravity,
                value.NoStack,
                value.AllowDashing,
                value.DoConfirmations,
                value.Dragging,
                value.Actor,
                value.NearestAvailable,
                value.EnergyCost,
                value.Type,
                value.MoveSpeed,
                value.Peaceful,
                value.IgnoreMobility,
                value.ForceSwap,
                value.Ignore,
                value.CallDepth);
            return actor.MoveCalls == moveCalls + 1;
        }

        private static string Read(string relative)
        {
            return File.ReadAllText(Path.Combine(_root, relative));
        }

        private static void Check(bool condition, string message)
        {
            Require(condition, "Assertion " + (_passed + 1) + " failed: " + message);
            _passed++;
        }

        private static void Require(bool condition, string message)
        {
            if (!condition)
            {
                throw new InvalidOperationException(message);
            }
        }

        private sealed class Context
        {
            public GameObject Actor;
            public Cell Target;
            public GameObject Wall;
            public GameObject Tool;
        }

        private struct MoveArgs
        {
            public string Direction;
            public bool Forced;
            public bool System;
            public bool IgnoreGravity;
            public bool NoStack;
            public bool AllowDashing;
            public bool DoConfirmations;
            public GameObject Dragging;
            public GameObject Actor;
            public bool NearestAvailable;
            public int? EnergyCost;
            public string Type;
            public int? MoveSpeed;
            public bool Peaceful;
            public bool IgnoreMobility;
            public GameObject ForceSwap;
            public GameObject Ignore;
            public int CallDepth;

            public static MoveArgs Default()
            {
                return new MoveArgs
                {
                    Direction = "N",
                    AllowDashing = true,
                    DoConfirmations = true
                };
            }
        }
    }
}

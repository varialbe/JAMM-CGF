using UndertaleModLib;
using UndertaleModLib.Models;
using UndertaleModLib.Decompiler;
using Underanalyzer.Decompiler;
using Underanalyzer.Decompiler.AST;
using Underanalyzer.Decompiler.ControlFlow;
using static Underanalyzer.IGMInstruction;
using System.Text.RegularExpressions;

namespace Jamm.ModMaker;

/// <summary>Extracts conservative effects from Underanalyzer ASTs.</summary>
internal static class EntryAnalyzer
{
    private static readonly HashSet<string> Pure = new(StringComparer.OrdinalIgnoreCase)
    { "abs", "sign", "min", "max", "clamp", "floor", "ceil", "round", "sqr", "sqrt", "power", "point_distance", "point_direction", "lengthdir_x", "lengthdir_y", "instance_exists", "instance_number", "is_undefined", "real", "string", "string_length", "string_lower", "string_upper", "string_pos", "string_copy", "string_delete", "string_insert", "string_replace", "string_replace_all", "sin", "cos", "tan", "arcsin", "arccos", "arctan", "arctan2", "angle_difference", "make_color_rgb", "make_color_hsv", "array_length", "array_length_1d", "array_length_2d", "array_height_2d", "array_width", "variable_instance_exists", "variable_global_exists", "instance_find", "asset_get_index", "object_is_ancestor", "lerp", "sprite_get_width", "sprite_get_height", "display_get_gui_width", "display_get_gui_height" };
    private static readonly HashSet<string> Queries = new(StringComparer.OrdinalIgnoreCase)
    { "instance_nearest", "instance_furthest", "collision_point", "collision_line", "collision_rectangle", "collision_circle", "collision_ellipse", "instance_place", "place_meeting", "distance_to_object" };
    private static readonly HashSet<string> Rng = new(StringComparer.OrdinalIgnoreCase)
    { "random", "irandom", "random_range", "irandom_range", "choose", "random_set_seed", "randomize", "ds_list_shuffle" };
    private static readonly HashSet<string> Lifecycle = new(StringComparer.OrdinalIgnoreCase)
    { "instance_create", "instance_create_depth", "instance_destroy", "instance_change", "instance_copy", "instance_activate_object", "instance_deactivate_object", "instance_activate_all", "instance_deactivate_all", "instance_activate_region", "instance_deactivate_region" };

    internal static EntryEffects Analyze(UndertaleData data, UndertaleCode code)
    {
        string name = code.Name.Content;
        try
        {
            var context = new DecompileContext(new GlobalDecompileContext(data), code, data.ToolInfo.DecompilerSettings);
            var root = context.DecompileToAST();
            var visitor = new Visitor(data, code, context);
            visitor.Visit(root);
            return visitor.Result(name);
        }
        catch (Exception ex)
        {
            return new(name, [], [], [], [], [], [], false, true,
                [new("FSM001", name, $"Decompiler could not analyze entry: {ex.Message}")]);
        }
    }

    private sealed class Visitor(UndertaleData data, UndertaleCode code, DecompileContext context)
    {
        private readonly List<Location> reads = [];
        private readonly List<Location> writes = [];
        private readonly List<string> calls = [];
        private readonly List<QuerySite> queries = [];
        private readonly List<StateAccess> stateAccesses = [];
        private readonly List<string> rng = [];
        private readonly List<FishAiDiagnostic> diagnostics = [];
        private readonly List<ScriptCallSite> scriptCallSites = [];
        private readonly List<CseSite> cseSites = [];
        private readonly List<string> discardedCalls = [];
        private readonly HashSet<string> locals = new(StringComparer.Ordinal);
        private readonly List<string> guards = [];
        private FishReceiverKind selfKind = FishReceiverKind.SelfInstance;
        private string? selfTarget;
        private FishReceiverKind otherKind = FishReceiverKind.AnyInstance;
        private string? otherTarget;
        private bool external, unknown;

        private bool leadingPureReturnGuard;
        private bool scanningRootBlock = true;
        internal EntryEffects Result(string entry) => new(entry, reads, writes, calls, queries, stateAccesses, rng, external, unknown, diagnostics, scriptCallSites,
            cseSites, discardedCalls, leadingPureReturnGuard);

        internal void Visit(IBaseASTNode node)
        {
            switch (node)
            {
                case BlockNode n:
                    ScanBlock(n);
                    foreach (var child in n.Children) Visit(child);
                    break;
                case AssignNode n:
                    if (n.AssignKind != AssignNode.AssignType.Normal) ReadTarget(n.Variable);
                    if (n.Value is not null) Visit(n.Value);
                    WriteTarget(n.Variable, n.Value);
                    break;
                case VariableNode n: ReadVariable(n); break;
                case FunctionCallNode n: VisitCall(n); break;
                case VariableCallNode n:
                    Visit(n.Function); if (n.Instance is not null) Visit(n.Instance); foreach (var a in n.Arguments) Visit(a);
                    MarkUnknown($"dynamic call at {NodeName(n)}"); break;
                case WithLoopNode n:
                    Visit(n.Target);
                    var oldSelf = (selfKind, selfTarget); var oldOther = (otherKind, otherTarget);
                    (selfKind, selfTarget) = ResolveWith(n.Target, oldSelf);
                    (otherKind, otherTarget) = oldSelf;
                    Visit(n.Body);
                    (selfKind, selfTarget) = oldSelf; (otherKind, otherTarget) = oldOther;
                    break;
                case IfNode n:
                    Visit(n.Condition); string condition = ResolveGuardAssets(Print(n.Condition)); guards.Add(condition); Visit(n.TrueBlock); guards.RemoveAt(guards.Count - 1);
                    if (n.ElseBlock is not null) { guards.Add("!(" + condition + ")"); Visit(n.ElseBlock); guards.RemoveAt(guards.Count - 1); }
                    break;
                case SwitchNode n: VisitSwitch(n); break;
                case SwitchCaseNode n: if (n.Expression is not null) Visit(n.Expression); break;
                case ForLoopNode n: if (n.Initializer is not null) Visit(n.Initializer); if (n.Condition is not null) Visit(n.Condition); if (n.Incrementor is not null) Visit(n.Incrementor); Visit(n.Body); break;
                case WhileLoopNode n: Visit(n.Condition); guards.Add(Print(n.Condition)); Visit(n.Body); guards.RemoveAt(guards.Count - 1); break;
                case RepeatLoopNode n: Visit(n.TimesToRepeat); Visit(n.Body); break;
                case DoUntilLoopNode n: guards.Add("do"); Visit(n.Body); guards.RemoveAt(guards.Count - 1); Visit(n.Condition); break;
                case ShortCircuitNode n: foreach (var c in n.Conditions) Visit(c); break;
                case ConditionalNode n: Visit(n.Condition); Visit(n.True); Visit(n.False); break;
                case BinaryNode n: Visit(n.Left); Visit(n.Right); break;
                case UnaryNode n: Visit(n.Value); break;
                case ReturnNode n: Visit(n.Value); break;
                case ExitNode or BreakNode or ContinueNode: break;
                case LocalVarDeclNode n: foreach (string local in n.Locals) locals.Add(local); break;
                case BlockLocalVarDeclNode: break;
                case InstanceTypeNode or AssetReferenceNode or Int16Node or Int32Node or Int64Node or DoubleNode or StringNode or BooleanNode or MacroValueNode or PredefinedDoubleSingleNode or PredefinedDoubleMultiNode: break;
                default: MarkUnknown($"unhandled AST node {node.GetType().Name}"); break;
            }
        }

        private void ScanBlock(BlockNode block)
        {
            if (scanningRootBlock && code.Name.Content.StartsWith("gml_Script_", StringComparison.Ordinal))
                leadingPureReturnGuard = block.Children.TakeWhile(n => n is not BlockLocalVarDeclNode).TakeWhile(IsLeadingGuard).Any();
            scanningRootBlock = false;
            var seen = new Dictionary<string, int>(StringComparer.Ordinal);
            string? lastQueryKey = null;
            foreach (var child in block.Children)
            {
                if (child is FunctionCallNode call && Queries.Contains(call.FunctionName))
                {
                    string key = call.FunctionName + "(" + string.Join(", ", call.Arguments.Select(Print)) + ")";
                    if (lastQueryKey is not null && lastQueryKey != key) seen.Clear();
                    int count = seen.GetValueOrDefault(key) + 1;
                    if (count > 1)
                    {
                        cseSites.RemoveAll(c => c.Entry == code.Name.Content && c.Function == call.FunctionName && c.Arguments == string.Join(", ", call.Arguments.Select(Print)));
                        cseSites.Add(new(code.Name.Content, call.FunctionName, string.Join(", ", call.Arguments.Select(Print)), count));
                    }
                    seen[key] = count;
                    lastQueryKey = key;
                    continue;
                }
                if (child is FunctionCallNode discarded && data.Code.ByName("gml_Script_" + discarded.FunctionName) is not null)
                    discardedCalls.Add(discarded.FunctionName);
                if (child is AssignNode or FunctionCallNode or WithLoopNode or ForLoopNode or WhileLoopNode or RepeatLoopNode or DoUntilLoopNode)
                {
                    seen.Clear();
                    lastQueryKey = null;
                }
            }
        }

        private bool IsLeadingGuard(IBaseASTNode node)
        {
            if (node is ExitNode) return true;
            if (node is not IfNode branch || !IsPure(branch.Condition)) return false;
            var first = branch.TrueBlock is BlockNode b ? b.Children.FirstOrDefault(x => x is not BlockLocalVarDeclNode) : branch.TrueBlock;
            return first is ExitNode || first is ReturnNode { Value: not null } ret && IsConstant(ret.Value);
        }

        private bool IsPure(IBaseASTNode node) => node switch
        {
            VariableNode variable => variable.Left is InstanceTypeNode it && it.InstanceType is InstanceType.Self or InstanceType.Global,
            Int16Node or Int32Node or Int64Node or DoubleNode or BooleanNode or StringNode or AssetReferenceNode => true,
            BinaryNode binary => IsPure(binary.Left) && IsPure(binary.Right),
            UnaryNode unary => IsPure(unary.Value),
            ShortCircuitNode shortCircuit => shortCircuit.Conditions.All(IsPure),
            FunctionCallNode call => call.FunctionName.Equals("instance_exists", StringComparison.OrdinalIgnoreCase) && call.Arguments.All(IsPure),
            _ => false
        };
        private static bool IsConstant(IBaseASTNode node) => node is Int16Node or Int32Node or Int64Node or DoubleNode or BooleanNode or StringNode;

        
        private void VisitSwitch(SwitchNode node)
        {
            Visit(node.Expression);
            string expression = Print(node.Expression);
            SwitchCaseNode? current = null;
            foreach (var statement in node.Body.Children)
            {
                if (statement is SwitchCaseNode next) { current = next; continue; }
                if (current?.Expression is not null)
                {
                    guards.Add(ResolveGuardAssets(expression + " == " + Print(current.Expression)));
                    Visit(statement);
                    guards.RemoveAt(guards.Count - 1);
                }
                else Visit(statement);
            }
        }

        private void VisitCall(FunctionCallNode call)
        {
            string fn = call.FunctionName;
            calls.Add(fn);
            if (data.Code.ByName("gml_Script_" + fn) is not null)
                scriptCallSites.Add(new(fn, selfKind, selfTarget));
            foreach (var arg in call.Arguments) Visit(arg);
            if (Queries.Contains(fn))
            {
                int index = QueryTargetIndex(fn, call.Arguments.Count);
                IExpressionNode? targetNode = call.Arguments.ElementAtOrDefault(index);
                string targetText = targetNode is null ? "" : Print(targetNode);
                string? assetName = targetNode is null ? null : ResolveObjectName(targetNode);
                bool asset = assetName is not null;
                queries.Add(new(code.Name.Content, fn, assetName ?? targetText, asset, string.Join(", ", call.Arguments.Select(Print))));
            }
            if (Rng.Contains(fn)) rng.Add(fn);
            if (fn.StartsWith("audio_", StringComparison.OrdinalIgnoreCase) || fn.StartsWith("file_", StringComparison.OrdinalIgnoreCase)
                || fn.StartsWith("ini_", StringComparison.OrdinalIgnoreCase) || fn.StartsWith("keyboard_", StringComparison.OrdinalIgnoreCase)
                || fn.StartsWith("mouse_", StringComparison.OrdinalIgnoreCase) || fn.StartsWith("game_", StringComparison.OrdinalIgnoreCase)
                || fn.StartsWith("save", StringComparison.OrdinalIgnoreCase) || fn.StartsWith("date_", StringComparison.OrdinalIgnoreCase)
                || fn.Equals("current_time", StringComparison.OrdinalIgnoreCase) || fn.StartsWith("steam_", StringComparison.OrdinalIgnoreCase)
                || fn.StartsWith("draw_", StringComparison.OrdinalIgnoreCase) || fn.StartsWith("path_", StringComparison.OrdinalIgnoreCase)
                || fn.StartsWith("part_", StringComparison.OrdinalIgnoreCase) || fn.StartsWith("gamepad_", StringComparison.OrdinalIgnoreCase)) external = true;
            else if (Lifecycle.Contains(fn) || fn.StartsWith("ds_", StringComparison.OrdinalIgnoreCase) || fn.StartsWith("alarm_", StringComparison.OrdinalIgnoreCase)) external = true;
            else if (!Pure.Contains(fn) && !Queries.Contains(fn) && !Rng.Contains(fn)
                && fn is not "event_perform" and not "event_user" and not "event_inherited" and not "action_inherited" and not "script_execute")
            {
                if (data.Code.ByName("gml_Script_" + fn) is null && !data.Scripts.Any(s => s.Name.Content == fn))
                    MarkUnknown($"unclassified function {fn}");
            }
        }

        private void ReadVariable(VariableNode variable)
        {
            if (variable.Left is InstanceTypeNode it && it.InstanceType == InstanceType.Local) locals.Add(variable.Variable.Name.Content);
            var location = LocationFor(variable);
            reads.Add(location);
            if (location.Field == "state") stateAccesses.Add(new(code.Name.Content, location, false, string.Join(" && ", guards)));
            Visit(variable.Left);
            if (variable.ArrayIndices is not null) foreach (var i in variable.ArrayIndices) Visit(i);
        }

        private void ReadTarget(IExpressionNode target)
        {
            if (target is VariableNode variable) ReadVariable(variable);
        }

        private void WriteTarget(IExpressionNode target, IExpressionNode? value)
        {
            if (target is not VariableNode variable) { MarkUnknown("assignment target is not a variable"); return; }
            var location = LocationFor(variable);
            if (variable.Variable.Name.Content == "alarm") external = true;
            if (variable.ArrayIndices is not null) foreach (var i in variable.ArrayIndices) Visit(i);
            writes.Add(location);
            if (location.Field == "state") stateAccesses.Add(new(code.Name.Content, location, true, string.Join(" && ", guards), Constant(value)));
        }

        private Location LocationFor(VariableNode variable)
        {
            string field = variable.Variable.Name.Content;
            if (variable.Left is InstanceTypeNode it)
            {
                // Object asset ids are encoded as non-negative instance types by the VM.
                if ((short)it.InstanceType >= 0)
                {
                    int assetId = (short)it.InstanceType;
                    return new(FishReceiverKind.ObjectFamily, data.GameObjects.ElementAtOrDefault(assetId)?.Name.Content ?? assetId.ToString(System.Globalization.CultureInfo.InvariantCulture), field, ConstantIndex(variable));
                }
                return it.InstanceType switch
                {
                    InstanceType.Global => new(FishReceiverKind.GlobalStorage, "global", field, ConstantIndex(variable)),
                    InstanceType.Local => new(FishReceiverKind.Local, null, field, ConstantIndex(variable)),
                    InstanceType.Other => new(otherKind, otherTarget, field, ConstantIndex(variable)),
                    InstanceType.Self or InstanceType.Builtin => new(selfKind, selfTarget, field, ConstantIndex(variable)),
                    InstanceType.All => new(FishReceiverKind.AnyInstance, "all", field, ConstantIndex(variable)),
                    _ => new(FishReceiverKind.AnyInstance, Print(variable.Left), field, ConstantIndex(variable))
                };
            }
            if (variable.Left is AssetReferenceNode asset && asset.AssetType.ToString() == "Object")
                return new(FishReceiverKind.ObjectFamily, data.GameObjects.ElementAtOrDefault(asset.AssetId)?.Name.Content, field, ConstantIndex(variable));
            return new(FishReceiverKind.Instance, Print(variable.Left), field, ConstantIndex(variable));
        }

        private (FishReceiverKind, string?) ResolveWith(IExpressionNode target, (FishReceiverKind, string?) oldSelf)
        {
            if (ResolveObjectName(target) is string objectName) return (FishReceiverKind.ObjectFamily, objectName);
            if (target is AssetReferenceNode ar && ar.AssetType.ToString() == "Object")
                return (FishReceiverKind.ObjectFamily, data.GameObjects.ElementAtOrDefault(ar.AssetId)?.Name.Content);
            if (target is InstanceTypeNode it && it.InstanceType == InstanceType.Other) return (otherKind, otherTarget);
            if (target is InstanceTypeNode self && self.InstanceType == InstanceType.Self) return oldSelf;
            return (FishReceiverKind.AnyInstance, Print(target));
        }

        private string? ResolveObjectName(IExpressionNode expression)
        {
            if (TryInt(expression, out int objectIndex) && data.GameObjects.ElementAtOrDefault(objectIndex) is { } indexedObject)
                return indexedObject.Name.Content;
            if (data.GameObjects.ByName(Print(expression)) is { } printedObject) return printedObject.Name.Content;
            if (expression is AssetReferenceNode asset && asset.AssetType.ToString() == "Object")
                return data.GameObjects.ElementAtOrDefault(asset.AssetId)?.Name.Content;
            if (expression is VariableNode variable && data.GameObjects.ByName(variable.Variable.Name.Content) is { } obj)
                return obj.Name.Content;
            if (expression is InstanceTypeNode instance && (short)instance.InstanceType >= 0)
                return data.GameObjects.ElementAtOrDefault((short)instance.InstanceType)?.Name.Content;
            return null;
        }

        private string ResolveGuardAssets(string text) => Regex.Replace(text, @"(?<![A-Za-z0-9_])\(?\s*(?<id>\d+)\s*\)?\.(?=[A-Za-z_])", match =>
        {
            if (int.TryParse(match.Groups["id"].Value, out int index) && data.GameObjects.ElementAtOrDefault(index) is { } obj)
                return obj.Name.Content + ".";
            return match.Value;
        });

        private void MarkUnknown(string cause) { unknown = true; diagnostics.Add(new("FSM001", code.Name.Content, cause)); }
        private static int QueryTargetIndex(string fn, int count)
        {
            if (fn.Equals("distance_to_object", StringComparison.OrdinalIgnoreCase)) return 0;
            if (fn.Equals("collision_line", StringComparison.OrdinalIgnoreCase) || fn.Equals("collision_rectangle", StringComparison.OrdinalIgnoreCase)) return 4;
            if (fn.Equals("collision_circle", StringComparison.OrdinalIgnoreCase)) return 3;
            if (fn.Equals("collision_ellipse", StringComparison.OrdinalIgnoreCase)) return 4;
            return Math.Min(2, Math.Max(0, count - 1));
        }
        private static int? ConstantIndex(VariableNode n) => n.ArrayIndices?.Count == 1 && TryInt(n.ArrayIndices[0], out int i) ? i : null;
        private static string? Constant(IExpressionNode? n) => n is not null && TryInt(n, out int i) ? i.ToString(System.Globalization.CultureInfo.InvariantCulture) : null;
        private static bool TryInt(IExpressionNode n, out int value) { value = n switch { Int16Node x => x.Value, Int32Node x => x.Value, Int64Node x when x.Value is >= int.MinValue and <= int.MaxValue => (int)x.Value, _ => 0 }; return n is Int16Node or Int32Node || n is Int64Node x64 && x64.Value is >= int.MinValue and <= int.MaxValue; }
        private string Print(IBaseASTNode node)
        {
            try
            {
                var p = new ASTPrinter(context);
                if (node is IExpressionNode e) e.Print(p); else if (node is IStatementNode s) s.Print(p);
                string printed = p.OutputString.Trim();
                if (!string.IsNullOrEmpty(printed)) return printed;
            }
            catch { }
            return node switch
            {
                VariableNode v => VariableText(v),
                AssetReferenceNode a when a.AssetType.ToString() == "Object" => data.GameObjects.ElementAtOrDefault(a.AssetId)?.Name.Content ?? "<object>",
                FunctionCallNode f => f.FunctionName + "(" + string.Join(", ", f.Arguments.Select(Print)) + ")",
                BinaryNode b => "(" + Print(b.Left) + " " + BinaryOperator(b) + " " + Print(b.Right) + ")",
                ShortCircuitNode sc => "(" + string.Join(sc.LogicType == ShortCircuitType.And ? " && " : " || ", sc.Conditions.Select(Print)) + ")",
                ConditionalNode c => "(" + Print(c.Condition) + " ? " + Print(c.True) + " : " + Print(c.False) + ")",
                UnaryNode u => (u.Instruction.Kind.ToString() == "Not" ? "!" : u.Instruction.Kind.ToString()) + Print(u.Value),
                Int16Node x => x.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Int32Node x => x.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                Int64Node x => x.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                DoubleNode x => x.Value.ToString(System.Globalization.CultureInfo.InvariantCulture),
                BooleanNode x => x.Value ? "true" : "false",
                StringNode x => "\"" + x.Value.Content + "\"",
                MacroValueNode x => x.ValueName,
                _ => node.GetType().Name
            };
        }
        private string VariableText(VariableNode variable)
        {
            if (TryInt(variable.Left, out int objectIndex) && data.GameObjects.ElementAtOrDefault(objectIndex) is { } objectAsset)
                return objectAsset.Name.Content + "." + variable.Variable.Name.Content;
            string left = variable.Left switch
            {
                InstanceTypeNode i when i.InstanceType == InstanceType.Self => "self",
                InstanceTypeNode i when i.InstanceType == InstanceType.Other => "other",
                InstanceTypeNode i when i.InstanceType == InstanceType.Global => "global",
                InstanceTypeNode i when i.InstanceType == InstanceType.Local => "",
                InstanceTypeNode i => i.InstanceType.ToString().ToLowerInvariant(),
                AssetReferenceNode a when a.AssetType.ToString() == "Object" => data.GameObjects.ElementAtOrDefault(a.AssetId)?.Name.Content ?? "<object>",
                _ => Print(variable.Left)
            };
            string prefix = string.IsNullOrEmpty(left) || left == "self" ? "" : left + ".";
            string indices = variable.ArrayIndices is null ? "" : string.Concat(variable.ArrayIndices.Select(i => "[" + Print(i) + "]"));
            return prefix + variable.Variable.Name.Content + indices;
        }
        private static string BinaryOperator(BinaryNode node) => node.Instruction.Kind switch
        {
            Opcode.Add => "+", Opcode.Subtract => "-", Opcode.Multiply => "*", Opcode.Divide => "/", Opcode.GMLModulo => "%",
            Opcode.And => "&", Opcode.Or => "|", Opcode.Xor => "^", Opcode.ShiftLeft => "<<", Opcode.ShiftRight => ">>",
            Opcode.Compare => node.Instruction.ComparisonKind switch { ComparisonType.EqualTo => "==", ComparisonType.NotEqualTo => "!=", ComparisonType.LesserThan => "<", ComparisonType.LesserEqualThan => "<=", ComparisonType.GreaterThan => ">", ComparisonType.GreaterEqualThan => ">=", _ => "?" },
            _ => node.Instruction.Kind.ToString()
        };
        private static string NodeName(IBaseASTNode node) => node.GetType().Name;
    }
}

using SoulsFormats;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace StudioCore.Editors.EsdEditor;

/// <summary>
/// Formats an ESD machine as esdtool-style Python for read-only script viewing and vanilla diffing.
/// </summary>
public static class EsdScriptFormatter
{
    public static string Format(EsdKindCatalog catalog, EsdFileWrapper file, long machineId, Dictionary<long, ESD.State> machine)
    {
        if (machine == null)
            return "";

        var sb = new StringBuilder();
        var filePrefix = SanitizeIdent(file?.Name ?? "esd");
        var machineLabel = EsdLayout.MachineLabel(machineId);

        sb.Append("def ").Append(filePrefix).Append('_').Append(machineLabel).AppendLine("():");

        var machineAlias = file != null ? EsdFormat.MachineName(file, machineId) : "";
        if (!string.IsNullOrEmpty(machineAlias))
            sb.Append("    \"\"\"").Append(machineAlias.Replace("\"\"\"", "\\\"\\\"\\\"")).AppendLine("\"\"\"");

        var startId = machine.Count > 0 ? machine.Keys.Min() : 0;
        var orderedStates = machine.OrderBy(kv => kv.Key).ToList();

        if (orderedStates.Count == 0)
        {
            sb.AppendLine("    pass");
            return sb.ToString();
        }

        foreach (var (stateId, state) in orderedStates)
        {
            var stateTag = stateId == startId ? " (Start)" : "";
            var stateName = file != null && file.StateNames.TryGetValue((machineId, stateId), out var sn) && !string.IsNullOrEmpty(sn)
                ? $" - {sn}"
                : "";

            sb.Append("    # State ").Append(stateId.ToString(CultureInfo.InvariantCulture)).Append(stateTag).AppendLine(stateName);
            sb.Append("    def state_").Append(stateId.ToString(CultureInfo.InvariantCulture)).AppendLine("():");

            bool wroteBody = false;

            if (state.EntryCommands.Count > 0)
            {
                sb.AppendLine("        # Entry");
                foreach (var cmd in state.EntryCommands)
                    EmitCommand(sb, catalog, cmd, 2);
                wroteBody = true;
            }

            if (state.WhileCommands.Count > 0)
            {
                sb.AppendLine("        # While");
                foreach (var cmd in state.WhileCommands)
                    EmitCommand(sb, catalog, cmd, 2);
                wroteBody = true;
            }

            if (state.ExitCommands.Count > 0)
            {
                sb.AppendLine("        # Exit");
                foreach (var cmd in state.ExitCommands)
                    EmitCommand(sb, catalog, cmd, 2);
                wroteBody = true;
            }

            if (state.Conditions.Count > 0)
            {
                EmitConditions(sb, catalog, state.Conditions, 2);
                wroteBody = true;
            }

            if (!wroteBody)
                sb.AppendLine("        pass");

            sb.AppendLine();
        }

        return sb.ToString();
    }

    private static void EmitConditions(StringBuilder sb, EsdKindCatalog catalog, List<ESD.Condition> conditions, int indent)
    {
        for (int i = 0; i < conditions.Count; i++)
        {
            var cond = conditions[i];
            var exprNode = EsdExpr.Decode(cond.Evaluator);
            var exprText = exprNode != null ? EsdExprText.Format(exprNode, catalog) : $"<{EsdFormat.Hex(cond.Evaluator)}>";

            Indent(sb, indent);
            if (i == 0)
                sb.Append("if ").Append(exprText).AppendLine(":");
            else if (exprText is "1" or "True" or "true")
                sb.AppendLine("else:");
            else
                sb.Append("elif ").Append(exprText).AppendLine(":");

            bool hasBody = false;
            foreach (var cmd in cond.PassCommands)
            {
                EmitCommand(sb, catalog, cmd, indent + 1);
                hasBody = true;
            }

            if (cond.Subconditions.Count > 0)
            {
                EmitConditions(sb, catalog, cond.Subconditions, indent + 1);
                hasBody = true;
            }

            if (cond.TargetState is long target)
            {
                Indent(sb, indent + 1);
                sb.Append("return state_").AppendLine(target.ToString(CultureInfo.InvariantCulture));
                hasBody = true;
            }

            if (!hasBody)
            {
                Indent(sb, indent + 1);
                sb.AppendLine("pass");
            }
        }
    }

    private static void EmitCommand(StringBuilder sb, EsdKindCatalog catalog, ESD.CommandCall cmd, int indent)
    {
        Indent(sb, indent);
        var name = SanitizeIdent(EsdFormat.CommandName(catalog, cmd));
        var args = new List<string>(cmd.Arguments.Count);
        foreach (var rawArg in cmd.Arguments)
        {
            var node = EsdExpr.Decode(rawArg);
            args.Add(node != null ? EsdExprText.Format(node, catalog) : $"<{EsdFormat.Hex(rawArg)}>");
        }
        sb.Append(name).Append('(').Append(string.Join(", ", args)).AppendLine(")");
    }

    private static string SanitizeIdent(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "Unknown";

        var sb = new StringBuilder(raw.Length);
        foreach (char c in raw)
        {
            if (char.IsLetterOrDigit(c) || c == '_')
                sb.Append(c);
            else if (c == ' ' || c == '-' || c == ':' || c == '.')
                sb.Append('_');
        }
        if (sb.Length == 0)
            return "Unknown";
        if (char.IsDigit(sb[0]))
            sb.Insert(0, '_');
        return sb.ToString();
    }

    private static void Indent(StringBuilder sb, int level)
    {
        for (int i = 0; i < level; i++)
            sb.Append("    ");
    }
}

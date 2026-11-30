using SoulsFormats;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace StudioCore.Editors.EmevdEditor;

/// <summary>
/// Formats an EMEVD event as DarkScript3-style JavaScript for read-only script viewing and vanilla diffing.
/// </summary>
public static class EmevdScriptFormatter
{
    public static string Format(EmevdCatalog catalog, EMEVD.Event ev)
    {
        if (ev == null)
            return "";

        var script = EmevdScript.Build(catalog, ev);
        var sb = new StringBuilder();

        var slotNames = new List<string>(script.Slots.Count);
        foreach (var (source, size) in script.Slots)
            slotNames.Add(EmevdScript.SlotName(source, size));

        sb.Append("$Event(")
          .Append(ev.ID.ToString(CultureInfo.InvariantCulture))
          .Append(", ")
          .Append(ev.RestBehavior)
          .Append(", function(")
          .Append(string.Join(", ", slotNames))
          .AppendLine(") {");

        var nodes = EmevdStructure.Decompile(script);
        EmitNodes(sb, catalog, script, nodes, 1);

        sb.AppendLine("});");
        return sb.ToString();
    }

    private static void EmitNodes(StringBuilder sb, EmevdCatalog catalog, EmevdScript script, List<EmevdNode> nodes, int indent)
    {
        foreach (var node in nodes)
        {
            foreach (var condIdx in node.Conditions)
                EmitCall(sb, catalog, script.Lines[condIdx], indent);

            var line = script.Lines[node.Line];

            switch (node.Kind)
            {
                case EmevdNodeKind.Line:
                    if (node.ExitLevel >= 0)
                    {
                        Indent(sb, indent);
                        sb.Append("break; // ");
                        sb.AppendLine(FormatCall(catalog, line));
                    }
                    else if (line.Kind == EmevdBlockKind.Label)
                    {
                        Indent(sb, Math.Max(0, indent - 1));
                        sb.Append("// Label ").AppendLine(line.LabelId.ToString(CultureInfo.InvariantCulture));
                    }
                    else
                    {
                        EmitCall(sb, catalog, line, indent);
                    }
                    break;

                case EmevdNodeKind.Skip:
                case EmevdNodeKind.Goto:
                {
                    Indent(sb, indent);
                    sb.Append("if (").Append(FormatCall(catalog, line)).AppendLine(") {");
                    EmitNodes(sb, catalog, script, node.Body, indent + 1);
                    if (node.Else.Count > 0)
                    {
                        Indent(sb, indent);
                        sb.AppendLine("} else {");
                        EmitNodes(sb, catalog, script, node.Else, indent + 1);
                    }
                    Indent(sb, indent);
                    sb.AppendLine("}");
                    break;
                }

                case EmevdNodeKind.Switch:
                {
                    Indent(sb, indent);
                    sb.Append("// switch (").Append(FormatCall(catalog, line)).AppendLine(") {");
                    EmitNodes(sb, catalog, script, node.Body, indent + 1);
                    if (node.Default.Count > 0)
                    {
                        Indent(sb, indent);
                        sb.AppendLine("// default:");
                        EmitNodes(sb, catalog, script, node.Default, indent + 1);
                    }
                    Indent(sb, indent);
                    sb.AppendLine("// }");
                    break;
                }
            }
        }
    }

    private static void EmitCall(StringBuilder sb, EmevdCatalog catalog, EmevdLine line, int indent)
    {
        Indent(sb, indent);
        sb.Append(FormatCall(catalog, line)).Append(';');
        if (line.Instr.Layer != 0)
            sb.Append($" /* layer 0x{line.Instr.Layer:X} */");
        sb.AppendLine();
    }

    private static string FormatCall(EmevdCatalog catalog, EmevdLine line)
    {
        var instr = line.Instr;
        var decoded = line.Decoded;
        if (decoded?.Def == null)
        {
            var hex = instr.ArgData is { Length: > 0 } ? BitConverter.ToString(instr.ArgData).Replace("-", "") : "";
            return $"Instr_{instr.Bank}_{instr.ID:D2}(\"{hex}\")";
        }

        var name = ToIdentifier(decoded.Def.Name);
        var args = new List<string>(decoded.Args.Count);
        foreach (var arg in decoded.Args)
        {
            if (line.Params.TryGetValue(arg.Offset, out var p))
                args.Add(EmevdScript.SlotName(p.SourceStartByte, p.ByteCount));
            else
                args.Add(FormatArgValue(catalog, arg));
        }

        return $"{name}({string.Join(", ", args)})";
    }

    private static string FormatArgValue(EmevdCatalog catalog, EmevdArg arg)
    {
        if (arg.IsFloat)
            return arg.Float.ToString("0.###", CultureInfo.InvariantCulture);

        var e = catalog?.FindEnum(arg.Def.EnumKey);
        var valName = e?.ValueName(arg.Int);
        if (!string.IsNullOrEmpty(valName))
            return ToIdentifier(valName);

        return arg.Int.ToString(CultureInfo.InvariantCulture);
    }

    private static string ToIdentifier(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "Unknown";

        var sb = new StringBuilder(raw.Length);
        bool upperNext = true;
        foreach (char c in raw)
        {
            if (char.IsLetterOrDigit(c) || c == '_')
            {
                sb.Append(upperNext ? char.ToUpperInvariant(c) : c);
                upperNext = false;
            }
            else
            {
                upperNext = true;
            }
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

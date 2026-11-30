using Hexa.NET.ImGui;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace StudioCore.Editors.Common;

public enum ScriptSyntaxKind : byte
{
    JavaScript,
    Python
}

/// <summary>
/// Read-only syntax-highlighted script viewer with line numbers, current-line highlight,
/// and JetBrains-style vanilla diff gutter markers.
/// </summary>
public class ScriptCodeView
{
    private enum TokenKind : byte
    {
        Default,
        Keyword,
        String,
        Number,
        Comment,
        Call,
        Symbol
    }

    private readonly record struct Span(string Text, TokenKind Kind);

    private static readonly HashSet<string> JsKeywords = new(StringComparer.Ordinal)
    {
        "function", "if", "else", "return", "break", "continue", "switch", "case", "default",
        "var", "let", "const", "true", "false", "null", "for", "while"
    };

    private static readonly HashSet<string> PyKeywords = new(StringComparer.Ordinal)
    {
        "def", "if", "elif", "else", "return", "while", "for", "in", "pass", "break", "continue",
        "and", "or", "not", "True", "False", "None"
    };

    private static readonly Vector4 KeywordColor = new(0.55f, 0.70f, 1.00f, 1.0f);
    private static readonly Vector4 StringColor = new(0.90f, 0.65f, 0.45f, 1.0f);
    private static readonly Vector4 NumberColor = new(0.65f, 0.90f, 0.60f, 1.0f);
    private static readonly Vector4 CommentColor = new(0.50f, 0.60f, 0.50f, 1.0f);
    private static readonly Vector4 CallColor = new(0.90f, 0.85f, 0.60f, 1.0f);
    private static readonly Vector4 SymbolColor = new(0.75f, 0.75f, 0.75f, 1.0f);

    private string CachedText;
    private string CachedVanillaText;
    private bool CachedAllAdded;
    private ScriptSyntaxKind CachedLang;
    private List<List<Span>> Lines = new();
    private SequenceDiffResult Diff;
    private int CurrentLine = -1;

    public string CurrentText => CachedText;

    public void Draw(string childId, string text, string vanillaText, bool allAdded, ScriptSyntaxKind lang)
    {
        if (!string.Equals(CachedText, text, StringComparison.Ordinal) ||
            !string.Equals(CachedVanillaText, vanillaText, StringComparison.Ordinal) ||
            CachedAllAdded != allAdded ||
            CachedLang != lang)
        {
            Rebuild(text ?? "", vanillaText, allAdded, lang);
        }

        ImGui.BeginChild(childId, Vector2.Zero, ImGuiChildFlags.None, ImGuiWindowFlags.HorizontalScrollbar);

        var lineHeight = ImGui.GetTextLineHeightWithSpacing();
        var scale = DPI.UIScale();
        var numberWidth = ImGui.GetStyle().WindowPadding.X + ImGui.CalcTextSize(Math.Max(1, Lines.Count).ToString()).X + 14f * scale;
        var drawList = ImGui.GetWindowDrawList();

        var clipper = new ImGuiListClipper();
        clipper.Begin(Lines.Count, lineHeight);
        while (clipper.Step())
        {
            for (int l = clipper.DisplayStart; l < clipper.DisplayEnd; l++)
            {
                var lineNumber = l + 1;
                var start = ImGui.GetCursorScreenPos();

                if (lineNumber == CurrentLine)
                {
                    var width = Math.Max(ImGui.GetWindowWidth(), ImGui.GetContentRegionAvail().X);
                    drawList.AddRectFilled(start, start + new Vector2(width + ImGui.GetScrollX(), lineHeight),
                        ImGui.GetColorU32(ImGuiCol.FrameBg));
                }

                ImGui.TextDisabled(lineNumber.ToString());
                if (ImGui.IsItemClicked())
                    CurrentLine = lineNumber;
                ImGui.SameLine(numberWidth);

                if (Diff != null)
                {
                    var textX = ImGui.GetCursorScreenPos().X;
                    if (l < Diff.ItemChanges.Length)
                        BlockDiffMarkers.DrawBar(drawList, Diff.ItemChanges[l], textX - 2f * scale, start.Y, start.Y + lineHeight, scale);
                    if (l < Diff.DeletedBefore.Length && Diff.DeletedBefore[l])
                        BlockDiffMarkers.DrawDeletedTriangle(drawList, textX - 2f * scale, start.Y, scale);
                    if (l == Lines.Count - 1 && Lines.Count < Diff.DeletedBefore.Length && Diff.DeletedBefore[Lines.Count])
                        BlockDiffMarkers.DrawDeletedTriangle(drawList, textX - 2f * scale, start.Y + lineHeight, scale);
                }

                var spans = Lines[l];
                if (spans.Count == 0)
                {
                    ImGui.TextUnformatted("");
                    continue;
                }

                for (int s = 0; s < spans.Count; s++)
                {
                    if (s > 0)
                        ImGui.SameLine(0, 0);
                    var span = spans[s];
                    ImGui.TextColored(ColorOf(span.Kind), span.Text);
                }

                if (ImGui.IsMouseClicked(ImGuiMouseButton.Left) && ImGui.IsWindowHovered() &&
                    ImGui.GetMousePos().Y >= start.Y && ImGui.GetMousePos().Y < start.Y + lineHeight)
                {
                    CurrentLine = lineNumber;
                }
            }
        }
        clipper.End();

        ImGui.EndChild();
    }

    private void Rebuild(string text, string vanillaText, bool allAdded, ScriptSyntaxKind lang)
    {
        CachedText = text;
        CachedVanillaText = vanillaText;
        CachedAllAdded = allAdded;
        CachedLang = lang;

        var rawLines = SplitLines(text);
        Lines = new List<List<Span>>(rawLines.Length);
        var keywords = lang == ScriptSyntaxKind.Python ? PyKeywords : JsKeywords;
        foreach (var line in rawLines)
            Lines.Add(TokenizeLine(line, lang, keywords));

        if (allAdded)
            Diff = SequenceDiffResult.AllAdded(rawLines.Length);
        else if (vanillaText != null)
            Diff = SequenceDiffResult.Compute(SplitLines(vanillaText), rawLines, static (a, b) => a == b);
        else
            Diff = null;
    }

    private static string[] SplitLines(string text)
    {
        var lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
            lines[i] = lines[i].TrimEnd('\r');
        return lines;
    }

    private static List<Span> TokenizeLine(string line, ScriptSyntaxKind lang, HashSet<string> keywords)
    {
        var spans = new List<Span>();
        int i = 0;
        int n = line.Length;

        while (i < n)
        {
            char c = line[i];

            if (c == ' ' || c == '\t')
            {
                int start = i;
                while (i < n && (line[i] == ' ' || line[i] == '\t'))
                    i++;
                spans.Add(new Span(line[start..i], TokenKind.Default));
                continue;
            }

            if ((lang == ScriptSyntaxKind.Python && c == '#') ||
                (lang == ScriptSyntaxKind.JavaScript && c == '/' && i + 1 < n && line[i + 1] == '/'))
            {
                spans.Add(new Span(line[i..], TokenKind.Comment));
                break;
            }

            if (lang == ScriptSyntaxKind.JavaScript && c == '/' && i + 1 < n && line[i + 1] == '*')
            {
                int end = line.IndexOf("*/", i + 2, StringComparison.Ordinal);
                if (end < 0)
                {
                    spans.Add(new Span(line[i..], TokenKind.Comment));
                    break;
                }
                spans.Add(new Span(line[i..(end + 2)], TokenKind.Comment));
                i = end + 2;
                continue;
            }

            if (c == '"' || c == '\'')
            {
                int start = i;
                char quote = c;
                i++;
                while (i < n)
                {
                    if (line[i] == '\\' && i + 1 < n)
                    {
                        i += 2;
                        continue;
                    }
                    if (line[i] == quote)
                    {
                        i++;
                        break;
                    }
                    i++;
                }
                spans.Add(new Span(line[start..i], TokenKind.String));
                continue;
            }

            if (char.IsDigit(c))
            {
                int start = i;
                while (i < n && (char.IsLetterOrDigit(line[i]) || line[i] == '.' || line[i] == '_'))
                    i++;
                spans.Add(new Span(line[start..i], TokenKind.Number));
                continue;
            }

            if (char.IsLetter(c) || c == '_' || c == '$')
            {
                int start = i;
                i++;
                while (i < n && (char.IsLetterOrDigit(line[i]) || line[i] == '_' || line[i] == '$'))
                    i++;
                var ident = line[start..i];
                var kind = keywords.Contains(ident) ? TokenKind.Keyword
                    : (i < n && line[i] == '(') ? TokenKind.Call
                    : TokenKind.Default;
                spans.Add(new Span(ident, kind));
                continue;
            }

            int symStart = i;
            i++;
            while (i < n && !char.IsWhiteSpace(line[i]) && !char.IsLetterOrDigit(line[i]) &&
                   line[i] != '_' && line[i] != '$' && line[i] != '"' && line[i] != '\'' &&
                   !(lang == ScriptSyntaxKind.Python && line[i] == '#') &&
                   !(lang == ScriptSyntaxKind.JavaScript && line[i] == '/'))
            {
                i++;
            }
            spans.Add(new Span(line[symStart..i], TokenKind.Symbol));
        }

        return spans;
    }

    private static Vector4 ColorOf(TokenKind kind) => kind switch
    {
        TokenKind.Keyword => KeywordColor,
        TokenKind.String => StringColor,
        TokenKind.Number => NumberColor,
        TokenKind.Comment => CommentColor,
        TokenKind.Call => CallColor,
        TokenKind.Symbol => SymbolColor,
        _ => UI.Current.ImGui_Default_Text_Color
    };
}

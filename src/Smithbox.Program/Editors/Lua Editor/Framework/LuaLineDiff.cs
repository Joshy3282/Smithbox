using System;
using System.Collections.Generic;

namespace StudioCore.Editors.LuaEditor;

public enum LuaLineChangeKind : byte
{
    Unchanged = 0,
    Modified = 1,
    Added = 2
}

public sealed class LuaLineDiffResult
{
    public LuaLineChangeKind[] LineChanges { get; }
    public bool[] DeletedBefore { get; }

    public LuaLineDiffResult(LuaLineChangeKind[] lineChanges, bool[] deletedBefore)
    {
        LineChanges = lineChanges;
        DeletedBefore = deletedBefore;
    }

    public static LuaLineDiffResult AllAdded(int lineCount)
    {
        var changes = new LuaLineChangeKind[lineCount];
        Array.Fill(changes, LuaLineChangeKind.Added);
        return new LuaLineDiffResult(changes, new bool[lineCount + 1]);
    }

    public static LuaLineDiffResult Compute(string vanillaText, string currentText)
    {
        var oldLines = SplitLines(vanillaText);
        var newLines = SplitLines(currentText);

        var changes = new LuaLineChangeKind[newLines.Length];
        var deletedBefore = new bool[newLines.Length + 1];

        int prefix = 0;
        int minLen = Math.Min(oldLines.Length, newLines.Length);
        while (prefix < minLen && oldLines[prefix] == newLines[prefix])
            prefix++;

        int suffix = 0;
        while (suffix < minLen - prefix &&
               oldLines[oldLines.Length - 1 - suffix] == newLines[newLines.Length - 1 - suffix])
            suffix++;

        int oldMidLen = oldLines.Length - prefix - suffix;
        int newMidLen = newLines.Length - prefix - suffix;

        if (oldMidLen == 0 && newMidLen == 0)
            return new LuaLineDiffResult(changes, deletedBefore);

        if (oldMidLen == 0)
        {
            for (int i = 0; i < newMidLen; i++)
                changes[prefix + i] = LuaLineChangeKind.Added;
            return new LuaLineDiffResult(changes, deletedBefore);
        }

        if (newMidLen == 0)
        {
            deletedBefore[prefix] = true;
            return new LuaLineDiffResult(changes, deletedBefore);
        }

        if ((long)oldMidLen * newMidLen > 2_000_000)
        {
            for (int i = 0; i < newMidLen; i++)
                changes[prefix + i] = LuaLineChangeKind.Modified;
            return new LuaLineDiffResult(changes, deletedBefore);
        }

        ApplyLcsDiff(oldLines, newLines, prefix, oldMidLen, newMidLen, changes, deletedBefore);
        return new LuaLineDiffResult(changes, deletedBefore);
    }

    private static void ApplyLcsDiff(
        string[] oldLines,
        string[] newLines,
        int prefix,
        int oldMidLen,
        int newMidLen,
        LuaLineChangeKind[] changes,
        bool[] deletedBefore)
    {
        var dp = new int[oldMidLen + 1, newMidLen + 1];
        for (int i = oldMidLen - 1; i >= 0; i--)
        {
            for (int j = newMidLen - 1; j >= 0; j--)
            {
                dp[i, j] = oldLines[prefix + i] == newLines[prefix + j]
                    ? dp[i + 1, j + 1] + 1
                    : Math.Max(dp[i + 1, j], dp[i, j + 1]);
            }
        }

        int oi = 0;
        int ni = 0;
        int delCount = 0;
        int insCount = 0;
        int hunkNewStart = prefix;

        void FlushHunk()
        {
            if (delCount > 0 && insCount > 0)
            {
                for (int k = 0; k < insCount; k++)
                    changes[hunkNewStart + k] = LuaLineChangeKind.Modified;
            }
            else if (insCount > 0)
            {
                for (int k = 0; k < insCount; k++)
                    changes[hunkNewStart + k] = LuaLineChangeKind.Added;
            }
            else if (delCount > 0)
            {
                deletedBefore[hunkNewStart] = true;
            }
            delCount = 0;
            insCount = 0;
        }

        while (oi < oldMidLen && ni < newMidLen)
        {
            if (oldLines[prefix + oi] == newLines[prefix + ni])
            {
                FlushHunk();
                oi++;
                ni++;
                hunkNewStart = prefix + ni;
            }
            else if (dp[oi + 1, ni] >= dp[oi, ni + 1])
            {
                oi++;
                delCount++;
            }
            else
            {
                ni++;
                insCount++;
            }
        }

        while (oi < oldMidLen)
        {
            oi++;
            delCount++;
        }

        while (ni < newMidLen)
        {
            ni++;
            insCount++;
        }

        FlushHunk();
    }

    private static string[] SplitLines(string text)
    {
        var lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
            lines[i] = lines[i].TrimEnd('\r');
        return lines;
    }
}

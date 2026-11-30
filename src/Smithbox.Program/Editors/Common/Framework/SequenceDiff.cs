using Hexa.NET.ImGui;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace StudioCore.Editors.Common;

public enum DiffChangeKind : byte
{
    Unchanged = 0,
    Modified = 1,
    Added = 2
}

public sealed class SequenceDiffResult
{
    public DiffChangeKind[] ItemChanges { get; }
    public bool[] DeletedBefore { get; }

    public SequenceDiffResult(DiffChangeKind[] itemChanges, bool[] deletedBefore)
    {
        ItemChanges = itemChanges;
        DeletedBefore = deletedBefore;
    }

    public static SequenceDiffResult AllAdded(int count)
    {
        var changes = new DiffChangeKind[count];
        Array.Fill(changes, DiffChangeKind.Added);
        return new SequenceDiffResult(changes, new bool[count + 1]);
    }

    public static SequenceDiffResult Compute<T>(
        IReadOnlyList<T> oldItems,
        IReadOnlyList<T> newItems,
        Func<T, T, bool> equals)
    {
        var changes = new DiffChangeKind[newItems.Count];
        var deletedBefore = new bool[newItems.Count + 1];

        int prefix = 0;
        int minLen = Math.Min(oldItems.Count, newItems.Count);
        while (prefix < minLen && equals(oldItems[prefix], newItems[prefix]))
            prefix++;

        int suffix = 0;
        while (suffix < minLen - prefix &&
               equals(oldItems[oldItems.Count - 1 - suffix], newItems[newItems.Count - 1 - suffix]))
            suffix++;

        int oldMidLen = oldItems.Count - prefix - suffix;
        int newMidLen = newItems.Count - prefix - suffix;

        if (oldMidLen == 0 && newMidLen == 0)
            return new SequenceDiffResult(changes, deletedBefore);

        if (oldMidLen == 0)
        {
            for (int i = 0; i < newMidLen; i++)
                changes[prefix + i] = DiffChangeKind.Added;
            return new SequenceDiffResult(changes, deletedBefore);
        }

        if (newMidLen == 0)
        {
            deletedBefore[prefix] = true;
            return new SequenceDiffResult(changes, deletedBefore);
        }

        if ((long)oldMidLen * newMidLen > 2_000_000)
        {
            for (int i = 0; i < newMidLen; i++)
                changes[prefix + i] = DiffChangeKind.Modified;
            return new SequenceDiffResult(changes, deletedBefore);
        }

        var dp = new int[oldMidLen + 1, newMidLen + 1];
        for (int i = oldMidLen - 1; i >= 0; i--)
        {
            for (int j = newMidLen - 1; j >= 0; j--)
            {
                dp[i, j] = equals(oldItems[prefix + i], newItems[prefix + j])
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
                    changes[hunkNewStart + k] = DiffChangeKind.Modified;
            }
            else if (insCount > 0)
            {
                for (int k = 0; k < insCount; k++)
                    changes[hunkNewStart + k] = DiffChangeKind.Added;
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
            if (equals(oldItems[prefix + oi], newItems[prefix + ni]))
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
        return new SequenceDiffResult(changes, deletedBefore);
    }
}

public static class BlockDiffMarkers
{
    public static readonly Vector4 ModifiedColor = new(0.28f, 0.56f, 0.92f, 0.95f);
    public static readonly Vector4 AddedColor = new(0.32f, 0.72f, 0.38f, 0.95f);
    public static readonly Vector4 DeletedColor = new(0.85f, 0.30f, 0.30f, 0.95f);

    public static void DrawBar(ImDrawListPtr drawList, DiffChangeKind change, float blockLeftX, float minY, float maxY, float scale)
    {
        if (change == DiffChangeKind.Unchanged)
            return;

        var barX2 = blockLeftX - 2f * scale;
        var barX1 = barX2 - 3f * scale;
        var color = change == DiffChangeKind.Added ? AddedColor : ModifiedColor;
        drawList.AddRectFilled(
            new Vector2(barX1, minY),
            new Vector2(barX2, maxY),
            ImGui.GetColorU32(color),
            1f * scale);

        if (ImGui.IsMouseHoveringRect(new Vector2(barX1 - 2f * scale, minY), new Vector2(barX2 + 2f * scale, maxY)))
            ImGui.SetTooltip(change == DiffChangeKind.Added ? "Added (differs from vanilla)" : "Modified (differs from vanilla)");
    }

    public static void DrawDeletedTriangle(ImDrawListPtr drawList, float blockLeftX, float y, float scale)
    {
        var barX2 = blockLeftX - 2f * scale;
        var barX1 = barX2 - 3f * scale;
        var triHalfH = 3.5f * scale;
        drawList.AddTriangleFilled(
            new Vector2(barX1, y - triHalfH),
            new Vector2(barX1, y + triHalfH),
            new Vector2(barX2 + 2f * scale, y),
            ImGui.GetColorU32(DeletedColor));

        if (ImGui.IsMouseHoveringRect(new Vector2(barX1 - 2f * scale, y - triHalfH), new Vector2(barX2 + 3f * scale, y + triHalfH)))
            ImGui.SetTooltip("Vanilla block(s) deleted here");
    }
}

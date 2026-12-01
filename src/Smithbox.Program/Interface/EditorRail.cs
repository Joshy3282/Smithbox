using Hexa.NET.ImGui;
using StudioCore.Editors.Common;
using System.Collections.Generic;
using System.Numerics;

namespace StudioCore.Application;

/// <summary>The full-width area below the main menu bar where the active editor is shown.</summary>
public static class EditorHost
{
    private const ImGuiWindowFlags HostFlags =
        ImGuiWindowFlags.NoDocking |
        ImGuiWindowFlags.NoTitleBar |
        ImGuiWindowFlags.NoMove |
        ImGuiWindowFlags.NoResize |
        ImGuiWindowFlags.NoCollapse |
        ImGuiWindowFlags.NoBringToFrontOnFocus;

    public static bool Begin(string name, ImGuiWindowFlags flags)
    {
        var viewport = ImGui.GetMainViewport();
        ImGui.SetNextWindowPos(viewport.WorkPos);
        ImGui.SetNextWindowSize(Vector2.Max(viewport.WorkSize, Vector2.One));
        ImGui.SetNextWindowViewport(viewport.ID);

        return ImGui.Begin(name, flags | HostFlags);
    }
}

/// <summary>
/// The top navigation tabs for the Project Editor and its available editors.
/// </summary>
public static class EditorRail
{
    // How often unsaved markers are refreshed, as listing unsaved files can walk editor data.
    private const double UnsavedRefreshSeconds = 1.0;

    private static readonly Dictionary<string, int> _unsavedCounts = new();
    private static double _nextUnsavedRefresh;

    /// <summary>True when the user has a saved custom order for the editor tabs.</summary>
    public static bool HasCustomOrder => CFG.Current.Interface.Interface_Editor_Rail_Order is { Count: > 0 };

    /// <summary>Every editor id and label in the default order.</summary>
    public static IEnumerable<(string Id, string LabelKey)> AllEditors()
    {
        yield return (EditorRegistry.ProjectEditorId, "PROJECT_Window_Project_Editor");

        foreach (var entry in EditorRegistry.Entries)
            yield return (entry.Id, entry.LabelKey);

        yield return (EditorRegistry.SettingsEditorId, "PROGRAM_Menu_Header_Preferences");
    }

    /// <summary>Returns the user's tab text color, if one is set.</summary>
    public static bool TryGetColor(string id, out Vector4 color)
    {
        if (CFG.Current.Interface.Interface_Editor_Rail_Colors?.TryGetValue(id, out var rgb) == true)
        {
            color = new Vector4(rgb, 1.0f);
            return true;
        }

        color = default;
        return false;
    }

    /// <summary>Restores the registry's default tab order.</summary>
    public static void ResetOrder()
    {
        CFG.Current.Interface.Interface_Editor_Rail_Order = new List<string>();
    }

    /// <summary>Draws the navigation tabs inside the main menu bar's tab bar.</summary>
    public static void DisplayTabs(ProjectOrchestrator orchestrator)
    {
        DrawTab(orchestrator, EditorRegistry.ProjectEditorId,
            LOC.Get("PROJECT_Window_Project_Editor"),
            orchestrator.ActiveEditorId == EditorRegistry.ProjectEditorId, 0);

        var project = orchestrator.SelectedProject;
        if (project is { Initialized: true, Handler: not null })
        {
            RefreshUnsavedCounts(project);

            foreach (var entry in OrderedEntries())
            {
                if (!entry.IsAvailable(project))
                    continue;

                _unsavedCounts.TryGetValue(entry.Id, out var unsaved);
                var loaded = entry.Screen(project.Handler) != null;
                DrawTab(orchestrator, entry.Id, LOC.Get(entry.LabelKey),
                    orchestrator.ActiveEditorId == entry.Id, unsaved, loaded);
            }
        }

        DrawTab(orchestrator, EditorRegistry.SettingsEditorId,
            LOC.Get("PROGRAM_Menu_Header_Preferences"),
            orchestrator.ActiveEditorId == EditorRegistry.SettingsEditorId, 0);
    }

    private static unsafe void DrawTab(ProjectOrchestrator orchestrator, string id, string label, bool active, int unsaved,
        bool loaded = true)
    {
        var pushedColor = false;
        var hasCustomColor = TryGetColor(id, out var color);
        if (!hasCustomColor)
            color = *ImGui.GetStyleColorVec4(ImGuiCol.Text);

        if (!loaded)
        {
            color.X *= 0.75f;
            color.Y *= 0.75f;
            color.Z *= 0.75f;
            ImGui.PushStyleColor(ImGuiCol.Text, color);
            pushedColor = true;
        }
        else if (hasCustomColor)
        {
            ImGui.PushStyleColor(ImGuiCol.Text, color);
            pushedColor = true;
        }

        var visibleLabel = unsaved > 0 ? $"{label} *" : label;
        var flags = ImGuiTabItemFlags.NoTooltip;
        if (active)
            flags |= ImGuiTabItemFlags.SetSelected;

        var clicked = ImGui.TabItemButton($"{visibleLabel}##editorTab_{id}", flags);

        if (pushedColor)
            ImGui.PopStyleColor();

        if (ImGui.IsItemHovered() && unsaved > 0)
        {
            ImGui.BeginTooltip();
            if (!loaded)
                ImGui.Text(LOC.Get("EDITOR_Editor_Is_Loading"));
            ImGui.Text(LOC.Get("INTERFACE_Rail_Unsaved_Files", unsaved));
            ImGui.EndTooltip();
        }
        else if (ImGui.IsItemHovered() && !loaded)
        {
            ImGui.BeginTooltip();
            ImGui.Text(LOC.Get("EDITOR_Editor_Is_Loading"));
            ImGui.EndTooltip();
        }

        if (clicked)
            orchestrator.ActivateEditor(id);
    }

    /// <summary>
    /// Every registered editor in the saved tab order. Editors missing from that order go at the end in registry
    /// order, so tabs added by a later version remain visible.
    /// </summary>
    private static List<EditorEntry> OrderedEntries()
    {
        var result = new List<EditorEntry>(EditorRegistry.Entries);
        if (!HasCustomOrder)
            return result;

        var order = CFG.Current.Interface.Interface_Editor_Rail_Order;
        var registryIndex = new Dictionary<EditorEntry, int>();
        for (var i = 0; i < result.Count; i++)
            registryIndex[result[i]] = i;

        int Rank(EditorEntry entry)
        {
            var index = order.IndexOf(entry.Id);
            return index < 0 ? int.MaxValue : index;
        }

        result.Sort((a, b) =>
        {
            var rank = Rank(a).CompareTo(Rank(b));
            return rank != 0 ? rank : registryIndex[a].CompareTo(registryIndex[b]);
        });

        return result;
    }

    private static void RefreshUnsavedCounts(ProjectEntry project)
    {
        var now = ImGui.GetTime();
        if (now < _nextUnsavedRefresh)
            return;

        _nextUnsavedRefresh = now + UnsavedRefreshSeconds;
        _unsavedCounts.Clear();

        foreach (var entry in EditorRegistry.Entries)
        {
            if (!entry.IsAvailable(project))
                continue;

            var screen = entry.Screen(project.Handler);
            if (screen == null)
                continue;

            try
            {
                var count = screen.GetUnsavedFiles()?.Count ?? 0;
                if (count > 0)
                    _unsavedCounts[entry.Id] = count;
            }
            catch (System.Exception)
            {
                // A marker isn't worth failing the frame over; the unsaved changes prompt still lists the files.
            }
        }
    }
}

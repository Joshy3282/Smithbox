using Hexa.NET.ImGui;
using StudioCore.Application;
using StudioCore.Editors.ModelEditor;
using StudioCore.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace StudioCore.Editors.MapEditor;

public class MapViewHandler
{
    public MapEditorScreen Editor;
    public ProjectEntry Project;

    public List<MapEditorView> Views = new();
    public MapEditorView ActiveView;

    public bool AddNewView = false;
    public MapEditorView ViewToClose = null;

    public MapViewHandler(MapEditorScreen editor, ProjectEntry project)
    {
        Editor = editor;
        Project = project;

        var initialView = new MapEditorView(Editor, Project, 0);

        Views = [initialView];
        ActiveView = initialView;
    }

    public void DisplayMenu()
    {
        if (ImGui.MenuItem($"{LOC.Get("EDITOR_Add_New_View")}##addNewView", false))
        {
            AddView();
        }

        var canClose = CountViews() > 1;
        if (ImGui.MenuItem($"{LOC.Get("EDITOR_Close_Current_View")}##closeCurrentView", false, canClose))
        {
            if (CountViews() > 1)
            {
                RemoveView(ActiveView);
            }
        }
    }

    public MapEditorView AddView()
    {
        var index = 0;
        while (index < Views.Count)
        {
            if (Views[index] == null)
            {
                break;
            }

            index++;
        }

        MapEditorView view = new(Editor, Project, index);

        if (index < Views.Count)
        {
            Views[index] = view;
        }
        else
        {
            Views.Add(view);
        }

        ActiveView = view;

        return view;
    }

    public bool RemoveView(MapEditorView view)
    {
        if (!Views.Contains(view))
        {
            return false;
        }

        // Completed before the prompt below, as finishing them adds objects, so the prompt sees those edits
        view.PrefabTool.FinishImport();
        view.CreateAction.MassCreate.Finish();

        // Maps loaded by this view are bound to its render scene and banks,
        // so they cannot outlive it; unload them, confirming first if any have unsaved changes
        var ownedMaps = Project.Handler.MapData.PrimaryBank.Maps.Values
            .Select(e => e.MapContainer)
            .Where(e => e != null && e.OwnerView == view)
            .ToList();

        // Save, discard or keep the view open
        if (!view.Universe.ConfirmUnload(ownedMaps, "MAP_View_Dialog_Close_Unsaved"))
        {
            return false;
        }

        // One collection at the end rather than two per map
        foreach (var map in ownedMaps)
        {
            view.Universe.UnloadMap(map.Name, collectGarbage: false);
        }

        Views[view.ViewIndex] = null;

        // Its render pipelines' queues would otherwise keep running every frame, and its GPU targets stay allocated
        view.Dispose();

        GC.Collect();

        if (view == ActiveView || ActiveView == null)
        {
            ActiveView = Views.FindLast(e => e != null);
        }

        return true;
    }

    /// <summary>
    /// Releases every view's viewports, for the project closing (the maps go with the project's map data)
    /// </summary>
    public void DisposeViews()
    {
        foreach (var view in Views)
        {
            view?.Dispose();
        }
    }

    public int CountViews()
    {
        return Views.Where(e => e != null).Count();
    }

    public void HandleViews(uint editorDockspaceId)
    {
        var activeView = ActiveView;

        foreach (var view in Views)
        {
            if (view == null)
            {
                continue;
            }

            var displayTitle = LOC.Get("EDITOR_Active_View");

            if (view != activeView)
            {
                displayTitle = LOC.Get("EDITOR_Inactive_View");
            }

            displayTitle = $"{displayTitle} [{view.ViewIndex}]";

            ImGui.SetNextWindowSize(new Vector2(300.0f, 200.0f) * DPI.UIScale(), ImGuiCond.FirstUseEver);

            if (CountViews() == 1)
            {
                displayTitle = LOC.Get("EDITOR_Active_View");
            }

            ImGui.SetNextWindowDockID(editorDockspaceId, ImGuiCond.FirstUseEver);
            ImGui.SetNextWindowClass(ref GUI.DockGroup_MapEditor);
            if (ImGui.Begin($@"{displayTitle}###MapEditorView##{view.ViewIndex}", GUI.GetDisplayViewWindowFlags()))
            {
                if (ImGui.IsItemClicked(ImGuiMouseButton.Left))
                {
                    ActiveView = view;
                }

                if (ImGui.BeginPopupContextItem())
                {
                    if (ImGui.MenuItem($"{LOC.Get("EDITOR_Add_View")}##addView"))
                    {
                        AddNewView = true;
                    }

                    // Don't let the user close if their is only 1 view
                    if (CountViews() > 1)
                    {
                        if (ImGui.MenuItem($"{LOC.Get("EDITOR_Close_View")}##closeView"))
                        {
                            ViewToClose = view;
                        }
                    }

                    ImGui.EndPopup();
                }
            }

            var dsid = ImGui.GetID($"DockSpace_MapEdit_View{view.ViewIndex}_v3");
            var builtLayout = BuildDefaultLayout(dsid, view);
            if (builtLayout)
            {
                _pendingFocusFrames[view.ViewIndex] = 2;
            }
            ImGui.DockSpace(dsid, new Vector2(0, 0), ref GUI.DockGroup_MapEditorView);

            view.Display(dsid, view.ViewIndex, Editor.CommandQueue.DoFocus && view == activeView, view == activeView);

            if (_pendingFocusFrames.TryGetValue(view.ViewIndex, out var frames) && frames > 0)
            {
                ImGui.SetWindowFocus($@"{LOC.Get("MAP_Window_Properties")}##mapEditor_Properties_{view.ViewIndex}");
                _pendingFocusFrames[view.ViewIndex] = frames - 1;
            }

            ImGui.End();
        }

        if (AddNewView)
        {
            AddView();

            AddNewView = false;
        }

        if (ViewToClose != null)
        {
            RemoveView(ViewToClose);

            ViewToClose = null;
        }
    }

    private readonly Dictionary<int, int> _pendingFocusFrames = new();

    private static unsafe bool BuildDefaultLayout(uint dockspaceId, MapEditorView view)
    {
        if (ImGuiP.DockBuilderGetNode(dockspaceId).Handle != null)
            return false;

        ImGuiP.DockBuilderAddNode(dockspaceId, (ImGuiDockNodeFlags)ImGuiDockNodeFlagsPrivate.Space);
        ImGuiP.DockBuilderSetNodeSize(dockspaceId, ImGui.GetContentRegionAvail());

        uint leftId;
        uint restId;
        ImGuiP.DockBuilderSplitNode(dockspaceId, ImGuiDir.Left, 0.18f, &leftId, &restId);

        uint mapListId;
        uint mapContentsId;
        ImGuiP.DockBuilderSplitNode(leftId, ImGuiDir.Up, 0.45f, &mapListId, &mapContentsId);

        uint rightId;
        uint centerId;
        ImGuiP.DockBuilderSplitNode(restId, ImGuiDir.Right, 0.25f / 0.82f, &rightId, &centerId);

        var idx = view.ViewIndex;
        ImGuiP.DockBuilderDockWindow($@"{LOC.Get("MAP_Window_Map_List")}##mapEditor_MapList_{idx}", mapListId);
        ImGuiP.DockBuilderDockWindow($@"{LOC.Get("MAP_Window_Map_Contents")}##mapEditor_MapContents_{idx}", mapContentsId);
        ImGuiP.DockBuilderDockWindow($@"{LOC.Get("MAP_Window_Properties")}##mapEditor_Properties_{idx}", rightId);
        ImGuiP.DockBuilderDockWindow($@"{LOC.Get("MAP_Window_Tools")}##mapEditor_ToolWindow_{idx}", rightId);
        ImGuiP.DockBuilderDockWindow($@"{LOC.Get("MAP_Window_Map_Data")}##mapEditor_MapData_{idx}", centerId);

        foreach (var viewport in view.ViewportHandler.Viewports)
        {
            if (viewport?.Viewport is StudioCore.Editors.Viewport.VulkanViewport vp)
            {
                ImGuiP.DockBuilderDockWindow($@"{LOC.Get("VIEWPORT_Window_Name")}###{vp.ID}", centerId);
            }
        }

        ImGuiP.DockBuilderFinish(dockspaceId);
        return true;
    }
}

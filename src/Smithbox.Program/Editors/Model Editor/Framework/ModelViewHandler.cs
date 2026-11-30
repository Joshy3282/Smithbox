using Hexa.NET.ImGui;
using StudioCore.Application;
using StudioCore.Editors.TextEditor;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace StudioCore.Editors.ModelEditor;

public class ModelViewHandler
{
    public ModelEditorScreen Editor;
    public ProjectEntry Project;

    public List<ModelEditorView> Views = new();
    public ModelEditorView ActiveView;

    public bool AddNewView = false;
    public ModelEditorView ViewToClose = null;

    public ModelViewHandler(ModelEditorScreen editor, ProjectEntry project)
    {
        Editor = editor;
        Project = project;

        var initialView = new ModelEditorView(Editor, Project, 0);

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

    public ModelEditorView AddView()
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

        ModelEditorView view = new(Editor, Project, index);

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

    public bool RemoveView(ModelEditorView view)
    {
        if (!Views.Contains(view))
        {
            return false;
        }

        // The models of this view are bound to its render scene, so they can't outlive it.
        // Unsaved changes are kept in the model bank, so the models can be loaded again in another view.
        view.UnloadAllModels();

        Views[view.ViewIndex] = null;

        // Its render pipeline's queues would otherwise keep running every frame, and its GPU targets stay allocated
        view.Dispose();

        if (view == ActiveView || ActiveView == null)
        {
            ActiveView = Views.FindLast(e => e != null);
        }

        return true;
    }

    /// <summary>
    /// Releases every view's viewport, for the project closing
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
            ImGui.SetNextWindowClass(ref GUI.DockGroup_ModelEditor);
            if (ImGui.Begin($@"{displayTitle}###ModelEditorView##{view.ViewIndex}", GUI.GetDisplayViewWindowFlags()))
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

            var dsid = ImGui.GetID($"DockSpace_ModelEdit_View{view.ViewIndex}_v3");
            var builtLayout = BuildDefaultLayout(dsid, view);
            if (builtLayout)
            {
                _pendingFocusFrames[view.ViewIndex] = 2;
            }
            ImGui.DockSpace(dsid, new Vector2(0, 0), ref GUI.DockGroup_ModelEditorView);

            view.Display(dsid, view.ViewIndex, Editor.CommandQueue.DoFocus && view == activeView, view == activeView);

            if (_pendingFocusFrames.TryGetValue(view.ViewIndex, out var frames) && frames > 0)
            {
                ImGui.SetWindowFocus($@"{LOC.Get("MODEL_Window_Properties")}##modelEditor_Properties_{view.ViewIndex}");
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

    private static unsafe bool BuildDefaultLayout(uint dockspaceId, ModelEditorView view)
    {
        if (ImGuiP.DockBuilderGetNode(dockspaceId).Handle != null)
            return false;

        ImGuiP.DockBuilderAddNode(dockspaceId, (ImGuiDockNodeFlags)ImGuiDockNodeFlagsPrivate.Space);
        ImGuiP.DockBuilderSetNodeSize(dockspaceId, ImGui.GetContentRegionAvail());

        uint leftId;
        uint restId;
        ImGuiP.DockBuilderSplitNode(dockspaceId, ImGuiDir.Left, 0.24f, &leftId, &restId);

        uint sourceListId;
        uint leftBottomId;
        ImGuiP.DockBuilderSplitNode(leftId, ImGuiDir.Up, 0.40f, &sourceListId, &leftBottomId);

        uint fileListId;
        uint contentsId;
        ImGuiP.DockBuilderSplitNode(leftBottomId, ImGuiDir.Up, 0.50f, &fileListId, &contentsId);

        uint rightId;
        uint centerId;
        ImGuiP.DockBuilderSplitNode(restId, ImGuiDir.Right, 0.25f / 0.76f, &rightId, &centerId);

        var idx = view.ViewIndex;
        ImGuiP.DockBuilderDockWindow($@"{LOC.Get("MODEL_Window_Source_List")}##modelEditor_SourceList_{idx}", sourceListId);
        ImGuiP.DockBuilderDockWindow($@"{LOC.Get("MODEL_Window_File_List")}##modelEditor_FileList_{idx}", fileListId);
        ImGuiP.DockBuilderDockWindow($@"{LOC.Get("MODEL_Window_Model_Contents")}##modelEditor_Contents_{idx}", contentsId);
        ImGuiP.DockBuilderDockWindow($@"{LOC.Get("MODEL_Window_Properties")}##modelEditor_Properties_{idx}", rightId);
        ImGuiP.DockBuilderDockWindow($@"{LOC.Get("MODEL_Window_Tools")}##modelEditor_ToolWindow_{idx}", rightId);

        if (view.ViewportWindow?.Viewport is StudioCore.Editors.Viewport.VulkanViewport vp)
        {
            ImGuiP.DockBuilderDockWindow($@"{LOC.Get("VIEWPORT_Window_Name")}###{vp.ID}", centerId);
        }

        ImGuiP.DockBuilderFinish(dockspaceId);
        return true;
    }
}

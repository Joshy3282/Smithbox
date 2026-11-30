using Hexa.NET.ImGui;
using System.Numerics;

namespace StudioCore.Editors.HavokEditor;

public class HavokViewHandler
{
    public HavokEditorScreen Editor;
    public ProjectEntry Project;

    public List<HavokEditorView> Views = new();
    public HavokEditorView ActiveView;

    public bool AddNewView = false;
    public HavokEditorView ViewToClose = null;

    public HavokViewHandler(HavokEditorScreen editor, ProjectEntry project)
    {
        Editor = editor;
        Project = project;

        var initialView = new HavokEditorView(Editor, Project, 0);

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

    public HavokEditorView AddView()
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

        HavokEditorView view = new(Editor, Project, index);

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

    public bool RemoveView(HavokEditorView view)
    {
        if (!Views.Contains(view))
        {
            return false;
        }

        Views[view.ViewIndex] = null;

        // Stop the closed view's script file watchers
        view.Tools.CharacterReloader.Dispose();

        if (view == ActiveView || ActiveView == null)
        {
            ActiveView = Views.FindLast(e => e != null);
        }

        return true;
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
            ImGui.SetNextWindowClass(ref Editor.EditorDockGroup);
            if (ImGui.Begin($@"{displayTitle}###{(Editor.BehaviorMode ? "BehaviorHavokView" : "HavokEditorView")}##{view.ViewIndex}", GUI.GetDisplayViewWindowFlags()))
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

            var dsid = ImGui.GetID($"DockSpace_{Editor.IdPrefix}_View{view.ViewIndex}_v3");
            if (BuildDefaultLayout(dsid, view.ViewIndex, Editor))
                _pendingFocusFrames[view.ViewIndex] = 3;
            ImGui.DockSpace(dsid, new Vector2(0, 0), ref Editor.ViewDockGroup);

            view.Display(dsid, view.ViewIndex, Editor.CommandQueue.DoFocus && view == activeView, view == activeView);

            if (_pendingFocusFrames.TryGetValue(view.ViewIndex, out var frames) && frames > 0)
            {
                if (Editor.BehaviorMode)
                    ImGui.SetWindowFocus("###BehaviorEditorViewport");
                else
                    ImGui.SetWindowFocus($@"{LOC.Get("HAVOK_Window_Properties")}##{Editor.IdPrefix}_Properties_{view.ViewIndex}");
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

    private static unsafe bool BuildDefaultLayout(uint dockspaceId, int idx, HavokEditorScreen editor)
    {
        if (ImGuiP.DockBuilderGetNode(dockspaceId).Handle != null)
            return false;

        ImGuiP.DockBuilderAddNode(dockspaceId, (ImGuiDockNodeFlags)ImGuiDockNodeFlagsPrivate.Space);
        ImGuiP.DockBuilderSetNodeSize(dockspaceId, ImGui.GetContentRegionAvail());

        uint leftId;
        uint restId;
        ImGuiP.DockBuilderSplitNode(dockspaceId, ImGuiDir.Left, 0.22f, &leftId, &restId);

        uint rightId;
        uint centerId;
        ImGuiP.DockBuilderSplitNode(restId, ImGuiDir.Right, 0.28f / 0.78f, &rightId, &centerId);

        var p = editor.IdPrefix;
        if (editor.BehaviorMode)
        {
            uint filesId;
            uint categoriesId;
            ImGuiP.DockBuilderSplitNode(leftId, ImGuiDir.Up, 0.45f, &filesId, &categoriesId);

            ImGuiP.DockBuilderDockWindow($@"{LOC.Get("HAVOK_Window_File_List")}##{p}_FileList_{idx}", filesId);
            ImGuiP.DockBuilderDockWindow($@"###{p}_BehaviorCategories_{idx}", categoriesId);
        }
        else
        {
            uint catId;
            uint leftBottomId;
            ImGuiP.DockBuilderSplitNode(leftId, ImGuiDir.Up, 0.25f, &catId, &leftBottomId);

            uint binderId;
            uint fileId;
            ImGuiP.DockBuilderSplitNode(leftBottomId, ImGuiDir.Up, 0.45f, &binderId, &fileId);

            ImGuiP.DockBuilderDockWindow($@"{LOC.Get("HAVOK_Window_Category_List")}##{p}_CategoryList_{idx}", catId);
            ImGuiP.DockBuilderDockWindow($@"{LOC.Get("HAVOK_Window_Binder_List")}##{p}_BinderList_{idx}", binderId);
            ImGuiP.DockBuilderDockWindow($@"{LOC.Get("HAVOK_Window_File_List")}##{p}_FileList_{idx}", fileId);
            ImGuiP.DockBuilderDockWindow($@"###{p}_BehaviorCategories_{idx}", catId);
        }

        ImGuiP.DockBuilderDockWindow($@"{LOC.Get("HAVOK_Window_Contents")}##{p}_Contents_{idx}", centerId);
        ImGuiP.DockBuilderDockWindow($@"{LOC.Get("HAVOK_Window_Graph")}##{p}_Graph_{idx}", centerId);
        ImGuiP.DockBuilderDockWindow($@"{LOC.Get("HAVOK_Window_Script")}##{p}_Script_{idx}", centerId);
        if (editor.BehaviorMode)
        {
            ImGuiP.DockBuilderDockWindow("###BehaviorEditorViewport", rightId);
            ImGuiP.DockBuilderDockWindow($"###{p}_Animation", rightId);
        }
        ImGuiP.DockBuilderDockWindow($@"{LOC.Get("HAVOK_Window_Properties")}##{p}_Properties_{idx}", rightId);
        ImGuiP.DockBuilderDockWindow($@"{LOC.Get("HAVOK_Window_Tools")}##{p}_Tools_{idx}", rightId);

        ImGuiP.DockBuilderFinish(dockspaceId);
        return true;
    }
}

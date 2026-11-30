using Hexa.NET.ImGui;
using System.Numerics;

namespace StudioCore.Editors.FxEditor;

/// <summary>
/// The FX Editor's views: each has its own selection, undo history and viewport, over the one shared effect bank
/// </summary>
public class FxViewHandler
{
    public FxEditorScreen Editor;
    public ProjectEntry Project;

    public List<FxEditorView> Views = new();
    public FxEditorView ActiveView;

    public bool AddNewView = false;
    public FxEditorView ViewToClose = null;

    public FxViewHandler(FxEditorScreen editor, ProjectEntry project)
    {
        Editor = editor;
        Project = project;

        var initialView = new FxEditorView(Editor, Project, 0);

        Views = [initialView];
        ActiveView = initialView;
    }

    /// <summary>The open views (closed views leave a null in <see cref="Views"/> so their index can be reused)</summary>
    public IEnumerable<FxEditorView> OpenViews => Views.Where(e => e != null);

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
                // After the frame's draw (FxEditorScreen.Draw), as the viewport may still be drawn this frame
                ViewToClose = ActiveView;
            }
        }
    }

    public FxEditorView AddView()
    {
        var index = 0;
        while (index < Views.Count)
        {
            if (Views[index] == null)
                break;

            index++;
        }

        FxEditorView view = new(Editor, Project, index);

        if (index < Views.Count)
            Views[index] = view;
        else
            Views.Add(view);

        ActiveView = view;

        return view;
    }

    public bool RemoveView(FxEditorView view)
    {
        if (!Views.Contains(view))
            return false;

        Views[view.ViewIndex] = null;

        // Its render pipeline would otherwise keep its GPU targets, and its effect display its textures
        view.Dispose();

        if (view == ActiveView || ActiveView == null)
            ActiveView = Views.FindLast(e => e != null);

        return true;
    }

    /// <summary>
    /// Releases every view's viewport, for the project closing
    /// </summary>
    public void DisposeViews()
    {
        foreach (var view in OpenViews)
            view.Dispose();
    }

    public int CountViews()
    {
        return Views.Count(e => e != null);
    }

    public void HandleViews(uint editorDockspaceId)
    {
        var activeView = ActiveView;

        foreach (var view in Views)
        {
            if (view == null)
                continue;

            var displayTitle = LOC.Get("EDITOR_Active_View");

            if (view != activeView)
                displayTitle = LOC.Get("EDITOR_Inactive_View");

            displayTitle = $"{displayTitle} [{view.ViewIndex}]";

            ImGui.SetNextWindowSize(new Vector2(300.0f, 200.0f) * DPI.UIScale(), ImGuiCond.FirstUseEver);

            if (CountViews() == 1)
                displayTitle = LOC.Get("EDITOR_Active_View");

            ImGui.SetNextWindowDockID(editorDockspaceId, ImGuiCond.FirstUseEver);
            ImGui.SetNextWindowClass(ref GUI.DockGroup_FxEditor);
            if (ImGui.Begin($@"{displayTitle}###FxEditorView##{view.ViewIndex}", GUI.GetDisplayViewWindowFlags()))
            {
                if (ImGui.IsItemClicked(ImGuiMouseButton.Left))
                    ActiveView = view;

                if (ImGui.BeginPopupContextItem())
                {
                    if (ImGui.MenuItem($"{LOC.Get("EDITOR_Add_View")}##addView"))
                        AddNewView = true;

                    // Don't let the user close the only view
                    if (CountViews() > 1)
                    {
                        if (ImGui.MenuItem($"{LOC.Get("EDITOR_Close_View")}##closeView"))
                            ViewToClose = view;
                    }

                    ImGui.EndPopup();
                }
            }

            var dsid = ImGui.GetID($"DockSpace_FxEditor_View{view.ViewIndex}_v3");
            if (BuildDefaultLayout(dsid, view))
                _pendingFocusFrames[view.ViewIndex] = 3;
            ImGui.DockSpace(dsid, new Vector2(0, 0), ref GUI.DockGroup_FxEditorView);

            view.Display(dsid);

            if (_pendingFocusFrames.TryGetValue(view.ViewIndex, out var frames) && frames > 0)
            {
                ImGui.SetWindowFocus($"###fxEditor_Inspector_{view.ViewIndex}");
                _pendingFocusFrames[view.ViewIndex] = frames - 1;
            }

            ImGui.End();
        }

        if (AddNewView)
        {
            AddView();
            AddNewView = false;
        }

    }

    private readonly Dictionary<int, int> _pendingFocusFrames = new();

    private static unsafe bool BuildDefaultLayout(uint dockspaceId, FxEditorView view)
    {
        if (ImGuiP.DockBuilderGetNode(dockspaceId).Handle != null)
            return false;

        ImGuiP.DockBuilderAddNode(dockspaceId, (ImGuiDockNodeFlags)ImGuiDockNodeFlagsPrivate.Space);
        ImGuiP.DockBuilderSetNodeSize(dockspaceId, ImGui.GetContentRegionAvail());

        uint leftId;
        uint restId;
        ImGuiP.DockBuilderSplitNode(dockspaceId, ImGuiDir.Left, 0.22f, &leftId, &restId);

        uint listId;
        uint treeId;
        ImGuiP.DockBuilderSplitNode(leftId, ImGuiDir.Up, 0.45f, &listId, &treeId);

        uint rightId;
        uint centerId;
        ImGuiP.DockBuilderSplitNode(restId, ImGuiDir.Right, 0.28f / 0.78f, &rightId, &centerId);

        var idx = view.ViewIndex;
        ImGuiP.DockBuilderDockWindow($"###fxEditor_EffectList_{idx}", listId);
        ImGuiP.DockBuilderDockWindow($"###fxEditor_EffectTree_{idx}", treeId);
        ImGuiP.DockBuilderDockWindow($"###fxEditor_Inspector_{idx}", rightId);
        ImGuiP.DockBuilderDockWindow($"###fxEditor_CurveEditor_{idx}", rightId);
        ImGuiP.DockBuilderDockWindow($"###fxEditor_Tools_{idx}", rightId);

        if (view.ViewportWindow?.Viewport is StudioCore.Editors.Viewport.VulkanViewport vp)
        {
            ImGuiP.DockBuilderDockWindow($@"{LOC.Get("VIEWPORT_Window_Name")}###{vp.ID}", centerId);
        }

        ImGuiP.DockBuilderFinish(dockspaceId);
        return true;
    }
}

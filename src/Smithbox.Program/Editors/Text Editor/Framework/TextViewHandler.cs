using Hexa.NET.ImGui;
using StudioCore.Application;
using StudioCore.Editors.TextureViewer;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Text;
using System.Threading.Tasks;

namespace StudioCore.Editors.TextEditor;

public class TextViewHandler
{
    public TextEditorScreen Editor;
    public ProjectEntry Project;

    public List<TextEditorView> TexViews = new();
    public TextEditorView ActiveView;

    public bool AddNewView = false;
    public TextEditorView ViewToClose = null;

    public TextViewHandler(TextEditorScreen editor, ProjectEntry project)
    {
        Editor = editor;
        Project = project;

        var initialView = new TextEditorView(Editor, Project, 0);

        TexViews = [initialView];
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
            RemoveView(ActiveView);
        }
    }

    public TextEditorView AddView()
    {
        var index = 0;
        while (index < TexViews.Count)
        {
            if (TexViews[index] == null)
            {
                break;
            }

            index++;
        }

        TextEditorView view = new(Editor, Project, index);

        if (index < TexViews.Count)
        {
            TexViews[index] = view;
        }
        else
        {
            TexViews.Add(view);
        }

        ActiveView = view;

        return view;
    }

    public bool RemoveView(TextEditorView view)
    {
        if (!TexViews.Contains(view))
        {
            return false;
        }

        TexViews[view.ViewIndex] = null;

        if (view == ActiveView || ActiveView == null)
        {
            ActiveView = TexViews.FindLast(e => e != null);
        }

        return true;
    }

    public int CountViews()
    {
        return TexViews.Where(e => e != null).Count();
    }

    public void HandleViews(uint editorDockspaceId)
    {
        var activeView = ActiveView;

        foreach (var view in TexViews)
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
            ImGui.SetNextWindowClass(ref GUI.DockGroup_TextEditor);
            if (ImGui.Begin($@"{displayTitle}###TextEditorView##{view.ViewIndex}", GUI.GetInnerWindowFlags()))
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

                    // Closes BeginPopupContextItem (was EndMenu, which unbalanced ImGui's stack)
                    ImGui.EndPopup();
                }
            }

            var dsid = ImGui.GetID($"DockSpace_TextEditor_View{view.ViewIndex}_v3");
            if (BuildDefaultLayout(dsid, view.ViewIndex))
                _pendingFocusFrames[view.ViewIndex] = 3;
            ImGui.DockSpace(dsid, new Vector2(0, 0), ref GUI.DockGroup_TextEditorView);

            view.Display(dsid, view.ViewIndex, Editor.CommandQueue.DoFocus && view == activeView, view == activeView);

            if (_pendingFocusFrames.TryGetValue(view.ViewIndex, out var frames) && frames > 0)
            {
                ImGui.SetWindowFocus($"###textEditor_TextContents_{view.ViewIndex}");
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

    private static unsafe bool BuildDefaultLayout(uint dockspaceId, int idx)
    {
        if (ImGuiP.DockBuilderGetNode(dockspaceId).Handle != null)
            return false;

        ImGuiP.DockBuilderAddNode(dockspaceId, (ImGuiDockNodeFlags)ImGuiDockNodeFlagsPrivate.Space);
        ImGuiP.DockBuilderSetNodeSize(dockspaceId, ImGui.GetContentRegionAvail());

        uint leftId;
        uint restId;
        ImGuiP.DockBuilderSplitNode(dockspaceId, ImGuiDir.Left, 0.20f, &leftId, &restId);

        uint containerId;
        uint fileId;
        ImGuiP.DockBuilderSplitNode(leftId, ImGuiDir.Up, 0.35f, &containerId, &fileId);

        uint entriesId;
        uint rightId;
        ImGuiP.DockBuilderSplitNode(restId, ImGuiDir.Left, 0.30f / 0.80f, &entriesId, &rightId);

        ImGuiP.DockBuilderDockWindow($@"###textEditor_ContainerList_{idx}", containerId);
        ImGuiP.DockBuilderDockWindow($@"###textEditor_FileList_{idx}", fileId);
        ImGuiP.DockBuilderDockWindow($@"###textEditor_TextEntryList_{idx}", entriesId);
        ImGuiP.DockBuilderDockWindow($@"###textEditor_TextContents_{idx}", rightId);
        ImGuiP.DockBuilderDockWindow($@"###textEditor_ToolWindow_{idx}", rightId);

        ImGuiP.DockBuilderFinish(dockspaceId);
        return true;
    }
}

using Hexa.NET.ImGui;
using StudioCore.Application;
using StudioCore.Utilities;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Numerics;

namespace StudioCore.Preferences;

public class InterfacePrefs
{
    public static Type GetPrefType()
    {
        return typeof(InterfacePrefs);
    }

    #region General
    public static PreferenceItem Interface_UI_Scale()
    {
        return new PreferenceItem
        {
            OrderID = 0,
            Category = PreferenceCategory.Interface,
            Spacer = true,
            InlineName = false,

            Section = SectionCategory.General,

            Title = "PREF_Interface_UI_Scale",
            Description = "PREF_Interface_UI_Scale_TT",

            Draw = () => {
                DPI.ApplyInputWidth();
                // AlwaysClamp keeps a typed (ctrl+click) value inside the range: a scale of 0 would collapse the UI
                ImGui.SliderFloat("##inputValue", ref PreferencesUtil.TempScale, CFG.MinUIScale, CFG.MaxUIScale, "%.2f",
                    ImGuiSliderFlags.AlwaysClamp);

                if (ImGui.IsItemDeactivatedAfterEdit())
                {
                    CFG.Current.Interface.Interface_UI_Scale = (float)Math.Round(PreferencesUtil.TempScale * 20) / 20;
                    PreferencesUtil.TempScale = CFG.Current.Interface.Interface_UI_Scale;
                    DPI.UIScaleChanged?.Invoke(null, EventArgs.Empty);
                }

                ImGui.SameLine();

                if (ImGui.Button("Reset", DPI.SelectorButtonSize))
                {
                    CFG.Current.Interface.Interface_UI_Scale = CFG.Default.Interface.Interface_UI_Scale;
                    PreferencesUtil.TempScale = CFG.Current.Interface.Interface_UI_Scale;
                    DPI.UIScaleChanged?.Invoke(null, EventArgs.Empty);
                }
            }
        };
    }

    public static PreferenceItem Interface_Scale_by_DPI()
    {
        return new PreferenceItem
        {
            OrderID = 1,
            Category = PreferenceCategory.Interface,
            Spacer = true,

            Section = SectionCategory.General,

            Title = "PREF_Interface_Scale_by_DPI",
            Description = "PREF_Interface_Scale_by_DPI_TT",

            Draw = () => {
                ImGui.Checkbox($"##inputValue", ref CFG.Current.Interface.Interface_Scale_by_DPI);

                if (ImGui.IsItemDeactivatedAfterEdit())
                {
                    DPI.UIScaleChanged?.Invoke(null, EventArgs.Empty);
                }

            },
            PostDraw = () =>
            {
                ImGui.TextDisabled($"DPI: {(DPI.Dpi / 96).ToString("P0", new NumberFormatInfo { PercentPositivePattern = 1, PercentNegativePattern = 1 })}");
            }
        };
    }

    public static PreferenceItem Interface_Font_Size()
    {
        return new PreferenceItem
        {
            OrderID = 2,
            Category = PreferenceCategory.Interface,
            Spacer = true,
            InlineName = false,

            Section = SectionCategory.General,

            Title = "PREF_Interface_Font_Size",
            Description = "PREF_Interface_Font_Size_TT",

            Draw = () => {
                DPI.ApplyInputWidth();
                ImGui.SliderFloat("##inputValue", ref CFG.Current.Interface.Interface_Font_Size, CFG.MinFontSize, CFG.MaxFontSize, "%.0f",
                    ImGuiSliderFlags.AlwaysClamp);

                if (ImGui.IsItemDeactivatedAfterEdit())
                {
                    CFG.Current.Interface.Interface_Font_Size = (float)Math.Round(CFG.Current.Interface.Interface_Font_Size);
                    DPI.UIScaleChanged?.Invoke(null, EventArgs.Empty);
                }
            }
        };
    }

    public static PreferenceItem Interface_Alias_Wordwrap_General()
    {
        return new PreferenceItem
        {
            OrderID = 3,
            Category = PreferenceCategory.Interface,
            Spacer = true,

            Section = SectionCategory.General,

            Title = "PREF_Interface_Alias_Wordwrap_General",
            Description = "PREF_Interface_Alias_Wordwrap_General_TT",

            Draw = () => {
                ImGui.Checkbox("##inputValue", ref CFG.Current.Interface.Interface_Alias_Wordwrap_General);
            }
        };
    }

    public static PreferenceItem Interface_Alias_Wordwrap_Map_Editor()
    {
        return new PreferenceItem
        {
            OrderID = 4,
            Category = PreferenceCategory.Interface,
            Spacer = true,

            Section = SectionCategory.General,

            Title = "PREF_Interface_Alias_Wordwrap_Map_Editor",
            Description = "PREF_Interface_Alias_Wordwrap_Map_Editor_TT",

            Draw = () => {
                ImGui.Checkbox("##inputValue", ref CFG.Current.Interface.Interface_Alias_Wordwrap_Map_Editor);
            }
        };
    }
    public static PreferenceItem Interface_Alias_Wordwrap_Model_Editor()
    {
        return new PreferenceItem
        {
            OrderID = 5,
            Category = PreferenceCategory.Interface,
            Spacer = true,

            Section = SectionCategory.General,

            Title = "PREF_Interface_Alias_Wordwrap_Model_Editor",
            Description = "PREF_Interface_Alias_Wordwrap_Model_Editor_TT",

            Draw = () => {
                ImGui.Checkbox("##inputValue", ref CFG.Current.Interface.Interface_Alias_Wordwrap_Model_Editor);
            }
        };
    }
    public static PreferenceItem Interface_Alias_Wordwrap_Animation_Editor()
    {
        return new PreferenceItem
        {
            OrderID = 6,
            Category = PreferenceCategory.Interface,
            Spacer = true,

            Section = SectionCategory.General,

            Title = "PREF_Interface_Alias_Wordwrap_Animation_Editor",
            Description = "PREF_Interface_Alias_Wordwrap_Animation_Editor_TT",

            Draw = () => {
                ImGui.Checkbox("##inputValue", ref CFG.Current.Interface.Interface_Alias_Wordwrap_Animation_Editor);
            }
        };
    }
    public static PreferenceItem Interface_Allow_Window_Movement()
    {
        return new PreferenceItem
        {
            OrderID = 7,
            Category = PreferenceCategory.Interface,
            Spacer = true,

            Section = SectionCategory.General,

            Title = "PREF_Interface_Allow_Window_Movement",
            Description = "PREF_Interface_Allow_Window_Movement_TT",

            Draw = () => {
                ImGui.Checkbox("##inputValue", ref CFG.Current.Interface.Interface_Allow_Window_Movement);
            }
        };
    }

    #endregion

    #region Editor Tabs
    public static PreferenceItem Interface_Editor_Rail_Order()
    {
        return new PreferenceItem
        {
            OrderID = 2,
            Category = PreferenceCategory.Interface,
            Spacer = true,

            Section = SectionCategory.EditorRail,

            Title = "PREF_Interface_Editor_Rail_Order",
            Description = "PREF_Interface_Editor_Rail_Order_TT",

            Draw = () => {
                ImGui.BeginDisabled(!EditorRail.HasCustomOrder);

                if (ImGui.Button($"{LOC.Get("PREF_Interface_Editor_Rail_Order_Reset")}##resetRailOrder",
                        DPI.SelectorButtonSize))
                {
                    EditorRail.ResetOrder();
                }

                ImGui.EndDisabled();
            }
        };
    }

    public static PreferenceItem Interface_Editor_Rail_Colors()
    {
        var editors = EditorRail.AllEditors().ToList();

        return new PreferenceItem
        {
            OrderID = 3,
            Category = PreferenceCategory.Interface,
            Spacer = true,
            InlineName = false,

            Section = SectionCategory.EditorRail,

            Title = "PREF_Interface_Editor_Rail_Colors",
            SearchText = LOC.Get("PREF_Interface_Editor_Rail_Colors_TT") + " " +
                         string.Join(" ", editors.Select(e => LOC.Get(e.LabelKey))),

            Draw = () => {
                ImGui.TextDisabled(LOC.Get("PREF_Interface_Editor_Rail_Colors_TT"));

                if (!ImGui.BeginTable("editorTabColorGrid", 3,
                        ImGuiTableFlags.SizingStretchSame | ImGuiTableFlags.BordersInnerV))
                    return;

                foreach (var (id, labelKey) in editors)
                {
                    CFG.Current.Interface.Interface_Editor_Rail_Colors ??= new Dictionary<string, Vector3>();
                    var colors = CFG.Current.Interface.Interface_Editor_Rail_Colors;

                    var isSet = colors.TryGetValue(id, out var color);

                    if (!isSet)
                    {
                        unsafe
                        {
                            var text = *ImGui.GetStyleColorVec4(ImGuiCol.Text);
                            color = new Vector3(text.X, text.Y, text.Z);
                        }
                    }

                    ImGui.TableNextColumn();

                    // The swatch opens the color picker; avoid channel inputs that make this list wide.
                    if (ImGui.ColorEdit3($"##railColor_{id}", ref color,
                            ImGuiColorEditFlags.NoInputs | ImGuiColorEditFlags.NoLabel))
                    {
                        colors[id] = color;
                    }

                    ImGui.SameLine();
                    ImGui.AlignTextToFramePadding();
                    ImGui.TextUnformatted(LOC.Get(labelKey));

                    ImGui.SameLine();
                    ImGui.BeginDisabled(!isSet);

                    if (ImGui.SmallButton($"{LOC.Get("PREF_Interface_Editor_Rail_Colors_Reset")}##railColorReset_{id}"))
                        colors.Remove(id);

                    ImGui.EndDisabled();
                }

                ImGui.EndTable();
            }
        };
    }

    #endregion

    #region Editor Presentation
    public static PreferenceItem Interface_Display_Title_Headers()
    {
        return new PreferenceItem
        {
            OrderID = 0,
            Category = PreferenceCategory.Interface,
            Spacer = true,

            Section = SectionCategory.EditorPresentation,

            Title = "PREF_Interface_Display_Title_Headers",
            Description = "PREF_Interface_Display_Title_Headers_TT",

            Draw = () => {
                ImGui.Checkbox("##inputValue", ref CFG.Current.Interface.Interface_Display_Title_Headers);
            }
        };
    }
    public static PreferenceItem Interface_Display_Searchbar_Minimize()
    {
        return new PreferenceItem
        {
            OrderID = 1,
            Category = PreferenceCategory.Interface,
            Spacer = true,

            Section = SectionCategory.EditorPresentation,

            Title = "PREF_Interface_Display_Searchbar_Minimize",
            Description = "PREF_Interface_Display_Searchbar_Minimize_TT",

            Draw = () => {
                ImGui.Checkbox("##inputValue", ref CFG.Current.Interface.Interface_Display_Searchbar_Minimize);
            }
        };
    }

    public static PreferenceItem Interface_Vanilla_Highlight()
    {
        return new PreferenceItem
        {
            OrderID = 2,
            Category = PreferenceCategory.Interface,
            Spacer = true,

            Section = SectionCategory.EditorPresentation,

            Title = "PREF_Interface_Vanilla_Highlight",
            Description = "PREF_Interface_Vanilla_Highlight_TT",

            Draw = () => {
                ImGui.Checkbox("##inputValue", ref CFG.Current.Interface.Interface_Vanilla_Highlight);
            }
        };
    }

    #endregion

    #region Fonts
    public static PreferenceItem Interface_English_Font()
    {
        return new PreferenceItem
        {
            OrderID = 0,
            Category = PreferenceCategory.Interface,
            Spacer = true,
            InlineName = false,

            Section = SectionCategory.Fonts,

            Title = "PREF_English_Font",
            Description = "PREF_English_Font_TT",

            Draw = () => {
                DPI.ApplyInputWidth();
                ImGui.InputText("##inputValue", ref CFG.Current.Interface.English_Font, 255);

                ImGui.SameLine();

                if (ImGui.Button($"{LOC.Get("PREF_Set_Font")}##setFontAction", DPI.SelectorButtonSize))
                {
                    PlatformUtils.Instance.OpenFileDialog(LOC.Get("PREF_Select_Font"), ["*"], out string path);
                    if (File.Exists(path))
                    {
                        CFG.Current.Interface.English_Font = path;
                        Smithbox.FontRebuildRequest = true;
                    }
                }
            }
        };
    }

    public static PreferenceItem Interface_Additional_Fonts()
    {
        return new PreferenceItem
        {
            OrderID = 1,
            Category = PreferenceCategory.Interface,
            Spacer = true,
            InlineName = false,

            Section = SectionCategory.Fonts,

            Title = "PREF_Additional_Fonts",
            SearchText = LOC.Get("PREF_Additional_Font_1_TT") +
                         " Additional Font 1 2 3 4 5 non-English characters",

            Draw = () => {
                ImGui.TextDisabled(LOC.Get("PREF_Additional_Font_1_TT"));

                if (!ImGui.BeginTable("additionalFontGrid", 2,
                        ImGuiTableFlags.SizingStretchSame | ImGuiTableFlags.BordersInnerV))
                    return;

                DrawAdditionalFont("PREF_Additional_Font_1", "additionalFont1",
                    ref CFG.Current.Interface.Additional_Font_1);
                DrawAdditionalFont("PREF_Additional_Font_2", "additionalFont2",
                    ref CFG.Current.Interface.Additional_Font_2);
                DrawAdditionalFont("PREF_Additional_Font_3", "additionalFont3",
                    ref CFG.Current.Interface.Additional_Font_3);
                DrawAdditionalFont("PREF_Additional_Font_4", "additionalFont4",
                    ref CFG.Current.Interface.Additional_Font_4);
                DrawAdditionalFont("PREF_Additional_Font_5", "additionalFont5",
                    ref CFG.Current.Interface.Additional_Font_5);

                ImGui.EndTable();
            }
        };
    }

    private static void DrawAdditionalFont(string labelKey, string id, ref string path)
    {
        ImGui.TableNextColumn();
        ImGui.AlignTextToFramePadding();
        ImGui.TextDisabled(LOC.Get(labelKey));
        ImGui.SameLine();

        var buttonSize = DPI.SelectorButtonSize;
        var inputWidth = MathF.Max(60f,
            ImGui.GetContentRegionAvail().X - buttonSize.X - ImGui.GetStyle().ItemSpacing.X);
        ImGui.SetNextItemWidth(inputWidth);
        ImGui.InputText($"##{id}", ref path, 255);
        ImGui.SameLine();

        if (ImGui.Button($"{LOC.Get("PREF_Set_Font")}##setFont_{id}", buttonSize))
        {
            PlatformUtils.Instance.OpenFileDialog(LOC.Get("PREF_Select_Font"), ["*"], out string selectedPath);
            if (File.Exists(selectedPath))
            {
                path = selectedPath;
                Smithbox.FontRebuildRequest = true;
            }
        }
    }

    #endregion

    #region Theme
    public static PreferenceItem ThemeSelector()
    {
        return new PreferenceItem
        {
            OrderID = 0,
            Category = PreferenceCategory.Interface,
            Spacer = true,
            InlineName = false,

            Section = SectionCategory.Theme,

            Title = "PREF_Theme_Selection",
            Description = "PREF_Theme_Selection_TT",

            Draw = () => {
                var folder = ProjectUtils.GetThemeFolder();

                var files = Directory.EnumerateFiles(folder);

                var themeFiles = new List<string>();
                foreach (var file in files)
                {
                    var filename = Path.GetFileNameWithoutExtension(file);
                    themeFiles.Add(filename);
                }

                DPI.ApplyInputWidth();
                if (ImGui.BeginCombo("##themeSelect", PreferencesUtil.CurrentThemeName))
                {
                    foreach (var entry in themeFiles)
                    {
                        if (ImGui.Selectable(entry, entry == PreferencesUtil.CurrentThemeName))
                        {
                            PreferencesUtil.CurrentThemeName = entry;
                            CFG.Current.Interface.Interface_Selected_Theme = PreferencesUtil.CurrentThemeName;
                            UI.LoadTheme(entry);
                        }
                    }

                    ImGui.EndCombo();
                }

                if (ImGui.Button($"{LOC.Get("PREF_Theme_Reset")}##themeReset", DPI.SelectorButtonSize))
                {
                    UI.LoadDefault();
                }

                ImGui.SameLine();

                if (ImGui.Button($"{LOC.Get("PREF_Theme_Open_Folder")}##themeOpenFolder", DPI.SelectorButtonSize))
                {
                    StudioCore.Platforms.PlatformServices.Current.OpenFolder(Path.Join(AppContext.BaseDirectory, "Assets", "Themes"));
                }
            }
        };
    }

    // NB: not split up for user ease-of-use, as otherwise the ordering would be messy.
    // However, this does mean the search doesn't see the colorEdit names
    public static PreferenceItem ThemeBuilder()
    {
        return new PreferenceItem
        {
            OrderID = 0,
            Category = PreferenceCategory.Interface,
            Spacer = true,
            InlineName = false,

            Section = SectionCategory.ThemeBuilder,

            Title = "PREF_Theme_Builder",
            Description = "SYS_Blank",

            Draw = () => {
                DPI.ApplyInputWidth(250f);
                ImGui.InputText("##themeName", ref PreferencesUtil.NewThemeName, 255);

                ImGui.SameLine();

                if (ImGui.Button($"{LOC.Get("PREF_Theme_Builder_Save")}##themeBuilderSave", DPI.SelectorButtonSize))
                {
                    UI.ExportTheme(PreferencesUtil.NewThemeName);
                }

                var flags = ImGuiColorEditFlags.AlphaOpaque | ImGuiColorEditFlags.NoInputs;

                // Theme Editor
                GUI.SimpleHeader(
                    LOC.Get("PREF_Theme_Editor"),
                    LOC.Get("PREF_Theme_Editor_TT"));

                ImGui.BeginTable("themeColorGroup0", 3, ImGuiTableFlags.SizingStretchSame | ImGuiTableFlags.BordersInnerV);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_MainBg")}##ImGui_MainBg",
                    ref UI.Current.ImGui_MainBg, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_ChildBg")}##ImGui_ChildBg",
                    ref UI.Current.ImGui_ChildBg, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_PopupBg")}##ImGui_PopupBg",
                    ref UI.Current.ImGui_PopupBg, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Border")}##ImGui_Border",
                    ref UI.Current.ImGui_Border, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_TitleBarBg")}##ImGui_TitleBarBg",
                    ref UI.Current.ImGui_TitleBarBg, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_TitleBarBg_Active")}##ImGui_TitleBarBg_Active",
                    ref UI.Current.ImGui_TitleBarBg_Active, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_MenuBarBg")}##ImGui_MenuBarBg",
                    ref UI.Current.ImGui_MenuBarBg, flags);

                // Moveable Window

                ImGui.EndTable();

                GUI.SimpleHeader(
                    LOC.Get("PREF_Theme_Editor_Moveable_Window"),
                    LOC.Get("PREF_Theme_Editor_Moveable_Window_TT"));

                ImGui.BeginTable("themeColorGroup1", 3, ImGuiTableFlags.SizingStretchSame | ImGuiTableFlags.BordersInnerV);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_Imgui_Moveable_MainBg")}##Imgui_Moveable_MainBg",
                    ref UI.Current.Imgui_Moveable_MainBg, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_Imgui_Moveable_ChildBg")}##Imgui_Moveable_ChildBg",
                    ref UI.Current.Imgui_Moveable_ChildBg, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_Imgui_Moveable_ChildBgSecondary")}##Imgui_Moveable_ChildBgSecondary",
                    ref UI.Current.Imgui_Moveable_ChildBgSecondary, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_Imgui_Moveable_Header")}##Imgui_Moveable_Header",
                    ref UI.Current.Imgui_Moveable_Header, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_Imgui_Moveable_TitleBg")}##Imgui_Moveable_TitleBg",
                    ref UI.Current.Imgui_Moveable_TitleBg, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_Imgui_Moveable_TitleBg_Active")}##Imgui_Moveable_TitleBg_Active",
                    ref UI.Current.Imgui_Moveable_TitleBg_Active, flags);

                // Scrollbar

                ImGui.EndTable();

                GUI.SimpleHeader(
                    LOC.Get("PREF_Theme_Editor_Scrollbar"),
                    LOC.Get("PREF_Theme_Editor_Scrollbar_TT"));

                ImGui.BeginTable("themeColorGroup2", 3, ImGuiTableFlags.SizingStretchSame | ImGuiTableFlags.BordersInnerV);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_ScrollbarBg")}##ImGui_ScrollbarBg",
                    ref UI.Current.ImGui_ScrollbarBg, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_ScrollbarGrab")}##ImGui_ScrollbarGrab",
                    ref UI.Current.ImGui_ScrollbarGrab, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_ScrollbarGrab_Hover")}##ImGui_ScrollbarGrab_Hover",
                    ref UI.Current.ImGui_ScrollbarGrab_Hover, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_ScrollbarGrab_Active")}##ImGui_ScrollbarGrab_Active",
                    ref UI.Current.ImGui_ScrollbarGrab_Active, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_SliderGrab")}##ImGui_SliderGrab",
                    ref UI.Current.ImGui_SliderGrab, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_SliderGrab_Active")}##ImGui_SliderGrab_Active",
                    ref UI.Current.ImGui_SliderGrab_Active, flags);

                // Tab

                ImGui.EndTable();

                GUI.SimpleHeader(
                    LOC.Get("PREF_Theme_Editor_Tab"),
                    LOC.Get("PREF_Theme_Editor_Tab_TT"));

                ImGui.BeginTable("themeColorGroup3", 3, ImGuiTableFlags.SizingStretchSame | ImGuiTableFlags.BordersInnerV);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Tab")}##ImGui_Tab",
                    ref UI.Current.ImGui_Tab, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Tab_Hover")}##ImGui_Tab_Hover",
                    ref UI.Current.ImGui_Tab_Hover, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Tab_Active")}##ImGui_Tab_Active",
                    ref UI.Current.ImGui_Tab_Active, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_UnfocusedTab")}##ImGui_UnfocusedTab",
                    ref UI.Current.ImGui_UnfocusedTab, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_UnfocusedTab_Active")}##ImGui_UnfocusedTab_Active",
                    ref UI.Current.ImGui_UnfocusedTab_Active, flags);

                // Button

                ImGui.EndTable();

                GUI.SimpleHeader(
                    LOC.Get("PREF_Theme_Editor_Button"),
                    LOC.Get("PREF_Theme_Editor_Button_TT"));

                ImGui.BeginTable("themeColorGroup4", 3, ImGuiTableFlags.SizingStretchSame | ImGuiTableFlags.BordersInnerV);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Button")}##ImGui_Button",
                    ref UI.Current.ImGui_Button, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Button_Hovered")}##ImGui_Button_Hovered",
                    ref UI.Current.ImGui_Button_Hovered, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_ButtonActive")}##ImGui_ButtonActive",
                    ref UI.Current.ImGui_ButtonActive, flags);

                // Selection

                ImGui.EndTable();

                GUI.SimpleHeader(
                    LOC.Get("PREF_Theme_Editor_Selection"),
                    LOC.Get("PREF_Theme_Editor_Selection_TT"));

                ImGui.BeginTable("themeColorGroup5", 3, ImGuiTableFlags.SizingStretchSame | ImGuiTableFlags.BordersInnerV);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Selection")}##ImGui_Selection",
                    ref UI.Current.ImGui_Selection, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Selection_Hover")}##ImGui_Selection_Hover",
                    ref UI.Current.ImGui_Selection_Hover, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Selection_Active")}##ImGui_Selection_Active",
                    ref UI.Current.ImGui_Selection_Active, flags);


                ImGui.EndTable();

                GUI.SimpleHeader(
                    LOC.Get("PREF_Theme_Editor_Inputs"),
                    LOC.Get("PREF_Theme_Editor_Inputs_TT"));

                ImGui.BeginTable("themeColorGroup6", 3, ImGuiTableFlags.SizingStretchSame | ImGuiTableFlags.BordersInnerV);

                // Inputs
                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Input_Background")}##ImGui_Input_Background",
                    ref UI.Current.ImGui_Input_Background, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Input_Background_Hover")}##ImGui_Input_Background_Hover",
                    ref UI.Current.ImGui_Input_Background_Hover, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Input_Background_Active")}##ImGui_Input_Background_Active",
                    ref UI.Current.ImGui_Input_Background_Active, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Input_CheckMark")}##ImGui_Input_CheckMark",
                    ref UI.Current.ImGui_Input_CheckMark, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Input_Conflict_Background")}##ImGui_Input_Conflict_Background",
                    ref UI.Current.ImGui_Input_Conflict_Background, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Input_Vanilla_Background")}##ImGui_Input_Vanilla_Background",
                    ref UI.Current.ImGui_Input_Vanilla_Background, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Input_Default_Background")}##ImGui_Input_Default_Background",
                    ref UI.Current.ImGui_Input_Default_Background, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Input_AuxVanilla_Background")}##ImGui_Input_AuxVanilla_Background",
                    ref UI.Current.ImGui_Input_AuxVanilla_Background, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Input_DiffCompare_Background")}##ImGui_Input_DiffCompare_Background",
                    ref UI.Current.ImGui_Input_DiffCompare_Background, flags);

                // Vanilla Comparison

                ImGui.EndTable();

                GUI.SimpleHeader(
                    LOC.Get("PREF_Theme_Editor_Vanilla"),
                    LOC.Get("PREF_Theme_Editor_Vanilla_TT"));

                ImGui.BeginTable("themeColorGroup7", 3, ImGuiTableFlags.SizingStretchSame | ImGuiTableFlags.BordersInnerV);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Vanilla_Modified_Text")}##ImGui_Vanilla_Modified_Text",
                    ref UI.Current.ImGui_Vanilla_Modified_Text, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Vanilla_Added_Text")}##ImGui_Vanilla_Added_Text",
                    ref UI.Current.ImGui_Vanilla_Added_Text, flags);

                // Backgrounds

                ImGui.EndTable();

                GUI.SimpleHeader(
                    LOC.Get("PREF_Theme_Editor_Backgrounds"),
                    LOC.Get("PREF_Theme_Editor_Backgrounds_TT"));

                ImGui.BeginTable("themeColorGroup8", 3, ImGuiTableFlags.SizingStretchSame | ImGuiTableFlags.BordersInnerV);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ParamRowDiffBackgroundColor")}##ParamRowDiffBackgroundColor",
                    ref UI.Current.ParamRowDiffBackgroundColor, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ParamRowModifiedFilterBackgroundColor")}##ParamRowModifiedFilterBackgroundColor",
                    ref UI.Current.ParamRowModifiedFilterBackgroundColor, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ParamDiffBackgroundColor")}##ParamDiffBackgroundColor",
                    ref UI.Current.ParamDiffBackgroundColor, flags);

                // Text

                ImGui.EndTable();

                GUI.SimpleHeader(
                    LOC.Get("PREF_Theme_Editor_Text"),
                    LOC.Get("PREF_Theme_Editor_Text_TT"));

                ImGui.BeginTable("themeColorGroup9", 3, ImGuiTableFlags.SizingStretchSame | ImGuiTableFlags.BordersInnerV);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Default_Text_Color")}##ImGui_Default_Text_Color",
                    ref UI.Current.ImGui_Default_Text_Color, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Warning_Text_Color")}##ImGui_Warning_Text_Color",
                    ref UI.Current.ImGui_Warning_Text_Color, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Benefit_Text_Color")}##ImGui_Benefit_Text_Color",
                    ref UI.Current.ImGui_Benefit_Text_Color, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Invalid_Text_Color")}##ImGui_Invalid_Text_Color",
                    ref UI.Current.ImGui_Invalid_Text_Color, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_ParamRef_Text")}##ImGui_ParamRef_Text",
                    ref UI.Current.ImGui_ParamRef_Text, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_ParamRefMissing_Text")}##ImGui_ParamRefMissing_Text",
                    ref UI.Current.ImGui_ParamRefMissing_Text, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_ParamRefInactive_Text")}##ImGui_ParamRefInactive_Text",
                    ref UI.Current.ImGui_ParamRefInactive_Text, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_EnumName_Text")}##ImGui_EnumName_Text",
                    ref UI.Current.ImGui_EnumName_Text, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_EnumValue_Text")}##ImGui_EnumValue_Text",
                    ref UI.Current.ImGui_EnumValue_Text, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_FmgLink_Text")}##ImGui_FmgLink_Text",
                    ref UI.Current.ImGui_FmgLink_Text, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_FmgRef_Text")}##ImGui_FmgRef_Text",
                    ref UI.Current.ImGui_FmgRef_Text, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_FmgRefInactive_Text")}##ImGui_FmgRefInactive_Text",
                    ref UI.Current.ImGui_FmgRefInactive_Text, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_IsRef_Text")}##ImGui_IsRef_Text",
                    ref UI.Current.ImGui_IsRef_Text, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_VirtualRef_Text")}##ImGui_VirtualRef_Text",
                    ref UI.Current.ImGui_VirtualRef_Text, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Ref_Text")}##ImGui_Ref_Text",
                    ref UI.Current.ImGui_Ref_Text, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_AuxConflict_Text")}##ImGui_AuxConflict_Text",
                    ref UI.Current.ImGui_AuxConflict_Text, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_AuxAdded_Text")}##ImGui_AuxAdded_Text",
                    ref UI.Current.ImGui_AuxAdded_Text, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_PrimaryChanged_Text")}##ImGui_PrimaryChanged_Text",
                    ref UI.Current.ImGui_PrimaryChanged_Text, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_ModifiedFilter_Text")}##ImGui_ModifiedFilter_Text",
                    ref UI.Current.ImGui_ModifiedFilter_Text, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_ParamRow_Text")}##ImGui_ParamRow_Text",
                    ref UI.Current.ImGui_ParamRow_Text, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_AliasName_Text")}##ImGui_AliasName_Text",
                    ref UI.Current.ImGui_AliasName_Text, flags);

                // The Text Editor's modified / unique entry colours, the Texture Editor's project-file colour and
                // the Gparam Editor's previewable colour are gone: list colours are the shared Vanilla Comparison
                // pair (previewable is a tooltip note). Their UI fields stay so saved themes still load.

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_TextureEditor_ModifiedFile_Text")}##ImGui_TextureEditor_ModifiedFile_Text",
                    ref UI.Current.ImGui_TextureEditor_ModifiedFile_Text, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_TextureEditor_Cell")}##ImGui_TextureEditor_Cell",
                    ref UI.Current.ImGui_TextureEditor_Cell, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_TextureEditor_Cell_Hovered")}##ImGui_TextureEditor_Cell_Hovered",
                    ref UI.Current.ImGui_TextureEditor_Cell_Hovered, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_TextureEditor_Cell_Selected")}##ImGui_TextureEditor_Cell_Selected",
                    ref UI.Current.ImGui_TextureEditor_Cell_Selected, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_TextureEditor_Cell_Half")}##ImGui_TextureEditor_Cell_Half",
                    ref UI.Current.ImGui_TextureEditor_Cell_Half, flags);

                // Logger

                ImGui.EndTable();

                GUI.SimpleHeader(
                    LOC.Get("PREF_Theme_Editor_Logger"),
                    LOC.Get("PREF_Theme_Editor_Logger_TT"));

                ImGui.BeginTable("themeColorGroup10", 3, ImGuiTableFlags.SizingStretchSame | ImGuiTableFlags.BordersInnerV);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Logger_Information_Color")}##ImGui_Logger_Information_Color",
                    ref UI.Current.ImGui_Logger_Information_Color, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Logger_Warning_Color")}##ImGui_Logger_Warning_Color",
                    ref UI.Current.ImGui_Logger_Warning_Color, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_ImGui_Logger_Error_Color")}##ImGui_Logger_Error_Color",
                    ref UI.Current.ImGui_Logger_Error_Color, flags);

                // Display Group Tool

                ImGui.EndTable();

                GUI.SimpleHeader(
                    LOC.Get("PREF_Theme_Editor_Display_Group"),
                    LOC.Get("PREF_Theme_Editor_Display_Group_TT"));

                ImGui.BeginTable("themeColorGroup11", 3, ImGuiTableFlags.SizingStretchSame | ImGuiTableFlags.BordersInnerV);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_DisplayGroupEditor_Border_Highlight")}##DisplayGroupEditor_Border_Highlight",
                    ref UI.Current.DisplayGroupEditor_Border_Highlight, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_DisplayGroupEditor_DisplayActive_Frame")}##DisplayGroupEditor_DisplayActive_Frame",
                    ref UI.Current.DisplayGroupEditor_DisplayActive_Frame, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_DisplayGroupEditor_DisplayActive_Checkbox")}##DisplayGroupEditor_DisplayActive_Checkbox",
                    ref UI.Current.DisplayGroupEditor_DisplayActive_Checkbox, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_DisplayGroupEditor_DrawActive_Frame")}##DisplayGroupEditor_DrawActive_Frame",
                    ref UI.Current.DisplayGroupEditor_DrawActive_Frame, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_DisplayGroupEditor_DrawActive_Checkbox")}##DisplayGroupEditor_DrawActive_Checkbox",
                    ref UI.Current.DisplayGroupEditor_DrawActive_Checkbox, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_DisplayGroupEditor_CombinedActive_Frame")}##DisplayGroupEditor_CombinedActive_Frame",
                    ref UI.Current.DisplayGroupEditor_CombinedActive_Frame, flags);

                DrawThemeColor(
                    $"{LOC.Get("PREF_CE_DisplayGroupEditor_CombinedActive_Checkbox")}##DisplayGroupEditor_CombinedActive_Checkbox",
                    ref UI.Current.DisplayGroupEditor_CombinedActive_Checkbox, flags);
                ImGui.EndTable();
            }
        };
    }

    private static void DrawThemeColor(string label, ref Vector4 color, ImGuiColorEditFlags flags)
    {
        ImGui.TableNextColumn();
        ImGui.ColorEdit4(label, ref color, flags | ImGuiColorEditFlags.NoInputs);
    }
    #endregion
}

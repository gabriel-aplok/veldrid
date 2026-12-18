using System;
using System.Numerics;
using ImGuiNET;

namespace Veldrid.NeoDemo;

internal enum ImGuiTheme
{
    Default,
    Veldrid
}

internal static class ImGuiThemeApplier
{
    private static readonly Vector4 Background = Hex(0x000000);
    private static readonly Vector4 Surface = Hex(0x0A0A0A);
    private static readonly Vector4 Elevated = Hex(0x171717);
    private static readonly Vector4 Border = Hex(0x262626);
    private static readonly Vector4 BorderHover = Hex(0x404040);
    private static readonly Vector4 BorderActive = Hex(0x525252);
    private static readonly Vector4 Text = Hex(0xEDEDED);
    private static readonly Vector4 TextStrong = Hex(0xFFFFFF);
    private static readonly Vector4 TextMuted = Hex(0xA1A1A1);
    private static readonly Vector4 TextSubtle = Hex(0x7A7A7A);
    private static readonly Vector4 Transparent = new Vector4(0f, 0f, 0f, 0f);
    private static readonly Vector4 WhiteDim = new Vector4(1f, 1f, 1f, 0.25f);

    private static bool s_captured;
    private static Vector4[] s_defaultColors = Array.Empty<Vector4>();
    private static StyleMetrics s_defaultMetrics;

    public static void Apply(ImGuiTheme theme)
    {
        if (!s_captured)
        {
            CaptureDefaults();
        }

        RestoreDefaults();

        if (theme == ImGuiTheme.Veldrid)
        {
            ApplyVeldrid();
        }
    }

    private static void CaptureDefaults()
    {
        ImGuiStylePtr style = ImGui.GetStyle();
        int colorCount = (int)ImGuiCol.COUNT;
        s_defaultColors = new Vector4[colorCount];
        for (int i = 0; i < colorCount; i++)
        {
            s_defaultColors[i] = style.Colors[i];
        }

        s_defaultMetrics = new StyleMetrics
        {
            WindowRounding = style.WindowRounding,
            ChildRounding = style.ChildRounding,
            PopupRounding = style.PopupRounding,
            FrameRounding = style.FrameRounding,
            ScrollbarRounding = style.ScrollbarRounding,
            GrabRounding = style.GrabRounding,
            TabRounding = style.TabRounding,
            WindowBorderSize = style.WindowBorderSize,
            ChildBorderSize = style.ChildBorderSize,
            PopupBorderSize = style.PopupBorderSize,
            FrameBorderSize = style.FrameBorderSize,
            TabBorderSize = style.TabBorderSize,
            TabBarBorderSize = style.TabBarBorderSize,
            WindowPadding = style.WindowPadding,
            FramePadding = style.FramePadding,
            ItemSpacing = style.ItemSpacing,
            ItemInnerSpacing = style.ItemInnerSpacing,
            CellPadding = style.CellPadding,
            ScrollbarSize = style.ScrollbarSize,
            GrabMinSize = style.GrabMinSize,
            IndentSpacing = style.IndentSpacing,
            WindowTitleAlign = style.WindowTitleAlign,
            ButtonTextAlign = style.ButtonTextAlign,
            SelectableTextAlign = style.SelectableTextAlign
        };
        s_captured = true;
    }

    private static void RestoreDefaults()
    {
        ImGuiStylePtr style = ImGui.GetStyle();
        for (int i = 0; i < s_defaultColors.Length; i++)
        {
            style.Colors[i] = s_defaultColors[i];
        }

        style.WindowRounding = s_defaultMetrics.WindowRounding;
        style.ChildRounding = s_defaultMetrics.ChildRounding;
        style.PopupRounding = s_defaultMetrics.PopupRounding;
        style.FrameRounding = s_defaultMetrics.FrameRounding;
        style.ScrollbarRounding = s_defaultMetrics.ScrollbarRounding;
        style.GrabRounding = s_defaultMetrics.GrabRounding;
        style.TabRounding = s_defaultMetrics.TabRounding;
        style.WindowBorderSize = s_defaultMetrics.WindowBorderSize;
        style.ChildBorderSize = s_defaultMetrics.ChildBorderSize;
        style.PopupBorderSize = s_defaultMetrics.PopupBorderSize;
        style.FrameBorderSize = s_defaultMetrics.FrameBorderSize;
        style.TabBorderSize = s_defaultMetrics.TabBorderSize;
        style.TabBarBorderSize = s_defaultMetrics.TabBarBorderSize;
        style.WindowPadding = s_defaultMetrics.WindowPadding;
        style.FramePadding = s_defaultMetrics.FramePadding;
        style.ItemSpacing = s_defaultMetrics.ItemSpacing;
        style.ItemInnerSpacing = s_defaultMetrics.ItemInnerSpacing;
        style.CellPadding = s_defaultMetrics.CellPadding;
        style.ScrollbarSize = s_defaultMetrics.ScrollbarSize;
        style.GrabMinSize = s_defaultMetrics.GrabMinSize;
        style.IndentSpacing = s_defaultMetrics.IndentSpacing;
        style.WindowTitleAlign = s_defaultMetrics.WindowTitleAlign;
        style.ButtonTextAlign = s_defaultMetrics.ButtonTextAlign;
        style.SelectableTextAlign = s_defaultMetrics.SelectableTextAlign;
    }

    private static void ApplyVeldrid()
    {
        ImGuiStylePtr style = ImGui.GetStyle();

        style.WindowRounding = 8f;
        style.ChildRounding = 6f;
        style.PopupRounding = 8f;
        style.FrameRounding = 4f;
        style.ScrollbarRounding = 6f;
        style.GrabRounding = 4f;
        style.TabRounding = 4f;
        style.WindowBorderSize = 1f;
        style.ChildBorderSize = 1f;
        style.PopupBorderSize = 1f;
        style.FrameBorderSize = 1f;
        style.TabBorderSize = 0f;
        style.TabBarBorderSize = 1f;
        style.WindowPadding = new Vector2(14f, 12f);
        style.FramePadding = new Vector2(10f, 6f);
        style.ItemSpacing = new Vector2(10f, 8f);
        style.ItemInnerSpacing = new Vector2(8f, 6f);
        style.CellPadding = new Vector2(8f, 6f);
        style.ScrollbarSize = 12f;
        style.GrabMinSize = 10f;
        style.IndentSpacing = 18f;
        style.WindowTitleAlign = new Vector2(0f, 0.5f);
        style.ButtonTextAlign = new Vector2(0.5f, 0.5f);
        style.SelectableTextAlign = new Vector2(0f, 0.5f);

        SetColor(style, ImGuiCol.Text, Text);
        SetColor(style, ImGuiCol.TextDisabled, TextSubtle);
        SetColor(style, ImGuiCol.WindowBg, Surface);
        SetColor(style, ImGuiCol.ChildBg, Transparent);
        SetColor(style, ImGuiCol.PopupBg, Surface);
        SetColor(style, ImGuiCol.Border, Border);
        SetColor(style, ImGuiCol.BorderShadow, Transparent);
        SetColor(style, ImGuiCol.FrameBg, Elevated);
        SetColor(style, ImGuiCol.FrameBgHovered, Border);
        SetColor(style, ImGuiCol.FrameBgActive, BorderHover);
        SetColor(style, ImGuiCol.TitleBg, Surface);
        SetColor(style, ImGuiCol.TitleBgActive, Elevated);
        SetColor(style, ImGuiCol.TitleBgCollapsed, Surface);
        SetColor(style, ImGuiCol.MenuBarBg, Background);
        SetColor(style, ImGuiCol.ScrollbarBg, Surface);
        SetColor(style, ImGuiCol.ScrollbarGrab, Border);
        SetColor(style, ImGuiCol.ScrollbarGrabHovered, BorderHover);
        SetColor(style, ImGuiCol.ScrollbarGrabActive, BorderActive);
        SetColor(style, ImGuiCol.CheckMark, TextStrong);
        SetColor(style, ImGuiCol.SliderGrab, BorderHover);
        SetColor(style, ImGuiCol.SliderGrabActive, Text);
        SetColor(style, ImGuiCol.Button, Elevated);
        SetColor(style, ImGuiCol.ButtonHovered, Border);
        SetColor(style, ImGuiCol.ButtonActive, BorderHover);
        SetColor(style, ImGuiCol.Header, Elevated);
        SetColor(style, ImGuiCol.HeaderHovered, Border);
        SetColor(style, ImGuiCol.HeaderActive, BorderHover);
        SetColor(style, ImGuiCol.Separator, Border);
        SetColor(style, ImGuiCol.SeparatorHovered, BorderHover);
        SetColor(style, ImGuiCol.SeparatorActive, BorderActive);
        SetColor(style, ImGuiCol.ResizeGrip, Border);
        SetColor(style, ImGuiCol.ResizeGripHovered, BorderHover);
        SetColor(style, ImGuiCol.ResizeGripActive, BorderActive);
        SetColor(style, ImGuiCol.TabHovered, TextStrong);
        SetColor(style, ImGuiCol.Tab, Surface);
        SetColor(style, ImGuiCol.TabSelected, Elevated);
        SetColor(style, ImGuiCol.TabSelectedOverline, Text);
        SetColor(style, ImGuiCol.TabDimmed, Surface);
        SetColor(style, ImGuiCol.TabDimmedSelected, Elevated);
        SetColor(style, ImGuiCol.PlotLines, TextSubtle);
        SetColor(style, ImGuiCol.PlotLinesHovered, TextStrong);
        SetColor(style, ImGuiCol.PlotHistogram, BorderHover);
        SetColor(style, ImGuiCol.PlotHistogramHovered, TextStrong);
        SetColor(style, ImGuiCol.TableHeaderBg, Elevated);
        SetColor(style, ImGuiCol.TableBorderStrong, BorderHover);
        SetColor(style, ImGuiCol.TableBorderLight, Border);
        SetColor(style, ImGuiCol.TableRowBg, Transparent);
        SetColor(style, ImGuiCol.TableRowBgAlt, new Vector4(1f, 1f, 1f, 0.025f));
        SetColor(style, ImGuiCol.TextSelectedBg, WhiteDim);
        SetColor(style, ImGuiCol.TextLink, Text);
        SetColor(style, ImGuiCol.DragDropTarget, TextStrong);
        SetColor(style, ImGuiCol.NavCursor, TextStrong);
        SetColor(style, ImGuiCol.NavWindowingHighlight, TextStrong);
        SetColor(style, ImGuiCol.NavWindowingDimBg, new Vector4(0f, 0f, 0f, 0.55f));
        SetColor(style, ImGuiCol.ModalWindowDimBg, new Vector4(0f, 0f, 0f, 0.65f));
    }

    private static void SetColor(ImGuiStylePtr style, ImGuiCol color, Vector4 value)
    {
        style.Colors[(int)color] = value;
    }

    private static Vector4 Hex(uint rgb)
    {
        return new Vector4(
            ((rgb >> 16) & 0xFF) / 255f,
            ((rgb >> 8) & 0xFF) / 255f,
            (rgb & 0xFF) / 255f,
            1f);
    }

    private struct StyleMetrics
    {
        public float WindowRounding;
        public float ChildRounding;
        public float PopupRounding;
        public float FrameRounding;
        public float ScrollbarRounding;
        public float GrabRounding;
        public float TabRounding;
        public float WindowBorderSize;
        public float ChildBorderSize;
        public float PopupBorderSize;
        public float FrameBorderSize;
        public float TabBorderSize;
        public float TabBarBorderSize;
        public Vector2 WindowPadding;
        public Vector2 FramePadding;
        public Vector2 ItemSpacing;
        public Vector2 ItemInnerSpacing;
        public Vector2 CellPadding;
        public float ScrollbarSize;
        public float GrabMinSize;
        public float IndentSpacing;
        public Vector2 WindowTitleAlign;
        public Vector2 ButtonTextAlign;
        public Vector2 SelectableTextAlign;
    }
}

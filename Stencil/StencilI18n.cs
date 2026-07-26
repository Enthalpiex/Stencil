using System;
using System.Collections.Generic;
using System.Globalization;

namespace Stencil
{
    public static class StencilI18n
    {
        private static readonly Dictionary<string, string> English = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "window.title", "Stencil" },
            { "window.chooseModel", "Choose Model File" },
            { "label.importFormats", "Import formats: .stl, .obj" },
            { "label.noFileSelected", "No file selected." },
            { "label.models", "Models:" },
            { "label.noSupportedFiles", "No .stl/.obj files found." },
            { "label.selectModelFirst", "Select a model first." },
            { "label.status", "Status: {0}" },
            { "button.chooseFile", "Choose File" },
            { "button.import", "Import" },
            { "button.removeSelected", "Remove Selected" },
            { "button.removeAll", "Remove All" },
            { "button.refresh", "Refresh" },
            { "button.close", "Close" },
            { "button.settings", "Settings" },
            { "button.resetDefaults", "Reset Defaults" },
            { "button.showAdvanced", "Show advanced" },
            { "button.hideAdvanced", "Hide advanced" },
            { "button.colorPicker", "Color picker" },
            { "button.sliceWindow", "Slice Window" },
            { "button.applyColor", "Apply color" },
            { "label.position", "Position  X:{0}  Y:{1}  Z:{2}" },
            { "label.rotation", "Rotation  X:{0}  Y:{1}  Z:{2}" },
            { "label.opacity", "Opacity" },
            { "label.scaleUniform", "Scale (uniform)" },
            { "label.moveStep", "Move step" },
            { "label.rotateStep", "Rotate step (deg)" },
            { "label.quickAlign", "Quick Align" },
            { "label.appearance", "Appearance" },
            { "label.displayMode", "Display Mode" },
            { "label.textures", "Textures" },
            { "label.color", "Color" },
            { "label.untexturedColor", "Untextured / wire color" },
            { "display.outerShell", "Outer shell" },
            { "display.transparent", "Transparent" },
            { "display.wireframe", "Feature edges" },
            { "button.on", "On" },
            { "button.off", "Off" },
            { "button.texturesOn", "Hide textures" },
            { "button.texturesOff", "Show textures" },
            { "color.white", "White" },
            { "color.orange", "Orange" },
            { "settings.interface", "Interface" },
            { "settings.uiScale", "UI scale" },
            { "settings.modelBrightness", "Model brightness" },
            { "settings.gizmo", "Gizmo" },
            { "settings.showGizmo", "Show move gizmo" },
            { "settings.flipWinding", "Flip mesh winding" },
            { "settings.shortcuts", "Shortcuts" },
            { "settings.shortcutsDisabledInFlight", "Shortcuts are disabled during flight." },
            { "settings.mainPanel", "Main panel" },
            { "settings.transformGizmo", "Move/rotate gizmo" },
            { "settings.opacityIncrease", "Increase opacity" },
            { "settings.opacityDecrease", "Decrease opacity" },
            { "settings.toggleDisplayMode", "Cycle display mode" },
            { "slice.mode", "Mode" },
            { "slice.off", "Off" },
            { "slice.half", "Half" },
            { "slice.dual", "Dual planes" },
            { "slice.keepRegion", "Keep region" },
            { "slice.keepSide", "Keep side" },
            { "slice.between", "Between A and B" },
            { "slice.outside", "Outside A and B" },
            { "slice.arrowSide", "Arrow side" },
            { "slice.oppositeSide", "Opposite side" },
            { "slice.editPlane", "Edit plane" },
            { "slice.planeA", "Plane A" },
            { "slice.planeB", "Plane B" },
            { "slice.planeAName", "Plane A" },
            { "slice.planeBName", "Plane B" },
            { "slice.orientation", "Orientation" },
            { "slice.offset", "Offset along plane normal" },
            { "slice.center", "Center" },
            { "slice.sceneHint", "Use the scene arrow to move and rings to rotate the selected plane." },
            { "slice.cutEdge", "Cut edge" },
            { "slice.lineWidthWorld", "Outline width (m, absolute)" },
            { "slice.applyWidth", "Apply width" },
            { "slice.applyPlane", "Apply {0}" },
            { "status.selected", "Selected: {0}" },
            { "status.noFilesFound", "No model files found in: {0}" },
            { "status.filesFound", "Found {0} file(s)." },
            { "status.invalidColor", "Invalid color. Use #RRGGBB or #RRGGBBAA." }
        };

        private static readonly Dictionary<string, string> Chinese = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            { "window.title", "Stencil" },
            { "window.chooseModel", "选择模型文件" },
            { "label.importFormats", "支持导入格式：.stl, .obj" },
            { "label.noFileSelected", "未选择文件。" },
            { "label.models", "模型列表：" },
            { "label.noSupportedFiles", "未找到 .stl/.obj 文件。" },
            { "label.selectModelFirst", "请先选择一个模型。" },
            { "label.status", "状态：{0}" },
            { "button.chooseFile", "选择文件" },
            { "button.import", "导入" },
            { "button.removeSelected", "删除选中" },
            { "button.removeAll", "全部删除" },
            { "button.refresh", "刷新" },
            { "button.close", "关闭" },
            { "button.settings", "设置" },
            { "button.resetDefaults", "恢复默认" },
            { "button.showAdvanced", "显示高级选项" },
            { "button.hideAdvanced", "隐藏高级选项" },
            { "button.colorPicker", "颜色选择器" },
            { "button.sliceWindow", "切片面板" },
            { "button.applyColor", "应用颜色" },
            { "label.position", "位置  X:{0}  Y:{1}  Z:{2}" },
            { "label.rotation", "旋转  X:{0}  Y:{1}  Z:{2}" },
            { "label.opacity", "不透明度" },
            { "label.scaleUniform", "统一缩放" },
            { "label.moveStep", "平移步长" },
            { "label.rotateStep", "旋转步长（度）" },
            { "label.quickAlign", "快速对齐" },
            { "label.appearance", "外观" },
            { "label.displayMode", "显示模式" },
            { "label.textures", "纹理" },
            { "label.color", "颜色" },
            { "label.untexturedColor", "无纹理表面 / 特征线颜色" },
            { "display.outerShell", "实体外壳" },
            { "display.transparent", "透明" },
            { "display.wireframe", "特征线框" },
            { "button.on", "开启" },
            { "button.off", "关闭" },
            { "button.texturesOn", "关闭纹理" },
            { "button.texturesOff", "显示纹理" },
            { "color.white", "白色" },
            { "color.orange", "橙色" },
            { "settings.interface", "界面" },
            { "settings.uiScale", "界面缩放" },
            { "settings.modelBrightness", "模型亮度" },
            { "settings.gizmo", "控件" },
            { "settings.showGizmo", "显示平移控件" },
            { "settings.flipWinding", "翻转网格绕序" },
            { "settings.shortcuts", "快捷键" },
            { "settings.shortcutsDisabledInFlight", "飞行中已禁用快捷键。" },
            { "settings.mainPanel", "主面板" },
            { "settings.transformGizmo", "平移/旋转控件" },
            { "settings.opacityIncrease", "提高不透明度" },
            { "settings.opacityDecrease", "降低不透明度" },
            { "settings.toggleDisplayMode", "循环切换显示模式" },
            { "slice.mode", "模式" },
            { "slice.off", "关闭" },
            { "slice.half", "单切面" },
            { "slice.dual", "双切面" },
            { "slice.keepRegion", "保留区域" },
            { "slice.keepSide", "保留一侧" },
            { "slice.between", "保留 A 与 B 之间" },
            { "slice.outside", "保留 A 与 B 外侧" },
            { "slice.arrowSide", "箭头一侧" },
            { "slice.oppositeSide", "箭头反侧" },
            { "slice.editPlane", "编辑切面" },
            { "slice.planeA", "切面 A" },
            { "slice.planeB", "切面 B" },
            { "slice.planeAName", "切面 A" },
            { "slice.planeBName", "切面 B" },
            { "slice.orientation", "方向" },
            { "slice.offset", "沿切面法线偏移" },
            { "slice.center", "居中" },
            { "slice.sceneHint", "使用场景中的箭头移动切面，使用圆环旋转切面。" },
            { "slice.cutEdge", "截面描边" },
            { "slice.lineWidthWorld", "描边粗细（米，绝对值）" },
            { "slice.applyWidth", "应用宽度" },
            { "slice.applyPlane", "应用{0}" },
            { "status.selected", "已选择：{0}" },
            { "status.noFilesFound", "在以下目录未找到模型文件：{0}" },
            { "status.filesFound", "找到 {0} 个文件。" },
            { "status.invalidColor", "颜色格式无效。请使用 #RRGGBB 或 #RRGGBBAA。" }
        };

        public static string Tr(string key, params object[] args)
        {
            string text;
            if (!CurrentMap().TryGetValue(key, out text))
            {
                if (!English.TryGetValue(key, out text))
                {
                    text = key;
                }
            }

            if (args == null || args.Length == 0)
            {
                return text;
            }

            return string.Format(CultureInfo.CurrentCulture, text, args);
        }

        private static readonly Lazy<bool> IsChineseLanguageCached = new Lazy<bool>(() =>
        {
            try
            {
                var localizerType = Type.GetType("KSP.Localization.Localizer, Assembly-CSharp") ??
                                   Type.GetType("Localizer, Assembly-CSharp");
                if (localizerType != null)
                {
                    var currentLanguageProp = localizerType.GetProperty("CurrentLanguage");
                    if (currentLanguageProp != null)
                    {
                        var lang = currentLanguageProp.GetValue(null, null);
                        if (lang != null)
                        {
                            var langText = lang.ToString();
                            if (!string.IsNullOrWhiteSpace(langText) && langText.IndexOf("zh", StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                return true;
                            }
                        }
                    }
                }
            }
            catch
            {
            }

            return false;
        });

        private static Dictionary<string, string> CurrentMap()
        {
            if (IsChineseLanguageCached.Value)
            {
                return Chinese;
            }

            return English;
        }
    }
}

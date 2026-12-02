using System.Windows;
using System.Windows.Controls;
using TpcVisualLogging.ViewModels.Hosting;

namespace TpcVisualLogging.App.Composition
{
    /// <summary>
    /// 解析の ViewModel の型と部品の種類から、[AnalysisView] の部品の DataTemplate を選ぶ。
    /// 「重ねる」のグラフ（OverlayChartsViewModel）は、元の解析の型でグラフの部品を選ぶ。
    /// </summary>
    public sealed class AnalysisPartSelector : DataTemplateSelector
    {
        public AnalysisViewPart Part { get; set; }

        public override DataTemplate? SelectTemplate(object? item, DependencyObject container)
        {
            if (item == null)
            {
                return null;
            }

            var type = item is OverlayChartsViewModel overlay ? overlay.AnalysisViewModelType : item.GetType();
            while (type != null)
            {
                if (Application.Current?.TryFindResource(AnalysisViewAttribute.TemplateKey(type, Part)) is DataTemplate template)
                {
                    return template;
                }

                type = type.BaseType;
            }

            return null;
        }
    }
}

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
        /// <summary>
        /// 何も出さない形。解析にその部品がないとき（真円精度の「表示」など）に使う。
        /// null を返すと、WPF は ViewModel の型の名前を文字にして出してしまう（MVP の確認 #30）。
        /// </summary>
        private static readonly DataTemplate Empty = CreateEmpty();

        public AnalysisViewPart Part { get; set; }

        public override DataTemplate? SelectTemplate(object? item, DependencyObject container)
        {
            if (item == null)
            {
                return Empty;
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

            return Empty;
        }

        private static DataTemplate CreateEmpty()
        {
            var template = new DataTemplate { VisualTree = new FrameworkElementFactory(typeof(Grid)) };
            template.Seal();
            return template;
        }
    }
}

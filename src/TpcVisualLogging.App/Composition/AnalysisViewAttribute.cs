using System;

namespace TpcVisualLogging.App.Composition
{
    /// <summary>
    /// 解析の画面に付ける印（contracts/analysis-module.md「画面の層」）。
    /// 起動時にこの印の付いた画面を探し、ViewModel の型から画面を選ぶ DataTemplate を作る。
    /// 新しい解析の画面は、この印を付けるだけで使われる（既存のクラスは書き換えない。原則 III）。
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
    public sealed class AnalysisViewAttribute : Attribute
    {
        public AnalysisViewAttribute(Type viewModelType)
        {
            ViewModelType = viewModelType ?? throw new ArgumentNullException(nameof(viewModelType));
        }

        public Type ViewModelType { get; }
    }
}

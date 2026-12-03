using System;

namespace TpcVisualLogging.App.Composition
{
    /// <summary>解析の画面の部品の種類（ADR-008、FR-034。比べるときに組み立て直すため、解析の画面を分ける）。</summary>
    public enum AnalysisViewPart
    {
        /// <summary>グラフ（「並べる」ときは左右に 2 つ、「重ねる」ときは重ねたグラフのモデルで 1 つ）。</summary>
        Charts,

        /// <summary>解析の設定の入力欄（比べるときは左右の分を並べる）。</summary>
        Settings,

        /// <summary>
        /// 帯の「表示」（「解析」ボタンのすぐ下。列の表示・非表示や横軸の選び方など、表示だけを変える設定。ADR-019）。
        /// 比べるときも 1 つだけ出す。見出しは部品の中に置く。ない解析もある。
        /// </summary>
        Display,

        /// <summary>目盛の帯（「表示範囲を元に戻す」の下に置く。比べるときも 1 つだけ。FR-033）。ない解析もある。</summary>
        Scale,
    }

    /// <summary>
    /// 解析の画面の部品に付ける印（contracts/analysis-module.md「画面の層」）。
    /// 起動時にこの印の付いた部品を探し、ViewModel の型と部品の種類から DataTemplate を作る。
    /// 新しい解析の画面は、この印を付けるだけで使われる（既存のクラスは書き換えない。原則 III）。
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
    public sealed class AnalysisViewAttribute : Attribute
    {
        public AnalysisViewAttribute(Type viewModelType, AnalysisViewPart part)
        {
            ViewModelType = viewModelType ?? throw new ArgumentNullException(nameof(viewModelType));
            Part = part;
        }

        public Type ViewModelType { get; }

        public AnalysisViewPart Part { get; }

        /// <summary>DataTemplate を登録するときの名前。</summary>
        public static string TemplateKey(Type viewModelType, AnalysisViewPart part) => viewModelType.FullName + "|" + part;
    }
}

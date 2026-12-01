using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace TpcVisualLogging.ViewModels.Hosting
{
    /// <summary>
    /// 解析のモジュールの一覧（contracts/analysis-module.md）。
    /// アセンブリの中の <see cref="IAnalysisModule"/> の実装を探して登録し、<see cref="IAnalysisModule.Order"/> で並べる。
    /// 新しい解析は、モジュールを足すだけでメニューに出る（既存のクラスは書き換えない。原則 III）。
    /// </summary>
    public sealed class AnalysisModuleRegistry
    {
        private readonly Dictionary<string, IAnalysisModule> _byId;

        public AnalysisModuleRegistry(IEnumerable<IAnalysisModule> modules)
        {
            Modules = modules.OrderBy(m => m.Order).ThenBy(m => m.Id, StringComparer.Ordinal).ToList();
            _byId = new Dictionary<string, IAnalysisModule>(StringComparer.Ordinal);
            foreach (var m in Modules)
            {
                if (_byId.ContainsKey(m.Id))
                {
                    throw new InvalidOperationException($"解析の Id が重なっている: {m.Id}");
                }

                _byId[m.Id] = m;
            }
        }

        public IReadOnlyList<IAnalysisModule> Modules { get; }

        /// <summary>アセンブリの中から、引数のないコンストラクタを持つ <see cref="IAnalysisModule"/> の実装を探す。</summary>
        public static AnalysisModuleRegistry Discover(params Assembly[] assemblies)
        {
            var modules = new List<IAnalysisModule>();
            foreach (var asm in assemblies.Distinct())
            {
                foreach (var type in asm.GetTypes())
                {
                    if (type.IsAbstract || type.IsInterface || !typeof(IAnalysisModule).IsAssignableFrom(type) ||
                        type.GetConstructor(Type.EmptyTypes) == null)
                    {
                        continue;
                    }

                    modules.Add((IAnalysisModule)Activator.CreateInstance(type)!);
                }
            }

            return new AnalysisModuleRegistry(modules);
        }

        public IAnalysisModule? Find(string id) => _byId.TryGetValue(id, out var m) ? m : null;
    }
}

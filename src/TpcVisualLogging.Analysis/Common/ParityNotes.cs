using System;
using System.Collections.Generic;

namespace TpcVisualLogging.Analysis.Common
{
    /// <summary>TPC-Excel と結果が違う理由の種類（FR-044、constitution 原則 II）。</summary>
    public enum ParityNoteKind
    {
        /// <summary>32,000 点を超えるデータ。TPC-Excel では先頭 32,000 点だけが解析される（ADR-006）。</summary>
        ExceedsTpcExcelPointLimit,

        /// <summary>整数でない制御周期。TPC-Excel では扱えない（計算の癖 A）。</summary>
        NonIntegerControlCycle,

        /// <summary>中心から見てちょうど軸の上にある点。TPC-Excel では真右（0°）に描かれる（計算の癖 B）。</summary>
        OnAxisPointAngle,
    }

    /// <summary>TPC-Excel との違い 1 件。癖 B のときは、違う点の番号（1 始まり）を持つ。</summary>
    public sealed class ParityNote
    {
        public ParityNote(ParityNoteKind kind, IReadOnlyList<int>? pointNumbers = null)
        {
            Kind = kind;
            PointNumbers = pointNumbers ?? Array.Empty<int>();
        }

        public ParityNoteKind Kind { get; }

        public IReadOnlyList<int> PointNumbers { get; }
    }

    /// <summary>解析の結果に添える、TPC-Excel との違いの一覧。</summary>
    public sealed class ParityNotes
    {
        public static readonly ParityNotes None = new ParityNotes(Array.Empty<ParityNote>());

        public ParityNotes(IReadOnlyList<ParityNote> notes)
        {
            Notes = notes ?? Array.Empty<ParityNote>();
        }

        public IReadOnlyList<ParityNote> Notes { get; }

        public bool Has(ParityNoteKind kind)
        {
            foreach (var n in Notes)
            {
                if (n.Kind == kind)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>TPC-Excel の上限（Module1 の ENDROW。ADR-006）。</summary>
    public static class TpcExcelLimits
    {
        public const int MaxPoints = 32000;

        /// <summary>点の数で決まる違い（32,000 点を超える）を足す。3 つの解析から使う（T055）。</summary>
        public static void AddPointLimitNote(int pointCount, List<ParityNote> notes)
        {
            if (pointCount > MaxPoints)
            {
                notes.Add(new ParityNote(ParityNoteKind.ExceedsTpcExcelPointLimit));
            }
        }
    }
}

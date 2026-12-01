using System.Text;

namespace TpcVisualLogging.Data
{
    /// <summary>
    /// Shift_JIS（コードページ 932）を使えるようにする（research R7）。
    /// .NET Framework 4.8 では元から使えるが、新しい .NET に移ったときに要るので、起動のときに必ず呼ぶ。何度呼んでもよい。
    /// </summary>
    public static class EncodingSetup
    {
        private static readonly object Gate = new object();
        private static bool _registered;

        public static void Register()
        {
            lock (Gate)
            {
                if (_registered)
                {
                    return;
                }

                Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
                _registered = true;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows.Forms;

namespace ZipPla
{
    /// <summary>
    /// 調査用のログ（PERFLOG 定数を付けたビルドだけ）。exe のフォルダの fileName に 1 行足す。
    /// PERFLOG がなければ呼び出しごと消える（引数も評価されない）。同じファイルへの書き込みはロックで直列にする
    /// （並列に書くと片方が失敗して行が抜ける。V23 の計測で判明）。書けなくても無視する
    /// </summary>
    internal static class PerfLog
    {
        private static readonly Dictionary<string, object> locks = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

        [Conditional("PERFLOG")]
        public static void Append(string fileName, string line)
        {
            object fileLock;
            lock (locks)
            {
                if (!locks.TryGetValue(fileName, out fileLock)) locks[fileName] = fileLock = new object();
            }
            try
            {
                lock (fileLock) File.AppendAllText(Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), fileName), line + Environment.NewLine);
            }
            catch { }
        }

        private static readonly Dictionary<string, int> exceptionCounts = new Dictionary<string, int>();

        /// <summary>
        /// 投げられた例外（catch で握りつぶすものも含む）を、型と投げた場所（自前のコードの 3 段）ごとに数え、
        /// exe のフォルダの exceptions-&lt;pid&gt;.log へ多い順に書く。例外は 1 回数十μs かかるので、よく通る経路で投げていないかを調べる用
        /// </summary>
        [Conditional("PERFLOG")]
        public static void StartExceptionStats()
        {
            AppDomain.CurrentDomain.FirstChanceException += (s, e) =>
            {
                try
                {
                    var frames = new StackTrace(1, false).GetFrames();
                    var sites = new List<string>();
                    if (frames != null)
                    {
                        foreach (var f in frames)
                        {
                            var m = f.GetMethod();
                            var t = m?.DeclaringType;
                            if (t == null || t.Assembly != typeof(PerfLog).Assembly) continue;
                            sites.Add(t.Name + "." + m.Name);
                            if (sites.Count == 3) break;
                        }
                    }
                    var key = e.Exception.GetType().Name + "\t" + string.Join(" <- ", sites);
                    lock (exceptionCounts) { exceptionCounts.TryGetValue(key, out var n); exceptionCounts[key] = n + 1; }
                }
                catch { }
            };
            // 試験のスクリプトはプロセスを止めることがあり ProcessExit が来ないので、2 秒ごとにも書く（プロセスごとのファイルを書き直す）
            exceptionStatsTimer = new System.Threading.Timer(_ => WriteExceptionStats(), null, 2000, 2000);
            AppDomain.CurrentDomain.ProcessExit += (s, e) => WriteExceptionStats();
        }
        private static System.Threading.Timer exceptionStatsTimer;
        private static int exceptionStatsWritten = -1;

        private static void WriteExceptionStats()
        {
            var lines = new List<string>();
            int total = 0;
            lock (exceptionCounts)
            {
                foreach (var kv in exceptionCounts) { lines.Add(kv.Value + "\t" + kv.Key); total += kv.Value; }
            }
            if (total == exceptionStatsWritten) return;
            exceptionStatsWritten = total;
            lines.Sort((a, b) => int.Parse(b.Split('\t')[0]).CompareTo(int.Parse(a.Split('\t')[0])));
            lines.Insert(0, $"---- {DateTime.Now:HH:mm:ss} {Environment.CommandLine}");
            try { File.WriteAllLines(Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), $"exceptions-{Process.GetCurrentProcess().Id}.log"), lines); } catch { }
        }
    }
}

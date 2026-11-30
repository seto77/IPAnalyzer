using Crystallography;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace IPAnalyzer;

/// <summary>
/// 261130Cl 追加: Brute Force の評価。候補のパラメータで 1 次元化し、各回折線をフィットして成績を返す。
/// UI にも Ring の静的な状態にも触れないので、複数の候補を同時に評価できる (Prepare だけは、評価と同時に呼ばないこと)
/// </summary>
public sealed class BruteForceEvaluator
{
    /// <summary>回折線。Wave が NaN なら候補の波長、そうでなければ決まった波長 (Kα1, Kα2) で位置を計算する</summary>
    public readonly record struct Line(double D, double Wave);

    /// <summary>候補のパラメータを、積分の条件 (幾何) と波長に変える</summary>
    public required Func<double[], (IntegralProperty Property, double Wave)> ToProperty { get; init; }
    public required double[] Intensity { get; init; }
    public required int Width { get; init; }
    /// <summary>使う画素 (領域・スポット・しきい値で決めたもの)</summary>
    public required bool[] Valid { get; init; }
    public required Line[] Lines { get; init; }
    /// <summary>フィットの片側の幅 (°)。実際の幅は fittingRange / cosθ</summary>
    public required double FittingRange { get; init; }
    /// <summary>プロファイルの刻み (°)</summary>
    public required double Step { get; init; }
    /// <summary>ピークの高さの重み (平面のみ)</summary>
    public double Weight { get; init; }
    public bool Gandolfi { get; init; }
    /// <summary>Kα1 と Kα2 を別の線として扱い、強度比 2:1 に近いものを優先する (Gandolfi のみ)</summary>
    public bool KAlpha { get; init; }

    private RingProfiler profiler, displayProfiler;
    private double[] prepared;

    /// <summary>窓の外側に余分に取る幅 (°)。この範囲の移動なら、使う画素を選び直さなくてよい</summary>
    private double Margin => FittingRange;

    private static double twoTheta(double d, double wave) => 2 * Math.Asin(wave / 2 / d) / Math.PI * 180;

    private (double X, double Range)[] windows(double wave) => [.. Lines.Select(l =>
    {
        var x = twoTheta(l.D, double.IsNaN(l.Wave) ? wave : l.Wave);
        return (x, FittingRange / Math.Cos(x / 360 * Math.PI));
    })];

    /// <summary>点 x のまわりの探索のために、回折線の近くの画素とビンを選ぶ</summary>
    public void Prepare(double[] x)
    {
        var (ip, wave) = ToProperty(x);
        var w = windows(wave).Where(t => double.IsFinite(t.X)).OrderBy(t => t.X).ToArray();
        if (w.Length == 0) throw new InvalidOperationException();
        double start = Math.Max(Step, w[0].X - w[0].Range - 2 * Margin), end = Math.Min(180, w.Max(t => t.X + t.Range) + 2 * Margin);
        int count = (int)Math.Clamp((end - start) / Step + 1, 4, 2_000_000);

        // 必要なビン: 窓 + 余裕の半分。使う画素: 窓 + 余裕
        bool[] useful = new bool[count], near = new bool[count];
        foreach (var (c, r) in w)
            for (int k = 0; k < count; k++)
            {
                var distance = Math.Abs(start + k * Step - c);
                useful[k] |= distance <= r + Margin * 0.5;
                near[k] |= distance <= r + Margin;
            }
        int height = Intensity.Length / Width;
        var valid = new bool[Intensity.Length];
        Parallel.For(0, height, row =>
        {
            for (int i = 0; i < Width; i++)
                if (Valid[row * Width + i])
                {
                    var bin = (angle(ip, i, row) - start) / Step + 0.5;
                    valid[row * Width + i] = bin >= 0 && bin < count && near[(int)bin];
                }
        });
        profiler = new RingProfiler(Intensity, Width, valid, start / 180 * Math.PI, Step / 180 * Math.PI, count, useful);
        displayProfiler = new RingProfiler(Intensity, Width, valid, start / 180 * Math.PI, Step / 180 * Math.PI, count);
        prepared = [.. x];
    }

    /// <summary>点 x が、Prepare した点から離れて、使う画素を選び直した方がよいかどうか</summary>
    public bool NeedsPrepare(double[] x)
    {
        if (prepared == null) return true;
        var (ip0, wave0) = ToProperty(prepared);
        var (ip1, wave1) = ToProperty(x);
        double limit = Margin * 0.25, shift = windows(wave0).Zip(windows(wave1), (a, b) => Math.Abs(a.X - b.X)).Where(double.IsFinite).DefaultIfEmpty(0).Max();
        int height = Intensity.Length / Width;
        for (int j = 0; j <= 4; j++)
            for (int i = 0; i <= 4; i++)
                shift = Math.Max(shift, Math.Abs(angle(ip0, Width * i / 4.0, height * j / 4.0) - angle(ip1, Width * i / 4.0, height * j / 4.0)));
        return !(shift < limit);
    }

    private static double angle(IntegralProperty ip, double x, double y)
    {
        var (X, Y, Z) = Ring.ConvertCoordinateFromDetectorToRealSpace(x, y, ip);
        return Math.Atan2(Math.Sqrt(X * X + Y * Y), Z) / Math.PI * 180;
    }

    /// <summary>候補の成績 (小さいほど良い)。評価できないときは NaN</summary>
    public double Score(double[] x, bool parallel)
    {
        var (ip, wave) = ToProperty(x);
        if (!(ip.FilmDistance > 0) || !(ip.PixSizeX > 0) || !(ip.PixSizeY > 0) || !(wave > 0) || (Gandolfi && !(ip.GandolfiRadius > 0))) return double.NaN;
        var peaks = fit(profiler.Integrate(ip, parallel, Gandolfi), wave, parallel);
        return score(peaks);
    }

    /// <summary>候補のプロファイルとフィットの結果 (表示用)</summary>
    public (Profile Profile, (double X, PeakFunction Peak)[] Peaks) Display(double[] x)
    {
        var (ip, wave) = ToProperty(x);
        var values = displayProfiler.Integrate(ip, true, Gandolfi);
        var profile = new Profile();
        for (int k = 0; k < values.Length; k++)
            profile.Pt.Add(new PointD(displayProfiler.TwoTheta(k) / Math.PI * 180, values[k]));
        return (profile, [.. fit(values, wave, true).Select(p => (p.X, p.Peak))]);
    }

    private (double X, double Range, PeakFunction Peak)[] fit(double[] values, double wave, bool parallel)
    {
        double start = profiler.TwoTheta(0) / Math.PI * 180;
        var peaks = windows(wave).Select(t => (t.X, t.Range, Peak: new PeakFunction { Option = PeakFunctionForm.PseudoVoigt, X = t.X, range = t.Range, Hk = t.Range / 2 })).ToArray();

        // 重なる線 (Gandolfi の Kα1, Kα2 など) は一緒にフィットする
        var groups = new List<(int First, int Count)>();
        for (int i = 0; i < peaks.Length;)
        {
            int n = 1;
            while (Gandolfi && i + n < peaks.Length && peaks[i + n].X - peaks[i].X < peaks[i].Range + peaks[i + n].Range) n++;
            groups.Add((i, n));
            i += n;
        }
        void one((int First, int Count) g)
        {
            double low = double.PositiveInfinity, high = double.NegativeInfinity;
            for (int i = g.First; i < g.First + g.Count; i++)
            {
                low = Math.Min(low, peaks[i].X - peaks[i].Range);
                high = Math.Max(high, peaks[i].X + peaks[i].Range);
            }
            if (!double.IsFinite(low) || !double.IsFinite(high))
            {
                for (int i = g.First; i < g.First + g.Count; i++) peaks[i].Peak.X = double.NaN;
                return;
            }
            int first = Math.Max(0, (int)Math.Ceiling((low - start) / Step - 1)), last = Math.Min(values.Length - 1, (int)Math.Floor((high - start) / Step + 1));
            var points = new List<PointD>(Math.Max(0, last - first + 1));
            for (int k = first; k <= last; k++) points.Add(new PointD(start + k * Step, values[k]));
            var array = new PeakFunction[g.Count];
            for (int i = 0; i < g.Count; i++) array[i] = peaks[g.First + i].Peak;
            FittingPeak.FitMultiPeaksThread(points, true, 0, ref array);
            for (int i = 0; i < g.Count; i++) peaks[g.First + i].Peak = array[i];
        }
        if (parallel) Parallel.ForEach(groups, one);
        else foreach (var g in groups) one(g);
        return peaks;
    }

    private double score((double X, double Range, PeakFunction Peak)[] peaks)
    {
        double deviation = 0, height = 0;
        int found = 0;
        bool[] ok = new bool[peaks.Length];
        for (int i = 0; i < peaks.Length; i++)
        {
            var (x, range, peak) = peaks[i];
            var top = double.IsFinite(peak.X) ? peak.GetValue(peak.X, true) : double.NaN;
            // フィットできない線・窓の外に逃げた線・負の高さの線には、窓の端までずれたのと同じ罰を付ける。
            // (以前は、失敗した線が評価から除かれて良い成績になり、負の高さでは高さが無限大とみなされて最良になった)
            ok[i] = double.IsFinite(peak.X) && Math.Abs(peak.X - x) <= range && top > 0 && double.IsFinite(top);
            if (ok[i])
            {
                deviation += (x - peak.X) * (x - peak.X);
                height += top;
                found++;
            }
            else
                deviation += double.IsFinite(range) ? range * range : FittingRange * FittingRange;
        }
        if (found == 0) return double.NaN;
        if (!Gandolfi)
            return (deviation + Weight / height) * 1000;

        // Kα を使っている場合は、Kα1 と Kα2 の強度比が 2:1 に近い方がよい
        // (以前は偏差に (比 − 2)² の和を掛けていたので、比がちょうど 2 なら偏差が大きくても最良になった)
        double ratio = 0;
        int pairs = 0;
        if (KAlpha)
            for (int i = 0; i < Lines.Length; i++)
                for (int j = i + 1; j < Lines.Length; j++)
                    if (Lines[i].D == Lines[j].D && ok[i] && ok[j])
                    {
                        double r = peaks[i].Peak.Int / peaks[j].Peak.Int; // Kα1 が低角
                        if (double.IsFinite(r)) ratio += Math.Min((r - 2) * (r - 2), 4);
                        pairs++;
                    }
        return deviation * (1 + (pairs > 0 ? ratio / pairs : 0));
    }
}

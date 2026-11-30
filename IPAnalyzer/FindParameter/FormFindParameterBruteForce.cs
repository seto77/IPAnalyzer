using Crystallography;
using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Threading;

namespace IPAnalyzer;

public partial class FormFindParameterBruteForce : Crystallography.Controls.FormBase //260604Cl FormBase 継承に変更
{
    #region プロパティ
    public FormMain FormMain;

    public double CameraLength1 { set => FormMain.FormProperty.CameraLength1 = value; get => FormMain.FormProperty.CameraLength1; }
    public double CameraLength2 { set => FormMain.FormProperty.CameraLength2 = value; get => FormMain.FormProperty.CameraLength2; }

    public double PixX { set => FormMain.FormProperty.DetectorPixelSizeX = value; get => FormMain.FormProperty.DetectorPixelSizeX; }
    public double PixY { set => FormMain.FormProperty.DetectorPixelSizeY = value; get => FormMain.FormProperty.DetectorPixelSizeY; }
    public double PixKsi { set => FormMain.FormProperty.DetectorPixelKsi = value; get => FormMain.FormProperty.DetectorPixelKsi; }

    public PointD DirectSpotPosition { set => FormMain.FormProperty.DirectSpotPosition = value; get => FormMain.FormProperty.DirectSpotPosition; }
    public PointD FootPosition { set => FormMain.FormProperty.FootPosition = value; get => FormMain.FormProperty.FootPosition; }

    public double Phi { set => FormMain.FormProperty.DetectorTiltPhi = value; get => FormMain.FormProperty.DetectorTiltPhi; }

    public double Tau { set => FormMain.FormProperty.DetectorTiltTau = value; get => FormMain.FormProperty.DetectorTiltTau; }

    public double Radius { set => FormMain.FormProperty.numericBoxGandlfiRadius.Value = value; get => FormMain.FormProperty.numericBoxGandlfiRadius.Value; }

    public double FootX
    {
        set => FormMain.FormProperty.FootPosition = new PointD(value, FormMain.FormProperty.FootPosition.Y);
        get => FormMain.FormProperty.FootPosition.X;
    }
    public double FootY
    {
        set => FormMain.FormProperty.FootPosition = new PointD(FormMain.FormProperty.FootPosition.X, value);
        get => FormMain.FormProperty.FootPosition.Y;
    }

    public double DirectX
    {
        set => FormMain.FormProperty.DirectSpotPosition = new PointD(value, FormMain.FormProperty.DirectSpotPosition.Y);
        get => FormMain.FormProperty.DirectSpotPosition.X;
    }
    public double DirectY
    {
        set => FormMain.FormProperty.DirectSpotPosition = new PointD(FormMain.FormProperty.DirectSpotPosition.X, value);
        get => FormMain.FormProperty.DirectSpotPosition.Y;
    }

    public double WaveLength { set => FormMain.FormProperty.WaveLength = value; get => FormMain.FormProperty.WaveLength; }

    public FormProperty.DetectorCoordinatesEnum DetectorCoordinates
    {
        get
        {
            if (radioButtonDirectSpotMode.Checked)
                return FormProperty.DetectorCoordinatesEnum.DirectSpot;
            else
                return FormProperty.DetectorCoordinatesEnum.Foot;
        }
        set
        {
            if (value != DetectorCoordinates)
            {
                if (value == FormProperty.DetectorCoordinatesEnum.DirectSpot)
                {
                    radioButtonDirectSpotMode.Checked = true;
                    radioButtonFootMode.Checked = false;
                }
                else
                {
                    radioButtonDirectSpotMode.Checked = false;
                    radioButtonFootMode.Checked = true;
                }
            }
        }
    }

    #endregion

    #region 起動/終了
    public FormFindParameterBruteForce()
    {
        InitializeComponent();
        HelpPage = "6-find-parameter"; //260604Cl 追加

        //260605Cl 追加: CrystalControl 内の対称性情報/散乱因子サブウィンドウの F1 ヘルプ先を付録ページに設定。
        crystalControl1.FormSymmetryInformation.HelpPage = "appendix/a4-symmetry-information";
        crystalControl1.FormBeamInteraction.HelpPage = "appendix/a5-scattering-factor";

        crystalControl1.Crystal = new Crystal((0.407825, 0.407825, 0.407825, Math.PI / 2, Math.PI / 2, Math.PI / 2), 523, "Au", Color.Violet);
    }

    private void crystalControl1_Load(object sender, EventArgs e)
    {
    }

    private void FormOptimizeSaclaEH5Parameter_FormClosing(object sender, FormClosingEventArgs e)
    {
        e.Cancel = true;
        if (IsSearching) // 261130Cl 追加: 探索中に閉じようとしたら、停止だけする
        {
            cancellation.Cancel();
            return;
        }
        FormMain.toolStripButtonFindParameterBruteForce.Checked = false;

    }
    #endregion

    /// <summary>
    /// 画像中のpt位置の2thetaを返す
    /// </summary>
    /// <param name="pt"></param>
    /// <returns></returns>
    private double getTwoTheta(int x, int y)
    {
        Point pt = new Point(x, y);
        FormMain.SetIntegralProperty();
        double SinTau = Math.Sin(Ring.IP.tau), CosTau = Math.Cos(Ring.IP.tau);
        double SinPhi = Math.Sin(Ring.IP.phi), CosPhi = Math.Cos(Ring.IP.phi);
        double _x = (pt.X - Ring.IP.CenterX) * Ring.IP.PixSizeX + (pt.Y - Ring.IP.CenterY) * Ring.IP.PixSizeY * Math.Tan(Ring.IP.ksi);
        double _y = (pt.Y - Ring.IP.CenterY) * Ring.IP.PixSizeY;

        double newX = (_y * (CosPhi * SinPhi - CosPhi * CosTau * SinPhi) + _x * (CosPhi * CosPhi + CosTau * SinPhi * SinPhi))
             * Ring.IP.FilmDistance / (_y * CosPhi * SinTau + Ring.IP.FilmDistance - _x * SinPhi * SinTau);
        double newY = (_x * (CosPhi * SinPhi - CosPhi * CosTau * SinPhi) + _y * (CosPhi * CosPhi * CosTau + SinPhi * SinPhi))
             * Ring.IP.FilmDistance / (_y * CosPhi * SinTau + Ring.IP.FilmDistance - _x * SinPhi * SinTau);
        double r = Math.Sqrt(newX * newX + newY * newY);
        return Math.Atan2(r, Ring.IP.FilmDistance);

    }

    private void InitializeCrystalPlane()
    {
        FormMain.SetIntegralProperty();
        double[] twoTheta;
        //if (FormMain.IsFlatPanelMode)
        //    twoTheta = new double[] { getTwoTheta(0, 0), getTwoTheta(0, Ring.IP.SrcHeight - 1), getTwoTheta(Ring.IP.SrcWidth - 1, 0), getTwoTheta(Ring.IP.SrcWidth - 1, Ring.IP.SrcHeight - 1) };
        //else
        twoTheta = [Ring.IP.StartAngle, Ring.IP.EndAngle];

        Crystal crystal = crystalControl1.Crystal;
        double d_min = Ring.IP.WaveLength / 2 / Math.Sin(twoTheta.Max() / 2);
        double d_max = Ring.IP.WaveLength / 2 / Math.Sin(twoTheta.Min() / 2);

        List<double> wavelength = [];
        if (FormMain.FormProperty.waveLengthControl.WaveSource == WaveSource.Xray && FormMain.FormProperty.waveLengthControl.XrayWaveSourceElementNumber != 0 && FormMain.FormProperty.waveLengthControl.XrayWaveSourceLine == XrayLine.Ka)
        {
            wavelength.Add(AtomStatic.CharacteristicXrayWavelength(FormMain.FormProperty.waveLengthControl.XrayWaveSourceElementNumber, XrayLine.Ka1) / 10.0);
            wavelength.Add(AtomStatic.CharacteristicXrayWavelength(FormMain.FormProperty.waveLengthControl.XrayWaveSourceElementNumber, XrayLine.Ka2) / 10.0);
        }
        else
            wavelength.Add(FormMain.FormProperty.waveLengthControl.WaveLength);

        if (d_min > 0 && !double.IsInfinity(d_min))
        {
            var planes = new List<Plane>();
            foreach (double wave in wavelength)
            {
                crystal.SetPlanes(d_max, d_min, true, true, true, false, HorizontalAxis.Angle, 0, wave);
                crystal.SetPeakIntensity(WaveSource.Xray, WaveColor.Monochrome, wave, null);

                //for (int i = 0; i < crystal.Plane.Count; i++)
                //    if (crystal.Plane[i].Intensity < 0.001)
                //        crystal.Plane.RemoveAt(i);
                //    else
                //        crystal.Plane[i].XCalc = 2 * Math.Asin(wave / 2 / crystal.Plane[i].d) / Math.PI * 180;
                // 261111Cl 変更: RemoveAt(i) の後に i を戻さず、消した面の次の面を飛ばしていた (飛ばされた面は弱い面でも残り、XCalc もラジアンのままだった) → RemoveAll してから全部の XCalc を設定
                crystal.Plane.RemoveAll(p => p.Intensity < 0.001);
                foreach (var p in crystal.Plane)
                    p.XCalc = 2 * Math.Asin(wave / 2 / p.d) / Math.PI * 180;

                planes.AddRange(crystal.Plane);
            }
            planes.Sort();

            crystal.Plane = planes;
        }
    }

    private void drawGraph(Profile profile, List<Plane> planes)
    {
        var profiles = new List<Profile>();
        var lineList = new List<PointD>();

        foreach (var p in crystalControl1.Crystal.Plane)
        {
            var pf = p.peakFunction;
            if (!double.IsNaN(pf.X) && pf.Hk != 0)
            {
                pf.RenewParameter();
                profiles.Add(new Profile());
                lineList.Add(new PointD(p.XCalc, double.NaN));
                for (double k = p.XCalc - pf.range; k < p.XCalc + pf.range; k += (pf.range) / 300)
                    profiles[^1].Pt.Add(new PointD(k, pf.GetValue(k, false) + pf.B1 + pf.B2 * (k - pf.X)));
                //backgroundProfile[i].Pt.Add(new PointD(startTheta, pf.B1 + pf.B2 * (startTheta - pf.X)));
                //backgroundProfile[i].Pt.Add(new PointD(endTheta, pf.B1 + pf.B2 * (endTheta - pf.X)));
            }
            else
            {
                lineList.Add(new PointD(p.XCalc, double.NaN));
            }
        }
        for (int i = 0; i < profiles.Count; i++)
        {
            profiles[i].Color = Color.Red;
            profiles[i].LineWidth = 2;
        }
        graphControl1.VerticalLines = [.. lineList];
        profiles.Insert(0, profile);
        graphControl1.AddProfiles([.. profiles]);
    }



    private void buttonGetProfile_Click(object sender, EventArgs e)
    {
        if (IsSearching) return; // 261130Cl 追加
        getProfile();
    }


    private void getProfile()
    {
        InitializeCrystalPlane();
        Crystal crystal = crystalControl1.Crystal;
        Ring.SetMask(true, true, true);
        FormMain.SetIntegralProperty();
        Profile profile = Ring.GetProfile(Ring.IP);

        if (FormMain.IsFlatPanelMode)
        {
            //FormMain.FormProperty.numericBoxConcentricStart.Value = crystal.Plane[0].XCalc - 0.5;
            //FormMain.FormProperty.numericBoxConcentricEnd.Value = crystal.Plane[crystal.Plane.Count - 1].XCalc + 0.5;
        }
        Fitting(profile, crystal.Plane);

        drawGraph(profile, crystal.Plane);
    }

    /// <summary>
    /// Fitting処理
    /// </summary>
    private void Fitting(Profile profile, List<Plane> planes)
    {
        if (FormMain.IsFlatPanelMode)
        {
            var pt = profile.Pt;
            //いったん初期化

            // 261111Cl 追加: 並列ループの中から UI (波長・数値欄) を読んでいた → ループの前にローカルへ取得 (値は同じ)
            double waveLength = WaveLength, mainWaveLength = FormMain.FormProperty.WaveLength, fittingRange = numericBoxFittingRange.Value;
            Parallel.ForEach(planes, p =>
            //for (int j = 0; j < planes.Count; j++)
            {
                //p.XCalc = Math.Asin(WaveLength / 2 / p.d) / Math.PI * 360;
                p.XCalc = Math.Asin(waveLength / 2 / p.d) / Math.PI * 360; // 261111Cl

                p.peakFunction = new PeakFunction();
                p.peakFunction.Option = PeakFunctionForm.PseudoVoigt;
                //var twoTheta = 2 * Math.Asin(FormMain.FormProperty.WaveLength / 2 / p.d);
                //p.peakFunction.range = /*(double)numericUpDownSearchRange.Value*/ numericBoxFittingRange.Value / Math.Cos(twoTheta / 2);
                var twoTheta = 2 * Math.Asin(mainWaveLength / 2 / p.d); // 261111Cl
                p.peakFunction.range = fittingRange / Math.Cos(twoTheta / 2); // 261111Cl
                p.peakFunction.Hk = p.peakFunction.range / 2;
                p.peakFunction.X = p.XCalc;
                var pf = new[] { p.peakFunction };
                double r = FittingPeak.FitMultiPeaksThread(pt, true, 0, ref pf);
            }
            );
        }

        else
        {
            var pt = profile.Pt;

            for (int j = 0; j < planes.Count; j++)
            {
                //planes[j].XCalc = 2 * Math.Asin(FormMain.FormProperty.WaveLength / 2 / planes[j].d) / Math.PI * 180;
                planes[j].peakFunction = new PeakFunction();
                planes[j].peakFunction.Option = PeakFunctionForm.PseudoVoigt;
                double twoTheta = 2 * Math.Asin(FormMain.FormProperty.WaveLength / 2 / planes[j].d);
                planes[j].peakFunction.range = /*(double)numericUpDownSearchRange.Value*/ (double)numericUpDownFittingRangeForGandolfi.Value / Math.Cos(twoTheta / 2);
                planes[j].peakFunction.Hk = planes[j].peakFunction.range / 2;
                planes[j].peakFunction.X = planes[j].XCalc;

            }
            for (int i = 0; i < planes.Count; i++)
            {
                int count = 1;
                for (int j = i + 1; j < planes.Count; j++)
                {
                    if ((planes[j].XCalc - planes[i].XCalc) < (planes[j].peakFunction.range + planes[i].peakFunction.range))
                        count++;
                    else
                        break;
                }
                PeakFunction[] pf = new PeakFunction[count];
                for (int j = i; j < i + count; j++)
                    pf[j - i] = planes[j].peakFunction;

                i += count - 1;

                double r = FittingPeak.FitMultiPeaksThread(pt, true, 0, ref pf);
            }
        }
    }

    private void numericUpDownFittingRangeForGandolfi_ValueChanged(object sender, EventArgs e)
    {
        if (IsSearching) return; // 261130Cl 追加
        Profile profile = graphControl1.Profile;

        if (profile != null && profile.Pt != null && profile.Pt.Count > 0)
        {
            Crystal crystal = crystalControl1.Crystal;
            InitializeCrystalPlane();
            Fitting(profile, crystal.Plane);
            drawGraph(profile, crystal.Plane);
        }
    }

    #region 261130Cl 変更: 最適化の作り直し
    // 以前は、候補ごとに数値欄を書き換えて画面の更新・マスクの計算・積分を行い、候補を 1 つずつ評価していた。
    // 今は、条件を最初に読み取り、UI にも Ring の静的な状態にも触れない評価器 (BruteForceEvaluator) で候補を並列に評価し、最後に最良の値だけを書き込む。
    // 探索 (GridPatternSearch) は、格子の総当たり → 動いた向きへの外挿 → 軸ごとに刻みを縮める、を巡ごとに行い、最初の巡の後に座標の向きの探索で微調整する

    private CancellationTokenSource cancellation; // 探索中だけ null でない
    private bool IsSearching => cancellation != null;

    private void buttonStop_Click(object sender, EventArgs e) => cancellation?.Cancel();

    private async void buttonOptimizeSacla_Click(object sender, EventArgs e)
    {
        if (IsSearching || !FormMain.IsImageReady) return;
        FormMain.SetIntegralProperty();
        var ip = FormMain.IP.Clone();
        (ip.Camera, ip.ConcentricMode, ip.Mode) = (IntegralProperty.CameraEnum.FlatPanel, true, HorizontalAxis.Angle);
        // 同じ面間隔の線 (Kα1, Kα2 の組など) は、同じ波長で同じ位置に計算されるので 1 本にまとめる
        var lines = crystalControl1.Crystal.Plane.Where(p => p.d > WaveLength / 2).Select(p => p.d).Distinct().OrderDescending().Select(d => new BruteForceEvaluator.Line(d, double.NaN)).ToArray();

        bool directMode = DetectorCoordinates == FormProperty.DetectorCoordinatesEnum.DirectSpot;
        // 変数: カメラ長 (1 または 2, mm), X, Y (直接点または足, 画素), φ (°), τ (°), 波長 (nm)
        double[] initial = directMode ? [CameraLength1, DirectX, DirectY, Phi, Tau, WaveLength] : [CameraLength2, FootX, FootY, Phi, Tau, WaveLength];
        double tanKsi = Math.Tan(ip.ksi);
        (IntegralProperty, double) toProperty(double[] x)
        {
            var q = ip.Clone();
            (q.phi, q.tau, q.WaveLength) = (x[3] / 180 * Math.PI, x[4] / 180 * Math.PI, x[5]);
            if (directMode)
                (q.FilmDistance, q.CenterX, q.CenterY) = (x[0], x[1], x[2]);
            else
            {
                // 足 → 直接点 (FormProperty.ApplyDetectorParameters と同じ式)
                var c1 = x[0] / Math.Cos(q.tau);
                double realX = c1 * Math.Sin(q.phi) * Math.Sin(q.tau), realY = -c1 * Math.Cos(q.phi) * Math.Sin(q.tau);
                (q.FilmDistance, q.CenterX, q.CenterY) = (c1, x[1] - (realX - realY * tanKsi) / q.PixSizeX, x[2] - realY / q.PixSizeY);
            }
            return (q, x[5]);
        }
        GridPatternSearch.Axis axis(CheckBox check, double step, int range) => new(step, check.Checked ? range : 0);
        GridPatternSearch.Axis[] axes = [
            axis(checkBoxCameraLength, numericBoxCameraLengthStep.Value, numericBoxCameraLengthRange.ValueInteger),
            axis(checkBoxPointX, numericBoxPointXStep.Value, numericBoxFootPointXRange.ValueInteger),
            axis(checkBoxPointY, numericBoxPointYStep.Value, numericBoxFootPointYRange.ValueInteger),
            axis(checkBoxPhi, numericBoxPhiStep.Value, numericBoxPhiRange.ValueInteger),
            axis(checkBoxTau, numericBoxTauStep.Value, numericBoxTauRange.ValueInteger),
            axis(checkBoxWaveLength, numericBoxWaveLengthStep.Value * 0.1, numericBoxWaveLengthRange.ValueInteger)];

        // 微調整では、φ と τ を、独立に動かせる傾きの 2 成分 (τcosφ, τsinφ) に替える (τ が小さいと φ の刻みでは進めないため)
        Func<double[], double[]> toLocal = null, fromLocal = null;
        double[] localSteps = [.. axes.Select(a => a.Range > 0 ? a.Step : 0)];
        if (localSteps[3] > 0 && localSteps[4] > 0)
        {
            double sign = initial[4] < 0 ? -1 : 1;
            localSteps[3] = localSteps[4] = Math.Max(localSteps[4], 0.02);
            toLocal = p => { var (s, c) = Math.SinCos(p[3] / 180 * Math.PI); return [p[0], p[1], p[2], p[4] * c, p[4] * s, p[5]]; };
            fromLocal = p => { var t = Math.Sqrt(p[3] * p[3] + p[4] * p[4]); return [p[0], p[1], p[2], t > 0 ? Math.Atan2(p[4] * sign, p[3] * sign) / Math.PI * 180 : 0, t * sign, p[5]]; };
            // 足の座標では、傾きを変えると直接点が大きく動く (傾きと位置の相関が強い) ので、位置は直接点で動かす
            if (!directMode && localSteps[1] > 0 && localSteps[2] > 0)
            {
                (double X, double Y) footOffset(double[] p) // 足 − 直接点 (画素)
                {
                    double tau = p[4] / 180 * Math.PI, phi = p[3] / 180 * Math.PI, c1 = p[0] / Math.Cos(tau), realX = c1 * Math.Sin(phi) * Math.Sin(tau), realY = -c1 * Math.Cos(phi) * Math.Sin(tau);
                    return ((realX - realY * tanKsi) / ip.PixSizeX, realY / ip.PixSizeY);
                }
                var (polarToLocal, localToPolar) = (toLocal, fromLocal);
                toLocal = p => { var (x, y) = footOffset(p); return polarToLocal([p[0], p[1] - x, p[2] - y, p[3], p[4], p[5]]); };
                fromLocal = p => { var q = localToPolar(p); var (x, y) = footOffset(q); return [q[0], q[1] + x, q[2] + y, q[3], q[4], q[5]]; };
            }
        }

        var evaluator = new BruteForceEvaluator
        {
            ToProperty = toProperty, Intensity = Ring.Intensity, Width = ip.SrcWidth, Valid = validPixels(), Lines = lines,
            FittingRange = numericBoxFittingRange.Value, Step = FormMain.FormProperty.StepAngle, Weight = numericBoxWeight.Value,
        };
        string[] names = ["CL", "X", "Y", "Phi", "Tau", "Wave"];
        await optimize(evaluator, initial, axes, (int)numericBoxIteration.Value, names, toLocal, fromLocal, localSteps, best =>
        {
            if (directMode)
            {
                if (axes[0].Range > 0) CameraLength1 = best[0];
                if (axes[1].Range > 0) DirectX = best[1];
                if (axes[2].Range > 0) DirectY = best[2];
            }
            else
            {
                if (axes[0].Range > 0) CameraLength2 = best[0];
                if (axes[1].Range > 0) FootX = best[1];
                if (axes[2].Range > 0) FootY = best[2];
            }
            if (axes[3].Range > 0) Phi = best[3];
            if (axes[4].Range > 0) Tau = best[4];
            if (axes[5].Range > 0) WaveLength = best[5]; // 波長を書き込むと特性 X 線の選択が外れるので、最適化したときだけ書き込む
        });
    }

    private async void buttonOptimizeGandolfi_Click(object sender, EventArgs e)
    {
        if (IsSearching || !FormMain.IsImageReady) return;
        InitializeCrystalPlane(); // 中で SetIntegralProperty が呼ばれる
        var ip = FormMain.IP.Clone();
        (ip.Camera, ip.ConcentricMode, ip.Mode) = (IntegralProperty.CameraEnum.Gandolfi, true, HorizontalAxis.Angle);
        var waveControl = FormMain.FormProperty.waveLengthControl;
        bool kAlpha = waveControl.WaveSource == WaveSource.Xray && waveControl.XrayWaveSourceElementNumber != 0 && waveControl.XrayWaveSourceLine == XrayLine.Ka;
        var lines = crystalControl1.Crystal.Plane.OrderBy(p => p.XCalc).Select(p => new BruteForceEvaluator.Line(p.d, 2 * p.d * Math.Sin(p.XCalc / 360 * Math.PI))).ToArray();

        // 変数: カメラ長, 中心 X, Y, 画素の大きさ X, Y, τ, φ, 半径。組 (中心 / 画素 / カメラ長と半径 / 傾き) ごとに格子を作る
        double[] initial = [CameraLength1, DirectSpotPosition.X, DirectSpotPosition.Y, PixX, PixY, Tau, Phi, Radius];
        (IntegralProperty, double) toProperty(double[] x)
        {
            var q = ip.Clone();
            (q.FilmDistance, q.CenterX, q.CenterY, q.PixSizeX, q.PixSizeY, q.tau, q.phi, q.GandolfiRadius) = (x[0], x[1], x[2], x[3], x[4], x[5] / 180 * Math.PI, x[6] / 180 * Math.PI, x[7]);
            return (q, q.WaveLength);
        }
        GridPatternSearch.Axis axis(CheckBox check, NumericUpDown step, NumericUpDown range, int group) => new((double)step.Value, check.Checked ? (int)range.Value : 0, group);
        var center = axis(checkBoxCenterPosition, numericUpDownCenterPositionStep, numericUpDownCenterPositionRange, 0);
        var pixel = axis(checkBoxPixelSize, numericUpDownPixelSizeStep, numericUpDownPixelSizeRange, 1);
        var tilt = axis(checkBoxIPTilt, numericUpDownIPTiltStep, numericUpDownTiltRange, 3);
        GridPatternSearch.Axis[] axes = [
            axis(checkBoxCameraLengthGandlfi, numericUpDownCameraLengthStep, numericUpDownCameraLengthRange, 2), center, center, pixel, pixel, tilt, tilt,
            axis(checkBoxGandlfiRadius, numericUpDownGandolfiRadiusStep, numericUpDownGandolfiRadiusRange, 2)];

        var evaluator = new BruteForceEvaluator
        {
            ToProperty = toProperty, Intensity = Ring.Intensity, Width = ip.SrcWidth, Valid = validPixels(), Lines = lines,
            FittingRange = (double)numericUpDownFittingRangeForGandolfi.Value, Step = FormMain.FormProperty.StepAngle, Gandolfi = true, KAlpha = kAlpha,
        };
        string[] names = ["CL", "X", "Y", "PixX", "PixY", "Tau", "Phi", "Radius"];
        await optimize(evaluator, initial, axes, (int)numericUpDownIterationGandolfi.Value, names, null, null, null, best =>
        {
            CameraLength1 = best[0];
            DirectSpotPosition = new PointD(best[1], best[2]);
            (PixX, PixY, Tau, Phi, Radius) = (best[3], best[4], best[5], best[6], best[7]);
        });
    }

    /// <summary>今の設定で積分に使う画素 (領域・スポット・しきい値)。1D の積分角度範囲では制限しない</summary>
    private bool[] validPixels()
        => Ring.GetValidPixelsInRegion(FormMain.FormProperty.checkBoxOmitSpots.Checked, FormMain.FormProperty.checkBoxThresholdMin.Checked, FormMain.FormProperty.checkBoxThresholdMax.Checked);

    /// <summary>探索を別スレッドで実行し、その間は進捗を表示する。終わったら (停止したときも) それまでの最良の値を書き込む</summary>
    private async Task optimize(BruteForceEvaluator evaluator, double[] initial, GridPatternSearch.Axis[] axes, int cycles, string[] names,
        Func<double[], double[]> toLocal, Func<double[], double[]> fromLocal, double[] localSteps, Action<double[]> write)
    {
        GridPatternSearch search;
        long gridSize;
        try
        {
            search = new GridPatternSearch(evaluator.Score, initial, axes);
            gridSize = search.GridSize;
        }
        catch (OverflowException) { gridSize = long.MaxValue; search = null; }
        string message = null;
        if (evaluator.Lines.Length == 0 || !(evaluator.FittingRange > 0) || !(evaluator.Step > 0))
            message = Crystallography.Localization.Loc(
                en: "There are no diffraction lines to fit. Check the standard material, the 2θ range, the step and the fitting range, and press 'Get profile'.",
                ja: "フィットする回折線がありません。標準物質・2θ の範囲・刻み・フィッティング範囲を確認し、「プロファイル取得」を押してください。",
                de: "Es gibt keine anzupassenden Beugungslinien. Bitte Standardmaterial, 2θ-Bereich, Schrittweite und Anpassungsbereich prüfen und das Profil abrufen.",
                fr: "Il n'y a aucune raie de diffraction à ajuster. Vérifiez le matériau étalon, la plage de 2θ, le pas et la plage d'ajustement, puis obtenez le profil.",
                es: "No hay líneas de difracción que ajustar. Compruebe el material patrón, el intervalo de 2θ, el paso y el intervalo de ajuste, y obtenga el perfil.",
                pt: "Não há linhas de difração para ajustar. Verifique o material padrão, o intervalo de 2θ, o passo e o intervalo de ajuste e obtenha o perfil.",
                it: "Non ci sono linee di diffrazione da adattare. Controllare il materiale standard, l'intervallo 2θ, il passo e l'intervallo di fitting, quindi ottenere il profilo.",
                ru: "Нет дифракционных линий для подгонки. Проверьте стандартный материал, диапазон 2θ, шаг и диапазон подгонки и получите профиль.",
                zhHans: "没有可拟合的衍射线。请检查标准物质、2θ 范围、步长和拟合范围，然后获取图谱。",
                zhHant: "沒有可擬合的繞射線。請檢查標準物質、2θ 範圍、步進與擬合範圍，然後取得圖譜。",
                ko: "피팅할 회절선이 없습니다. 표준 물질, 2θ 범위, 스텝, 피팅 범위를 확인하고 프로파일을 가져오십시오.");
        else if (gridSize == 0)
            message = Crystallography.Localization.Loc(
                en: "Select at least one parameter to optimize (with a positive step and range).", ja: "最適化するパラメータを 1 つ以上選んでください (刻みと範囲は正の値)。",
                de: "Bitte mindestens einen zu optimierenden Parameter auswählen (Schrittweite und Bereich positiv).", fr: "Sélectionnez au moins un paramètre à optimiser (pas et plage positifs).",
                es: "Seleccione al menos un parámetro que optimizar (con paso e intervalo positivos).", pt: "Selecione pelo menos um parâmetro a otimizar (com passo e intervalo positivos).",
                it: "Selezionare almeno un parametro da ottimizzare (con passo e intervallo positivi).", ru: "Выберите хотя бы один параметр для оптимизации (шаг и диапазон должны быть положительными).",
                zhHans: "请至少选择一个要优化的参数（步长和范围为正值）。", zhHant: "請至少選擇一個要最佳化的參數（步進與範圍為正值）。", ko: "최적화할 파라미터를 하나 이상 선택하십시오 (스텝과 범위는 양수).");
        else if (gridSize > 1_000_000)
            message = string.Format(Crystallography.Localization.Loc(
                en: "There are too many candidates per cycle ({0}). Reduce the ranges.", ja: "1 巡あたりの候補が多すぎます ({0})。範囲を小さくしてください。", de: "Zu viele Kandidaten pro Zyklus ({0}). Bitte die Bereiche verkleinern.",
                fr: "Trop de candidats par cycle ({0}). Réduisez les plages.", es: "Demasiados candidatos por ciclo ({0}). Reduzca los intervalos.", pt: "Candidatos demais por ciclo ({0}). Reduza os intervalos.",
                it: "Troppi candidati per ciclo ({0}). Ridurre gli intervalli.", ru: "Слишком много кандидатов за цикл ({0}). Уменьшите диапазоны.", zhHans: "每个循环的候选过多 ({0})。请缩小范围。", zhHant: "每個循環的候選過多 ({0})。請縮小範圍。", ko: "한 사이클의 후보가 너무 많습니다 ({0}). 범위를 줄이십시오."), gridSize);
        if (message != null)
        {
            MessageBox.Show(this, message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        cancellation = new CancellationTokenSource();
        var token = cancellation.Token;
        Control[] disabled = [.. new Control[] { FormMain, FormMain.FormProperty, crystalControl1, buttonOptimize, buttonOptimizeGandolfi, buttonGetProfile, numericBoxFittingRange, numericUpDownFittingRangeForGandolfi,
            radioButtonStandardAu, radioButtonStandardCeO2, radioButtonStandardLaB6, radioButtonStandardAl2O3, radioButtonStandardOther, radioButtonDirectSpotMode, radioButtonFootMode }.Where(c => c.Enabled)];
        var sw = Stopwatch.StartNew();
        int cycle = 0, finishedCycles = 0;
        long done = 0, lastDone = 0, lastTime = 0;

        void report()
        {
            var (best, steps) = (search.Best, search.Steps);
            double progress = Math.Min(1, (finishedCycles + Math.Min(1, Interlocked.Read(ref done) / (double)gridSize)) / cycles);
            long now = sw.ElapsedMilliseconds, evaluations = search.Evaluations;
            toolStripStatusLabel1.Text = $"  {(evaluations > lastDone ? (now - lastTime) / (double)(evaluations - lastDone) : 0):f2} ms / step.  Elapsed Time: {now / 1000.0:f1} sec.";
            (lastDone, lastTime) = (evaluations, now);
            toolStripProgressBar1.Value = (int)(progress * toolStripProgressBar1.Maximum);
            var text = new System.Text.StringBuilder();
            text.Append($"Cycle: {Math.Min(cycle + 1, cycles)} / {cycles}   ({evaluations} evaluations)\r\nCurrent best values\r\n");
            for (int i = 0; i < names.Length; i++)
                if (axes[i].Range > 0)
                    text.Append($"    {names[i],-6}: {best[i]:g10}{(Math.Abs(best[i] - initial[i]) > 1e-10 ? " (Changed)" : " (Unchanged)")}\r\n");
            text.Append("Current steps\r\n");
            for (int i = 0; i < names.Length; i++)
                if (axes[i].Range > 0)
                    text.Append($"    {names[i],-6}: {steps[i]:g6}\r\n");
            text.Append($"\r\nScore: {search.BestScore:g10}\r\n");
            textBox1.Text = text.ToString();
        }
        void draw(double[] x)
        {
            var (profile, peaks) = evaluator.Display(x);
            foreach (var p in crystalControl1.Crystal.Plane)
            {
                int i = Array.FindIndex(evaluator.Lines, l => l.D == p.d && (double.IsNaN(l.Wave) || Math.Abs(2 * l.D * Math.Sin(p.XCalc / 360 * Math.PI) - l.Wave) < 1e-9 || evaluator.Lines.Count(m => m.D == p.d) == 1));
                if (i < 0) continue;
                p.XCalc = peaks[i].X;
                p.peakFunction = peaks[i].Peak;
            }
            drawGraph(profile, crystalControl1.Crystal.Plane);
        }

        using var timer = new System.Windows.Forms.Timer { Interval = 100 };
        timer.Tick += (_, _) => report();
        Exception error = null;
        foreach (var c in disabled) c.Enabled = false;
        // Gandolfi のタブには停止ボタンが無いので、探索中だけ最適化ボタンの位置に置く
        var (stopParent, stopBounds) = (buttonStop.Parent, buttonStop.Bounds);
        if (evaluator.Gandolfi)
        {
            buttonStop.Parent = buttonOptimizeGandolfi.Parent;
            buttonStop.Bounds = buttonOptimizeGandolfi.Bounds;
            buttonStop.BringToFront();
        }
        buttonStop.Visible = true;
        try
        {
            timer.Start();
            await Task.Run(() =>
            {
                void prepare()
                {
                    if (!evaluator.NeedsPrepare(search.Best)) return;
                    evaluator.Prepare(search.Best);
                    search.Invalidate();
                }
                void polish()
                {
                    // 使う画素の範囲から離れたら、選び直して続ける
                    for (int n = 0; n < 4; n++)
                    {
                        search.Polish(toLocal, fromLocal, localSteps, token: token);
                        if (!evaluator.NeedsPrepare(search.Best)) break;
                        prepare();
                    }
                }
                prepare();
                int still = 0;
                for (cycle = 0; cycle < cycles && still < 3; cycle++)
                {
                    Interlocked.Exchange(ref done, 0);
                    var before = search.BestScore;
                    search.Cycle(token, () => Interlocked.Increment(ref done));
                    prepare();
                    if (cycle == 0) polish();
                    Interlocked.Increment(ref finishedCycles);
                    // ほとんど良くならない巡が 3 回続いたら、残りの巡は省く
                    still = cycle > 0 && !(before - search.BestScore > Math.Abs(search.BestScore) * 1e-7) ? still + 1 : 0;
                }
                polish();
            });
        }
        catch (OperationCanceledException) { }
        catch (AggregateException ex) when (ex.InnerExceptions.All(i => i is OperationCanceledException)) { }
        catch (Exception ex) { error = ex; }
        finally
        {
            timer.Stop();
            bool stopped = cancellation.IsCancellationRequested;
            cancellation.Dispose();
            cancellation = null;
            foreach (var c in disabled) c.Enabled = true;
            buttonStop.Visible = false;
            (buttonStop.Parent, buttonStop.Bounds) = (stopParent, stopBounds);
            buttonStop.BringToFront();
            toolStripProgressBar1.Value = 0;

            if (error != null)
                MessageBox.Show(this, error.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            else if (!double.IsFinite(search.BestScore))
                toolStripStatusLabel1.Text = Crystallography.Localization.Loc(en: "Fitting failed for all candidates. The starting values were restored.", ja: "全候補でフィッティングに失敗しました。開始値に戻しました。", de: "Die Anpassung ist für alle Kandidaten fehlgeschlagen. Die Startwerte wurden wiederhergestellt.", fr: "L'ajustement a échoué pour tous les candidats. Les valeurs initiales ont été restaurées.", es: "El ajuste falló para todos los candidatos. Se restauraron los valores iniciales.", pt: "O ajuste falhou para todos os candidatos. Os valores iniciais foram restaurados.", it: "Il fitting è fallito per tutti i candidati. I valori iniziali sono stati ripristinati.", ru: "Подгонка не удалась ни для одного кандидата. Начальные значения восстановлены.", zhHans: "所有候选的拟合均失败。已恢复初始值。", zhHant: "所有候選的擬合均失敗。已恢復初始值。", ko: "모든 후보에서 피팅에 실패했습니다. 시작값으로 되돌렸습니다.");
            else
            {
                report();
                toolStripProgressBar1.Value = 0;
                var property = FormMain.FormProperty;
                var skipEvent = property.SkipEvent;
                property.SkipEvent = true;
                try { write(search.Best); }
                finally { property.SkipEvent = skipEvent; }
                property.ApplyDetectorParameters(refreshPolarization: true);
                draw(search.Best);
                toolStripStatusLabel1.Text = string.Format(stopped
                    ? Crystallography.Localization.Loc(en: "Stopped. The best values so far were adopted. Total time: {0} sec.", ja: "停止しました。それまでの最良の値を採用しました。合計時間: {0} 秒.", de: "Angehalten. Die bisher besten Werte wurden übernommen. Gesamtzeit: {0} Sek.", fr: "Arrêté. Les meilleures valeurs obtenues ont été adoptées. Temps total : {0} s.", es: "Detenido. Se adoptaron los mejores valores obtenidos. Tiempo total: {0} seg.", pt: "Parado. Os melhores valores obtidos foram adotados. Tempo total: {0} seg.", it: "Interrotto. Sono stati adottati i migliori valori ottenuti. Tempo totale: {0} sec.", ru: "Остановлено. Приняты лучшие найденные значения. Общее время: {0} с.", zhHans: "已停止。已采用目前为止的最佳值。总耗时：{0} 秒。", zhHant: "已停止。已採用目前為止的最佳值。總時間: {0} 秒。", ko: "중지했습니다. 지금까지의 최적값을 채택했습니다. 총 시간: {0} 초.")
                    : Crystallography.Localization.Loc(en: "Complete! Total time: {0} sec.", ja: "完了! 合計時間: {0} 秒.", de: "Fertig! Gesamtzeit: {0} Sek.", fr: "Terminé ! Temps total : {0} s.", es: "¡Completado! Tiempo total: {0} seg.", pt: "Concluído! Tempo total: {0} seg.", it: "Completato! Tempo totale: {0} sec.", ru: "Готово! Общее время: {0} с.", zhHans: "完成！总耗时：{0} 秒。", zhHant: "完成！總時間: {0} 秒。", ko: "완료! 총 시간: {0} sec."), (sw.ElapsedMilliseconds / 1000.0).ToString("f1"));
            }
        }
    }
    #endregion

    #region 261130Cl 変更前 (候補ごとに数値欄を書き換え、画面の更新・マスクの計算・積分・フィットを 1 候補ずつ行っていた)
#if false
    bool stopFlag = false;
    private void buttonStop_Click(object sender, EventArgs e)
    {
        stopFlag = true;
        buttonStop.Visible = false;

        if (originalSpots != null)
            Ring.IsSpots = [.. originalSpots];
        FormMain.FormProperty.numericBoxConcentricStart.Value = initialStart;
        FormMain.FormProperty.numericBoxConcentricEnd.Value = initialEnd;
        FormMain.SkipDrawing = false;
        FormMain.Draw();
    }

    bool[] originalSpots;
    double initialStart = 0;
    double initialEnd = 0;
    // 261130Cl 追加: 探索の途中の条件で、メイン画面の切り開き画像を作り直さない
    private void buttonOptimizeSacla_Click(object sender, EventArgs e)
    {
        FormMain.SuspendUnroll();
        try { optimizeSacla(sender, e); }
        finally { FormMain.ResumeUnroll(); }
    }

    private void optimizeSacla(object sender, EventArgs e) // 261130Cl 変更: 旧 buttonOptimizeSacla_Click
    {
        buttonStop.Visible = true;
        stopFlag = false;

        //InitializeCrystalPlane();
        Crystal crystal = crystalControl1.Crystal;

        if (crystal.Plane.Count == 0) return;

        //スポットと、積分角度範囲の初期値を記憶
        originalSpots = [.. Ring.IsSpots];
        initialStart = FormMain.FormProperty.numericBoxConcentricStart.Value;
        initialEnd = FormMain.FormProperty.numericBoxConcentricEnd.Value;
        //積分範囲を設定
        bool[] area = new bool[Ring.IsOutsideOfIntegralProperty.Length];
        for (int j = 0; j < Ring.IsOutsideOfIntegralProperty.Length; j++)
            area[j] = true;

        for (int i = 0; i < crystal.Plane.Count; i++)
        {
            FormMain.FormProperty.numericBoxConcentricStart.Value = crystal.Plane[i].XCalc - numericBoxFittingRange.Value * 2;
            FormMain.FormProperty.numericBoxConcentricEnd.Value = crystal.Plane[i].XCalc + numericBoxFittingRange.Value * 2;
            for (int j = 0; j < Ring.IsOutsideOfIntegralProperty.Length; j++)
                if (Ring.IsOutsideOfIntegralProperty[j] == false)
                    area[j] = false;
        }

        FormMain.FormProperty.numericBoxConcentricStart.Value = crystal.Plane[0].XCalc - numericBoxFittingRange.Value * 2;
        FormMain.FormProperty.numericBoxConcentricEnd.Value = crystal.Plane[^1].XCalc + numericBoxFittingRange.Value * 2;
        for (int i = 0; i < Ring.IsSpots.Length; i++)
            Ring.IsSpots[i] = area[i] || originalSpots[i];

        FormMain.Draw();
        Ring.SetMask(true, true, true);
        var cameraLengthStep = numericBoxCameraLengthStep.Value;
        var tauStep = numericBoxTauStep.Value;
        var phiStep = numericBoxPhiStep.Value;
        var pointXStep = numericBoxPointXStep.Value;
        var pointYStep = numericBoxPointYStep.Value;
        var waveLengthStep = numericBoxWaveLengthStep.Value;

        //「3」と入力したら、 0,-1,1,-2,2,-3,3 の数列を返す関数
        List<int> genArray(int n)
        {
            var result = Enumerable.Range(-n, 2 * n + 1).ToList();
            result.Sort((n1, n2) => Math.Abs(n1).CompareTo(Math.Abs(n2)));
            return result;
        }

        var cameraLengthRange = genArray(checkBoxCameraLength.Checked ? numericBoxCameraLengthRange.ValueInteger : 0);
        var tauRange = genArray(checkBoxTau.Checked ? numericBoxTauRange.ValueInteger : 0);
        var phiRange = genArray(checkBoxPhi.Checked ? numericBoxPhiRange.ValueInteger : 0);
        var pointXRange = genArray(checkBoxPointX.Checked ? numericBoxFootPointXRange.ValueInteger : 0);
        var pointYRange = genArray(checkBoxPointY.Checked ? numericBoxFootPointYRange.ValueInteger : 0);
        var waveLengthRange = genArray(checkBoxWaveLength.Checked ? numericBoxWaveLengthRange.ValueInteger : 0);

        var sw = new Stopwatch();
        sw.Start();
        long beforeTime = 0;
        int count = 0;
        var results = new SortedList<double, flatPanelValues>();

        var renewalTime = 6;

        FormMain.SkipDrawing = true;

        var directMode = DetectorCoordinates == FormProperty.DetectorCoordinatesEnum.DirectSpot;

        flatPanelValues initialValue;
        for (int n = 0; n < (int)numericBoxIteration.Value; n++)
        {
            initialValue = DetectorCoordinates == FormProperty.DetectorCoordinatesEnum.DirectSpot ?
                new flatPanelValues(CameraLength1, Phi, Tau, DirectX, DirectY, WaveLength) :
                new flatPanelValues(CameraLength2, Phi, Tau, FootX, FootY, WaveLength);

            foreach (int paramCameraLength in cameraLengthRange)
                foreach (int paramPointX in pointXRange)
                    foreach (int paramPointY in pointYRange)
                        foreach (int paramPhi in phiRange)
                            foreach (int paramTau in tauRange)
                            {
                                if (n < (int)numericBoxIteration.Value)
                                {
                                    //各パラメータの値を変更
                                    var cameraLength = initialValue.CameraLength + paramCameraLength * cameraLengthStep;
                                    var centerX = initialValue.PointX + paramPointX * pointXStep;
                                    var centerY = initialValue.PointY + paramPointY * pointYStep;
                                    var phi = initialValue.Phi + paramPhi * phiStep;
                                    var tau = initialValue.Tau + paramTau * tauStep;

                                    FormMain.FormProperty.SkipEvent = true;
                                    if (directMode)
                                    {
                                        CameraLength1 = cameraLength;
                                        DirectX = centerX;
                                        DirectY = centerY;
                                    }
                                    else
                                    {
                                        CameraLength2 = cameraLength;
                                        FootX = centerX;
                                        FootY = centerY;
                                    }
                                    Tau = tau;
                                    Phi = phi;
                                    FormMain.FormProperty.SkipEvent = false;

                                    FormMain.FormProperty.DetectorParameters_Changed(sender, e);
                                    FormMain.SetIntegralProperty();

                                    var profile = Ring.GetProfile(Ring.IP);

                                    foreach (int paramWaveLength in waveLengthRange)
                                    {
                                        WaveLength = initialValue.WaveLength + paramWaveLength * waveLengthStep * 0.1;

                                        count++;
                                        Fitting(profile, crystal.Plane);
                                        var r = evaluatePeakHeightAndTwoTheta(profile, crystal.Plane);
                                        if (!results.ContainsKey(r) && !double.IsNaN(r))
                                            results.Add(r, new flatPanelValues(cameraLength, phi, tau, centerX, centerY, WaveLength));

                                        if (count % renewalTime == 0)
                                            report(profile, n);

                                        if (stopFlag)//終了フラグが立っているときは、初期値に戻して終了
                                        {
                                            results.Clear();
                                            results.Add(0, new flatPanelValues(initialValue.CameraLength, initialValue.Phi, initialValue.Tau, initialValue.PointX, initialValue.PointY, initialValue.WaveLength));
                                            n = int.MaxValue - 1;
                                            break;
                                        }
                                    }
                                }
                            }
            //最も成績の良かったパラメータを採用する
            FormMain.FormProperty.SkipEvent = true;
            if (directMode)
            {
                CameraLength1 = results.Values[0].CameraLength;
                DirectX = results.Values[0].PointX;
                DirectY = results.Values[0].PointY;
            }
            else
            {
                CameraLength2 = results.Values[0].CameraLength;
                FootX = results.Values[0].PointX;
                FootY = results.Values[0].PointY;
            }
            Phi = results.Values[0].Phi;
            Tau = results.Values[0].Tau;
            WaveLength = results.Values[0].WaveLength;
            FormMain.FormProperty.SkipEvent = false;
            FormMain.FormProperty.DetectorParameters_Changed(sender, e);

            //改善が無かった場合は、ステップを小さくする
            if ((directMode && CameraLength1 == initialValue.CameraLength && DirectX == initialValue.PointX && DirectY == initialValue.PointY) ||
                (!directMode && CameraLength2 == initialValue.CameraLength && FootX == initialValue.PointX && FootY == initialValue.PointY))
                if (Tau == initialValue.Tau && Phi == initialValue.Phi && WaveLength == initialValue.WaveLength)
                {
                    cameraLengthStep = nextStep(cameraLengthStep);
                    tauStep = nextStep(tauStep);
                    phiStep = nextStep(phiStep);
                    pointXStep = nextStep(pointXStep);
                    pointYStep = nextStep(pointYStep);
                    waveLengthStep = nextStep(waveLengthStep);
                }
        }
        FormMain.SkipDrawing = false;

        #region 進捗状況報告のためのローカル関数
        void report(Profile profile, int n)
        {
            //int total = (2 * phiRange + 1) * (2 * footXRange + 1) + (2 * distanceRange + 1) * (2 * tauRange + 1) * (2 * footYRange + 1)  ;

            var total = phiRange.Count * pointXRange.Count * cameraLengthRange.Count * tauRange.Count * pointYRange.Count * waveLengthRange.Count;
            double progress = (double)count / (int)numericBoxIteration.Value / total;
            toolStripStatusLabel1.Text =
                $"  {(sw.ElapsedMilliseconds - beforeTime) / (double)renewalTime:f1} ms / step." +
                $"  {progress * 100:f2} % completed.  Elapsed Time: {sw.ElapsedMilliseconds / 1000.0:f0} sec." +
                $"  Wait about {sw.ElapsedMilliseconds / 1000.0 * (1.0 - progress) / progress:f0} sec.";

            textBox1.Text = $"Cycle: {n}\r\n";
            var best = results.Values[0];
            var x = $"xx{0.1:g8}";

            textBox1.Text +=
                $"Current best values\r\n" +
                $"    CL  : {best.CameraLength:g10}{(best.CameraLength != initialValue.CameraLength ? " (Changed)" : " (Unchanged)")}\r\n" +
                $"    X   : {best.PointX:g10}{(best.PointX != initialValue.PointX ? " (Changed)" : " (Unchanged)")}\r\n" +
                $"    Y   : {best.PointY:g10}{(best.PointY != initialValue.PointY ? " (Changed)" : " (Unchanged)")}\r\n" +
                $"    Phi : {best.Phi:g10}{(best.Phi != initialValue.Phi ? " (Changed)" : " (Unchanged)")}\r\n" +
                $"    Tau : {best.Tau:g10}{(best.Tau != initialValue.Tau ? " (Changed)" : " (Unchanged)")}\r\n" +
                $"    Wave:\t{best.WaveLength}{(best.WaveLength != initialValue.WaveLength ? " (Changed)" : " (Unchanged)")}\r\n" +
                $"Current steps: \r\n" +
                $"    CL  : {cameraLengthStep:g10}\r\n" +
                $"    X   : {pointXStep:g10}\r\n" +
                $"    Y   : {pointYStep:g10}\r\n" +
                $"    Phi : {phiStep:g10}\r\n" +
                $"    Tau : {tauStep:g10}\r\n" +
                $"    Wave:\t{waveLengthStep:g10}\r\n";
            if (results.Count > 4)
                textBox1.Text += $"\r\n No.1: {results.Keys[0]}\r\n No.2: {results.Keys[1]}\r\n No.3: {results.Keys[2]}\r\n No.4: {results.Keys[3]}";

            beforeTime = sw.ElapsedMilliseconds;
            toolStripProgressBar1.Value = (int)(progress * toolStripProgressBar1.Maximum);
            drawGraph(profile, crystal.Plane);
            Application.DoEvents();
        }
        #endregion

        toolStripStatusLabel1.Text = string.Format(Crystallography.Localization.Loc(en: "Complete! Total time: {0} sec.", ja: "完了! 合計時間: {0} 秒.", de: "Fertig! Gesamtzeit: {0} Sek.", fr: "Terminé ! Temps total : {0} s.", es: "¡Completado! Tiempo total: {0} seg.", pt: "Concluído! Tempo total: {0} seg.", it: "Completato! Tempo totale: {0} sec.", ru: "Готово! Общее время: {0} с.", zhHans: "完成！总耗时：{0} 秒。", zhHant: "完成！總時間: {0} 秒。", ko: "완료! 총 시간: {0} sec."), (sw.ElapsedMilliseconds / 1000.0).ToString("f0")); // 260626Cl Loc化
        buttonStop.Visible = false;
        FormMain.SetIntegralProperty();
        var finalProfile = Ring.GetProfile(Ring.IP);
        Fitting(finalProfile, crystal.Plane);
        drawGraph(finalProfile, crystal.Plane);

        if (originalSpots != null)
            Ring.IsSpots = [.. originalSpots];

        FormMain.FormProperty.numericBoxConcentricStart.Value = initialStart;
        FormMain.FormProperty.numericBoxConcentricEnd.Value = initialEnd;
        FormMain.Draw();
    }

    struct flatPanelValues
    {
        public double CameraLength, Tau, Phi, PointX, PointY, WaveLength;
        public flatPanelValues(double cameraLength, double phi, double tau, double centerX, double centerY, double waveLength)
        {
            CameraLength = cameraLength;
            Phi = phi;
            Tau = tau;
            PointX = centerX;
            PointY = centerY;
            WaveLength = waveLength;
        }

    }

    struct gandolfiValues
    {
        public double CameraLength, PixelSizeX, PixelSizeY, CenterX, CenterY, Tau, Phi, Radius;
        public gandolfiValues(double cameraLength, double pixSizeX, double pixSizeY, double centerX, double centerY, double tau, double phi, double radius)
        {
            CameraLength = cameraLength;
            PixelSizeX = pixSizeX;
            PixelSizeY = pixSizeY;
            CenterX = centerX;
            CenterY = centerY;
            Tau = tau;
            Phi = phi;
            Radius = radius;
        }

    }

    public double nextStep(double step)
    {
        int n = (int)(Math.Floor(Math.Log10(step)));

        if (step > Math.Pow(10, n) * 7.5)
            return Math.Pow(10, n) * 7.5;
        else if (step > Math.Pow(10, n) * 5.6)
            return Math.Pow(10, n) * 5.6;
        else if (step > Math.Pow(10, n) * 4.2)
            return Math.Pow(10, n) * 4.2;
        else if (step > Math.Pow(10, n) * 3.2)
            return Math.Pow(10, n) * 3.2;
        else if (step > Math.Pow(10, n) * 2.4)
            return Math.Pow(10, n) * 2.4;
        else if (step > Math.Pow(10, n) * 1.8)
            return Math.Pow(10, n) * 1.8;
        else if (step > Math.Pow(10, n) * 1.3)
            return Math.Pow(10, n) * 1.3;
        else if (step > Math.Pow(10, n) * 1.0)
            return Math.Pow(10, n) * 1.0;
        else
            return Math.Pow(10, n - 1) * 7.5;
    }

    private double evaluatePeakHeightAndTwoTheta(Profile profile, List<Plane> planes)
    {
        if (FormMain.IsFlatPanelMode)
        {
            double twoThetaDeviation = 0; //, hkWidth = 0;
            double height = 0;
            for (int i = 0; i < planes.Count; i++)
            {
                if (!double.IsNaN(planes[i].peakFunction.X))
                {
                    var targetRange = profile.Pt.Where(p => Math.Abs(p.X - planes[i].XCalc) < 0.4);

                    //double topHeight = targetRange.Max(p => p.Y);
                    //double topHeight = planes[i].peakFunction.GetValue(planes[i].XCalc, true);
                    double topHeight = planes[i].peakFunction.GetValue(planes[i].peakFunction.X, true);
                    if (topHeight > 0)
                        height += topHeight;
                    else
                        height = double.PositiveInfinity;

                    planes[i].peakFunction.GetValue(planes[i].XCalc, true);


                    twoThetaDeviation += (planes[i].XCalc - planes[i].peakFunction.X) * (planes[i].XCalc - planes[i].peakFunction.X);
                }
            }
            return (twoThetaDeviation + numericBoxWeight.Value / height) * 1000; ;
        }
        else
        {

            double twoThetaDeviation = 0; //, hkWidth = 0;
            //double height = 0;
            for (int i = 0; i < planes.Count; i++)
            {
                //height += planes[i].peakFunction.GetValue(planes[i].peakFunction.X, false);
                twoThetaDeviation += (planes[i].XCalc - planes[i].peakFunction.X) * (planes[i].XCalc - planes[i].peakFunction.X);
            }
            //Kaを使っている場合は、なるべく強度比が0.5に近い方がよい
            double ratio = 1;
            if (FormMain.FormProperty.waveLengthControl.WaveSource == WaveSource.Xray && FormMain.FormProperty.waveLengthControl.XrayWaveSourceLine == XrayLine.Ka)
            {
                ratio = 0;
                for (int i = 0; i < planes.Count; i += 2)
                {
                    ratio += (planes[i].peakFunction.Int / planes[i + 1].peakFunction.Int - 2) * (planes[i].peakFunction.Int / planes[i + 1].peakFunction.Int - 2);
                }
            }
            return twoThetaDeviation * ratio;// + 100 / height;// + 1 / hkWidth;
        }
    }

    // 261130Cl 追加: 探索の途中の条件で、メイン画面の切り開き画像を作り直さない
    private void buttonOptimizeGandolfi_Click(object sender, EventArgs e)
    {
        FormMain.SuspendUnroll();
        try { optimizeGandolfi(sender, e); }
        finally { FormMain.ResumeUnroll(); }
    }

    private void optimizeGandolfi(object sender, EventArgs e) // 261130Cl 変更: 旧 buttonOptimizeGandolfi_Click
    {
        InitializeCrystalPlane();
        Crystal crystal = crystalControl1.Crystal;

        if (crystal.Plane.Count == 0) return;

        //積分範囲を設定
        FormMain.Draw();

        var cameraLengthStep = (double)numericUpDownCameraLengthStep.Value;
        var pixSizeStep = (double)numericUpDownPixelSizeStep.Value;
        var centerStep = (double)numericUpDownCenterPositionStep.Value;
        var tiltStep = (double)numericUpDownIPTiltStep.Value;
        var radiusStep = (double)numericUpDownGandolfiRadiusStep.Value;

        var cameraLengthRange = checkBoxCameraLengthGandlfi.Checked ? (int)numericUpDownCameraLengthRange.Value : 0;
        var pixSizeRange = checkBoxPixelSize.Checked ? (int)numericUpDownPixelSizeRange.Value : 0;
        var centerRange = checkBoxCenterPosition.Checked ? (int)numericUpDownCenterPositionRange.Value : 0;
        var tiltRange = checkBoxIPTilt.Checked ? (int)numericUpDownTiltRange.Value : 0;
        var radiusRange = checkBoxGandlfiRadius.Checked ? (int)numericUpDownGandolfiRadiusRange.Value : 0;

        int cycle = (int)numericUpDownIterationGandolfi.Value;

        Stopwatch sw = new Stopwatch(); sw.Start();

        long beforeTime = 0;

        double alpha1 = AtomStatic.CharacteristicXrayWavelength(42, Crystallography.XrayLine.Ka1);
        double alpha2 = AtomStatic.CharacteristicXrayWavelength(42, Crystallography.XrayLine.Ka2);

        Profile profile;
        for (int n = 0; n < cycle; n++)
        {


            var initialValue = new gandolfiValues(CameraLength1, PixX, PixY, DirectSpotPosition.X, DirectSpotPosition.Y, Tau, Phi, Radius);
            var results = new SortedList<double, gandolfiValues>();

            var parameters = new List<gandolfiValues>();
            //Center
            for (int p1 = -centerRange; p1 <= centerRange; p1++)
                for (int p2 = -centerRange; p2 <= centerRange; p2++)
                    parameters.Add(new gandolfiValues
                        (CameraLength1, PixX, PixY, DirectSpotPosition.X + p1 * centerStep, DirectSpotPosition.Y + p2 * centerStep, Tau, Phi, Radius));

            //pixelSize
            for (int p1 = -pixSizeRange; p1 <= pixSizeRange; p1++)
                for (int p2 = -pixSizeRange; p2 <= pixSizeRange; p2++)
                    parameters.Add(new gandolfiValues
                        (CameraLength1, PixX + p1 * pixSizeStep, PixY + p2 * pixSizeStep, DirectSpotPosition.X, DirectSpotPosition.Y, Tau, Phi, Radius));

            //cameralength, GandolfiRadius
            for (int p1 = -cameraLengthRange; p1 <= cameraLengthRange; p1++)
                for (int p2 = -radiusRange; p2 <= radiusRange; p2++)
                    parameters.Add(new gandolfiValues
                        (CameraLength1 + p1 * cameraLengthStep, PixX, PixY, DirectSpotPosition.X, DirectSpotPosition.Y, Tau, Phi, Radius + p2 * radiusStep));

            //Tilt, Tau
            for (int p1 = -tiltRange; p1 <= tiltRange; p1++)
                for (int p2 = -tiltRange; p2 <= tiltRange; p2++)
                    parameters.Add(new gandolfiValues
                        (CameraLength1, PixX, PixY, DirectSpotPosition.X, DirectSpotPosition.Y, Tau + p1 * tiltStep, Phi + p2 * tiltStep, Radius));

            int count = 0;
            foreach (var v in parameters)
            {
                FormMain.FormProperty.SkipEvent = true;

                CameraLength1 = v.CameraLength;
                DirectSpotPosition = new PointD(v.CenterX, v.CenterY);
                PixX = v.PixelSizeX;
                PixY = v.PixelSizeY;
                Tau = v.Tau;
                Phi = v.Phi;
                Radius = v.Radius;
                FormMain.FormProperty.SkipEvent = false;

                FormMain.FormProperty.DetectorParameters_Changed(sender, e);

                FormMain.SetIntegralProperty();
                profile = Ring.GetProfile(Ring.IP);
                //profile = DiffractionProfile.RemoveKalpha2(profile,alpha1, alpha2, 0.5);

                Fitting(profile, crystal.Plane);

                double r = evaluatePeakHeightAndTwoTheta(profile, crystal.Plane);
                //if (!results.ContainsKey(r))
                // 261124Cl 変更: フィット失敗 (ピーク位置 NaN) の候補はスコアが NaN になり、SortedList の既定の比較では有限値より前に並んで
                //   results.Values[0] (最良) に採用されていた。有限でないスコアは登録しない
                if (double.IsFinite(r) && !results.ContainsKey(r))
                    results.Add(r, v);

                //drawGraph(profile, crystal.Plane); // 261124Cl コメントアウト: 下 (進捗更新の後) で同じ引数で描き直しており、間は進捗表示の更新だけなので重複

                #region 進捗状況を更新
                count++;
                double progress = ((double)n + (double)count / parameters.Count) / cycle;
                toolStripStatusLabel1.Text = "  " + ((sw.ElapsedMilliseconds - beforeTime) / 1000.0).ToString("f2") + " sec / step.  "
                    + (progress * 100).ToString("f2") + " % completed.  "
                    + "Elappsed Time: " + (sw.ElapsedMilliseconds / 1000.0).ToString("f0") + " sec.  "
                    + "Wait about " + (sw.ElapsedMilliseconds / 1000.0 * (1.0 - progress) / progress).ToString("f0") + " sec.";
                if (results.Count > 0) // 261124Cl 追加: まだ有効な候補が無いときは最良値を表示しない (Values[0] が範囲外になる)
                textBox1.Text = "Current best values\r\n" +
                    "\tCamera Length(mm):\t" + results.Values[0].CameraLength + "\r\n     " +
                    "\tPixel Size(mm):\t" + results.Values[0].PixelSizeX + "," + results.Values[0].PixelSizeY + "\r\n" +
                    "\tCenter:\t" + results.Values[0].CenterX + ", " + results.Values[0].CenterY + "\r\n" +
                    "\tTilt(rad):\t" + results.Values[0].Phi + ", " + results.Values[0].Tau + "\r\n" +
                    "\tRadius(mm):\t" + results.Values[0].Radius + "\r\n" +
                    "Current steps: \r\n" +
                    "\tCamera Length:\t" + cameraLengthStep + "\r\n" +
                    "\tPixelSize:\t" + pixSizeStep + "\r\n" +
                    "\tCenter:\t" + centerStep + "\r\n" +
                    "\tTilt:\t" + tiltStep + "\r\n" +
                    "\tRadius:\t" + radiusStep;
                beforeTime = sw.ElapsedMilliseconds;
                toolStripProgressBar1.Value = (int)(progress * toolStripProgressBar1.Maximum);
                #endregion
                drawGraph(profile, crystal.Plane);
                Application.DoEvents();
            }

            // 261124Cl 追加: 全候補でフィットに失敗したときは開始値に戻して中止する (results.Values[0] が範囲外になっていた)
            //if (results.Count == 0)
            //{
            //    CameraLength1 = initialValue.CameraLength;
            //    DirectSpotPosition = new PointD(initialValue.CenterX, initialValue.CenterY);
            //    PixX = initialValue.PixelSizeX;
            //    PixY = initialValue.PixelSizeY;
            //    Tau = initialValue.Tau;
            //    Phi = initialValue.Phi;
            //    Radius = initialValue.Radius; // 261125Cl 変更前 (下の成功時と同じ並びの書き込みを 1 回にまとめた)
            // 261125Cl 変更: 最良の候補 (全候補で失敗したときは開始値) を 1 回だけ書き込む。書き込む順序は旧と同じ
            var best = results.Count > 0 ? results.Values[0] : initialValue;
            //CameraLength1 = best.CameraLength;
            //DirectSpotPosition = new PointD(best.CenterX, best.CenterY);
            //PixX = best.PixelSizeX;
            //PixY = best.PixelSizeY;
            //Tau = best.Tau;
            //Phi = best.Phi;
            //Radius = best.Radius; // 261125Cl 変更前 (1 項目ごとに DetectorParameters_Changed が走り、領域更新 (偏光補正オンなら補正も) が最大 7 回走っていた)
            // 261125Cl 変更: 7 項目を SkipEvent で抑止した区間でまとめて書き込み (順序は旧と同じ)、最後に ApplyDetectorParameters で 1 回だけ反映する。
            //   元の SkipEvent を退避して finally で戻す。元から抑止中なら ApplyDetectorParameters の入口のガードで何もしない (旧の setter も抑止中は何もしなかった)
            var skipEvent = FormMain.FormProperty.SkipEvent;
            FormMain.FormProperty.SkipEvent = true;
            try
            {
                CameraLength1 = best.CameraLength;
                DirectSpotPosition = new PointD(best.CenterX, best.CenterY);
                PixX = best.PixelSizeX;
                PixY = best.PixelSizeY;
                Tau = best.Tau;
                Phi = best.Phi;
                Radius = best.Radius;
            }
            finally
            {
                FormMain.FormProperty.SkipEvent = skipEvent;
            }
            FormMain.FormProperty.ApplyDetectorParameters(refreshPolarization: true); // 261125Cl 追加
            if (results.Count == 0)
            {
                FormMain.SetIntegralProperty();
                toolStripStatusLabel1.Text = Crystallography.Localization.Loc(en: "Fitting failed for all candidates. The starting values were restored.", ja: "全候補でフィッティングに失敗しました。開始値に戻しました。", de: "Die Anpassung ist für alle Kandidaten fehlgeschlagen. Die Startwerte wurden wiederhergestellt.", fr: "L'ajustement a échoué pour tous les candidats. Les valeurs initiales ont été restaurées.", es: "El ajuste falló para todos los candidatos. Se restauraron los valores iniciales.", pt: "O ajuste falhou para todos os candidatos. Os valores iniciais foram restaurados.", it: "Il fitting è fallito per tutti i candidati. I valori iniziali sono stati ripristinati.", ru: "Подгонка не удалась ни для одного кандидата. Начальные значения восстановлены.", zhHans: "所有候选的拟合均失败。已恢复初始值。", zhHant: "所有候選的擬合均失敗。已恢復初始值。", ko: "모든 후보에서 피팅에 실패했습니다. 시작값으로 되돌렸습니다.");
                return;
            }

            //CameraLength1 = results.Values[0].CameraLength;
            //DirectSpotPosition = new PointD(results.Values[0].CenterX, results.Values[0].CenterY);
            //PixX = results.Values[0].PixelSizeX;
            //PixY = results.Values[0].PixelSizeY;
            //Tau = results.Values[0].Tau;
            //Phi = results.Values[0].Phi;
            //Radius = results.Values[0].Radius; // 261125Cl 変更前 (上の best の書き込みにまとめた)
            if (CameraLength1 == initialValue.CameraLength &&
                DirectSpotPosition.X == initialValue.CenterX && DirectSpotPosition.Y == initialValue.CenterY &&
                PixX == initialValue.PixelSizeX && PixY == initialValue.PixelSizeY &&
                Tau == initialValue.Tau && Phi == initialValue.Phi &&
                Radius == initialValue.Radius)
            {
                cameraLengthStep = nextStep(cameraLengthStep);
                centerStep = nextStep(centerStep);
                pixSizeStep = nextStep(pixSizeStep);
                tiltStep = nextStep(tiltStep);
                radiusStep = nextStep(radiusStep);
            }

        }
        toolStripStatusLabel1.Text = string.Format(Crystallography.Localization.Loc(en: "Complete! Total time: {0} sec.", ja: "完了! 合計時間: {0} 秒.", de: "Fertig! Gesamtzeit: {0} Sek.", fr: "Terminé ! Temps total : {0} s.", es: "¡Completado! Tiempo total: {0} seg.", pt: "Concluído! Tempo total: {0} seg.", it: "Completato! Tempo totale: {0} sec.", ru: "Готово! Общее время: {0} с.", zhHans: "完成！总耗时：{0} 秒。", zhHant: "完成！總時間: {0} 秒。", ko: "완료! 총 시간: {0} sec."), (sw.ElapsedMilliseconds / 1000.0).ToString("f0")); // 260626Cl Loc化
        FormMain.SetIntegralProperty();
        Profile finalProfile = Ring.GetProfile(Ring.IP);
        Fitting(finalProfile, crystal.Plane);
        drawGraph(finalProfile, crystal.Plane);
    }
#endif
    #endregion

    private static double evaluatePeakHeight(Profile profile, List<Plane> planes)
    {
        double height = 0;
        for (int i = 0; i < planes.Count; i++)
        {
            var targetRange = profile.Pt.Where(p => Math.Abs(p.X - planes[i].XCalc) < 0.5);
            double topHeight = targetRange.Max(p => p.Y);
            height += topHeight;
        }
        return 1 / height;
    }


    private void checkBoxDistance_CheckedChanged(object sender, EventArgs e)
    {
        numericBoxCameraLengthRange.Enabled = numericBoxCameraLengthStep.Enabled = checkBoxCameraLength.Checked;
        numericBoxWaveLengthRange.Enabled = numericBoxWaveLengthStep.Enabled = checkBoxWaveLength.Checked;
        numericBoxTauRange.Enabled = numericBoxTauStep.Enabled = checkBoxTau.Checked;
        numericBoxPhiRange.Enabled = numericBoxPhiStep.Enabled = checkBoxPhi.Checked;
        numericBoxFootPointXRange.Enabled = numericBoxPointXStep.Enabled = checkBoxPointX.Checked;
        numericBoxFootPointYRange.Enabled = numericBoxPointYStep.Enabled = checkBoxPointY.Checked;

    }

    private void FormOptimizeSaclaEH5Parameter_VisibleChanged(object sender, EventArgs e)
    {
        if (FormMain.IsFlatPanelMode)
        {
            Crystal c = new Crystal((0.407825, 0.407825, 0.407825, Math.PI / 2, Math.PI / 2, Math.PI / 2), 523, "Au", Color.Violet);
            c.AddAtoms(new Atoms("Au", 79, 0, 0, [1], 523, new Vector3D(0, 0, 0), 1, new DiffuseScatteringFactor()));
            crystalControl1.Crystal = c;
            tabControl1.SelectedIndex = 0;
        }
        else
        {
            crystalControl1.Crystal = new Crystal((0.5411102, 0.5411102, 0.5411102, Math.PI / 2, Math.PI / 2, Math.PI / 2), 523, "CeO2", Color.Violet);
            tabControl1.SelectedIndex = 1;
        }

    }

    private bool graphControl1_MouseDoubleClick2(PointD pt)
    {
        if (tabControl1.SelectedIndex == 1 || IsSearching) // 261130Cl 変更: 探索中は回折線を消さない
            return false;


        Crystal crystal = crystalControl1.Crystal;

        int index = -1;
        double dev = double.PositiveInfinity;
        for (int i = 0; i < crystal.Plane.Count; i++)
        {
            double twoTheta = Math.Asin(FormMain.FormProperty.waveLengthControl.WaveLength / 2.0 / crystal.Plane[i].d) * 360 / Math.PI;

            if (dev > Math.Abs(twoTheta - pt.X))
            {
                index = i;
                dev = Math.Abs(twoTheta - pt.X);

            }
        }

        if (index != -1 && dev < (graphControl1.UpperX - graphControl1.LowerX) / graphControl1.Width * 3.0)
        {
            crystal.Plane.RemoveAt(index);

            double upperX = graphControl1.UpperX;
            double lowerX = graphControl1.LowerX;
            double upperY = graphControl1.UpperY;
            double lowerY = graphControl1.LowerY;

            drawGraph(graphControl1.Profile, crystal.Plane);

            graphControl1.UpperX = upperX;
            graphControl1.LowerX = lowerX;

            graphControl1.UpperY = upperY;
            graphControl1.LowerY = lowerY;
            graphControl1.Draw();

            return true;
        }

        return false;
        ;
    }

    private void radioButtonStandard_CheckedChanged(object sender, EventArgs e)
    {
        if (!(sender as RadioButton).Checked || IsSearching) // 261130Cl 変更
            return;
        var name = (sender as RadioButton).Name;
        Crystal crystal;

        if (name.Contains("Au"))
        {
            crystal = new Crystal((0.407825, 0.407825, 0.407825, Math.PI / 2, Math.PI / 2, Math.PI / 2), 523, "Au", Color.Violet);
            crystal.AddAtoms("Au", 79, 0, 0, null, 0, 0, 0, 1, new DiffuseScatteringFactor());

        }
        else if (name.Contains("CeO2"))
        {
            crystal = new Crystal((0.5411102, 0.5411102, 0.5411102, Math.PI / 2, Math.PI / 2, Math.PI / 2), 523, "CeO2", Color.Violet);
            crystal.AddAtoms("Ce", 58, 0, 0, null, 0, 0, 0, 1, new DiffuseScatteringFactor());
            crystal.AddAtoms("O", 8, 0, 0, null, 0.25, 0.25, 0.25, 1, new DiffuseScatteringFactor());
        }
        else if (name.Contains("LaB6"))
        {
            crystal = new Crystal((0.4157, 0.4157, 0.4157, Math.PI / 2, Math.PI / 2, Math.PI / 2), 517, "LaB6", Color.Violet);

            crystal.AddAtoms("La", 57, 0, 0, null, 0, 0, 0, 1, new DiffuseScatteringFactor());
            crystal.AddAtoms("B", 5, 0, 0, null, 0.1975, 0.5, 0.5, 1, new DiffuseScatteringFactor());
        }
        else if (name.Contains("Al2O3"))
        {
            crystal = new Crystal((0.47657, 0.47657, 1.301, Math.PI / 2, Math.PI / 2, Math.PI * 2 / 3), 460, "Al2O3", Color.Violet);

            crystal.AddAtoms("Al", 13, 0, 0, null, 0, 0, 0.352, 1, new DiffuseScatteringFactor());
            crystal.AddAtoms("O", 8, 0, 0, null, 0.306, 0, 0.25, 1, new DiffuseScatteringFactor());
        }
        else
        {
            crystalControl1.Enabled = true;
            return;
        }

        crystalControl1.Crystal = crystal;
        crystalControl1.Enabled = false;

        getProfile();

    }

    private void radioButtonDirectSpotMode_CheckedChanged(object sender, EventArgs e)
    {
        FormMain.FormProperty.DetectorCoordinates = DetectorCoordinates;

        var jp = Thread.CurrentThread.CurrentUICulture.ToString().Contains("ja");
        if (DetectorCoordinates == FormProperty.DetectorCoordinatesEnum.DirectSpot)
        {
            if (jp)
            {
                checkBoxCameraLength.Text = "カメラ長1";
                checkBoxPointX.Text = "ダイレクトスポット X";
                checkBoxPointY.Text = "ダイレクトスポット Y";
            }
            else
            {
                checkBoxCameraLength.Text = "Camera length 1";
                checkBoxPointX.Text = "Direct spot X";
                checkBoxPointY.Text = "Direct spot Y";
            }
        }
        else
        {
            if (jp)
            {
                checkBoxCameraLength.Text = "カメラ長2";
                checkBoxPointX.Text = "垂線の足 X";
                checkBoxPointY.Text = "垂線の足 Y";
            }
            else
            {
                checkBoxCameraLength.Text = "Camera length 2";
                checkBoxPointX.Text = "Foot X";
                checkBoxPointY.Text = "Foot Y";
            }

        }


    }

    private void numericBoxFittingRange_ValueChanged(object sender, EventArgs e)
    {
        if (IsSearching) return; // 261130Cl 追加
        getProfile();
    }
}

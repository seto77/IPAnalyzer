using Crystallography;
using MemoryPack;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq; // 261125Cl 追加: radioButtonChi_CheckedChanged で OfType/Any を使うため
using System.Threading.Tasks; //260712Cl 追加: Parallel.For 使用のため
using System.Windows.Forms;

namespace IPAnalyzer;

public partial class FormProperty : Crystallography.Controls.FormBase //260604Cl FormBase 継承に変更
{
    #region プロパティ、フィールド
    public FormMain formMain;

    public double WaveLength { set => waveLengthControl.WaveLength = value; get => waveLengthControl.WaveLength; }
    public string WaveLengthText { set => waveLengthControl.WaveLengthText = value; get => waveLengthControl.WaveLengthText; }
    public double CameraLength1 { set => numericBoxCameraLength1.Value = value; get => numericBoxCameraLength1.Value; }
    public string CameraLength1Text
    {
        set
        {
            if (double.TryParse(value, out var d)) numericBoxCameraLength1.Value = d; //260712Cl try/catch{} を TryParse に
        }
        get => numericBoxCameraLength1.Value.ToString();
    }
    public double CameraLength2 { set => numericBoxCameraLength2.Value = value; get => numericBoxCameraLength2.Value; }

    public PointD DirectSpotPosition
    {
        set
        {
            if (SkipEvent)
            {
                numericBoxDirectSpotPositionX.Value = value.X;
                numericBoxDirectSpotPositionY.Value = value.Y;
            }
            else
            {
                SkipEvent = true;
                numericBoxDirectSpotPositionX.Value = value.X;
                numericBoxDirectSpotPositionY.Value = value.Y;
                SkipEvent = false;
                DetectorParameters_Changed(numericBoxDirectSpotPositionX, new EventArgs());
            }
        }
        get => new(numericBoxDirectSpotPositionX.Value, numericBoxDirectSpotPositionY.Value);
    }

    public PointD FootPosition
    {
        set
        {
            if (SkipEvent)
            {
                numericBoxFootPositionX.Value = value.X;
                numericBoxFootPositionY.Value = value.Y;
            }
            else
            {
                SkipEvent = true;
                numericBoxFootPositionX.Value = value.X;
                numericBoxFootPositionY.Value = value.Y;
                SkipEvent = false;
                DetectorParameters_Changed(numericBoxFootPositionX, new EventArgs());
            }
        }
        get => new(numericBoxFootPositionX.Value, numericBoxFootPositionY.Value);
    }

    public double DetectorPixelSizeX { set => numericBoxPixelSizeX.Value = value; get => numericBoxPixelSizeX.Value; }
    public double DetectorPixelSizeY { set => numericBoxPixelSizeY.Value = value; get => numericBoxPixelSizeY.Value; }
    public double DetectorPixelKsi { set => numericBoxPixelKsi.Value = value; get => numericBoxPixelKsi.Value; }
    public double DetectorPixelKsiRadians { set => numericBoxPixelKsi.RadianValue = value; get => numericBoxPixelKsi.RadianValue; }

    public double DetectorTiltTau { set => numericBoxTiltTau.Value = value; get => numericBoxTiltTau.Value; }
    public double DetectorTiltTauRadian { set => numericBoxTiltTau.RadianValue = value; get => numericBoxTiltTau.RadianValue; }

    public double DetectorTiltPhi { set => numericBoxTiltPhi.Value = value; get => numericBoxTiltPhi.Value; }
    public double DetectorTiltPhiRadian { set => numericBoxTiltPhi.RadianValue = value; get => numericBoxTiltPhi.RadianValue; }

    public Matrix3D DetectorRotation { get; set; } = Matrix3D.IdentityMatrix;
    public Matrix3D DetectorRotationInv { get; set; } = Matrix3D.IdentityMatrix;

    public enum DetectorCoordinatesEnum { DirectSpot, Foot }
    public DetectorCoordinatesEnum DetectorCoordinates
    {
        set
        {
            if (value == DetectorCoordinatesEnum.DirectSpot)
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
        get
        {
            if (radioButtonDirectSpotMode.Checked)
                return DetectorCoordinatesEnum.DirectSpot;
            else
                return DetectorCoordinatesEnum.Foot;
        }
    }

    public double StartAngle { set; get; } = 1;
    public double EndAngle { set; get; } = 30;
    public double StepAngle { set; get; } = 0.01;
    public double StartLength { set; get; } = 1;
    public double EndLength { set; get; } = 30;
    public double StepLength { set; get; } = 0.01;
    public double StartDspacing { set; get; } = 0.5;
    public double EndDspacing { set; get; } = 5;
    public double StepDspacing { set; get; } = 0.005;
    public double SectorRadiusD { set; get; } = 1.5;
    public double SectorRadiusDRange { set; get; } = 0.01;
    public double SectorRadiusTheta { set; get; } = 20;
    public double SectorRadiusThetaRange { set; get; } = 0.1;
    public double SectorAngle { set; get; } = 0.05;

    public bool MaintainImageRange { set => checkBoxMaintainImageRange.Checked = value; get => checkBoxMaintainImageRange.Checked; }
    public bool MaintainImageContrast { set => checkBoxMaintainImageContrast.Checked = value; get => checkBoxMaintainImageContrast.Checked; }

    public bool ImageName_FileName { set => radioButtonImageName_FileName.Checked = value; get => radioButtonImageName_FileName.Checked; }
    public bool ImageName_LastFolderPlusFileName { set => radioButtonImageName_LastFolderPlusFilename.Checked = value; get => radioButtonImageName_LastFolderPlusFilename.Checked; }
    public bool ImageName_FullPath { set => radioButtonImageName_FullPath.Checked = value; get => radioButtonImageName_FullPath.Checked; }


    public ImageTypeParameter[] ImageTypeParameters = new ImageTypeParameter[Enum.GetValues<Ring.ImageTypeEnum>().Length]; //260712Cl ジェネリック版に

    /// <summary>
    /// 261124Cl 追加: 形式ごとのパラメータを SMV→PXD、MCCD→FLA7000 へ一度だけ写したかどうか (レジストリに保存)。
    /// Crystallography 620d8f2 から Rigaku PXD は ImageTypeEnum.PXD (旧 SMV)、GE gel は FLA7000 (旧 MCCD) を返すようになったため、
    /// 旧版で保存した設定を新しい形式の欄へ引き継ぐ (作者決定 2026-11-24「一度だけ写す」)。FormMain.Registry の Read で行う。
    /// </summary>
    public bool ImageTypeParametersPxdGelMigrated = false;
    #endregion

    #region コンストラクタ、オープン、クローズ
    public FormProperty()
    {
        //260712Cl 削除: InitializeComponent 前はコントロール未生成・AutoScaleDimensions 未設定で無効な呼び出し
        //PerformAutoScale();

        InitializeComponent();
        HelpPage = "2-property-windows"; //260604Cl 追加

        PerformAutoScale();

        for (int i = 0; i < ImageTypeParameters.Length; i++)
            ImageTypeParameters[i] = new ImageTypeParameter();
    }
    private void FormProperty_FormClosing(object sender, FormClosingEventArgs e)
    {
        e.Cancel = true;
        Visible = false;
    }
    #endregion

    # region TabControl1のDrawItemイベントハンドラ
    private void tabControl1_DrawItem(object sender, DrawItemEventArgs e)
    {
        //対象のTabControlを取得
        TabPage page = (sender as TabControl).TabPages[e.Index];
        //タブページのテキストを取得
        var txt = page.Text;

        //StringFormatを作成
        //水平垂直方向の中央に、行が完全に表示されるようにする
        //260712Cl StringFormat と選択タブ用 new Font (旧: 未Dispose で毎描画リーク) を using 化。非選択時に無駄生成していた
        //         selectedBrush も選択時のみ生成に整理。
        using var sf = new StringFormat { LineAlignment = StringAlignment.Center, Alignment = StringAlignment.Center };
        sf.FormatFlags |= StringFormatFlags.LineLimit;

        //背景の描画
        using var backBrush = new SolidBrush(tabControl.SelectedIndex == e.Index ? page.BackColor : Color.DarkGray);
        e.Graphics.FillRectangle(backBrush, e.Bounds);

        //Textの描画
        if (tabControl.SelectedIndex == e.Index)
        {
            using var boldFont = new Font(page.Font, FontStyle.Bold);
            using var selectedBrush = new SolidBrush(Color.SteelBlue);
            e.Graphics.DrawString(txt, boldFont, selectedBrush, e.Bounds, sf);
        }
        else
        {
            using var foreBrush = new SolidBrush(page.ForeColor);
            e.Graphics.DrawString(txt, page.Font, foreBrush, e.Bounds, sf);
        }
    }
    #endregion

    #region comboBoxRectangleDirectionが変更された時のイベント
    private void comboBoxRectangleDirection_SelectedIndexChanged(object sender, EventArgs e)
    {
        formMain.Skip = true;
        switch ((string)comboBoxRectangleDirection.SelectedItem)
        {
            case "Full":
                numericUpDownRectangleAngle.Enabled = false;
                numericUpDownRectangleBand.Enabled = false;
                checkBoxRectangleIsBothSide.Enabled = false;
                break;
            case "Top":
                numericUpDownRectangleAngle.Enabled = false;
                numericUpDownRectangleBand.Enabled = true;
                checkBoxRectangleIsBothSide.Enabled = false;
                checkBoxRectangleIsBothSide.Checked = false;
                numericUpDownRectangleAngle.Value = 270;
                break;
            case "Bottom":
                numericUpDownRectangleAngle.Enabled = false;
                numericUpDownRectangleBand.Enabled = true;
                checkBoxRectangleIsBothSide.Enabled = false;
                checkBoxRectangleIsBothSide.Checked = false;
                numericUpDownRectangleAngle.Value = 90;
                break;
            case "Right":
                numericUpDownRectangleAngle.Enabled = false;
                numericUpDownRectangleBand.Enabled = true;
                checkBoxRectangleIsBothSide.Enabled = false;
                checkBoxRectangleIsBothSide.Checked = false;
                numericUpDownRectangleAngle.Value = 0;
                break;
            case "Left":
                numericUpDownRectangleAngle.Enabled = false;
                numericUpDownRectangleBand.Enabled = true;
                checkBoxRectangleIsBothSide.Enabled = false;
                checkBoxRectangleIsBothSide.Checked = false;
                numericUpDownRectangleAngle.Value = 180;
                break;
            case "Vertical":
                numericUpDownRectangleAngle.Enabled = false;
                numericUpDownRectangleBand.Enabled = true;
                checkBoxRectangleIsBothSide.Enabled = false;
                checkBoxRectangleIsBothSide.Checked = true;
                numericUpDownRectangleAngle.Value = 90;
                break;
            case "Horizontal":
                numericUpDownRectangleAngle.Enabled = false;
                numericUpDownRectangleBand.Enabled = true;
                checkBoxRectangleIsBothSide.Enabled = false;
                checkBoxRectangleIsBothSide.Checked = true;
                numericUpDownRectangleAngle.Value = 0;
                break;
            case "Free":
                numericUpDownRectangleAngle.Enabled = true;
                numericUpDownRectangleBand.Enabled = true;
                checkBoxRectangleIsBothSide.Enabled = true;
                numericUpDownRectangleAngle.Value = 0;
                break;
        }
        formMain.Skip = false;
        formMain.IntegralArea_Changed(new object(), new EventArgs());
    }
    #endregion

    bool IsSkipNumericUpDownInIntensity = false;

    #region radioButtonAngleModeが変更されたときのイベント
    public void radioButtonAngleMode_CheckedChanged(object sender, EventArgs e)
    {
        IsSkipNumericUpDownInIntensity = true;
        if (radioButtonConcentricAngle.Checked)
        {
            numericBoxConcentricStart.FooterText = numericBoxConcentricEnd.FooterText = numericBoxConcentricStep.FooterText = "°";
            numericBoxConcentricStart.Maximum = 360;
            numericBoxConcentricStart.DecimalPlaces = 3;
            //numericBoxConcentricStart.Increment = (decimal)1;
            numericBoxConcentricStart.Value = StartAngle;
            numericBoxConcentricEnd.Maximum = 180;
            numericBoxConcentricEnd.DecimalPlaces = 3;
            // numericBoxConcentricEnd.Increment = (decimal)1;
            numericBoxConcentricEnd.Value = EndAngle;
            numericBoxConcentricStep.Maximum = 180;
            numericBoxConcentricStep.Minimum = 0.001;
            numericBoxConcentricStep.DecimalPlaces = 3;
            //numericBoxConcentricStep.Increment = (decimal)0.001;
            numericBoxConcentricStep.Value = StepAngle;
        }
        else if (radioButtonConcentricLength.Checked)
        {
            numericBoxConcentricStart.FooterText = numericBoxConcentricEnd.FooterText = numericBoxConcentricStep.FooterText = "mm";
            numericBoxConcentricStart.Maximum = 10000;
            numericBoxConcentricStart.DecimalPlaces = 2;
            //numericBoxConcentricStart.Increment = (decimal)1;
            numericBoxConcentricStart.Value = StartLength;
            numericBoxConcentricEnd.Maximum = 10000;
            numericBoxConcentricEnd.DecimalPlaces = 2;
            //numericBoxConcentricEnd.Increment = (decimal)1;
            numericBoxConcentricEnd.Value = EndLength;
            numericBoxConcentricStep.Maximum = 10000;
            numericBoxConcentricStep.Minimum = 0.001;
            numericBoxConcentricStep.DecimalPlaces = 2;
            //numericBoxConcentricStep.Increment = (decimal)0.01;
            numericBoxConcentricStep.Value = StepLength;

        }
        else if (radioButtonConcentricDspacing.Checked)
        {
            numericBoxConcentricStart.FooterText = numericBoxConcentricEnd.FooterText = numericBoxConcentricStep.FooterText = "Å";

            numericBoxConcentricStart.Maximum = 10000;
            numericBoxConcentricStart.DecimalPlaces = 4;
            //numericBoxConcentricStart.Increment = (decimal)0.1;
            numericBoxConcentricStart.Value = StartDspacing;
            numericBoxConcentricEnd.Maximum = 10000;
            numericBoxConcentricEnd.DecimalPlaces = 4;
            //numericBoxConcentricEnd.Increment = (decimal)0.1;
            numericBoxConcentricEnd.Value = EndDspacing;
            numericBoxConcentricStep.Maximum = 10000;
            numericBoxConcentricStep.Minimum = 0.0001;
            numericBoxConcentricStep.DecimalPlaces = 4;
            //numericBoxConcentricStep.Increment = (decimal)0.0001;
            numericBoxConcentricStep.Value = StepDspacing;
        }
        IsSkipNumericUpDownInIntensity = false;
        formMain.IntegralArea_Changed(new object(), new EventArgs());
    }
    #endregion

    public void checkBoxThreshold_CheckedChanged(object sender, EventArgs e)
    {
        #region 261125Cl 変更前 (マスクの計算と Draw が混ざっていた。Draw は最大 2 回)
        //if (checkBoxThresholdMax.Checked)
        //{
        //    numericUpDownThresholdOfIntensityMax.Enabled = true;
        //    numericUpDownThresholdOfIntensityMax_ValueChanged(new object(), new EventArgs());
        //}
        //else
        //{
        //    numericUpDownThresholdOfIntensityMax.Enabled = false;
        //    Ring.IsThresholdOver = new bool[Ring.Intensity.Length];
        //    formMain.Draw();
        //}
        //
        //if (checkBoxThresholdMin.Checked)
        //{
        //    numericUpDownThresholdOfIntensityMin.Enabled = true;
        //    numericUpDownThresholdOfIntensityMin_ValueChanged(new object(), new EventArgs());
        //}
        //else
        //{
        //    numericUpDownThresholdOfIntensityMin.Enabled = false;
        //    Ring.IsThresholdUnder  = new bool[Ring.Intensity.Length];
        //    formMain.Draw();
        //}
        #endregion
        // 261125Cl 変更: 入力欄の有効・無効を切り替え、マスクの計算 (RecalcThresholdMasks) の後に 1 回だけ描画する
        numericUpDownThresholdOfIntensityMax.Enabled = checkBoxThresholdMax.Checked;
        numericUpDownThresholdOfIntensityMin.Enabled = checkBoxThresholdMin.Checked;
        RecalcThresholdMasks();
        formMain.RequestUnroll(); // 261130Cl 追加
        formMain.Draw();
    }

    /// <summary>
    /// 261125Cl 追加: しきい値マスク (Ring.IsThresholdOver/Under) を今の Ring.Intensity から計算し直す (描画はしない)。
    ///   上限・下限それぞれ、チェックがオンならマスクを計算し、オフなら全画素 false にする。
    ///   FormMain.FlipRotate_Pollalization_Background (補正後の強度で作り直す) と、しきい値欄・チェックの変更から呼ぶ
    /// </summary>
    // 261125Cl 変更: 上の説明を // から XML doc (summary) へ移した
    public void RecalcThresholdMasks()
    {
        var intensity = Ring.Intensity;

        if (checkBoxThresholdMax.Checked)
        {
            //260712Cl Math.Min(uint.MaxValue, x) は恒等の死んだガード。かつ Value=0 のとき (uint)0-1 が uint.MaxValue に
            //         ラップし閾値超え検出が全滅していた。double 化で -1 を正しく表現し (当時の n = T − 1 の式の説明。今は ≥ T / ≤ T で判定)、行独立の Parallel.For 化。
            // 261124Cl 変更: 判定を「強度 ≥ しきい値」にする (作者判断 2026-11-24 /ask, codex2 C29)。旧式 n < I (n = T - 1) は整数強度なら同じだが、
            //   小数の強度では T - 1 < I < T の画素まで除外していた。チェックボックスの表示「強度が右値以上」に合わせる
            // 261111Cl 変更: 区間 (Partitioner.Create) ごとの並列 + 内側の素のループ
            double n = (double)numericUpDownThresholdOfIntensityMax.Value;
            // 261125Cl 変更: 読込途中で前の画像の長さのまま呼ばれても範囲外にならないよう、長さを intensity に合わせてから、intensity.Length まで回す
            if (Ring.IsThresholdOver == null || Ring.IsThresholdOver.Length != intensity.Length)
                Ring.IsThresholdOver = new bool[intensity.Length];
            var over = Ring.IsThresholdOver;
            //Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(0, Ring.IsValid.Length), range => // 261125Cl 変更前
            Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(0, intensity.Length), range =>
            {
                for (int i = range.Item1; i < range.Item2; i++)
                    over[i] = intensity[i] >= n;
            });
        }
        else if (Ring.IsThresholdOver.Length == intensity.Length)
            Array.Clear(Ring.IsThresholdOver);
        else
            Ring.IsThresholdOver = new bool[intensity.Length];

        if (checkBoxThresholdMin.Checked)
        {
            //260712Cl double 化 (Ring.Intensity は double[])。全ピクセル走査を行独立の Parallel.For 化 (各要素は自 index の bool を書くだけ)
            // 261124Cl 変更: 判定を「強度 ≤ しきい値」にする (作者判断 2026-11-24 /ask, codex2 C29)。旧式 n > I (n = T + 1) は整数強度なら同じだが、
            //   小数の強度では T < I < T + 1 の画素まで除外していた。チェックボックスの表示「強度が右値以下」に合わせる
            // 261111Cl 変更: 区間 (Partitioner.Create) ごとの並列 + 内側の素のループ
            var n = (double)numericUpDownThresholdOfIntensityMin.Value;
            // 261125Cl 変更: 上の Max と同じく、長さを intensity に合わせてから intensity.Length まで回す
            if (Ring.IsThresholdUnder == null || Ring.IsThresholdUnder.Length != intensity.Length)
                Ring.IsThresholdUnder = new bool[intensity.Length];
            var under = Ring.IsThresholdUnder;
            //Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(0, Ring.IsValid.Length), range => // 261125Cl 変更前
            Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(0, intensity.Length), range =>
            {
                for (int i = range.Item1; i < range.Item2; i++)
                    under[i] = intensity[i] <= n;
            });
        }
        else if (Ring.IsThresholdUnder.Length == intensity.Length)
            Array.Clear(Ring.IsThresholdUnder);
        else
            Ring.IsThresholdUnder = new bool[intensity.Length];
    }

    private void checkBoxMaskEdge_CheckedChanged_1(object sender, EventArgs e) => formMain.IntegralArea_Changed(sender, e);

    private void numericUpDownThresholdOfIntensityMin_ValueChanged(object sender, EventArgs e)
    {
        #region 261125Cl 変更前 (計算は RecalcThresholdMasks へ移した)
        ////260712Cl double 化 (Ring.Intensity は double[])。全ピクセル走査を行独立の Parallel.For 化 (各要素は自 index の bool を書くだけ、Draw はループ後)
        ////var n = (double)numericUpDownThresholdOfIntensityMin.Value + 1;
        //// 261124Cl 変更: 判定を「強度 ≤ しきい値」にする (作者判断 2026-11-24 /ask, codex2 C29)。旧式 n > I (n = T + 1) は整数強度なら同じだが、
        ////   小数の強度では T < I < T + 1 の画素まで除外していた。チェックボックスの表示「強度が右値以下」に合わせる
        //var n = (double)numericUpDownThresholdOfIntensityMin.Value;
        ////Parallel.For(0, Ring.IsValid.Length, i => Ring.IsThresholdUnder[i] = n > Ring.Intensity[i]);
        //// 261111Cl 変更: 画素ごとにデリゲートを呼ぶ Parallel.For → 区間 (Partitioner.Create) ごとの並列 + 内側の素のループ (結果は同じ)
        //var under = Ring.IsThresholdUnder;
        //var intensity = Ring.Intensity;
        //Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(0, Ring.IsValid.Length), range =>
        //{
        //    for (int i = range.Item1; i < range.Item2; i++)
        //        //under[i] = n > intensity[i];
        //        under[i] = intensity[i] <= n; // 261124Cl 変更
        //});
        #endregion
        RecalcThresholdMasks(); // 261125Cl 変更

        formMain.RequestUnroll(); // 261130Cl 追加
        formMain.Draw();
    }

    private void numericUpDownThresholdOfIntensityMax_ValueChanged(object sender, EventArgs e)
    {
        #region 261125Cl 変更前 (計算は RecalcThresholdMasks へ移した)
        ////260712Cl Math.Min(uint.MaxValue, x) は恒等の死んだガード。かつ Value=0 のとき (uint)0-1 が uint.MaxValue に
        ////         ラップし閾値超え検出が全滅していた。double 化で -1 を正しく表現し、行独立の Parallel.For 化。
        ////double n = (double)numericUpDownThresholdOfIntensityMax.Value - 1;
        //// 261124Cl 変更: 判定を「強度 ≥ しきい値」にする (作者判断 2026-11-24 /ask, codex2 C29)。旧式 n < I (n = T - 1) は整数強度なら同じだが、
        ////   小数の強度では T - 1 < I < T の画素まで除外していた。チェックボックスの表示「強度が右値以上」に合わせる
        //double n = (double)numericUpDownThresholdOfIntensityMax.Value;
        ////Parallel.For(0, Ring.IsValid.Length, i => Ring.IsThresholdOver[i] = n < Ring.Intensity[i]);
        //// 261111Cl 変更: 上の Min と同じ (区間ごとの並列 + 内側の素のループ)
        //var over = Ring.IsThresholdOver;
        //var intensity = Ring.Intensity;
        //Parallel.ForEach(System.Collections.Concurrent.Partitioner.Create(0, Ring.IsValid.Length), range =>
        //{
        //    for (int i = range.Item1; i < range.Item2; i++)
        //        //over[i] = n < intensity[i];
        //        over[i] = intensity[i] >= n; // 261124Cl 変更
        //});
        #endregion
        RecalcThresholdMasks(); // 261125Cl 変更

        formMain.RequestUnroll(); // 261130Cl 追加
        formMain.Draw();
    }

    private void numericBoxIntegralProperty_ValueChanged(object sender, EventArgs e)
    {
        if (IsSkipNumericUpDownInIntensity) return;

        if (radioButtonConcentric.Checked)
        {//Concentricモードのとき
            //角度モードのとき
            if (radioButtonConcentricAngle.Checked)
            {
                StartAngle = numericBoxConcentricStart.Value;
                EndAngle = numericBoxConcentricEnd.Value;
                StepAngle = numericBoxConcentricStep.Value;
            }
            else if (radioButtonConcentricLength.Checked)
            {
                StartLength = numericBoxConcentricStart.Value;
                EndLength = numericBoxConcentricEnd.Value;
                StepLength = numericBoxConcentricStep.Value;
            }
            else if (radioButtonConcentricDspacing.Checked)
            {
                StartDspacing = numericBoxConcentricStart.Value;
                EndDspacing = numericBoxConcentricEnd.Value;
                StepDspacing = numericBoxConcentricStep.Value;
            }
        }
        else if (radioButtonRadial.Checked)
        {//Radialモードのとき
            if (radioButtonRadialAngle.Checked)
            {
                SectorRadiusTheta = numericBoxRadialRadius.Value;
                SectorRadiusThetaRange = numericBoxRadialRange.Value;
            }
            else
            {
                SectorRadiusD = numericBoxRadialRadius.Value;
                SectorRadiusDRange = numericBoxRadialRange.Value;
            }
            SectorAngle = numericBoxRadialStep.Value;
        }
        formMain.IntegralArea_Changed(new object(), new EventArgs());
    }

    private void radioButtonRectangle_CheckedChanged(object sender, EventArgs e)
    {
        groupBoxRectangle.Enabled = radioButtonRectangle.Checked;
        groupBoxSector.Enabled = !radioButtonRectangle.Checked;
        formMain.IntegralArea_Changed(new object(), new EventArgs());
    }

    private void textBoxPixelSizeX_TextChanged(object sender, EventArgs e) => formMain.Draw();

    private void numericUpDownManualSpotSize_ValueChanged(object sender, EventArgs e)
    {
        textBoxManualSpotSize.Text = Math.Pow(2, (double)numericUpDownManualSpotSize.Value).ToString();
    }

    private void textBoxManualSpotSize_TextChanged(object sender, EventArgs e)
    {
        //260712Cl キーストローク毎に例外を投げ得る try/catch を float.TryParse に置換 (失敗時 64 のフォールバックは維持)
        if (float.TryParse(textBoxManualSpotSize.Text, out var size))
        {
            formMain.SpotsSize = size;
            formMain.toolStripComboBoxManualSpotSize.Text = textBoxManualSpotSize.Text;
        }
        else
            formMain.SpotsSize = 64;
    }

    #region 読み込まれたイメージごとのPropertyの設定、保存
    /// <summary>
    /// 読み込まれたイメージタイプごとに中心位置、波長、フィルム距離などをPropertyに設定する. 
    /// renewEnergyは、入射X線波長を更新するかどうかを決めるフラグ. hdfのようにファイルにエネルギー値が埋め込まれている場合への対応。
    /// </summary>
    /// <param name="s"></param>
    public void SetParameterFromImageType(Ring.ImageTypeEnum imageType, bool resetZooom=true, bool renewWavelength = true)
    {
        //260712Cl 重複していた formMain.Skip = true; の1回目を削除
        int i = (int)imageType;
        ImageTypeParameter p = ImageTypeParameters[i];
        formMain.Skip = true;

        radioButtonFlatPanel.Checked = p.CameraMode == IntegralProperty.CameraEnum.FlatPanel;
        radioButtonGandlfi.Checked = p.CameraMode == IntegralProperty.CameraEnum.Gandolfi;

        numericBoxGandlfiRadius.Value = p.GandolfiRadius;

        CameraLength1 = p.CameraLength;
        numericBoxPixelSizeX.Value = p.PixelSizeX;
        numericBoxPixelSizeY.Value = p.PixelSizeY;
        numericBoxPixelKsi.RadianValue = p.PixelKsi;
        numericBoxTiltPhi.RadianValue = p.Phi;
        numericBoxTiltTau.RadianValue = p.Tau;

        waveLengthControl.WaveSource = p.WaveSource;
        waveLengthControl.XrayWaveSourceElementNumber = p.XrayWaveSourceElementNumber;
        waveLengthControl.XrayWaveSourceLine = p.XrayLine;
        if (renewWavelength && waveLengthControl.XrayWaveSourceElementNumber == 0)
        {
            waveLengthControl.Energy = p.ElectronAccVoltage;
            waveLengthControl.WaveLength = p.WaveLength;
        }

        formMain.flipHorizontallyToolStripMenuItem.Checked = ImageTypeParameters[i].FlipHorizontally;
        formMain.flipVerticallyToolStripMenuItem.Checked = ImageTypeParameters[i].FlipVertically;
        formMain.toolStripComboBoxRotate.SelectedIndex = ImageTypeParameters[i].Rotation;

        // 261125Cl 変更: 中心の設定を Skip の区間へ移した。旧は FlipRotate の後に設定していたので、偏光補正オンのときは
        //   setter → DetectorParameters_Changed → FlipRotate_Pollalization_Background でもう 1 回補正が走っていた (1 回目は古い中心・古い IP で無駄)。
        //   Skip 中は DetectorParameters_Changed の中の IntegralArea_Changed と FlipRotate_Pollalization_Background が何もせず戻り、足の位置の計算だけが行われる。
        //   補正 (Ring.CorrectPolarization) は Ring.IP (= formMain.IP) の中心・カメラ長・ピクセルサイズ・傾きを使うので、
        //   FlipRotate の前に SetIntegralProperty で IP を新しい値にしてから 1 回だけ補正する (旧の 2 回目と同じ結果)
        DirectSpotPosition = new PointD(p.CenterPosX, p.CenterPosY);

        formMain.Skip = false;
        formMain.SetIntegralProperty(); // 261125Cl 追加
        formMain.FlipRotate_Pollalization_Background(resetZooom);

        //DirectSpotPosition = new PointD(p.CenterPosX, p.CenterPosY); // 261125Cl 変更前 (上の Skip の区間へ移動)
    }

    /// <summary>
    /// 現在の読み込まれているイメージタイプごとに、パラメータを保存する。
    /// </summary>
    public void SaveParameterForEachImageType(Ring.ImageTypeEnum imageType)
    {
        formMain.SetIntegralProperty();

        int i = (int)imageType;

        ImageTypeParameters[i].CameraMode = radioButtonFlatPanel.Checked ? IntegralProperty.CameraEnum.FlatPanel : IntegralProperty.CameraEnum.Gandolfi;

        ImageTypeParameters[i].CenterPosX = formMain.IP.CenterX;
        ImageTypeParameters[i].CenterPosY = formMain.IP.CenterY;
        ImageTypeParameters[i].CameraLength = formMain.IP.FilmDistance;
        ImageTypeParameters[i].PixelSizeX = formMain.IP.PixSizeX;
        ImageTypeParameters[i].PixelSizeY = formMain.IP.PixSizeY;
        ImageTypeParameters[i].PixelKsi = formMain.IP.ksi;
        ImageTypeParameters[i].Phi = formMain.IP.phi;
        ImageTypeParameters[i].Tau = formMain.IP.tau;

        ImageTypeParameters[i].WaveLength = formMain.IP.WaveLength;

        ImageTypeParameters[i].XrayLine = waveLengthControl.XrayWaveSourceLine;
        ImageTypeParameters[i].XrayWaveSourceElementNumber = waveLengthControl.XrayWaveSourceElementNumber;
        ImageTypeParameters[i].ElectronAccVoltage = waveLengthControl.Energy;

        ImageTypeParameters[i].WaveSource = waveLengthControl.WaveSource;

        ImageTypeParameters[i].FlipHorizontally = formMain.flipHorizontallyToolStripMenuItem.Checked;
        ImageTypeParameters[i].FlipVertically = formMain.flipVerticallyToolStripMenuItem.Checked;

        ImageTypeParameters[i].Rotation = formMain.toolStripComboBoxRotate.SelectedIndex;

        ImageTypeParameters[i].GandolfiRadius = formMain.IP.GandolfiRadius;

    }
    #endregion

    private void numericUpDownRectangleAngle_ValueChanged(object sender, EventArgs e) => formMain.IntegralArea_Changed(sender, e);

    private void numericUpDownRectangleBand_ValueChanged(object sender, EventArgs e) => formMain.IntegralArea_Changed(sender, e);

    private void checkBoxRectangleIsBothSide_CheckedChanged(object sender, EventArgs e) => formMain.IntegralArea_Changed(sender, e);

    private void checkBoxManualMaskMode_CheckedChanged(object sender, EventArgs e)
    {
        formMain.toolStripMenuItemMaskSpotsManual.Checked = checkBoxManualMaskMode.Checked;
        formMain.toolStripButtonManualSpotMode.Checked = checkBoxManualMaskMode.Checked;
        groupBoxManualMode.Enabled = checkBoxManualMaskMode.Checked;
    }

    #region 検出器のパラメータが変更されたとき

    public bool SkipEvent = false;

    /// <summary>
    /// 検出器のパラメータが変更されたときのイベント
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    public void DetectorParameters_Changed(object sender, EventArgs e)
    {
        // 261125Cl 変更: 本体を ApplyDetectorParameters へ移した。ここでは「sender が偏光補正の係数に効くコントロールか」だけを判定する。
        //   旧は領域更新 (IntegralArea_Changed) の後に偏光補正 (FlipRotate_Pollalization_Background) を呼び、補正の末尾でもう 1 回領域更新していたので、
        //   偏光補正オンでは SetInsideArea・SetMask・Draw が 2 回走っていた。今は補正側が末尾の領域更新まで走ったら呼び出し側では呼ばない (1 回)
        //   判定に使うコントロールは 261124Cl の判定と同じ 11 個
        bool affectsPolarization = sender is Crystallography.Controls.NumericBox b
            && (b == numericBoxDirectSpotPositionX || b == numericBoxDirectSpotPositionY
             || b == numericBoxFootPositionX || b == numericBoxFootPositionY
             || b == numericBoxCameraLength1 || b == numericBoxCameraLength2
             || b == numericBoxPixelSizeX || b == numericBoxPixelSizeY || b == numericBoxPixelKsi
             || b == numericBoxTiltTau || b == numericBoxTiltPhi);
        ApplyDetectorParameters(refreshPolarization: affectsPolarization);

        #region 261125Cl 変更前 (ApplyDetectorParameters へ移動)
        //if (SkipEvent) return;

        //#region 幾何学考察
        ////検出器の回転行列は以下の行列である.
        //// cosφ^2 (1-cosτ) + cosτ , cosφ sinφ (1-cosτ)     ,  sinφ sinτ
        //// cosφ sinφ (1-cosτ)     , sinφ^2 (1-cosτ) + cosτ , -cosφ sinτ
        //// -sinφ sinτ             , cosφ sinτ              , cosτ
        ////ダイレクトスポット (0,0,0), サンプル位置 (0,0, C1)として、
        ////検出器平面の方程式は
        //// sinφ * sinτ * X - cosφ * sinτ * Y + cosτ * Z = 0 となる。
        ////サンプルから検出器平面におろした垂線の足の空間座標をFとすれば
        //// F =(C1 * cosτ * sinτ * sinφ, -C1 * cosτ * sinτ * cosφ, -C1 + C1 * cosτ * cosτ)
        ////この垂線の足を逆回転して、傾いていないときの座標F'は、
        //// F' = (C1 * sinφ * sinτ, -C1 * cosφ * sinτ)
        //// これをdirect spotからのピクセル座標F''で考えれば、
        //// F'' = C1 *( (sinφ * sinτ + cosφ * sinτ * tanξ) / PixX, - cosφ * sinτ / PixY)
        //#endregion

        //SkipEvent = true;
        //double tau = numericBoxTiltTau.RadianValue, phi = numericBoxTiltPhi.RadianValue, ksi = numericBoxPixelKsi.RadianValue;

        //double CosTau = Math.Cos(tau), SinTau = Math.Sin(tau);
        //double CosPhi = Math.Cos(phi), CosPhiSquare = CosPhi * CosPhi;
        //double SinPhi = Math.Sin(phi), SinPhiSquare = SinPhi * SinPhi;

        //DetectorRotation = new Matrix3D(
        // CosPhiSquare * (1 - CosTau) + CosTau, CosPhi * SinPhi * (1 - CosTau), -SinPhi * SinTau,
        // CosPhi * SinPhi * (1 - CosTau), SinPhiSquare * (1 - CosTau) + CosTau, CosPhi * SinTau,
        // SinPhi * SinTau, -CosPhi * SinTau, CosTau
        // );

        //DetectorRotationInv = DetectorRotation.Inverse();

        //var c1 = radioButtonDirectSpotMode.Checked ? numericBoxCameraLength1.Value : numericBoxCameraLength2.Value / CosTau;
        //double realX = c1 * SinPhi * SinTau, realY = -c1 * CosPhi * SinTau;
        //var fx = (realX - realY * Math.Tan(ksi)) / numericBoxPixelSizeX.Value;
        //var fy = realY / numericBoxPixelSizeY.Value;
        //if (radioButtonDirectSpotMode.Checked)
        //{
        //    numericBoxCameraLength2.Value = c1 * CosTau;
        //    FootPosition = DirectSpotPosition + new PointD(fx, fy);
        //}
        //else
        //{
        //    numericBoxCameraLength1.Value = c1;
        //    DirectSpotPosition = FootPosition - new PointD(fx, fy);
        //}
        //SkipEvent = false;

        //formMain.IntegralArea_Changed(new object(), new EventArgs());

        ////偏光補正がチェックされており、再計算が必要な場合の対処
        //if (checkBoxCorrectPolarization.Checked)
        //    if (sender is Crystallography.Controls.NumericBox b)
        //    {
        //        //再計算が必要なパラメータかどうかを判断
        //        //if (b.Name.Contains("Center") || b.Name.Contains("CameraLength") || b.Name.Contains("PixelSize")
        //        //       || b.Name.Contains("PixelSize") || b.Name.Contains("TiltCorrection"))
        //        // 261124Cl 変更: "Center" "TiltCorrection" はどのコントロール名にも一致せず、中心・傾斜・ξ を変えても偏光補正が更新されなかった。
        //        //   名前の部分一致をやめ、補正係数 (Ring.CorrectPolarization) が使う量を持つ実コントロールで判定する
        //        if (b == numericBoxDirectSpotPositionX || b == numericBoxDirectSpotPositionY
        //            || b == numericBoxFootPositionX || b == numericBoxFootPositionY
        //            || b == numericBoxCameraLength1 || b == numericBoxCameraLength2
        //            || b == numericBoxPixelSizeX || b == numericBoxPixelSizeY || b == numericBoxPixelKsi
        //            || b == numericBoxTiltTau || b == numericBoxTiltPhi)
        //        {
        //            formMain.FlipRotate_Pollalization_Background(false);
        //        }
        //    }
        #endregion
    }

    /// <summary>
    /// 261125Cl 追加: 検出器のパラメータ (回転行列・カメラ長・直接点/足の位置) を導出し、積分領域を更新する。
    /// 個別の入力変更 (DetectorParameters_Changed) と、複数の値をまとめて書き込んだ後の一括反映 (Gandolfi の最適化など) で共用する。
    /// SkipEvent が true のときは何もしない。
    /// </summary>
    /// <param name="refreshPolarization">true かつ偏光補正オンなら、新しい幾何で偏光補正をやり直す (補正の末尾で領域更新も 1 回行う)</param>
    internal void ApplyDetectorParameters(bool refreshPolarization = false)
    {
        if (SkipEvent) return;

        #region 幾何学考察
        //検出器の回転行列は以下の行列である.
        // cosφ^2 (1-cosτ) + cosτ , cosφ sinφ (1-cosτ)     ,  sinφ sinτ
        // cosφ sinφ (1-cosτ)     , sinφ^2 (1-cosτ) + cosτ , -cosφ sinτ
        // -sinφ sinτ             , cosφ sinτ              , cosτ
        //ダイレクトスポット (0,0,0), サンプル位置 (0,0, C1)として、
        //検出器平面の方程式は
        // sinφ * sinτ * X - cosφ * sinτ * Y + cosτ * Z = 0 となる。
        //サンプルから検出器平面におろした垂線の足の空間座標をFとすれば
        // F =(C1 * cosτ * sinτ * sinφ, -C1 * cosτ * sinτ * cosφ, -C1 + C1 * cosτ * cosτ)
        //この垂線の足を逆回転して、傾いていないときの座標F'は、
        // F' = (C1 * sinφ * sinτ, -C1 * cosφ * sinτ)
        // これをdirect spotからのピクセル座標F''で考えれば、
        // F'' = C1 *( (sinφ * sinτ + cosφ * sinτ * tanξ) / PixX, - cosφ * sinτ / PixY)
        #endregion

        SkipEvent = true;
        try // 261125Cl 変更: 例外でも SkipEvent を戻す (旧は try/finally なし)
        {
            double tau = numericBoxTiltTau.RadianValue, phi = numericBoxTiltPhi.RadianValue, ksi = numericBoxPixelKsi.RadianValue;

            double CosTau = Math.Cos(tau), SinTau = Math.Sin(tau);
            double CosPhi = Math.Cos(phi), CosPhiSquare = CosPhi * CosPhi;
            double SinPhi = Math.Sin(phi), SinPhiSquare = SinPhi * SinPhi;

            DetectorRotation = new Matrix3D(
             CosPhiSquare * (1 - CosTau) + CosTau, CosPhi * SinPhi * (1 - CosTau), -SinPhi * SinTau,
             CosPhi * SinPhi * (1 - CosTau), SinPhiSquare * (1 - CosTau) + CosTau, CosPhi * SinTau,
             SinPhi * SinTau, -CosPhi * SinTau, CosTau
             );

            DetectorRotationInv = DetectorRotation.Inverse();

            var c1 = radioButtonDirectSpotMode.Checked ? numericBoxCameraLength1.Value : numericBoxCameraLength2.Value / CosTau;
            double realX = c1 * SinPhi * SinTau, realY = -c1 * CosPhi * SinTau;
            var fx = (realX - realY * Math.Tan(ksi)) / numericBoxPixelSizeX.Value;
            var fy = realY / numericBoxPixelSizeY.Value;
            if (radioButtonDirectSpotMode.Checked)
            {
                numericBoxCameraLength2.Value = c1 * CosTau;
                FootPosition = DirectSpotPosition + new PointD(fx, fy);
            }
            else
            {
                numericBoxCameraLength1.Value = c1;
                DirectSpotPosition = FootPosition - new PointD(fx, fy);
            }
        }
        finally
        {
            SkipEvent = false;
        }

        // 偏光補正をやり直す場合: 補正側が IP を新しい幾何に同期してから補正し、末尾で領域更新まで行ったら (true) ここでは呼ばない。
        //   補正側が早期に抜けたとき (false: Skip 中・画像データなし) は、従来どおり下で領域更新を 1 回呼ぶ (領域側のガードはそのまま)
        if (refreshPolarization && checkBoxCorrectPolarization.Checked
            && formMain.TryApplyImageCorrections(zoomReset: false, syncDetectorParameters: true))
            return;

        formMain.IntegralArea_Changed(new object(), new EventArgs());
    }
    #endregion

    private void numericUpDownSectorAngle_ValueChanged(object sender, EventArgs e) => formMain.IntegralArea_Changed(sender, e);

    private void checkBoxSaveFile_CheckedChanged(object sender, EventArgs e) => groupBoxSaveProfile.Enabled = checkBoxSaveFile.Checked;

    private void radioButtonRadial_CheckedChanged(object sender, EventArgs e)
    {
        groupBoxConcentric.Enabled = radioButtonConcentric.Checked;
        groupBoxRadial.Enabled = !radioButtonConcentric.Checked;
        formMain.IntegralArea_Changed(new object(), new EventArgs());
        formMain.toolStripMenuItemConcenctricIntegration.Checked = radioButtonConcentric.Checked;
        formMain.toolStripMenuItemRadialIntegration.Checked = radioButtonRadial.Checked;
    }
    public void radioButtonRadialAngle_CheckedChanged(object sender, EventArgs e)
    {
        IsSkipNumericUpDownInIntensity = true;
        numericBoxRadialStep.Value = SectorAngle;
        if (radioButtonRadialAngle.Checked)
        {
            labelDimensionRadial1.Text = labelDimensionRadial2.Text = "°";
            numericBoxRadialRadius.Value = SectorRadiusTheta;
            numericBoxRadialRange.Value = SectorRadiusThetaRange;
        }
        else
        {
            labelDimensionRadial1.Text = labelDimensionRadial2.Text = "Å";
            numericBoxRadialRadius.Value = SectorRadiusD;
            numericBoxRadialRange.Value = SectorRadiusDRange;
        }
        IsSkipNumericUpDownInIntensity = false;
        formMain.IntegralArea_Changed(new object(), new EventArgs());
    }

    private void checkBoxFixCenter_CheckedChanged(object sender, EventArgs e)
    {
        formMain.toolStripButtonFixCenter.Checked = checkBoxFixCenter.Checked;
        flowLayoutPanelFindCenterOption.Enabled = !checkBoxFixCenter.Checked;
    }

    private void checkBoxSendProfileToPDIndexer_CheckedChanged(object sender, EventArgs e)
    {
        groupBoxSendPDI.Enabled = checkBoxSendProfileToPDIndexer.Checked;

        formMain.toolStripMenuItemSendProfileToPDIndexer.Checked = checkBoxSendProfileToPDIndexer.Checked;
        formMain.toolStripMenuItemSendUnrolledImage.Enabled = checkBoxSendProfileToPDIndexer.Checked;
    }

    private void checkBoxSendUnrolledImageToPDIndexer_CheckedChanged(object sender, EventArgs e)
    {
        formMain.toolStripMenuItemSendUnrolledImage.Checked = checkBoxSendUnrolledImageToPDIndexer.Checked;
    }

    private void radioButtonManualSpot_CheckedChanged(object sender, EventArgs e)
    {
        flowLayoutPanelManualSpot.Enabled = radioButtonManualSpot.Checked;
        // groupBoxSpline.Enabled = radioButtonManualSpline.Checked; //260701Cl groupBoxSpline は flowLayoutPanelSpline に置換済みで未初期化のため NullReferenceException
        flowLayoutPanelSpline.Enabled = radioButtonManualSpline.Checked;
        numericBoxSplineWidth.Enabled = radioButtonManualSpline.Checked;
        formMain.toolStripComboBoxManualSpotSize.Visible = radioButtonManualSpot.Checked;
        formMain.manualMaskPoints.Clear();
        formMain.Draw();
    }

    private void numericUpDownSplineWidth_ValueChanged(object sender, EventArgs e)
    {
        if (formMain.IsUnrolledShown) return; // 261130Cl 追加: FilterTemporary は元画像の座標で使う
        formMain.setSpline();
        formMain.pseudoBitmap.FilterTemporary.Clear();
        formMain.pseudoBitmap.FilterTemporary.AddRange(formMain.splineTemp); //260712Cl List→List の AddRange は ToArray コピー不要
        formMain.Draw();
    }

    #region マスクボタン関連
    private void buttonMaskAll_Click(object sender, EventArgs e)
    {
        if (Ring.IsSpots.Length == 0) return;

        var text = (sender as Button).Name;

        if (text.Contains("All"))
            Array.Fill(Ring.IsSpots, true); //260712Cl 逐次代入を一括フィル化
        else if (text.Contains("Top"))
            MaskTop();
        else if (text.Contains("Bottom"))
            MaskBottom();
        else if (text.Contains("Left"))
            MaskLeft();
        else if (text.Contains("Right"))
            MaskRight();

        formMain.RequestUnroll(); // 261130Cl 追加
        formMain.Draw();
    }

    private void buttonInvertMask_Click(object sender, EventArgs e)
    {
        formMain.InvertMask();
    }

    public void MaskTop()
    {
        if (Ring.IsSpots.Length == 0) return;
        Array.Fill(Ring.IsSpots, true, 0, Ring.IsSpots.Length / 2); //260712Cl 一括フィル化
        formMain.RequestUnroll(); // 261130Cl 追加: マクロからも直接呼ばれる
    }
    public void MaskBottom()
    {
        if (Ring.IsSpots.Length == 0) return;
        Array.Fill(Ring.IsSpots, true, Ring.IsSpots.Length / 2, Ring.IsSpots.Length - Ring.IsSpots.Length / 2); //260712Cl 一括フィル化
        formMain.RequestUnroll(); // 261130Cl 追加: マクロからも直接呼ばれる
    }
    public void MaskLeft()
    {
        if (Ring.IsSpots.Length == 0) return;
        int width = Ring.SrcImgSize.Width;
        for (int h = 0; h < Ring.SrcImgSize.Height; h++) //260712Cl 内側ループを行ごとの一括フィルに
            Array.Fill(Ring.IsSpots, true, h * width, width / 2);
        formMain.RequestUnroll(); // 261130Cl 追加: マクロからも直接呼ばれる
    }
    public void MaskRight()
    {
        if (Ring.IsSpots.Length == 0) return;
        int width = Ring.SrcImgSize.Width;
        for (int h = 0; h < Ring.SrcImgSize.Height; h++) //260712Cl 内側ループを行ごとの一括フィルに
            Array.Fill(Ring.IsSpots, true, h * width + width / 2, width - width / 2);
        formMain.RequestUnroll(); // 261130Cl 追加: マクロからも直接呼ばれる
    }

    private void buttonUnmaskAll_Click(object sender, EventArgs e)
    {
        if (Ring.IsSpots.Length > 0)
            Array.Clear(Ring.IsSpots); //260712Cl 逐次代入を一括クリア化
        formMain.RequestUnroll(); // 261130Cl 追加
        formMain.Draw();
    }

    private void buttonSaveMask_Click(object sender, EventArgs e) => formMain.toolStripMenuItemSaveMask_Click(sender, e);

    #endregion

    Image chiImage;
    int lastChiPolarizationIndex = -1; // 261125Cl 追加: 前回の χ 基準方向での偏光補正の式の番号 (左右=0, 上下=1)。-1 は未計算 (初回は必ず再計算)
    private void radioButtonChi_CheckedChanged(object sender, EventArgs e)
    {
        // 261125Cl 追加: ラジオの切替では外れた側と入った側の両方で CheckedChanged が来るので、外れた側は無視して 1 回にする。
        //   外れた側の通知の時点で、入った側は既に Checked (WinForms は新しい側を Checked にしてから他を外す) なので、続けて入った側の通知が来る。
        //   同じグループに Checked が 1 つも無いとき (レジストリ読込で false だけが設定された場合など) は、後続の通知が来ないので従来どおり処理する
        if (sender is RadioButton { Checked: false } rb && rb.Parent != null && rb.Parent.Controls.OfType<RadioButton>().Any(r => r.Checked))
            return;

        chiImage ??= (Image)pictureBox1.Image.Clone();

        Image temp = (Image)chiImage.Clone();
        if (radioButtonChiCounterclockwise.Checked)
        {
            if (radioButtonChiRight.Checked)
                temp.RotateFlip(RotateFlipType.Rotate180FlipX);
            else if (radioButtonChiBottom.Checked)
                temp.RotateFlip(RotateFlipType.Rotate90FlipX);
            else if (radioButtonChiLeft.Checked)
                temp.RotateFlip(RotateFlipType.RotateNoneFlipX);
            else
                temp.RotateFlip(RotateFlipType.Rotate270FlipX);
        }
        else
        {
            if (radioButtonChiBottom.Checked)
                temp.RotateFlip(RotateFlipType.Rotate90FlipNone);
            else if (radioButtonChiLeft.Checked)
                temp.RotateFlip(RotateFlipType.Rotate180FlipNone);
            else if (radioButtonChiTop.Checked)
                temp.RotateFlip(RotateFlipType.Rotate270FlipNone);

        }
        var oldImage = pictureBox1.Image; //260712Cl 旧 Image を破棄 (ラジオ切替のたびに Clone した Bitmap がリークしていた。chiImage は別インスタンスなので安全)
        pictureBox1.Image = temp;
        oldImage?.Dispose();
        pictureBox1.Refresh();

        Ring.ChiRotation = radioButtonChiClockwise.Checked ? Ring.Rotation.Clockwise : Ring.Rotation.Counterclockwise;
        Ring.ChiDirection = Ring.Direction.Right;
        if (radioButtonChiBottom.Checked) Ring.ChiDirection = Ring.Direction.Bottom;
        else if (radioButtonChiLeft.Checked) Ring.ChiDirection = Ring.Direction.Left;
        else if (radioButtonChiTop.Checked) Ring.ChiDirection = Ring.Direction.Top;
        //formMain.IntegralArea_Changed(new object(), new EventArgs());
        // 261124Cl 変更: 偏光補正は χ 基準方向 (左右か上下か) で式が変わるので、方向を変えたときは原画像から補正をやり直す
        //   (FlipRotate_Pollalization_Background の最後で IntegralArea_Changed も呼ばれる)。回転向き (時計/反時計) だけの変更は従来どおり
        //if (checkBoxCorrectPolarization.Checked && (sender == radioButtonChiRight || sender == radioButtonChiLeft || sender == radioButtonChiTop || sender == radioButtonChiBottom))
        //    formMain.FlipRotate_Pollalization_Background(false);
        //else
        //    formMain.IntegralArea_Changed(new object(), new EventArgs()); // 261125Cl 変更前
        // 261125Cl 変更: 偏光補正の式の番号 (左右=0, 上下=1) が前回と同じ切替 (右↔左、上↔下) では補正をやり直さない (結果が同じ)。
        //   番号は偏光補正がオフでも覚えておく (オンにしたときの補正は、その時点のラジオから番号を決めるので食い違わない)
        int polarizationIndex = radioButtonChiRight.Checked || radioButtonChiLeft.Checked ? 0 : 1;
        bool polarizationIndexChanged = polarizationIndex != lastChiPolarizationIndex;
        lastChiPolarizationIndex = polarizationIndex;
        if (checkBoxCorrectPolarization.Checked && polarizationIndexChanged
            && (sender == radioButtonChiRight || sender == radioButtonChiLeft || sender == radioButtonChiTop || sender == radioButtonChiBottom))
            formMain.FlipRotate_Pollalization_Background(false);
        else
            formMain.IntegralArea_Changed(new object(), new EventArgs());
    }

    private void radioButtonFlatPanel_CheckedChanged(object sender, EventArgs e)
    {
        if (radioButtonFlatPanel.Checked)
        {
            groupBoxGandlfiRadius.Visible = false;
            radioButtonFootMode.Enabled = true;
        }
        else
        {
            groupBoxGandlfiRadius.Visible = true;
            radioButtonFootMode.Enabled = false;
            if (radioButtonFootMode.Checked)
            {
                radioButtonFootMode.Checked = false;
                radioButtonDirectSpotMode.Checked = true;
            }
        }
        DetectorParameters_Changed(SectorAngle, e);
    }

    #region Background関連
    private void buttonSetBackgroundImage_Click(object sender, EventArgs e)
    {
        if (Ring.Intensity != null && Ring.Intensity.Length > 0)
        {
            Ring.Background = [..Ring.IntensityOriginal];
            textBoxBackgroundImage.Text = formMain.FilePath + formMain.FileName;
        }
    }

    private void buttonClearBackgroundImage_Click(object sender, EventArgs e)
    {
        textBoxBackgroundImage.Text = "";
        Ring.Background=[];
        formMain.FlipRotate_Pollalization_Background();
    }

    private void NumericBoxBackgroundCoeff_ValueChanged(object sender, EventArgs e)
    {
        formMain.FlipRotate_Pollalization_Background();

    }

    #endregion Background関連

    private void checkBoxCorrectPolarization_CheckedChanged(object sender, EventArgs e) => formMain.FlipRotate_Pollalization_Background();

    private void radioButtonDirectSpotMode_CheckedChanged(object sender, EventArgs e)
    {
        if (radioButtonDirectSpotMode.Checked)
        {
            flowLayoutPanelDirectSpotMode.Enabled = true;
            flowLayoutPanelFootMode.Enabled = false;
        }
        else
        {
            flowLayoutPanelDirectSpotMode.Enabled = false;
            flowLayoutPanelFootMode.Enabled = true;
        }
        formMain.FormFindParameterBruteForce.DetectorCoordinates = DetectorCoordinates;
    }

    private void comboBoxScaleLineDivisions_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (SkipEvent) return;
        formMain.comboBoxScaleLine.SelectedIndex = comboBoxScaleLineDivisions.SelectedIndex;
    }

    private void colorControlScale2Theta_Load(object sender, EventArgs e) => formMain.Draw();

    private void trackBarScaleLineWidth_Scroll(object sender, EventArgs e) => formMain.Draw();

    private void checkBoxScaleLabel_CheckedChanged(object sender, EventArgs e) => formMain.Draw();

    private void groupBoxGandlfiRadius_Enter(object sender, EventArgs e)
    {

    }

    private void groupBoxSaveProfile_Enter(object sender, EventArgs e)
    {

    }

    private void groupBoxManualMode_Enter(object sender, EventArgs e)
    {

    }
}

#region ImageTypeParameterクラス
// Reg.RW 経由で配列まるごとレジストリに永続化するため [MemoryPackable]。
// フィールド順を変更すると保存済みの registry blob が読めなくなる (破壊的変更扱い)。
[MemoryPackable]
public partial class ImageTypeParameter
{
    public IntegralProperty.CameraEnum CameraMode = IntegralProperty.CameraEnum.FlatPanel;

    public double CenterPosX = 100, CenterPosY = 100;
    public double[] SourceParameters;
    public double CameraLength = 300;
    public double PixelSizeX = 0.1, PixelSizeY = 0.1, PixelKsi = 0.0;
    public double Tau = 0.0;
    public double Phi = 0.0;
    public double GandolfiRadius = 150;

    public WaveSource WaveSource = WaveSource.Xray;
    public int XrayWaveSourceElementNumber = 0;
    public XrayLine XrayLine = XrayLine.Ka;
    public double ElectronAccVoltage = 200;
    public double WaveLength = 0.04;

    public bool FlipHorizontally = false;
    public bool FlipVertically = false;

    /// <summary>
    /// イメージの回転. 0: 0度回転, 1: 90度回転, 2: 180度回転, 3: 270度回転
    /// </summary>
    public int Rotation = 0;
}
#endregion
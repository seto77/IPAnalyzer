using System;
using System.Drawing;
using System.ComponentModel;
using System.Windows.Forms;
using System.IO;
using System.Drawing.Drawing2D;
using Crystallography;
using System.Collections.Generic;
using System.Linq;//260413Cl 追加
using System.Threading;
using Crystallography.Controls;

namespace IPAnalyzer;

/// <summary>
/// FormCLandWL の概要の説明です。
/// </summary>
public partial class FormFindParameter : FormBase //260604Cl FormBase 継承に変更
{
    public FormCrystal formCrystal;
    int NumberOfDirection = 20;//計算する方向の数

    public int SelectedCrystalIndex = -1;
    public int SelectedPlaneIndex = -1;
    public bool IsPlaneSelected = false;

    public bool IsSkipTextChangeEvent = false;

    public float StartAngle;
    public double AngleScale;
    public double UpperX, LowerX;
    public double UpperY, LowerY;
    public double MaximalX, MinimalX;
    public double MaximalY, MinimalY;
    public Bitmap BmpMain, BmpIntensity, BmpAngle;
    public Graphics gMain, gAngle, gIntensity;
    public Point MouseRangeStart, MouseRangeEnd;
    public bool MouseRange = false;

    public bool IsBgPtSelected = false;
    public int SelectedBgPtIndex = -1;
    public int SelectedProfileIndex = -1;

    public double[] FilmDistance = new double[2];
    public double WaveLength, FilmDistanceDiscrepancy, AspectRatio, Ksi;

    public double FilmDistanceDev, WaveLengthDev, PixSizeXDev, PixSizeYDev, KsiDev;
    private bool pixelShapeFailed; // 261217Cl 追加 (N2-65): この精密化でピクセルの形を求められなかった (完了の表示で知らせる)
    private string refineStopReason; // 261217Cl 追加 (N2-122): 精密化を自動で止めた理由 (利用者の取り消しでは null)

    public int numSG;

    public Plane[] plane1, plane2;
    DiffractionProfile2[] dp = new DiffractionProfile2[2];
    public PeakFunction[] pf = new PeakFunction[2];
    public FormMain formMain;
    public static Crystal[] crystal = new Crystal[2];
    public static Crystal[] flexibleCrystal = new Crystal[2];

    public IntegralProperty IP = new();

    //260413Cl 追加: 現在のモードに応じた結晶配列を返すプロパティ
    private Crystal[] CurrentCrystals => checkBoxUseStandardCrystal.Checked ? crystal : flexibleCrystal;

    //260413Cl 追加: 描画で繰り返し使う Font を static readonly 化
    private static readonly Font TahomaFont8 = new("Tahoma", 8);
    private static readonly Font TahomaFont7 = new("Tahoma", 7);

    #region フィッティング時のオプション
    public int Division { get => (int)numericUpDownDivision.Value; set => numericUpDownDivision.Value = value; }
    public double BandWidthPercentage { get => (double)numericUpDownBandWidth.Value; set => numericUpDownBandWidth.Value = (decimal)value; }
    public double SearchRange { get => (double)numericUpDownSearchRange.Value; set => numericUpDownSearchRange.Value = (decimal)value; }
    public double ThresholdOfPeak { get => (double)numericUpDownThresholdOfPeak.Value; set => numericUpDownThresholdOfPeak.Value = (decimal)value; }
    public int Repetition { get => (int)numericUpDownRepitition.Value; set => numericUpDownRepitition.Value = value; }
    public bool SectorMode { get => radioButtonSector.Checked; set => radioButtonSector.Checked = value; }
    public bool RectangleMode { get => radioButtonRectangle.Checked; set => radioButtonRectangle.Checked = value; }
    public bool PeakDecomposition { get => checkBoxPeakDecomposition.Checked; set => checkBoxPeakDecomposition.Checked = value; }
    #endregion

    enum DrawingMode { Primary, Secondary, Both }


    

    //260413Cl コンストラクタのデザイナ生成コメントを整理
    public FormFindParameter()//260604Cl ブロック本体化 (HelpPage 設定のため)
    {
        InitializeComponent();
        HelpPage = "4-procedures"; //260605Cl 変更 (3-tools→4-procedures: 幾何学的パラメータ校正の手順ページへ)
    }



    //ロードされたとき
    private void FormCLandWL_Load(object sender, System.EventArgs e)
    {
        //まずメインウィンドウのパラメータに置き換える。
        numericTextBoxPrimaryFilmDistance.Text = formMain.FormProperty.CameraLength1Text;
        textBoxPixelSizeX.Value = formMain.FormProperty.numericBoxPixelSizeX.Value;
        textBoxPixelSizeY.Value = formMain.FormProperty.numericBoxPixelSizeY.Value;
        textBoxPixelKsi.Value = formMain.FormProperty.numericBoxPixelKsi.Value;
        textBoxWaveLength.Text = formMain.FormProperty.WaveLengthText;
        //numericTextBoxPrimaryFilmDistance.Text = formMain.formProperty.textBoxCameraLength.Text;
        textBoxTiltCorrectionPrimaryPhi.Value = formMain.FormProperty.numericBoxTiltPhi.Value;
        textBoxTiltCorrectionPrimaryTau.Value = formMain.FormProperty.numericBoxTiltTau.Value;
        numericalTextBoxPrimaryCenterPositionX.Value = numericTextBoxSecondaryCenterPositionX.Value = formMain.FormProperty.numericBoxDirectSpotPositionX.Value;
        numericTextBoxPrimaryCenterPositionY.Value = numericTextBoxSecondaryCenterPositionY.Value = formMain.FormProperty.numericBoxDirectSpotPositionY.Value;

        FilmDistance[0] = numericTextBoxPrimaryFilmDistance.Value;
        WaveLength = textBoxWaveLength.Value / 10;

        dp[0] = new DiffractionProfile2 { ColorARGB = pictureBoxPattern1.BackColor.ToArgb(), SourceProfile = null };
        dp[1] = new DiffractionProfile2 { ColorARGB = pictureBoxPattern2.BackColor.ToArgb(), SourceProfile = null };

        formCrystal = new FormCrystal();

        crystal[0] = new Crystal((0.5411102, 0.5411102, 0.5411102, Math.PI / 2, Math.PI / 2, Math.PI / 2), 523, "CeO2", Color.Violet);
        crystal[1] = new Crystal((0.5411102, 0.5411102, 0.5411102, Math.PI / 2, Math.PI / 2, Math.PI / 2), 523, "CeO2", Color.Violet);
        flexibleCrystal[0] = new Crystal((0, 0, 0, 0, 0, 0), 0, "", Color.Violet);
        flexibleCrystal[1] = new Crystal((0, 0, 0, 0, 0, 0), 0, "", Color.Violet);
        flexibleCrystal[0].Plane = [];
        flexibleCrystal[1].Plane = [];

        formCrystal.CrystalChanged(crystal[0]);
        formCrystal.Visible = false;

        groupBoxSecondaryImage.AllowDrop = true;
        groupBoxPrimaryImage.AllowDrop = true;
        groupBoxParameter.AllowDrop = true;

    }
    //クローズされたとき
    private void FormFindParameter_FormClosing(object sender, FormClosingEventArgs e)
    {
        e.Cancel = true;
        formMain.toolStripButtonFindParameter.Checked = false;
    }

    
    private void FormFindParameter_VisibleChanged(object sender, EventArgs e)
    {
        if (this.Visible)
        {
            //まずメインウィンドウのパラメータに置き換える。
            numericTextBoxPrimaryFilmDistance.Text = formMain.FormProperty.CameraLength1Text;
            textBoxPixelSizeX.Value = formMain.FormProperty.numericBoxPixelSizeX.Value;
            textBoxPixelSizeY.Value = formMain.FormProperty.numericBoxPixelSizeY.Value;
            textBoxPixelKsi.Value = formMain.FormProperty.numericBoxPixelKsi.Value;
            textBoxWaveLength.Text = formMain.FormProperty.WaveLengthText;
            textBoxTiltCorrectionSecondaryPhi.Value = textBoxTiltCorrectionPrimaryPhi.Value = formMain.FormProperty.numericBoxTiltPhi.Value;
            textBoxTiltCorrectionSecondaryTau.Value = textBoxTiltCorrectionPrimaryTau.Value = formMain.FormProperty.numericBoxTiltTau.Value;
            numericalTextBoxPrimaryCenterPositionX.Value = numericTextBoxSecondaryCenterPositionX.Value = formMain.FormProperty.numericBoxDirectSpotPositionX.Value;
            numericTextBoxPrimaryCenterPositionY.Value = numericTextBoxSecondaryCenterPositionY.Value = formMain.FormProperty.numericBoxDirectSpotPositionY.Value;
        }
    }

    private HorizontalAxis originalHorizontalAxis = HorizontalAxis.Angle;
    private bool IsConcentricMode = true;
    /// <summary>
    /// 直前の軸モード等を記憶したうえで、FindParameter用の軸モードにセットする
    /// </summary>
    private void setHorizontalMode()
    {
        if (formMain.FormProperty.radioButtonConcentric.Checked)
        {
            IsConcentricMode = true;
            if (formMain.FormProperty.radioButtonConcentricAngle.Checked)
                originalHorizontalAxis = HorizontalAxis.Angle;
            else if (formMain.FormProperty.radioButtonConcentricLength.Checked)
                originalHorizontalAxis = HorizontalAxis.Length;
            else if (formMain.FormProperty.radioButtonConcentricDspacing.Checked)
                originalHorizontalAxis = HorizontalAxis.d;
        }
        else
        {
            IsConcentricMode = false;
            if (formMain.FormProperty.radioButtonRadialAngle.Checked)
                originalHorizontalAxis = HorizontalAxis.Angle;
            else if(formMain.FormProperty.radioButtonRadialDspacing.Checked)
                originalHorizontalAxis = HorizontalAxis.d;
        }

        formMain.FormProperty.radioButtonConcentric.Checked = true;
        formMain.FormProperty.radioButtonConcentricLength.Checked = true;
    }
    /// <summary>
    /// 直前の軸モードに戻す
    /// </summary>
    private void resetHorizontalMode()
    {
        if (IsConcentricMode)
        {
            formMain.FormProperty.radioButtonConcentric.Checked = true;
            if (originalHorizontalAxis == HorizontalAxis.Angle)
                formMain.FormProperty.radioButtonConcentricAngle.Checked = true;
            else if (originalHorizontalAxis == HorizontalAxis.Length)
                formMain.FormProperty.radioButtonConcentricLength.Checked = true;
            else if (originalHorizontalAxis == HorizontalAxis.d)
                formMain.FormProperty.radioButtonConcentricDspacing.Checked = true;
        }
        else
        {
            formMain.FormProperty.radioButtonRadial.Checked = true;
            if (originalHorizontalAxis == HorizontalAxis.Angle)
                formMain.FormProperty.radioButtonRadialAngle.Checked = true;
            else if (originalHorizontalAxis == HorizontalAxis.d)
                formMain.FormProperty.radioButtonRadialDspacing.Checked = true;
        }
    }


    #region ピクチャーボックスでのマウス操作
    //マウスボタンが押されたとき
    private void pictureBoxMain_MouseDown(object sender, System.Windows.Forms.MouseEventArgs e)
    {
        PointD pt = ConvToRealCoord(e.X, e.Y);
        //Diffractionモード
        if (e.Button == MouseButtons.Left && e.Clicks == 1 && checkBoxUseStandardCrystal.Checked && buttonExecuteRefinements.Enabled)
        { //左シングルクリックはPlaneを選択モードに
            SearchPt(e.X, crystal);
            if (SelectedCrystalIndex >= 0 && SelectedPlaneIndex >= 0)
            {
                IsPlaneSelected = true;
                return;
            }
        }
        else if (!checkBoxUseStandardCrystal.Checked)
        {

            if (dp == null || dp[0] == null || dp[1] == null) return;
            if (e.Button == MouseButtons.Left && e.Clicks == 1)
            {
                SearchPt(e.X, flexibleCrystal);
                if (SelectedCrystalIndex >= 0 && SelectedPlaneIndex >= 0)
                {
                    IsPlaneSelected = true;
                    return;
                }
            }
            //if (e.Button == MouseButtons.Left & e.Clicks == 2)//何もないところでダブルクリックした場合
            if (e.Button == MouseButtons.Left && e.Clicks == 2)//260413Cl & → && 修正 //何もないところでダブルクリックした場合
            {
                int index = radioButton1.Checked ? 0 : 1;
                var p = new Plane { MillimeterCalc = pt.X };
                PointD tempPt = ConvToDspacing(pt, FilmDistance[index]);
                p.d = tempPt.X;
                p.SerchOption = PeakFunctionForm.PseudoVoigt;
                flexibleCrystal[index].Plane.Add(p);
                flexibleCrystal[index].Plane.Sort();
                for (int i = 0; i < flexibleCrystal[index].Plane.Count; i++)
                    flexibleCrystal[index].Plane[i].strHKL = "No." + (i+1).ToString();
                InitializeCrystalPlane(false);
                Fitting();
                return;
            }
            if (e.Button == MouseButtons.Right & e.Clicks == 1)
            {
                SearchPt(e.X, flexibleCrystal);
                if (SelectedCrystalIndex >= 0 && SelectedPlaneIndex >= 0)
                {
                    flexibleCrystal[SelectedCrystalIndex].Plane.RemoveAt(SelectedPlaneIndex);
                    flexibleCrystal[SelectedCrystalIndex].Plane.Sort();
                    for (int i = 0; i < flexibleCrystal[SelectedCrystalIndex].Plane.Count; i++)
                        flexibleCrystal[SelectedCrystalIndex].Plane[i].strHKL = "No." + (i+1).ToString();
                    InitializeCrystalPlane(false);
                    Fitting();
                    return;
                }
            }
           
            //formFitting.SetCheckedListBoxPlanes(false);
        }

        if (e.Button == MouseButtons.Right)
        {
            MouseRange = true;
            //MouseRangeStart = new Point(e.X, e.Y);
            MouseRangeStart = e.Location;//260413Cl
        }
    }


    private void pictureBoxMain_MouseUp(object sender, System.Windows.Forms.MouseEventArgs e)
    {//マウスボタンがあがったとき
        InitializeCrystalPlane(false);

        if (IsPlaneSelected)
        {
            IsPlaneSelected = false;

            if (checkBoxUseStandardCrystal.Checked)
            {
                flexibleCrystal[SelectedCrystalIndex].Plane.Sort();
                for (int i = 0; i < flexibleCrystal[SelectedCrystalIndex].Plane.Count; i++)
                    flexibleCrystal[SelectedCrystalIndex].Plane[i].strHKL = "No." + (i + 1).ToString();
            }

            InitializeCrystalPlane(false);
            Fitting();
        }
        else if (MouseRange)
        {
            MouseRange = false;
            //MouseRangeEnd = new Point(e.X, e.Y);
            MouseRangeEnd = e.Location;//260413Cl
            if (Math.Abs(MouseRangeEnd.X - MouseRangeStart.X) < 2 || Math.Abs(MouseRangeEnd.Y - MouseRangeStart.Y) < 2)
            {//選択範囲が小さかったら  
                //縮小
                LowerX = LowerX * 1.5f - UpperX * 0.5f;
                if (LowerX < 0) LowerX = 0;
                UpperX = UpperX * 1.5f - LowerX * 0.5f;
                if (UpperX > MaximalX) UpperX = MaximalX;
                LowerY = (int)(LowerY * 1.5f - UpperY * 0.5f + 0.5f);
                if (LowerY < 0) LowerY = 0;
                UpperY = (int)(UpperY * 1.5f - LowerY * 0.5f + 0.5f);
                if (UpperY > MaximalY) UpperY = MaximalY;
                InitializeCrystalPlane(false);
                Draw();
            }
            if (Math.Abs(MouseRangeEnd.X - MouseRangeStart.X) < 10 || Math.Abs(MouseRangeEnd.Y - MouseRangeStart.Y) < 10)
            {//中途半端に小さかったら
                MouseRange = false;
                pictureBoxMain.Refresh();
                return;
            }
            else
            {
                double xmax = ConvToRealCoord(Math.Max(MouseRangeStart.X, MouseRangeEnd.X), 1).X;
                double xmin = ConvToRealCoord(Math.Min(MouseRangeStart.X, MouseRangeEnd.X), 1).X;
                double ymin = ConvToRealCoord(1, Math.Max(MouseRangeStart.Y, MouseRangeEnd.Y)).Y;
                double ymax = ConvToRealCoord(1, Math.Min(MouseRangeStart.Y, MouseRangeEnd.Y)).Y;
                if (xmax > UpperX) xmax = UpperX;
                if (xmin < LowerX) xmin = LowerX;
                if (ymax > UpperY) ymax = UpperY;
                if (ymin < LowerY) ymin = LowerY;

                if (xmax - xmin < 0.05 || ymax - ymin < 3) return;
                LowerX = xmin; UpperX = xmax; LowerY = ymin; UpperY = ymax;
                Draw();
            }
        }
    }

    private void pictureBoxMain_MouseMove(object sender, System.Windows.Forms.MouseEventArgs e)
    {//マウスが動いたとき
        PointD pt = ConvToRealCoord(e.X, e.Y);

        
        if (IsPlaneSelected && e.Button == MouseButtons.Left)//Plane選択モードのとき
        {
            if (checkBoxUseStandardCrystal.Checked)//通常結晶モードのとき
            {

                if (SelectedCrystalIndex == 0)//Primaryを変更したとき
                    FilmDistance[0] = pt.X / Math.Tan(2 * Math.Asin(WaveLength / 2.0 / crystal[0].Plane[SelectedPlaneIndex].d));
                else//Secondaryを選択したとき
                    FilmDistance[1] = pt.X / Math.Tan(2 * Math.Asin(WaveLength / 2.0 / crystal[1].Plane[SelectedPlaneIndex].d));
                IsSkipTextChangeEvent = true;
                numericTextBoxPrimaryFilmDistance.Value = FilmDistance[0];
                IsSkipTextChangeEvent = false;

                Draw();

                return;
            }
            else//FlexibleCrystalのとき
            {
                if (SelectedCrystalIndex == 1 || SelectedCrystalIndex == 0)
                {
                    PointD tempPt = ConvToDspacing(pt, FilmDistance[SelectedCrystalIndex]);
                    flexibleCrystal[SelectedCrystalIndex].Plane[SelectedPlaneIndex].d = tempPt.X;
                    flexibleCrystal[SelectedCrystalIndex].Plane[SelectedPlaneIndex].MillimeterCalc = pt.X;
                    flexibleCrystal[SelectedCrystalIndex].Plane.Sort();
                    for (int i = 0; i < flexibleCrystal[SelectedCrystalIndex].Plane.Count; i++)
                        flexibleCrystal[SelectedCrystalIndex].Plane[i].strHKL = "No." + (i + 1).ToString();
                    Draw();
                }
                return;
            }
        }
        if (MouseRange)
        {//範囲選択モードのとき
            //MouseRangeEnd = new Point(e.X, e.Y);
            MouseRangeEnd = e.Location;//260413Cl
            pictureBoxMain.Refresh();
        }
    }
    #endregion

    /// <summary>
    /// 結晶面の限度を計算し、データグリッドビューの設定をおこなう
    /// </summary>
    /// <param name="DoesChangeCrystal"></param>
    private void InitializeCrystalPlane()
    {
        InitializeCrystalPlane(false);
    }
    /// <summary>
    /// 結晶面の限度を計算し、データグリッドビューの設定をおこなう
    /// </summary>
    /// <param name="DoesChangeCrystal"></param>
    private void InitializeCrystalPlane(bool DoesChangeCrystal)
    {
        if (MaximalX == 0) return;

        //260413Cl CurrentCrystals プロパティ経由に置換
        var cry = CurrentCrystals;
        if (checkBoxUseStandardCrystal.Checked)//通常結晶モードのとき
        {
            for (int i = 0; i < 2; i++)
            {
                double Maximal2Theta = Math.Atan(MaximalX / FilmDistance[i]);
                double d_limit = WaveLength / 2 / Math.Sin(Maximal2Theta / 2);
                if (d_limit > 0 && !double.IsInfinity(d_limit))
                    cry[i].SetPlanes(1000, d_limit, true, true, true, false, HorizontalAxis.Length, 0, 0);
            }
        }

        //datagridviewを設定する
        int n = cry[0].Plane.Count < cry[1].Plane.Count ? 1 : 0;
        //すでにリストにある場合はチェックボックスの内容だけを保持して初期化
        //if (DoesChangeCrystal == false)
        if (!DoesChangeCrystal)//260413Cl
        {
            if (dataGridView.Rows.Count > 0)
            {
                if (dataGridView.Rows.Count > cry[n].Plane.Count)
                    for (int i = dataGridView.Rows.Count - 1; i >= cry[n].Plane.Count; i--)
                        dataGridView.Rows.RemoveAt(i);
                else
                    for (int i = dataGridView.Rows.Count; i < cry[n].Plane.Count; i++)
                        dataGridView.Rows.Add(i + 1, cry[n].Plane[i].strHKL, false, 0, false, 0);
            }
            else
                for (int i = 0; i < cry[n].Plane.Count; i++)
                    dataGridView.Rows.Add(i + 1, cry[n].Plane[i].strHKL, false, 0, false, 0);
        }
        else
        {
            dataGridView.Rows.Clear();
            for (int i = 0; i < cry[n].Plane.Count; i++)
                dataGridView.Rows.Add(i + 1, cry[n].Plane[i].strHKL, false, 0, false, 0);
        }
    }




    #region 座標変換関係
    private PointF ConvToPicBoxCoord(double angle, double intensity)
    {//プロファイル座標をピクチャーボックスの座標系に変換
        if (UpperY - LowerY == 0) return new PointF(0, 0);
        return new PointF((float)((pictureBoxMain.Width - 40) / (UpperX - LowerX) * (angle - LowerX)) + 40,
            (float)(pictureBoxMain.Height - 20 - (pictureBoxMain.Height - 20) / (UpperY - LowerY) * (intensity - LowerY)));
    }
    private PointF ConvToPicBoxCoord(PointD p)
    {//ピクチャーボックスの座標系に変換
        if (UpperY - LowerY == 0) return new PointF(0, 0);
        return new PointF((float)((pictureBoxMain.Width - 40) / (UpperX - LowerX) * (p.X - LowerX)) + 40,
            (float)(pictureBoxMain.Height - 20 - (pictureBoxMain.Height - 20) / (UpperY - LowerY) * (p.Y - LowerY)));
    }
    private PointD ConvToRealCoord(int x, int y)
    {//マウス座標をオリジナルの座標系に変換
        return new PointD(
            (double)(x - 40) / (pictureBoxMain.Width - 40) * (UpperX - LowerX) + LowerX,
            (double)(pictureBoxMain.Height - y - 20) / (pictureBoxMain.Height - 20) * (UpperY - LowerY) + LowerY);
    }

    private PointD ConvToDspacing(PointD pt, double fd)
    {//プロファイル座標の横軸をd値に変換( 縦軸はそのまま)
            pt.X =   WaveLength / 2 / Math.Sin(Math.Atan2(pt.X,fd)/2) ;
        return pt;
    }

    #endregion

    #region 描画関係の関数
    //メインウィンドウ全体の描画

    public void Draw(object sender, System.EventArgs e)
    {
        Draw();
    }

    //260413Cl delegate drawCallBack 廃止 → Action に置換
    public void Draw()
    {
        if (this.InvokeRequired)//別スレッドから呼び出されたとき Invokeして呼びなおす
        {
            //drawCallBack d = new drawCallBack(Draw);
            //this.Invoke(d, null);
            this.Invoke(Draw);//260413Cl
            return;
        }

        if (pictureBoxMain.Width <= 0 || pictureBoxMain.Height <= 0)
            return;

        if (crystal[0] == null || dp[0] == null)
            return;

        if (crystal[0].Plane == null && crystal[1].Plane == null)
            InitializeCrystalPlane(false);

        //260413Cl 前回の gMain を破棄
        gMain?.Dispose();
        var previousBmp = BmpMain; // 261111Cl 追加
        BmpMain = new Bitmap(pictureBoxMain.Width, pictureBoxMain.Height);
        // 261111Cl 追加: 描画のたびに作る Bitmap の古いものを破棄していなかった。PictureBox が表示中のものは、DrawPictureBoxes で差し替えた後に破棄する
        if (previousBmp != null && !ReferenceEquals(previousBmp, pictureBoxMain.Image))
            previousBmp.Dispose();
        gMain = Graphics.FromImage(BmpMain);
        gMain.SmoothingMode = SmoothingMode.AntiAlias;
        gMain.Clear(Color.White);
        DrawPictureBoxes();
    }

    //ピクチャーボックスの描画
    private void DrawPictureBoxes()
    {
        //if (flowLayoutPanelEachPeaks.Visible == false)
        if (!flowLayoutPanelEachPeaks.Visible)//260413Cl
        {
            DrawProfile_Original();//オリジナルプロファイル
            DrawProfile_diffraction();//各種ピーク位置描画
            DrawProfile_Fitting();//フィッティング曲線
            DrawGradiation();//目盛りの描画

            //pictureBoxMain.Image = BmpMain;
            var shownImage = pictureBoxMain.Image; // 261111Cl 変更: 差し替えた後に、それまで表示していた (この画面で作った) Bitmap を破棄
            pictureBoxMain.Image = BmpMain;
            if (shownImage != null && !ReferenceEquals(shownImage, BmpMain))
                shownImage.Dispose();
        }
        else
        {
            DrawEachPeaks();
        }
    }

    private List<GraphControl> graph= [];
    private void DrawEachPeaks()
    {
        //まず現在がPrimary(0)かSecondary(1)かを調べる
        int n = textBoxPrimaryFileName.Text == formMain.FilePath + Path.GetFileName(formMain.FileName) ? 0 : 1;
        if (n == 0 && formMain.SequentialImageMode && Ring.SequentialImageIntensities.Count >= 2)
            n = numericBoxPrimaryImageNum.ValueInteger == formMain.FormSequentialImage.SelectedIndex ? 0 : 1;
            

        if (dp[n].SourceProfile == null) return;
        //次に必要なgraph数をカウント
        var cry = CurrentCrystals;//260413Cl
        if (cry[0] == null || (cry[0].Plane == null && cry[1].Plane == null)) return;
        //描画対象の面をピックアップしリストをつくる
        List<int> drawPeakList=[];
        for (int i = 0; i < cry[n].Plane.Count; i++)
            if (cry[n].Plane[i].IsFittingChecked)
                drawPeakList.Add(i);
        //現在のgraphが多かったら削除
        if (drawPeakList.Count < graph.Count)
        {
            for (int i = drawPeakList.Count; i < graph.Count; i++)
                graph[i].Visible = false;
        }
        flowLayoutPanelEachPeaks.Refresh();
        //現在のgraphが少なかったら追加
        for (int i = graph.Count; i < drawPeakList.Count; i++)
        {
            GraphControl g = new GraphControl();
            graph.Add(g);
            g.AllowMouseOperation = checkBoxMouseOperation.Checked;
            g.GraphTitle = "";
            
            //g.UpperPanelVisible = true;//260607Cl 廃止: UpperPanelVisible 撤去。GraphTitle="" + MousePositionVisible=false により上部パネルは自動で非表示になる
            g.MousePositionVisible = false;
            
            g.VerticalLineColor = Color.Red;
            g.Size = new Size(240, 120);
            g.OriginPosition = new Point(0, 20);
            g.UseLineWidth = false;
            
            flowLayoutPanelEachPeaks.Controls.Add(g);
        }
        Color s = Color.FromArgb(dp[n].ColorARGB.Value);
        Color c = Color.FromArgb((int)(s.R * 0.5), (int)(s.G * 0.5), (int)(s.B * 0.5));


        //dp[0].OriginalProfileから、描画範囲のProfileを切り取る+フィッティングカーブを生成
        PointD[] pt = [.. dp[n].SourceProfile.Pt];
        Profile[] profiles = new Profile[drawPeakList.Count];
        Profile[] sourceProfile = profiles;
        Profile[] fittigProfile = new Profile[drawPeakList.Count];
        PointD[] centerLine = new PointD[drawPeakList.Count];
        Profile[] backgroundProfile = new Profile[drawPeakList.Count];
        for (int i = 0; i < drawPeakList.Count; i++)
        {
            sourceProfile[i] = new Profile();
            fittigProfile[i] = new Profile();
            backgroundProfile[i] = new Profile();
            centerLine[i] = new PointD();
            sourceProfile[i].Color = s;
            sourceProfile[i].LineWidth = 4f;
            fittigProfile[i].Color = backgroundProfile[i].Color = c;
            fittigProfile[i].LineWidth = backgroundProfile[i].LineWidth = 2f;

            double theta = Math.Asin(WaveLength / 2 / cry[n].Plane[drawPeakList[i]].d);
            double Range = (double)numericUpDownSearchRange.Value / Math.Cos(theta);
            double startTheta = cry[n].Plane[drawPeakList[i]].MillimeterCalc - Range;
            double endTheta = cry[n].Plane[drawPeakList[i]].MillimeterCalc + Range;
            

            for (int j = 0; j < pt.Length && pt[j].X < endTheta + Range * 0.2; j++)
                if (pt[j].X > startTheta - Range * 0.2)
                    sourceProfile[i].Pt.Add(pt[j]);

            PeakFunction pf = cry[n].Plane[drawPeakList[i]].peakFunction;
            
            if (!double.IsNaN(pf.X) && pf.Hk != 0)
            {
                centerLine[i] = new PointD(cry[n].Plane[drawPeakList[i]].MillimeterCalc, pf.GetValue(cry[n].Plane[drawPeakList[i]].MillimeterCalc, false));
                pf.RenewParameter();
                for (double k = startTheta; k < endTheta; k += (endTheta - startTheta) / 300)
                    fittigProfile[i].Pt.Add(new PointD(k, pf.GetValue(k, false) + pf.B1 + pf.B2 * (k - pf.X)));
                backgroundProfile[i].Pt.Add(new PointD(startTheta, pf.B1 + pf.B2 * (startTheta - pf.X)));
                backgroundProfile[i].Pt.Add(new PointD(endTheta, pf.B1 + pf.B2 * (endTheta - pf.X)));
            }
        }

        for (int i = 0; i < drawPeakList.Count; i++)
        {
            graph[i].Visible = true;
            graph[i].GraphTitle = $"{{{cry[n].Plane[drawPeakList[i]].h} {cry[n].Plane[drawPeakList[i]].k} {cry[n].Plane[drawPeakList[i]].l}}}";
            graph[i].VerticalLines = [centerLine[i]];
            graph[i].LineWidth = 2f;
            graph[i].VerticalLineColor = c;
            graph[i].DrawingRange = new RectangleD(sourceProfile[i].MinX, sourceProfile[i].MinY, sourceProfile[i].MaxX - sourceProfile[i].MinX, sourceProfile[i].MaxY - sourceProfile[i].MinY);

            graph[i].AddProfiles([sourceProfile[i], fittigProfile[i], backgroundProfile[i]], graph[i].DrawingRange);
            
        }
        Application.DoEvents();

    }

    //オリジナルプロファイルの描画
    private void DrawProfile_Original()
    {
        //260413Cl Pen を using で確実に破棄
        for (int n = 0; n < 2; n++)
        {
            if (dp[n].SourceProfile == null) continue;
            using var pen = new Pen(Color.FromArgb(dp[n].ColorARGB.Value), 1);
            var pt = dp[n].SourceProfile.Pt;
            //for (int i = 0; i < pt.Count - 1; i++)
            //    gMain.DrawLine(pen, ConvToPicBoxCoord(pt[i]), ConvToPicBoxCoord(pt[i + 1]));
            // 261111Cl 変更: 点ごとの DrawLine → 点列を 1 回変換して DrawLines (線の継ぎ目は Pen の LineJoin で結ばれる)
            if (pt.Count > 1)
            {
                var points = new PointF[pt.Count];
                for (int i = 0; i < points.Length; i++)
                    points[i] = ConvToPicBoxCoord(pt[i]);
                gMain.DrawLines(pen, points);
            }
        }
    }

    //結晶の計算上のピーク位置の描画
    private void DrawProfile_diffraction()
    {
        //260413Cl if/else → 三項演算子
        var cry = CurrentCrystals;//260413Cl

        if (cry[0] == null || (cry[0].Plane == null && cry[1].Plane == null)) return;

        //260413Cl static Font と using Brush/Pen/StringFormat で GDI リソースを確実に破棄
        using var verticalFmt = new StringFormat(StringFormatFlags.DirectionVertical);

        for (int i = 0; i < 2; i++)
        {
            if (dp[i].SourceProfile == null) continue;

            var color = Color.FromArgb(dp[i].ColorARGB.Value);
            using var br = new SolidBrush(color);
            using var thinPen = new Pen(color, 1);
            using var thickPen = new Pen(color, 3);

            //字の部分
            float JustBeforeX = -10;
            int shiftY = 40;
            for (int j = 0; j < cry[i].Plane.Count; j++)
            {
                cry[i].Plane[j].MillimeterCalc = Math.Tan(2 * Math.Asin(WaveLength / 2 / cry[i].Plane[j].d)) * FilmDistance[i];
                PointF pt = ConvToPicBoxCoord(cry[i].Plane[j].MillimeterCalc, UpperY);
                if (pt.X - JustBeforeX < 6)
                {//字がかぶらないようにするための措置
                    pt.Y += shiftY;
                    gMain.DrawString("  " + cry[i].Plane[j].strHKL, TahomaFont8, br, pt, verticalFmt);
                    shiftY += 40;
                }
                else
                {
                    gMain.DrawString(cry[i].Plane[j].strHKL, TahomaFont8, br, pt, verticalFmt);
                    shiftY = 40;
                }
                JustBeforeX = pt.X;
                //ここから線の部分
                var pen = (i == SelectedCrystalIndex && j == SelectedPlaneIndex) ? thickPen : thinPen;
                gMain.DrawLine(pen, ConvToPicBoxCoord(cry[i].Plane[j].MillimeterCalc, LowerY), ConvToPicBoxCoord(cry[i].Plane[j].MillimeterCalc, UpperY));
            }
        }
    }

    //フィッティング曲線の描画
    private void DrawProfile_Fitting()
    {
        //260413Cl if/else → 三項演算子
        var cry = CurrentCrystals;//260413Cl

        if (cry[0] == null || (cry[0].Plane == null && cry[1].Plane == null)) return;
        double step = (ConvToRealCoord(1, 0).X - ConvToRealCoord(0, 0).X)/3;

        for (int n = 0; n < 2; n++)
        {
            if (dp[n].SourceProfile == null) continue;
            Color s = Color.FromArgb(dp[n].ColorARGB.Value);
            Color c = Color.FromArgb((int)(s.R * 0.5), (int)(s.G * 0.5), (int)(s.B * 0.5));
            using var pen = new Pen(c, 2);//260413Cl using 化
            for (int i = 0; i < cry[n].Plane.Count; i++)
            {
                    if (cry[n].Plane != null && cry[n].Plane[i].peakFunction != null)
                    {
                        double theta = Math.Asin(WaveLength / 2 / cry[n].Plane[i].d);
                        double Range = (double)numericUpDownSearchRange.Value /Math.Cos(theta) ;
                        double startTheta = cry[n].Plane[i].MillimeterCalc - Range;
                        double endTheta = cry[n].Plane[i].MillimeterCalc + Range;

                        PeakFunction pf = cry[n].Plane[i].peakFunction;
                  //      try
                        {
                            for (double k = startTheta; k < endTheta; k += step)
                                if (!double.IsNaN(pf.X) && pf.Hk != 0)
                                {
                                    if (k == startTheta)
                                        pf.RenewParameter();

                                    var pt1 = ConvToPicBoxCoord(k, pf.GetValue(k, false) + pf.B1 + pf.B2 * (k - pf.X));
                                    var pt2 = ConvToPicBoxCoord(k + step, pf.GetValue(k + step, false) + pf.B1 + pf.B2 * (k - pf.X + step));
                                    if (!double.IsNaN(pt1.Y))
                                    {

                                        gMain.DrawLine(pen, pt1, pt2);

                                        pt1 = ConvToPicBoxCoord(k, pf.B1 + pf.B2 * (k - pf.X));
                                        pt2 = ConvToPicBoxCoord(k + step, pf.B1 + pf.B2 * (k + step - pf.X));

                                        gMain.DrawLine(pen, pt1, pt2);
                                    }
                                }
                        }
                   //     catch { }
                    }
                }
            }
    }

    //目盛りを描画する部分
    private void DrawGradiation()
    {
        gMain.FillRectangle(Brushes.White, 0, 0, 40, pictureBoxMain.Height);
        gMain.FillRectangle(Brushes.White, 0, pictureBoxMain.Height - 20, pictureBoxMain.Width, pictureBoxMain.Height);

     
        float AngleGradiation = 1;//ここより角度目盛りの描画
        double d = (UpperX - LowerX);
        int maxDivisionNumber = (pictureBoxMain.Width - 40) / (d > 0.1 ? 40 : 60) + 1;
        if (maxDivisionNumber < 1 || double.IsNaN(maxDivisionNumber)) return;
        double unit = Math.Pow(10, Math.Floor(Math.Log10(d / maxDivisionNumber)));

        if (d / unit < maxDivisionNumber) AngleGradiation = (float)unit;
        else if (d / unit / 2 < maxDivisionNumber) AngleGradiation = (float)unit * 2;
        else if (d / unit / 5 < maxDivisionNumber) AngleGradiation = (float)unit * 5;
        else if (d / unit / 10 < maxDivisionNumber) AngleGradiation = (float)unit * 10;

        //260413Cl Pens.Black/TahomaFont8 に置換し Pen/Font の都度生成を廃止
        gMain.DrawLine(Pens.Black, 40, pictureBoxMain.Height - 20, pictureBoxMain.Width, pictureBoxMain.Height - 20);
        for (int i = (int)(LowerX / AngleGradiation) + 1; i < UpperX / AngleGradiation; i++)
        {
            gMain.DrawLine(Pens.Black, ConvToPicBoxCoord(i * AngleGradiation, 0).X, pictureBoxMain.Height - 20, ConvToPicBoxCoord(i * AngleGradiation, 0).X, pictureBoxMain.Height - 16);
            gMain.DrawString((i * AngleGradiation).ToString(), TahomaFont8, Brushes.Black, ConvToPicBoxCoord(i * AngleGradiation, 0).X - 2, pictureBoxMain.Height - 16);
        }

       /* float IntensityGradiation;//ここより強度目盛りの描画
        d = (UpperY - LowerY) / Math.Pow(10, (int)Math.Log10(UpperY - LowerY));
        if (d < 1.6) IntensityGradiation = (float)(Math.Pow(10, (int)Math.Log10(UpperY - LowerY) - 1));
        else if (d < 3.2) IntensityGradiation = (float)(2 * Math.Pow(10, (int)Math.Log10(UpperY - LowerY) - 1));
        else if (d < 8.0) IntensityGradiation = (float)(5 * Math.Pow(10, (int)Math.Log10(UpperY - LowerY) - 1));
        else IntensityGradiation = (float)(10 * Math.Pow(10, (int)Math.Log10(UpperY - LowerY) - 1));*/

        float IntensityGradiation = 1;//ここより角度目盛りの描画
        d = (UpperY - LowerY);
        maxDivisionNumber = (pictureBoxMain.Height - 20) / 30 + 1;
        if (maxDivisionNumber < 1 || double.IsNaN(maxDivisionNumber)) return;
        unit = Math.Pow(10, Math.Floor(Math.Log10(d / maxDivisionNumber)));
        if (d / unit < maxDivisionNumber) IntensityGradiation = (float)unit;
        else if (d / unit / 2 < maxDivisionNumber) IntensityGradiation = (float)unit * 2;
        else if (d / unit / 5 < maxDivisionNumber) IntensityGradiation = (float)unit * 5;
        else if (d / unit / 10 < maxDivisionNumber) IntensityGradiation = (float)unit * 10;

        //260413Cl Pens.Black/TahomaFont8 に置換
        gMain.DrawLine(Pens.Black, 40, 0, 40, pictureBoxMain.Height - 20);
        for (int i = (int)(LowerY / IntensityGradiation) + 1; i < UpperY / IntensityGradiation; i++)
        {
            gMain.DrawLine(Pens.Black, 32, ConvToPicBoxCoord(0, i * IntensityGradiation).Y, 40, ConvToPicBoxCoord(0, i * IntensityGradiation).Y);
            gMain.DrawString((i * IntensityGradiation).ToString(), TahomaFont8, Brushes.Black, 0, ConvToPicBoxCoord(0, i * IntensityGradiation).Y - 6);
        }
    }
    #endregion

    private void SetDrawRange(bool ResetCurrentRange)
    {
        MinimalX = 0;
        MaximalX = double.NegativeInfinity;
        MinimalY = 0;
        MaximalY = double.NegativeInfinity;

        for (int n = 0; n < dp.Length; n++)
            if (dp[n].SourceProfile != null && dp[n].SourceProfile.Pt.Count > 0)
            {
                if (MaximalX < dp[n].SourceProfile.Pt[^1].X)
                    MaximalX = dp[n].SourceProfile.Pt[^1].X;
                for (int i = 0; i < dp[n].SourceProfile.Pt.Count; i++)
                {
                    if (MaximalY < dp[n].SourceProfile.Pt[i].Y)
                        MaximalY = dp[n].SourceProfile.Pt[i].Y;
                }
            }
        MaximalY *= 1.1;
        if (ResetCurrentRange || UpperX > MaximalX)
            UpperX = MaximalX;
        if (ResetCurrentRange || LowerX < MinimalX)
            LowerX = MinimalX;
        if (ResetCurrentRange || UpperY > MaximalY)
            UpperY = MaximalY;
        if (ResetCurrentRange || LowerY < MinimalY)
            LowerY = MinimalY;
    }
  

    #region マウスクリック位置に近い回折線、Bg点を返す関数群

    //もっともdに近いcry.planeの要素番号を返す。その差がdev以下が必須条件
    public void SearchPt(int MousePointX, Crystal[] cry)
    {
        if (crystal[0] == null || (crystal[0].Plane == null && crystal[1].Plane == null)) return;

        double temp = double.PositiveInfinity;
        SelectedPlaneIndex = SelectedCrystalIndex = -1;
        double theta;

        for (int j = 0; j < 2; j++)
            if (dp[j].SourceProfile != null)
            {
                double dev = Math.Atan((ConvToRealCoord(MousePointX, 0).X - ConvToRealCoord(MousePointX - 5, 0).X) / FilmDistance[j]);
                double x = Math.Atan(ConvToRealCoord(MousePointX, 0).X / FilmDistance[j]);
                for (int i = 0; i < cry[j].Plane.Count; i++)
                {
                    theta = Math.Asin(WaveLength / 2 / cry[j].Plane[i].d) * 2;
                    if (Math.Abs(x - theta) < temp && Math.Abs(x - theta) < dev)
                    {
                        temp = Math.Abs(x - theta);
                        SelectedPlaneIndex = i;
                        SelectedCrystalIndex = j;
                    }
                }
            }
    }

    #endregion

    //pictureBoxの再描画時に呼び出される
    private void pictureBoxMain_Paint(object sender, System.Windows.Forms.PaintEventArgs e)
    {
        if (MouseRange)
        {
            //260413Cl Pen を using で破棄 + object initializer
            using var pen = new Pen(Brushes.Gray) { DashStyle = DashStyle.Dash };
            e.Graphics.DrawRectangle(pen, Math.Min(MouseRangeStart.X, MouseRangeEnd.X), Math.Min(MouseRangeStart.Y, MouseRangeEnd.Y),
                Math.Abs(MouseRangeStart.X - MouseRangeEnd.X), Math.Abs(MouseRangeStart.Y - MouseRangeEnd.Y));
        }
    }

    //260413Cl delegate FittingCallBack 廃止 → Action に置換
    //double initialHK = -1; //261105Cl 未使用 (CS0414) のためコメントアウト。参照は Fitting() 内の旧コメントアウトコードのみ

    /// <summary>
    /// Fitting時に使用する半値幅のパラメーター
    /// </summary>
    double[] hk_theta = new double[2];
    /// <summary>
    /// Fitting時に使用する半値幅のパラメーター
    /// </summary>
    double[] hk_a = new double[2];
    /// <summary>
    /// Fitting処理
    /// </summary>
    private void Fitting()
    {
        if (this.InvokeRequired)//別スレッドから呼び出されたとき Invokeして呼びなおす
        {
            //FittingCallBack d = new FittingCallBack(Fitting);
            //this.Invoke(d, null);
            this.Invoke(Fitting);//260413Cl
            return;
        }

        //260413Cl if/else → 三項演算子
        var cry = CurrentCrystals;//260413Cl

        if (cry[0] == null || (cry[0].Plane == null && cry[1].Plane == null)) return;
        int i, j;
        double range = (double)numericUpDownSearchRange.Value;

        for (i = 0; i < 2; i++)

            if (dp[i].SourceProfile != null)
            {
               var pt = dp[i].SourceProfile.Pt;
                //いったん初期化
               for (j = 0; j < cry[i].Plane.Count; j++)
               {
                   cry[i].Plane[j].DecompositionGroup = -1;
                   if (checkBoxUseStandardCrystal.Checked)//標準結晶を使う場合
                   {
                       cry[i].Plane[j].MillimeterCalc = Math.Tan(2 * Math.Asin(WaveLength / 2 / cry[i].Plane[j].d)) * FilmDistance[i];
                       cry[i].Plane[j].MillimeterObs = double.NaN;
                   }
                   else//使わない場合
                   {
                     //  cry[i].Plane[j].MillimeterCalc　= 

                   }
                   cry[i].Plane[j].peakFunction = new PeakFunction();
                   double twoTheta = 2 * Math.Asin(WaveLength / 2 / cry[i].Plane[j].d);
                   if (i == 0)
                       cry[i].Plane[j].peakFunction.range = (double)numericUpDownSearchRange.Value / Math.Cos(twoTheta / 2);
                   else
                       cry[i].Plane[j].peakFunction.range = (double)numericUpDownSearchRange.Value / Math.Cos(twoTheta / 2) * FilmDistance[1] / FilmDistance[0];

                   /*if (initialHK < 0 || double.IsNaN(initialHK))
                       cry[i].Plane[j].peakFunction.Hk =　 cry[i].Plane[j].peakFunction.range / 4;
                   else
                       cry[i].Plane[j].peakFunction.Hk = initialHK;*/
                   //260413Cl 線形モデル由来の Hk を NaN/Inf/範囲外までガード
                   //if (hk_theta[i] == 0 || hk_theta[i] > Math.PI / 4 || hk_a[i] >= 0)
                   //    cry[i].Plane[j].peakFunction.Hk = cry[i].Plane[j].peakFunction.range / 2;
                   //else
                   //    cry[i].Plane[j].peakFunction.Hk = Math.Tan(hk_theta[i]) * cry[i].Plane[j].MillimeterCalc - hk_a[i] / Math.Cos(hk_theta[i]);
                   double hkModel = Math.Tan(hk_theta[i]) * cry[i].Plane[j].MillimeterCalc - hk_a[i] / Math.Cos(hk_theta[i]);
                   if (hk_theta[i] == 0 || hk_theta[i] > Math.PI / 4 || hk_a[i] >= 0
                       || double.IsNaN(hkModel) || double.IsInfinity(hkModel)
                       || hkModel <= 0 || hkModel > cry[i].Plane[j].peakFunction.range)
                       cry[i].Plane[j].peakFunction.Hk = cry[i].Plane[j].peakFunction.range / 2;
                   else
                       cry[i].Plane[j].peakFunction.Hk = hkModel;

                   cry[i].Plane[j].peakFunction.X = cry[i].Plane[j].MillimeterCalc;
                   cry[i].Plane[j].peakFunction.SearchPeakTop = false;

               }

                int LastDecompositionGroup = -1;
                List<int> count = [];
                List<PeakFunction> listPF = [];
                int LastNumber = -1;
                int n = 0;
                for (j = 0; j < cry[i].Plane.Count; j++)
                {
                    //先ず分離対象となるピークを検出する。対象となるのはピークとピークがSerchRangeの範囲で重なり合うもの
                    //if (this.Enabled == true)
                    if (this.Enabled)//260413Cl
                    {
                        if (LastDecompositionGroup == -1)//もしまだ何のグループにも属していなかったら
                        {
                            listPF.Add(cry[i].Plane[j].peakFunction);
                            LastDecompositionGroup = j;
                            LastNumber = j;
                            n++;
                        }
                        //もし前回のグループに属していたら
                        else if (checkBoxPeakDecomposition.Checked &&
                            Math.Abs(cry[i].Plane[j].MillimeterCalc - cry[i].Plane[LastNumber].MillimeterCalc) < range * 2)
                        {
                            listPF.Add(cry[i].Plane[j].peakFunction);
                            LastNumber = j;
                            n++;
                        }
                        else
                        {
                            listPF.Add(cry[i].Plane[j].peakFunction);
                            count.Add(n);
                            LastNumber = j;
                            n = 1;
                        }
                    }
                }
                //ループ終了後の処理
                count.Add(n);
                n = 0;
                PeakFunction[][] listPfTemp = new PeakFunction[count.Count][];
                for (int k = 0; k < count.Count; k++)
                {
                    listPfTemp[k] = new PeakFunction[count[k]];
                    for (j = 0; j < count[k]; j++)
                    {
                        listPfTemp[k][j] = listPF[n];
                        n++;
                    }
                }

                double[] residual = new double[count.Count];
                
                for(int k= 0 ; k< count.Count; k++)
                //Parallel.For(0, count.Count, k =>
                {
                    residual[k] = FittingPeak.FitMultiPeaksThread(pt, true, (double)numericUpDownThresholdOfPeak.Value, ref listPfTemp[k]);
                }
                //);

                //260413Cl 理論位置から 1 mm 以上ずれたフィット結果は棄却
                //for (j = 0; j < cry[i].Plane.Count; j++)
                //    cry[i].Plane[j].MillimeterObs = cry[i].Plane[j].peakFunction.X;
                const double shiftLimit = 1.0; // mm
                for (j = 0; j < cry[i].Plane.Count; j++)
                {
                    var pf = cry[i].Plane[j].peakFunction;
                    double shift = pf.X - cry[i].Plane[j].MillimeterCalc;
                    if (double.IsNaN(pf.X) || double.IsInfinity(pf.X) || Math.Abs(shift) > shiftLimit)
                        cry[i].Plane[j].MillimeterObs = double.NaN;
                    else
                        cry[i].Plane[j].MillimeterObs = pf.X;
                }

                //260413Cl hk 線形モデルも MillimeterObs が有効なピークだけを使用
                //(旧 residual[k] < 0.01 グループ判定は、上で個別に MillimeterObs を NaN 化したため不要)
                //List<PointD> hk= [];
                //List<double> x = [];
                //List<double> y = [];
                //for (int k = 0; k < listPfTemp.Length; k++)
                //{
                //    if (residual[k] < 0.01)
                //        for (j = 0; j < count[k]; j++)
                //        {
                //            hk.Add(new PointD(listPfTemp[k][j].X, listPfTemp[k][j].Hk));
                //            x.Add(listPfTemp[k][j].X);
                //            y.Add(listPfTemp[k][j].Hk);
                //        }
                //}
                List<PointD> hk = [];
                for (j = 0; j < cry[i].Plane.Count; j++)
                {
                    if (!double.IsNaN(cry[i].Plane[j].MillimeterObs))
                    {
                        var pf = cry[i].Plane[j].peakFunction;
                        hk.Add(new PointD(pf.X, pf.Hk));
                    }
                }

                Statistics.LineFitting([.. hk], ref hk_theta[i], ref hk_a[i]);
                
            }
        //ピーク分離フィッティングモード終了

        RefreshDatagridView();
        Draw();

    }
    

    private void RefreshDatagridView()
    {
        //260413Cl if/else → 三項演算子
        var cry = CurrentCrystals;//260413Cl

        int length = Math.Max(cry[0].Plane.Count, cry[1].Plane.Count);
        for (int i = 0; i < 2; i++)
            for (int j = 0; j < length; j++)
                if (j < cry[i].Plane.Count)
                {
                        if (double.IsNaN(cry[i].Plane[j].MillimeterObs) || cry[i].Plane[j].MillimeterObs == 0 ||
                        (backgroundWorkerRefine.IsBusy && !(bool)dataGridView.Rows[j].Cells[2 + i * 2].Value)
                        )
                            dataGridView.Rows[j].Cells[3 + i * 2].Value = "-";
                        else
                            dataGridView.Rows[j].Cells[3 + i * 2].Value = cry[i].Plane[j].MillimeterObs.ToString("f3");
                }
                else
                    dataGridView.Rows[j].Cells[3 + i * 2].Value = "--";
    }
    private void textBoxNumOnly_KeyPress(object sender, System.Windows.Forms.KeyPressEventArgs e)
    {
        if ((e.KeyChar < '.' || e.KeyChar > '9') && e.KeyChar != '\b' && e.KeyChar != 3 && e.KeyChar != 22)
            e.Handled = true;
    }

    #region カラーダイアログ関連
    private void pictureBoxPattern1_Click(object sender, EventArgs e)
    {
        if (dp[0] != null && crystal != null)
        {
            //260413Cl ColorDialog を using で破棄
            using var colorDialog = new ColorDialog
            {
                Color = pictureBoxPattern1.BackColor,
                AllowFullOpen = true,
                AnyColor = true,
                SolidColorOnly = false,
                ShowHelp = true
            };
            colorDialog.ShowDialog();
            pictureBoxPattern1.BackColor = colorDialog.Color;
            dp[0].ColorARGB = colorDialog.Color.ToArgb();
            Draw();
        }
    }

    private void pictureBoxPattern2_Click(object sender, EventArgs e)
    {
        if (dp[1] != null && crystal != null)
        {
            //260413Cl ColorDialog を using で破棄
            using var colorDialog = new ColorDialog
            {
                Color = pictureBoxPattern2.BackColor,
                AllowFullOpen = true,
                AnyColor = true,
                SolidColorOnly = false,
                ShowHelp = true
            };
            colorDialog.ShowDialog();
            pictureBoxPattern2.BackColor = colorDialog.Color;
            dp[1].ColorARGB = colorDialog.Color.ToArgb();
            Draw();
        }
    }
    #endregion

    private void buttonSetStandardCrystal_Click(object sender, EventArgs e)
    {
        if (checkBoxUseStandardCrystal.Checked)
        {
            if (!formCrystal.Visible)
            {
                //formCrystal = new FormCrystal();
                formCrystal.formFindParameter = this;
                formCrystal.Show(this);
                formCrystal.CrystalChanged(crystal[0]);
                formCrystal.Visible = true;
            }
            else
            {
                formCrystal.Visible =false;
            }
        }
       
    }

    //CrystalParameterチェックボックス変更
    private void checkBoxShowCrystalParameter_CheckedChanged(object sender, EventArgs e)
    {
        buttonExecuteRefinements.Enabled = checkBoxUseStandardCrystal.Checked;
        buttonGetWaveLengthFromWholePattern.Enabled = checkBoxUseStandardCrystal.Checked;
        flowLayoutPanel1.Visible = !checkBoxUseStandardCrystal.Checked;
        InitializeCrystalPlane(true);
        Fitting();
        
    }

    public void CrystalChanged(Crystal c)
    {
        crystal[0] = new Crystal((c.A, c.B, c.C, c.Alpha, c.Beta, c.Gamma), c.Symmetry.SeriesNumber, c.Name,  pictureBoxPattern1.BackColor);
        crystal[1] = new Crystal((c.A, c.B, c.C, c.Alpha, c.Beta, c.Gamma), c.Symmetry.SeriesNumber, c.Name,  pictureBoxPattern1.BackColor);
        InitializeCrystalPlane(true);
        Fitting();
    }


    //ファイルを開く
    private void buttonOpenPrimaryImage_Click(object sender, EventArgs e)
    {
        //ファイルを選択
        //OpenFileDialog dlg = new OpenFileDialog();
        //dlg.Filter = ImageIO.FilterString;
        using var dlg = new OpenFileDialog { Filter = ImageIO.FilterString };//260413Cl
        //if (dlg.ShowDialog() == DialogResult.OK) // 261217Cl 変更前
        //    formMain.ReadImage(dlg.FileName);
        //else
        //    return;
        if (dlg.ShowDialog() != DialogResult.OK || !formMain.ReadImage(dlg.FileName)) return; // 261217Cl 変更 (N2-118): 読めなければ欄を変えない
        textBoxPrimaryFileName.Text = dlg.FileName;
        if (formMain.SequentialImageMode && Ring.SequentialImageIntensities.Count >= 2)
        {
            selectSequentialImageNumber();
            numericBoxPrimaryImageNum.Value = formMain.FormSequentialImage.SelectedIndex;
        }
        //if (dlg.FileName == "")
        if (dlg.FileName.Length == 0)//260413Cl
            dp[0].SourceProfile = null;
    }
    private void buttonClearPrimaryImage_Click(object sender, EventArgs e)
    {
        textBoxPrimaryFileName.Text = "";
        dp[0].SourceProfile = null;
    }

    private void buttonOpenSecondaryImage_Click(object sender, EventArgs e)
    {
        //OpenFileDialog dlg = new OpenFileDialog();
        //dlg.Filter = ImageIO.FilterString;
        using var dlg = new OpenFileDialog { Filter = ImageIO.FilterString };//260413Cl
        //if (dlg.ShowDialog() == DialogResult.OK) // 261217Cl 変更前
        //    formMain.ReadImage(dlg.FileName);
        //else
        //    return;
        if (dlg.ShowDialog() != DialogResult.OK || !formMain.ReadImage(dlg.FileName)) return; // 261217Cl 変更 (N2-118): 読めなければ欄を変えない
        textBoxSecondaryFileName.Text = dlg.FileName;

        if (formMain.SequentialImageMode && Ring.SequentialImageIntensities.Count >= 2)
        {
            selectSequentialImageNumber();
            numericBoxSecondaryImageNum.Value = formMain.FormSequentialImage.SelectedIndex;
        }

        //if (dlg.FileName == "")
        if (dlg.FileName.Length == 0)//260413Cl
            dp[1].SourceProfile = null;
    }
    private void buttonClearSecondaryImage_Click(object sender, EventArgs e)
    {
        textBoxSecondaryFileName.Text = "";
        dp[1].SourceProfile = null;
    }

    private void selectSequentialImageNumber()
    {
        formMain.toolStripButtonImageSequence.Checked = false;
        var formOption = new FormFindParameterOption1();
        formOption.FormMain = formMain;
        //formOption.Location = new Point(this.Location.X + 30, this.Location.Y + 30);
        formOption.ShowDialog();

        return;
    }

    private void textBoxPrimaryCenterPositionX_DoubleClick(object sender, EventArgs e)
    {
        numericalTextBoxPrimaryCenterPositionX.Value = formMain.FormProperty.numericBoxDirectSpotPositionX.Value;
        numericTextBoxPrimaryCenterPositionY.Value = formMain.FormProperty.numericBoxDirectSpotPositionY.Value;
    }

    private void textBoxSecondaryCenterPositionX_DoubleClick(object sender, EventArgs e)
    {
        numericTextBoxSecondaryCenterPositionX.Value = formMain.FormProperty.numericBoxDirectSpotPositionX.Value;
        numericTextBoxSecondaryCenterPositionY.Value = formMain.FormProperty.numericBoxDirectSpotPositionY.Value;
    }

    //Primaryのプロファイルゲットボタン
    private void buttonPrimaryGetProfile_Click(object sender, EventArgs e)
    {
        setHorizontalMode();

        this.Enabled = false;
//           if (formMain.FilePath + formMain.FileName != textBoxPrimaryFileName.Text)
        //SetImage(true); // 261217Cl 変更前
        if (!SetImage(true)) // 261217Cl 変更 (N2-118・N2-126): 読めなければ前の画像でプロファイルを作らず、画面を戻してからこのフォームの状態欄で知らせる
        {
            this.Enabled = true; resetHorizontalMode();
            toolStripStatusLabel1.Text = Crystallography.Localization.Loc(en: "Failed to read the image: ", ja: "画像を読めなかった: ") + textBoxPrimaryFileName.Text;
            return;
        }
        SetInitialIntegralProperty(true, false);
        //設定したIPにしたがってプロファイルをげっと
        dp[0].SourceProfile = Ring.GetProfile(IP);
        //dp[0].SetSmoothingAndBackGround();
        //numericTextBoxPrimaryFilmDistance_TextChanged(new object(), new EventArgs());
        numericTextBoxPrimaryFilmDistance_TextChanged(this, EventArgs.Empty);//260413Cl
        SetDrawRange(true);

        this.Enabled = true;
        InitializeCrystalPlane(false);
        Draw();
        Fitting();

        resetHorizontalMode();
    }

    //Secondaryのプロファイルゲットボタン
    private void buttonSecondaryGetProfile_Click(object sender, EventArgs e)
    {
        setHorizontalMode();

        this.Enabled = false;
 //       if (formMain.FilePath + formMain.FileName != textBoxSecondaryFileName.Text)
            //SetImage(false); // 261217Cl 変更前
        if (!SetImage(false)) // 261217Cl 変更 (N2-118・N2-126)
        {
            this.Enabled = true; resetHorizontalMode();
            toolStripStatusLabel1.Text = Crystallography.Localization.Loc(en: "Failed to read the image: ", ja: "画像を読めなかった: ") + textBoxSecondaryFileName.Text;
            return;
        }
        SetInitialIntegralProperty(false, false);

        //設定したIPにしたがってプロファイルをげっと
        dp[1].SourceProfile = Ring.GetProfile(IP);
        //dp[1].SetSmoothingAndBackGround();
        //numericTextBoxPrimaryFilmDistance_TextChanged(new object(), new EventArgs());
        numericTextBoxPrimaryFilmDistance_TextChanged(this, EventArgs.Empty);//260413Cl
        SetDrawRange(true);

        this.Enabled = true;
        InitializeCrystalPlane(false);
        Draw();
        Fitting();

        resetHorizontalMode();
    }


    public bool[] IsSpotsPrimary = [], IsSpotsSecondary = [];//画像のSpots情報
    private string isSpotsPrimaryKey = "", isSpotsSecondaryKey = ""; // 261124Cl 追加: IsSpotsPrimary/Secondary を退避したときの画像 ("実パス|フレーム番号")

    /// <summary>
    /// メインウィンドウにfilenameを読み込ませます。
    /// 同時に画像の幅、高さをIPに設定します。マスク情報も設定します。
    /// </summary>
    /// <param name="filename"></param>
    /// <returns>261217Cl 追加 (N2-118): 画像を読めなかった (前の画像のまま) ときは false</returns>
    //public void SetImage(bool isPrimary) // 261217Cl 変更前
    public bool SetImage(bool isPrimary)
    {
        //sequentialImageの時の対応
        string fileNamePrimary = textBoxPrimaryFileName.Text;
        int numPrimary = numericBoxPrimaryImageNum.ValueInteger;
        
        string fileNameSecondary = textBoxSecondaryFileName.Text;
        int numSecondary = numericBoxSecondaryImageNum.ValueInteger;

        string fileName = isPrimary ? fileNamePrimary : fileNameSecondary;
        int num = isPrimary ? numPrimary : numSecondary;

        //読み込む前に現在のSpots情報を保存しておく
        //if (formMain.FileName != null && formMain.FileName != "")
        //{
        //    if (fileNamePrimary.EndsWith(formMain.FileName) && formMain.FormSequentialImage.SelectedIndex == num)
        //        IsSpotsPrimary = [.. Ring.IsSpots];
        //    else if (fileNameSecondary.EndsWith(formMain.FileName) && formMain.FormSequentialImage.SelectedIndex == num)
        //        IsSpotsSecondary = [.. Ring.IsSpots];
        //}
        // 261124Cl 変更: 旧コードは「現在の」画像番号を「切替先」の num と比べていたため、同じ連番ファイルの別フレーム間では退避されず、
        //   連番でないとき (SelectedIndex = -1, num = 0) も一致しなかった。現在読み込まれている実パスとフレーム番号で、primary/secondary のどちらかを判定する
        //   退避したときの画像 (実パス + フレーム番号) も記録し、戻すときに同じ画像であることを確かめる (別の組の画像の古いマスクを戻さないため)
        string currentPath = formMain.FilePath + Path.GetFileName(formMain.FileName); // 下の再読込判定と同じ式
        int currentFrame = formMain.FormSequentialImage.SelectedIndex; // 連番でないときは -1
        if (!string.IsNullOrEmpty(formMain.FileName))
        {
            if (currentPath == fileNamePrimary && (currentFrame < 0 || currentFrame == numPrimary))
                (IsSpotsPrimary, isSpotsPrimaryKey) = ([.. Ring.IsSpots], $"{currentPath}|{currentFrame}");
            else if (currentPath == fileNameSecondary && (currentFrame < 0 || currentFrame == numSecondary))
                (IsSpotsSecondary, isSpotsSecondaryKey) = ([.. Ring.IsSpots], $"{currentPath}|{currentFrame}");
        }

        //if (formMain.FilePath +  Path.GetFileName( formMain.FileName) != fileName) // 261217Cl 変更前
        //    formMain.ReadImage(fileName);
        // 261217Cl 変更 (N2-118): 読めなければ false (前の画像のまま。呼び出し元が止める)
        if (formMain.FilePath +  Path.GetFileName( formMain.FileName) != fileName && !formMain.ReadImage(fileName))
            return false;

        //sequentialImageの時の対応
        if (num >= 0)
            formMain.FormSequentialImage.SelectedIndex = num;

        formMain.SetIntegralProperty();

        //IsSpotsが設定されたときだけ以下の処理をする
        //if (fileNamePrimary.EndsWith(formMain.FileNameSub) && IsSpotsPrimary != null && IsSpotsPrimary.Length == Ring.IsSpots.Length && formMain.FormSequentialImage.SelectedIndex == num)
        //    Ring.IsSpots = [.. IsSpotsPrimary];
        //else if (fileNameSecondary.EndsWith(formMain.FileName) && IsSpotsSecondary != null && IsSpotsSecondary.Length == Ring.IsSpots.Length && formMain.FormSequentialImage.SelectedIndex == num)
        //    Ring.IsSpots = [..IsSpotsSecondary];
        // 261124Cl 変更: 旧コードは primary 側だけ FileNameSub (連番時は "#" + フレーム名) と比べており、primary のマスクが戻らなかった。
        //   ここで読み込まれているのは切替先 (isPrimary 側) なので、その側に退避したマスクを戻す
        var (savedSpots, savedKey) = isPrimary ? (IsSpotsPrimary, isSpotsPrimaryKey) : (IsSpotsSecondary, isSpotsSecondaryKey);
        if (savedSpots != null && savedSpots.Length == Ring.IsSpots.Length
            && savedKey == $"{formMain.FilePath + Path.GetFileName(formMain.FileName)}|{formMain.FormSequentialImage.SelectedIndex}")
            Ring.IsSpots = [.. savedSpots];
        formMain.SetMask();

        IP.SrcWidth = formMain.IP.SrcWidth;
        IP.SrcHeight = formMain.IP.SrcHeight;
        formMain.RequestUnroll(); // 261130Cl 追加: 上でマスクを戻した
        formMain.Draw();
        return true; // 261217Cl 追加 (N2-118)
    }

    /// <summary>
    /// このフォームで設定されているInitial波長、ピクセルサイズ関係、TiltCorrectionなどをIPにセットします。
    /// </summary>
    public void SetInitialIntegralProperty(bool IsPrimary, bool resetIntegralRegion)
    {
        IP.SrcWidth = formMain.IP.SrcWidth;
        IP.SrcHeight = formMain.IP.SrcHeight;

        IP.WaveLength = textBoxWaveLength.Value / 10;
        IP.PixSizeX = textBoxPixelSizeX.Value;
        IP.PixSizeY = textBoxPixelSizeY.Value;
        IP.ksi = textBoxPixelKsi.RadianValue;
        //260413Cl phi/tau は IsPrimary 分岐の中に移動 (Secondary のとき Primary のチルトを使っていたバグ修正)
        //IP.phi = textBoxTiltCorrectionPrimaryPhi.RadianValue;
        //IP.tau = textBoxTiltCorrectionPrimaryTau.RadianValue;

        IP.SpericalRadiusInverse = numericalTextBoxSphericalRadius.Value/1000;

        IP.ConcentricMode = true;
        IP.Mode = HorizontalAxis.Length;
        if (resetIntegralRegion)
            IP.IsFull = true;

        IP.StartLength = 1;
        formMain.FormProperty.numericBoxConcentricStart.Value = IP.StartLength;
        formMain.FormProperty.radioButtonRectangle.Checked = true;
        formMain.FormProperty.comboBoxRectangleDirection.SelectedIndex = 0;
        formMain.FormProperty.radioButtonConcentric.Checked = true;

        IP.StepLength = textBoxPixelSizeX.Value * 0.25;

        if (IsPrimary)//今読み込んでいるのがprimaryのとき
        {
            IP.FilmDistance = numericTextBoxPrimaryFilmDistance.Value;
            IP.CenterX = numericalTextBoxPrimaryCenterPositionX.Value;
            IP.CenterY = numericTextBoxPrimaryCenterPositionY.Value;
            IP.phi = textBoxTiltCorrectionPrimaryPhi.RadianValue;//260413Cl
            IP.tau = textBoxTiltCorrectionPrimaryTau.RadianValue;//260413Cl
        }
        else//Secondaryのとき
        {
            IP.FilmDistance = numericTextBoxPrimaryFilmDistance.Value + textBoxFilmDistanceDiscrepancy.Value;
            IP.CenterX = numericTextBoxSecondaryCenterPositionX.Value;
            IP.CenterY = numericTextBoxSecondaryCenterPositionY.Value;
            IP.phi = textBoxTiltCorrectionSecondaryPhi.RadianValue;//260413Cl
            IP.tau = textBoxTiltCorrectionSecondaryTau.RadianValue;//260413Cl
        }
        //260413Cl h の計算で SrcWidth → SrcHeight に修正
        double w = Math.Max(Math.Abs(IP.CenterX), Math.Abs(IP.SrcWidth  - IP.CenterX));
        double h = Math.Max(Math.Abs(IP.CenterY), Math.Abs(IP.SrcHeight - IP.CenterY));
        IP.EndLength = textBoxPixelSizeX.Value * Math.Sqrt(w * w + h * h);
        formMain.FormProperty.numericBoxConcentricEnd.Value = IP.EndLength;


    }

    /// <summary>
    /// このフォームで設定されているRefined波長、ピクセルサイズ関係、TiltCorrectionなどをIPにセットします。
    /// </summary>
    public void SetRefinedIntegralProperty(bool IsPrimary)
    {
        IP.WaveLength = textBoxRefinedWaveLength.Value;
        IP.PixSizeX = textBoxRefinedPixelSizeX.Value;
        IP.PixSizeY = textBoxRefinedPixelSizeY.Value;
        IP.ksi = textBoxRefinedPixelKsi.RadianValue;
        IP.SpericalRadiusInverse = numericalTextBoxRefinedSphericalRadius.Value/1000;

        IP.ConcentricMode = true;

        IP.Mode = HorizontalAxis.Length;
        IP.IsFull = true;

        IP.StartLength = 1;
        //formMain.formProperty.numericUpDownIntensityStart.Value = (decimal)IP.StartLength;
        IP.StepLength = textBoxPixelSizeX.Value * 0.5;

        if (IsPrimary)//今読み込んでいるのがprimaryのとき
        {
            IP.FilmDistance = textBoxRefinedPrimaryFilmDistance.Value;
            IP.CenterX = numericalTextBoxPrimaryCenterPositionX.Value;
            IP.CenterY = numericTextBoxPrimaryCenterPositionY.Value;
            IP.phi = textBoxRefinedPrimaryPhi.RadianValue;
            IP.tau = textBoxRefinedPrimaryTau.RadianValue;
        }
        else//Secondaryのとき
        {
            IP.FilmDistance = textBoxRefinedPrimaryFilmDistance.Value + textBoxFilmDistanceDiscrepancy.Value;
            IP.CenterX = numericTextBoxSecondaryCenterPositionX.Value;
            IP.CenterY = numericTextBoxSecondaryCenterPositionY.Value;
            IP.phi = textBoxRefinedSecondaryPhi.RadianValue;
            IP.tau = textBoxRefinedSecondaryTau.RadianValue;
        }
        //260413Cl h の計算で SrcWidth → SrcHeight に修正
        double w = Math.Max(Math.Abs(IP.CenterX), Math.Abs(IP.SrcWidth  - IP.CenterX));
        double h = Math.Max(Math.Abs(IP.CenterY), Math.Abs(IP.SrcHeight - IP.CenterY));
        IP.EndLength = textBoxPixelSizeX.Value * Math.Sqrt(w * w + h * h);
        //formMain.formProperty.numericUpDownIntensityEnd.Value = (decimal)IP.EndLength;

    }

    private List<EllipseParameter> CollectEllipses(double progress, bool IsPrimary)
    {
        //return CollectEllipses(progress, IsPrimary, true); // 261217Cl 変更前
        // 261217Cl 変更 (N2-129・N2-130): 取り消し (利用者・リング不足の自動停止) の後は結果を返さずに OperationCanceledException で抜ける。
        //   以前は null や空のリストが次の計算に渡り、NRE になるか、波長などを NaN で上書きしてから止まっていた
        var ellipses = CollectEllipses(progress, IsPrimary, true);
        if (backgroundWorkerRefine.CancellationPending) throw new OperationCanceledException();
        return ellipses;
    }

    //260413Cl delegate CollectEllipsesCallBack 廃止 → Func に置換
    private List<EllipseParameter> CollectEllipses(double progress, bool IsPrimary, bool IsRenewIP)
    {
        if (this.InvokeRequired)//別スレッドから呼び出されたとき Invokeして呼びなおす
        {
            //CollectEllipsesCallBack d = new CollectEllipsesCallBack(CollectEllipses);
            //return (List<EllipseParameter>)this.Invoke(d, [progress, IsPrimary, IsRenewIP]);
            return this.Invoke(() => CollectEllipses(progress, IsPrimary, IsRenewIP));//260413Cl
        }
        
        if (backgroundWorkerRefine.CancellationPending) return null;

        //読み込んでいる画像が違ったら
        if (formMain.SequentialImageMode || IsPrimary != (textBoxPrimaryFileName.Text == formMain.FilePath + Path.GetFileName( formMain.FileName)))
        {
            //if (IsPrimary) // 261217Cl 変更前 (4 行)
            //    SetImage(true);
            //else
            //    SetImage(false);
            if (!SetImage(IsPrimary)) throw new InvalidDataException(Crystallography.Localization.Loc(en: "Failed to read the image.", ja: "画像を読めなかった。")); // 261217Cl 追加 (N2-118): 前の画像で精密化を続けない (完了の処理で表示する)
        }

        int profileNumber = IsPrimary ? 0 : 1;
        dp[profileNumber == 1 ? 0 : 1].SourceProfile = null;
        if (IsRenewIP)
            SetRefinedIntegralProperty(IsPrimary);
        formMain.FormProperty.comboBoxRectangleDirection.SelectedIndex = 7;
        IP.StartLength = 1;
        IP.Mode = HorizontalAxis.Length;
        IP.StepLength = textBoxPixelSizeX.Value * 0.25;
        //260413Cl h の計算で SrcWidth → SrcHeight に修正
        double w = Math.Max(Math.Abs(IP.CenterX), Math.Abs(IP.SrcWidth  - IP.CenterX));
        double h = Math.Max(Math.Abs(IP.CenterY), Math.Abs(IP.SrcHeight - IP.CenterY));
        IP.EndLength = textBoxPixelSizeX.Value * Math.Sqrt(w * w + h * h);
        IP.IsTiltCorrection = true;

        List<double> peak = [];
        for (int i = 0; i < crystal[profileNumber].Plane.Count; i++)
            if (crystal[profileNumber].Plane[i].IsFittingChecked)
            {
               // peak.Add(crystal[profileNumber].Plane[i].MillimeterCalc);
                peak.Add(Math.Tan(2 * Math.Asin(WaveLength / 2 / crystal[profileNumber].Plane[i].d)) * FilmDistance[profileNumber]);
            }
        formMain.FormProperty.DirectSpotPosition = new PointD(IP.CenterX, IP.CenterY);

        List<EllipseParameter> ellipseParameters = [];

        for (int i = 0; i < crystal[profileNumber].Plane.Count; i++)
            if (crystal[profileNumber].Plane[i].IsFittingChecked)
            {
                ellipseParameters.Add(new EllipseParameter());
                ellipseParameters[^1].millimeterCalc = crystal[profileNumber].Plane[i].MillimeterCalc;
                ellipseParameters[^1].strHKL = crystal[profileNumber].Plane[i].strHKL;
                ellipseParameters[^1].d = crystal[profileNumber].Plane[i].d;
            }

        double startProgress = (double)toolStripProgressBar1.Value / toolStripProgressBar1.Maximum;

        NumberOfDirection = (int)numericUpDownDivision.Value;

        for (int j = 0; j < NumberOfDirection; j++)//NumberOfDirectionの数だけ回す
        {
            formMain.Skip = true;

         
            if (radioButtonSector.Checked)
            {
                formMain.FormProperty.radioButtonSector.Checked = true;
                formMain.FormProperty.numericUpDownSectorStartAngle.Value = (decimal)((j - 0.5) * 360.0 / NumberOfDirection);
                formMain.Skip = false;
                formMain.FormProperty.numericUpDownSectorEndAngle.Value = (decimal)((j + 0.5) * 360.0 / NumberOfDirection);
            }
            else
            {
                formMain.FormProperty.radioButtonRectangle.Checked = true;
                formMain.FormProperty.numericUpDownRectangleBand.Value = numericUpDownBandWidth.Value * IP.SrcWidth / 100;
                formMain.Skip = false;
                formMain.FormProperty.numericUpDownRectangleAngle.Value = (decimal)(j * 360.0 / NumberOfDirection);//方向を設定
            }

            Ring.SetFindTiltParameter(IP, [.. peak], (double)numericUpDownSearchRange.Value);//GetIntensityのときのパラメータを設定
            dp[profileNumber].SourceProfile = Ring.GetProfileForFindTiltCorrection(IP);//Profileをゲット
            SetDrawRange(false);
            Fitting();

            int n = 0;
            for (int i = 0; i < crystal[profileNumber].Plane.Count; i++)
                if (crystal[profileNumber].Plane[i].IsFittingChecked)
                    //ellipseParameters[n++].Add(crystal[profileNumber].Plane[i].MillimeterObs, (double)j / NumberOfDirection * Math.PI * 2.0); // 261130Cl 変更前
                    // 261130Cl 修正 (issue #11): 扇形は χ の設定 (基準方向・回転) に従うので、検出器上の方位角に直して渡す。矩形の帯の角度は初めから検出器上の方位角
                    ellipseParameters[n++].Add(crystal[profileNumber].Plane[i].MillimeterObs,
                        radioButtonSector.Checked ? Ring.ChiToAzimuth((double)j / NumberOfDirection * Math.PI * 2.0) : (double)j / NumberOfDirection * Math.PI * 2.0);

            if (backgroundWorkerRefine.CancellationPending) return null;

            toolStripProgressBar1.Value = (int)((startProgress + (double)j / NumberOfDirection * (progress - startProgress)) * toolStripProgressBar1.Maximum);
            toolStripStatusLabel1.Text = $"Calculating ...Progress: {100.0 * toolStripProgressBar1.Value / toolStripProgressBar1.Maximum:f2}%" +
                $"   Elapsed time: {sw.ElapsedMilliseconds / 1000.0:f2}sec.," +
                $"   Estimated remaining time: {(double)(toolStripProgressBar1.Maximum - toolStripProgressBar1.Value) / toolStripProgressBar1.Value * sw.ElapsedMilliseconds / 1000.0:f2} sec.";

            Application.DoEvents();
            if (backgroundWorkerRefine.CancellationPending) return null; // 261217Cl 追加 (N2-134): 上の DoEvents の間に押された停止で、次の方向へ進まない
        }
        //5方向以上のデータを得られたリングのみ採用する
        for (int i = ellipseParameters.Count - 1; i >= 0; i--)
        {
            int n = 0;
            for (int j = 0; j < ellipseParameters[i].millimeters.Count; j++)
                if (!double.IsNaN(ellipseParameters[i].millimeters[j]))
                    n++;
            if (n < 5)
                ellipseParameters.RemoveAt(i);
        }

        if (ellipseParameters.Count < 2)
            if (!(!checkBoxRefineWaveLength.Checked && checkBoxRefineFilmDistance.Checked && !checkBoxRefinePixelSize.Checked && !checkBoxRefineTiltCorrection.Checked))
                //集まった楕円情報が1つ以下で、かつカメラ長だけをフィッティングしたい場合でなければ･･･
            {
                refineStopReason = Crystallography.Localization.Loc(en: "Stopped: fewer than 2 rings were found in 5 or more directions.", ja: "止めた: 5 方向以上で見つかったリングが 2 本未満。"); // 261217Cl 追加 (N2-122)
                backgroundWorkerRefine.CancelAsync();
            }

        backgroundWorkerRefine.ReportProgress(0);

        return ellipseParameters;

    }

    /// <summary>
    /// 現在読み込まれている画像を使ってピクセルの形を求めます。
    /// </summary>
    private void SetPixelShape(List<EllipseParameter> ellipses, bool distortion)
    {
        //Geometry.GetPixelShape([.. ellipses], ref IP.PixSizeX, ref IP.PixSizeY, ref IP.ksi, ref PixSizeXDev, ref PixSizeYDev, ref KsiDev, distortion); // 261217Cl 変更前
        // 261217Cl 変更 (N2-65): 使える楕円が無く値を変えなかった (false) ときは、表示を書き換えず、完了の表示で失敗を知らせる
        //   フラグは最後の試行の結果 (途中で失敗しても、後の反復で求まれば下ろす。N2-121)
        pixelShapeFailed = !Geometry.GetPixelShape([.. ellipses], ref IP.PixSizeX, ref IP.PixSizeY, ref IP.ksi, ref PixSizeXDev, ref PixSizeYDev, ref KsiDev, distortion);
        if (pixelShapeFailed) return;

        textBoxRefinedPixelKsi.RadianValue = IP.ksi;
        //textBoxRefinedPixelKsiDev.RadianValue = KsiDev; // 261217Cl 変更前
        if (distortion) textBoxRefinedPixelKsiDev.RadianValue = KsiDev; // 261217Cl 変更 (N2-123): KsiDev は歪みを求めたときだけ更新される
        else textBoxRefinedPixelKsiDev.Value = double.NaN;

        textBoxRefinedPixelSizeX.Value = IP.PixSizeX;
        textBoxPixelSizeXDev.Value = PixSizeXDev;

        textBoxRefinedPixelSizeY.Value = IP.PixSizeY;
        textBoxPixelSizeYDev.Value = PixSizeYDev;

        DrawPixelSizeX();
        DrawPixelSizeY();
        DrawPixelKsi();
    }


    /// <summary>
    /// 球面補正
    /// </summary>
    /// <param name="searchRange"></param>
    /// <param name="iterationNum"></param>
    /// <param name="progress"></param>
    private void SetSphericfalCorrection(List<EllipseParameter> ellipses, bool IsPrimary)
    {
        //まず各楕円の中心位置および各楕円の平均半径を求める。
        double radiusInverse = numericalTextBoxRefinedSphericalRadius.Value / 1000;
        double radiusInverseDev = 0;

        FindParameter.FindSphericalCorrection(ellipses, WaveLength, IsPrimary ? FilmDistance[0] : FilmDistance[1], ref radiusInverse, ref radiusInverseDev);

        numericalTextBoxRefinedSphericalRadius.Value = radiusInverse * 1000;
        numericalTextBoxRadiusInverseDev.Value = radiusInverseDev * 1000;
        IP.SpericalRadiusInverse = radiusInverse;


    }

    //260413Cl 追加: 2イメージでまとめて球面補正を適用する
    private void SetSphericfalCorrection(List<EllipseParameter> ellipses1, List<EllipseParameter> ellipses2)
    {
        if (ellipses1 == null || ellipses2 == null) return;

        //各イメージから補正量(デルタ)と誤差を個別に算出 (初期値 0 で呼ぶと += によりデルタが取れる)
        double delta1 = 0, delta2 = 0, dev1 = 0, dev2 = 0;
        FindParameter.FindSphericalCorrection(ellipses1, WaveLength, FilmDistance[0], ref delta1, ref dev1);
        FindParameter.FindSphericalCorrection(ellipses2, WaveLength, FilmDistance[1], ref delta2, ref dev2);

        //波長補正と同じ重み付き合成 (Count / dev^2)
        double weight1 = dev1 > 0 && !double.IsInfinity(dev1) ? ellipses1.Count / (dev1 * dev1) : 0;
        double weight2 = dev2 > 0 && !double.IsInfinity(dev2) ? ellipses2.Count / (dev2 * dev2) : 0;
        if (weight1 + weight2 <= 0) return;

        double delta = (delta1 * weight1 + delta2 * weight2) / (weight1 + weight2);
        double dev = Math.Sqrt(1 / (weight1 + weight2));

        double radiusInverse = numericalTextBoxRefinedSphericalRadius.Value / 1000 + delta;
        numericalTextBoxRefinedSphericalRadius.Value = radiusInverse * 1000;
        numericalTextBoxRadiusInverseDev.Value = dev * 1000;
        IP.SpericalRadiusInverse = radiusInverse;
    }

    /// <summary>
    /// このモードでは一発で傾き、オフセットを求める
    /// </summary>
    /// <param name="searchRange"></param>
    /// <param name="iterationNum"></param>
    /// <param name="progress"></param>
    private void SetTiltCorrection(List<EllipseParameter> ellipses, bool IsPrimary)
    {
        //まず各楕円の中心位置および各楕円の平均半径を求める。
        if (ellipses == null) return;
        List<PointD> EllipseCenter = [];
        // List<double> Radius = []; // (261106Ch) Previous growable empty list.
        List<double> Radius = [with(capacity: ellipses.Count)]; // (261106Ch) One radius is appended for every input ellipse.
        PointD p = new PointD();
        for (int i = 0; i < ellipses.Count; i++)
        {
            double temp = 0;
            int n = 0;
            for (int j = 0; j < ellipses[i].millimeters.Count; j++)
                if (!double.IsNaN(ellipses[i].millimeters[j]))
                {
                    temp += ellipses[i].millimeters[j];
                    n++;
                }
            //Radius.Add(temp / n); // 261124Cl 変更: 下の中心計算が成功したときだけ、中心と組で追加する

            List<PointD> pt = [];
            for (int j = 0; j < ellipses[i].points.Count; j++)
                if (!double.IsNaN(ellipses[i].points[j].X))
                    pt.Add(ellipses[i].points[j]);

            p = Geometry.GetEllipseCenter([.. pt]);

            if (!double.IsNaN(p.X) && !double.IsNaN(p.Y))
            {
                EllipseCenter.Add(p);
                Radius.Add(temp / n); // 261124Cl 変更: 中心が求まらないリングの半径が次のリングの中心と組になり、添字がずれていた
            }
        }

        PointD centerOffset = new PointD(0, 0);//このときのCenterOffsetはmillimeter単位
        SetRefinedIntegralProperty(IsPrimary);

        if (EllipseCenter.Count < 2) return; // 261124Cl 追加: 傾斜は 2 組以上の中心と半径から求める。足りなければ更新しない

        double phiDev = 0, tauDev = 0;
        PointD centerOffsetDev = new PointD();
        //Geometry.GetTiltAndOffset([.. EllipseCenter], [.. Radius], FilmDistance[0], ref centerOffset, ref centerOffsetDev, ref IP.tau, ref tauDev, ref IP.phi, ref phiDev);
        // 261124Cl 変更: secondary では secondary のカメラ長 (FilmDistance[1] = primary + 差) を使う (SetSphericfalCorrection と同じ選び方)
        //Geometry.GetTiltAndOffset([.. EllipseCenter], [.. Radius], IsPrimary ? FilmDistance[0] : FilmDistance[1], ref centerOffset, ref centerOffsetDev, ref IP.tau, ref tauDev, ref IP.phi, ref phiDev); // 261125Cl 変更前
        // 261125Cl 変更: Crystallography 48caf95 から、リング対ごとの u = X − Y·tanξ の標本標準偏差 (mm) を戻り値で返す (XY の相関も含む)。下で中心 X の誤差に使う
        var centerUDev = Geometry.GetTiltAndOffset([.. EllipseCenter], [.. Radius], IsPrimary ? FilmDistance[0] : FilmDistance[1], ref centerOffset, ref centerOffsetDev, ref IP.tau, ref tauDev, ref IP.phi, ref phiDev, IP.ksi);

        //center位置をPixel単位に変換
        //p.X = centerOffset.X / IP.PixSizeX - centerOffset.Y * Math.Tan(IP.ksi) / IP.PixSizeY;
        // 261124Cl 変更: 順変換は x_mm = Δx_px * PixSizeX + y_mm * tan(ξ) (Ring.ConvertCoordinateFromDetectorToRealSpace、FormProperty の足位置計算と同じ)。
        //   その逆は Δx_px = (x_mm - y_mm * tan(ξ)) / PixSizeX。旧式は y 由来の項を PixSizeY で割っていた (PixSizeX = PixSizeY または ξ = 0 なら同一)。誤差 (Dev) の式は据え置き
        p.X = (centerOffset.X - centerOffset.Y * Math.Tan(IP.ksi)) / IP.PixSizeX;
        p.Y = centerOffset.Y / IP.PixSizeY;
        //centerOffsetDev.X = centerOffsetDev.X / IP.PixSizeX - centerOffsetDev.Y * Math.Tan(IP.ksi) / IP.PixSizeY; // 261125Cl 変更前: 標準偏差の引き算で、Y の項を PixSizeY で割っていた
        // 261125Cl 変更: 中心 X の誤差は u = X − Y·tanξ の標本標準偏差 (Crystallography 48caf95 の戻り値) を PixSizeX で割ったもの。有効なリング対が 2 組未満なら NaN
        centerOffsetDev.X = centerUDev / IP.PixSizeX;
        centerOffsetDev.Y = centerOffsetDev.Y / IP.PixSizeY;

        //260413Cl 一回あたりの中心位置変化量を ±1 pixel にクランプ (発散防止)
        p.X = Math.Clamp(p.X, -1.0, 1.0);
        p.Y = Math.Clamp(p.Y, -1.0, 1.0);

        if (IsPrimary)
        {
            IP.CenterX = numericalTextBoxPrimaryCenterPositionX.Value + p.X;
            IP.CenterY = numericTextBoxPrimaryCenterPositionY.Value + p.Y;
        }
        else
        {
            IP.CenterX = numericTextBoxSecondaryCenterPositionX.Value + p.X;
            IP.CenterY = numericTextBoxSecondaryCenterPositionY.Value + p.Y;
        }


        //現在読み込んでいるのがprimaryかsecondaryかに応じてCenterPositionを設定
        if (IsPrimary)
        {
            numericalTextBoxPrimaryCenterPositionX.Value = IP.CenterX;
            numericalTextBoxPrimaryCenterPositionXDev.Value = centerOffsetDev.X;
            numericTextBoxPrimaryCenterPositionY.Value = IP.CenterY;
            numericalTextBoxPrimaryCenterPositionYDev.Value = centerOffsetDev.Y;

            textBoxRefinedPrimaryPhi.RadianValue = IP.phi;
            textBoxRefinedPrimaryPhiDev.RadianValue = phiDev;
            textBoxRefinedPrimaryTau.RadianValue = IP.tau;
            textBoxRefinedPrimaryTauDev.RadianValue = tauDev;

        }
        else
        {
            numericTextBoxSecondaryCenterPositionX.Value = IP.CenterX;
            numericTextBoxSecondaryCenterPositionXDev.Value = centerOffsetDev.X;
            numericTextBoxSecondaryCenterPositionY.Value = IP.CenterY;
            numericTextBoxSecondaryCenterPositionYDev.Value = centerOffsetDev.Y;

            textBoxRefinedSecondaryPhi.RadianValue = IP.phi;
            textBoxRefinedSecondaryPhiDev.RadianValue = phiDev;
            textBoxRefinedSecondaryTau.RadianValue = IP.tau;
            textBoxRefinedSecondaryTauDev.RadianValue = tauDev;

        }
        DrawTiltCorrection(EllipseCenter, centerOffset, IsPrimary);

        DrawPhi(true, IsPrimary);
        DrawTau(true, IsPrimary);
    }


    /// <summary>
    /// 中心位置のみを決める
    /// </summary>
    /// <param name="searchRange"></param>
    /// <param name="iterationNum"></param>
    /// <param name="progress"></param>
    private void SetCenterPosition(List<EllipseParameter> ellipses, bool IsPrimary)
    {
        //まず各楕円の中心位置および各楕円の平均半径を求める。
        if (ellipses == null) return;
        List<PointD> EllipseCenter = [];
        List<double> Radius = [];
        PointD p = new PointD();
        for (int i = 0; i < ellipses.Count; i++)
        {
            List<PointD> pt = [];
            for (int j = 0; j < ellipses[i].points.Count; j++)
                if (!double.IsNaN(ellipses[i].points[j].X))
                    pt.Add(ellipses[i].points[j]);

            p = Geometry.GetEllipseCenter([.. pt]);

            if (!double.IsNaN(p.X) && !double.IsNaN(p.Y))
                EllipseCenter.Add(p);
        }

        if (EllipseCenter.Count == 0) return; // 261125Cl 追加: 有効なリング中心が 1 つも無いと Average が例外を投げる

        //260413Cl LINQ Average で平均中心を計算 (CenterOffset は mm 単位)
        PointD centerOffset = new(
            EllipseCenter.Average(p => p.X),
            EllipseCenter.Average(p => p.Y));
        SetRefinedIntegralProperty(IsPrimary);

        PointD centerOffsetDev= new PointD();

        //center位置をPixel単位に変換
        //p.X = centerOffset.X / IP.PixSizeX - centerOffset.Y * Math.Tan(IP.ksi) / IP.PixSizeY;
        p.X = (centerOffset.X - centerOffset.Y * Math.Tan(IP.ksi)) / IP.PixSizeX; // 261124Cl 変更: SetTiltCorrection と同じく、順変換 x_mm = Δx_px * PixSizeX + y_mm * tan(ξ) の正しい逆変換にする
        p.Y = centerOffset.Y / IP.PixSizeY;
        //centerOffsetDev.X = centerOffsetDev.X / IP.PixSizeX - centerOffsetDev.Y * Math.Tan(IP.ksi) / IP.PixSizeY; // 261125Cl 変更前
        //centerOffsetDev.Y = centerOffsetDev.Y / IP.PixSizeY; // 261125Cl 変更前
        // 261125Cl 変更: この経路はリング中心を平均するだけで偏差を推定していない (centerOffsetDev は常に (0,0)) ので、0 ではなく NaN (算出不可) を出す
        centerOffsetDev = new PointD(double.NaN, double.NaN);

        //260413Cl 一回あたりの中心位置変化量を ±1 pixel にクランプ (発散防止)
        p.X = Math.Clamp(p.X, -1.0, 1.0);
        p.Y = Math.Clamp(p.Y, -1.0, 1.0);

        if (IsPrimary)
        {
            IP.CenterX = numericalTextBoxPrimaryCenterPositionX.Value + p.X;
            IP.CenterY = numericTextBoxPrimaryCenterPositionY.Value + p.Y;
        }
        else
        {
            IP.CenterX = numericTextBoxSecondaryCenterPositionX.Value + p.X;
            IP.CenterY = numericTextBoxSecondaryCenterPositionY.Value + p.Y;
        }


        //現在読み込んでいるのがprimaryかsecondaryかに応じてCenterPositionを設定
        if (IsPrimary)
        {
            numericalTextBoxPrimaryCenterPositionX.Value = IP.CenterX;
            numericalTextBoxPrimaryCenterPositionXDev.Value = centerOffsetDev.X;
            numericTextBoxPrimaryCenterPositionY.Value = IP.CenterY;
            numericalTextBoxPrimaryCenterPositionYDev.Value = centerOffsetDev.Y;
        }
        else
        {
            numericTextBoxSecondaryCenterPositionX.Value = IP.CenterX;
            numericTextBoxSecondaryCenterPositionXDev.Value = centerOffsetDev.X;
            numericTextBoxSecondaryCenterPositionY.Value = IP.CenterY;
            numericTextBoxSecondaryCenterPositionYDev.Value = centerOffsetDev.Y;
        }
        DrawTiltCorrection(EllipseCenter, centerOffset, IsPrimary);
    }

    //残差を見積もる
    private void GetResidual(List<EllipseParameter> ellipses)
    {
        if (ellipses == null) return;

        double residual = 0;
        int n = 0;
        for (int i = 0; i < ellipses.Count; i++)
            for (int j = 0; j < ellipses[i].millimeters.Count; j++)
            {
                if (!double.IsNaN(ellipses[i].millimeters[j]))
                {
                    double temp = (ellipses[i].millimeters[j] - ellipses[i].millimeterCalc) * 100;
                    residual += temp * temp;
                    n++;
                }
            }
        residual = Math.Sqrt(residual / 10000) / n;
        DrawResidual(residual);
    }
    //残差を見積もる (powerPlay用)
    private static double GetResidualForPowerPlay(List<EllipseParameter> ellipses)
    {
        if (ellipses == null) return 1;
        double residual = 0;
        int n = 0;
        for (int i = 0; i < ellipses.Count; i++)
            for (int j = 0; j < ellipses[i].millimeters.Count; j++)
            {
                if (!double.IsNaN(ellipses[i].millimeters[j]))
                {
                    double temp = (ellipses[i].millimeters[j] - ellipses[i].millimeterCalc) * 100;
                    residual += temp * temp;
                    n++;
                }
            }
        return Math.Sqrt(residual / 10000) / n;
    }


    #region フィッティング後のピーク値を使って各種パラメータを決めるルーチン
    //1枚のイメージの複数のピークの距離の比を使って波長を求める。テキストボックスもセット
    private void GetWaveLengthFromMultiPeaks(List<EllipseParameter> ellipses)
    {
        FindParameter.FindWaveLengthFromMultiPeaks(ellipses, ref WaveLength, ref WaveLengthDev);
        
        textBoxRefinedWaveLength.Value = WaveLength * 10;
        textBoxWaveLengthDev.Value = WaveLengthDev * 10;
        IP.WaveLength = WaveLength;
        DrawWaveLength();
    }

    //2枚のイメージの複数のピークの距離の比を使って波長を求める。テキストボックスもセット
    private void GetWaveLengthFromMultiPeaks(List<EllipseParameter> ellipses1, List<EllipseParameter> ellipses2)
    {
        if (ellipses1 == null || ellipses2 == null) return;
        double WaveLength1, WaveLength2, WaveLengthDev1, WaveLengthDev2;
        WaveLength1 = WaveLength2 = WaveLength;
        WaveLengthDev1 = WaveLengthDev2 = 1;
        FindParameter.FindWaveLengthFromMultiPeaks(ellipses1, ref WaveLength1, ref WaveLengthDev1);
        FindParameter.FindWaveLengthFromMultiPeaks(ellipses2, ref WaveLength2, ref WaveLengthDev2);
        double weight1 = ellipses1.Count / WaveLengthDev1 / WaveLengthDev1;
        double weight2 = ellipses2.Count / WaveLengthDev2 / WaveLengthDev2;
        WaveLength = (WaveLength1 * weight1 + WaveLength2 * weight2) / (weight1 + weight2);
        WaveLengthDev = Math.Sqrt(1 / (weight1 + weight2));

        textBoxRefinedWaveLength.Value = WaveLength * 10;
        textBoxWaveLengthDev.Value = WaveLengthDev * 10;
        IP.WaveLength = WaveLength;
        DrawWaveLength();
    }

    //固定のピクセル形状と2枚のイメージを使って波長を求める。テキストボックスもセット
    private void GetWaveLengthFromTwoImageFixedPixelShape(List<EllipseParameter> ellipses1, List<EllipseParameter> ellipses2)
    {
        double WaveLength1, WaveLength2, WaveLengthDev1, WaveLengthDev2;
        WaveLength1 = WaveLength2 = WaveLengthDev1 = WaveLengthDev2 = 0;
        FindParameter.FindWaveLengthFromFixedPixelSize(ellipses1, FilmDistance[0], ref WaveLength1, ref WaveLengthDev1);
        FindParameter.FindWaveLengthFromFixedPixelSize(ellipses2, FilmDistance[1], ref WaveLength2, ref WaveLengthDev2);

        double weight1 = ellipses1.Count / WaveLengthDev1 / WaveLengthDev1;
        double weight2 = ellipses2.Count / WaveLengthDev2 / WaveLengthDev2;
        WaveLength = (WaveLength1 * weight1 + WaveLength2 * weight2) / (weight1 + weight2);
        WaveLengthDev = Math.Sqrt(1 / (weight1 + weight2));

        textBoxRefinedWaveLength.Value = WaveLength * 10;
        textBoxWaveLengthDev.Value = WaveLengthDev * 10;
        IP.WaveLength = WaveLength;
        DrawWaveLength();
    }

    //1枚のイメージを使ってフィルム距離を求める。テキストボックスもセット
    private void GetFilmDistanceFromOneImage(List<EllipseParameter> ellipses)
    {
        FindParameter.FindFilmDistanceFromWaveLength(ellipses, WaveLength, ref FilmDistance[0], ref FilmDistanceDev);
        textBoxRefinedPrimaryFilmDistance.Value = FilmDistance[0];
        textBoxCameraLengthDev.Value = FilmDistanceDev;
        IP.FilmDistance = FilmDistance[0];
        DrawFilmDistance();
    }
    //2枚のイメージを使ってフィルム距離を求める。テキストボックスもセット
    private void GetFilmDistanceFromTwoImage(List<EllipseParameter> ellipse1, List<EllipseParameter> ellipse2)
    {
        FindParameter.FindFilmDistanceFromDiscrepancy(ellipse1, ellipse2, FilmDistanceDiscrepancy, ref FilmDistance[0], ref FilmDistanceDev);
        textBoxRefinedPrimaryFilmDistance.Value = FilmDistance[0];
        textBoxCameraLengthDev.Value = FilmDistanceDev;
        FilmDistance[1] = FilmDistance[0] + FilmDistanceDiscrepancy;
        DrawFilmDistance();
    }
    #endregion

    #region 最適化のメインルーチン

    System.Diagnostics.Stopwatch sw = new System.Diagnostics.Stopwatch();
    //最適化ボタン押下
    private void buttonExecuteRefinements_Click(object sender, EventArgs e)
    {
        if (backgroundWorkerRefine.IsBusy)
            return;

        setHorizontalMode();

        if (!checkBoxRefleshMainform.Checked) formMain.SkipDrawing = false;
        IsSkipTextChangeEvent = true;
        CheckForIllegalCrossThreadCalls = false;
        buttonStopRefinements.Enabled = true;
        checkBoxShowEachPeaks.Visible = true;
        checkBoxShowEachPeaks.Checked = true;
        flowLayoutPanel1.Visible = false;
        buttonExecuteRefinements.Enabled = false;

        this.panel1.Enabled = false;
        if (!checkBoxMouseOperation.Checked)
            pictureBoxMain.Enabled = false;

        if (backgroundWorkerRefine.IsBusy)
            backgroundWorkerRefine.CancelAsync();
        else
            backgroundWorkerRefine.RunWorkerAsync();

    }

    private void buttonStopRefinements_Click(object sender, EventArgs e)
    {
        backgroundWorkerRefine.CancelAsync();
        resetHorizontalMode();
    }

    //最適化スレッドが終了したとき
    private void backgroundWorkerRefine_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
    {
        while (backgroundWorkerRefine.IsBusy)
            Thread.Sleep(100);

        sw.Stop();
        resetHorizontalMode();
        // 261217Cl 追加: 精密化の途中の例外 (例: Ring.GetProfileForFindTiltCorrection の準備の失敗・画像を読めない) を黙って捨てずに表示する (以前は e.Error を見ていなかった)
        //   取り消し (自動で止めたときはその理由、N2-122) は DoWork が e.Cancel で伝える (N2-124)
        if (e.Error != null)
            toolStripStatusLabel1.Text = Crystallography.Localization.Loc(en: "Refinement stopped: ", ja: "精密化が止まった: ") + e.Error.Message;
        else if (e.Cancelled)
            toolStripStatusLabel1.Text = refineStopReason ?? Crystallography.Localization.Loc(en: "Cancelled.", ja: "取り消した。");
        formMain.toolStripStatusLabel.Text = Crystallography.Localization.Loc(en: "Calculating Time (Find Parameter):  ", ja: "計算時間 (パラメータ探索):  ", de: "Berechnungszeit (Parameter finden):  ", fr: "Temps de calcul (Rechercher le paramètre) :  ", es: "Tiempo de cálculo (Buscar parámetro):  ", pt: "Tempo de cálculo (Encontrar parâmetro):  ", it: "Tempo di calcolo (Trova parametro):  ", ru: "Время вычисления (Поиск параметра):  ", zhHans: "计算时间（查找参数）：  ", zhHant: "計算時間 (尋找參數):  ", ko: "계산 시간 (Find Parameter):  ") + (sw.ElapsedMilliseconds).ToString() + "ms";

        IsSkipTextChangeEvent = false;


        buttonStopRefinements.Enabled = false;
        checkBoxShowEachPeaks.Visible = false;
        checkBoxShowEachPeaks.Checked = false;
        buttonExecuteRefinements.Enabled = true;
        this.panel1.Enabled = true;
        pictureBoxMain.Enabled = true;
        flowLayoutPanel1.Visible = !checkBoxUseStandardCrystal.Checked;
        
        formMain.SkipDrawing = false;
        formMain.FormProperty.radioButtonRectangle.Checked = true;
        formMain.FormProperty.comboBoxRectangleDirection.SelectedIndex = 0;
        resetHorizontalMode();
    }
    //最適化スレッドの開始イベント発生時
    private void backgroundWorkerRefine_DoWork(object sender, DoWorkEventArgs e)
    {
        //RefineParameters(); // 261217Cl 変更前
        // 261217Cl 変更 (N2-120・N2-124・N2-130): 取り消しを完了の処理へ e.Cancelled で伝える (CancellationPending は完了の処理の前に下ろされる)。
        //   CollectEllipses が取り消しで投げる OperationCanceledException だけを取り消しとして受け、ほかの例外はそのまま e.Error へ
        try { RefineParameters(); }
        catch (OperationCanceledException) when (backgroundWorkerRefine.CancellationPending) { } // 261217Cl (N2-133): 取り消したときの例外だけ
        e.Cancel = backgroundWorkerRefine.CancellationPending;
    }

    private void RefineParameters()
    {
        if (crystal[0].Plane == null) return;
        pixelShapeFailed = false; // 261217Cl 追加 (N2-65)
        refineStopReason = null; // 261217Cl 追加 (N2-122)

        //チェックされているものを設定
        for (int i = 0; i < 2; i++)
            for (int j = 0; j < crystal[i].Plane.Count; j++)
                crystal[i].Plane[j].IsFittingChecked = (bool)dataGridView.Rows[j].Cells[2 + i * 2].Value;

        //チェックされているもの少なすぎないか
        int n = 0;
        for (int i = 0; i < crystal[0].Plane.Count; i++)
            if (crystal[0].Plane[i].IsFittingChecked)
                n++;
        //カメラ長だけを計算したいときに備える

        if (n < 3)
            if (!(!checkBoxRefineWaveLength.Checked && checkBoxRefineFilmDistance.Checked && !checkBoxRefinePixelSize.Checked && !checkBoxRefineTiltCorrection.Checked))
                return;

        //2イメージのとき
        if (textBoxSecondaryFileName.Text != "")
        {
            //チェックされているもの少なすぎないか
            n = 0;
            for (int i = 0; i < crystal[1].Plane.Count; i++)
                if (crystal[1].Plane[i].IsFittingChecked)
                    n++;
            if (n < 3)
                if (!(!checkBoxRefineWaveLength.Checked && checkBoxRefineFilmDistance.Checked && !checkBoxRefinePixelSize.Checked && !checkBoxRefineTiltCorrection.Checked))
                    return;

            //同時に選ばれているものが最低一枚はあるか
            bool flag = false;
            for (int i = 0; i < crystal[0].Plane.Count && i < crystal[1].Plane.Count; i++)
                if (crystal[0].Plane[i].IsFittingChecked && crystal[1].Plane[i].IsFittingChecked)
                    flag = true;
            //if (flag == false)
            if (!flag)//260413Cl
                return;
        }

        textBoxRefinedPrimaryPhi.Value = textBoxTiltCorrectionPrimaryPhi.Value;
        textBoxRefinedPrimaryTau.Value = textBoxTiltCorrectionPrimaryTau.Value;
        textBoxRefinedSecondaryPhi.Value = textBoxTiltCorrectionSecondaryPhi.Value;
        textBoxRefinedSecondaryTau.Value = textBoxTiltCorrectionSecondaryTau.Value;
        textBoxRefinedWaveLength.Value = textBoxWaveLength.Value;
        textBoxRefinedPixelSizeX.Value = textBoxPixelSizeX.Value;
        textBoxRefinedPixelSizeY.Value = textBoxPixelSizeY.Value;
        textBoxRefinedPixelKsi.Value = textBoxPixelKsi.Value;

        textBoxRefinedPrimaryFilmDistance.Value = numericTextBoxPrimaryFilmDistance.Value;

        numericalTextBoxRefinedSphericalRadius.Value = numericalTextBoxSphericalRadius.Value;

        textBoxWaveLengthDev.Text = "N.A.";
        //textBoxPixelSizeXDev.Text = "N.A."; // 261217Cl 変更前 (2 行: 表示だけを変え、内部の値は前のまま残っていた)
        //textBoxPixelSizeYDev.Text = "N.A.";
        // 261217Cl 変更 (N2-123・N2-127): 前の精密化の偏差を値ごと消す (NaN は NaNText の "N.A." で表示する)
        PixSizeXDev = PixSizeYDev = KsiDev = double.NaN;
        textBoxPixelSizeXDev.Value = textBoxPixelSizeYDev.Value = textBoxRefinedPixelKsiDev.Value = double.NaN;
        textBoxCameraLengthDev.Text = "N.A.";

        formMain.IP.Mode = HorizontalAxis.Length;//アングルモードかピクセルモードか
        formMain.FormProperty.radioButtonRectangle.Checked = true;
        formMain.FormProperty.checkBoxRectangleIsBothSide.Checked = false;

        int Repetition = (int)numericUpDownRepitition.Value;

        sw.Reset();
        sw.Start();
        toolStripProgressBar1.Value = 0;

        //260413Cl 前回実行時の残留値を初期化 (1周目の Hk 初期推定にゴミが混じるのを防ぐ)
        hk_theta[0] = hk_theta[1] = 0;
        hk_a[0] = hk_a[1] = 0;

        List<EllipseParameter> ellipsesPrimary = [];
        List<EllipseParameter> ellipsesSecondary = [];

        if (checkBoxRefineTiltCorrection.Checked)
            IP.IsTiltCorrection = true;

        if (textBoxSecondaryFileName.Text == "")//1イメージのとき
        {
            SetRefinedIntegralProperty(true);
            //SetImage(true); // 261217Cl 変更前
            if (!SetImage(true)) throw new InvalidDataException(Crystallography.Localization.Loc(en: "Failed to read the image.", ja: "画像を読めなかった。")); // 261217Cl 追加 (N2-118): 前の画像で精密化を続けない (完了の処理で表示する)

            for (int j = 0; j < Repetition; j++)
            {
                if (j == 0)
                {
                    ellipsesPrimary = CollectEllipses(0.2 / Repetition, true);
                    if (backgroundWorkerRefine.CancellationPending) return;
                    GetResidual(ellipsesPrimary);
                }
                if (backgroundWorkerRefine.CancellationPending) return;

                if (checkBoxRefineWaveLength.Checked)
                    GetWaveLengthFromMultiPeaks(ellipsesPrimary);//X線の波長をもとめる

                //260413Cl 順序入替: WL → FD → Center → Tilt → Spherical → Pixel
                //カメラ長補正
                if (checkBoxRefineFilmDistance.Checked)
                    GetFilmDistanceFromOneImage(ellipsesPrimary);//フィルムの距離をもとめる

                //Tilt補正もPixelSize補正もしないが、CenterPositionだけ補正する場合
                if (!checkBoxRefineTiltCorrection.Checked && !checkBoxRefinePixelSize.Checked && checkBoxCenterPosition.Checked)
                {
                    //ellipsesPrimary = CollectEllipses((j + 0.5) / Repetition, true);
                    if (backgroundWorkerRefine.CancellationPending) return;
                    SetCenterPosition(ellipsesPrimary, true);
                }

                //Tilt補正
                if (checkBoxRefineTiltCorrection.Checked)
                {
                    ellipsesPrimary = CollectEllipses((j + 0.5) / Repetition, true);
                    if (backgroundWorkerRefine.CancellationPending) return;
                    SetTiltCorrection(ellipsesPrimary, true);
                }

                //Spherical補正 (tilt 補正後の中心に依存するため tilt の後に実行)
                if (checkBoxSphericalCorrection.Checked)
                {
                    ellipsesPrimary = CollectEllipses((j + 0.65) / Repetition, true);
                    if (backgroundWorkerRefine.CancellationPending) return;
                    SetSphericfalCorrection(ellipsesPrimary, true);
                }
                //Pixel Size & Distortion補正
                if (checkBoxRefinePixelSize.Checked)
                {
                    ellipsesPrimary = CollectEllipses((j + 0.8) / Repetition, true);
                    if (backgroundWorkerRefine.CancellationPending) return;
                    SetPixelShape(ellipsesPrimary, checkBoxRefinePixelDistortion.Checked);
                }

                ellipsesPrimary = CollectEllipses((j + 1.0) / Repetition, true);
                GetResidual(ellipsesPrimary);
            }

        }//1イメージのとき終了

        else//2イメージのとき
        {
            for (int i = 0; i < Repetition; i++)
            {
                //primary
                if (i == 0)//最初の一回は  荒く決めなければいけないので逐一Collectする
                {
                    //260413Cl 提案1の単一イメージ予備リファイン削除を撤回 (Secondary collect の peak guidance に必要)
                    ellipsesPrimary = CollectEllipses(0.1 / Repetition, true);
                    if (backgroundWorkerRefine.CancellationPending) return;
                    GetResidual(ellipsesPrimary);

                    if (checkBoxRefineWaveLength.Checked)//X線の波長をもとめる
                        GetWaveLengthFromMultiPeaks(ellipsesPrimary);
                    if (checkBoxRefineFilmDistance.Checked)//カメラ長補正
                        GetFilmDistanceFromOneImage(ellipsesPrimary);//フィルムの距離をもとめる
                    ellipsesPrimary = CollectEllipses(0.2 / Repetition, true);
                    if (checkBoxRefineWaveLength.Checked)//X線の波長をもとめる
                        GetWaveLengthFromMultiPeaks(ellipsesPrimary);
                    if (checkBoxRefineFilmDistance.Checked)//カメラ長補正
                        GetFilmDistanceFromOneImage(ellipsesPrimary);//フィルムの距離をもとめる
                    FilmDistance[1] = FilmDistance[0] + FilmDistanceDiscrepancy;

                    //X線の波長をもとめる
                    if (checkBoxRefineWaveLength.Checked)
                    {
                        ellipsesSecondary = CollectEllipses(0.3 / Repetition, false);
                        //PixelShapeを求めるとき　＝＞PixelShapeに依存しないように波長を決めなければならない
                        if (checkBoxRefinePixelSize.Checked)
                            GetWaveLengthFromMultiPeaks(ellipsesPrimary, ellipsesSecondary);
                        else
                            GetWaveLengthFromTwoImageFixedPixelShape(ellipsesPrimary, ellipsesSecondary);
                        if (backgroundWorkerRefine.CancellationPending) return;
                    }

                    //FilmDistanceを決める
                    if (checkBoxRefineFilmDistance.Checked)
                    {
                        ellipsesSecondary = CollectEllipses(0.4 / Repetition, false);
                        ellipsesPrimary = CollectEllipses(0.5 / Repetition, true);
                        GetFilmDistanceFromTwoImage(ellipsesPrimary, ellipsesSecondary);
                        if (backgroundWorkerRefine.CancellationPending) return;
                    }

                    //260413Cl 順序入替: Tilt → Spherical (Spherical は tilt 補正後の中心に依存するため)
                    //Tilt補正
                    if (checkBoxRefineTiltCorrection.Checked)
                    {
                        //secondary
                        ellipsesSecondary = CollectEllipses(0.53 / Repetition, false);
                        if (backgroundWorkerRefine.CancellationPending) return;
                        SetTiltCorrection(ellipsesSecondary, false);

                        //primary
                        ellipsesPrimary = CollectEllipses(0.6 / Repetition, true);
                        if (backgroundWorkerRefine.CancellationPending) return;
                        SetTiltCorrection(ellipsesPrimary, true);
                        if (backgroundWorkerRefine.CancellationPending) return;
                    }

                    //Spherical補正 (2イメージまとめて)
                    if (checkBoxSphericalCorrection.Checked)
                    {
                        ellipsesPrimary = CollectEllipses(0.67 / Repetition, true);
                        ellipsesSecondary = CollectEllipses(0.73 / Repetition, false);
                        if (backgroundWorkerRefine.CancellationPending) return;
                        SetSphericfalCorrection(ellipsesPrimary, ellipsesSecondary);
                    }

                    //AspectRatio補正
                    if (checkBoxRefinePixelSize.Checked)
                    {
                        ellipsesPrimary = CollectEllipses(0.8 / Repetition, true);
                        if (backgroundWorkerRefine.CancellationPending) return;
                        SetPixelShape(ellipsesPrimary, checkBoxRefinePixelDistortion.Checked);
                    }

                    //残差をチェック
                    ellipsesPrimary = CollectEllipses(0.9 / Repetition, true);
                    GetResidual(ellipsesPrimary);
                }
                else//2回目以降のとき
                {
                    //secondary
                    ellipsesSecondary = CollectEllipses((i + 0.3333333) / Repetition, false);
                    if (backgroundWorkerRefine.CancellationPending) return;

                    //FilmDistanceを決める
                    if (checkBoxRefineFilmDistance.Checked)
                        GetFilmDistanceFromTwoImage(ellipsesPrimary, ellipsesSecondary);

                    //X線の波長をもとめる
                    if (checkBoxRefineWaveLength.Checked)
                    {
                        //PixelShapeを求めるとき　＝＞PixelShapeに依存しないように波長を決めなければならない
                        if (checkBoxRefinePixelSize.Checked)
                            GetWaveLengthFromMultiPeaks(ellipsesPrimary, ellipsesSecondary);
                        else
                            GetWaveLengthFromTwoImageFixedPixelShape(ellipsesPrimary, ellipsesSecondary);
                    }

                    //260413Cl 順序入替: Tilt → Spherical
                    //Tilt補正
                    if (checkBoxRefineTiltCorrection.Checked)
                    {
                        SetTiltCorrection(ellipsesSecondary, false);
                        SetTiltCorrection(ellipsesPrimary, true);

                    }

                    //Spherical補正 (2イメージまとめて)
                    if (checkBoxSphericalCorrection.Checked)
                    {
                        ellipsesPrimary = CollectEllipses((i + 0.45) / Repetition, true);
                        ellipsesSecondary = CollectEllipses((i + 0.50) / Repetition, false);
                        if (backgroundWorkerRefine.CancellationPending) return;
                        SetSphericfalCorrection(ellipsesPrimary, ellipsesSecondary);
                    }
                    //AspectRatio補正
                    if (checkBoxRefinePixelSize.Checked)
                    {
                        ellipsesPrimary = CollectEllipses((i + 0.66666666666) / Repetition, true);
                        if (backgroundWorkerRefine.CancellationPending) return;
                        SetPixelShape(ellipsesPrimary, checkBoxRefinePixelDistortion.Checked);
                    }
                    //残差をチェック
                    ellipsesPrimary = CollectEllipses((i + 1.0) / Repetition, true);
                    if (backgroundWorkerRefine.CancellationPending) return;
                    GetResidual(ellipsesPrimary);
                }

            }
        }//2imageモード終了

        if (backgroundWorkerRefine.CancellationPending) return; // 261217Cl 追加 (N2-120): 取り消した・自動で止めたときは「完了」と出さない (完了の処理で表示する)
        toolStripProgressBar1.Value = toolStripProgressBar1.Maximum;
        toolStripStatusLabel1.Text = string.Format(Crystallography.Localization.Loc(en: "Completed !  Elapsed time: {0}sec.", ja: "完了 !  経過時間: {0}秒", de: "Fertig !  Verstrichene Zeit: {0}Sek.", fr: "Terminé !  Temps écoulé : {0} s.", es: "¡Completado!  Tiempo transcurrido: {0}seg.", pt: "Concluído !  Tempo decorrido: {0}seg.", it: "Completato !  Tempo trascorso: {0}sec.", ru: "Завершено !  Затраченное время: {0}с.", zhHans: "已完成！  耗时：{0}秒。", zhHant: "已完成！  經過時間: {0}秒。", ko: "완료 !  경과 시간: {0}sec."), (sw.ElapsedMilliseconds / 1000.0).ToString("f2")); // 260626Cl Loc化
        if (pixelShapeFailed) // 261217Cl 追加 (N2-65): ピクセルの形を求められなかったことを知らせる (値は前のまま)
            toolStripStatusLabel1.Text += Crystallography.Localization.Loc(
                en: "   Pixel shape was not refined (no usable rings); the previous values are kept.",
                ja: "   ピクセルの形は求められなかった (使えるリングが無い)。前の値のまま。");
    }

    /// <summary>
    /// RefineParametersなどから呼び出されて、画面更新などを行う
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void backgroundWorkerRefine_ProgressChanged(object sender, ProgressChangedEventArgs e)
    {

    }


    #endregion

    //テキストボックスが変更されたとき
    private void textBox_TextChanged(object sender, EventArgs e)
    {
        if (IsSkipTextChangeEvent) return;
        IP.WaveLength = textBoxWaveLength.Value / 10;
        if (IP.WaveLength < 0.001) IP.WaveLength = 0.04;
        WaveLength = IP.WaveLength;

        IP.PixSizeX = textBoxPixelSizeX.Value;
        if (IP.PixSizeX < 0.00000000001) IP.PixSizeX = 0.1;

        IP.PixSizeY = textBoxPixelSizeY.Value;
        if (IP.PixSizeY < 0.00000000001) IP.PixSizeY = 0.1;

        IP.ksi = textBoxPixelKsi.RadianValue;

        IP.phi = textBoxTiltCorrectionPrimaryPhi.RadianValue;

        IP.tau = textBoxTiltCorrectionPrimaryTau.RadianValue;

        IP.SpericalRadiusInverse = numericalTextBoxSphericalRadius.Value / 1000;

        InitializeCrystalPlane();
        Fitting();
    }
    //FilmDistanceの変更
    private void numericTextBoxPrimaryFilmDistance_TextChanged(object sender, EventArgs e)
    {
        textBoxPrimaryFilmDistanceCopy.Value = numericTextBoxPrimaryFilmDistance.Value;
        textBoxPrimaryFilmDistanceCopy2.Value = numericTextBoxPrimaryFilmDistance.Value;
        if (IsSkipTextChangeEvent) return;

        FilmDistance[0] = numericTextBoxPrimaryFilmDistance.Value;

        FilmDistanceDiscrepancy = textBoxFilmDistanceDiscrepancy.Value;
        if (FilmDistance[0] - FilmDistanceDiscrepancy < 0)
            FilmDistanceDiscrepancy = 0;
        FilmDistance[1] = FilmDistanceDiscrepancy + FilmDistance[0];

        if (checkBoxUseStandardCrystal.Checked)
        {
            InitializeCrystalPlane();
            Fitting();
        }
    }

    //FilmDistanceの差が変更されたとき
    private void textBoxFilmDistanceDiscrepancy_TextChanged(object sender, EventArgs e)
    {
        if (IsSkipTextChangeEvent) return;
        //    try
        {
            FilmDistanceDiscrepancy = textBoxFilmDistanceDiscrepancy.Value;
            FilmDistance[0] = numericTextBoxPrimaryFilmDistance.Value;
        }
        //    catch { return; }
        FilmDistance[1] = FilmDistance[0] + FilmDistanceDiscrepancy;
        if (checkBoxUseStandardCrystal.Checked)
        {
            InitializeCrystalPlane();
            Fitting();
        }
    }
    private void textBoxPrimaryFileName_TextChanged(object sender, EventArgs e)
    {
        buttonPrimaryGetProfile.Enabled = textBoxPrimaryFileName.Text != "";
        buttonGetCenterPositionFromMainForm.Enabled = textBoxPrimaryFileName.Text != "";
        groupBoxSecondaryImage.Enabled = buttonPrimaryGetProfile.Enabled;
    }

    private void textBoxSecondaryFileName_TextChanged(object sender, EventArgs e)
    {
        buttonSecondaryGetProfile.Enabled = textBoxSecondaryFileName.Text != "";
        buttonGetCenterPositionFromMainForm2.Enabled = textBoxSecondaryFileName.Text != "";
    }

    //sendMainボタンが押されたとき
    private void buttonSendMainForm_Click(object sender, EventArgs e)
    {
        formMain.FormProperty.SkipEvent = true;
        formMain.FormProperty.CameraLength1Text = textBoxRefinedPrimaryFilmDistance.Text;
        formMain.FormProperty.numericBoxPixelSizeX.Value = textBoxRefinedPixelSizeX.Value;
        formMain.FormProperty.numericBoxPixelSizeY.Value = textBoxRefinedPixelSizeY.Value;
        formMain.FormProperty.numericBoxPixelKsi.Value = textBoxRefinedPixelKsi.Value;
        formMain.FormProperty.numericBoxTiltPhi.Value = textBoxRefinedPrimaryPhi.Value;
        formMain.FormProperty.numericBoxTiltTau.Value = textBoxRefinedPrimaryTau.Value;
        formMain.FormProperty.WaveLengthText = textBoxRefinedWaveLength.Text;
       
        formMain.FormProperty.numericBoxSphericalCorections.Value = numericalTextBoxRefinedSphericalRadius.Value;
        formMain.FormProperty.SkipEvent = false;
        formMain.FormProperty.DirectSpotPosition = new PointD(numericalTextBoxPrimaryCenterPositionX.Value, numericTextBoxPrimaryCenterPositionY.Value);
    }

    private void buttonSetInitioalParam_Click(object sender, EventArgs e)
    {
        numericTextBoxPrimaryFilmDistance.Text = formMain.FormProperty.CameraLength1Text;
        textBoxPixelSizeX.Value = formMain.FormProperty.numericBoxPixelSizeX.Value;
        textBoxPixelSizeY.Value = formMain.FormProperty.numericBoxPixelSizeY.Value;
        textBoxPixelKsi.Value = formMain.FormProperty.numericBoxPixelKsi.Value;
        textBoxTiltCorrectionPrimaryPhi.Value = formMain.FormProperty.numericBoxTiltPhi.Value;
        textBoxTiltCorrectionPrimaryTau.Value = formMain.FormProperty.numericBoxTiltTau.Value;
        textBoxWaveLength.Text = formMain.FormProperty.WaveLengthText;
        numericalTextBoxSphericalRadius.Value = formMain.FormProperty.numericBoxSphericalCorections.Value;

    }

    #region グラフを描画する部分


    List<List<PointD>> EllipseCenterPrimary = [];
    List<PointD> DirectSpotsPrimary = [];
    List<List<PointD>> EllipseCenterSecondary = [];
    List<PointD> DirectSpotsSecondary = [];
    Brush[] BrushesForAnalysis =
        [
                new SolidBrush(Color.MediumBlue),
                new SolidBrush(Color.Green), 
                new SolidBrush(Color.Red), 
                new SolidBrush(Color.Pink), 
                new SolidBrush(Color.Orange) 
            ];
    Pen[] PensForAnalysis =
        [ 
                new Pen(Color.MediumBlue),
                new Pen(Color.Green), 
                new Pen(Color.Red), 
                new Pen(Color.Pink), 
                new Pen(Color.Orange) 
            ];
    //引数無しのときはただ書くだけ
    private void DrawTiltCorrection(bool IsPrimary)
    {//textBoxPrimaryFileName.Text.EndsWith(formMain.fileName)
        if (IsPrimary)//今読み込んでいるのがprimaryのとき
            DrawTiltCorrectionMain(EllipseCenterPrimary, DirectSpotsPrimary, IsPrimary);
        else
            DrawTiltCorrectionMain(EllipseCenterSecondary, DirectSpotsSecondary, IsPrimary);
    }
    private void DrawTiltCorrection(List<PointD> pt, PointD centerOffset, bool IsPrimary)
    {
        if (IsPrimary)//今読み込んでいるのがprimaryのとき
        {
            if (EllipseCenterPrimary.Count >= 3)
            {
                EllipseCenterPrimary.RemoveAt(EllipseCenterPrimary.Count - 1);
                DirectSpotsPrimary.RemoveAt(DirectSpotsPrimary.Count - 1);
            }
            EllipseCenterPrimary.Insert(0, pt);
            DirectSpotsPrimary.Insert(0, centerOffset);
            DrawTiltCorrectionMain(EllipseCenterPrimary, DirectSpotsPrimary, IsPrimary);
            //中心の位置を補正
            if (DirectSpotsPrimary.Count > 0)
            {
                double offserX = DirectSpotsPrimary[0].X;
                double offsetY = DirectSpotsPrimary[0].Y;
                PointD temp;
                for (int i = 0; i < EllipseCenterPrimary.Count; i++)
                {
                    temp = DirectSpotsPrimary[i];
                    DirectSpotsPrimary.RemoveAt(i);
                    DirectSpotsPrimary.Insert(i, new PointD(temp.X - offserX, temp.Y - offsetY));

                    for (int j = 0; j < EllipseCenterPrimary[i].Count; j++)
                    {
                        temp = EllipseCenterPrimary[i][j];
                        EllipseCenterPrimary[i].RemoveAt(j);
                        EllipseCenterPrimary[i].Insert(j, new PointD(temp.X - offserX, temp.Y - offsetY));
                    }
                }
            }
        }
        else
        {
            if (EllipseCenterSecondary.Count >= 3)
            {
                EllipseCenterSecondary.RemoveAt(EllipseCenterSecondary.Count - 1);
                DirectSpotsSecondary.RemoveAt(DirectSpotsSecondary.Count - 1);
            }
            EllipseCenterSecondary.Insert(0, pt);
            DirectSpotsSecondary.Insert(0, centerOffset);
            DrawTiltCorrectionMain(EllipseCenterSecondary, DirectSpotsSecondary, IsPrimary);
            //中心の位置を補正
            if (DirectSpotsSecondary.Count > 0)
            {
                double offserX = DirectSpotsSecondary[0].X;
                double offsetY = DirectSpotsSecondary[0].Y;
                PointD temp;
                for (int i = 0; i < EllipseCenterSecondary.Count; i++)
                {
                    temp = DirectSpotsSecondary[i];
                    DirectSpotsSecondary.RemoveAt(i);
                    DirectSpotsSecondary.Insert(i, new PointD(temp.X - offserX, temp.Y - offsetY));

                    for (int j = 0; j < EllipseCenterSecondary[i].Count; j++)
                    {
                        temp = EllipseCenterSecondary[i][j];
                        EllipseCenterSecondary[i].RemoveAt(j);
                        EllipseCenterSecondary[i].Insert(j, new PointD(temp.X - offserX, temp.Y - offsetY));
                    }
                }
            }
        }
    }

    private void DrawTiltCorrectionMain(List<List<PointD>> EllipseCenter, List<PointD> DirectSpots, bool IsPrimary)
    {

        //まず座標の絶対値の最大値を決める。
        double max = double.NegativeInfinity;
        for (int i = 0; i < EllipseCenter.Count; i++)
        {
            if (!double.IsNaN(DirectSpots[i].X))
            {
                max = Math.Max(max, Math.Abs(DirectSpots[i].X));
                max = Math.Max(max, Math.Abs(DirectSpots[i].Y));
            }
            for (int j = 0; j < EllipseCenter[i].Count; j++)
            {
                if (!double.IsNaN(EllipseCenter[i][j].X))
                {
                    max = Math.Max(max, Math.Abs(EllipseCenter[i][j].X));
                    max = Math.Max(max, Math.Abs(EllipseCenter[i][j].Y));
                }
            }
        }
        max *= 1.2;

        //260413Cl 一本化 + Graphics/Pen を using で破棄, Font は static readonly
        var target = IsPrimary ? pictureBoxTiltCorrection1 : pictureBoxTiltCorrection2;
        var bmp = new Bitmap(target.Width, target.Height);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.HighQuality;
            g.Clear(Color.White);

            g.DrawString(IsPrimary ? Crystallography.Localization.Loc(en: "Primary", ja: "プライマリ", de: "Primär", fr: "Primaire", es: "Primario", pt: "Primário", it: "Primario", ru: "Основной", zhHans: "主", zhHant: "主要", ko: "1차") : Crystallography.Localization.Loc(en: "Secondary", ja: "セカンダリ", de: "Sekundär", fr: "Secondaire", es: "Secundario", pt: "Secundário", it: "Secondario", ru: "Вторичный", zhHans: "次", zhHant: "次要", ko: "2차"), TahomaFont8, Brushes.Black, 0, 0); // 260626Cl Loc化

            //目盛りを描く
            double graduation;
            int log10 = Math.Log10(2 * max) > 0 ? (int)Math.Log10(2 * max) : (int)Math.Log10(2 * max) - 1;
            double d = max / Math.Pow(10, log10);
            if (d < 1.6) graduation = 2 * Math.Pow(10, log10 - 1);
            else if (d < 4.0) graduation = 5 * Math.Pow(10, log10 - 1);
            else graduation = Math.Pow(10, log10);

            g.DrawLine(Pens.LightGray, ConvCoodTiltCorrection(-max, 0, max), ConvCoodTiltCorrection(max, 0, max));
            g.DrawLine(Pens.LightGray, ConvCoodTiltCorrection(0, -max, max), ConvCoodTiltCorrection(0, max, max));

            for (int i = (int)(-max / graduation) + 1; i < max / graduation; i++)
            {
                g.DrawLine(Pens.LightGray, ConvCoodTiltCorrection(i * graduation, 0, max), new PointF(ConvCoodTiltCorrection(i * graduation, 0, max).X, ConvCoodTiltCorrection(i * graduation, 0, max).Y + 2));
                g.DrawLine(Pens.LightGray, ConvCoodTiltCorrection(0, i * graduation, max), new PointF(ConvCoodTiltCorrection(0, i * graduation, max).X + 2, ConvCoodTiltCorrection(0, i * graduation, max).Y));
                g.DrawString(Math.Round(i * graduation, 8).ToString(), TahomaFont8, Brushes.LightGray, ConvCoodTiltCorrection(0, i * graduation, max).X + 4, ConvCoodTiltCorrection(0, i * graduation, max).Y - 4);
            }

            //まず点(楕円の中心位置)と
            for (int i = EllipseCenter.Count - 1; i >= 0; i--)
            {
                g.FillEllipse(BrushesForAnalysis[i], ConvCoodTiltCorrection(DirectSpots[i], max).X - 3, ConvCoodTiltCorrection(DirectSpots[i], max).Y - 4, 8, 8);

                int k;
                for (int j = 0; j < EllipseCenter[i].Count; j++)
                {
                    g.DrawRectangle(PensForAnalysis[i],
                        ConvCoodTiltCorrection(EllipseCenter[i][j], max).X - 3, ConvCoodTiltCorrection(EllipseCenter[i][j], max).Y - 3, 6, 6);
                    //番号を振る
                    int temp = -1;
                    for (k = 0; k < crystal[IsPrimary ? 0 : 1].Plane.Count; k++)
                        if (crystal[IsPrimary ? 0 : 1].Plane[k].IsFittingChecked)
                            if (++temp == j)
                                break;

                    g.DrawString((k + 1).ToString(), TahomaFont7, BrushesForAnalysis[i],
                        ConvCoodTiltCorrection(EllipseCenter[i][j], max).X + 3, ConvCoodTiltCorrection(EllipseCenter[i][j], max).Y + 3);
                }
            }
        }
        var old = target.Image;
        target.Image = bmp;
        old?.Dispose();//260413Cl 旧ビットマップを破棄
    }
    private PointF ConvCoodTiltCorrection(PointD pt, double max)
    {
        return new PointF((float)((pt.X / max + 1) * 0.5 * pictureBoxTiltCorrection1.Width), (float)((pt.Y / max + 1) * 0.5 * pictureBoxTiltCorrection1.Height));
    }
    private PointF ConvCoodTiltCorrection(double x, double y, double max)
    {
        return new PointF((float)((x / max + 1) * 0.5 * pictureBoxTiltCorrection1.Width), (float)((y / max + 1) * 0.5 * pictureBoxTiltCorrection1.Height));
    }


    /// <summary>
    /// 各パラメータの時系列変化を描画
    /// </summary>
    /// <param name="SeriesValue"></param>
    /// <param name="width"></param>
    /// <param name="height"></param>
    /// <returns></returns>
    private Bitmap DrawGraph(double[] SeriesValue, int width, int height)
    {
        //260413Cl Max/Min を LINQ に変更
        if (SeriesValue.Length == 0)
            return new Bitmap(Math.Max(1, width), Math.Max(1, height));
        // double max = SeriesValue.Max(); // 261111Cl 変更前 (SimdLinq。NaN の扱いが位置で変わっていた)
        // double min = SeriesValue.Min();
        var (min, max) = SeriesValue.MinMaxIgnoreNaN(); // 261111Cl 変更: NaN を除いた最小・最大 (作者判断)

        if (max - min < 10E-8)
        {
            max += 10E-8;
            min -= 10E-8;
        }
        double temp = max - min;
        max += temp * 0.1;
        min -= temp * 0.1;

        if (width == 0 || height == 0)
            return new Bitmap(1, 1);

        Bitmap bmp = new(width, height);
        //260413Cl Graphics/Pen を using 化, Font は static readonly, Pens.Black/LightGray を利用
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.White);

        //目盛りを描く
        int log10 = Math.Log10(max - min) > 0 ? (int)Math.Log10(max - min) : (int)Math.Log10(max - min) - 1;
        double d = (max - min) / Math.Pow(10, log10);

        double graduation;
        if (d < 1.6) graduation = 2 * Math.Pow(10, log10 - 1);
        else if (d < 4.0) graduation = 5 * Math.Pow(10, log10 - 1);
        else graduation = Math.Pow(10, log10);

        if (graduation < 10E-14)
            return bmp;

        g.DrawLine(Pens.LightGray, 45, 0, 45, 500);

        try
        {
            for (int i = (int)(min / graduation) + 1; i < max / graduation; i++)
            {
                g.DrawLine(Pens.LightGray,
                    new PointF(45, ConvCoodForAnalysis(0, i * graduation, min, max, width, height).Y),
                    new PointF(500, ConvCoodForAnalysis(0, i * graduation, min, max, width, height).Y));

                g.DrawString(Math.Round(i * graduation, 8).ToString(), TahomaFont8, Brushes.LightGray, 0,
                    ConvCoodForAnalysis(0, i * graduation, max, min, width, height).Y - 4);
            }

            //点を描く
            for (int i = 0; i < SeriesValue.Length; i++)
                g.FillEllipse(Brushes.Black,
                    ConvCoodForAnalysis(i, SeriesValue[i], max, min, width, height).X - 3,
                    ConvCoodForAnalysis(i, SeriesValue[i], max, min, width, height).Y - 3, 6, 6);
            //線を描く
            for (int i = 0; i < SeriesValue.Length - 1; i++)
                g.DrawLine(Pens.Black,
                    ConvCoodForAnalysis(i, SeriesValue[i], max, min, width, height),
                    ConvCoodForAnalysis(i + 1, SeriesValue[i + 1], max, min, width, height));
        }
        catch { }
        return bmp;
    }
    private static PointF ConvCoodForAnalysis(int x, double y, double max, double min, int width, int height)
    {
        return new PointF((float)(48 + (width - 60) * x / 8.0), (float)(height * (max - y) / (max - min)));
    }

    List<double> ResidualSeries = [];
    private void DrawResidual(double residual)
    {
        if (ResidualSeries.Count >= 9)
            ResidualSeries.RemoveAt(0);
        ResidualSeries.Add(residual);
        pictureBoxResidual.Image =
                DrawGraph([.. ResidualSeries],
                pictureBoxResidual.Width, pictureBoxResidual.Height);
        Application.DoEvents();
    }

    List<double> WaveLengthSeries = [];
    private void DrawWaveLength()
    {
        if (WaveLengthSeries.Count >= 9)
            WaveLengthSeries.RemoveAt(0);
        WaveLengthSeries.Add(textBoxRefinedWaveLength.Value);
        pictureBoxWaveLength.Image =
                DrawGraph([.. WaveLengthSeries],
                pictureBoxWaveLength.Width, pictureBoxWaveLength.Height);
        Application.DoEvents();
    }

    List<double> FilmDistanceSeries = [];
    private void DrawFilmDistance()
    {
        if (FilmDistanceSeries.Count >= 9)
            FilmDistanceSeries.RemoveAt(0);
        FilmDistanceSeries.Add(textBoxRefinedPrimaryFilmDistance.Value);
        pictureBoxCameraLength.Image =
                DrawGraph([.. FilmDistanceSeries],
                pictureBoxCameraLength.Width, pictureBoxCameraLength.Height);
        Application.DoEvents();
    }

    List<double> PhiSeriesPrimary = [];
    List<double> PhiSeriesSecondary = [];
    private void DrawPhi(bool isNew, bool IsPrimary)
    {
        if (IsPrimary)
        {
            if (isNew)
            {
                if (PhiSeriesPrimary.Count >= 9)
                    PhiSeriesPrimary.RemoveAt(0);
                PhiSeriesPrimary.Add(textBoxRefinedPrimaryPhi.Value);
            }
            pictureBoxTiltCorrectionPhi1.Image =
                DrawGraph([.. PhiSeriesPrimary],
                pictureBoxTiltCorrectionPhi1.Width, pictureBoxTiltCorrectionPhi1.Height);
        }
        else
        {
            if (isNew)
            {
                if (PhiSeriesSecondary.Count >= 9)
                    PhiSeriesSecondary.RemoveAt(0);
                PhiSeriesSecondary.Add(textBoxRefinedSecondaryPhi.Value);
            }
            pictureBoxTiltCorrectionPhi2.Image =
                DrawGraph([.. PhiSeriesSecondary],
                pictureBoxTiltCorrectionPhi2.Width, pictureBoxTiltCorrectionPhi2.Height);

        }
        Application.DoEvents();
    }

    List<double> TauSeriesPrimary = [];
    List<double> TauSeriesSecondary = [];
    private void DrawTau(bool isNew, bool IsPrimary)
    {

        if (IsPrimary)
        {
            if (isNew)
            {
                if (TauSeriesPrimary.Count >= 9)
                    TauSeriesPrimary.RemoveAt(0);
                TauSeriesPrimary.Add(textBoxRefinedPrimaryTau.RadianValue);
            }
            pictureBoxTiltCorrectionTau1.Image =
                DrawGraph([.. TauSeriesPrimary],
                pictureBoxTiltCorrectionTau1.Width, pictureBoxTiltCorrectionTau1.Height);
        }
        else
        {
            if (isNew)
            {
                if (TauSeriesSecondary.Count >= 9)
                    TauSeriesSecondary.RemoveAt(0);
                TauSeriesSecondary.Add(textBoxRefinedSecondaryTau.RadianValue);
            }
            pictureBoxTiltCorrectionTau2.Image =
                DrawGraph([.. TauSeriesSecondary],
                pictureBoxTiltCorrectionTau2.Width, pictureBoxTiltCorrectionTau2.Height);
        }
        Application.DoEvents();
    }

    List<double> PixelKsiSeries = [];
    private void DrawPixelKsi()
    {
        if (PixelKsiSeries.Count >= 9)
            PixelKsiSeries.RemoveAt(0);
        PixelKsiSeries.Add(textBoxRefinedPixelKsi.RadianValue);
        pictureBoxPixelKsi.Image =
                DrawGraph([.. PixelKsiSeries],
                pictureBoxPixelKsi.Width, pictureBoxPixelKsi.Height);
        Application.DoEvents();
    }

    List<double> PixelSizeYSeries = [];
    private void DrawPixelSizeY()
    {
        if (PixelSizeYSeries.Count >= 9)
            PixelSizeYSeries.RemoveAt(0);
        PixelSizeYSeries.Add(textBoxRefinedPixelSizeY.Value);
        pictureBoxPixelSizeY.Image =
                DrawGraph([.. PixelSizeYSeries],
                pictureBoxPixelSizeY.Width, pictureBoxPixelSizeY.Height);
        Application.DoEvents();
    }

    List<double> PixelSizeXSeries = [];
    private static readonly char[] trimChars = ['.'];

    private void DrawPixelSizeX()
    {
        if (PixelSizeXSeries.Count >= 9)
            PixelSizeXSeries.RemoveAt(0);
        PixelSizeXSeries.Add(textBoxRefinedPixelSizeX.Value);
        pictureBoxPixelSizeX.Image =
                DrawGraph([.. PixelSizeXSeries],
                pictureBoxPixelSizeX.Width, pictureBoxPixelSizeX.Height);
        Application.DoEvents();
    }

    private void buttonClearGraphs_Click(object sender, EventArgs e)
    {
        ResidualSeries = [];
        PixelSizeXSeries = [];
        PixelKsiSeries = [];
        PixelSizeYSeries = [];
        TauSeriesPrimary = [];
        TauSeriesSecondary = [];
        PhiSeriesPrimary = [];
        PhiSeriesSecondary = [];
        WaveLengthSeries = [];
        FilmDistanceSeries = [];
        EllipseCenterPrimary = [];
        DirectSpotsPrimary = [];
        EllipseCenterSecondary = [];
        DirectSpotsSecondary = [];

        Bitmap bmp = new Bitmap(pictureBoxPixelSizeY.Width, pictureBoxPixelSizeY.Height);
        pictureBoxResidual.Image = bmp;
        pictureBoxPixelSizeY.Image = bmp;
        pictureBoxCameraLength.Image = bmp;
        pictureBoxPixelSizeX.Image = bmp;
        pictureBoxPixelKsi.Image = bmp;
        pictureBoxTiltCorrectionPhi1.Image = bmp;
        pictureBoxTiltCorrectionTau1.Image = bmp;
        pictureBoxTiltCorrectionPhi2.Image = bmp;
        pictureBoxTiltCorrectionTau2.Image = bmp;
        pictureBoxWaveLength.Image = bmp;
        pictureBoxTiltCorrection1.Image = new Bitmap(pictureBoxTiltCorrection1.Width, pictureBoxTiltCorrection1.Height);
        pictureBoxTiltCorrection2.Image = new Bitmap(pictureBoxTiltCorrection2.Width, pictureBoxTiltCorrection2.Height);

    }

    #endregion

    private void buttonSchematicDiagram_Click(object sender, EventArgs e)
    {
        FormFindParameterGeometry formFindParameter2 = new FormFindParameterGeometry();
        formFindParameter2.ShowDialog();
    }

    private void checkBoxBackground_CheckedChanged(object sender, EventArgs e) => Fitting();

    private void numericUpDownSearchRange_ValueChanged(object sender, EventArgs e) => Fitting();

    private void checkBoxRefineTiltCorrection_CheckedChanged(object sender, EventArgs e)
    {
        if (checkBoxRefineTiltCorrection.Checked)
        {
            checkBoxCenterPosition.Checked = true;
            checkBoxCenterPosition.Enabled = false;
        }
        else
            checkBoxCenterPosition.Enabled = true;
    }

    /// <summary>
    /// 条件に適したピークを選ぶ
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void buttonCheckPeaks_Click(object sender, EventArgs e)
    {
        var lower = numericBoxLowerThan.Value;
        var away = numericBoxAwayFrom.Value;
        if (dataGridView.Rows.Count > 1)
        {
            //var pos = new List<double>[] { [],[] };
            // 261124Cl 変更: 数値に変換できた値だけを詰めた添字 i を、そのまま dataGridView.Rows[i] に使っていたため、
            //   途中に "-" などの行があると以降で別の反射にチェックが付いていた。元の行番号と値を組で保持する
            var pos = new List<(int row, double val)>[] { [], [] };

            for (int i = 0; i < dataGridView.Rows.Count; i++)
                for (int j = 0; j < 2; j++)
                    if (double.TryParse((string)dataGridView.Rows[i].Cells[3 + j * 2].Value, out double val))
                        //pos[j].Add(val);
                        pos[j].Add((i, val)); // 261124Cl 変更
                    else
                        dataGridView.Rows[i].Cells[2 + j * 2].Value = false; // 261124Cl 追加: 位置が数値でない (検出器外など) 反射は選ばない

            for (int j = 0; j < 2; j++)
            {
                for(int i=0; i<pos[j].Count; i++)
                {
                    //if (pos[j][i] < lower &&
                    //     (
                    //     (i == 0 && pos[j][i + 1] - pos[j][i] > away) ||
                    //     (i == pos[j].Count-1 && pos[j][i] - pos[j][i-1] > away) ||
                    //     (i != 0 && i != pos[j].Count - 1 && pos[j][i] - pos[j][i - 1] > away && pos[j][i+1] - pos[j][i] > away)
                    //     )
                    //  )
                    //    dataGridView.Rows[i].Cells[2 + j * 2].Value = true;
                    //else
                    //    dataGridView.Rows[i].Cells[2 + j * 2].Value = false;
                    // 261124Cl 変更: 隣の候補が無い側は条件を満たすとみなす (候補が 1 件だけのとき pos[j][i + 1] が範囲外になっていた)。
                    //   両側に候補がある通常の場合の判定は従来と同じ
                    var v = pos[j][i].val;
                    bool farFromPrev = i == 0 || v - pos[j][i - 1].val > away;
                    bool farFromNext = i == pos[j].Count - 1 || pos[j][i + 1].val - v > away;
                    dataGridView.Rows[pos[j][i].row].Cells[2 + j * 2].Value = v < lower && farFromPrev && farFromNext;
                }

            }
        }
    }

    private void checkBoxRefinePixelSize_CheckedChanged(object sender, EventArgs e)
    {
        if (checkBoxRefinePixelSize.Checked)
        {
            checkBoxRefinePixelDistortion.Enabled = true;
        }
        else
        {
            checkBoxRefinePixelDistortion.Enabled = false;
            checkBoxRefinePixelDistortion.Checked = false;


        }

    }

    private void numericUpDownThresholdOfPeak_ValueChanged(object sender, EventArgs e)
    {
        Fitting();
    }

    private void buttonCopyToClipboard_Click(object sender, EventArgs e)
    {
        string str = "";
        str += "Wave length (0.1nm)" + "\t" + textBoxRefinedWaveLength.Text + "\t" + "+/-" + "\t" + textBoxWaveLengthDev.Text;
        str += "\r\n" + "Camera Length (mm)" + "\t" + textBoxRefinedPrimaryFilmDistance.Text + "\t" + "+/-" + "\t" + textBoxCameraLengthDev.Text;

        str += "\r\n" + "Pixel Size X (mm)" + "\t" + textBoxRefinedPixelSizeX.Text + "\t" + "+/-" + "\t" + textBoxPixelSizeXDev.Text;
        str += "\r\n" + "Pixel Size Y (mm)" + "\t" + textBoxRefinedPixelSizeY.Text + "\t" + "+/-" + "\t" + textBoxPixelSizeYDev.Text;
        str += "\r\n" + "Pixel Ksi (degree)" + "\t" + textBoxRefinedPixelKsi.Text + "\t" + "+/-" + "\t" + textBoxRefinedPixelKsiDev.Text;

        str += "\r\n" + "Primary IP tilt Phi (degree)" + "\t" + textBoxRefinedPrimaryPhi.Text + "\t" + "+/-" + "\t" + textBoxRefinedPrimaryPhiDev.Text;
        str += "\r\n" + "Primary IP tilt Tau (degree)" + "\t" + textBoxRefinedPrimaryTau.Text + "\t" + "+/-" + "\t" + textBoxRefinedPrimaryTauDev.Text;

        str += "\r\n" + "Secondary IP tilt Phi (degree)" + "\t" + textBoxRefinedSecondaryPhi.Text + "\t" + "+/-" + "\t" + textBoxRefinedSecondaryPhiDev.Text;
        str += "\r\n" + "Secondary IP tilt Tau (degree)" + "\t" + textBoxRefinedSecondaryTau.Text + "\t" + "+/-" + "\t" + textBoxRefinedSecondaryTauDev.Text;

        str += "\r\n" + "Primary Center X (pixel)" + "\t" + numericalTextBoxPrimaryCenterPositionX.Text + "\t" + "+/-" + "\t" + numericalTextBoxPrimaryCenterPositionXDev.Text; 
        str += "\r\n" + "Primary Center Y (pixel)" + "\t" + numericTextBoxPrimaryCenterPositionY.Text + "\t" + "+/-" + "\t" + numericalTextBoxPrimaryCenterPositionYDev.Text;


        str += "\r\n" + "Secondary Center X (pixel)" + "\t" + numericTextBoxSecondaryCenterPositionX.Text + "\t" + "+/-" + "\t" + numericTextBoxSecondaryCenterPositionXDev.Text;
        str += "\r\n" + "Secondary Center Y (pixel)" + "\t" + numericTextBoxSecondaryCenterPositionY.Text + "\t" + "+/-" + "\t" + numericTextBoxSecondaryCenterPositionYDev.Text; 

        Clipboard.SetDataObject(str, true);
    }

    private void buttonGetCameraLenghtFromWholePattern_Click(object sender, EventArgs e)
    {

        //260413Cl if/else → 三項演算子
        var cry = CurrentCrystals;//260413Cl

        if (cry[0].Plane == null || cry[1].Plane == null)
            return;

        Fitting();
        //チェックされているものを設定
        for (int i = 0; i < 2; i++)
            for (int j = 0; j < cry[i].Plane.Count; j++)
                cry[i].Plane[j].IsFittingChecked = (bool)dataGridView.Rows[j].Cells[2 + i * 2].Value;

        double fd=0, fdd=0;
       // FindParameter.FindFilmDistanceFromDiscrepancy(cry[0].Plane, cry[1].Plane, FilmDistanceDiscrepancy, ref FilmDistance[0], ref FilmDistanceDev);
        FindParameter.FindFilmDistanceFromDiscrepancy(cry[0].Plane, cry[1].Plane, FilmDistanceDiscrepancy, ref fd, ref fdd);
        
        
        if (fd > 0)
        {
            textBoxRefinedPrimaryFilmDistance.Value = FilmDistance[0] =fd;
            textBoxCameraLengthDev.Value = FilmDistanceDev =fdd;
            numericTextBoxPrimaryFilmDistance.Value = textBoxRefinedPrimaryFilmDistance.Value;
        }
    }

    private void buttonGetWaveLengthFromWholePattern_Click(object sender, EventArgs e)
    {
        //SetInitialIntegralProperty(true);

        if (crystal[0].Plane == null || crystal[1].Plane == null)
            return;

        Fitting();
        //チェックされているものを設定
        int[] checkedNo = new int[2];
        checkedNo[0] = checkedNo[1] = 0;
        for (int i = 0; i < 2; i++)
            for (int j = 0; crystal[i].Plane != null && j < crystal[i].Plane.Count; j++)
            {
                crystal[i].Plane[j].IsFittingChecked = (bool)dataGridView.Rows[j].Cells[2 + i * 2].Value;
                if (crystal[i].Plane[j].IsFittingChecked)
                    checkedNo[i]++;
            }

        double WaveLength1, WaveLength2, WaveLengthDev1, WaveLengthDev2;
        WaveLength1 = WaveLength2 = WaveLength;
        WaveLengthDev1 = WaveLengthDev2 = double.PositiveInfinity;

        FindParameter.FindWaveLengthFromMultiPeaks(crystal[0].Plane, ref WaveLength1, ref WaveLengthDev1);
        FindParameter.FindWaveLengthFromMultiPeaks(crystal[1].Plane, ref WaveLength2, ref WaveLengthDev2);

        if (double.IsNaN(WaveLength1) || double.IsNaN(WaveLength2) || double.IsNaN(WaveLengthDev1) || double.IsNaN(WaveLengthDev2))
            return;
        double weight1 = checkedNo[0] / WaveLengthDev1 / WaveLengthDev1;
        double weight2 = checkedNo[1] / WaveLengthDev2 / WaveLengthDev2;

        WaveLength = (WaveLength1 * weight1 + WaveLength2 * weight2) / (weight1 + weight2);
        WaveLengthDev = Math.Sqrt(1 / (weight1 + weight2));

        textBoxRefinedWaveLength.Value = WaveLength * 10;
        textBoxWaveLengthDev.Value = WaveLengthDev * 10;

        double PixelSize1, PixelSize2, PixelSizeDev1, PixelSizeDev2;
        PixelSize1 = PixelSize2 = (IP.PixSizeX + IP.PixSizeY) / 2;
        PixelSizeDev1 = PixelSizeDev2 = double.PositiveInfinity;

        FindParameter.FindPixelSizeFromMultiPeaks(crystal[0].Plane, textBoxRefinedPrimaryFilmDistance.Value, WaveLength, ref PixelSize1, ref  PixelSizeDev1);
        FindParameter.FindPixelSizeFromMultiPeaks(crystal[1].Plane, textBoxRefinedPrimaryFilmDistance.Value + FilmDistanceDiscrepancy, WaveLength, ref PixelSize2, ref  PixelSizeDev2);

        if (double.IsNaN(PixelSize1) || double.IsNaN(PixelSize2) || double.IsNaN(PixelSizeDev1) || double.IsNaN(PixelSizeDev2))
            return;
        weight1 = checkedNo[0] / PixelSizeDev1 / PixelSizeDev1;
        weight2 = checkedNo[1] / PixelSizeDev2 / PixelSizeDev2;


        double pixSize = (PixelSize1 * weight1 + PixelSize2 * weight2) / (weight1 + weight2);
        double mag = pixSize / (IP.PixSizeX + IP.PixSizeY) * 2;

        PixSizeXDev = PixSizeYDev = Math.Sqrt(1 / (weight1 + weight2));
        IP.PixSizeX *= mag;
        IP.PixSizeY *= mag;

        textBoxRefinedPixelSizeX.Text = IP.PixSizeX.ToString("f10");
        textBoxRefinedPixelSizeY.Text = IP.PixSizeY.ToString("f10");
        textBoxPixelSizeXDev.Text = textBoxPixelSizeYDev.Text = (PixSizeYDev).ToString("f10");
        textBoxPixelSizeX.Text = textBoxRefinedPixelSizeX.Text;
        textBoxPixelSizeY.Text = textBoxRefinedPixelSizeX.Text;

        textBoxWaveLength.Text = textBoxRefinedWaveLength.Text;

        //buttonPrimaryGetProfile_Click(new object(), new EventArgs());
        //buttonSecondaryGetProfile_Click(new object(), new EventArgs());
        buttonPrimaryGetProfile_Click(this, EventArgs.Empty);//260413Cl
        buttonSecondaryGetProfile_Click(this, EventArgs.Empty);//260413Cl
    }

    private void FormFindParameter_Resize(object sender, EventArgs e)
    {
        Draw();
    }

    private void checkBoxShowEachPeaks_CheckedChanged(object sender, EventArgs e)
    {
        flowLayoutPanelEachPeaks.Visible = checkBoxShowEachPeaks.Checked;
    }


    /// <summary>
    /// 複数選択時に、チェックを入れ替える
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void checkUncheckToolStripMenuItem_Click(object sender, EventArgs e)
    {
        for (int j = 0; j < dataGridView.Rows.Count; j++)
            for (int i = 0; i < 2; i++)
                if (dataGridView.Rows[j].Cells[3 + i * 2].Selected)
                    dataGridView.Rows[j].Cells[2 + i * 2].Value = (bool)dataGridView.Rows[j].Cells[2 + i * 2].Value != true;
    }

    private void dataGridView1_CellDoubleClick(object sender, DataGridViewCellEventArgs e)
    {
        int crystalNo;
        if (e.ColumnIndex == 3) crystalNo = 0;
        else if (e.ColumnIndex == 5) crystalNo = 1;
        else return;

        if (e.RowIndex >= 0)
        {
            
            if (dp[crystalNo] != null && crystal[crystalNo].Plane[e.RowIndex].MillimeterCalc != 0)
            {
                LowerX = crystal[crystalNo].Plane[e.RowIndex].MillimeterCalc - (double)numericUpDownSearchRange.Value * 4;
                UpperX = crystal[crystalNo].Plane[e.RowIndex].MillimeterCalc + (double)numericUpDownSearchRange.Value * 4;

                LowerY = 0;UpperY=0;
                for (int i = 0; i < dp[crystalNo].SourceProfile.Pt.Count; i++)
                {
                    double y = dp[crystalNo].SourceProfile.Pt[i].Y * 1.1;
                    double x = dp[crystalNo].SourceProfile.Pt[i].X;
                    if (UpperY < y && x > LowerX && x < UpperX)
                        UpperY = y;
                }

                SelectedCrystalIndex = crystalNo;
                SelectedPlaneIndex = e.RowIndex;
                Draw();
            }

        }
    }

    private void groupBoxPrimaryImage_DragDrop(object sender, DragEventArgs e)
    {
        //ドロップされたとき実行される
        string[] fileName = (string[])e.Data.GetData(DataFormats.FileDrop, false);
        if (fileName.Length == 1)
        {
            string ext = Path.GetExtension(fileName[0]).TrimStart(['.']);
            //if (ext == "img" || ext == "stl" || ext == "ccd" || ext == "ipf"
            //    || ext == "png" || ext == "tif" || ext == "jpg" || ext == "bmp" || ext == "gel" || ext == "osc" || ext.StartsWith("mar")
            //    || ext == "ipa" || ext.StartsWith('0') || ext == "mccd" || ext == "his")
            //    formMain.ReadImage(fileName[0]);
            // 261124Cl 変更: 手書きの拡張子一覧をやめ、メイン画面のドロップと同じ ImageIO.IsReadable で判定する。読めない形式なら何もしない
            if (!ImageIO.IsReadable(ext)) return;
            //formMain.ReadImage(fileName[0]); // 261217Cl 変更前
            if (!formMain.ReadImage(fileName[0])) return; // 261217Cl 変更 (N2-118): 読めなければ欄を変えない
            textBoxPrimaryFileName.Text = fileName[0];

            if (formMain.SequentialImageMode && Ring.SequentialImageIntensities.Count >= 2)
            {
                selectSequentialImageNumber();
                //textBoxPrimaryFileName.Text += $" {formMain.FormSequentialImage.SelectedIndex}";
                numericBoxPrimaryImageNum.Value = formMain.FormSequentialImage.SelectedIndex; // 261124Cl 変更: ファイル選択ボタンと同じく、フレーム番号はパスに付けず専用欄に入れる (SetImage がパスとして読むため)
            }
        }
    }
    private void groupBoxSecondaryImage_DragDrop(object sender, DragEventArgs e)
    {
        if (!groupBoxSecondaryImage.Enabled) return;
        //ドロップされたとき実行される
        string[] fileName =                (string[])e.Data.GetData(DataFormats.FileDrop, false);
        if (fileName.Length == 1)
        {
            string ext = Path.GetExtension(fileName[0]).TrimStart(['.']);
            //if (ext == "img" || ext == "stl" || ext == "ccd" || ext == "ipf"
            //    || ext == "png" || ext == "tif" || ext == "jpg" || ext == "bmp" || ext == "gel" || ext == "osc" || ext.StartsWith("mar")
            //    || ext == "ipa" || ext.StartsWith('0') || ext == "mccd" || ext == "his")
            //    formMain.ReadImage(fileName[0]);
            // 261124Cl 変更: primary のドロップと同じ (ImageIO.IsReadable で判定し、読めない形式なら何もしない)
            if (!ImageIO.IsReadable(ext)) return;
            //formMain.ReadImage(fileName[0]); // 261217Cl 変更前
            if (!formMain.ReadImage(fileName[0])) return; // 261217Cl 変更 (N2-118): 読めなければ欄を変えない
            textBoxSecondaryFileName.Text = fileName[0];

            if (formMain.SequentialImageMode && Ring.SequentialImageIntensities.Count >= 2)
            {
                selectSequentialImageNumber();
                //textBoxSecondaryFileName.Text += $" {formMain.FormSequentialImage.SelectedIndex}";
                numericBoxSecondaryImageNum.Value = formMain.FormSequentialImage.SelectedIndex; // 261124Cl 変更: フレーム番号は専用欄に入れる
            }
        }
    }

    private void groupBoxParameter_DragDrop(object sender, DragEventArgs e)
    {
        //ドロップされたすべてのファイル名を取得する
        string[] fileName = (string[])e.Data.GetData(DataFormats.FileDrop, false);
        if (fileName.Length == 1)
        {
            string ext = Path.GetExtension(fileName[0]).TrimStart(trimChars);
            if (fileName[0].EndsWith("prm"))
                formMain.ReadParameter(fileName[0]);
            //buttonSetInitioalParam_Click(sender, new EventArgs());
            buttonSetInitioalParam_Click(sender, EventArgs.Empty);//260413Cl

        }
    }
    private void groupBoxPrimaryImage_DragEnter(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
            e.Effect = DragDropEffects.Copy; //ドラッグされたデータ形式を調べ、ファイルのときはコピーとする
        else
            e.Effect = DragDropEffects.None;//ファイル以外は受け付けない
    }

    

    private void groupBoxSecondaryImage_DragEnter(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
            e.Effect = DragDropEffects.Copy; //ドラッグされたデータ形式を調べ、ファイルのときはコピーとする
        else
            e.Effect = DragDropEffects.None;//ファイル以外は受け付けない
    }

   

    private void groupBoxParameter_DragEnter(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
            e.Effect = DragDropEffects.Copy; //ドラッグされたデータ形式を調べ、ファイルのときはコピーとする
        else
            e.Effect = DragDropEffects.None;//ファイル以外は受け付けない
    }

    

 

   












}


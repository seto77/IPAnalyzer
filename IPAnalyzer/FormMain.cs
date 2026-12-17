#region using
using Crystallography;
using Crystallography.Controls;
using IronPython.Hosting;
using Microsoft.Scripting.Utils;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Linq.Expressions;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks; //260712Cl 追加: Parallel.For 使用のため
using System.Windows.Forms;
using System.Xml;
using OpenFileDialog = System.Windows.Forms.OpenFileDialog;
using SaveFileDialog = System.Windows.Forms.SaveFileDialog;
#endregion

namespace IPAnalyzer;

public partial class FormMain : FormBase //260604Cl FormBase 継承に変更
{
    #region DllImport
    //[LibraryImport("user32")]
    //private static partial short GetAsyncKeyState(int nVirtKey);
    // 261111Cl コメントアウト: FormMain_KeyDown で e.KeyCode を見るようにしたので不要
    #endregion

    #region Macro 公開 API  260414Cl 追加
    // Macro クラス (Macro.cs) から FormMain の private な UI コントロールを直接触らせない
    // ための薄いプロパティ／メソッド層。コントロール型ではなく機能名で公開することで、
    // UI 実装を差し替えても Macro 側を壊さない。

    /// <summary>方位角分割解析モードの ON/OFF 260414Cl 追加</summary>
    public bool AzimuthalDivisionAnalysisEnabled
    {
        get => toolStripMenuItemAzimuthalDivisionAnalysis.Checked;
        set => toolStripMenuItemAzimuthalDivisionAnalysis.Checked = value;
    }

    /// <summary>プロファイル取得前にセンタリングを行うか 260414Cl 追加</summary>
    public bool FindCenterBeforeGetProfile
    {
        get => findCenterBeforeGetProfileToolStripMenuItem.Checked;
        set => findCenterBeforeGetProfileToolStripMenuItem.Checked = value;
    }

    /// <summary>プロファイル取得前にスポットマスクを行うか 260414Cl 追加</summary>
    public bool MaskSpotsBeforeGetProfile
    {
        get => maskSpotsBeforeGetProfileToolStripMenuItem.Checked;
        set => maskSpotsBeforeGetProfileToolStripMenuItem.Checked = value;
    }

    /// <summary>強度表示の上限値 (setter は Min/Max 範囲にクランプ) 260414Cl 追加</summary>
    public double IntensityDisplayMax
    {
        get => trackBarAdvancedMaxInt.Value;
        set => trackBarAdvancedMaxInt.Value = Math.Clamp(value, trackBarAdvancedMaxInt.Minimum, trackBarAdvancedMaxInt.Maximum);
    }

    /// <summary>強度表示の下限値 (setter は Min/Max 範囲にクランプ) 260414Cl 追加</summary>
    public double IntensityDisplayMin
    {
        get => trackBarAdvancedMinInt.Value;
        set => trackBarAdvancedMinInt.Value = Math.Clamp(value, trackBarAdvancedMinInt.Minimum, trackBarAdvancedMinInt.Maximum);
    }

    /// <summary>
    /// キャンバス表示領域を指定ピクセルサイズにリサイズする。
    /// splitContainer1 の FixedPanel を一時的に切り替えて Form サイズを調整する内部処理を隠蔽。
    /// 260414Cl 追加
    /// </summary>
    public void ResizeCanvas(int width, int height)
    {
        if (width < 1 || height < 1) return;
        splitContainer1.FixedPanel = FixedPanel.Panel2;
        var clientSize = scalablePictureBox.ClientSize;
        var mainSize = Size;
        Size = new Size(mainSize.Width + width - clientSize.Width, mainSize.Height + height - clientSize.Height);
        splitContainer1.FixedPanel = FixedPanel.None;
    }

    /// <summary>画像読み込みダイアログを開く (Macro 用ラッパー) 260414Cl 追加</summary>
    //public void OpenImageDialog() => readImageToolStripMenuItem_Click(this, EventArgs.Empty); // 261217Cl 変更前
    /// <summary>画像を選ぶダイアログを開いて読み込む</summary>
    /// <returns>261217Cl 追加 (N2-131): 選んだ画像を読めたら true、読めなければ false、ダイアログを取り消したら null</returns>
    public bool? OpenImageDialog()
    {
        // 261217Cl 変更: 旧 readImageToolStripMenuItem_Click の中身をここへ移し、読み込みの成否を返す
        var dlg = new OpenFileDialog { Filter = ImageIO.FilterString + "|All files(*.*)|*.*", FilterIndex = filterIndex };
        if (initialImageDirectory != "")
            dlg.InitialDirectory = initialImageDirectory;
        if (dlg.ShowDialog() != DialogResult.OK) return null;
        var read = ReadImage(dlg.FileName);
        filterIndex = dlg.FilterIndex;
        initialImageDirectory = Path.GetDirectoryName(dlg.FileName);
        return read;
    }

    /// <summary>グラデーションの正/負反転 (true: Negative) 260414Cl 追加</summary>
    public bool IsNegativeGradient
    {
        get => comboBoxGradient.SelectedIndex == 1;
        set => comboBoxGradient.SelectedIndex = value ? 1 : 0;
    }

    /// <summary>スケール表示 (true: Linear, false: Log) 260414Cl 追加</summary>
    public bool IsLinearScale
    {
        get => comboBoxScale1.SelectedIndex == 1;
        set => comboBoxScale1.SelectedIndex = value ? 1 : 0;
    }

    /// <summary>配色 (true: Gray, false: Color) 260414Cl 追加</summary>
    public bool IsGrayScale
    {
        get => comboBoxScale2.SelectedIndex == 1;
        set => comboBoxScale2.SelectedIndex = value ? 1 : 0;
    }

    /// <summary>キャンバスのズーム倍率 260414Cl 追加</summary>
    public double CanvasZoom
    {
        get => scalablePictureBox.Zoom;
        set => scalablePictureBox.Zoom = value;
    }

    /// <summary>キャンバスの表示中心座標を設定する 260414Cl 追加</summary>
    public void SetCanvasCenter(double x, double y) => scalablePictureBox.Center = new PointD(x, y);

    /// <summary>方位角分割数 (文字列コンボボックスを int として公開) 260414Cl 追加</summary>
    public int AzimuthalDivisionNumber
    {
        get => toolStripComboBoxAzimuthalDivisionNumber.Text.ToInt();
        set => toolStripComboBoxAzimuthalDivisionNumber.Text = value.ToString();
    }

    /// <summary>同心円積分モードの ON/OFF 260414Cl 追加</summary>
    public bool ConcentricIntegrationEnabled
    {
        get => toolStripMenuItemConcenctricIntegration.Checked;
        set => toolStripMenuItemConcenctricIntegration.Checked = value;
    }

    /// <summary>放射方向積分モードの ON/OFF 260414Cl 追加</summary>
    public bool RadialIntegrationEnabled
    {
        get => toolStripMenuItemRadialIntegration.Checked;
        set => toolStripMenuItemRadialIntegration.Checked = value;
    }

    /// <summary>プロファイルを PDIndexer へ送信するか 260414Cl 追加</summary>
    public bool SendProfileToPDIndexerEnabled
    {
        get => toolStripMenuItemSendProfileToPDIndexer.Checked;
        set => toolStripMenuItemSendProfileToPDIndexer.Checked = value;
    }
    #endregion

    #region プロパティ、フィールド

    public bool IsFlatPanelMode => FormProperty.radioButtonFlatPanel.Checked;

    public PseudoBitmap pseudoBitmap = new();

    /// <summary>261125Cl 追加: 主画面・サムネイルがそれぞれ所有する描画先 (PseudoBitmap.RenderInto で描く)。大きさか画素形式が変わったときだけ作り直す。
    /// PseudoBitmap を差し替えても使い回すので、差し替え時の旧 Image の Dispose からは除く</summary>
    private Bitmap mainViewBitmap, thumbViewBitmap;

    /// <summary>261205Cl 追加: 主画面・サムネイルの控えの描画先。描画は表示していない控えの方にして、描き終えたら表示中の方 (mainViewBitmap / thumbViewBitmap) と入れ替える (<see cref="renderIntoBackBuffer"/>)。
    /// 表示中の Bitmap は pictureBox.Image に入っているので、差し替え時の旧 Image の Dispose からは除かれる。控えは pictureBox.Image に入らない</summary>
    private Bitmap mainViewBitmapBack, thumbViewBitmapBack;

    /// <summary>261205Cl 追加: 表示中の Bitmap (front) は外さずに、表示していない控え (back) に drawingArea の範囲の pseudoBitmap を描いて返す (描けなければ null)。
    /// 呼び出し側は、重ね描きをしてから返り値を pictureBox.Image に入れ、front と back を入れ替える。
    /// 旧 (261125Cl) は表示中の Bitmap を外して (Image = null) から描いていた。RenderInto の Parallel.For を待つ間に UI スレッドがメッセージを処理するので、
    /// そこで WM_PAINT が入ると背景の白だけが描かれ、画面が一瞬白く光った (手動マスクではマウス移動のたびに Draw するので目立つ。2026-12-05 作者が実機で確認)。
    /// 控えに描けば、描いている間も前の絵が表示されたまま。描画中は控えがロックされるが、表示していないので Paint とは重ならない</summary>
    private Bitmap renderIntoBackBuffer(PictureBox pictureBox, ref Bitmap front, ref Bitmap back, RectangleD drawingArea, Size viewSize)
    {
        if (ReferenceEquals(pictureBox.Image, back)) (front, back) = (back, front); // 念のため: 表示中の方には描かない
        if (back == null || back.Width != viewSize.Width || back.Height != viewSize.Height || back.PixelFormat != pseudoBitmap.ImagePixelFormat)
        {
            var next = new Bitmap(viewSize.Width, viewSize.Height, pseudoBitmap.ImagePixelFormat); // 先に確保する (失敗しても前の Bitmap は生きたまま)
            back?.Dispose(); // 表示していないので、すぐに破棄してよい
            back = next;
        }
        return pseudoBitmap.RenderInto(drawingArea, back) ? back : null;
    }

    /// <summary>261130Cl 追加 (issue #11): 最後に作った切り開き画像と、作ったときの条件 (2θ の開始・終了・ステップは rad)。
    /// 座標表示と PNG の目盛りは、今の設定値ではなくこの条件から求める (作成後に設定を変えても食い違わない)</summary>
    private (PseudoBitmap Image, double Start, double End, double Step, int ChiDivision, Ring.Rotation Rotation, Ring.Direction Direction) unrolled;

    // 261130Cl 追加 (issue #11): 切り開き表示の自動更新。ボタン (toolStripButtonUnroll.Checked) は「切り開きを見たい」という意図、IsUnrolledShown は表示中の画像の実体を表す。
    //   条件 (画像・フレーム・補正・マスク・領域・中心・χ・2θ 範囲・分割数) を変える処理は RequestUnroll で印を付け、200 ms 落ち着いたら作り直す。
    //   保存の前には EnsureUnrolledViewIsCurrent で必ず最新にする
    private bool unrollDirty;
    private readonly System.Windows.Forms.Timer unrollTimer = new() { Interval = 200 };
    /// <summary>261130Cl 追加: 0 より大きい間は、切り開き表示の自動更新を待たせる (Get Profile の連番ループやリングからの中心検索など、途中の状態を拾わないため)</summary>
    private int unrollSuspend;
    /// <summary>261130Cl 追加: 元画像・切り開き画像それぞれの表示範囲 (切り替えたときに戻す)</summary>
    private (double Zoom, PointD Center)? sourceView, unrolledView;
    private Size unrolledViewSize;

    /// <summary>261130Cl 追加 (issue #11): 切り開き画像を表示中かどうか。ボタンが Checked のまま別の画像を読むと元画像の表示に戻るので、ボタンではなく表示中の画像で判定する</summary>
    public bool IsUnrolledShown => unrolled.Image != null && ReferenceEquals(pseudoBitmap, unrolled.Image);
    public bool SkipDrawing { get; set; } = false;

    public Size SrcImgSize;
    public int ThreadTotal = 16;

    //DiffractionProfile diffractionProfile = new DiffractionProfile();

    public bool IsImageReady = false;

    public Crystallography.Controls.CommonDialog InitialDialog;
    //public FormIntTable FormIntTable;
    public FormAutoProcedure FormAutoProc;
    public FormFindParameter FormFindParameter;
    public FormDrawRing FormDrawRing;
    public FormCalibrateIntensity FormCalibrateIntensity;

    public FormSequentialImage FormSequentialImage;
    public FormParameterOption FormParameterOption;

    public FormFindParameterBruteForce FormFindParameterBruteForce;

    public FormSaveImage FormSaveImage;

    public FormProperty FormProperty;

    public FormMacro FormMacro;

    public Profile oneDimensionalProfile = new();
    public Profile frequencyProfile = new();

    //static Mutex mutexClipboard = new Mutex(false, "ClipboardOperation");

    public bool IsNegativeFilm = false;

    public string UserAppDataPath = new DirectoryInfo(Application.UserAppDataPath).Parent.FullName + @"\";

    /// <summary>
    /// イベントや関数を実行せずに抜けたいときに使用するフラグ
    /// </summary>
    public bool Skip { get; set; } = false;

    /// <summary>
    /// イメージの回転. 0: 0度回転, 1: 90度回転, 2: 180度回転, 3: 270度回転
    /// </summary>
    public int CurrentRotation = 0;

    //private string fileName = "";
    public string FileName { set; get; }
    public string FileNameSub { set; get; } = "";

    public string FilePath { set; get; } = "";

    public bool SequentialImageMode { set => toolStripButtonImageSequence.Enabled = value; get => toolStripButtonImageSequence.Enabled; }

    public float SpotsSize = 64;

    public Bitmap MainBmp, ThumbBmp;//最終画像

    public float SrcImgAspect = 1;
    public float ClientAspect = 1;

    public bool IsMouseRangeMode = false;
    public bool IsRingSelectMode = false;
    public bool IsManualSpotMode = false;
    public Point MouseRangeStartPt, MouseRangeEndPt, MouseSpotsPt;
    public Point TableCenterPt;
    public IntegralProperty IP;

    public PointD selectedSpot = new(double.NaN, double.NaN);

    private IProgress<(long, long, long, string)> ip;//IReport

    //public string ImageFilterString = "FujiBAS2000/2500; R-AXIS4/5; ITEX; Bruker CCD; IP Display; IPAimage; Fuji FDL; Rayonix; Marresearch; Perkin Elmer; ADSC; RadIcon; general image"
    //        + "|*.img;*.stl;*.ccd;*.ipf;*.ipa;*.0???;*.gel;*.osc;*.mar*;*.mccd; *.his; *.h5; *.raw; *.bmp;*.jpg;*.tif";

    double maxIntensity = uint.MinValue;
    double sumOfIntensity = 0;
    double variance = 0;
    #endregion

    #region コンストラクタ、ロード、クローズ
    public FormMain()
    {
        // 260625Cl 変更: InitializeComponent が resx を CurrentUICulture で適用するため、その前に永続化された UI 言語を復元する。
        //   従来は死んだ "Culture" 文字列キー (どこにも書かれない) を読み、二値 ja/en に潰していた → 再起動方式に移行すると
        //   初回描画が選択言語にならない。実際の保存先は Registry(Write) が使う Reg.RW の
        //   "System.Globalization.CultureInfo.Name"(MemoryPack) で、その Read は SupportedCultures.Resolve() 経由で
        //   CurrentUICulture を復元する (Reg.cs:79-92)。ここではそのカルチャ 1 件だけを先に読む (子コントロールはまだ無いため)。
        // 旧:
        //   var culture = (string)regKey.GetValue("Culture", Thread.CurrentThread.CurrentUICulture.Name);
        //   Thread.CurrentThread.CurrentUICulture = culture.ToLower().StartsWith("ja") ?
        //           new System.Globalization.CultureInfo("ja") : new System.Globalization.CultureInfo("en");
        // Registry プロパティと FormMain.Registry(Reg.Mode) メソッドが名前衝突するため完全修飾
        using (var regKey = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RegistryPath))
        {
            if (regKey != null)
                try { Reg.RW<string>(regKey, Reg.Mode.Read, Thread.CurrentThread.CurrentUICulture, "Name"); }
                catch { }
        }

        // 260601Cl 追加: --capture でカルチャを強制指定した場合は、レジストリ値より優先する (ReciPro/FormMain と同様)。
        // InitializeComponent の前に確定させないと、resx ローカライズが強制カルチャを反映しない。
        if (GuiCapture.ForcedUICulture != null)
            Thread.CurrentThread.CurrentUICulture = GuiCapture.ForcedUICulture;

        InitializeComponent();

        HelpPage = "1-main-window"; //260604Cl 追加

        //260604Cl 追加: F1 オンラインヘルプの URL 解決ロジックを登録 (起動時に 1 回)。ReciPro/FormMain と同じ方式。
        //Crystallography.Controls 側のフォームは IPAnalyzer 固有の URL を知らないため、ここで一括して組み立てる。
        //260625Cl 変更: Pages を mkdocs-static-i18n (folder mode) へ移行し、default locale (en) を
        //  サイトルートへ出すようにした。よって en ページは /IPAnalyzer/<slug>/ (旧 /en/<slug>/ は廃止)、
        //  ja など他言語は /IPAnalyzer/<lang>/<slug>/。旧 /en/ URL は legacy_en_redirects フックが互換維持する。
        //260625Cl 変更: マニュアルが整備済みの言語 (manualReadyCultures) のみ自言語へ向け、未整備言語は英語へ落とす。
        //  共有 SupportedCultures.HelpCulture は ReciPro/PDIndexer 基準で全言語整備済 (各言語コード) だが、IPAnalyzer の
        //  マニュアルは現状 en/ja のみ (261125Cl 注: 当時。今は manualReadyCultures の 11 言語)。よって SupportedCultures.HelpCulture ではなく IPAnalyzer 専用の allow-list で判定する。
        //旧: var lang = Thread.CurrentThread.CurrentUICulture.Name == "ja" ? "ja" : "en";
        //FormBase.HelpUrlResolver = f =>
        //{
        //    var cur = Crystallography.SupportedCultures.Current.Name;
        //    var lang = Array.IndexOf(manualReadyCultures, cur) >= 0 ? cur : "en";
        //    //旧 (static-i18n 移行前・en も /en/ 配下だった): $"https://seto77.github.io/IPAnalyzer/{lang}/{f.HelpPage}/"
        //    return string.IsNullOrEmpty(f.HelpPage)
        //        ? (lang == "en" ? "https://seto77.github.io/IPAnalyzer/" : $"https://seto77.github.io/IPAnalyzer/{lang}/")
        //        : (lang == "en" ? $"https://seto77.github.io/IPAnalyzer/{f.HelpPage}/" : $"https://seto77.github.io/IPAnalyzer/{lang}/{f.HelpPage}/");
        //}; // 261125Cl 変更前
        FormBase.HelpUrlResolver = f => manualUrl(f.HelpPage); // 261125Cl 変更: URL の組み立ては manualUrl に切り出し (ヘルプメニューと共用)

        ip = new Progress<(long, long, long, string)>(o => reportProgress(o));//IReport

        this.SetStyle(ControlStyles.ResizeRedraw, true);
        // ダブルバッファリング
        this.SetStyle(ControlStyles.DoubleBuffer, true);
        this.SetStyle(ControlStyles.UserPaint, true);
        this.SetStyle(ControlStyles.AllPaintingInWmPaint, true);
    }

    public static void ResetRegistry()
    {
        // Registry プロパティと FormMain.Registry(Reg.Mode) メソッドが名前衝突するため完全修飾
        try { Microsoft.Win32.Registry.CurrentUser.DeleteSubKey(RegistryPath); }
        catch { }
    }

    private const string RegistryPath = "Software\\Crystallography\\IPAnalyzer";

    #region レジストリ操作
    private void Registry(Reg.Mode mode)
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(RegistryPath);
        if (key == null) return;

        if (mode == Reg.Mode.Write)
            key.SetValue("Version", Version.VersionAndDate);

        Reg.RW<string>(key, mode, Thread.CurrentThread.CurrentUICulture, "Name");

        // 260601Cl 追加: --capture 中は Read でレジストリの保存カルチャに戻さず、強制カルチャを維持する (ReciPro/FormMain と同様)。
        if (mode == Reg.Mode.Read && GuiCapture.ForcedUICulture != null)
            Thread.CurrentThread.CurrentUICulture = GuiCapture.ForcedUICulture;

        void rw<T>(Expression<Func<T>> e) => Reg.RW(key, mode, e);

        #region Main
        rw(() => Bounds);
        rw(() => toolTipToolStripMenuItem.Checked);
        rw(() => comboBoxGradient.SelectedIndex);
        rw(() => comboBoxScale1.SelectedIndex);
        rw(() => comboBoxScale2.SelectedIndex);
        rw(() => comboBoxScaleLine.SelectedIndex);
        rw(() => initialImageDirectory);
        rw(() => initialParameterDirectory);
        rw(() => initialMaskDirectory);
        rw(() => filterIndex);
        rw(() => findCenterBeforeGetProfileToolStripMenuItem.Checked);
        rw(() => maskSpotsBeforeGetProfileToolStripMenuItem.Checked);
        #endregion

        if (InitialDialog != null)
            rw(() => InitialDialog.AutomaticallyClose);

        #region FindParameter
        if (FormFindParameter != null)
        {
            rw(() => FormFindParameter.Bounds);
            rw(() => FormFindParameter.Division);
            rw(() => FormFindParameter.BandWidthPercentage);
            rw(() => FormFindParameter.SearchRange);
            rw(() => FormFindParameter.ThresholdOfPeak);
            rw(() => FormFindParameter.Repetition);
            rw(() => FormFindParameter.SectorMode);
            rw(() => FormFindParameter.RectangleMode);
            rw(() => FormFindParameter.PeakDecomposition);
        }
        #endregion

        #region DrawRing
        if (FormDrawRing != null)
            rw(() => FormDrawRing.Bounds);
        #endregion

        #region FormProperty
        if (FormProperty != null)
        {
            rw(() => FormProperty.Location);

            rw(() => FormProperty.numericBoxPixelSizeX.Text);
            rw(() => FormProperty.numericBoxPixelSizeY.Text);
            rw(() => FormProperty.numericBoxPixelKsi.Text);
            rw(() => FormProperty.CameraLength1Text);
            rw(() => FormProperty.numericBoxDirectSpotPositionX.Text);
            rw(() => FormProperty.numericBoxDirectSpotPositionY.Text);

            //Concentric Mode
            rw(() => FormProperty.StartAngle);
            rw(() => FormProperty.EndAngle);
            rw(() => FormProperty.StepAngle);
            rw(() => FormProperty.StartLength);
            rw(() => FormProperty.EndLength);
            rw(() => FormProperty.StepLength);
            rw(() => FormProperty.StartDspacing);
            rw(() => FormProperty.EndDspacing);
            rw(() => FormProperty.StepDspacing);
            rw(() => FormProperty.radioButtonConcentricAngle.Checked);
            rw(() => FormProperty.radioButtonConcentricDspacing.Checked);

            //Radial Mode
            rw(() => FormProperty.SectorRadiusTheta);
            rw(() => FormProperty.SectorRadiusThetaRange);
            rw(() => FormProperty.SectorRadiusD);
            rw(() => FormProperty.SectorRadiusDRange);
            rw(() => FormProperty.SectorAngle);
            rw(() => FormProperty.radioButtonRadialAngle.Checked);

            //Chi 方向
            rw(() => FormProperty.radioButtonChiClockwise.Checked);
            rw(() => FormProperty.radioButtonChiRight.Checked);
            rw(() => FormProperty.radioButtonChiLeft.Checked);
            rw(() => FormProperty.radioButtonChiTop.Checked);
            rw(() => FormProperty.radioButtonChiBottom.Checked);

            //Tilt Correction
            rw(() => FormProperty.numericBoxTiltPhi.Text);
            rw(() => FormProperty.numericBoxTiltTau.Text);

            //積分領域
            rw(() => FormProperty.radioButtonRectangle.Checked);
            rw(() => FormProperty.numericUpDownRectangleAngle.Value);
            rw(() => FormProperty.numericUpDownRectangleBand.Value);
            rw(() => FormProperty.checkBoxRectangleIsBothSide.Checked);
            rw(() => FormProperty.numericUpDownSectorStartAngle.Value);
            rw(() => FormProperty.numericUpDownSectorEndAngle.Value);

            rw(() => FormProperty.WaveLengthText);
            rw(() => FormProperty.comboBoxRectangleDirection.Text);
            rw(() => FormProperty.numericUpDownFindSpotsDeviation.Value);

            //偏光補正
            rw(() => FormProperty.checkBoxCorrectPolarization.Checked);

            //画像読み込み時の領域やコントラスト引継ぎ
            rw(() => FormProperty.MaintainImageContrast);
            rw(() => FormProperty.MaintainImageRange);

            //画像名の設定
            rw(() => FormProperty.ImageName_FileName);
            rw(() => FormProperty.ImageName_FullPath);
            rw(() => FormProperty.ImageName_LastFolderPlusFileName);

            // ImageTypeParameter は [MemoryPackable] partial 化済み。フィールド順の変更で
            // 保存済み registry blob がバイナリ互換を失うので、並び替えは破壊的変更扱い。
            rw(() => FormProperty.ImageTypeParameters);
            rw(() => FormProperty.ImageTypeParametersPxdGelMigrated); // 261124Cl 追加

            if (mode == Reg.Mode.Read)
            {
                // 261124Cl 追加: 列挙 ImageTypeEnum が増える前 (例: PXD を足す前) に保存した配列は短いので、足りない分を初期値で埋める
                //   (Reg.RW は保存された配列でそのまま差し替えるため、旧版の設定のまま新しい形式を開くと範囲外参照になっていた)
                var nTypes = Enum.GetValues<Ring.ImageTypeEnum>().Length;
                //if (FormProperty.ImageTypeParameters == null || FormProperty.ImageTypeParameters.Length < nTypes)
                //{
                //    var old = FormProperty.ImageTypeParameters ?? [];
                //    FormProperty.ImageTypeParameters = [.. old, .. Enumerable.Range(0, nTypes - old.Length).Select(_ => new ImageTypeParameter())];
                //}
                //for (int i = 0; i < FormProperty.ImageTypeParameters.Length; i++)
                //    FormProperty.ImageTypeParameters[i] ??= new ImageTypeParameter(); // 261125Cl 変更前
                // 261125Cl 変更: 長さの補填と null 要素の補填を 1 通りにまとめる
                var p = FormProperty.ImageTypeParameters ?? [];
                if (p.Length < nTypes) Array.Resize(ref p, nTypes);
                for (int i = 0; i < p.Length; i++)
                    p[i] ??= new ImageTypeParameter();
                FormProperty.ImageTypeParameters = p;

                // 261124Cl 追加: 所見 7 の設定の移行 (作者決定 2026-11-24「一度だけ写す」)。
                //   Crystallography 620d8f2 から Rigaku PXD は PXD (旧 SMV)、GE gel は FLA7000 (旧 MCCD) を返す。旧版の設定を読んだ最初の 1 回だけ、
                //   SMV→PXD、MCCD→FLA7000 へ値を写す。写す先が既に設定済み (初期値のままでない) なら上書きしない。写したことはフラグで記録する
                if (!FormProperty.ImageTypeParametersPxdGelMigrated)
                {
                    var defaultBytes = MemoryPack.MemoryPackSerializer.Serialize(new ImageTypeParameter());
                    foreach (var (from, to) in new[] { (Ring.ImageTypeEnum.SMV, Ring.ImageTypeEnum.PXD), (Ring.ImageTypeEnum.MCCD, Ring.ImageTypeEnum.FLA7000) })
                    {
                        var dst = FormProperty.ImageTypeParameters[(int)to];
                        if (MemoryPack.MemoryPackSerializer.Serialize(dst).AsSpan().SequenceEqual(defaultBytes)) // 写す先が初期値のままのときだけ
                            FormProperty.ImageTypeParameters[(int)to] = MemoryPack.MemoryPackSerializer.Deserialize<ImageTypeParameter>(
                                MemoryPack.MemoryPackSerializer.Serialize(FormProperty.ImageTypeParameters[(int)from])); // 深いコピー (SourceParameters 配列も別物にする)
                    }
                    FormProperty.ImageTypeParametersPxdGelMigrated = true;
                }

                FormProperty.radioButtonAngleMode_CheckedChanged(this, EventArgs.Empty);
                FormProperty.radioButtonRadialAngle_CheckedChanged(this, EventArgs.Empty);
            }
        }
        #endregion

        #region Macro
        if (FormMacro != null)
        {
            if (mode == Reg.Mode.Read)
                FormMacro.ZippedMacros = (byte[])key.GetValue("Macro", Array.Empty<byte>());
            else
                key.SetValue("Macro", FormMacro.ZippedMacros);
        }
        #endregion
    }
    #endregion


    public void SetText(string filename = "", string filenameSub = "")
    {
        string text = "IPAnalyzer";
#if DEBUG
        text += "(debug)";
#endif
        text += "  " + Version.VersionAndDate;

        if (filename != "")
        {
            FileName = filename;
            text += "  " + FileName;
            if (filenameSub != "")
            {
                FileNameSub = filenameSub;
                text += "  " + FileNameSub;
            }
        }

        this.Text = text;
    }

    //ファームロード時
    private void FormMain_Load(object sender, System.EventArgs e)
    {
        //UserAppDataPathに空フォルダがあったら削除
        foreach (var dir in Directory.GetDirectories(UserAppDataPath))
            // 261202Cl 変更: 2 つ同時に起動すると、もう一方が同じ空フォルダを先に消して例外になり、ロードが途中で止まっていた。整理は失敗しても続ける
            //if (!Directory.EnumerateFileSystemEntries(dir).Any())
            //    Directory.Delete(dir);
            try
            {
                if (!Directory.EnumerateFileSystemEntries(dir).Any())
                    Directory.Delete(dir);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }

        //#if !DEBUG
        //            Ngen.Compile();
        //#endif

        toolStripComboBoxRotate.SelectedIndex = 0;

        InitialDialog = new Crystallography.Controls.CommonDialog
        {
            Owner = this,
            DialogMode = Crystallography.Controls.CommonDialog.DialogModeEnum.Initialize,
            Software = Version.Software,
            VersionAndDate = Version.VersionAndDate,
            History = Version.History,
            Hint = Version.Hint,
            Width = 600,

        };
        Registry(Reg.Mode.Read);

        InitialDialog.Show();
        Application.DoEvents();

        InitialDialog.progressBar.Value = (int)(InitialDialog.progressBar.Maximum * 0.1);

        InitialDialog.Text = Crystallography.Localization.Loc(en: "Now Loading...Checking language.", ja: "読み込み中...言語を確認中。", de: "Wird geladen... Sprache wird geprüft.", fr: "Chargement en cours... Vérification de la langue.", es: "Cargando...Comprobando el idioma.", pt: "Carregando...Verificando o idioma.", it: "Caricamento in corso...Controllo della lingua.", ru: "Загрузка...Проверка языка.", zhHans: "正在加载…正在检查语言。", zhHant: "載入中...正在檢查語言。", ko: "로딩 중...언어 확인 중.");

        // 260625Cl 変更: english/japanese 固定チェックを廃止し、言語メニューを SupportedCultures から動的生成して
        //   現在カルチャにチェックを付ける (公開は releasedCulturesInIPA={en,ja} に限定。ReciPro/FormMain と同方式)。
        //   この時点で ctor の Reg.RW と後段の Registry(Read) により CurrentUICulture は永続言語へ復元済み。
        // 旧:
        //   englishToolStripMenuItem.Checked = Thread.CurrentThread.CurrentUICulture.Name != "ja";
        //   japaneseToolStripMenuItem.Checked = Thread.CurrentThread.CurrentUICulture.Name == "ja";
        PopulateLanguageMenu();
        UpdateLanguageMenuChecks(Crystallography.SupportedCultures.Current.Name);

        //260602Cl 追加 Portable-Zip版は実行フォルダに README-PORTABLE.txt を同梱する (MSI版には無い)。
        //この場合インストーラ(MSI)による更新が成立しないため、Updateメニューを非表示にする。
        if (File.Exists(Path.Combine(AppContext.BaseDirectory, "README-PORTABLE.txt")))
            programUpdatesToolStripMenuItem.Visible = false;


        InitialDialog.progressBar.Value = (int)(InitialDialog.progressBar.Maximum * 0.2);
        InitialDialog.Text = Crystallography.Localization.Loc(en: "Now Loading...Setting image scales.", ja: "読み込み中...画像スケールを設定中。", de: "Wird geladen... Bildskalen werden gesetzt.", fr: "Chargement en cours... Définition des échelles d'image.", es: "Cargando...Configurando las escalas de imagen.", pt: "Carregando...Definindo as escalas da imagem.", it: "Caricamento in corso...Impostazione delle scale dell'immagine.", ru: "Загрузка...Настройка масштабов изображения.", zhHans: "正在加载…正在设置图像比例。", zhHant: "載入中...正在設定影像比例尺。", ko: "로딩 중...이미지 배율 설정 중.");
        pseudoBitmap.MaxValue = 65535;
        pseudoBitmap.MinValue = 0;
        IP = new IntegralProperty();

        comboBoxScale1.SelectedIndex = 0;
        comboBoxScale2.SelectedIndex = 0;
        comboBoxGradient.SelectedIndex = 0;

        InitialDialog.Text = Crystallography.Localization.Loc(en: "Now Loading...Initializing 'Intensity table' form", ja: "読み込み中...「強度テーブル」フォームを初期化中", de: "Wird geladen... Fenster „Intensitätstabelle“ wird initialisiert", fr: "Chargement en cours... Initialisation du formulaire « Table d'intensité »", es: "Cargando...Inicializando el formulario 'Tabla de intensidad'", pt: "Carregando...Inicializando o formulário 'Tabela de intensidade'", it: "Caricamento in corso...Inizializzazione della finestra 'Tabella delle intensità'", ru: "Загрузка...Инициализация формы «Таблица интенсивности»", zhHans: "正在加载…正在初始化“强度表”窗体", zhHant: "載入中...正在初始化「強度表」視窗", ko: "로딩 중...'Intensity table' 폼 초기화 중");
        InitialDialog.progressBar.Value = (int)(InitialDialog.progressBar.Maximum * 0.3);

        //FormIntTable = new FormIntTable();
        //FormIntTable.formMain = this;
        //FormIntTable.Visible = false;
        //FormIntTable.Owner = this;

        InitialDialog.Text = Crystallography.Localization.Loc(en: "Now Loading...Initializing 'Auto procedure' form", ja: "読み込み中...「自動処理」フォームを初期化中", de: "Wird geladen... Fenster „Autoprozedur“ wird initialisiert", fr: "Chargement en cours... Initialisation du formulaire « Procédure automatique »", es: "Cargando...Inicializando el formulario 'Procedimiento automático'", pt: "Carregando...Inicializando o formulário 'Procedimento automático'", it: "Caricamento in corso...Inizializzazione della finestra 'Procedura automatica'", ru: "Загрузка...Инициализация формы «Автопроцедура»", zhHans: "正在加载…正在初始化“自动流程”窗体", zhHant: "載入中...正在初始化「自動程序」視窗", ko: "로딩 중...'Auto procedure' 폼 초기화 중");
        InitialDialog.progressBar.Value = (int)(InitialDialog.progressBar.Maximum * 0.4);

        FormAutoProc = new FormAutoProcedure { formMain = this, Visible = false, Owner = this };

        InitialDialog.Text = Crystallography.Localization.Loc(en: "Now Loading...Initializing 'Find parameter' form", ja: "読み込み中...「パラメータ探索」フォームを初期化中", de: "Wird geladen... Fenster „Parameter finden“ wird initialisiert", fr: "Chargement en cours... Initialisation du formulaire « Rechercher le paramètre »", es: "Cargando...Inicializando el formulario 'Buscar parámetro'", pt: "Carregando...Inicializando o formulário 'Encontrar parâmetro'", it: "Caricamento in corso...Inizializzazione della finestra 'Trova parametro'", ru: "Загрузка...Инициализация формы «Поиск параметра»", zhHans: "正在加载…正在初始化“查找参数”窗体", zhHant: "載入中...正在初始化「尋找參數」視窗", ko: "로딩 중...'Find parameter' 폼 초기화 중");
        InitialDialog.progressBar.Value = (int)(InitialDialog.progressBar.Maximum * 0.5);

        FormFindParameter = new FormFindParameter { formMain = this, Visible = false, Owner = this };


        InitialDialog.Text = Crystallography.Localization.Loc(en: "Now Loading...Initializing 'Draw ring' form", ja: "読み込み中...「リング描画」フォームを初期化中", de: "Wird geladen... Fenster „Ring zeichnen“ wird initialisiert", fr: "Chargement en cours... Initialisation du formulaire « Tracer l'anneau »", es: "Cargando...Inicializando el formulario 'Dibujar anillo'", pt: "Carregando...Inicializando o formulário 'Desenhar anel'", it: "Caricamento in corso...Inizializzazione della finestra 'Disegna anello'", ru: "Загрузка...Инициализация формы «Рисование кольца»", zhHans: "正在加载…正在初始化“绘制衍射环”窗体", zhHant: "載入中...正在初始化「繪製環」視窗", ko: "로딩 중...'Draw ring' 폼 초기화 중");
        InitialDialog.progressBar.Value = (int)(InitialDialog.progressBar.Maximum * 0.6);

        FormDrawRing = new FormDrawRing { formMain = this, Visible = false, Owner = this };

        InitialDialog.Text = Crystallography.Localization.Loc(en: "Now Loading...Initializing 'Property' form", ja: "読み込み中...「プロパティ」フォームを初期化中", de: "Wird geladen... Fenster „Eigenschaften“ wird initialisiert", fr: "Chargement en cours... Initialisation du formulaire « Propriété »", es: "Cargando...Inicializando el formulario 'Propiedades'", pt: "Carregando...Inicializando o formulário 'Propriedade'", it: "Caricamento in corso...Inizializzazione della finestra 'Proprietà'", ru: "Загрузка...Инициализация формы «Свойства»", zhHans: "正在加载…正在初始化“属性”窗体", zhHant: "載入中...正在初始化「性質」視窗", ko: "로딩 중...'Property' 폼 초기화 중");
        InitialDialog.progressBar.Value = (int)(InitialDialog.progressBar.Maximum * 0.7);


        FormProperty = new FormProperty { formMain = this, Visible = false, Owner = this };
        // 261130Cl 追加 (issue #11): 切り開きの条件が変わったら、表示中の切り開き画像を作り直す
        unrollTimer.Tick += unrollTimer_Tick;
        foreach (var n in new[] { FormProperty.numericUpDownUnrolledImageXstart, FormProperty.numericUpDownUnrolledImageXend, FormProperty.numericUpDownUnrolledImageXstep, FormProperty.numericUpDownUnrollChiDivision })
            n.ValueChanged += (_, _) => RequestUnroll();
        FormProperty.checkBoxOmitSpots.CheckedChanged += (_, _) => RequestUnroll();
        // 261130Cl 追加: 波長だけを変えたとき、座標表示の d と、d で指定した積分範囲が次の操作まで古いままだった
        FormProperty.waveLengthControl.WavelengthChanged += (_, _) =>
        {
            if (!IsImageReady || Skip) return;
            IP.WaveLength = FormProperty.WaveLength;
            if (IP.Mode == HorizontalAxis.d) IntegralArea_Changed(this, EventArgs.Empty);
        };
        // 261130Cl 追加: 方位角分割解析は今のフレームだけを処理するので、その間は連番の「すべて」「選択」を選べないようにする
        toolStripMenuItemAzimuthalDivisionAnalysis.CheckedChanged += (_, _) =>
            toolStripMenuItemAllSequentialImages.Enabled = toolStripMenuItemSelectedSequentialImages.Enabled = !toolStripMenuItemAzimuthalDivisionAnalysis.Checked;

        InitialDialog.Text = Crystallography.Localization.Loc(en: "Now Loading...Initializing 'Calibrate Intensity' form", ja: "読み込み中...「強度校正」フォームを初期化中", de: "Wird geladen... Fenster „Intensität kalibrieren“ wird initialisiert", fr: "Chargement en cours... Initialisation du formulaire « Étalonner l'intensité »", es: "Cargando...Inicializando el formulario 'Calibrar intensidad'", pt: "Carregando...Inicializando o formulário 'Calibrar intensidade'", it: "Caricamento in corso...Inizializzazione della finestra 'Calibra intensità'", ru: "Загрузка...Инициализация формы «Калибровка интенсивности»", zhHans: "正在加载…正在初始化“强度校准”窗体", zhHant: "載入中...正在初始化「校正強度」視窗", ko: "로딩 중...'Calibrate Intensity' 폼 초기화 중");
        InitialDialog.progressBar.Value = (int)(InitialDialog.progressBar.Maximum * 0.8);
        Application.DoEvents();

        FormCalibrateIntensity = new FormCalibrateIntensity { formMain = this, Visible = false, Owner = this };

        InitialDialog.Text = Crystallography.Localization.Loc(en: "Now Loading...Initializing 'Save Image' form.", ja: "読み込み中...「画像保存」フォームを初期化中。", de: "Wird geladen... Fenster „Bild speichern“ wird initialisiert.", fr: "Chargement en cours... Initialisation du formulaire « Enregistrer l'image ».", es: "Cargando...Inicializando el formulario 'Guardar imagen'.", pt: "Carregando...Inicializando o formulário 'Salvar imagem'.", it: "Caricamento in corso...Inizializzazione della finestra 'Salva immagine'.", ru: "Загрузка...Инициализация формы «Сохранить изображение».", zhHans: "正在加载…正在初始化“保存图像”窗体。", zhHant: "載入中...正在初始化「儲存影像」視窗。", ko: "로딩 중...'Save Image' 폼 초기화 중.");

        FormSaveImage = new FormSaveImage { FormMain = this, Owner = this, Visible = false };

        InitialDialog.Text = Crystallography.Localization.Loc(en: "Now Loading...Initializing 'Sequential' form.", ja: "読み込み中...「シーケンシャル画像」フォームを初期化中。", de: "Wird geladen... Fenster „Bildsequenz“ wird initialisiert.", fr: "Chargement en cours... Initialisation du formulaire « Séquentiel ».", es: "Cargando...Inicializando el formulario 'Secuencial'.", pt: "Carregando...Inicializando o formulário 'Sequencial'.", it: "Caricamento in corso...Inizializzazione della finestra 'Sequenziale'.", ru: "Загрузка...Инициализация формы «Последовательность».", zhHans: "正在加载…正在初始化“序列处理”窗体。", zhHant: "載入中...正在初始化「連續」視窗。", ko: "로딩 중...'Sequential' 폼 초기화 중.");

        FormSequentialImage = new FormSequentialImage { formMain = this, Owner = this, Visible = false };

        InitialDialog.Text = Crystallography.Localization.Loc(en: "Now Loading...Initializing 'Parameter option' form.", ja: "読み込み中...「パラメータオプション」フォームを初期化中。", de: "Wird geladen... Fenster „Parameteroptionen“ wird initialisiert.", fr: "Chargement en cours... Initialisation du formulaire « Option de paramètre ».", es: "Cargando...Inicializando el formulario 'Opciones de parámetro'.", pt: "Carregando...Inicializando o formulário 'Opção de parâmetro'.", it: "Caricamento in corso...Inizializzazione della finestra 'Opzioni parametro'.", ru: "Загрузка...Инициализация формы «Параметры».", zhHans: "正在加载…正在初始化“参数选项”窗体。", zhHant: "載入中...正在初始化「參數選項」視窗。", ko: "로딩 중...'Parameter option' 폼 초기화 중.");

        FormParameterOption = new FormParameterOption { FormMain = this, Owner = this, Visible = false };

        InitialDialog.progressBar.Value = (int)(InitialDialog.progressBar.Maximum * 0.9);
        InitialDialog.Text = Crystallography.Localization.Loc(en: "Now Loading...Initializing 'SACLA' form.", ja: "読み込み中...「SACLA」フォームを初期化中。", de: "Wird geladen... Fenster „SACLA“ wird initialisiert.", fr: "Chargement en cours... Initialisation du formulaire « SACLA ».", es: "Cargando...Inicializando el formulario 'SACLA'.", pt: "Carregando...Inicializando o formulário 'SACLA'.", it: "Caricamento in corso...Inizializzazione della finestra 'SACLA'.", ru: "Загрузка...Инициализация формы «SACLA».", zhHans: "正在加载…正在初始化“SACLA”窗体。", zhHant: "載入中...正在初始化「SACLA」視窗。", ko: "로딩 중...'SACLA' 폼 초기화 중.");

        FormFindParameterBruteForce = new FormFindParameterBruteForce { FormMain = this, Owner = this, Visible = false };

        FormProperty.Visible = true;


        InitialDialog.Text = Crystallography.Localization.Loc(en: "Now Loading...Initializing Macro function.", ja: "読み込み中...マクロ機能を初期化中。", de: "Wird geladen... Makrofunktion wird initialisiert.", fr: "Chargement en cours... Initialisation de la fonction Macro.", es: "Cargando...Inicializando la función Macro.", pt: "Carregando...Inicializando a função de macro.", it: "Caricamento in corso...Inizializzazione della funzione Macro.", ru: "Загрузка...Инициализация функции макросов.", zhHans: "正在加载…正在初始化宏功能。", zhHant: "載入中...正在初始化巨集功能。", ko: "로딩 중...매크로 기능 초기화 중.");

        FormMacro = new FormMacro(Python.CreateEngine(), new Macro(this)) { Visible = false };
        //260712Cl 削除: 戻り値未使用のデッドコード (旧デバッグ残骸)
        //Type t = typeof(Macro);
        //MemberInfo[] members = t.GetMembers();
        //var methods = t.GetMethods();


        InitialDialog.Text = Crystallography.Localization.Loc(en: "Now Loading...Reading registries", ja: "読み込み中...レジストリを読み込み中", de: "Wird geladen... Registry wird gelesen", fr: "Chargement en cours... Lecture du registre", es: "Cargando...Leyendo el registro", pt: "Carregando...Lendo os registros", it: "Caricamento in corso...Lettura del registro di sistema", ru: "Загрузка...Чтение реестра", zhHans: "正在加载…正在读取注册表", zhHant: "載入中...正在讀取登錄", ko: "로딩 중...레지스트리 읽는 중");

        Registry(Reg.Mode.Read);

        InitialDialog.Text = Crystallography.Localization.Loc(en: "Now Loading...Generating ReadMe.txt.", ja: "読み込み中...ReadMe.txt を生成中。", de: "Wird geladen... ReadMe.txt wird erzeugt.", fr: "Chargement en cours... Génération de ReadMe.txt.", es: "Cargando...Generando ReadMe.txt.", pt: "Carregando...Gerando o ReadMe.txt.", it: "Caricamento in corso...Generazione di ReadMe.txt.", ru: "Загрузка...Создание ReadMe.txt.", zhHans: "正在加载…正在生成 ReadMe.txt。", zhHant: "載入中...正在產生 ReadMe.txt。", ko: "로딩 중...ReadMe.txt 생성 중.");

        ReadMeGenerator.WriteReadMeFile(
            "IPAnalyzer   " + Version.VersionAndDate,
            Version.Introduction,
            Version.Manual,
            Version.CopyRight,
            Version.Condition,
            Version.Exemption,
            Version.Adress,
            Version.Acknowledge,
            Version.History);

        InitialDialog.Text = Crystallography.Localization.Loc(en: "Now Loading...Checking command line options.", ja: "読み込み中...コマンドライン引数を確認中。", de: "Wird geladen... Kommandozeilenoptionen werden geprüft.", fr: "Chargement en cours... Vérification des options de ligne de commande.", es: "Cargando...Comprobando las opciones de línea de comandos.", pt: "Carregando...Verificando as opções de linha de comando.", it: "Caricamento in corso...Controllo delle opzioni della riga di comando.", ru: "Загрузка...Проверка параметров командной строки.", zhHans: "正在加载…正在检查命令行选项。", zhHant: "載入中...正在檢查命令列選項。", ko: "로딩 중...명령줄 옵션 확인 중.");
        var s = Environment.GetCommandLineArgs();
        //260712Cl ループ内 string 連結を string.Join 化
        //var fileName = "";
        //for (int i = 1; i < s.Length; i++)
        //    fileName += (i == 1 ? "" : " ") + s[i];
        var fileName = string.Join(' ', s.Skip(1));
        if (s.Length > 1)
        {
            if (fileName.EndsWith("img") || fileName.EndsWith("stl") || fileName.EndsWith("ccd") || fileName.EndsWith("ipf"))
                ReadImage(fileName);
            else if (fileName.EndsWith("prm"))
                ReadParameter(fileName);
            else if (fileName.EndsWith("mas"))
                ReadMask(fileName);
        }

        Clipboard.SetDataObject("IPAnalyzer");

        SetText();

        InitialDialog.progressBar.Value = (int)(InitialDialog.progressBar.Maximum * 1);

        InitialDialog.Text = Crystallography.Localization.Loc(en: "Initializing has been finished successfully. You can close this window.", ja: "初期化が正常に完了しました。このウィンドウを閉じてかまいません。", de: "Initialisierung erfolgreich abgeschlossen. Sie können dieses Fenster schließen.", fr: "L'initialisation s'est terminée avec succès. Vous pouvez fermer cette fenêtre.", es: "La inicialización se ha completado correctamente. Puede cerrar esta ventana.", pt: "A inicialização foi concluída com sucesso. Você pode fechar esta janela.", it: "L'inizializzazione è terminata con successo. Puoi chiudere questa finestra.", ru: "Инициализация успешно завершена. Это окно можно закрыть.", zhHans: "初始化已成功完成。您可以关闭此窗口。", zhHant: "初始化已成功完成。您可以關閉此視窗。", ko: "초기화가 성공적으로 완료되었습니다. 이 창을 닫아도 됩니다.");
        if (InitialDialog.AutomaticallyClose)
            InitialDialog.Visible = false;

        //Directory.Delete(Application.UserAppDataPath, true);
        // 261124Cl 変更: 先頭の空フォルダ整理と同じく、空のときだけ非再帰で削除する (旧: 中身ごと再帰削除)。
        //   Application.UserAppDataPath (…\バージョン) は参照しただけで作られる空フォルダで、現在アプリも共有ライブラリもここには保存しない
        //   (保存先は親フォルダ = FormMain.UserAppDataPath 等)。将来ここへ何かが保存されても消さないようにする
        // 261202Cl 変更: 先頭の空フォルダ整理と同じ理由 (同時に起動したもう一方が先に消す) で、2 つの整理をそれぞれ try で囲む (中身は変更なし)
        try
        {
            var versionDataPath = Application.UserAppDataPath;
            if (!Directory.EnumerateFileSystemEntries(versionDataPath).Any())
                Directory.Delete(versionDataPath);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        //260712Cl 条件反転バグ修正: 「存在しない時だけ削除」の no-op になっていた
        //if (!File.Exists(UserAppDataPath + "IPAnalyzerSetup.msi"))
        try
        {
            if (File.Exists(UserAppDataPath + "IPAnalyzerSetup.msi"))
                File.Delete(UserAppDataPath + "IPAnalyzerSetup.msi");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }

    }

    // 260601Cl 追加: --capture (GuiCapture) 用の代表状態準備。ReciPro/FormMain.PrepareCaptureCrystalSelection に相当。
    // 起動スプラッシュ (InitialDialog) を隠し、代表的な回折画像を読み込んで、画像依存フォームを典型例に近づける。
    internal bool PrepareCaptureState()
    {
        // try { if (InitialDialog != null) InitialDialog.Visible = false; } catch { /* スプラッシュ非表示失敗は無視 */ } // (261106Ch) Previous explicit null guard.
        try { InitialDialog?.Visible = false; } catch { /* スプラッシュ非表示失敗は無視 */ } // (261106Ch) Null-conditional assignment; retain the existing exception handling.
        try
        {
            var sample = GuiCapture.FindSampleImage();
            //if (sample != null) { ReadImage(sample); return true; } // 261130Cl 変更前
            // 261130Cl 変更: 明るさは Linear にし、ダイレクトスポットを画像の実際の中心に合わせる (レジストリの値のままだと、マニュアルの画像で中心が大きくずれていた)
            if (sample != null)
            {
                //ReadImage(sample); // 261217Cl 変更前
                if (!ReadImage(sample)) return false; // 261217Cl 変更 (N2-132): 読めなければ撮影の準備は失敗 (空のまま撮影する)
                comboBoxScale1.SelectedIndex = 1;
                comboBoxScaleLine.SelectedIndex = 1; // 目盛線は粗く (未選択のままだと細かい角度のラベルが重なる)
                if (System.IO.Path.GetFileName(sample).StartsWith("CeO2_変換前", StringComparison.Ordinal))
                    FormProperty.DirectSpotPosition = new PointD(1025.98, 785.58); // CeO2 の 111 のリングに円を当てはめた値 (残差 0.13 px)
                Application.DoEvents();
                return true;
            }
        }
        catch { /* サンプル画像が無い/読込失敗時は空のまま撮影する (最善努力) */ }
        return false;
    }

    //フォームクローズ時
    private void FormMain_FormClosed(object sender, FormClosedEventArgs e)
    {
        unrollTimer.Dispose(); // 261130Cl 追加
        FormProperty.SaveParameterForEachImageType(Ring.ImageType);

        if (!clearRegistrycheckAndRestartToolStripMenuItem.Checked)
            Registry(Reg.Mode.Write);
        else
            ResetRegistry();

        graphControlProfile.AddProfile(new Profile());
    }

    /// <summary>
    /// 
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void FormMain_FormClosing(object sender, FormClosingEventArgs e)
    {

        Properties.Settings.Default.Save();
        FormProperty.Close();
        FormDrawRing.Close();
        FormFindParameter.Close();
        FormAutoProc.Close();
        //FormIntTable.Close();
        e.Cancel = false;
    }

    #endregion

    #region 描画関数
    private void scalablePictureBox_Draw()
    {//scalablePictureBoxから描画要求が出されたとき
        Draw();
    }

    private void scalablePictureBoxThumbnail_Draw()
    {

    }

    public void Draw()
    {
        if (SkipDrawing || !IsImageReady) return;
        //if (!toolStripButtonUnroll.Checked) // 261130Cl 変更前
        if (!IsUnrolledShown) // 261130Cl 変更: ボタンではなく、表示中の画像で判定する
        {
            //260712Cl 毎フレームの List 再生成 (旧: pseudoBitmap.Filter1 = [.. Ring.IsThresholdOver]; 等) をやめ、
            //サイズ一致時は in-place コピーで割り当てゼロに。Filter1〜5 は Draw() 以外で参照保持されない。
            static void copyFilter(bool[] src, List<bool> dst)
            {
                if (dst.Count == src.Length)
                    src.AsSpan().CopyTo(CollectionsMarshal.AsSpan(dst));
                else
                {
                    dst.Clear();
                    dst.AddRange(src);
                }
            }
            copyFilter(Ring.IsThresholdOver, pseudoBitmap.Filter1);
            copyFilter(Ring.IsThresholdUnder, pseudoBitmap.Filter2);
            copyFilter(Ring.IsSpots, pseudoBitmap.Filter3);
            copyFilter(Ring.IsOutsideOfIntegralRegion, pseudoBitmap.Filter4);
            copyFilter(Ring.IsOutsideOfIntegralProperty, pseudoBitmap.Filter5);
        }

        //var bmp = pseudoBitmap.GetImage(scalablePictureBox.Center, scalablePictureBox.Zoom, scalablePictureBox.pictureBox.ClientSize);
        // 261124Cl 変更 (所見 11): GetImage は PseudoBitmap 内部のキャッシュ destBmp を返し、別の大きさで呼ばれると Dispose する (主画面とサムネイルで共有)。
        //   表示・保存に使う前に Clone して呼び出し側で所有する (キャッシュは Dispose しない)。旧: キャッシュをそのまま pictureBox に渡していた
        //var bmp = (Bitmap)pseudoBitmap.GetImage(scalablePictureBox.Center, scalablePictureBox.Zoom, scalablePictureBox.pictureBox.ClientSize)?.Clone(); // 261125Cl 変更前
        // 261125Cl 変更: Crystallography 48caf95 の PseudoBitmap.RenderInto で、この画面が所有する Bitmap (mainViewBitmap) に描く。
        //   大きさか画素形式が変わったときだけ作り直し、描画のたびの全画素 Clone をやめる。描画中はロックされるので、表示中なら先に外す
        var viewSize = scalablePictureBox.pictureBox.ClientSize;
        if (scalablePictureBox.Center.IsNaN || viewSize.Width <= 0 || viewSize.Height <= 0) return;
        #region 261205Cl 変更前: 表示中の Bitmap を外して (Image = null) から描いていたので、描いている間の WM_PAINT で画面が一瞬白く光った
        //if (mainViewBitmap == null || mainViewBitmap.Width != viewSize.Width || mainViewBitmap.Height != viewSize.Height || mainViewBitmap.PixelFormat != pseudoBitmap.ImagePixelFormat)
        //{
        //    var next = new Bitmap(viewSize.Width, viewSize.Height, pseudoBitmap.ImagePixelFormat); // 先に確保する (失敗しても前の Bitmap は生きたまま)
        //    if (ReferenceEquals(scalablePictureBox.pictureBox.Image, mainViewBitmap)) scalablePictureBox.pictureBox.Image = null;
        //    var previous = mainViewBitmap;
        //    mainViewBitmap = next;
        //    previous?.Dispose();
        //}
        //else if (ReferenceEquals(scalablePictureBox.pictureBox.Image, mainViewBitmap))
        //    scalablePictureBox.pictureBox.Image = null;
        //if (!pseudoBitmap.RenderInto(PseudoBitmap.GetDrawingArea(scalablePictureBox.Center, scalablePictureBox.Zoom, viewSize), mainViewBitmap)) return;
        //var bmp = mainViewBitmap;
        #endregion
        // 261205Cl 変更: 表示していない控えに描く。表示中の絵は、下で差し替えるまでそのまま
        var bmp = renderIntoBackBuffer(scalablePictureBox.pictureBox, ref mainViewBitmap, ref mainViewBitmapBack, PseudoBitmap.GetDrawingArea(scalablePictureBox.Center, scalablePictureBox.Zoom, viewSize), viewSize);
        if (bmp == null) return;
        using var g = Graphics.FromImage(bmp); //260712Cl using化 (毎フレームの GDI ハンドル滞留を防止)
        g.SmoothingMode = SmoothingMode.AntiAlias;

        if (IsUnrolledShown) // 261130Cl 追加 (issue #11): 検出器座標の重ね描き (保存範囲の枠・マスク点・リングの楕円・目盛線・中心) の代わりに、切り開きの座標の目盛線とリングを描く
            DrawUnrolledOverlay(g);
        else { // 261130Cl 追加

        //メイン中に水色の枠(SaveImageの範囲)を表示
        if (FormSaveImage.Visible)
        {
            //260712Cl 毎フレームの Pen 生成 (旧: var pen = new Pen(Brushes.LightBlue);) をやめキャッシュ済み Pens.* を使用
            //傾きを考慮していないので、正確ではないが、とりあえず。
            var upperLeft = new PointD(
                FormProperty.DirectSpotPosition.X - FormSaveImage.ImageCenter.X * FormSaveImage.ImageResolution / FormProperty.numericBoxPixelSizeX.Value,
                FormProperty.DirectSpotPosition.Y - FormSaveImage.ImageCenter.Y * FormSaveImage.ImageResolution / FormProperty.numericBoxPixelSizeY.Value);

            var lowerRight = new PointD(
                FormProperty.DirectSpotPosition.X + (FormSaveImage.ImageSize.Width - FormSaveImage.ImageCenter.X) * FormSaveImage.ImageResolution / FormProperty.numericBoxPixelSizeX.Value,
                FormProperty.DirectSpotPosition.Y + (FormSaveImage.ImageSize.Height - FormSaveImage.ImageCenter.Y) * FormSaveImage.ImageResolution / FormProperty.numericBoxPixelSizeY.Value);

            var rect = scalablePictureBox.ConvertToClientRect(new RectangleD(upperLeft.X, upperLeft.Y, lowerRight.X - upperLeft.X, lowerRight.Y - upperLeft.Y)).ToRectangleF();

            g.DrawRectangle(Pens.LightBlue, rect.X, rect.Y, rect.Width, rect.Height); //260712Cl
        }

        //マウスで一秒以上長押しした点にペケ
        try
        {
            if (!selectedSpot.IsNaN)
            {
                var pt = scalablePictureBox.ConvertToClientPt(selectedSpot);
                //260712Cl 旧: var pen = new Pen(Brushes.Orange); (毎フレーム生成・未Dispose)
                g.DrawLine(Pens.Orange, new PointF((float)pt.X + 4, (float)pt.Y + 4), new PointF((float)pt.X - 4, (float)pt.Y - 4));
                g.DrawLine(Pens.Orange, new PointF((float)pt.X - 4, (float)pt.Y + 4), new PointF((float)pt.X + 4, (float)pt.Y - 4));
            }
        }
        catch { }

        //マニュアルマスク点にペケ
        try
        {
            if (manualMaskPoints.Count > 0)
            {
                foreach (PointD p in manualMaskPoints)
                {
                    var pt = scalablePictureBox.ConvertToClientPt(p);
                    //260712Cl 旧: var pen = new Pen(Brushes.HotPink); (点数×毎フレーム生成・未Dispose)
                    g.DrawLine(Pens.HotPink, new PointF((float)pt.X + 4, (float)pt.Y + 4), new PointF((float)pt.X - 4, (float)pt.Y - 4));
                    g.DrawLine(Pens.HotPink, new PointF((float)pt.X - 4, (float)pt.Y + 4), new PointF((float)pt.X + 4, (float)pt.Y - 4));
                }
            }
        }
        catch { }

        #region リングを描く
        if (FormDrawRing.Visible && FormDrawRing.R > 0)
        {
            try
            {
                var Rect = new RectangleF(0, 0, 0, 0);
                var cameraLength1 = FormProperty.CameraLength1;
                var Phi = FormProperty.numericBoxTiltPhi.RadianValue;
                var Tau = FormProperty.numericBoxTiltTau.RadianValue;

                (var OffSet, var EllipseWidth, var EllipseHeight, var Cos, var Sin) = Geometry.GetEllipseRectangleAndRot(FormDrawRing.R, cameraLength1, Phi, Tau);

                //260712Cl 削除: 同一 bmp への Graphics 二重生成 (メソッド先頭で生成済み。transform も未変更のため等価)
                //g = Graphics.FromImage(bmp);
                //g.SmoothingMode = SmoothingMode.AntiAlias;

                //まずビーム中心を原点に持ってくる

                PointF center = scalablePictureBox.ConvertToClientPt(FormProperty.DirectSpotPosition).ToPointF();
                PointD centerD = scalablePictureBox.ConvertToClientPt(FormProperty.DirectSpotPosition);

                Matrix3D m = new(1, 0, 0, 0, 1, 0, centerD.X, centerD.Y, 1);

                //次にディスプレイ上のピクセルと画像のピクセルを同じにする
                float scale = (float)(1 / scalablePictureBox.Zoom); //SrcRectF.Width / ClientRect.Width;

                m *= new Matrix3D(1 / scale, 0, 0, 0, 1 / scale, 0, 0, 0, 1);
                //次に画像ピクセル空間を実空間にする
                float pixelSizeX = (float)FormProperty.numericBoxPixelSizeX.Value;
                float pixelSizeY = (float)FormProperty.numericBoxPixelSizeY.Value;
                float TanKsi = (float)Math.Tan(FormProperty.numericBoxPixelKsi.RadianValue);

                m *= new Matrix3D(1 / pixelSizeX, 0, 0, -TanKsi / pixelSizeX, 1 / pixelSizeY, 0, 0, 0, 1);

                //楕円の中心位置のずれをオフセット

                m *= new Matrix3D(1, 0, 0, 0, 1, 0, OffSet.X, OffSet.Y, 1);

                //楕円の傾きをセット

                m *= new Matrix3D(Cos, Sin, 0, -Sin, Cos, 0, 0, 0, 1);

                g.MultiplyTransform(new Matrix(1, 0, 0, 1, center.X, center.Y));

                g.MultiplyTransform(new Matrix(1 / pixelSizeX, 0, -TanKsi / pixelSizeX, 1 / pixelSizeY, 0, 0));

                g.MultiplyTransform(new Matrix(1 / scale, 0, 0, 1 / scale, 0, 0));

                g.MultiplyTransform(new Matrix(1, 0, 0, 1, (float)OffSet.X, (float)OffSet.Y));

                g.MultiplyTransform(new Matrix((float)Cos, (float)Sin, -(float)Sin, (float)Cos, 0, 0));

                //最後に楕円を描画
                RectangleF RectangleOfEllipse = new RectangleF(-(float)EllipseWidth, -(float)EllipseHeight,
                   (float)EllipseWidth * 2, (float)EllipseHeight * 2);

                g.Transform = new Matrix((float)m.E11, (float)m.E21, (float)m.E12, (float)m.E22, (float)m.E13, (float)m.E23);

                //260712Cl 旧: g.DrawEllipse(new Pen(Brushes.Yellow, 0.01f), RectangleOfEllipse); (未Dispose)
                using var ringPen = new Pen(Color.Yellow, 0.01f);
                g.DrawEllipse(ringPen, RectangleOfEllipse);

                g.Transform = new Matrix(1, 0, 0, 1, 0, 0);
            }
            catch { }

        }
        #endregion

        //Scale Line
        if (comboBoxScaleLine.SelectedIndex != 0)
            DrawScale(g);

        //中心点にペケ
        try
        {
            PointD pt = scalablePictureBox.ConvertToClientPt(FormProperty.DirectSpotPosition);
            //260712Cl 旧: Pen pen = new Pen(Brushes.Fuchsia); (毎フレーム生成・未Dispose)
            g.DrawLine(Pens.Fuchsia, new PointF((float)pt.X + 4, (float)pt.Y + 4), new PointF((float)pt.X - 4, (float)pt.Y - 4));
            g.DrawLine(Pens.Fuchsia, new PointF((float)pt.X - 4, (float)pt.Y + 4), new PointF((float)pt.X + 4, (float)pt.Y - 4));
        }
        catch { }

        } // 261130Cl 追加 (else の終わり)

        var oldImage = scalablePictureBox.pictureBox.Image; //260712Cl 旧 Bitmap を明示解放 (毎フレームの GDI/ネイティブメモリ滞留防止)
        scalablePictureBox.pictureBox.Image = bmp;
        //if (!ReferenceEquals(oldImage, bmp)) oldImage?.Dispose(); //GetImage が destBmp をキャッシュ再利用する将来実装でも、同一インスタンスは破棄しない (261124Cl: bmp は Clone した自前の Bitmap なので、oldImage も前回の自前の複製) // 261205Cl 変更前
        // 261205Cl 変更: 前に表示していた Bitmap は次の描画の控えになるので破棄しない (自前の 2 枚以外のときだけ破棄する)。表示した方を表示中、前の方を控えにする
        if (oldImage != null && !ReferenceEquals(oldImage, mainViewBitmap) && !ReferenceEquals(oldImage, mainViewBitmapBack)) oldImage.Dispose();
        (mainViewBitmap, mainViewBitmapBack) = (mainViewBitmapBack, mainViewBitmap); // bmp は控え (mainViewBitmapBack) だった
        scalablePictureBox.Refresh();

        //サムネイルに画像転送
        DrawThumnail();
    }

    /// <summary>261130Cl 追加 (issue #11): 切り開き画像の上に、2θ (縦線) と χ (横線) の目盛線と、Draw Ring のリング (縦線) を描く。線の間隔・色・太さ・ラベルの設定は元画像の目盛線と共通</summary>
    private void DrawUnrolledOverlay(Graphics g)
    {
        int width = scalablePictureBox.pictureBox.ClientSize.Width, height = scalablePictureBox.pictureBox.ClientSize.Height;
        var area = scalablePictureBox.DrawingArea;
        double toX(double degree) => scalablePictureBox.ConvertToClientPt(new PointD((degree / 180 * Math.PI - unrolled.Start) / unrolled.Step, 0)).X;
        double toY(double degree) => scalablePictureBox.ConvertToClientPt(new PointD(0, degree / 360 * unrolled.ChiDivision)).Y;
        double top = Math.Max(0, scalablePictureBox.ConvertToClientPt(new PointD(0, -0.5)).Y), bottom = Math.Min(height, scalablePictureBox.ConvertToClientPt(new PointD(0, pseudoBitmap.Height - 0.5)).Y);
        double left = Math.Max(0, scalablePictureBox.ConvertToClientPt(new PointD(-0.5, 0)).X), right = Math.Min(width, scalablePictureBox.ConvertToClientPt(new PointD(pseudoBitmap.Width - 0.5, 0)).X);
        if (!(left < right && top < bottom)) return;

        if (comboBoxScaleLine.SelectedIndex > 0)
        {
            using var chiPen = new Pen(FormProperty.colorControlScaleAzimuth.Color, FormProperty.trackBarScaleLineWidth.Value) { DashStyle = DashStyle.Dash };
            using var thetaPen = new Pen(FormProperty.colorControlScale2Theta.Color, FormProperty.trackBarScaleLineWidth.Value) { DashStyle = DashStyle.Dash };
            using var chiBrush = new SolidBrush(FormProperty.colorControlScaleAzimuth.Color);
            using var thetaBrush = new SolidBrush(FormProperty.colorControlScale2Theta.Color);
            using var font = new Font("Tahoma", 10);

            for (int n = 0, step = comboBoxScaleLine.SelectedIndex switch { 1 => 30, 2 => 15, _ => 5 }; n < 360; n += step)
            {
                var y = toY(n);
                if (y < top || y > bottom) continue;
                g.DrawLine(chiPen, (float)left, (float)y, (float)right, (float)y);
                if (FormProperty.checkBoxScaleLabel.Checked)
                    g.DrawString($"{n}°", font, chiBrush, (float)left, (float)y);
            }

            //表示中の 2θ の範囲を、細かさの設定に応じておよそ 5・10・20 以上に分ける (1・2・5 × 10 のべき)
            double min = Math.Max(unrolled.Start, unrolled.Start + area.X * unrolled.Step) / Math.PI * 180;
            double max = Math.Min(unrolled.End, unrolled.Start + (area.X + area.Width) * unrolled.Step) / Math.PI * 180;
            if (max > min)
            {
                int divisions = comboBoxScaleLine.SelectedIndex switch { 1 => 5, 2 => 10, _ => 20 };
                var pow = Math.Pow(10, Math.Floor(Math.Log10((max - min) / divisions)));
                var step = pow * (((max - min) / divisions / pow) switch { >= 5 => 5, >= 2 => 2, _ => 1 });
                for (var n = Math.Ceiling(min / step - 1e-9); n * step <= max + step * 1e-9; n++)
                {
                    var x = toX(n * step);
                    g.DrawLine(thetaPen, (float)x, (float)top, (float)x, (float)bottom);
                    if (FormProperty.checkBoxScaleLabel.Checked)
                        g.DrawString($"{Math.Round(n * step, 8)}°", font, thetaBrush, (float)x, (float)bottom - font.Height);
                }
            }
        }

        if (FormDrawRing.Visible && FormDrawRing.TwoTheta > 0)
        {
            var x = toX(FormDrawRing.TwoTheta / Math.PI * 180);
            if (x >= left && x <= right)
                g.DrawLine(Pens.Yellow, (float)x, (float)top, (float)x, (float)bottom);
        }
    }

    #region DrawScale
    private void DrawScale(Graphics g)
    {
        int width = scalablePictureBox.pictureBox.ClientSize.Width, height = scalablePictureBox.pictureBox.ClientSize.Height;
        if (width == 0 || height == 0) return;

        var zoom = scalablePictureBox.Zoom; //SrcRectF.Width / ClientRect.Width;
        var clientCenter = scalablePictureBox.Center;
        var pixelSizeX = (float)FormProperty.numericBoxPixelSizeX.Value;
        var pixelSizeY = (float)FormProperty.numericBoxPixelSizeY.Value;
        var TanKsi = (float)Math.Tan(FormProperty.numericBoxPixelKsi.RadianValue);
        g.Transform = new Matrix(
            (float)(1 * zoom / pixelSizeX), 0, (float)(-TanKsi * zoom / pixelSizeX), (float)(zoom / pixelSizeY),
            (float)(FormProperty.FootPosition.X * zoom + width / 2.0 - clientCenter.X * zoom),
            (float)(FormProperty.FootPosition.Y * zoom + height / 2.0 - clientCenter.Y * zoom));

        //検出器の隅っこ4点の座標(検出器座標系 mm単位)
        var cornerDetector = new[] { convertScreenToDetector(0, 0), convertScreenToDetector(width, 0), convertScreenToDetector(width, height), convertScreenToDetector(0, height) };
        var cornerReals = new[] { convertScreenToReal(0, 0), convertScreenToReal(width, 0), convertScreenToReal(width, height), convertScreenToReal(0, height) };
        var originSrc = convertReciprocalToDetector(new Vector3DBase(0, 0, 0));

        var p = scalablePictureBox.ConvertToClientPt(FormProperty.DirectSpotPosition);
        var originInside = p.X > 0 && p.Y > 0 && p.X < width && p.Y < height;

        //Azimuthのスケールライン ここから
        int azimuthStep = comboBoxScaleLine.SelectedIndex switch { 1 => 30, 2 => 15, 3 => 5, _ => 30 };
        //260712Cl Pen/Font を using 化し、ラベル描画ごとの SolidBrush 生成 (旧 L933/972/993) を 2 個の事前生成に集約
        using var pen = new Pen(FormProperty.colorControlScaleAzimuth.Color, (float)(FormProperty.trackBarScaleLineWidth.Value / zoom * (pixelSizeX + pixelSizeY) / 2));
        using var font = new Font("Tahoma", (float)(15 / zoom * (pixelSizeX + pixelSizeY) / 2));
        using var azimuthBrush = new SolidBrush(FormProperty.colorControlScaleAzimuth.Color);
        using var twoThetaBrush = new SolidBrush(FormProperty.colorControlScale2Theta.Color);

        var length = new[] { (cornerReals[0]- cornerReals[1]).Length, (cornerReals[1] - cornerReals[2]).Length,
            (cornerReals[2] - cornerReals[3]).Length, (cornerReals[3] - cornerReals[0]).Length };

        for (double n = 0; n < 180; n += azimuthStep)
        {
            pen.DashStyle = n % 10 == 0 ? DashStyle.Dash : DashStyle.Dot;

            var crossPts = new List<(PointD pt, int index)>();
            double cos = Math.Cos(n / 180.0 * Math.PI), sin = Math.Sin(n / 180.0 * Math.PI);
            //n度傾いた平面と、画像のエッジの交点を求める
            for (int i = 0; i < 4; i++)
            {
                //  0 - 1
                //  |   |
                //  3 - 2 
                var j = i < 3 ? i + 1 : 0;
                var cross = Geometry.GetCrossPoint(sin, -cos, 0, 0, cornerReals[i], cornerReals[j]);
                double length1 = (cornerReals[i] - cross).Length, length2 = (cornerReals[j] - cross).Length;
                if (length1 + length2 < length[i] * 1.001)
                    crossPts.Add((length1 / length[i] * cornerDetector[j] + length2 / length[i] * cornerDetector[i], i));
                if (crossPts.Count == 2)
                {
                    //直線描画
                    g.DrawLine(pen, crossPts[0].pt.ToPointF(), crossPts[1].pt.ToPointF());

                    if (FormProperty.checkBoxScaleLabel.Checked)//ラベル描画
                    {
                        //インデックス 0 が、n°に相当するかどうかを判定
                        var atan = Math.Atan2(crossPts[0].pt.Y - originSrc.Y, crossPts[0].pt.X - originSrc.X) / Math.PI * 180;
                        if (atan < -135) atan += 360;

                        // 261130Cl 追加 (issue #11): ラベルも χ の設定 (基準方向・回転) に従わせる。マウス座標と同じ −180°〜180°
                        static string chiLabel(double azimuthDegree)
                        {
                            var chi = Math.Round(Ring.AzimuthToChi(azimuthDegree / 180 * Math.PI) / Math.PI * 180, 6);
                            return (chi >= 180 ? chi - 360 : chi).ToString("g12");
                        }
                        var str = new string[2];
                        if (Math.Min(Math.Abs(atan - n), Math.Abs(atan - n + 360)) < Math.Min(Math.Abs(atan - n + 180), Math.Abs(atan - n - 180)))
                            //str = originInside ? [n.ToString("g12"), (n - 180).ToString("g12")] : [n.ToString("g12"), n.ToString("g12")]; // 261130Cl 変更前
                            str = originInside ? [chiLabel(n), chiLabel(n - 180)] : [chiLabel(n), chiLabel(n)];
                        else
                            //str = originInside ? [(n - 180).ToString("g12"), n.ToString("g12")] : [(n - 180).ToString("g12"), (n - 180).ToString("g12")]; // 261130Cl 変更前
                            str = originInside ? [chiLabel(n - 180), chiLabel(n)] : [chiLabel(n - 180), chiLabel(n - 180)];

                        var skip = -1;
                        if (!originInside)//ダイレクトスポットが描画範囲内に含まれていないときは 中心に近い点は削除
                            skip = (crossPts[0].pt - originSrc).Length > (crossPts[1].pt - originSrc).Length ? 1 : 0;

                        for (int k = 0; k < 2; k++)
                        {
                            var shift = new PointD(crossPts[k].index == 1 ? -3 : 0, crossPts[k].index == 2 ? -2 : 0) * font.Size;
                            if (skip != k)
                                g.DrawString(str[k] + "°", font, azimuthBrush, (crossPts[k].pt + shift).ToPointF()); //260712Cl 事前生成ブラシを再利用
                        }
                    }
                    break;
                }
            }
        }
        //Azimuthのスケールライン ここまで

        //ここから2θのスケールラインの描画

        //2θの最大/最小値
        double max2Theta = 0, min2Theta = 0.0;
        //260712Cl 全縁ピクセルの List 構築 + Select().Min()/Max() の二重 Atan2 走査を単一パス化 (走査点集合・数値結果は旧コードと同一)
        //旧:
        //var edges = new List<Vector3DBase>();
        //edges.AddRange(Enumerable.Range(0, width).Select(w => convertScreenToReal(w, 0)));
        //edges.AddRange(Enumerable.Range(0, width).Select(w => convertScreenToReal(w, height)));
        //edges.AddRange(Enumerable.Range(0, height).Select(h => convertScreenToReal(0, h)));
        //edges.AddRange(Enumerable.Range(0, height).Select(h => convertScreenToReal(width, h)));
        //if (!originInside)
        //    min2Theta = edges.Select(p => Math.Atan2(Math.Sqrt(p.X2Y2), p.Z)).Min() / Math.PI * 180.0;
        //max2Theta = edges.Select(p => Math.Atan2(Math.Sqrt(p.X2Y2), p.Z)).Max() / Math.PI * 180.0;
        double minTheta = double.PositiveInfinity, maxTheta = double.NegativeInfinity;
        void accumulateTheta(Vector3DBase v)
        {
            var t = Math.Atan2(Math.Sqrt(v.X2Y2), v.Z);
            if (t < minTheta) minTheta = t;
            if (t > maxTheta) maxTheta = t;
        }
        for (int w = 0; w < width; w++) { accumulateTheta(convertScreenToReal(w, 0)); accumulateTheta(convertScreenToReal(w, height)); }
        for (int h = 0; h < height; h++) { accumulateTheta(convertScreenToReal(0, h)); accumulateTheta(convertScreenToReal(width, h)); }
        if (!originInside)
            min2Theta = minTheta / Math.PI * 180.0;
        max2Theta = maxTheta / Math.PI * 180.0;
        //2θの最大/最小値　ここまで

        //分割幅をきめる　ここから
        //fineのときは20分割以上、mediumは10分割以上、coarseは5分割以上になるように調節
        double dev = max2Theta - min2Theta;
        int thereshold = comboBoxScaleLine.SelectedIndex switch { 1 => 5, 2 => 15, 3 => 30, _ => 30 };
        int stepInteger = 5, stepPow = 0;
        for (stepPow = (int)Math.Log10(dev) + 1; stepPow > -7; stepPow--)
        {
            if (dev / (stepInteger = 5) / Math.Pow(10, stepPow) > thereshold) break;
            if (dev / (stepInteger = 2) / Math.Pow(10, stepPow) > thereshold) break;
            if (dev / (stepInteger = 1) / Math.Pow(10, stepPow) > thereshold) break;
        }
        //分割幅をきめる　ここまで

        int startN = (int)(min2Theta / stepInteger / Math.Pow(10, stepPow));
        int endN = (int)(max2Theta / stepInteger / Math.Pow(10, stepPow)) + 1;

        pen.Brush = twoThetaBrush; //260712Cl 旧: new SolidBrush(FormProperty.colorControlScale2Theta.Color); (未Dispose)


        for (double n = Math.Max(1, startN); n < endN; n++)
        {
            if (stepInteger == 1)
                pen.DashStyle = (n * stepInteger) % 5 == 0 ? DashStyle.Dash : DashStyle.Dot;
            else
                pen.DashStyle = (n * stepInteger) % 10 == 0 ? DashStyle.Dash : DashStyle.Dot;

            var twoTheta = n * stepInteger * Math.Pow(10, stepPow);
            var ptsArray = Geometry.ConicSection(twoTheta / 180 * Math.PI, FormProperty.DetectorTiltPhi.ToRadians(), FormProperty.DetectorTiltTau.ToRadians(), FormProperty.CameraLength2, cornerDetector[0], cornerDetector[2]);
            foreach (var pts in ptsArray)
                g.DrawLines(pen, pts.ToArray());

            //260712Cl 削除: labelPosition は下行で未使用 (ptsArray[0][Count/4] を使用) なのに、2θ線ごとに全点の座標変換走査が走っていた
            //var labelPosition = getLabelPosition(ptsArray.SelectMany(p => p).Where(e =>
            //{
            //    var p = scalablePictureBox.ConvertToClientPt(e);
            //    return p.X > 20 && p.Y > 20 && p.X < width - 20 && p.Y < height - 20;
            //}), originSrc, 0);
            if (FormProperty.checkBoxScaleLabel.Checked && ptsArray.Count != 0 && ptsArray[0].Count != 0)
                g.DrawString(twoTheta.ToString("g12") + "°", font, twoThetaBrush, ptsArray[0][ptsArray[0].Count / 4].ToPointF());// labelPosition.ToPointF()); //260712Cl ブラシ再利用
        }


        g.Transform = new Matrix(1, 0, 0, 1, 0, 0);
    }

    //260712Cl 削除: 唯一の呼び出し元 (DrawScale 内の labelPosition) が未使用のため呼び出しごと削除した
    ///// <summary>
    ///// 与えられた点集合 pts の中から、もっとも指定した方向に近い点を返す. deg 0 : 右, deg 90: 下, deg 180: 左, deg -90:上
    ///// </summary>
    ///// <param name="list"></param>
    ///// <param name="origin"></param>
    ///// <returns></returns>
    //private static PointD getLabelPosition(IEnumerable<PointD> list, PointD origin, double deg)
    //{
    //    var residual = double.PositiveInfinity;
    //    var result = new PointD(float.NaN, float.NaN);
    //    foreach (var p in list)
    //    {
    //        var dev = Math.Abs((deg / 180) * Math.PI - Math.Atan2(p.Y - origin.Y, p.X - origin.X));
    //        if (residual > dev)
    //        {
    //            residual = dev;
    //            result = p;
    //        }
    //    }
    //    return result;
    //}

    /// <summary>
    /// 座標変換 画面(Screen)上の点(pixel)を検出器(Detector)上の座標 (mm, Foot原点)に変換
    /// </summary>
    /// <param name="x"></param>
    /// <param name="y"></param>
    /// <returns></returns>
    private PointD convertScreenToDetector(in int x, in int y)
    {
        var pt = scalablePictureBox.ConvertToSrcPt(new Point(x, y));
        return new PointD(
              (pt.X - FormProperty.FootPosition.X) * IP.PixSizeX + (pt.Y - FormProperty.FootPosition.Y) * IP.PixSizeY * Math.Tan(IP.ksi),
              (pt.Y - FormProperty.FootPosition.Y) * IP.PixSizeY);
    }

    /// <summary>
    /// 座標変換 画面(Screen)上の点(pixel) を 実空間座標(mm, ３次元座標)に変換
    /// </summary>
    /// <param name="x"></param>
    /// <param name="y"></param>
    /// <returns></returns>
    private Vector3DBase convertScreenToReal(in int x, in int y)
    {
        var p = convertScreenToDetector(x, y);//まずフィルム上の位置を取得
        return convertDetectorToReal(p.X, p.Y);//実空間の座標に変換
    }

    /// <summary>
    /// 座標変換 
    /// 検出器(Detector)上の点(Foot中心, mm単位) を 実空間座標(mm単位, ３次元座標)に変換
    /// </summary>
    /// <param name="x"></param>
    /// <param name="y"></param>
    /// <returns></returns>
    private Vector3DBase convertDetectorToReal(in double x, in double y) => FormProperty.DetectorRotation * new Vector3DBase(x, y, FormProperty.CameraLength2);
    #region 座標変換の計算式
    // (CosPhi, SinPhi, 0) の周りに Tau回転する行列は、
    //   Cos2Phi * (1 - CosTau) + CosTau | CosPhi * SinPhi * (1 - CosTau)  |  SinPhi * SinTau
    //   CosPhi * SinPhi * (1 - CosTau)  | Sin2Phi * (1 - CosTau) + CosTau | -CosPhi * SinTau
    //  -SinPhi * SinTau                 | cosPhi  * sinTau                |  CosTau  
    //この行列を(x,y,CameraLength2)に作用させればよい
    #endregion

    /// <summary>
    /// 逆空間座標を検出器座標に変換。逆空間座標のy,zの符号を反転することに注意
    /// </summary>
    /// <param name="g"></param>
    /// <returns></returns>
    private PointD convertReciprocalToDetector(Vector3DBase g)
    {
        var v = FormProperty.DetectorRotationInv * new Vector3DBase(g.X, -g.Y, 1 / FormProperty.WaveLength - g.Z);
        var coeff = FormProperty.CameraLength2 / v.Z;
        return new PointD(v.X * coeff, v.Y * coeff);
    }
    #endregion

    //画像読み込み後にサムネイルを描く関数
    private void DrawThumnail()
    {
        //全体像モードのときは
        //if (thumbnailmode) // 261130Cl 変更前
        if (thumbnailmode || IsUnrolledShown) // 261130Cl 変更: 切り開き画像には直射の中心が無いので、全体を表示する
            scalablePictureBoxThumbnail.Zoom = 0f;

        //中心位置拡大のとき
        else
        {
            scalablePictureBoxThumbnail.Zoom = 12f;
            scalablePictureBoxThumbnail.Center = new PointD(FormProperty.numericBoxDirectSpotPositionX.Value, FormProperty.numericBoxDirectSpotPositionY.Value);
        }

        //var bmp = pseudoBitmap.GetImage(scalablePictureBoxThumbnail.Center, scalablePictureBoxThumbnail.Zoom, scalablePictureBoxThumbnail.pictureBox.ClientSize);
        // 261124Cl 変更 (所見 11): GetImage は PseudoBitmap 内部のキャッシュ destBmp を返し、別の大きさで呼ばれると Dispose する (主画面とサムネイルで共有)。
        //   表示・保存に使う前に Clone して呼び出し側で所有する (キャッシュは Dispose しない)。旧: キャッシュをそのまま pictureBox に渡していた
        //var bmp = (Bitmap)pseudoBitmap.GetImage(scalablePictureBoxThumbnail.Center, scalablePictureBoxThumbnail.Zoom, scalablePictureBoxThumbnail.pictureBox.ClientSize)?.Clone(); // 261125Cl 変更前
        // 261125Cl 変更: Crystallography 48caf95 の PseudoBitmap.RenderInto で、この画面が所有する Bitmap (thumbViewBitmap) に描く。
        //   大きさか画素形式が変わったときだけ作り直し、描画のたびの全画素 Clone をやめる。描画中はロックされるので、表示中なら先に外す
        var viewSize = scalablePictureBoxThumbnail.pictureBox.ClientSize;
        if (scalablePictureBoxThumbnail.Center.IsNaN || viewSize.Width <= 0 || viewSize.Height <= 0) return;
        #region 261205Cl 変更前: 表示中の Bitmap を外して (Image = null) から描いていた (主画面の Draw と同じく、描いている間の WM_PAINT で一瞬白く光る)
        //if (thumbViewBitmap == null || thumbViewBitmap.Width != viewSize.Width || thumbViewBitmap.Height != viewSize.Height || thumbViewBitmap.PixelFormat != pseudoBitmap.ImagePixelFormat)
        //{
        //    var next = new Bitmap(viewSize.Width, viewSize.Height, pseudoBitmap.ImagePixelFormat); // 先に確保する (失敗しても前の Bitmap は生きたまま)
        //    if (ReferenceEquals(scalablePictureBoxThumbnail.pictureBox.Image, thumbViewBitmap)) scalablePictureBoxThumbnail.pictureBox.Image = null;
        //    var previous = thumbViewBitmap;
        //    thumbViewBitmap = next;
        //    previous?.Dispose();
        //}
        //else if (ReferenceEquals(scalablePictureBoxThumbnail.pictureBox.Image, thumbViewBitmap))
        //    scalablePictureBoxThumbnail.pictureBox.Image = null;
        //if (!pseudoBitmap.RenderInto(PseudoBitmap.GetDrawingArea(scalablePictureBoxThumbnail.Center, scalablePictureBoxThumbnail.Zoom, viewSize), thumbViewBitmap)) return;
        //var bmp = thumbViewBitmap;
        #endregion
        // 261205Cl 変更: 表示していない控えに描く。表示中の絵は、下で差し替えるまでそのまま
        var bmp = renderIntoBackBuffer(scalablePictureBoxThumbnail.pictureBox, ref thumbViewBitmap, ref thumbViewBitmapBack, PseudoBitmap.GetDrawingArea(scalablePictureBoxThumbnail.Center, scalablePictureBoxThumbnail.Zoom, viewSize), viewSize);
        if (bmp == null) return;
        using var g = Graphics.FromImage(bmp); //260712Cl using化
        g.SmoothingMode = SmoothingMode.AntiAlias;
        //if (thumbnailmode) // 261130Cl 変更前
        if (thumbnailmode || IsUnrolledShown)
        {
            //サムネイル中に黄色い枠を表示
            //260712Cl 旧: var pen = new Pen(Brushes.Yellow); (毎フレーム生成・未Dispose)
            var rect = scalablePictureBoxThumbnail.ConvertToClientRect(scalablePictureBox.ConvertToSrcRect(scalablePictureBox.pictureBox.ClientRectangle)).ToRectangleF();
            g.DrawRectangle(Pens.Yellow, rect.X, rect.Y, rect.Width, rect.Height);
        }
        else
        {
            try
            {
                var pt = scalablePictureBoxThumbnail.ConvertToClientPt(new PointD(FormProperty.numericBoxDirectSpotPositionX.Value, FormProperty.numericBoxDirectSpotPositionY.Value)).ToPointF();
                //260712Cl 旧: var pen = new Pen(Brushes.Fuchsia); (毎フレーム生成・未Dispose)
                g.DrawLine(Pens.Fuchsia, new PointF(pt.X + 4, pt.Y + 3), new PointF(pt.X - 4, pt.Y - 4));
                g.DrawLine(Pens.Fuchsia, new PointF(pt.X - 4, pt.Y + 3), new PointF(pt.X + 4, pt.Y - 4));
            }
            catch { }
        }

        var oldImage = scalablePictureBoxThumbnail.pictureBox.Image; //260712Cl 旧 Bitmap を明示解放
        scalablePictureBoxThumbnail.pictureBox.Image = bmp;
        //if (!ReferenceEquals(oldImage, bmp)) oldImage?.Dispose(); //GetImage のキャッシュ再利用でも同一インスタンスは破棄しない // 261205Cl 変更前
        // 261205Cl 変更: 前に表示していた Bitmap は次の描画の控えになるので破棄しない (自前の 2 枚以外のときだけ破棄する)。表示した方を表示中、前の方を控えにする
        if (oldImage != null && !ReferenceEquals(oldImage, thumbViewBitmap) && !ReferenceEquals(oldImage, thumbViewBitmapBack)) oldImage.Dispose();
        (thumbViewBitmap, thumbViewBitmapBack) = (thumbViewBitmapBack, thumbViewBitmap); // bmp は控え (thumbViewBitmapBack) だった
    }

    #endregion

    #region マウスイベント
    //マウスボタンダウン

    private bool scalablePictureBoxThumbnail_MouseDown2(object sender, MouseEventArgs e, PointD pt)
    {

        if (IsUnrolledShown) // 261130Cl 追加: 切り開き画像の全体表示でクリックした位置を、主画面の中心にする
        {
            scalablePictureBox.Center = pt;
            Draw();
        }
        else if (thumbnailmode)//サムネイルモードでクリックしたとき
        {
            //クリックされた位置を中心にする。
            scalablePictureBoxThumbnail.Center = pt;
            Draw();
        }
        else if (e.Clicks == 2 || e.Button == MouseButtons.Middle)//中心拡大モードでダブルクリックされたとき
        {
            //クリックされた位置を中心にする。
            FormProperty.DirectSpotPosition = new PointD(pt.X, pt.Y);
            TableCenterPt = new Point((int)(pt.X + 0.5), (int)(pt.Y + 0.5));
            //if (FormIntTable != null)
            //    FormIntTable.SetData((int)(pt.X + 0.5), (int)(pt.Y + 0.5));
            //さらに真ん中ボタンクリックであればFindCenterもする　
            if (e.Button == MouseButtons.Middle)
                toolStripSplitButtonFindCenter_ButtonClick(this, EventArgs.Empty);
            Draw();
        }

        return true;
    }

    readonly Stopwatch sw = new();

    public List<PointD> manualMaskPoints = [];
    public List<bool> splineTemp = [];
    Spline2nd sp;

    public void setSpline()
    {
        if (IsUnrolledShown) return; // 261130Cl 追加: FilterTemporary は元画像の座標で使う
        if (manualMaskPoints.Count > 2)
        {
            sp = new Spline2nd(manualMaskPoints);
            {
                for (double t = -0.5; t < manualMaskPoints.Count - 0.5; t += 0.001)
                {
                    PointD p = sp.GetValue(t);
                    int x = (int)(p.X + 0.5);
                    int y = (int)(p.Y + 0.5);
                    if (x >= 0 && x < SrcImgSize.Width && y >= 0 && y < SrcImgSize.Height)
                        pseudoBitmap.FilterTemporary[y * SrcImgSize.Width + x] = true;
                }
            }
            splineTemp = Convolution.BlurPixels(pseudoBitmap.FilterTemporary, SrcImgSize.Width, FormProperty.numericBoxSplineWidth.ValueInteger);
        }
        else
        {
            splineTemp.Clear();
            splineTemp.AddRange(new bool[pseudoBitmap.FilterTemporary.Count]);
        }
    }

    private bool scalablePictureBox_MouseDown2(object sender, MouseEventArgs e, PointD pt)
    {
        if (!IsImageReady) return true; ;

        if (IsUnrolledShown) return false; // 261130Cl 追加 (issue #11): 切り開き画像の座標は元画像の座標ではないので、中心設定・マスク・リング選択をしない (ズームと移動は続行)

        //マニュアルスポットモード時
        if (toolStripMenuItemMaskSpotsManual.Checked)
        {
            // PointD p = new PointD((pt.X - IP.CenterX) * IP.PixSizeX + (pt.Y - IP.CenterY) * IP.PixSizeY * Math.Tan(IP.ksi), (pt.Y - IP.CenterY) * IP.PixSizeY);
            if (FormProperty.radioButtonManualSpot.Checked)
                return true;//マウスイベント終了
            if (FormProperty.radioButtonManualCircle.Checked && manualMaskPoints.Count == 0)
            {
                manualMaskPoints.Add(pt);
                return true;//マウスイベント終了
            }
            else if (FormProperty.radioButtonManualRectangle.Checked && manualMaskPoints.Count == 0)
            {
                manualMaskPoints.Add(pt);
                return true;//マウスイベント終了
            }
            else if (FormProperty.radioButtonManualPolygon.Checked)//ポリゴンモード
            {
                if (e.Clicks == 1)//追加
                {
                    manualMaskPoints.Add(pt);
                }
                else if (e.Clicks == 2)
                {
                    //ダブルクリックした点は加えないので最後を削除
                    manualMaskPoints.RemoveAt(manualMaskPoints.Count - 1);

                    if (manualMaskPoints.Count >= 3)//三点以上の場合のみ
                    {
                        var (xMax, xMin) = ((int)(manualMaskPoints.Max(p => p.X) + 0.5), (int)(manualMaskPoints.Min(p => p.X) + 0.5));
                        var (yMax, yMin) = ((int)(manualMaskPoints.Max(p => p.Y) + 0.5), (int)(manualMaskPoints.Min(p => p.Y) + 0.5));
                        //260712Cl 行単位で並列化。InsidePolygonalArea は純粋関数、manualMaskPoints は読み取りのみ、
                        //         書き込み先 Ring.IsSpots は行ごとに互いに異なる要素なので競合なし (大きなポリゴンでの UI フリーズ解消)
                        var mask = e.Button == MouseButtons.Left;
                        int xLo = Math.Max(xMin, 0), xHi = Math.Min(xMax, SrcImgSize.Width - 1), width = SrcImgSize.Width;
                        Parallel.For(Math.Max(yMin, 0), Math.Min(yMax, SrcImgSize.Height - 1) + 1, j =>
                        {
                            for (int i = xLo; i <= xHi; i++)
                                if (Geometry.InsidePolygonalArea(manualMaskPoints, new PointD(i, j)))
                                    Ring.IsSpots[j * width + i] = mask;
                        });
                    }
                    manualMaskPoints.Clear();
                }
                Draw();
                return true;//マウスイベント終了
            }

            else if (FormProperty.radioButtonManualSpline.Checked)//スプラインモード
            {
                if (e.Clicks == 1 && e.Button == MouseButtons.Left)//追加
                {
                    //260712Cl flag+foreach 全走査を Any 化 (一致発見で打ち切り)
                    if (!manualMaskPoints.Any(p => p.X == pt.X && p.Y == pt.Y))
                        manualMaskPoints.Add(pt);
                    Draw();
                    return true;//マウスイベント終了
                }
                else if (e.Clicks == 1 && e.Button == MouseButtons.Right)//削除
                {
                    double minDistance = double.MaxValue;
                    int index = 0;

                    for (int i = 0; i < manualMaskPoints.Count; i++)
                    {
                        PointD p = scalablePictureBox.ConvertToClientPt(manualMaskPoints[i]);
                        //260712Cl Y項のコピペバグ修正 (旧: 第2項も (p.X - e.X) で X距離の二重加算になっており、Y方向に離れた点を誤削除していた)
                        var d2 = (p.X - e.X) * (p.X - e.X) + (p.Y - e.Y) * (p.Y - e.Y);
                        if (d2 < minDistance)
                        {
                            minDistance = d2;
                            index = i;
                        }
                    }
                    if (minDistance < 26)//距離が十分近かったら
                    {
                        manualMaskPoints.RemoveAt(index);
                        setSpline();
                        return true;//マウスイベント終了
                    }
                    else
                        return false;//マウスイベント続行
                }

                else if (e.Clicks == 2)
                {
                    if (e.Button == MouseButtons.Left)
                    {
                        manualMaskPoints.RemoveAt(manualMaskPoints.Count - 1);
                        setSpline();
                    }

                    if (manualMaskPoints.Count > 2)
                    {
                        for (int i = 0; i < splineTemp.Count; i++)
                            if (splineTemp[i])
                                Ring.IsSpots[i] = e.Button == MouseButtons.Left;
                    }
                    manualMaskPoints.Clear();
                    setSpline();
                    Draw();
                }
            }

        }

        else if (e.Button == MouseButtons.Left && e.Clicks == 1)
        {
            sw.Reset();
            sw.Start();
            if (FormDrawRing.Visible && FormDrawRing.R > 0)
            {//左シングルかつリング表示時
                //クリックした点の付近5pt以内にリングがあるときはリング選択モードへ
                //まず現在のマウス位置のR値を求める
                double x = (pt.X - IP.CenterX) * IP.PixSizeX + (pt.Y - IP.CenterY) * IP.PixSizeY * Math.Tan(IP.ksi);
                double y = (pt.Y - IP.CenterY) * IP.PixSizeY;
                double SinTau = Math.Sin(IP.tau), CosTau = Math.Cos(IP.tau);
                double SinPhi = Math.Sin(IP.phi), CosPhi = Math.Cos(IP.phi);
                double newX = (y * (CosPhi * SinPhi - CosPhi * CosTau * SinPhi) + x * (CosPhi * CosPhi + CosTau * SinPhi * SinPhi))
                    * IP.FilmDistance / (y * CosPhi * SinTau + IP.FilmDistance - x * SinPhi * SinTau);
                double newY = (x * (CosPhi * SinPhi - CosPhi * CosTau * SinPhi) + y * (CosPhi * CosPhi * CosTau + SinPhi * SinPhi))
                    * IP.FilmDistance / (y * CosPhi * SinTau + IP.FilmDistance - x * SinPhi * SinTau);

                double r = Math.Sqrt(newX * newX + newY * newY);
                //現在のマウス座標からｘ、ｙとも外へ5ptずつ寄せる
                pt = scalablePictureBox.ConvertToSrcPt(
                    new PointD(pt.X - IP.CenterX > 0 ? e.X + 5 : e.X - 5, pt.Y - IP.CenterY > 0 ? e.Y + 5 : e.Y - 5));
                x = (pt.X - IP.CenterX) * IP.PixSizeX + (pt.Y - IP.CenterY) * IP.PixSizeY * Math.Tan(IP.ksi);
                y = (pt.Y - IP.CenterY) * IP.PixSizeY;
                newX = (y * (CosPhi * SinPhi - CosPhi * CosTau * SinPhi) + x * (CosPhi * CosPhi + CosTau * SinPhi * SinPhi))
                    * IP.FilmDistance / (y * CosPhi * SinTau + IP.FilmDistance - x * SinPhi * SinTau);
                newY = (x * (CosPhi * SinPhi - CosPhi * CosTau * SinPhi) + y * (CosPhi * CosPhi * CosTau + SinPhi * SinPhi))
                    * IP.FilmDistance / (y * CosPhi * SinTau + IP.FilmDistance - x * SinPhi * SinTau);
                double devR = Math.Sqrt(newX * newX + newY * newY) - r;

                //もし範囲内にリングがあれば。。。
                IsRingSelectMode = Math.Abs(FormDrawRing.R - r) < devR;

                sw.Stop();
                sw.Reset();
            }
        }
        else if (toolStripButtonFixCenter.Checked == false)
            if ((e.Button == MouseButtons.Left && e.Clicks == 2) || e.Button == MouseButtons.Middle)
            {//左ダブルクリックかつリング非表示時 あるいは　中ボタンクリック時
                //PointF pt = ConvertToSrcPt(SrcRectF, ClientRect, new PointF(e.X, e.Y));

                FormProperty.DirectSpotPosition = new PointD(pt.X, pt.Y);
                int x = (int)(pt.X + 0.5);
                int y = (int)(pt.Y + 0.5);
                TableCenterPt = new Point(x, y);
                //if (FormIntTable != null)
                //    FormIntTable.SetData(x, y);

                if (e.Button == MouseButtons.Middle)
                    toolStripSplitButtonFindCenter_ButtonClick(this, EventArgs.Empty);
                Draw();

                sw.Stop();
                sw.Reset();
            }

        return false;


    }

    //マウス移動時
    private bool scalablePictureBox_MouseMove2(object sender, MouseEventArgs e, PointD pt)
    {
        if (!IsImageReady) return false;

        //マウス位置のピクセル情報　ここから
        int X = (int)(pt.X + 0.5);
        int Y = (int)(pt.Y + 0.5);

        #region 261130Cl 追加 (issue #11): 切り開き画像の表示中は、横 = 2θ、縦 = χ として座標を表示する
        if (IsUnrolledShown)
        {
            if (pt.X >= -0.5 && X < pseudoBitmap.Width && pt.Y >= -0.5 && Y < pseudoBitmap.Height)
            {
                //列 X の中心は Start + X * Step、行 Y の中心は Y * 360° / ChiDivision (Ring.GetUnrolledImageArray のビンの取り方)
                var twoTheta = unrolled.Start + pt.X * unrolled.Step;
                var chiUnrolled = 2 * Math.PI * pt.Y / unrolled.ChiDivision;
                if (chiUnrolled < 0) chiUnrolled += 2 * Math.PI;
                //実座標は、χ の設定を「右が 0、時計回り」の角度に戻して求める。2θ が 90° 以上では平面上の位置が無い
                var azimuth = (unrolled.Rotation == Ring.Rotation.Clockwise ? chiUnrolled : -chiUnrolled) + Ring.ChiOrigin(unrolled.Direction);
                var radius = IP.FilmDistance * Math.Tan(twoTheta);
                //var hasPosition = twoTheta < Math.PI / 2; // 261130Cl 変更前
                var hasPosition = twoTheta >= 0 && twoTheta < Math.PI / 2; // 261130Cl 変更: Start = 0 のとき、列 0 の左半分は 2θ < 0 になる

                labelMousePointPixel.Text = $"{X,5},{Y,5}";
                labelMousePointReal.Text = hasPosition ? $"{radius * Math.Cos(azimuth),7:f3}, {radius * Math.Sin(azimuth),7:f3}" : "---";
                labelMousePointIntensity.Text = pseudoBitmap.SrcValuesGray[X + Y * pseudoBitmap.Width].ToString("0.###");
                labelMousePointR.Text = hasPosition ? radius.ToString("f2") : "---";
                labelMousePointTheta.Text = $"{180.0 / Math.PI * twoTheta:f3}°";
                labelMousePointD.Text = twoTheta > 0 ? $"{IP.WaveLength / 2 * 10 / Math.Sin(twoTheta / 2):f3}Å" : "---";
                labelMousePointChi.Text = $"{180.0 / Math.PI * chiUnrolled:f2}°";
                labelResolution.Text = $"Mag: {scalablePictureBox.Zoom:f2}";
            }
            else // 261130Cl 追加: 画像の外では前の値を残さない
                labelMousePointPixel.Text = labelMousePointReal.Text = labelMousePointIntensity.Text = labelMousePointR.Text = labelMousePointTheta.Text = labelMousePointD.Text = labelMousePointChi.Text = "";
            return false;//マスク・リングの操作はしない (ズームと移動は続行)
        }
        #endregion

        //double r = 0, chi = 0, newX = 0, newY = 0; // 261130Cl 変更前
        double r = 0, chi = 0, newX = 0, newY = 0, mouseTheta = 0;
        try
        {
            #region 261130Cl 変更前 (平面・傾斜だけの式。球面補正と円筒が入らず、背面では 2θ と χ が折り返していた)
            ////まず現在のマウス位置のR値を求める
            //double x = (pt.X - IP.CenterX) * IP.PixSizeX + (pt.Y - IP.CenterY) * IP.PixSizeY * Math.Tan(IP.ksi);
            //double y = (pt.Y - IP.CenterY) * IP.PixSizeY;
            //double SinTau = Math.Sin(IP.tau), CosTau = Math.Cos(IP.tau);
            //double SinPhi = Math.Sin(IP.phi), CosPhi = Math.Cos(IP.phi);
            //newX = (y * (CosPhi * SinPhi - CosPhi * CosTau * SinPhi) + x * (CosPhi * CosPhi + CosTau * SinPhi * SinPhi))
            //    * IP.FilmDistance / (y * CosPhi * SinTau + IP.FilmDistance - x * SinPhi * SinTau);
            //newY = (x * (CosPhi * SinPhi - CosPhi * CosTau * SinPhi) + y * (CosPhi * CosPhi * CosTau + SinPhi * SinPhi))
            //    * IP.FilmDistance / (y * CosPhi * SinTau + IP.FilmDistance - x * SinPhi * SinTau);

            //r = Math.Sqrt(newX * newX + newY * newY);
            //chi = Math.Atan2(newY, newX);
            #endregion
            // 261130Cl 変更 (issue #11): 積分と同じ写像 (傾斜・球面補正・円筒) で散乱方向を求める
            var (realX, realY, realZ) = Ring.ConvertCoordinateFromDetectorToRealSpace(pt.X, pt.Y, IP); // 条件を渡し、Ring の静的な状態 (精密化が別の条件で使っていることがある) には触れない
            mouseTheta = Math.Atan2(Math.Sqrt(realX * realX + realY * realY), realZ);
            //R と mm 座標は、光軸に垂直な距離 FilmDistance の面への投影。背面 (2θ ≧ 90°) には無い
            (newX, newY) = realZ > 0 ? (realX / realZ * IP.FilmDistance, realY / realZ * IP.FilmDistance) : (double.NaN, double.NaN);
            r = Math.Sqrt(newX * newX + newY * newY);
            chi = Ring.AzimuthToChi(Math.Atan2(realY, realX));
            if (chi > Math.PI) chi -= 2 * Math.PI;
            #region chi角の設定 261130Cl 変更前 (Ring.AzimuthToChi にまとめた)
            //if (FormProperty.radioButtonChiClockwise.Checked)
            //{
            //    if (FormProperty.radioButtonChiBottom.Checked)
            //        chi -= Math.PI / 2;
            //    else if (FormProperty.radioButtonChiLeft.Checked)
            //        chi -= Math.PI;
            //    else if (FormProperty.radioButtonChiTop.Checked)
            //        chi -= Math.PI * 1.5;
            //}
            //else
            //{
            //    chi = -chi;
            //    if (FormProperty.radioButtonChiBottom.Checked)
            //        chi -= Math.PI * 1.5;
            //    else if (FormProperty.radioButtonChiLeft.Checked)
            //        chi -= Math.PI;
            //    else if (FormProperty.radioButtonChiTop.Checked)
            //        chi -= Math.PI / 2;
            //}
            //if (chi < -Math.PI)
            //    chi += 2 * Math.PI;
            //if (chi > Math.PI)
            //    chi -= 2 * Math.PI;
            #endregion
        }
        catch { r = 0; }

        # region 画面にマウス座標を表示
        //260712Cl 範囲判定を正確化 (旧: 線形インデックスのみ検査で、X>=幅 のとき次行のピクセルを誤表示していた)
        if (Ring.Intensity != null && X >= 0 && X < SrcImgSize.Width && Y >= 0 && Y < SrcImgSize.Height)
        {
            labelMousePointPixel.Text = $"{X,5},{Y,5}";
            //labelMousePointReal.Text = $"{newX,7:f3}, {newY,7:f3}"; // 261130Cl 変更前
            labelMousePointReal.Text = double.IsNaN(r) ? "---" : $"{newX,7:f3}, {newY,7:f3}";
            labelMousePointIntensity.Text = Ring.Intensity[X + Y * SrcImgSize.Width].ToString();
            //labelMousePointR.Text = r.ToString("f2"); // 261130Cl 変更前
            //var theta = Math.Atan2(r, IP.FilmDistance);
            labelMousePointR.Text = double.IsNaN(r) ? "---" : r.ToString("f2");
            var theta = mouseTheta;
            labelMousePointTheta.Text = $"{180.0 / Math.PI * theta:f3}°";
            labelMousePointD.Text = $"{IP.WaveLength / 2 * 10 / Math.Sin(theta / 2):f3}Å";
            labelMousePointChi.Text = $"{180.0 / Math.PI * chi:f2}°";
            if (pseudoBitmap != null)
                labelResolution.Text = $"Mag: {scalablePictureBox.Zoom:f2}";
        }
        #endregion

        if (IsRingSelectMode)
        {
            if (!double.IsNaN(r)) // 261130Cl 追加: 背面には R が無い
            FormDrawRing.SetR(r);
            return true;//マウス左ボタンによる平行移動をキャンセル
        }
        //スポット選択モードのとき
        else if (FormProperty.checkBoxManualMaskMode.Checked)
        {
            if (FormProperty.radioButtonManualCircle.Checked && manualMaskPoints.Count == 1)//サークルモードの時
            {
                double radius = (manualMaskPoints[0] - pt).Length;
                for (int j = Math.Max((int)Math.Round(manualMaskPoints[0].Y - radius), 0); j <= Math.Min((int)Math.Round(manualMaskPoints[0].Y + radius), SrcImgSize.Height - 1); j++)
                    for (int i = Math.Max((int)Math.Round(manualMaskPoints[0].X - radius), 0); i <= Math.Min((int)Math.Round(manualMaskPoints[0].X + radius), SrcImgSize.Width - 1); i++)
                        if ((i - manualMaskPoints[0].X) * (i - manualMaskPoints[0].X) + (j - manualMaskPoints[0].Y) * (j - manualMaskPoints[0].Y) <= radius * radius)
                            pseudoBitmap.FilterTemporary[j * SrcImgSize.Width + i] = true;
            }
            else if (FormProperty.radioButtonManualRectangle.Checked && manualMaskPoints.Count == 1)//矩形モードの時
            {
                for (int j = Math.Max(0, (int)(Math.Min(manualMaskPoints[0].Y, pt.Y) + 0.5)); j <= Math.Min(SrcImgSize.Height - 1, (int)(Math.Max(manualMaskPoints[0].Y, pt.Y) + 0.5)); j++)
                    for (int i = Math.Max(0, (int)(Math.Min(manualMaskPoints[0].X, pt.X) + 0.5)); i <= Math.Min(SrcImgSize.Width - 1, (int)(Math.Max(manualMaskPoints[0].X, pt.X) + 0.5)); i++)
                        pseudoBitmap.FilterTemporary[j * SrcImgSize.Width + i] = true;
            }
            else if (FormProperty.radioButtonManualPolygon.Checked && manualMaskPoints.Count >= 2)//ポリゴンモードの時
            {
                var pts = new List<PointD>(manualMaskPoints) { pt };
                var (xMax, xMin) = ((int)(pts.Max(p => p.X) + 0.5), (int)(pts.Min(p => p.X) + 0.5));
                var (yMax, yMin) = ((int)(pts.Max(p => p.Y) + 0.5), (int)(pts.Min(p => p.Y) + 0.5));

                for (int j = Math.Max(yMin, 0); j <= Math.Min(yMax, SrcImgSize.Height - 1); j++)
                    for (int i = Math.Max(xMin, 0); i <= Math.Min(xMax, SrcImgSize.Width - 1); i++)
                        if (Geometry.InsidePolygonalArea(pts, new PointD(i, j)))
                            pseudoBitmap.FilterTemporary[j * SrcImgSize.Width + i] = true;
            }
            else if (FormProperty.radioButtonManualSpline.Checked)//スプラインモードの時
            {
                if (splineTemp.Count == pseudoBitmap.FilterTemporary.Count)
                {
                    pseudoBitmap.FilterTemporary.Clear();
                    pseudoBitmap.FilterTemporary.AddRange([.. splineTemp]);
                    Draw();

                }
                return false;//イベント続行
            }
            else if (FormProperty.radioButtonManualSpot.Checked)//スポットモードの時
            {
                for (int j = Math.Max((int)Math.Round(pt.Y - SpotsSize), 0); j <= Math.Min((int)Math.Round(pt.Y + SpotsSize), SrcImgSize.Height - 1); j++)
                    for (int i = Math.Max((int)Math.Round(pt.X - SpotsSize), 0); i <= Math.Min((int)Math.Round(pt.X + SpotsSize), SrcImgSize.Width - 1); i++)
                        if (!FormProperty.radioButtonCircle.Checked || (i - pt.X) * (i - pt.X) + (j - pt.Y) * (j - pt.Y) <= SpotsSize * SpotsSize)
                            if (e.Button == MouseButtons.Left || e.Button == MouseButtons.Right)
                                Ring.IsSpots[j * SrcImgSize.Width + i] = e.Button == MouseButtons.Left;
                            else if (e.Button == MouseButtons.None)
                                pseudoBitmap.FilterTemporary[j * SrcImgSize.Width + i] = true;
            }

            Draw();
            return true;
        }
        return false;
    }


    //マウスボタンアップ
    private bool scalablePictureBox_MouseUp2(object sender, MouseEventArgs e, PointD pt)
    {
        if (!IsImageReady) return true;
        if (IsRingSelectMode)
            IsRingSelectMode = false;

        #region お蔵入り
        //一秒以上左クリック長押し
        /*    if (e.Button == MouseButtons.Left && sw.ElapsedMilliseconds > 1000 && !FormProperty.checkBoxManualMaskMode.Checked)
            {
                SetIntegralProperty();
                int pixel = (int)FormProperty.numericUpDownFindCenterSearchRange.Value;
                double[,] tempIntensity = new double[pixel * 2 + 1, pixel * 2 + 1];
                int i, j;
                for (i = 0; i < pixel * 2 + 1; i++)
                    for (j = 0; j < pixel * 2 + 1; j++)
                        tempIntensity[i, j] = Ring.Intensity[((int)(pt.Y - pixel) + j) * IP.SrcWidth + (int)((pt.X - pixel) + i)];
                PointD offset = FittingPeak.FitPeakAsPseudoVoigtByMarcal2D(tempIntensity);

                if (double.IsInfinity(offset.X)) return false;
                selectedSpot = new PointD(offset.X + (int)(pt.X - pixel), offset.Y + (int)(pt.Y - pixel));

                double x = (selectedSpot.X - IP.CenterX) * IP.PixSizeX + (selectedSpot.Y - IP.CenterY) * IP.PixSizeY * Math.Tan(IP.ksi);
                double y = (selectedSpot.Y - IP.CenterY) * IP.PixSizeY;
                double SinTau = Math.Sin(IP.tau), CosTau = Math.Cos(IP.tau);
                double SinPhi = Math.Sin(IP.phi), CosPhi = Math.Cos(IP.phi);
                double newX = (y * (CosPhi * SinPhi - CosPhi * CosTau * SinPhi) + x * (CosPhi * CosPhi + CosTau * SinPhi * SinPhi))
                    * IP.FilmDistance / (y * CosPhi * SinTau + IP.FilmDistance - x * SinPhi * SinTau);
                double newY = (x * (CosPhi * SinPhi - CosPhi * CosTau * SinPhi) + y * (CosPhi * CosPhi * CosTau + SinPhi * SinPhi))
                    * IP.FilmDistance / (y * CosPhi * SinTau + IP.FilmDistance - x * SinPhi * SinTau);

                double r = Math.Sqrt(newX * newX + newY * newY);
                string rStr = "R: " + r.ToString("f3") + "mm";
                double chi = Math.Atan2(newY, newX);
                double theta = Math.Atan2(r, IP.FilmDistance);
                string thetaStr = "2θ: " + (theta / Math.PI * 180.0).ToString("f3") + "°";
                string dStr = "d:" + (IP.WaveLength / 2 * 10 / Math.Sin(theta / 2)).ToString("f3") + "Å";
                string chiStr = "chi: " + (180.0 / Math.PI * chi).ToString("f3") + "°";
                Draw();
                MessageBox.Show("Image　Coord. X: " + selectedSpot.X.ToString("f3") + ", Y: " + selectedSpot.Y.ToString("f3") +
                    "\r\nReal Coord. X: " + newX.ToString("f3") + "mm, Y: " + newY.ToString("f3") + "mm" +
                    "\r\n" + rStr + "\r\n" + thetaStr + "\r\n" + dStr + "\r\n" + chiStr);
                selectedSpot = null;
                Draw();
                sw.Stop();
                sw.Reset();
                return true;
            }

            else */

        #endregion

        if (FormProperty.checkBoxManualMaskMode.Checked)//マスクモード時
        {
            if (IsUnrolledShown) return false; // 261130Cl 追加 (issue #11): 切り開き画像の座標で元画像のマスクを書き換えない

            if (FormProperty.radioButtonManualCircle.Checked)//サークルモードの時
            {
                if (manualMaskPoints.Count == 1)
                {
                    double r = (manualMaskPoints[0] - pt).Length;

                    for (int j = Math.Max((int)Math.Round(manualMaskPoints[0].Y - r), 0); j <= Math.Min((int)Math.Round(manualMaskPoints[0].Y + r), SrcImgSize.Height - 1); j++)
                        for (int i = Math.Max((int)Math.Round(manualMaskPoints[0].X - r), 0); i <= Math.Min((int)Math.Round(manualMaskPoints[0].X + r), SrcImgSize.Width - 1); i++)
                            if ((i - manualMaskPoints[0].X) * (i - manualMaskPoints[0].X) + (j - manualMaskPoints[0].Y) * (j - manualMaskPoints[0].Y) <= r * r)
                                Ring.IsSpots[j * SrcImgSize.Width + i] = e.Button == MouseButtons.Left;

                }
                manualMaskPoints.Clear();
                Draw();
            }
            else if (FormProperty.radioButtonManualRectangle.Checked)//矩形モードの時
            {
                if (manualMaskPoints.Count == 1)
                {
                    for (int j = Math.Max(0, (int)(Math.Min(manualMaskPoints[0].Y, pt.Y) + 0.5)); j <= Math.Min(SrcImgSize.Height - 1, (int)(Math.Max(manualMaskPoints[0].Y, pt.Y) + 0.5)); j++)
                        for (int i = Math.Max(0, (int)(Math.Min(manualMaskPoints[0].X, pt.X) + 0.5)); i <= Math.Min(SrcImgSize.Width - 1, (int)(Math.Max(manualMaskPoints[0].X, pt.X) + 0.5)); i++)
                            Ring.IsSpots[j * SrcImgSize.Width + i] = e.Button == MouseButtons.Left;
                }
                manualMaskPoints.Clear();
                Draw();
            }
            else if (FormProperty.radioButtonManualSpot.Checked)
            {
                for (int j = Math.Max((int)Math.Round(pt.Y - SpotsSize), 0); j <= Math.Min((int)Math.Round(pt.Y + SpotsSize), SrcImgSize.Height - 1); j++)
                    for (int i = Math.Max((int)Math.Round(pt.X - SpotsSize), 0); i <= Math.Min((int)Math.Round(pt.X + SpotsSize), SrcImgSize.Width - 1); i++)
                        if (!FormProperty.radioButtonCircle.Checked || (i - pt.X) * (i - pt.X) + (j - pt.Y) * (j - pt.Y) <= SpotsSize * SpotsSize)
                            Ring.IsSpots[j * SrcImgSize.Width + i] = e.Button == MouseButtons.Left;
                Draw();
                return false;
            }

        }
        else if (scalablePictureBox.ShowAreaRectangle)//AreaRectangle情報表示の場合
        {
            var rect = scalablePictureBox.AreaRectangle;
            decimal oldX1 = numericUpDownSelectedAreaX1.Value, oldY1 = numericUpDownSelectedAreaY1.Value, oldX2 = numericUpDownSelectedAreaX2.Value, oldY2 = numericUpDownSelectedAreaY2.Value;
            skipSelectedAreaChangedEvent = true;
            numericUpDownSelectedAreaX1.Value = (int)(rect.X + 1);
            numericUpDownSelectedAreaY1.Value = (int)(rect.Y + 1);
            numericUpDownSelectedAreaX2.Value = (int)(rect.X + rect.Width);
            numericUpDownSelectedAreaY2.Value = (int)(rect.Y + rect.Height);
            skipSelectedAreaChangedEvent = false;
            if (oldX1 != numericUpDownSelectedAreaX1.Value || oldY1 != numericUpDownSelectedAreaY1.Value || oldX2 != numericUpDownSelectedAreaX2.Value || oldY2 != numericUpDownSelectedAreaY2.Value)
            {
                numericUpDownSelectedArea_ValueChanged(sender, e);
                tabControl1.SelectedIndex = 2;
            }
        }

        return false;

    }

    //マウスホイール
    private bool scalablePictureBox_MouseWheel2(object sender, MouseEventArgs e, PointD pt)
    {
        //if (FormProperty.checkBoxManualMaskMode.Checked && FormProperty.radioButtonManualSpot.Checked) // 261130Cl 変更前
        if (FormProperty.checkBoxManualMaskMode.Checked && FormProperty.radioButtonManualSpot.Checked && !IsUnrolledShown) // 261130Cl 変更: 切り開き画像の表示中はマスク操作をしないので、ズームに使う
        {
            if (e.Delta > 0)
                FormProperty.numericUpDownManualSpotSize.Value = Math.Min(FormProperty.numericUpDownManualSpotSize.Maximum, FormProperty.numericUpDownManualSpotSize.Value + 1);
            else
                FormProperty.numericUpDownManualSpotSize.Value = Math.Max(FormProperty.numericUpDownManualSpotSize.Minimum, FormProperty.numericUpDownManualSpotSize.Value - 1);

            scalablePictureBox_MouseMove2(sender, e, pt);
            return true;
        }
        return false;
    }

    #endregion

    #region リサイズ イベント
    public void FormMain_Resize(object sender, EventArgs e) => Draw();

    // 261106Ch: Designer partial の既存ハンドラーを移動 (WFO3001)。実装・イベント接続は変更しない。
    // 261111Cl コメントアウト: どこからも接続されていない (Designer が接続しているのは小文字始まりの splitContainer1_SplitterMoved)。呼ばれると例外を投げるだけの残骸
    //private void SplitContainer1_SplitterMoved(object sender, SplitterEventArgs e)
    //{
    //    throw new NotImplementedException();
    //}

    private void splitContainer1_SplitterMoved(object sender, SplitterEventArgs e) => FormMain_Resize(this, EventArgs.Empty);
    #endregion

    #region 輝度調節関係
    public bool SkipMax = false;
    public bool SkipMin = false;
    /// <summary>261130Cl 追加: 輝度スライダーの値を、表示中の画像の強度に換算する係数。Gandolfi の切り開き画像だけは検出器の面積 (mm²) あたりの強度なので、画素あたりの強度との比を掛ける</summary>
    private double displayIntensityScale => IsUnrolledShown && IP.Camera == IntegralProperty.CameraEnum.Gandolfi ? 1 / (IP.PixSizeX * IP.PixSizeY) : 1;

    //NumetricUpDownpseudBitmap.MaxValue変更時
    private bool trackBarAdvancedMaxInt_ValueChanged(object sender, double value)
    {
        if (SkipMax) return true;
        SkipMax = true;

        //pseudoBitmap.MaxValue = trackBarAdvancedMaxInt.Value; // 261130Cl 変更前
        pseudoBitmap.MaxValue = trackBarAdvancedMaxInt.Value * displayIntensityScale;

        if (pseudoBitmap.MaxValue <= pseudoBitmap.MinValue)
            trackBarAdvancedMinInt.Value = trackBarAdvancedMaxInt.Value - 1;

        if (graphControlFrequency.VerticalLines is { Length: 2 }) //260712Cl プロパティパターン化
        {
            graphControlFrequency.VerticalLines = [new PointD(trackBarAdvancedMinInt.Value, double.NaN), new PointD(trackBarAdvancedMaxInt.Value, double.NaN)];
            graphControlFrequency.Draw();
            graphControlFrequency.Refresh();
        }

        Draw();
        SkipMax = false;
        return true;
    }

    private bool trackBarAdvancedMinInt_ValueChanged(object sender, double value)
    {
        if (SkipMin) return true;
        SkipMin = true;
        //pseudoBitmap.MinValue = trackBarAdvancedMinInt.Value; // 261130Cl 変更前
        pseudoBitmap.MinValue = trackBarAdvancedMinInt.Value * displayIntensityScale;

        if (pseudoBitmap.MaxValue <= pseudoBitmap.MinValue)
            trackBarAdvancedMaxInt.Value = trackBarAdvancedMinInt.Value + 1;

        if (graphControlFrequency.VerticalLines is { Length: 2 }) //260712Cl プロパティパターン化
        {
            graphControlFrequency.VerticalLines = [new PointD(trackBarAdvancedMinInt.Value, double.NaN), new PointD(trackBarAdvancedMaxInt.Value, double.NaN)];
            graphControlFrequency.Draw();
            graphControlFrequency.Refresh();
        }

        Draw();
        SkipMin = false;
        return true;
    }

    //AutoAdjustボタンクリック時
    public void buttonAutoLevel_Click(object sender, System.EventArgs e)
    {
        if (variance != 0)
        {
            pseudoBitmap.MaxValue = (trackBarAdvancedMaxInt.Value = Math.Min(sumOfIntensity / Ring.Intensity.Length + 2 * variance, trackBarAdvancedMaxInt.Maximum)) * displayIntensityScale; // 261130Cl 変更: displayIntensityScale を掛ける
            pseudoBitmap.MinValue = (trackBarAdvancedMinInt.Value = Math.Max(sumOfIntensity / Ring.Intensity.Length - 2 * variance, trackBarAdvancedMinInt.Minimum)) * displayIntensityScale;
            Draw();
        }

    }
    //Resetボタンクリック時
    private void buttonReset_Click(object sender, System.EventArgs e)
    {
        if (!IsImageReady) return;
        trackBarAdvancedMaxInt.Maximum = 65535;
        trackBarAdvancedMinInt.Maximum = 65534;
        trackBarAdvancedMaxInt.Value = 65535;
        trackBarAdvancedMinInt.Value = 0;
        //pseudoBitmap.MaxValue = 65535; // 261130Cl 変更前
        pseudoBitmap.MaxValue = 65535 * displayIntensityScale;
        pseudoBitmap.MinValue = 0;
        Draw();
    }
    #endregion

    #region ドラッグドロップ
    private void FormMain_DragEnter(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
            e.Effect = DragDropEffects.Copy; //ドラッグされたデータ形式を調べ、ファイルのときはコピーとする
        else

            e.Effect = DragDropEffects.None;//ファイル以外は受け付けない
    }

    private void FormMain_DragDrop(object sender, DragEventArgs e)
    {
        //コントロール内にドロップされたとき実行される
        //ドロップされたすべてのファイル名を取得する
        string[] fileName = (string[])e.Data.GetData(DataFormats.FileDrop, false);
        //ListBoxに追加する
        if (fileName.Length == 1)
        {
            string ext = Path.GetExtension(fileName[0]).TrimStart('.'); //260712Cl 配列割り当て回避
            if (ImageIO.IsReadable(ext))
                ReadImage(fileName[0]);
            else if (fileName[0].EndsWith("prm"))
                ReadParameter(fileName[0], (e.KeyState & 8) != 8);//8はCTRLキーを表す
            else if (fileName[0].EndsWith("mas"))
                ReadMask(fileName[0]);
            else if (Directory.Exists(fileName[0]))
            {
                var files = Directory.GetFiles(fileName[0]);
                if (files != null && files.Length > 0)
                {
                    ext = Path.GetExtension(files[0]).TrimStart('.'); //260712Cl 配列割り当て回避
                    if (ImageIO.IsReadable(ext))
                        ReadImage(files[0]);
                    initialImageDirectory = Path.GetDirectoryName(files[0]);
                }
            }
        }

    }
    #endregion

    #region File メニュー イメージの読み書き

    public int filterIndex;
    public string initialImageDirectory = "";

    /// <summary>
    /// Read Image ボタン
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    //private void readImageToolStripMenuItem_Click(object sender, EventArgs e) // 261217Cl 変更前 (中身は OpenImageDialog へ移した)
    //{
    //    var dlg = new OpenFileDialog { Filter = ImageIO.FilterString + "|All files(*.*)|*.*", FilterIndex = filterIndex };
    //
    //    if (initialImageDirectory != "")
    //        dlg.InitialDirectory = initialImageDirectory;
    //
    //    if (dlg.ShowDialog() == DialogResult.OK)
    //    {
    //        ReadImage(dlg.FileName);
    //        filterIndex = dlg.FilterIndex;
    //        initialImageDirectory = Path.GetDirectoryName(dlg.FileName);
    //    }
    //}
    private void readImageToolStripMenuItem_Click(object sender, EventArgs e) => OpenImageDialog(); // 261217Cl 変更 (N2-131)

    //260712Cl 削除: ラムダ Invoke 化に伴い不要 (旧: delegate void ReadImageCallBack(string fileName, bool? flag = null);)
    /// <summary>
    /// 画像を読み込む
    /// </summary>
    /// <param name="fn"></param>
    /// <param name="flag"></param>
    //public void ReadImage(string fn, bool? flag = null) // 261217Cl 変更前
    /// <returns>261217Cl 追加 (N2-118): 読めたら true。ファイルが無い・読めないときは false (前の画像のまま)</returns>
    public bool ReadImage(string fn, bool? flag = null)
    {
        //260712Cl SkipDrawing 設定より前にファイル有無を判定 (旧: SkipDrawing=true の後だったため、
        //         不存在 return で SkipDrawing が true のまま残り以降の Draw() が全て無効化されていた)
        //if (fn != "ClipBoard.ipa" && !File.Exists(fn)) return;  // ファイルの有無をチェック // 261217Cl 変更前
        if (fn != "ClipBoard.ipa" && !File.Exists(fn)) return false;  // ファイルの有無をチェック // 261217Cl 変更 (N2-118)

        //SkipDrawing = true;// 261112Cl 変更前: InvokeRequired の判定より前だったため、監視スレッドから UI のプロパティを書いていた (下の Invoke の後へ移動)

        //改行文字が含まれている場合は、それを削除
        fn = fn.TrimEnd('\n');
        fn = fn.TrimEnd('\r');

        if (InvokeRequired)//別スレッド(ファイル更新監視スレッド)から呼び出されたとき
        {
            //260712Cl カスタムデリゲート ReadImageCallBack + object[] ボックス化をラムダ Invoke に近代化
            //Invoke(() => ReadImage(fn, flag)); // 261217Cl 変更前 (2 行)
            //return;
            return Invoke(() => ReadImage(fn, flag)); // 261217Cl 変更 (N2-118): 成否を呼び出し元へ返す
        }
        SkipDrawing = true;// 261112Cl 変更: UI スレッドに移ってから設定する

        //直前に読み込まれている画像が存在するかどうか
        var lastImageExist = scalablePictureBox.PseudoBitmap.Height != 0;

        //ファイルを読み込む前に直前のイメージタイプの情報を保存
        FormProperty.SaveParameterForEachImageType(Ring.ImageType);
        // 261124Cl 追加 (C19): 読込に失敗したとき前の画像で作業を続けられるよう、読込前の状態を退避する
        var justBeforeIsImageReady = IsImageReady;
        var justBeforeSequenceEnabled = toolStripButtonImageSequence.Enabled;
        var justBeforeSequenceChecked = toolStripButtonImageSequence.Checked;
        IsImageReady = false;
        toolStripButtonImageSequence.Enabled = false;
        toolStripButtonImageSequence.Checked = false;

        //直前のマスク情報を保存
        var justBeforeImageSize = Ring.SrcImgSize;
        var justBeforeImageSizeOriginal = Ring.SrcImgSizeOriginal; // 261124Cl 追加: 反転・回転前の寸法 (読込直後の新画像と同じ向きで比べるため)
        var justBeforeMask = Ring.IsSpots.ToArray();

        //直前の描画範囲を保存
        //var justBeforeZoomAndCenter = scalablePictureBox.ZoomAndCenter; // 261130Cl 変更前
        var justBeforeZoomAndCenter = IsUnrolledShown && sourceView != null ? sourceView.Value : scalablePictureBox.ZoomAndCenter; // 261130Cl 変更: 切り開き画像の表示範囲を元画像に引き継がない

        //直前の最小・最大強度を保存
        var justBeforeMin = trackBarAdvancedMinInt.Value;
        var justBeforeMax = trackBarAdvancedMaxInt.Value;


        //if (!ImageIO.ReadImage(fn, flag)) // 261217Cl 変更前
        // 261217Cl 変更 (N2-128): 読み込みの例外 (壊れたファイルなど) も失敗として扱い、下で描画・状態を戻す (以前は SkipDrawing などが戻らないまま例外が抜けた)。
        //   ImageIO.ReadImage は例外のときも Ring の状態を読込前へ戻してから投げる
        string readError = null;
        bool read;
        try { read = ImageIO.ReadImage(fn, flag); }
        catch (Exception ex) { read = false; readError = ex.Message; }
        if (!read)
        {
            SkipDrawing = false; //260712Cl 読込失敗時も描画を再開できるよう復帰 (旧: SkipDrawing が true のまま残っていた)
            // 261124Cl 追加 (C19): 共有側 (Crystallography 620d8f2) は失敗時に Ring (連番データなど) を読込前へ戻すので、
            //   アプリ側で変えた IsImageReady と連番ボタンも読込前の値へ戻す (旧: false / 無効のまま残り、積分などが動かなかった)
            IsImageReady = justBeforeIsImageReady;
            toolStripButtonImageSequence.Enabled = justBeforeSequenceEnabled;
            toolStripButtonImageSequence.Checked = justBeforeSequenceChecked;
            toolStripStatusLabel.Text = Crystallography.Localization.Loc(en: "Failed to read the image: ", ja: "画像を読めなかった: ") + fn + (readError == null ? "" : $" ({readError})"); // 261217Cl 追加 (N2-118): 前の画像のままであることを知らせる
            //return; // 261217Cl 変更前
            return false; // 261217Cl 変更 (N2-118)
        }

        string ext = Path.GetExtension(fn).TrimStart('.').ToLower(); //260712Cl TrimStart(char[])→TrimStart(char) で配列割り当て回避
        if (ext == "ipa")
        {
            FormProperty.waveLengthControl.Property = Ring.IP.WaveProperty;
            FormProperty.CameraLength1 = Ring.IP.FilmDistance;
            FormProperty.numericBoxPixelSizeX.Value = Ring.IP.PixSizeX;
            FormProperty.numericBoxPixelSizeY.Value = Ring.IP.PixSizeY;
            FormProperty.DirectSpotPosition = new PointD(Ring.IP.CenterX, Ring.IP.CenterY);
            FormProperty.numericBoxTiltPhi.Value = FormProperty.numericBoxTiltTau.Value = FormProperty.numericBoxPixelKsi.Value = 0;
        }
        else if (ext == "h5")
        {
            FormProperty.numericBoxPixelSizeX.Value = Ring.IP.PixSizeX;
            FormProperty.numericBoxPixelSizeY.Value = Ring.IP.PixSizeY;
            if (Ring.IP.SrcWidth == 1024 && Ring.IP.SrcHeight == 1024)
                toolStripButtonFixCenter.Checked = true;
        }

        SrcImgSize = Ring.SrcImgSize;

        initializeFilter();
        setScale();
        FormProperty.checkBoxThreshold_CheckedChanged(this, EventArgs.Empty);
        IsImageReady = true;
        //IntegralArea_Changed(this, EventArgs.Empty);


        Ring.CalcFreq();
        SetFrequencyProfile();//強度頻度グラフを作成
        graphControlProfile.Profile = new Profile();//プロファイルは初期化

        // var (min, max) = Ring.Intensity.MinMax(); // 261111Cl 変更前
        var (min, max) = Ring.Intensity.MinMaxIgnoreNaN(); // 261111Cl 変更: NaN を除いた最小・最大 (作者判断。SimdLinq を外したため)
        trackBarAdvancedMaxInt.Maximum = trackBarAdvancedMinInt.Maximum = max;
        trackBarAdvancedMinInt.Minimum = trackBarAdvancedMaxInt.Minimum = min;

        //bool IslastImageSameSize = lastImageExist && Ring.IsSpots.Length == justBeforeMask.Length;
        // 261124Cl 変更: 総画素数だけでなく幅・高さも比べる (100×200 と 200×100 では同じ添字が別の座標を指す)。
        //   読込直後の Ring.SrcImgSize は反転・回転前なので、直前の画像も反転・回転前の寸法 (SrcImgSizeOriginal) で比べる
        bool IslastImageSameSize = lastImageExist && Ring.IsSpots.Length == justBeforeMask.Length && Ring.SrcImgSizeOriginal == justBeforeImageSizeOriginal;

        //直前に画像が読み込まれていた場合、マスク、描画強度、描画範囲の引継ぎ
        if (IslastImageSameSize)
        {
            //マスクの引継ぎ処理
            if (FormProperty.radioButtonTakeoverMask.Checked)
                Array.Copy(justBeforeMask, Ring.IsSpots, Ring.IsSpots.Length); //260712Cl 比較付きループを一括コピー化 (IslastImageSameSize で長さ一致は保証済み)
            else if (FormProperty.radioButtonTakeOverMaskfile.Checked && justBeforeMaskFile != "")
                ReadMask(justBeforeMaskFile);

            //描画範囲の引継ぎ
            if (FormProperty.MaintainImageRange)
                scalablePictureBox.ZoomAndCenter = justBeforeZoomAndCenter;

            //描画強度の引継ぎ
            trackBarAdvancedMinInt.Value = FormProperty.MaintainImageContrast ? justBeforeMin : min;
            trackBarAdvancedMaxInt.Value = FormProperty.MaintainImageContrast ? justBeforeMax : max;
        }
        else
        {
            trackBarAdvancedMinInt.Value = min;
            trackBarAdvancedMaxInt.Value = max;
        }

        graphControlFrequency.VerticalLines = [new(trackBarAdvancedMinInt.Value, double.NaN), new PointD(trackBarAdvancedMaxInt.Value, double.NaN)];


        string oldFilePath = FilePath;
        FilePath = fn[..(fn.LastIndexOf('\\') + 1)];

        if (FormProperty.ImageName_FileName)
            FileName = fn[(fn.LastIndexOf('\\') + 1)..];
        else if (FormProperty.ImageName_FullPath)
            FileName = fn;
        else
        {
            var tmp = FilePath[..^1];
            FileName = tmp[(tmp.LastIndexOf('\\') + 1)..] + fn[(fn.LastIndexOf('\\'))..];
        }

        SetText(FileName);

        //SetInformation(); // 261111Cl コメントアウト: ここでは反転・背景・偏光の補正前 (上の CalcFreq/SetFrequencyProfile の値) を表示していた → 補正の後 (下の SkipDrawing = false の直前) へ移動

        //SP8-BL43LXUのような32bit signed tiffの場合は、負の値をマスク
        // if (ext.StartsWith("tif") && Ring.Intensity.Min() <= 0) // 261111Cl 変更前
        if (ext.StartsWith("tif") && Ring.Intensity.MinMaxIgnoreNaN().Min <= 0) // 261111Cl 変更: NaN を除いた最小 (作者判断。標準の Min は NaN を返し、負の画素のマスクが効かなくなるため)
        {
            for (int i = 0; i < Ring.Intensity.Length; i++)
                if (Ring.Intensity[i] < 0)
                    Ring.IsSpots[i] = true;
        }

        //SequentialImageを読み込んだ時の処理
        if (Ring.SequentialImageIntensities != null)
        {
            if (Ring.SequentialImageIntensities.Count >= 2)
            {
                SequentialImageMode = true;
                toolStripButtonImageSequence.Checked = true;
            }
            FormSequentialImage.MaximumNumber = Ring.SequentialImageIntensities.Count;

            if (Ring.SequentialImageIntensities.Count >= 2)
                FormSequentialImage.SelectedIndex = 0;

            trackBarAdvancedMaxInt.Maximum = Ring.SequentialImageIntensities.Max(i => i.Max());
            trackBarAdvancedMinInt.Maximum = trackBarAdvancedMaxInt.Maximum - 1;

        }
        bool renewEnergy = true;//hdfファイルのように、エネルギーが埋め込まれているファイルへの対応
        if (Ring.SequentialImageIntensities != null
            && Ring.SequentialImageEnergy != null
            && Ring.SequentialImageIntensities.Count == Ring.SequentialImageEnergy.Count)
            renewEnergy = false;

        //偏光補正、FlipRotation, Background補正は、SetParameterFromImageTypeで実行される
        if (Ring.ImageType != Ring.ImageTypeEnum.IPAImage)
            FormProperty.SetParameterFromImageType(Ring.ImageType, IslastImageSameSize && !FormProperty.MaintainImageRange, renewEnergy);

        //DigitalMicrographのファイルに関しては、ファイル情報のパラメータと現在のパラメータのずれが大きすぎる場合、ファイル情報のパラメータをセットする
        if (ext.StartsWith("dm"))
        {
            FormProperty.waveLengthControl.WaveSource = WaveSource.Electron;

            var acc = Ring.DigitalMicrographProperty.AccVoltage;
            var size = Ring.DigitalMicrographProperty.PixelSizeInMicron / 1000;
            var scale = Ring.DigitalMicrographProperty.PixelScale;

            if (Math.Abs(FormProperty.waveLengthControl.Energy * 1000 - acc) / acc > 0.2)
                FormProperty.waveLengthControl.Energy = acc / 1000;

            if (Math.Abs((FormProperty.numericBoxPixelSizeX.Value - size) / size) > 0.2)
            {
                FormProperty.numericBoxPixelSizeX.Value = size;
                FormProperty.numericBoxPixelSizeY.Value = size;
                FormProperty.numericBoxPixelKsi.Value = 0;
            }
            double length = size / Math.Tan(2 * FormProperty.waveLengthControl.WaveLength * scale / 2);
            if (Math.Abs((FormProperty.CameraLength1 - length) / length) > 0.2)
                FormProperty.CameraLength1 = length;
        }

        // 261111Cl 追加 (上から移動): 情報欄の最大・合計強度とダイナミックレンジを、反転・背景・偏光の補正後の値で表示する。
        //   補正は SetParameterFromImageType → FlipRotate_Pollalization_Background で行われ、その中の CalcFreq + SetFrequencyProfile が
        //   maxIntensity / sumOfIntensity を更新する (CalcFreq の呼び出し回数は変えない)。補正が走らない場合 (ipa など) は上の CalcFreq の値のまま
        SetInformation();

        SkipDrawing = false;
        Draw();
        EnsureUnrolledViewIsCurrent(); // 261130Cl 追加 (issue #11): 切り開きのボタンが押されていれば、新しい画像を切り開いて表示する
        SetStasticalInformation();

        if (FormAutoProc.checkBoxAutoAfterLoad.Checked)
            FormAutoProc.ExecuteAutoProcedure();
        return true; // 261217Cl 追加 (N2-118)
    }

    public void SetInformation()
    {
        // var (min, max) = Ring.Intensity.MinMax(); // 261111Cl 変更前
        var (min, max) = Ring.Intensity.MinMaxIgnoreNaN(); // 261111Cl 変更: NaN を除いた最小・最大 (作者判断。SimdLinq を外したため)
        textBoxInformation.Text =
            $"File name:\r\n {FileName}\r\n" + //260712Cl typo修正 (Fine→File)
            $"Size:\r\n {SrcImgSize.Width}*{SrcImgSize.Height}\r\n" +
            $"Dynamic range:\r\n {min} - {max:#,#}\r\n" +
            $"Max Intensity:\r\n {maxIntensity:#,#}\r\n" +
            $"Sum Intensity:\r\n {sumOfIntensity:#,#}\r\n" +
            $"Ave. Intensity:\r\n {sumOfIntensity / Ring.Intensity.Length:#,#.####}\r\n\r\n" +
            $"{Ring.Comments}";

        //if (Ring.SequentialImagePulsePower != null && Ring.SequentialImagePulsePower.Count == Ring.SequentialImageIntensities.Count)//イメージごとにエネルギーが設定されているとき
        //{
        //    if (Ring.SequentialImageIntensities.Count == 1)
        //        textBoxInformation.Text += $"\r\nPulse Power: {Ring.SequentialImagePulsePower[0]}";
        //    else if (FormSequentialImage.SelectedIndex > -1)
        //        textBoxInformation.Text += $"\r\nPulse Power: {Ring.SequentialImagePulsePower[FormSequentialImage.SelectedIndex]}";
        //}
        // 261124Cl 変更 (所見 8): Crystallography 620d8f2 から PulsePower はフレーム番号と添字が揃い、欠けたフレームは NaN になった。
        //   Count と添字を確かめてから読み、NaN は "n/a" と出す
        var pulsePower = Ring.SequentialImagePulsePower;
        if (pulsePower != null && Ring.SequentialImageIntensities != null && pulsePower.Count == Ring.SequentialImageIntensities.Count)
        {
            var idx = Ring.SequentialImageIntensities.Count == 1 ? 0 : FormSequentialImage.SelectedIndex;
            if (idx > -1 && idx < pulsePower.Count)
                textBoxInformation.Text += $"\r\nPulse Power: {(double.IsNaN(pulsePower[idx]) ? "n/a" : pulsePower[idx])}";
        }
    }

    //public void initializeFilter()
    /// <summary>261125Cl 追加: 今の Ring.Intensity からマスク配列 (画素数が変わったときは作り直し) と表示用の PseudoBitmap を作り直し、
    ///   主画面とサムネイルに設定する</summary>
    /// <param name="clearMasks">261124Cl 追加: false なら、画素数が同じとき手動マスク (IsSpots) としきい値マスク (IsThresholdOver/Under) を消さずに残す。
    ///   画像を読み替えずに表示だけを作り直す場合 (展開表示から通常表示へ戻るとき) に使う</param>
    public void initializeFilter(bool clearMasks = true) // 261124Cl 変更: clearMasks を追加
    {
        // 261130Cl 追加 (issue #11): ここで元画像の表示に戻るので、切り開きの表示範囲を覚えておく。ボタンが押されたままなら、あとで作り直す
        if (IsUnrolledShown)
            (unrolledView, unrolledViewSize) = (scalablePictureBox.ZoomAndCenter, new Size(pseudoBitmap.Width, pseudoBitmap.Height));
        unrolled = default;
        RequestUnroll();

        //260712Cl Enumerable.Repeat 経由の生成・逐次代入を Array.Fill/Array.Clear (ベクトル化 memset) 化
        if (Ring.IsValid.Length != Ring.Intensity.Length)
        {
            Ring.IsValid = new bool[Ring.Intensity.Length];
            Array.Fill(Ring.IsValid, true);
            Ring.IsOutsideOfIntegralRegion = new bool[Ring.Intensity.Length];
            Ring.IsSpots = new bool[Ring.Intensity.Length];
            Ring.IsThresholdOver = new bool[Ring.Intensity.Length];
            Ring.IsThresholdUnder = new bool[Ring.Intensity.Length];
            Ring.IsOutsideOfIntegralProperty = new bool[Ring.Intensity.Length];
        }
        else
        {
            Array.Fill(Ring.IsValid, true);
            Array.Clear(Ring.IsOutsideOfIntegralRegion);
            Array.Clear(Ring.IsOutsideOfIntegralProperty);
            //Array.Clear(Ring.IsSpots);
            //Array.Clear(Ring.IsThresholdOver);
            //Array.Clear(Ring.IsThresholdUnder);
            if (clearMasks) // 261124Cl 変更: 表示の作り直しだけのときは、ユーザーのマスクとしきい値マスクを残す
            {
                Array.Clear(Ring.IsSpots);
                Array.Clear(Ring.IsThresholdOver);
                Array.Clear(Ring.IsThresholdUnder);
            }
        }
        // 261204Cl 追加: 積分領域の配列を空 (全画素が領域の中) にしたので、積分の核が画素を切る扇形も外して、表示と積分をそろえる
        //   (次に IntegralArea_Changed → SetInsideArea が呼ばれると、その時の扇形がまた設定される)
        Ring.RegionSector = default;
        pseudoBitmap = new PseudoBitmap(Ring.Intensity.ToArray(), SrcImgSize.Width)
        {
            Filter1 = [.. Ring.IsThresholdOver],
            Filter2 = [.. Ring.IsThresholdUnder],
            Filter3 = [.. Ring.IsSpots],
            Filter4 = [.. Ring.IsOutsideOfIntegralRegion],
            Filter5 = [.. Ring.IsOutsideOfIntegralProperty]
        };
        pseudoBitmap.FilterTemporary.AddRange(new bool[SrcImgSize.Width * SrcImgSize.Height]);
        pseudoBitmap.MaxValue = trackBarAdvancedMaxInt.Value;
        pseudoBitmap.MinValue = trackBarAdvancedMinInt.Value;
        // 261125Cl 変更: pictureBox.Image には Draw/DrawThumnail が Clone した自前の Bitmap が入っている。PseudoBitmap の setter は
        //   それを null にするだけで Dispose しないので、差し替え前に退避し、外れたものを Dispose する (同じインスタンスなら 1 回だけ)
        var oldMain = scalablePictureBox.pictureBox.Image;
        var oldThumb = scalablePictureBoxThumbnail.pictureBox.Image;
        scalablePictureBox.PseudoBitmap = pseudoBitmap;
        scalablePictureBoxThumbnail.PseudoBitmap = pseudoBitmap;
        //if (oldMain != null && !ReferenceEquals(oldMain, scalablePictureBox.pictureBox.Image) && !ReferenceEquals(oldMain, scalablePictureBoxThumbnail.pictureBox.Image))
        //    oldMain.Dispose();
        //if (oldThumb != null && !ReferenceEquals(oldThumb, oldMain) && !ReferenceEquals(oldThumb, scalablePictureBox.pictureBox.Image) && !ReferenceEquals(oldThumb, scalablePictureBoxThumbnail.pictureBox.Image))
        //    oldThumb.Dispose();
        // 261125Cl 変更: 画面ごとの描画先 (mainViewBitmap / thumbViewBitmap) は使い回すので Dispose しない。それ以外 (旧版の Clone など) だけを解放する
        if (oldMain != null && !ReferenceEquals(oldMain, mainViewBitmap) && !ReferenceEquals(oldMain, thumbViewBitmap) && !ReferenceEquals(oldMain, scalablePictureBox.pictureBox.Image) && !ReferenceEquals(oldMain, scalablePictureBoxThumbnail.pictureBox.Image))
            oldMain.Dispose();
        if (oldThumb != null && !ReferenceEquals(oldThumb, oldMain) && !ReferenceEquals(oldThumb, mainViewBitmap) && !ReferenceEquals(oldThumb, thumbViewBitmap) && !ReferenceEquals(oldThumb, scalablePictureBox.pictureBox.Image) && !ReferenceEquals(oldThumb, scalablePictureBoxThumbnail.pictureBox.Image))
            oldThumb.Dispose();
        setScale();
    }

    public static void SetBytePosition(string str, ref BinaryReader br, int count)
    {
        br.Close();
        br = new BinaryReader(new FileStream(str, FileMode.Open, FileAccess.Read));
        br.BaseStream.Seek(count, SeekOrigin.Begin); //260712Cl 位置合わせの捨て読み (旧: br.ReadBytes(count)) を Seek 化し捨て配列を回避
    }

    //画像を保存する

    //Tiff形式
    private void tiffToolStripMenuItem_Click(object sender, EventArgs e)
    {
        if (SrcImgSize.Width == 0) return;
        saveImageAsTiff();
    }

    // 261125Cl 追加: 連番画像の 1 フレームを保存用に補正する (連番 TIFF 保存と連番 CSV 保存で共用)。
    //   表示経路 (FlipRotate_Pollalization_Background) と同じく、Background は変換前の座標で引いてから反転・回転し、
    //   FlipAndRotate には入力 (変換前) の行幅 Ring.SrcImgSizeOriginal.Width を渡す。偏光の式の番号は χ 基準方向から決める (左右=0, 上下=1)
    private double[] correctFrame(double[] raw)
    {
        var frame = raw;
        if (Ring.Background != null && Ring.Background.Length == frame.Length)
            frame = Ring.SubtractBackground(frame, Ring.Background, FormProperty.numericBoxBackgroundCoeff.Value);
        frame = Ring.FlipAndRotate(frame, Ring.SrcImgSizeOriginal.Width,
            flipVerticallyToolStripMenuItem.Checked,
            flipHorizontallyToolStripMenuItem.Checked,
            toolStripComboBoxRotate.SelectedIndex);

        //偏光補正
        if (FormProperty != null && FormProperty.checkBoxCorrectPolarization.Checked)
            frame = Ring.CorrectPolarization(FormProperty.radioButtonChiRight.Checked || FormProperty.radioButtonChiLeft.Checked ? 0 : 1, frame);
        return frame;
    }

    // 260414Cl Macro から呼び出すため private → public に昇格 (旧: private)
    public void saveImageAsTiff(string filename = "")
    {
        if (SrcImgSize.Width == 0) return;

        if (filename == "")
        {
            var dlg = new SaveFileDialog() { Filter = "*.tif|*.tif" };
            if (dlg.ShowDialog() == DialogResult.OK)
                filename = dlg.FileName;
            else
                return;
        }
        else if (!filename.ToLower().EndsWith(".tif"))
            filename += ".tif";

        if (!PrepareImageForSaving()) return; // 261130Cl 追加 (issue #11)

        //通常 Imageのとき
        //if (!toolStripButtonUnroll.Checked) // 261130Cl 変更前
        if (!IsUnrolledShown) // 261130Cl 変更: ボタンではなく、表示中の画像で判定する
        {
            //複数画像モードの時
            if (Ring.SequentialImageIntensities != null && Ring.SequentialImageIntensities.Count > 1)
            {
                var d = new double[Ring.SequentialImageIntensities.Count][];
                for (int i = 0; i < d.Length; i++)
                {
                    //d[i] = Ring.SequentialImageIntensities[i].ToArray();

                    //260712Cl FlipAndRotate/SubtractBackground/CorrectPolarization は常に新規 double[] を返す (Ring.cs) ため
                    //         戻り値をさらに [.. ] で再コピーするのは無駄。直接代入に変更。
                    //Flip and Rotate
                    //d[i] = Ring.FlipAndRotate(Ring.SequentialImageIntensities[i], Ring.IP.SrcWidth,
                    //        flipVerticallyToolStripMenuItem.Checked,
                    //        flipHorizontallyToolStripMenuItem.Checked,
                    //        toolStripComboBoxRotate.SelectedIndex);

                    //Background
                    //if (Ring.Background != null && Ring.Background.Length == d[i].Length)
                    //    d[i] = Ring.SubtractBackground(d[i], Ring.Background, FormProperty.numericBoxBackgroundCoeff.Value);

                    // 261124Cl 変更: 表示経路 (FlipRotate_Pollalization_Background) と同じく、Background は変換前の座標で引いてから反転・回転し、
                    //               FlipAndRotate には入力 (変換前) の行幅 Ring.SrcImgSizeOriginal.Width を渡す
                    //var src = Ring.SequentialImageIntensities[i];
                    //if (Ring.Background != null && Ring.Background.Length == src.Length)
                    //    src = Ring.SubtractBackground(src, Ring.Background, FormProperty.numericBoxBackgroundCoeff.Value);
                    //d[i] = Ring.FlipAndRotate(src, Ring.SrcImgSizeOriginal.Width,
                    //        flipVerticallyToolStripMenuItem.Checked,
                    //        flipHorizontallyToolStripMenuItem.Checked,
                    //        toolStripComboBoxRotate.SelectedIndex);

                    //偏光補正
                    //if (FormProperty != null && FormProperty.checkBoxCorrectPolarization.Checked)
                    //    //d[i] = Ring.CorrectPolarization(toolStripComboBoxRotate.SelectedIndex, d[i]); // 261105Cl 変更前
                    //    d[i] = Ring.CorrectPolarization(FormProperty.radioButtonChiRight.Checked || FormProperty.radioButtonChiLeft.Checked ? 0 : 1, d[i]); // 261105Cl 変更: 偏光方向は通常経路 (FlipRotate_Pollalization_Background) と同じく χ 基準方向から決める (回転コンボの番号ではない)
                    d[i] = correctFrame(Ring.SequentialImageIntensities[i]); // 261125Cl 変更: CSV 保存と同じ 1 フレームの補正手順を correctFrame にまとめた
                }
                //if (Ring.SequentialImageEnergy != null && Ring.SequentialImageEnergy.Count == Ring.SequentialImageIntensities.Count)
                // 261124Cl 変更 (所見 8): PulsePower は Count が枚数と同じときだけ書く (旧: XrayEnergy の件数で判定し、PulsePower[i] を範囲外まで読みえた)。
                //   PulsePower はフレーム番号と添字が揃い、欠けは NaN。
                //   (261125Cl 注: 以下 2 行は Crystallography 0fdc12c より前の判断。今は下の 261124Cl「所見 8 の残り」の説明のとおり、NaN のフレームだけタグを省く)
                //   共有の Tiff.Writer は追加タグの数を全フレームで同じにする作りなので、
                //   NaN のフレームだけタグを省くことはできない → 一部でも NaN があれば PulsePower タグは書かない (誤った値を残さないため)。
                //   正規化済み (PulsePowerNormarized) のときは従来どおり全フレームに -1 を書く (正規化は全フレームに値があるときだけ行われる)
                var pulsePowerAll = Ring.SequentialImagePulsePower;
                //bool writePulsePower = pulsePowerAll != null && pulsePowerAll.Count == d.Length
                //    && (Ring.PulsePowerNormarized || pulsePowerAll.All(double.IsFinite));
                // 261124Cl 変更 (所見 8 の残り): Crystallography 0fdc12c から Tiff.Writer はフレームごとにタグを数え、値が NaN のタグはそのフレームでは書かない。
                //   よって全フレームに値が揃っていなくてもよく、NaN のフレームは IFD を NaN のまま渡せばそのフレームだけ 60002 を書かない
                //   (例 [1, NaN, 3] なら 1 枚目と 3 枚目に書く)。どのフレームにも値が無ければ従来どおりタグなしで書く
                bool writePulsePower = pulsePowerAll != null && pulsePowerAll.Count == d.Length
                    && (Ring.PulsePowerNormarized || pulsePowerAll.Any(double.IsFinite));
                if (writePulsePower)
                {//各画像にパルス強度があるとき
                    //260712Cl 削除: ifdEnergy/ifdName は Writer への受け渡しが恒久的にコメントアウトされており構築が無駄
                    //var ifdEnergy = new List<Tiff.IFD>();
                    //var ifdName = new List<Tiff.IFD>();
                    //var ifdPulsePower = new List<Tiff.IFD>(Ring.SequentialImageEnergy.Count);
                    //for (int i = 0; i < Ring.SequentialImageEnergy.Count; i++)
                    var ifdPulsePower = new List<Tiff.IFD>(d.Length); // 261124Cl 変更: ループの上限を Energy.Count に頼らず、書くフレーム数にする
                    for (int i = 0; i < d.Length; i++)
                    {
                        //ifdEnergy.Add(new Tiff.IFD(60000, typeof(float), [Ring.SequentialImageEnergy[i]]));
                        //ifdName.Add(new Tiff.IFD(60001, typeof(string), [Ring.SequentialImageNames[i]]));
                        if (Ring.PulsePowerNormarized)
                            ifdPulsePower.Add(new Tiff.IFD(60002, typeof(float), [-1.0]));
                        else
                            ifdPulsePower.Add(new Tiff.IFD(60002, typeof(float), [Ring.SequentialImagePulsePower[i]]));
                    }
                    Tiff.Writer(filename, d, 0, Ring.SrcImgSize.Width, [/*ifdEnergy.ToArray(), ifdName.ToArray(), */[.. ifdPulsePower]]);
                }
                //else//h5ファイルではないとき // 261125Cl 変更前
                else//PulsePower が無いとき (どのフレームにも値が無い・枚数と件数が合わない) はタグなしで書く // 261125Cl 変更: コメントを実際の条件に合わせた
                    Tiff.Writer(filename, d, 0, Ring.SrcImgSize.Width);
            }
            //単一画像モードの時
            else
                //Tiff.Writer(filename, [[.. Ring.Intensity]], 0, Ring.SrcImgSize.Width);
                Tiff.Writer(filename, [Ring.Intensity], 0, Ring.SrcImgSize.Width); // 261111Cl 変更: 画像全体のコピーをやめる (Tiff.Writer は srcData を読むだけで書き換えない)
        }
        //Unrolled Imageのとき
        else
            Tiff.Writer(filename, [pseudoBitmap.SrcValuesGray], 3, pseudoBitmap.Width);
    }

    private void pngToolStripMenuItem_Click(object sender, EventArgs e)
    {
        if (SrcImgSize.Width == 0) return;
        saveImageAsPng();
    }

    // 260414Cl Macro から呼び出すため private → public に昇格 (旧: private)
    public void saveImageAsPng(string filename = "")
    {
        if (SrcImgSize.Width == 0) return;
        if (filename == "")
        {
            var dlg = new SaveFileDialog { Filter = "*.png|*.png" };
            if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                filename = dlg.FileName;
            else
                return;
        }
        else if (!filename.ToLower().EndsWith(".png"))
            filename += ".png";

        if (!PrepareImageForSaving()) return; // 261130Cl 追加 (issue #11)

        //var bmp = pseudoBitmap.GetImage(new RectangleD(new Point(0, 0), new Size(scalablePictureBox.PseudoBitmap.Width, scalablePictureBox.PseudoBitmap.Height))
        //    , new Size(scalablePictureBox.PseudoBitmap.Width, scalablePictureBox.PseudoBitmap.Height));
        // 261124Cl 変更 (所見 11): GetImage は PseudoBitmap 内部のキャッシュ destBmp を返し、別の大きさで呼ばれると Dispose する (主画面とサムネイルで共有)。
        //   表示・保存に使う前に Clone して呼び出し側で所有する (キャッシュは Dispose しない)。旧: キャッシュをそのまま pictureBox に渡していた
        //   この後の bmp.Dispose() は自分の複製だけを破棄する (旧: キャッシュそのものを破棄し、次の GetImage が破棄済み Bitmap を使いえた)
        //var bmp = (Bitmap)pseudoBitmap.GetImage(new RectangleD(new Point(0, 0), new Size(scalablePictureBox.PseudoBitmap.Width, scalablePictureBox.PseudoBitmap.Height))
        //    , new Size(scalablePictureBox.PseudoBitmap.Width, scalablePictureBox.PseudoBitmap.Height))?.Clone(); // 261125Cl 変更前
        //var bmp = (Bitmap)pseudoBitmap.GetImage()?.Clone(); // 261125Cl 変更: 引数なしの GetImage() は同じ全体範囲 (0, 0, Width, Height) を等倍で返す
        var bmp = pseudoBitmap.CreateImage(new RectangleD(0, 0, pseudoBitmap.Width, pseudoBitmap.Height), new Size(pseudoBitmap.Width, pseudoBitmap.Height)); // 261125Cl 変更: 呼び出し側が所有する画像を直接作る (Crystallography 48caf95)。全体範囲を等倍で
        if (bmp == null) return;

        try // 261125Cl 変更: 目盛の描画や保存で例外が出ても、Clone した bmp (目盛付きなら bmpWithAxis) を必ず Dispose する
        {
            //if (toolStripButtonUnroll.Checked) //UnrolledImageの目盛を付ける // 261130Cl 変更前
            if (IsUnrolledShown) //UnrolledImageの目盛を付ける // 261130Cl 変更: 表示中の画像で判定する (ボタンが Checked のまま別の画像を読むと、元画像に目盛りが付いていた)
            {
                var bmpWithAxis = new Bitmap(bmp.Width + 40, bmp.Height + 40);
                try // 261125Cl 変更: bmp へ代入する前に例外が出たら bmpWithAxis もここで Dispose する
                {
                    //var upper = (double)FormProperty.numericUpDownUnrolledImageXend.Value; // 261130Cl 変更前
                    //var lower = (double)FormProperty.numericUpDownUnrolledImageXstart.Value;
                    var upper = Math.Round(unrolled.End / Math.PI * 180, 4); // 261130Cl 変更: 画像を作ったときの範囲を使う (Round は rad との往復の丸め誤差を消す。入力は小数 4 桁まで)
                    var lower = Math.Round(unrolled.Start / Math.PI * 180, 4);

                    //ここより角度目盛りの描画
                    //260712Cl 共通式 Math.Pow(10, Log10-1) をくくり出し if-else 連鎖を switch 式化 (数値は旧コードと同一)
                    //var pow = Math.Pow(10, (int)Math.Log10(upper - lower) - 1); // 261130Cl 変更前 (3 行)
                    //var d = (upper - lower) / Math.Pow(10, (int)Math.Log10(upper - lower));
                    //float gradiation = (float)(pow * (d switch { < 1.6 => 1, < 3.2 => 2, < 8.0 => 5, _ => 10 }));
                    float gradiation = 1; // 261130Cl 変更: 範囲が 1 列 (Start = End) のときは Log10(0) になるので分ける
                    if (upper > lower)
                    {
                        var pow = Math.Pow(10, (int)Math.Log10(upper - lower) - 1);
                        var d = (upper - lower) / Math.Pow(10, (int)Math.Log10(upper - lower));
                        gradiation = (float)(pow * (d switch { < 1.6 => 1, < 3.2 => 2, < 8.0 => 5, _ => 10 }));
                    }

                    //260712Cl Graphics/Pen/Font を using 化 (旧: 未Dispose で保存ごとに GDI リーク)。Font も string オーバーロードで FontFamily リーク回避
                    using (var g = Graphics.FromImage(bmpWithAxis))
                    using (var pen = new Pen(Color.LightBlue, 1))
                    using (var strFont = new Font("tahoma", 8))
                    {
                        g.SmoothingMode = SmoothingMode.HighQuality;
                        g.Clear(Color.White);
                        //for (int i = (int)(lower / gradiation) + 1; i <= upper / gradiation; i++) // 261130Cl 変更前 (6 行)
                        //{
                        //    g.DrawLine(pen, 40 + bmp.Width * (i * gradiation - lower) / (upper - lower), bmp.Height, 40 + bmp.Width * (i * gradiation - lower) / (upper - lower), bmp.Height + 5);
                        //    g.DrawString(Math.Round(i * gradiation, 5).ToString("#,#.###############"), strFont, Brushes.LightBlue,
                        //       new PointF(40 + bmp.Width * (float)(i * gradiation - lower) / (float)(upper - lower), bmp.Height + 5));
                        //}
                        if (upper == lower) // 261130Cl 追加: 1 列だけのときは、その 2θ を 1 回だけ書く
                            g.DrawString(lower.ToString(), strFont, Brushes.LightBlue, new PointF(40, bmp.Height + 5));
                        // 261130Cl 変更 (issue #11): 列 k の中心は Start + k * Step なので、目盛りはその列の位置に付ける (以前は画像の幅を範囲で割っていて、最大 1 列ずれた)。
                        //   範囲が 1 列 (Start = End) のときは目盛りの間隔が決まらないので付けない
                        for (int i = (int)Math.Ceiling(lower / gradiation - 1e-6); upper > lower && i <= upper / gradiation + 1e-6; i++)
                        {
                            var x = (float)(40 + (i * (double)gradiation - lower) / (unrolled.Step / Math.PI * 180));
                            g.DrawLine(pen, x, bmp.Height, x, bmp.Height + 5);
                            g.DrawString(Math.Round(i * (double)gradiation, 5).ToString(), strFont, Brushes.LightBlue, new PointF(x, bmp.Height + 5));
                        }

                        for (int i = 0; i <= 360; i += 30)
                        {
                            //g.DrawLine(pen, 35, ((360 - i) / 360.0) * bmp.Height, 40, ((360 - i) / 360.0) * bmp.Height); // 261130Cl 変更前
                            //g.DrawString(i.ToString("#,#.###############"), strFont, Brushes.LightBlue, new PointF(0, (float)((360 - i) / 360.0) * bmp.Height));
                            // 261130Cl 変更 (issue #11): 切り開き画像の χ は上から下へ 0°→360°。目盛りが上下逆だった。0 は書式 "#,#" では空になるので ToString() にする
                            g.DrawLine(pen, 35, i / 360f * bmp.Height, 40, i / 360f * bmp.Height);
                            g.DrawString(i.ToString(), strFont, Brushes.LightBlue, new PointF(0, i / 360f * bmp.Height));
                        }

                        g.DrawImage(bmp, new Point(40, 0));
                    }
                }
                catch
                {
                    bmpWithAxis.Dispose();
                    throw;
                }
                bmp.Dispose(); //260712Cl 元の GetImage 結果を解放してから差し替え
                bmp = bmpWithAxis;
            }

            bmp.Save(filename, ImageFormat.Png);
            //bmp.Dispose(); //260712Cl 保存後に解放 // 261125Cl 変更前 (下の finally へ移した)
        }
        finally
        {
            bmp.Dispose(); // 261125Cl 変更: 保存後・例外時とも解放 (目盛付きのときは差し替え後の bmpWithAxis)
        }
    }

    private void csvToolStripMenuItem_Click(object sender, EventArgs e)
    {
        if (SrcImgSize.Width == 0) return;
        saveImageAsCSV();
    }

    public void saveImageAsCSV(string filename = "")
    {
        if (filename == "")
        {
            var dlg = new SaveFileDialog { Filter = "*.csv|*.csv" };
            if (dlg.ShowDialog() == DialogResult.OK)
                filename = dlg.FileName;
            else
                return;
        }
        else if (!filename.ToLower().EndsWith(".csv"))
            filename += ".csv";

        if (!PrepareImageForSaving()) return; // 261130Cl 追加 (issue #11): ファイルを開く前に最新にする

        try
        {
            using (StreamWriter writer = new StreamWriter(filename, false, Encoding.UTF8))
            {
                // 通常 Imageのとき
                //if (!toolStripButtonUnroll.Checked) // 261130Cl 変更前
                if (!IsUnrolledShown) // 261130Cl 変更: ボタンではなく、表示中の画像で判定する
                {
                    // 複数画像モードの時
                    if (Ring.SequentialImageIntensities != null && Ring.SequentialImageIntensities.Count > 1)
                    {
                        //var d = new double[Ring.SequentialImageIntensities.Count][];
                        //for (int i = 0; i < d.Length; i++)
                        // 261124Cl 変更: 書き終えたフレームの配列を保持し続けないよう、ジャグ配列 d をやめてループ内のローカル frame にする (出力順・演算は同一)
                        for (int i = 0; i < Ring.SequentialImageIntensities.Count; i++)
                        {
                            //260712Cl 未使用ローカル intensity を削除。FlipAndRotate 等は新規 double[] を返すため [.. ] 再コピーも不要。
                            // Flip and Rotate
                            //d[i] = Ring.FlipAndRotate(Ring.SequentialImageIntensities[i], Ring.IP.SrcWidth,
                            //    flipVerticallyToolStripMenuItem.Checked,
                            //    flipHorizontallyToolStripMenuItem.Checked,
                            //    toolStripComboBoxRotate.SelectedIndex);

                            // Background
                            //if (Ring.Background != null && Ring.Background.Length == d[i].Length)
                            //    d[i] = Ring.SubtractBackground(d[i], Ring.Background, FormProperty.numericBoxBackgroundCoeff.Value);

                            // 261124Cl 変更: 表示経路と同じく、Background は変換前の座標で引いてから反転・回転し、
                            //               FlipAndRotate には入力 (変換前) の行幅 Ring.SrcImgSizeOriginal.Width を渡す
                            //var frame = Ring.SequentialImageIntensities[i];
                            //if (Ring.Background != null && Ring.Background.Length == frame.Length)
                            //    frame = Ring.SubtractBackground(frame, Ring.Background, FormProperty.numericBoxBackgroundCoeff.Value);
                            //frame = Ring.FlipAndRotate(frame, Ring.SrcImgSizeOriginal.Width,
                            //    flipVerticallyToolStripMenuItem.Checked,
                            //    flipHorizontallyToolStripMenuItem.Checked,
                            //    toolStripComboBoxRotate.SelectedIndex);

                            // 偏光補正
                            //if (FormProperty != null && FormProperty.checkBoxCorrectPolarization.Checked)
                            //    //d[i] = Ring.CorrectPolarization(toolStripComboBoxRotate.SelectedIndex, d[i]); // 261105Cl 変更前
                            //    //d[i] = Ring.CorrectPolarization(FormProperty.radioButtonChiRight.Checked || FormProperty.radioButtonChiLeft.Checked ? 0 : 1, d[i]); // 261105Cl 変更: 偏光方向は通常経路 (FlipRotate_Pollalization_Background) と同じく χ 基準方向から決める (回転コンボの番号ではない)
                            //    frame = Ring.CorrectPolarization(FormProperty.radioButtonChiRight.Checked || FormProperty.radioButtonChiLeft.Checked ? 0 : 1, frame); // 261124Cl 変更: d[i] → frame
                            var frame = correctFrame(Ring.SequentialImageIntensities[i]); // 261125Cl 変更: TIFF 保存と同じ 1 フレームの補正手順を correctFrame にまとめた

                            // CSVに書き出し
                            writer.WriteLine($"# Image {i + 1}");
                            //WriteIntensityToCSV(writer, d[i], Ring.IP.SrcWidth);
                            WriteIntensityToCSV(writer, frame, Ring.IP.SrcWidth); // 261124Cl 変更: d[i] → frame
                        }
                    }
                    // 単一画像モードの時
                    else
                    {
                        WriteIntensityToCSV(writer, Ring.Intensity, Ring.IP.SrcWidth); //260712Cl 読み取り専用なので [.. ] 全コピー不要
                    }
                }
                // Unrolled Imageのとき
                else
                {
                    WriteIntensityToCSV(writer, pseudoBitmap.SrcValuesGray, pseudoBitmap.Width);
                }
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(Crystallography.Localization.Loc(en: $"An error occurred: {ex.Message}", ja: $"エラーが発生しました: {ex.Message}", de: $"Ein Fehler ist aufgetreten: {ex.Message}", fr: $"Une erreur s'est produite : {ex.Message}", es: $"Se ha producido un error: {ex.Message}", pt: $"Ocorreu um erro: {ex.Message}", it: $"Si è verificato un errore: {ex.Message}", ru: $"Произошла ошибка: {ex.Message}", zhHans: $"发生错误：{ex.Message}", zhHant: $"發生錯誤: {ex.Message}", ko: $"오류가 발생했습니다: {ex.Message}")); // 260625Cl Loc化 (英日混在→en正規化)
        }
    }

    // 強度データをCSV形式で書き出すヘルパーメソッド
    private void WriteIntensityToCSV(StreamWriter writer, double[] intensity, int width)
    {
        //260712Cl 行ごとの Skip/Take/Select+string.Join (イテレータ3個+中間文字列を毎行生成) を StringBuilder 再利用に置換
        var sb = new StringBuilder();
        for (int i = 0; i < intensity.Length; i += width)
        {
            sb.Clear();
            for (int j = i; j < i + width && j < intensity.Length; j++)
            {
                if (j != i) sb.Append(',');
                //sb.Append(intensity[j].ToString("G")); // 261105Cl 変更前 (CurrentCulture: コンマ小数の地域設定では "12,5" が区切りの ',' と混ざり列が崩れる)
                //sb.Append(intensity[j].ToString("G", System.Globalization.CultureInfo.InvariantCulture)); // 261105Cl 変更
                sb.Append(System.Globalization.CultureInfo.InvariantCulture, $"{intensity[j]:G}"); // 261111Cl 変更: 画素ごとの一時文字列を作らず StringBuilder へ直接書式化 (出力は同じ)
            }
            writer.WriteLine(sb);
        }
    }

    private void ipaToolStripMenuItem_Click(object sender, EventArgs e)
    {
        if (SrcImgSize.Width == 0) return;

        FormSaveImage.Visible = true;

    }
    #endregion

    #region File メニュー パラメータの読み書き

    private void toolStripMenuItemReadParameter_Click(object sender, EventArgs e)
    {
        var dialog = new OpenFileDialog { Filter = "*.prm[Parameter File]|*.prm", Title = "Read parameter file" };
        if (initialParameterDirectory != "")
            dialog.InitialDirectory = initialParameterDirectory;
        if (dialog.ShowDialog() == DialogResult.OK)
        {
            ReadParameter(dialog.FileName, ((ToolStripMenuItem)sender).Name.Contains("Interactively"));
            initialParameterDirectory = Path.GetDirectoryName(dialog.FileName);
        }
    }

    private void toolStripMenuItemSaveParameter_Click(object sender, EventArgs e)
    {
        var dialog = new SaveFileDialog() { Filter = "*.prm[Parameter File]|*.prm", Title = "Save parameter file" };
        if (dialog.ShowDialog() == DialogResult.OK)
        {
            SaveParameter(dialog.FileName, ((ToolStripMenuItem)sender).Name.Contains("Fully"));
            initialParameterDirectory = Path.GetDirectoryName(dialog.FileName);
        }
    }


    public string initialParameterDirectory;
    public void SaveParameter(string filename, bool fullySave = true)
    {
        if (filename == "")
        {
            //260712Cl 保存なのに OpenFileDialog を使っていたバグを修正 (CheckFileExists=true で新規ファイル名を入力できなかった)
            using var dlg = new SaveFileDialog { Filter = "*.prm[Parameter File]|*.prm", Title = "Save parameter file" };
            if (dlg.ShowDialog() == DialogResult.OK)
                filename = dlg.FileName;
            else
                return;
        }
        if (!filename.EndsWith("prm"))
            filename += ".prm";


        fullySave = false;
        try
        {
            var prm = new DiffractionOptics.Parameter();

            if (!fullySave)
            {
                FormParameterOption.Text = "Save checked parameters";
                if (FormParameterOption.ShowDialog() == System.Windows.Forms.DialogResult.Cancel)
                    return;
            }
            else
                FormParameterOption.AllCheck();

            prm.cameraMode = FormParameterOption.CameraModeChecked ? (FormProperty.radioButtonFlatPanel.Checked ? "FlatPanel" : "Gandolfi") : null;

            prm.FootMode = FormProperty.DetectorCoordinates == FormProperty.DetectorCoordinatesEnum.Foot ? "True" : "False";

            // 261105Cl 追加: 数値は地域設定 (CurrentCulture) に依らず InvariantCulture ("." 小数) で書く。旧版はコンマ小数の地域設定で
            //   "0,1" と書いていたため、別の地域設定の PC では読めないか、桁区切りとみなされて黙って 1 になっていた。読み込みは DiffractionOptics.ParseNumber
            //   (Crystallography) が旧形式も受け付ける。以下の NumericBox.Text / CameraLength1Text / WaveLengthText は中身が Value.ToString() なので、Value を直接書式化する
            var inv = System.Globalization.CultureInfo.InvariantCulture; // 261105Cl 追加

            //prm.CameraLength1 = FormParameterOption.CameraLengthChecked ? FormProperty.CameraLength1Text : null; // 261105Cl 変更前
            //prm.DirectSpotX = FormParameterOption.CenterPositionChecked ? FormProperty.numericBoxDirectSpotPositionX.Text : null; // 261105Cl 変更前
            //prm.DirectSpotY = FormParameterOption.CenterPositionChecked ? FormProperty.numericBoxDirectSpotPositionY.Text : null; // 261105Cl 変更前
            prm.CameraLength1 = FormParameterOption.CameraLengthChecked ? FormProperty.CameraLength1.ToString(inv) : null; // 261105Cl 変更
            prm.DirectSpotX = FormParameterOption.CenterPositionChecked ? FormProperty.numericBoxDirectSpotPositionX.Value.ToString(inv) : null; // 261105Cl 変更
            prm.DirectSpotY = FormParameterOption.CenterPositionChecked ? FormProperty.numericBoxDirectSpotPositionY.Value.ToString(inv) : null; // 261105Cl 変更

            //prm.CameraLength2 = FormParameterOption.CameraLengthChecked ? FormProperty.CameraLength2.ToString() : null; // 261105Cl 変更前
            //prm.FootX = FormParameterOption.CenterPositionChecked ? FormProperty.FootPosition.X.ToString() : null; // 261105Cl 変更前
            //prm.FootY = FormParameterOption.CenterPositionChecked ? FormProperty.FootPosition.Y.ToString() : null; // 261105Cl 変更前
            prm.CameraLength2 = FormParameterOption.CameraLengthChecked ? FormProperty.CameraLength2.ToString(inv) : null; // 261105Cl 変更
            prm.FootX = FormParameterOption.CenterPositionChecked ? FormProperty.FootPosition.X.ToString(inv) : null; // 261105Cl 変更
            prm.FootY = FormParameterOption.CenterPositionChecked ? FormProperty.FootPosition.Y.ToString(inv) : null; // 261105Cl 変更

            //prm.waveSource = FormParameterOption.WaveLengthChecked ? ((int)FormProperty.waveLengthControl.WaveSource).ToString() : null; // 261105Cl 変更前
            //prm.waveLength = FormParameterOption.WaveLengthChecked ? FormProperty.WaveLengthText : null; // 261105Cl 変更前
            prm.waveSource = FormParameterOption.WaveLengthChecked ? ((int)FormProperty.waveLengthControl.WaveSource).ToString(inv) : null; // 261105Cl 変更
            prm.waveLength = FormParameterOption.WaveLengthChecked ? (FormProperty.waveLengthControl.WaveLength * 10.0).ToString(inv) : null; // 261105Cl 変更: WaveLengthText の中身 (nm → Å) と同じ式

            //prm.xRayElement = FormParameterOption.WaveLengthChecked ? FormProperty.waveLengthControl.XrayWaveSourceElementNumber.ToString() : null; // 261105Cl 変更前
            //prm.xRayLine = FormParameterOption.WaveLengthChecked ? ((int)FormProperty.waveLengthControl.XrayWaveSourceLine).ToString() : null; // 261105Cl 変更前
            prm.xRayElement = FormParameterOption.WaveLengthChecked ? FormProperty.waveLengthControl.XrayWaveSourceElementNumber.ToString(inv) : null; // 261105Cl 変更
            prm.xRayLine = FormParameterOption.WaveLengthChecked ? ((int)FormProperty.waveLengthControl.XrayWaveSourceLine).ToString(inv) : null; // 261105Cl 変更

            //prm.pixSizeX = FormParameterOption.PixelShapeChecked ? FormProperty.numericBoxPixelSizeX.Text : null; // 261105Cl 変更前
            //prm.pixSizeY = FormParameterOption.PixelShapeChecked ? FormProperty.numericBoxPixelSizeY.Text : null; // 261105Cl 変更前
            //prm.pixKsi = !FormParameterOption.PixelShapeChecked ? null : FormProperty.numericBoxPixelKsi.Text; // 261105Cl 変更前
            prm.pixSizeX = FormParameterOption.PixelShapeChecked ? FormProperty.numericBoxPixelSizeX.Value.ToString(inv) : null; // 261105Cl 変更
            prm.pixSizeY = FormParameterOption.PixelShapeChecked ? FormProperty.numericBoxPixelSizeY.Value.ToString(inv) : null; // 261105Cl 変更
            prm.pixKsi = !FormParameterOption.PixelShapeChecked ? null : FormProperty.numericBoxPixelKsi.Value.ToString(inv); // 261105Cl 変更

            //prm.tiltPhi = FormParameterOption.TiltCorrectionChecked ? FormProperty.numericBoxTiltPhi.Text : null; // 261105Cl 変更前
            //prm.tiltTau = FormParameterOption.TiltCorrectionChecked ? FormProperty.numericBoxTiltTau.Text : null; // 261105Cl 変更前
            prm.tiltPhi = FormParameterOption.TiltCorrectionChecked ? FormProperty.numericBoxTiltPhi.Value.ToString(inv) : null; // 261105Cl 変更
            prm.tiltTau = FormParameterOption.TiltCorrectionChecked ? FormProperty.numericBoxTiltTau.Value.ToString(inv) : null; // 261105Cl 変更

            //prm.sphericalRadiusInverse = FormParameterOption.SphericalCorrectionChecked ? FormProperty.numericBoxSphericalCorections.Text : null; // 261105Cl 変更前
            prm.sphericalRadiusInverse = FormParameterOption.SphericalCorrectionChecked ? FormProperty.numericBoxSphericalCorections.Value.ToString(inv) : null; // 261105Cl 変更

            //prm.GandolfiRadius = FormParameterOption.GandolfiRadiusChecked ? FormProperty.numericBoxGandlfiRadius.Text : null; // 261105Cl 変更前
            prm.GandolfiRadius = FormParameterOption.GandolfiRadiusChecked ? FormProperty.numericBoxGandlfiRadius.Value.ToString(inv) : null; // 261105Cl 変更

            //IntegralRegion
            if (FormParameterOption.IntegralRegionChecked)
            {
                prm.RegionMode = FormProperty.radioButtonRectangle.Checked ? "Rectangle" : "Sector";

                //prm.RectangleDirection = FormProperty.comboBoxRectangleDirection.SelectedIndex.ToString(); // 261105Cl 変更前
                prm.RectangleDirection = FormProperty.comboBoxRectangleDirection.SelectedIndex.ToString(inv); // 261105Cl 変更
                prm.RectangleBothSide = FormProperty.checkBoxRectangleIsBothSide.Checked ? "True" : "False";
                //prm.RectangleBandWidth = FormProperty.numericUpDownRectangleBand.Value.ToString(); // 261105Cl 変更前
                //prm.RectangleAngle = FormProperty.numericUpDownRectangleAngle.Value.ToString(); // 261105Cl 変更前
                prm.RectangleBandWidth = FormProperty.numericUpDownRectangleBand.Value.ToString(inv); // 261105Cl 変更
                prm.RectangleAngle = FormProperty.numericUpDownRectangleAngle.Value.ToString(inv); // 261105Cl 変更

                //prm.SectorStart = FormProperty.numericUpDownSectorStartAngle.Value.ToString(); // 261105Cl 変更前
                //prm.SectorEnd = FormProperty.numericUpDownSectorEndAngle.Value.ToString(); // 261105Cl 変更前
                prm.SectorStart = FormProperty.numericUpDownSectorStartAngle.Value.ToString(inv); // 261105Cl 変更
                prm.SectorEnd = FormProperty.numericUpDownSectorEndAngle.Value.ToString(inv); // 261105Cl 変更
            }

            //IntegralRegion
            if (FormParameterOption.IntegralPropertyChecked)
            {
                prm.IntegrationMode = FormProperty.radioButtonConcentric.Checked ? "Concentric" : "Radial";

                prm.ConcentricUnit = FormProperty.radioButtonConcentricAngle.Checked ? "Angle" : FormProperty.radioButtonConcentricLength.Checked ? "Length" : "d-spacing";
                //prm.ConcentricStart = FormProperty.numericBoxConcentricStart.Text; // 261105Cl 変更前
                //prm.ConcentricEnd = FormProperty.numericBoxConcentricEnd.Text; // 261105Cl 変更前
                //prm.ConcentricStep = FormProperty.numericBoxConcentricStep.Text; // 261105Cl 変更前
                prm.ConcentricStart = FormProperty.numericBoxConcentricStart.Value.ToString(inv); // 261105Cl 変更
                prm.ConcentricEnd = FormProperty.numericBoxConcentricEnd.Value.ToString(inv); // 261105Cl 変更
                prm.ConcentricStep = FormProperty.numericBoxConcentricStep.Value.ToString(inv); // 261105Cl 変更

                prm.RadialUnit = FormProperty.radioButtonRadialAngle.Checked ? "Angle" : "d-spacing";
                //prm.RadialRadius = FormProperty.numericBoxRadialRadius.Text; // 261105Cl 変更前
                //prm.RadialWidth = FormProperty.numericBoxRadialRange.Text; // 261105Cl 変更前
                //prm.RadialStep = FormProperty.numericBoxRadialStep.Text; // 261105Cl 変更前
                prm.RadialRadius = FormProperty.numericBoxRadialRadius.Value.ToString(inv); // 261105Cl 変更
                prm.RadialWidth = FormProperty.numericBoxRadialRange.Value.ToString(inv); // 261105Cl 変更
                prm.RadialStep = FormProperty.numericBoxRadialStep.Value.ToString(inv); // 261105Cl 変更
            }

            System.Xml.Serialization.XmlSerializer serializer = new(typeof(DiffractionOptics.Parameter));

            var sw = new StreamWriter(filename, false, new UTF8Encoding());
            var writer = XmlWriter.Create(sw, new XmlWriterSettings { Indent = true });
            serializer.Serialize(writer, prm);
            sw.Close();

        }
        catch { MessageBox.Show(Crystallography.Localization.Loc(en: "Failed to save the file. Sorry.", ja: "ファイルの保存に失敗しました。", de: "Speichern der Datei fehlgeschlagen. Entschuldigung.", fr: "Échec de l'enregistrement du fichier. Désolé.", es: "No se pudo guardar el archivo. Lo sentimos.", pt: "Falha ao salvar o arquivo. Desculpe.", it: "Impossibile salvare il file. Spiacenti.", ru: "Не удалось сохранить файл. Извините.", zhHans: "文件保存失败。抱歉。", zhHant: "儲存檔案失敗。抱歉。", ko: "파일을 저장하지 못했습니다. 죄송합니다.")); } // 260625Cl Loc化

    }




    public void ReadParameter(string filename, bool fullyRead = false)
    {
        if (filename == "")
        {
            using var dlg = new OpenFileDialog { Filter = "*.prm[Parameter File]|*.prm", Title = "Read parameter file" }; //260712Cl using化
            if (dlg.ShowDialog() == DialogResult.OK)
                filename = dlg.FileName;
            else
                return;
        }

        //イベントをスキップ
        skipSelectedAreaChangedEvent = true;
        Skip = true;

        try
        {
            DiffractionOptics.Parameter prm = DiffractionOptics.Read(filename);

            if (!fullyRead)
            {
                FormParameterOption.Text = "Read checked parameters";
                FormParameterOption.Location = new Point(this.Location.X + 100, this.Location.Y + 100);
                if (FormParameterOption.ShowDialog() == DialogResult.Cancel)
                {
                    // 261124Cl 追加: キャンセルで抜けるときも、上で立てたイベントスキップを解除する (旧: Skip = true のまま残り、以後の領域更新や画像補正が止まっていた)
                    skipSelectedAreaChangedEvent = false;
                    Skip = false;
                    return;
                }
            }
            else
                FormParameterOption.AllCheck();

            if (prm.FootMode != null && prm.FootMode == "False")
            {
                FormProperty.DetectorCoordinates = FormProperty.DetectorCoordinatesEnum.DirectSpot;

                //カメラ長1
                if (FormParameterOption.CameraLengthChecked && prm.CameraLength1 != null)
                    //FormProperty.CameraLength1Text = prm.CameraLength1; // 261105Cl 変更前
                    FormProperty.CameraLength1 = DiffractionOptics.ParseNumber(prm.CameraLength1); // 261105Cl 変更

                //Direct Spot Position
                if (FormParameterOption.CenterPositionChecked && prm.DirectSpotX != null && prm.DirectSpotY != null) // 261217Cl 変更 (N1-22): 対の両方があるときだけ (旧は X だけを見て、Y が無いと ParseNumber(null) の例外で読み込みが途中で止まった)
                    //FormProperty.DirectSpotPosition = new PointD(Convert.ToDouble(prm.DirectSpotX), Convert.ToDouble(prm.DirectSpotY)); // 261105Cl 変更前
                    FormProperty.DirectSpotPosition = new PointD(DiffractionOptics.ParseNumber(prm.DirectSpotX), DiffractionOptics.ParseNumber(prm.DirectSpotY)); // 261105Cl 変更
            }
            else
            {
                FormProperty.DetectorCoordinates = FormProperty.DetectorCoordinatesEnum.Foot;

                //カメラ長2
                if (FormParameterOption.CameraLengthChecked && prm.CameraLength2 != null)
                    //FormProperty.CameraLength2 = Convert.ToDouble(prm.CameraLength2); // 261105Cl 変更前
                    FormProperty.CameraLength2 = DiffractionOptics.ParseNumber(prm.CameraLength2); // 261105Cl 変更

                //Foot Position
                if (FormParameterOption.CenterPositionChecked && prm.FootX != null && prm.FootY != null) // 261217Cl 変更 (N1-22)
                    //FormProperty.FootPosition = new PointD(Convert.ToDouble(prm.FootX), Convert.ToDouble(prm.FootY)); // 261105Cl 変更前
                    FormProperty.FootPosition = new PointD(DiffractionOptics.ParseNumber(prm.FootX), DiffractionOptics.ParseNumber(prm.FootY)); // 261105Cl 変更
            }

            //Camera Mode
            if (FormParameterOption.CameraModeChecked)
            {
                if (prm.cameraMode == null || prm.cameraMode == "FlatPanel")
                {
                    FormProperty.radioButtonFlatPanel.Checked = true;
                    FormProperty.radioButtonGandlfi.Checked = false;
                }
                else
                {
                    FormProperty.radioButtonFlatPanel.Checked = false;
                    FormProperty.radioButtonGandlfi.Checked = true;
                }
            }

            //WaveProperty
            if (FormParameterOption.WaveLengthChecked)
            {
                if (prm.waveSource != null)
                    //FormProperty.waveLengthControl.WaveSource = (WaveSource)Convert.ToInt32(prm.waveSource); // 261105Cl 変更前
                    FormProperty.waveLengthControl.WaveSource = (WaveSource)(int)DiffractionOptics.ParseNumber(prm.waveSource); // 261105Cl 変更

                if (prm.xRayElement != null)
                    //FormProperty.waveLengthControl.XrayWaveSourceElementNumber = Convert.ToInt32(prm.xRayElement); // 261105Cl 変更前
                    FormProperty.waveLengthControl.XrayWaveSourceElementNumber = (int)DiffractionOptics.ParseNumber(prm.xRayElement); // 261105Cl 変更
                if (prm.xRayLine != null)
                    //FormProperty.waveLengthControl.XrayWaveSourceLine = (XrayLine)Convert.ToInt32(prm.xRayLine); // 261105Cl 変更前
                    FormProperty.waveLengthControl.XrayWaveSourceLine = (XrayLine)(int)DiffractionOptics.ParseNumber(prm.xRayLine); // 261105Cl 変更

                if (prm.waveLength != null && (FormProperty.waveLengthControl.WaveSource == WaveSource.Electron || FormProperty.waveLengthControl.XrayWaveSourceElementNumber == 0))
                    //FormProperty.WaveLengthText = prm.waveLength; // 261105Cl 変更前
                    FormProperty.WaveLengthText = DiffractionOptics.ParseNumber(prm.waveLength).ToString(); // 261105Cl 変更: WaveLengthText は CurrentCulture で読む (Convert.ToDouble) ので、解釈した値を CurrentCulture の文字列で渡す
            }

            //PixelShape
            if (FormParameterOption.PixelShapeChecked)
            {
                if (prm.pixSizeX != null && prm.pixSizeY != null) // 261217Cl 変更 (N1-22)
                {
                    //FormProperty.numericBoxPixelSizeX.Text = prm.pixSizeX; // 261105Cl 変更前
                    FormProperty.numericBoxPixelSizeX.Value = DiffractionOptics.ParseNumber(prm.pixSizeX); // 261105Cl 変更
                    //FormProperty.numericBoxPixelSizeY.Text = prm.pixSizeY; // 261105Cl 変更前
                    FormProperty.numericBoxPixelSizeY.Value = DiffractionOptics.ParseNumber(prm.pixSizeY); // 261105Cl 変更
                }
                else if (prm.pixSize != null && prm.aspectRatio != null) // 261217Cl 変更 (N1-22)
                {
                    //FormProperty.numericBoxPixelSizeX.Text = prm.pixSize; // 261105Cl 変更前
                    FormProperty.numericBoxPixelSizeX.Value = DiffractionOptics.ParseNumber(prm.pixSize); // 261105Cl 変更
                    //FormProperty.numericBoxPixelSizeY.Text = (Convert.ToDouble(prm.pixSize) * Convert.ToDouble(prm.aspectRatio)).ToString(); // 261105Cl 変更前
                    FormProperty.numericBoxPixelSizeY.Value = DiffractionOptics.ParseNumber(prm.pixSize) * DiffractionOptics.ParseNumber(prm.aspectRatio); // 261105Cl 変更
                }
                if (prm.pixKsi != null)
                    //FormProperty.numericBoxPixelKsi.Text = prm.pixKsi; // 261105Cl 変更前
                    FormProperty.numericBoxPixelKsi.Value = DiffractionOptics.ParseNumber(prm.pixKsi); // 261105Cl 変更
            }

            //TiltCorrection
            if (FormParameterOption.TiltCorrectionChecked && prm.tiltPhi != null && prm.tiltTau != null) // 261217Cl 変更 (N1-22)
            {
                //FormProperty.numericBoxTiltPhi.Text = prm.tiltPhi; // 261105Cl 変更前
                FormProperty.numericBoxTiltPhi.Value = DiffractionOptics.ParseNumber(prm.tiltPhi); // 261105Cl 変更
                //FormProperty.numericBoxTiltTau.Text = prm.tiltTau; // 261105Cl 変更前
                FormProperty.numericBoxTiltTau.Value = DiffractionOptics.ParseNumber(prm.tiltTau); // 261105Cl 変更
            }

            //SphericalRadius
            //if (FormParameterOption.TiltCorrectionChecked && prm.sphericalRadiusInverse != null)
            if (FormParameterOption.SphericalCorrectionChecked && prm.sphericalRadiusInverse != null) // 261124Cl 変更: 保存側 (SaveParameter) と同じく球面補正のチェックに従う (旧: 傾斜補正のチェックを見ていた)
                //FormProperty.numericBoxSphericalCorections.Text = prm.sphericalRadiusInverse; // 261105Cl 変更前
                FormProperty.numericBoxSphericalCorections.Value = DiffractionOptics.ParseNumber(prm.sphericalRadiusInverse); // 261105Cl 変更

            //GandolfiRadius
            if (FormParameterOption.GandolfiRadiusChecked && prm.GandolfiRadius != null)
                //FormProperty.numericBoxGandlfiRadius.Text = prm.GandolfiRadius; // 261105Cl 変更前
                FormProperty.numericBoxGandlfiRadius.Value = DiffractionOptics.ParseNumber(prm.GandolfiRadius); // 261105Cl 変更

            //IntegralRegion
            if (FormParameterOption.IntegralRegionChecked)
            {
                if (prm.RegionMode != null)
                {
                    FormProperty.radioButtonRectangle.Checked = prm.RegionMode == "Rectangle";
                    FormProperty.radioButtonSector.Checked = prm.RegionMode == "Sector";
                }

                if (prm.RectangleDirection != null)
                    //FormProperty.comboBoxRectangleDirection.SelectedIndex = Convert.ToInt32(prm.RectangleDirection); // 261105Cl 変更前
                    FormProperty.comboBoxRectangleDirection.SelectedIndex = (int)DiffractionOptics.ParseNumber(prm.RectangleDirection); // 261105Cl 変更
                if (prm.RectangleBothSide != null)
                    FormProperty.checkBoxRectangleIsBothSide.Checked = prm.RectangleBothSide == "True";
                if (prm.RectangleBandWidth != null)
                    //FormProperty.numericUpDownRectangleBand.Value = Convert.ToDecimal(prm.RectangleBandWidth); // 261105Cl 変更前
                    FormProperty.numericUpDownRectangleBand.Value = (decimal)DiffractionOptics.ParseNumber(prm.RectangleBandWidth); // 261105Cl 変更
                if (prm.RectangleAngle != null)
                    //FormProperty.numericUpDownRectangleAngle.Value = Convert.ToDecimal(prm.RectangleAngle); // 261105Cl 変更前
                    FormProperty.numericUpDownRectangleAngle.Value = (decimal)DiffractionOptics.ParseNumber(prm.RectangleAngle); // 261105Cl 変更

                if (prm.SectorStart != null)
                    //FormProperty.numericUpDownSectorStartAngle.Value = Convert.ToDecimal(prm.SectorStart); // 261105Cl 変更前
                    FormProperty.numericUpDownSectorStartAngle.Value = (decimal)DiffractionOptics.ParseNumber(prm.SectorStart); // 261105Cl 変更
                if (prm.SectorEnd != null)
                    //FormProperty.numericUpDownSectorEndAngle.Value = Convert.ToDecimal(prm.SectorEnd); // 261105Cl 変更前
                    FormProperty.numericUpDownSectorEndAngle.Value = (decimal)DiffractionOptics.ParseNumber(prm.SectorEnd); // 261105Cl 変更
            }

            //IntegralProperty
            if (FormParameterOption.IntegralPropertyChecked)
            {
                if (prm.IntegrationMode != null)
                {
                    FormProperty.radioButtonConcentric.Checked = prm.IntegrationMode == "Concentric";
                    FormProperty.radioButtonRadial.Checked = prm.IntegrationMode == "Radial";
                }

                if (prm.ConcentricUnit != null)
                {
                    FormProperty.radioButtonConcentricAngle.Checked = prm.ConcentricUnit == "Angle";
                    FormProperty.radioButtonConcentricLength.Checked = prm.ConcentricUnit == "Length";
                    FormProperty.radioButtonConcentricDspacing.Checked = prm.ConcentricUnit == "d-spacing";
                }
                if (prm.ConcentricStart != null)
                    //FormProperty.numericBoxConcentricStart.Text = prm.ConcentricStart; // 261105Cl 変更前
                    FormProperty.numericBoxConcentricStart.Value = DiffractionOptics.ParseNumber(prm.ConcentricStart); // 261105Cl 変更
                if (prm.ConcentricEnd != null)
                    //FormProperty.numericBoxConcentricEnd.Text = prm.ConcentricEnd; // 261105Cl 変更前
                    FormProperty.numericBoxConcentricEnd.Value = DiffractionOptics.ParseNumber(prm.ConcentricEnd); // 261105Cl 変更
                if (prm.ConcentricStep != null)
                    //FormProperty.numericBoxConcentricStep.Text = prm.ConcentricStep; // 261105Cl 変更前
                    FormProperty.numericBoxConcentricStep.Value = DiffractionOptics.ParseNumber(prm.ConcentricStep); // 261105Cl 変更

                if (prm.RadialUnit != null)
                {
                    FormProperty.radioButtonRadialAngle.Checked = prm.RadialUnit == "Angle";
                    FormProperty.radioButtonRadialDspacing.Checked = prm.RadialUnit == "d-spacing";
                }

                if (prm.RadialRadius != null)
                    //FormProperty.numericBoxRadialRadius.Text = prm.RadialRadius; // 261105Cl 変更前
                    FormProperty.numericBoxRadialRadius.Value = DiffractionOptics.ParseNumber(prm.RadialRadius); // 261105Cl 変更
                if (prm.RadialWidth != null)
                    //FormProperty.numericBoxRadialRange.Text = prm.RadialWidth; // 261105Cl 変更前
                    FormProperty.numericBoxRadialRange.Value = DiffractionOptics.ParseNumber(prm.RadialWidth); // 261105Cl 変更
                if (prm.RadialStep != null)
                    //FormProperty.numericBoxRadialStep.Text = prm.RadialStep; // 261105Cl 変更前
                    FormProperty.numericBoxRadialStep.Value = DiffractionOptics.ParseNumber(prm.RadialStep); // 261105Cl 変更
            }


        }
        catch { MessageBox.Show(Crystallography.Localization.Loc(en: "Failed to read the file. Sorry.", ja: "ファイルの読み込みに失敗しました。", de: "Lesen der Datei fehlgeschlagen. Entschuldigung.", fr: "Échec de la lecture du fichier. Désolé.", es: "No se pudo leer el archivo. Lo sentimos.", pt: "Falha ao ler o arquivo. Desculpe.", it: "Impossibile leggere il file. Spiacenti.", ru: "Не удалось прочитать файл. Извините.", zhHans: "文件读取失败。抱歉。", zhHant: "讀取檔案失敗。抱歉。", ko: "파일을 읽지 못했습니다. 죄송합니다.")); } // 260625Cl Loc化
        //イベントスキップを解除
        skipSelectedAreaChangedEvent = false;
        Skip = false;
        IntegralArea_Changed(this, EventArgs.Empty);

        FormProperty.SaveParameterForEachImageType(Ring.ImageType);
    }

    /*
    [Serializable()]
    public class Parameter
    {
        /// <summary>
        /// "FlatPanel" か "Gandolfi"
        /// </summary>
        public string cameraMode;

        public string SACLA_EH5;
        public string SACLA_EH5_PixelWidth;
        public string SACLA_EH5_PixelHeight;
        public string SACLA_EH5_PixleSize;
        public string SACLA_EH5_TwoTheta;
        public string SACLA_EH5_Distance;
        public string SACLA_EH5_FootX;
        public string SACLA_EH5_FootY;

        public string waveSource;
        public string electronEnergy;

        public string xRayElement;
        public string xRayLine;
        public string waveLength;

        public string cameraLength;
        public string pixSize;
        public string pixSizeX;
        public string pixSizeY;
        public string pixKsi;
        public string aspectRatio;
        public string tiltPhi;
        public string tiltTau;
        public string centerX;
        public string centerY;
        public string sphericalRadiusInverse;
        public string GandolfiRadius;

        /// <summary>
        /// Concentric か Radial
        /// </summary>
        public string IntegrationMode;

        public string ConcentricStart;
        public string ConcentricEnd;
        public string ConcentricStep;
        /// <summary>
        /// Angle, Length, d-spacing
        /// </summary>
        public string ConcentricUnit;

        public string RadialRadius;
        public string RadialWidth;
        public string RadialStep;
        /// <summary>
        /// Angle, d-spacing
        /// </summary>
        public string RadialUnit;

        //Rectangle or Sector
        public string RegionMode;

        public string RectangleDirection;
        public string RectangleBandWidth;
        public string RectangleBothSide;
        public string RectangleAngle;

        public string SectorStart;
        public string SectorEnd;

        public string ExceptMaskedSpots;
        public string ExceptEdges;
        public string ExceptOver;
        public string ExceptUnder;




    }
    */

    #endregion

    #region File メニュー Maskファイルの読み書き
    public string initialMaskDirectory;
    private void toolStripMenuItemReadMask_Click(object sender, EventArgs e)
    {
        var dlg = new OpenFileDialog() { Filter = "Mask file; *.mas|*.mas", Title = "Read mask file" };
        if (initialMaskDirectory != "")
            dlg.InitialDirectory = initialMaskDirectory;
        if (dlg.ShowDialog() == DialogResult.OK)
        {
            ReadMask(dlg.FileName);
            initialMaskDirectory = Path.GetDirectoryName(dlg.FileName);
        }
    }

    string justBeforeMaskFile = "";
    public void ReadMask(string filename)
    {
        if (filename == "")
        {
            //260712Cl 読込なのに SaveFileDialog を使っていたバグを修正 (既存マスク選択時に上書き確認が出ていた)
            using var dlg = new OpenFileDialog { Filter = "*.mas|*.mas", Title = "Read mask file" };
            if (dlg.ShowDialog() == DialogResult.OK)
                filename = dlg.FileName;
            else
                return;
        }

        try
        {
            //260712Cl using化 + 読み取り専用 (旧: 未Disposeでファイルロック残留、FileAccess.ReadWrite で読み取り専用メディア上のマスクを開けなかった)
            using var br = new BinaryReader(new FileStream(filename, FileMode.Open, FileAccess.Read));
            //var mask = new bool[br.ReadInt32()]; // 261125Cl 変更前
            // 261125Cl 変更: ヘッダの画素数が今の画像と違えば、配列を確保せずに抜ける (従来も不一致なら下の if で黙って何もしなかったので、それに合わせる)
            var nPixels = br.ReadInt32();
            if (Ring.IsSpots == null || nPixels != Ring.IsSpots.Length)
                return;
            var mask = new bool[nPixels];
            //int n = 0;
            //for (int i = 0; i < mask.Length / 8; i++)
            //{
            //    byte b = br.ReadByte();
            //    for (int j = 0; j < 8; j++)
            //    {
            //        mask[n++] = (b & 1) == 1;
            //        b >>= 1;
            //    }
            //}
            // 261111Cl 変更: 1 バイトずつ読んでループでビット展開 → まとめて読み、BitArray で展開 (各バイトの LSB が先頭で同じ並び)。末尾の Length % 8 画素は従来どおり false (261124Cl 以降は端数の画素も読む)
            //var maskBytes = br.ReadBytes(mask.Length / 8); // 261125Cl 変更前
            // 261125Cl 変更: 端数の 1 バイトも含めて (Length + 7) / 8 バイトをまとめて読む。ReadBytes はファイル末尾で短く返すので、
            //   旧版で保存した (最後の 1 バイトが無い) ファイルでは従来どおり端数の画素が false のままになる
            //var maskBytes = br.ReadBytes((mask.Length + 7) / 8); // 261125Cl 変更前
            var maskBytes = br.ReadBytes((int)(((long)mask.Length + 7) / 8)); // 261125Cl 変更: Length が int.MaxValue 近くでも + 7 で溢れないよう long で計算
            if (maskBytes.Length < mask.Length / 8)
                throw new EndOfStreamException(); // 261111Cl 従来の ReadByte と同じく、途中で切れたファイルは失敗として通知
            //new System.Collections.BitArray(maskBytes).CopyTo(mask, 0);
            // 261124Cl 変更: 末尾の Length % 8 画素も読む (作者判断 2026-11-24 /ask, codex2 C28)。新しい SaveMask は (Length + 7) / 8 バイト書く。
            //   旧版で保存したファイルには最後の 1 バイトが無いので、その場合は従来どおり端数の画素を false のままにする
            //if (mask.Length % 8 != 0 && br.BaseStream.Position < br.BaseStream.Length)
            //    maskBytes = [.. maskBytes, br.ReadByte()]; // 261125Cl 変更前 (上の ReadBytes にまとめた)
            var bits = new System.Collections.BitArray(maskBytes) { Length = Math.Min(maskBytes.Length * 8, mask.Length) }; // CopyTo は配列より長い BitArray を受け付けないので画素数に切りそろえる
            bits.CopyTo(mask, 0);
            if (Ring.IsSpots != null && mask != null && mask.Length == Ring.IsSpots.Length)
            {
                Array.Copy(mask, Ring.IsSpots, mask.Length); //260712Cl 要素ループを一括コピー化

                SetMask();
                RequestUnroll(); // 261130Cl 追加
                Draw();
                justBeforeMaskFile = filename;
            }
        }
        catch (Exception ex) //260712Cl 全例外黙殺をやめ、失敗をユーザーに通知 (同ファイル内の他読込は通知済みで不整合だった)
        {
            MessageBox.Show(Crystallography.Localization.Loc(en: $"Failed to read the mask file: {ex.Message}", ja: $"マスクファイルの読み込みに失敗しました: {ex.Message}"));
        }
    }



    public void toolStripMenuItemSaveMask_Click(object sender, EventArgs e)
    {
        var dlg = new SaveFileDialog { Filter = "Mask file; *.mas|*.mas", Title = "Save mask file" };
        if (dlg.ShowDialog() == DialogResult.OK)
            SaveMask(dlg.FileName);
    }

    public static void SaveMask(string fileName)
    {
        if (fileName == "")
        {
            //260712Cl 保存なのに OpenFileDialog を使っていたバグを修正 (新規ファイル名で保存できなかった)
            using var dlg = new SaveFileDialog { Filter = "*.mas|*.mas", Title = "Save mask file" };
            if (dlg.ShowDialog() == DialogResult.OK)
                fileName = dlg.FileName;
            else
                return;
            if (!fileName.EndsWith("mas"))
                fileName += ".mas";
        }

        //260712Cl using化 + 書き込み専用 (旧: 未Disposeで例外時ファイルロック残留、FileAccess.ReadWrite は不要)
        using var br = new BinaryWriter(new FileStream(fileName, FileMode.Create, FileAccess.Write));
        br.Write(Ring.IsSpots.Length);
        //int n = 0;
        //for (int i = 0; i < Ring.IsSpots.Length / 8; i++)
        //{
        //    byte b = 0;
        //    byte m = 1;
        //    for (int j = 0; j < 8; j++)
        //    {
        //        if (Ring.IsSpots[n++])
        //            b += m;
        //        m *= 2;
        //    }
        //    br.Write(b);
        //
        //}
        // 261111Cl 変更: 1 バイトずつのビット詰めと書き込み → BitArray でまとめて詰めて (各バイトの LSB が先頭) 1 回で書く。従来どおり Length / 8 バイトだけ書く (端数の画素は書かない) (261124Cl 以降は端数の画素も書く)
        var maskBytes = new byte[(Ring.IsSpots.Length + 7) / 8];
        new System.Collections.BitArray(Ring.IsSpots).CopyTo(maskBytes, 0);
        //br.Write(maskBytes, 0, Ring.IsSpots.Length / 8);
        // 261124Cl 変更: 末尾の Length % 8 画素を含む最後の 1 バイトも書く (作者判断 2026-11-24 /ask, codex2 C28)。
        //   旧版の ReadMask は Length / 8 バイトだけ読むので、余分な 1 バイトは無視され、旧版でも読める
        br.Write(maskBytes);
    }

    private void clearMaskToolStripMenuItem_Click(object sender, EventArgs e)
    {
        ClearMask();
    }



    public void SetMask()
    {
        //ここを呼び出す時には
        //インテグラルプロパティをセット
        SetIntegralProperty();
        Ring.SetMask(FormProperty.checkBoxOmitSpots.Checked, FormProperty.checkBoxThresholdMin.Checked, FormProperty.checkBoxThresholdMax.Checked);
    }

    private void exitToolStripMenuItem_Click(object sender, EventArgs e) => Close();

    #endregion

    #region Tool メニュー
    private void resetFrequencyProfileToolStripMenuItem_Click(object sender, EventArgs e) => SetFrequencyProfile();

    private void calibrateRaxisImageToolStripMenuItem_Click(object sender, EventArgs e) => FormCalibrateIntensity.Show();

    #endregion

    #region Property メニュー
    private void toolStripMenuItemProperty_Click(object sender, EventArgs e) => FormProperty.Visible = true;

    private void toolStripMenuItemWaveSource_Click(object sender, EventArgs e)
    {
        FormProperty.Visible = true;
        FormProperty.tabControl.SelectedIndex = 0;
    }

    private void toolStripMenuItemIPCondition_Click(object sender, EventArgs e)
    {
        FormProperty.Visible = true;
        FormProperty.tabControl.SelectedIndex = 1;
    }
    private void toolStripMenuItemIntegralRegion_Click(object sender, EventArgs e)
    {
        FormProperty.Visible = true;
        FormProperty.tabControl.SelectedIndex = 2;
    }
    private void toolStripMenuItemIntegralProperty_Click(object sender, EventArgs e)
    {
        FormProperty.Visible = true;
        FormProperty.tabControl.SelectedIndex = 3;
    }
    private void toolStripMenuItemManualMaskMode_Click(object sender, EventArgs e)
    {
        FormProperty.Visible = true;
        FormProperty.tabControl.SelectedIndex = 4;
    }
    private void toolStripMenuItemAfterGetProfile_Click(object sender, EventArgs e)
    {
        FormProperty.Visible = true;
        FormProperty.tabControl.SelectedIndex = 5;
    }
    private void toolStripMenuItemUnrolledImage_Click(object sender, EventArgs e)
    {
        FormProperty.Visible = true;
        FormProperty.tabControl.SelectedIndex = 6;
    }
    private void toolStripMenuItemMiscellaneous_Click(object sender, EventArgs e)
    {
        FormProperty.Visible = true;
        FormProperty.tabControl.SelectedIndex = 7;
    }

    #endregion

    #region Option メニュー
    private void flipHorizontallyToolStripMenuItem_CheckedChanged(object sender, EventArgs e)
        => FlipRotate_Pollalization_Background();

    private void flipVerticallyToolStripMenuItem_CheckedChanged(object sender, EventArgs e)
        => FlipRotate_Pollalization_Background();

    private void toolStripComboBoxRotate_SelectedIndexChanged(object sender, EventArgs e)
        => FlipRotate_Pollalization_Background();

    #endregion

    #region Help メニュー 
    private void hintToolStripMenuItem_Click(object sender, EventArgs e)
    {
        InitialDialog.DialogMode = Crystallography.Controls.CommonDialog.DialogModeEnum.Hint;
        InitialDialog.Visible = true;
    }

    private void licenseToolStripMenuItem_Click(object sender, EventArgs e)
    {
        InitialDialog.DialogMode = Crystallography.Controls.CommonDialog.DialogModeEnum.License;
        InitialDialog.Visible = true;
    }

    private void versionHistoryToolStripMenuItem_Click(object sender, EventArgs e)
    {
        InitialDialog.DialogMode = Crystallography.Controls.CommonDialog.DialogModeEnum.History;
        InitialDialog.Visible = true;
    }

    private void webPageToolStripMenuItem_Click(object sender, EventArgs e)
    {
        #region 261124Cl 変更前 (同梱 PDF を FormPDF で開いていた。失敗は黙殺)
        //try
        //{
        //    // 260625Cl 変更: japaneseToolStripMenuItem は言語メニュー動的化で DropDownItems から外れ Checked が当てにならないため、現在カルチャで判定する。
        //    // 旧: var fn = "\\doc\\IPAnalyzerManual(" + (japaneseToolStripMenuItem.Checked ? "ja" : "en") + ").pdf";
        //    //260712Cl 補間文字列化 + AppContext.BaseDirectory 化 (Assembly.GetExecutingAssembly().Location は single-file 発行で空になる非推奨パターン)
        //    var fn = $"IPAnalyzerManual({(Crystallography.SupportedCultures.Current.Name == "ja" ? "ja" : "en")}).pdf";
        //    var f = new FormPDF(Path.Combine(AppContext.BaseDirectory, "doc", fn)) { Text = "IPAnalyzer manual" };
        //    f.Show();
        //
        //}
        //catch { }
        #endregion

        // 261124Cl 変更 (作者判断 2026-11-24, マニュアル M7): F1 と同じオンラインマニュアルを既定のブラウザで開く。
        //   主画面の HelpPage ("1-main-window") ではなくマニュアルのトップを開きたいので、HelpPage を一時的に空にして
        //   HelpUrlResolver (コンストラクタで登録) の「HelpPage が空」の分岐の URL (https://seto77.github.io/IPAnalyzer/ または /<lang>/) を得る
        //string url = null;
        //var helpPage = HelpPage;
        //try
        //{
        //    HelpPage = "";
        //    url = FormBase.HelpUrlResolver?.Invoke(this);
        //}
        //finally { HelpPage = helpPage; }
        //if (string.IsNullOrEmpty(url)) return; // 261125Cl 変更前
        var url = manualUrl(""); // 261125Cl 変更: HelpPage を一時的に空にせず、マニュアルのトップの URL を直接組み立てる

        try { Process.Start(new ProcessStartInfo(url) { UseShellExecute = true }); }
        catch (Exception ex)
        {
            MessageBox.Show(Crystallography.Localization.Loc(
                en: "Could not open the online manual in the web browser.\n",
                ja: "オンラインマニュアルを Web ブラウザで開けませんでした。\n",
                de: "Das Online-Handbuch konnte nicht im Webbrowser geöffnet werden.\n",
                fr: "Impossible d'ouvrir le manuel en ligne dans le navigateur web.\n",
                es: "No se pudo abrir el manual en línea en el navegador web.\n",
                pt: "Não foi possível abrir o manual online no navegador da web.\n",
                it: "Impossibile aprire il manuale online nel browser web.\n",
                ru: "Не удалось открыть онлайн-руководство в веб-браузере.\n",
                zhHans: "无法在网页浏览器中打开在线手册。\n",
                zhHant: "無法在網頁瀏覽器中開啟線上手冊。\n",
                ko: "웹 브라우저에서 온라인 매뉴얼을 열 수 없습니다.\n") + url + "\n\n" + ex.Message,
                "IPAnalyzer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
    #endregion

    #region Macro メニュー マクロ関連
    /// <summary>
    /// FormMacroから呼ばれてマクロをメニューアイテムに追加する。 (dynamicで呼ばれるので、参照はゼロに見える。)
    /// </summary>
    /// <param name="name"></param>
    public void SetMacroToMenu(string[] name)
    {
        if (macroToolStripMenuItem.DropDownItems.Count == 1)
            macroToolStripMenuItem.DropDownItems.Add(new ToolStripSeparator());
        for (int i = macroToolStripMenuItem.DropDownItems.Count - 1; i > 1; i--)
            macroToolStripMenuItem.DropDownItems.RemoveAt(i);


        for (int i = 0; i < name.Length; i++)
        {
            var item = new ToolStripMenuItem(name[i]) { Name = name[i] };
            item.Click += macroMenuItem_Click;
            macroToolStripMenuItem.DropDownItems.Add(item);
        }

        FormAutoProc.Macros = name;
    }

    void macroMenuItem_Click(object sender, EventArgs e)
    {
        FormMacro.RunMacroName(((ToolStripMenuItem)sender).Name);
    }



    private void ToolStripMenuItemReferenceBackground_Click(object sender, EventArgs e)
    {
        FormProperty.Visible = true;
        FormProperty.tabControl.SelectedIndex = 9;
    }
    private void editorToolStripMenuItem_Click(object sender, EventArgs e) => FormMacro.Visible = true;
    #endregion

    #region Language メニュー
    // 260625Cl 追加: IPAnalyzer が UI 翻訳(resx)を整備済みで言語メニューに公開してよい言語の allow-list (公開ゲート)。
    //   共有 SupportedCultures.Released は ReciPro/PDIndexer 基準で全 11 言語 true だが、IPAnalyzer はまだ en/ja/de しか
    //   resx を整備していない。新言語の resx が揃うたびにここへ足す (多言語化 Phase 3)。
    //   260626Cl: de を公開 (Phase 3 de波: 全フォーム可視ラベル+tooltip+コード文字列+LocalizationData を独語化済)。
    //   260627Cl: fr/es/it/ru/pt/zh-Hans/zh-Hant/ko を公開 (Phase 3 全言語波: 可視ラベル+tooltip+LocalizationData を翻訳済。
    //     コード文字列は大半 fr..ko 化済、一部メッセージは未訳で en フォールバック)。これで ReciPro/PDIndexer と同じ 11 言語対応。
    private static readonly string[] releasedCulturesInIPA = { "en", "ja", "de", "fr", "es", "it", "ru", "pt", "zh-Hans", "zh-Hant", "ko" };

    // 260625Cl 追加: F1/PDF マニュアルが整備済みの言語の allow-list (未整備言語は英語マニュアルへ落とす)。
    //   公開ゲート (releasedCulturesInIPA) とは別概念 (UI 翻訳済 ≠ マニュアル整備済)。
    // 260626Cl 変更: GitHub Pages マニュアルを全11言語へ整備したため en/ja → 全11言語へ拡張。
    //   独語 Windows 等では UI は英語フォールバックでも F1 がその言語のマニュアルを開く。
    //   cur = SupportedCultures.Current.Name は Resolve() で常にこの11個の正規名へ解決される
    //   (de-DE→de, pt-BR→pt, zh-CN→zh-Hans, zh-TW→zh-Hant 等。CurrentUICulture 基準)。
    //   よって raw culture 名は来ず、cur をそのまま比較・URL ディレクトリ名に使ってよい (Codex レビュー確認済)。
    //   旧: { "en", "ja" }
    private static readonly string[] manualReadyCultures = { "en", "ja", "de", "fr", "es", "it", "ru", "zh-Hans", "zh-Hant", "ko", "pt" };

    // 261125Cl 追加: オンラインマニュアルの URL を組み立てる (F1 の HelpUrlResolver とヘルプメニューで共用)。
    //   page が空ならマニュアルのトップ。en はサイトルート、他言語は /<lang>/ 配下 (manualReadyCultures にない言語は en へ落とす)
    private static string manualUrl(string page)
    {
        var cur = Crystallography.SupportedCultures.Current.Name;
        var lang = Array.IndexOf(manualReadyCultures, cur) >= 0 ? cur : "en";
        //旧 (static-i18n 移行前・en も /en/ 配下だった): $"https://seto77.github.io/IPAnalyzer/{lang}/{page}/" // 261125Cl 変更: 引数名に合わせた (旧: {f.HelpPage})
        return string.IsNullOrEmpty(page)
            ? (lang == "en" ? "https://seto77.github.io/IPAnalyzer/" : $"https://seto77.github.io/IPAnalyzer/{lang}/")
            : (lang == "en" ? $"https://seto77.github.io/IPAnalyzer/{page}/" : $"https://seto77.github.io/IPAnalyzer/{lang}/{page}/");
    }

    // 260625Cl 変更: english/japanese 二択固定 + ライブ切替(Language.Change) を廃止し、項目の Tag(CultureInfo 名) 駆動 +
    //   確認ダイアログ + 自動再起動方式へ (ReciPro/PDIndexer と統一)。ライブ切替は ApplyResources/コード側 Loc/フォント/
    //   AutoScale の全再適用が要り投資対効果が悪いため採らない。選択カルチャを CurrentUICulture へ入れて Registry(Write) で
    //   保存し、再起動後の ctor/Registry(Read) → SupportedCultures.Resolve が新言語を復元する既存経路に乗せる。
    // 旧:
    //   englishToolStripMenuItem.Checked = ((ToolStripMenuItem)sender).Name.Contains("english");
    //   japaneseToolStripMenuItem.Checked = !englishToolStripMenuItem.Checked;
    //   Thread.CurrentThread.CurrentUICulture = englishToolStripMenuItem.Checked ? new System.Globalization.CultureInfo("en") : new System.Globalization.CultureInfo("ja");
    //   Language.Change(this);
    private void languageToolStripMenuItem_Click(object sender, EventArgs e)
    {
        var culture = Crystallography.SupportedCultures.Resolve(LanguageMenuItemCulture((ToolStripMenuItem)sender));

        // 既に現在の言語を選んだだけなら何もしない (再クリックでの無用な再起動を防ぐ)。
        if (culture.Name == Crystallography.SupportedCultures.Current.Name)
        {
            UpdateLanguageMenuChecks(culture.Name);
            return;
        }

        // 切替には再起動が要る (作業中の状態は失われる) ことを、まだ切り替わっていない現在の言語で確認する。
        var msg = Crystallography.Localization.Loc(
            en: $"Switching the display language to \"{culture.NativeName}\" requires restarting IPAnalyzer.\nUnsaved work will be lost. Restart now?",
            ja: $"表示言語を「{culture.NativeName}」に切り替えるには IPAnalyzer の再起動が必要です。\n保存していない作業は失われます。今すぐ再起動しますか？",
            de: $"Zum Umschalten der Anzeigesprache auf \"{culture.NativeName}\" muss IPAnalyzer neu gestartet werden.\nNicht gespeicherte Arbeit geht verloren. Jetzt neu starten?",
            fr: $"Le changement de langue d'affichage vers « {culture.NativeName} » nécessite le redémarrage d'IPAnalyzer.\nLe travail non enregistré sera perdu. Redémarrer maintenant ?",
            es: $"Cambiar el idioma de visualización a «{culture.NativeName}» requiere reiniciar IPAnalyzer.\nSe perderá el trabajo no guardado. ¿Reiniciar ahora?",
            pt: $"Alterar o idioma de exibição para \"{culture.NativeName}\" requer reiniciar o IPAnalyzer.\nO trabalho não salvo será perdido. Reiniciar agora?",
            it: $"Per cambiare la lingua di visualizzazione in \"{culture.NativeName}\" è necessario riavviare IPAnalyzer.\nIl lavoro non salvato andrà perso. Riavviare ora?",
            ru: $"Для смены языка интерфейса на «{culture.NativeName}» требуется перезапуск IPAnalyzer.\nНесохранённая работа будет потеряна. Перезапустить сейчас?",
            zhHans: $"将显示语言切换为\"{culture.NativeName}\"需要重启 IPAnalyzer。\n未保存的工作将丢失。现在重启吗？",
            zhHant: $"將顯示語言切換為「{culture.NativeName}」需要重新啟動 IPAnalyzer。\n未儲存的工作將遺失。現在重新啟動嗎？",
            ko: $"표시 언어를 \"{culture.NativeName}\"(으)로 전환하려면 IPAnalyzer를 다시 시작해야 합니다.\n저장하지 않은 작업은 손실됩니다. 지금 다시 시작하시겠습니까?");
        if (MessageBox.Show(this, msg, Crystallography.Localization.Loc(en: "Change language", ja: "言語の変更", de: "Sprache ändern", fr: "Changer de langue", es: "Cambiar idioma", pt: "Alterar idioma", it: "Cambia lingua", ru: "Сменить язык", zhHans: "更改语言", zhHant: "變更語言", ko: "언어 변경"),
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
        {
            // キャンセル: メニューのチェックを現在の言語へ戻す (新言語に先走ってチェックされたままにしない)。
            UpdateLanguageMenuChecks(Crystallography.SupportedCultures.Current.Name);
            return;
        }

        Thread.CurrentThread.CurrentUICulture = new System.Globalization.CultureInfo(culture.Name);
        UpdateLanguageMenuChecks(culture.Name);
        RestartApplicationForLanguageChange();
    }

    // 260625Cl 追加: 言語切替のために自分自身を再起動する (ReciPro/FormMain と同方式)。
    //   FormClosing→Registry(Write) 頼みだと終了後に新プロセスが起動しない環境があったため、先に言語値を保存し
    //   新プロセスを起動してから Close() する。CurrentUICulture は呼び出し側で既に新言語へ切替済み。
    private void RestartApplicationForLanguageChange()
    {
        Registry(Reg.Mode.Write); // 新プロセスが起動直後に新言語を読めるよう、FormClosing を待たず言語値を先行保存

        var startInfo = new ProcessStartInfo
        {
            FileName = !string.IsNullOrEmpty(Application.ExecutablePath) ? Application.ExecutablePath : Environment.ProcessPath,
            WorkingDirectory = Environment.CurrentDirectory,
            UseShellExecute = true,
        };

        try
        {
            if (Process.Start(startInfo) == null)
                throw new InvalidOperationException("Process.Start returned null.");
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,
                Crystallography.Localization.Loc(
                    en: $"Failed to restart IPAnalyzer.\n{ex.Message}",
                    ja: $"IPAnalyzer の再起動に失敗しました。\n{ex.Message}",
                    de: $"Neustart von IPAnalyzer fehlgeschlagen.\n{ex.Message}",
                    fr: $"Échec du redémarrage d'IPAnalyzer.\n{ex.Message}",
                    es: $"Error al reiniciar IPAnalyzer.\n{ex.Message}",
                    pt: $"Falha ao reiniciar o IPAnalyzer.\n{ex.Message}",
                    it: $"Riavvio di IPAnalyzer non riuscito.\n{ex.Message}",
                    ru: $"Не удалось перезапустить IPAnalyzer.\n{ex.Message}",
                    zhHans: $"重启 IPAnalyzer 失败。\n{ex.Message}",
                    zhHant: $"重新啟動 IPAnalyzer 失敗。\n{ex.Message}",
                    ko: $"IPAnalyzer 다시 시작에 실패했습니다.\n{ex.Message}"),
                Crystallography.Localization.Loc(en: "Change language", ja: "言語の変更", de: "Sprache ändern", fr: "Changer de langue", es: "Cambiar idioma", pt: "Alterar idioma", it: "Cambia lingua", ru: "Сменить язык", zhHans: "更改语言", zhHant: "變更語言", ko: "언어 변경"),
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        Close();
    }

    // 260625Cl 追加: 言語メニュー各項目のチェックを現在カルチャに合わせて更新する (Load 時と切替時で共用)。
    private void UpdateLanguageMenuChecks(string currentName)
    {
        foreach (ToolStripItem it in languageToolStripMenuItem.DropDownItems)
            if (it is ToolStripMenuItem mi)
                mi.Checked = LanguageMenuItemCulture(mi) == currentName;
    }

    // 260625Cl 追加: 言語メニュー項目を中央 allow-list (SupportedCultures) から動的生成する。
    //   Released かつ IPAnalyzer が公開可 (releasedCulturesInIPA) の言語だけを自言語表記 (NativeName) で並べ、
    //   Tag に CultureInfo 名を入れて Tag 駆動の切替/チェック更新に乗せる。
    //   → 言語を増やすときは SupportedCultures で Released=true + releasedCulturesInIPA へ追加するだけ (Designer 編集不要)。
    private void PopulateLanguageMenu()
    {
        languageToolStripMenuItem.DropDownItems.Clear();
        foreach (var c in Crystallography.SupportedCultures.All)
        {
            if (!c.Released || Array.IndexOf(releasedCulturesInIPA, c.Name) < 0)
                continue;
            var item = new ToolStripMenuItem(c.NativeName) { Tag = c.Name, Name = c.Name + "ToolStripMenuItem" };
            item.Click += languageToolStripMenuItem_Click;
            languageToolStripMenuItem.DropDownItems.Add(item);
        }
    }

    // 260625Cl 追加: 言語メニュー項目が表すカルチャ名。PopulateLanguageMenu が生成する項目は Tag を必ず持つ。
    //   Name からの english/japanese 解決は旧 Designer 項目向けの後方互換。
    private static string LanguageMenuItemCulture(ToolStripMenuItem item)
        => (item.Tag as string) ?? (item.Name.Contains("english") ? "en" : item.Name.Contains("japanese") ? "ja" : null);

    #endregion

    #region SetIntegralProperty パラメータをフォームから読み取り、IPのフィールドにセットする
    public void SetIntegralProperty()
    {
        try
        {
            IP.Camera = FormProperty.radioButtonFlatPanel.Checked ? IntegralProperty.CameraEnum.FlatPanel : IntegralProperty.CameraEnum.Gandolfi;
            IP.GandolfiRadius = FormProperty.numericBoxGandlfiRadius.Value;

            IP.SrcWidth = SrcImgSize.Width; ;//ソース画像の幅
            IP.SrcHeight = SrcImgSize.Height; ;//ソース画像の高さ
            IP.CenterX = FormProperty.numericBoxDirectSpotPositionX.Value;//センターのx位置
            IP.CenterY = FormProperty.numericBoxDirectSpotPositionY.Value;//センターのy位置
            IP.PixSizeX = FormProperty.numericBoxPixelSizeX.Value;
            IP.PixSizeY = FormProperty.numericBoxPixelSizeY.Value;//ピクセルサイズ
            IP.ksi = FormProperty.numericBoxPixelKsi.RadianValue;

            IP.SpericalRadiusInverse = FormProperty.numericBoxSphericalCorections.Value / 1000;

            IP.WaveLength = FormProperty.WaveLength;

            //IP.ThresholdMax = (int)FormProperty.numericUpDownThresholdOfIntensityMax.Value; // 261130Cl 変更前
            //IP.ThresholdMin = (int)FormProperty.numericUpDownThresholdOfIntensityMin.Value;
            // 261130Cl 変更: 入力欄の上限 (100 億) は int を超えるので、変換で例外になり、ここより後の条件が設定されなかった (マスクの判定は入力欄の値を直接使う)
            IP.ThresholdMax = (int)Math.Clamp(FormProperty.numericUpDownThresholdOfIntensityMax.Value, int.MinValue, int.MaxValue);
            IP.ThresholdMin = (int)Math.Clamp(FormProperty.numericUpDownThresholdOfIntensityMin.Value, int.MinValue, int.MaxValue);

            IP.Edge = (int)FormProperty.numericUpDownEdge.Value;
            IP.DoesExcludeEdge = FormProperty.checkBoxMaskEdge.Checked;

            IP.ConcentricMode = FormProperty.radioButtonConcentric.Checked;



            if (IP.ConcentricMode)
            {//コンセントリックモードのとき
                if (FormProperty.radioButtonConcentricAngle.Checked)
                {
                    IP.StartAngle = (double)(FormProperty.numericBoxConcentricStart.Value) * Math.PI / 180.0;
                    IP.EndAngle = (double)FormProperty.numericBoxConcentricEnd.Value * Math.PI / 180.0; ;
                    IP.StepAngle = (double)FormProperty.numericBoxConcentricStep.Value * Math.PI / 180.0; ;
                    IP.Mode = HorizontalAxis.Angle;
                }
                else if (FormProperty.radioButtonConcentricLength.Checked)
                {
                    IP.StartLength = FormProperty.numericBoxConcentricStart.Value;
                    IP.EndLength = FormProperty.numericBoxConcentricEnd.Value;
                    IP.StepLength = FormProperty.numericBoxConcentricStep.Value;
                    IP.Mode = HorizontalAxis.Length;
                }
                else
                {
                    IP.StartDspacing = FormProperty.numericBoxConcentricStart.Value / 10.0;
                    IP.EndDspacing = FormProperty.numericBoxConcentricEnd.Value / 10.0;//角度もしくはピクセルの上限値、下限値
                    IP.StepDspacing = FormProperty.numericBoxConcentricStep.Value / 10.0;//角度もしくはピクセルのステップ
                    IP.Mode = HorizontalAxis.d;
                }
            }
            else
            {//ラディアルモードのとき
                if (FormProperty.radioButtonRadialAngle.Checked)
                {
                    IP.RadialRadiusAngle = FormProperty.numericBoxRadialRadius.Value * Math.PI / 180.0;
                    IP.RadialRadiusAngleRange = FormProperty.numericBoxRadialRange.Value * Math.PI / 180.0;
                    IP.Mode = HorizontalAxis.Angle;
                }
                else
                {
                    IP.RadialRadiusDspacing = FormProperty.numericBoxRadialRadius.Value / 10.0;
                    IP.RadialRadiusDspacingRange = FormProperty.numericBoxRadialRange.Value / 10.0;
                    IP.Mode = HorizontalAxis.d;
                }
                IP.RadialSectorAngle = FormProperty.numericBoxRadialStep.Value;
            }


            // 261130Cl 追加: Gandolfi の同心円積分は常に 2θ で計算するので、長さ・d の単位が選ばれていても、角度の条件と横軸にそろえる
            //   (以前は、前回の角度の範囲で計算した結果に、長さ・d の単位が付いていた)
            if (IP.Camera == IntegralProperty.CameraEnum.Gandolfi && IP.ConcentricMode && IP.Mode != HorizontalAxis.Angle)
            {
                IP.StartAngle = FormProperty.StartAngle / 180 * Math.PI;
                IP.EndAngle = FormProperty.EndAngle / 180 * Math.PI;
                IP.StepAngle = FormProperty.StepAngle / 180 * Math.PI;
                IP.Mode = HorizontalAxis.Angle;
            }

            IP.FilmDistance = FormProperty.CameraLength1;//カメラ長
            IP.phi = FormProperty.numericBoxTiltPhi.RadianValue; //IPの角度Tilt
            IP.tau = FormProperty.numericBoxTiltTau.RadianValue; ;//IPの角度Azumuth;

            IP.IsRectangle = FormProperty.radioButtonRectangle.Checked;//RectangleかSectorか 260712Cl 条件をそのまま代入

            //Rectangleモードのとき
            IP.IsFull = (string)FormProperty.comboBoxRectangleDirection.SelectedItem == "Full"; //260712Cl 条件をそのまま代入
            IP.RectangleBand = (double)FormProperty.numericUpDownRectangleBand.Value;//バンドの太さ
            IP.RectangleAngle = (double)FormProperty.numericUpDownRectangleAngle.Value * Math.PI / 180.0; //角度
            IP.RectangleIsBothSide = FormProperty.checkBoxRectangleIsBothSide.Checked;//半直線かどうか 
            //Sectorモードのとき
            IP.SectorStartAngle = (double)FormProperty.numericUpDownSectorStartAngle.Value * Math.PI / 180.0; //開始角度
            IP.SectorEndAngle = (double)FormProperty.numericUpDownSectorEndAngle.Value * Math.PI / 180.0; ;//終了角度

            IP.IsBraggBrentanoMode = FormProperty.radioButtonBraggBrentano.Checked;
        }
        catch
        {
            MessageBox.Show(Crystallography.Localization.Loc(en: "Some items are not entered correctly.", ja: "適切に入力されていない項目があります", de: "Einige Felder sind nicht korrekt ausgefüllt.", fr: "Certains éléments ne sont pas saisis correctement.", es: "Algunos elementos no se han introducido correctamente.", pt: "Alguns itens não foram inseridos corretamente.", it: "Alcuni elementi non sono inseriti correttamente.", ru: "Некоторые поля заполнены неверно.", zhHans: "部分项目输入不正确。", zhHant: "部分項目未正確輸入。", ko: "일부 항목이 올바르게 입력되지 않았습니다.")); // 260625Cl Loc化 (英日混在→en正規化)
            return;
        }
        Ring.IP = IP;
    }

    #endregion

    #region Backgroundボタン 関連
    private void resetBackgroundToolStripMenuItem_Click(object sender, EventArgs e)
    {
        Draw();
    }

    public void toolStripSplitButtonBackground_ButtonClick(object sender, EventArgs e)
    {
        if (!IsImageReady) return;
        SetIntegralProperty();
        //260712Cl 未使用の upper/lower (計算結果は未使用で Convert.ToDouble の例外だけを入力検証に使っていた) を TryParse に置換
        if (!double.TryParse(toolStripComboBoxBackgroundUpper.Text, out _) ||
            !double.TryParse(toolStripComboBoxBackgroundLower.Text, out _))
            return;
        Draw();

    }

    #endregion

    #region FindCenterボタン関連
    //
    public void toolStripSplitButtonFindCenter_ButtonClick(object sender, EventArgs e)
    {
        if (!IsImageReady) return;

        sw.Restart();
        if (!FormDrawRing.Visible)//通常モードの時
        {
            toolStripSplitButtonFindCenter.Enabled = false;
            //260712Cl 早期return/例外時もボタンを復帰させるため try/finally 化。無意味な for(i<1) ループは削除
            try
            {
                SetIntegralProperty();
                if (IP.CenterX < 0 || IP.CenterX > IP.SrcWidth || IP.CenterY < 0 || IP.CenterY > IP.SrcHeight)
                    return;

                PointD center = Ring.FindCenter(IP, (int)FormProperty.numericBoxFindCenterSearchArea.Value, FormProperty.checkBoxExcludeMaskedPixels.Checked ? Ring.IsSpots : null);
                FormProperty.DirectSpotPosition = center;
            }
            finally { toolStripSplitButtonFindCenter.Enabled = true; }
            this.toolStripStatusLabel.Text = Crystallography.Localization.Loc(en: "Calculating Time (Find Center):  ", ja: "計算時間 (中心検出):  ", de: "Berechnungszeit (Zentrum finden):  ", fr: "Temps de calcul (Rechercher le centre) :  ", es: "Tiempo de cálculo (Buscar centro):  ", pt: "Tempo de cálculo (Encontrar centro):  ", it: "Tempo di calcolo (Trova centro):  ", ru: "Время вычисления (Поиск центра):  ", zhHans: "计算时间（查找中心）：  ", zhHant: "計算時間 (尋找中心):  ", ko: "계산 시간 (Find Center):  ") + (sw.ElapsedMilliseconds).ToString() + "ms";

            FormProperty.ImageTypeParameters[(int)Ring.ImageType].CenterPosX = FormProperty.DirectSpotPosition.X;
            FormProperty.ImageTypeParameters[(int)Ring.ImageType].CenterPosY = FormProperty.DirectSpotPosition.Y;

            if (FormFindParameter.Visible)
            {

                if (FormFindParameter.textBoxPrimaryFileName.Text.EndsWith(FileName) && (!SequentialImageMode || FormSequentialImage.SelectedIndex == FormFindParameter.numericBoxPrimaryImageNum.ValueInteger))
                {
                    FormFindParameter.numericalTextBoxPrimaryCenterPositionX.Text = FormProperty.DirectSpotPosition.X.ToString("f8");
                    FormFindParameter.numericTextBoxPrimaryCenterPositionY.Text = FormProperty.DirectSpotPosition.Y.ToString("f8");
                }
                else
                {
                    FormFindParameter.numericTextBoxSecondaryCenterPositionX.Text = FormProperty.DirectSpotPosition.X.ToString("f8");
                    FormFindParameter.numericTextBoxSecondaryCenterPositionY.Text = FormProperty.DirectSpotPosition.Y.ToString("f8");
                }
            }
        }
        else if (FormDrawRing.Visible && FormDrawRing.R > 0)//デバイリングから、中心位置を検索する時
        {
            bool enabledBefore = this.Enabled; // 261130Cl 追加
            this.Enabled = false;
            // 261130Cl 追加: 探索のために変える積分領域を覚えておき、例外が出ても必ず戻す。途中の状態で切り開きを作り直さない
            bool wasRectangle = FormProperty.radioButtonRectangle.Checked, wasRadial = FormProperty.radioButtonRadial.Checked, wasSkip = Skip, wasEnabled = enabledBefore;
            var wasUnit = FormProperty.radioButtonConcentricLength.Checked ? FormProperty.radioButtonConcentricLength : FormProperty.radioButtonConcentricDspacing.Checked ? FormProperty.radioButtonConcentricDspacing : FormProperty.radioButtonConcentricAngle;
            decimal sectorStart = FormProperty.numericUpDownSectorStartAngle.Value, sectorEnd = FormProperty.numericUpDownSectorEndAngle.Value;
            double? rangeStart = null, rangeEnd = null;
            unrollSuspend++;
            try {
            tabControl1.SelectedIndex = 1;
            FormProperty.radioButtonConcentric.Checked = true;
            FormProperty.radioButtonConcentricAngle.Checked = true;
            var concentricStart = FormProperty.numericBoxConcentricStart.Value;
            var concentricEnd = FormProperty.numericBoxConcentricEnd.Value;
            (rangeStart, rangeEnd) = (concentricStart, concentricEnd); // 261130Cl 追加

            var fittingRange = FormProperty.numericBoxFindCenterPeakFittingRange.Value;
            FormProperty.numericBoxConcentricStart.Value = FormDrawRing.TwoTheta / Math.PI * 180 - fittingRange * 5;
            FormProperty.numericBoxConcentricEnd.Value = FormDrawRing.TwoTheta / Math.PI * 180 + fittingRange * 5;

            var pf = new PeakFunction(FormDrawRing.TwoTheta / Math.PI * 180, fittingRange / 2, fittingRange, PeakFunctionForm.PseudoVoigt);
            FormProperty.radioButtonSector.Checked = true;
            for (int n = 0; n < 3; n++)
            {
                var pts = new List<PointD>();
                var angleStep = 20;
                for (int i = 0; i < 360 / angleStep; i++)
                {
                    Skip = true;
                    FormProperty.numericUpDownSectorStartAngle.Value = angleStep * i - angleStep / 2;
                    Skip = false;
                    FormProperty.numericUpDownSectorEndAngle.Value = angleStep * i + angleStep / 2;
                    var profile = Ring.GetProfile(IP);

                    FittingPeak.FitPeakThread(profile.Pt, true, 0, ref pf);

                    graphControlProfile.Profile = profile;
                    graphControlProfile.Peaks = [pf];
                    if (!double.IsNaN(pf.X) && pf.X != 0)
                        //pts.Add(new PointD( // 261130Cl 変更前 (3 行)
                        //    IP.FilmDistance * Math.Tan(Math.PI / 180 * pf.X) * Math.Sin(Math.PI / 180 * angleStep * i),
                        //    -IP.FilmDistance * Math.Tan(Math.PI / 180 * pf.X) * Math.Cos(Math.PI / 180 * angleStep * i)));
                    {
                        // 261130Cl 修正 (issue #11): 扇形は χ の設定 (基準方向・回転) に従うので、点の方位も同じ設定で求める。
                        //   以前は常に「上が 0・時計回り」とみなしていて、既定 (右・時計回り) を含むほかの設定では中心が違う方向へ動いた
                        var (sinA, cosA) = Math.SinCos(Ring.ChiToAzimuth(Math.PI / 180 * angleStep * i));
                        var radius = IP.FilmDistance * Math.Tan(Math.PI / 180 * pf.X);
                        pts.Add(new PointD(radius * cosA, radius * sinA));
                    }
                    Application.DoEvents();
                }

                var centerOffset = Geometry.GetEllipseCenter([.. pts]);
                if (double.IsNaN(centerOffset.X))
                    break;
                double centerX = centerOffset.X / IP.PixSizeX + IP.CenterX;
                double centerY = centerOffset.Y / IP.PixSizeY + IP.CenterY;
                FormProperty.DirectSpotPosition = new PointD(centerX, centerY);
            }

            //FormProperty.radioButtonRectangle.Checked = true; // 261130Cl 変更前 (4 行、下の finally へ)
            //FormProperty.numericBoxConcentricStart.Value = concentricStart;
            //FormProperty.numericBoxConcentricEnd.Value = concentricEnd;
            //this.Enabled = true;
            }
            finally // 261130Cl 追加: 積分の範囲と領域を元に戻す (以前は領域が矩形に変わったまま残り、例外が出ると画面が無効のままだった)
            {
                try
                {
                    Skip = true;
                    FormProperty.numericUpDownSectorStartAngle.Value = sectorStart;
                    FormProperty.numericUpDownSectorEndAngle.Value = sectorEnd;
                    if (wasRectangle) FormProperty.radioButtonRectangle.Checked = true;
                    if (rangeStart != null) FormProperty.numericBoxConcentricStart.Value = rangeStart.Value;
                    if (rangeEnd != null) FormProperty.numericBoxConcentricEnd.Value = rangeEnd.Value;
                    //積分の種別と横軸の単位も戻す (「積分前に中心検索」のとき、本番の積分まで同心円・角度に変わっていた)
                    wasUnit.Checked = true;
                    if (wasRadial) FormProperty.radioButtonRadial.Checked = true;
                }
                finally
                {
                    Skip = wasSkip;
                    this.Enabled = wasEnabled;
                    unrollSuspend--;
                }
                IntegralArea_Changed(this, EventArgs.Empty);
            }
            Draw();
        }
    }

    private void toolStripButtonFixCenter_Click(object sender, EventArgs e)
    {
        FormProperty.checkBoxFixCenter.Checked = !FormProperty.checkBoxFixCenter.Checked;
    }

    private void toolStripButtonFixCenter_CheckedChanged(object sender, EventArgs e)
    {
        if (toolStripButtonFixCenter.Checked)
        {
            toolStripButtonFixCenter.ForeColor = Color.Red;
            toolStripSplitButtonFindCenter.Enabled = false;
        }
        else
        {
            toolStripButtonFixCenter.ForeColor = Color.Gray;
            toolStripSplitButtonFindCenter.Enabled = true;

        }
    }


    #endregion

    #region FindSpotsボタン関連
    public void toolStripSplitButtonMaskSpots_ButtonClick(object sender, EventArgs e)
    {
        MaskSpots();
    }

    public void MaskSpots()
    {
        if (!IsImageReady) return;

        this.Cursor = Cursors.WaitCursor;
        toolStripSplitButtonMaskSpots.Enabled = false;
        int d = Environment.TickCount;
        SetIntegralProperty();
        Ring.FindSpots(IP, (double)FormProperty.numericUpDownFindSpotsDeviation.Value);
        RequestUnroll(); // 261130Cl 追加
        Draw();
        this.Cursor = Cursors.Default;
        toolStripSplitButtonMaskSpots.Enabled = true;
        this.toolStripStatusLabel.Text = Crystallography.Localization.Loc(en: "Calculating Time (Find Spots):  ", ja: "計算時間 (スポット検出):  ", de: "Berechnungszeit (Spots finden):  ", fr: "Temps de calcul (Rechercher les taches) :  ", es: "Tiempo de cálculo (Buscar puntos):  ", pt: "Tempo de cálculo (Encontrar pontos):  ", it: "Tempo di calcolo (Trova spot):  ", ru: "Время вычисления (Поиск рефлексов):  ", zhHans: "计算时间（查找斑点）：  ", zhHant: "計算時間 (尋找斑點):  ", ko: "계산 시간 (Find Spots):  ") + (Environment.TickCount - d).ToString() + "ms";


    }

    #endregion

    #region Maskボタン関連
    //ClearSpotsボタン
    public void toolStripMenuItemClearSpots_Click(object sender, EventArgs e)
    {
        ClearMask();
    }

    public void ClearMask()
    {
        if (!IsImageReady) return;
        Array.Clear(Ring.IsSpots); //260712Cl 逐次代入を一括クリア化

        RequestUnroll(); // 261130Cl 追加
        Draw();
    }

    private void inverseMaskToolStripMenuItem_Click(object sender, EventArgs e)
    {
        InvertMask();
    }

    public void InvertMask()
    {
        if (!IsImageReady) return;
        for (int i = 0; i < Ring.IsSpots.Length; i++)
            Ring.IsSpots[i] = !Ring.IsSpots[i];
        RequestUnroll(); // 261130Cl 追加
        Draw();
    }

    private void toolStripMenuItemMaskAll_Click(object sender, EventArgs e)
    {
        MaskAll();
    }

    public void MaskAll()
    {
        if (!IsImageReady) return;
        Array.Fill(Ring.IsSpots, true); //260712Cl 逐次代入を一括フィル化
        RequestUnroll(); // 261130Cl 追加
        Draw();
    }

    //マニュアルモードボタンがクリックされた時の反応
    private void toolStripButtonManualSpotMode_Click(object sender, EventArgs e)
    {
        FormProperty.Visible = !toolStripButtonManualSpotMode.Checked;
        toolStripButtonManualSpotMode.Checked = !toolStripButtonManualSpotMode.Checked;
    }

    //マニュアルモードボタンのチェック状態が変更したとき
    private void toolStripButtonManualSpotMode_CheckedChanged(object sender, EventArgs e)
    {
        toolStripComboBoxManualSpotSize.Visible = toolStripButtonManualSpotMode.Checked && FormProperty.radioButtonManualSpot.Checked;

        if (toolStripButtonManualSpotMode.Checked)
        {
            toolStripButtonManualSpotMode.ForeColor = Color.Red;
            toolStripSplitButtonMaskSpots.Enabled = false;
            FormProperty.tabControl.SelectedIndex = 4;
            FormProperty.checkBoxManualMaskMode.Checked = true;
        }
        else
        {
            toolStripButtonManualSpotMode.ForeColor = Color.Gray;
            toolStripSplitButtonMaskSpots.Enabled = true;
            FormProperty.checkBoxManualMaskMode.Checked = false;
        }
    }

    private void toolStripComboBoxManualSpotSize_TextChanged(object sender, EventArgs e)
    {
        if (FormProperty.textBoxManualSpotSize.Text != toolStripComboBoxManualSpotSize.Text)
            FormProperty.textBoxManualSpotSize.Text = toolStripComboBoxManualSpotSize.Text;
    }

    #endregion

    #region Get Profileボタン関連
    private void toolStripMenuItemAngleSetting_Click(object sender, EventArgs e)
    {
        FormProperty.Visible = true;
        FormProperty.tabControl.SelectedIndex = 3;
    }

    private void toolStripMenuItemConcenctricIntegration_Click(object sender, EventArgs e)
    {
        FormProperty.Visible = true;
        FormProperty.radioButtonConcentric.Checked = true;
        FormProperty.tabControl.SelectedIndex = 3;
        FormProperty.Visible = true;
    }

    private void toolStripMenuItemRadialIntegration_Click(object sender, EventArgs e)
    {
        FormProperty.radioButtonRadial.Checked = true;
        FormProperty.tabControl.SelectedIndex = 3;
        FormProperty.Visible = true;
    }
    public void toolStripSplitButtonGetProfileButtonClick(object sender, EventArgs e) => GetProfile();
    public void GetProfile(string fileName = "")
    {
        if (!IsImageReady) return;
        Cursor = Cursors.WaitCursor;
        toolStripSplitButtonGetProfile.Enabled = false;
        SetIntegralProperty();

        // 261124Cl 追加 (C16, 作者判断 2026-11-24 推奨案 A): 方位角分割解析の扇形ごとのプロファイル (Ring.GetConcenrticProfilesBySector) は常に 2θ で
        //   計算されるが、全体 (-whole) は今の設定 (Radial・d 値なども) で計算されるので、横軸が食い違っていた。
        //   同心円積分 (Concentric) かつ横軸が角度 (2θ) のときだけ実行し、それ以外は知らせて中止する (中心検索・スポット検出の前に判定する)
        if (toolStripMenuItemAzimuthalDivisionAnalysis.Checked && !(IP.ConcentricMode && IP.Mode == HorizontalAxis.Angle))
        {
            MessageBox.Show(Crystallography.Localization.Loc(
                en: "Azimuthal Division Analysis can be run only with 'Concentric integration' and the 'Angle' (2θ) x-axis, because the sector profiles are always calculated in 2θ.\nThe analysis was not run. Choose 'Concentric integration' and 'Angle', or turn off Azimuthal Division Analysis.",
                ja: "方位角分割解析は、「散乱角(2θ)積算」で横軸が「角度」のときだけ実行できます (扇形ごとのプロファイルは常に 2θ で計算されるため)。\n解析は実行されていません。「散乱角(2θ)積算」と「角度」を選ぶか、方位角分割解析をオフにしてください。",
                de: "Die Azimutale Unterteilungsanalyse kann nur mit \"Konzentrische Integration\" und der x-Achse \"Winkel\" (2θ) ausgeführt werden, da die Sektorprofile immer in 2θ berechnet werden.\nDie Analyse wurde nicht ausgeführt. Wählen Sie \"Konzentrische Integration\" und \"Winkel\" oder schalten Sie die Azimutale Unterteilungsanalyse aus.",
                fr: "L'Analyse par division azimutale ne peut être exécutée qu'avec « Intégration concentrique » et l'axe x « Angle » (2θ), car les profils par secteur sont toujours calculés en 2θ.\nL'analyse n'a pas été exécutée. Choisissez « Intégration concentrique » et « Angle », ou désactivez l'Analyse par division azimutale.",
                es: "El Análisis de división azimutal solo se puede ejecutar con 'Integración concéntrica' y el eje x en 'Ángulo' (2θ), porque los perfiles por sector siempre se calculan en 2θ.\nEl análisis no se ha ejecutado. Elija 'Integración concéntrica' y 'Ángulo', o desactive el Análisis de división azimutal.",
                pt: "A Análise de divisão azimutal só pode ser executada com 'Integração concêntrica' e o eixo x em 'Ângulo' (2θ), pois os perfis por setor são sempre calculados em 2θ.\nA análise não foi executada. Escolha 'Integração concêntrica' e 'Ângulo', ou desative a Análise de divisão azimutal.",
                it: "L'Analisi a divisione azimutale può essere eseguita solo con 'Integrazione concentrica' e l'asse x su 'Angolo' (2θ), perché i profili per settore sono sempre calcolati in 2θ.\nL'analisi non è stata eseguita. Scegli 'Integrazione concentrica' e 'Angolo', oppure disattiva l'Analisi a divisione azimutale.",
                ru: "«Анализ с азимутальным делением» можно выполнить только при «Концентрическое интегрирование» и оси x «Угол» (2θ), так как профили по секторам всегда вычисляются в 2θ.\nАнализ не выполнен. Выберите «Концентрическое интегрирование» и «Угол» или отключите «Анализ с азимутальным делением».",
                zhHans: "“方位角分割分析”仅能在“同心积分”且 x 轴为“角度”(2θ) 时执行，因为各扇区的图谱始终按 2θ 计算。\n分析未执行。请选择“同心积分”和“角度”，或关闭“方位角分割分析”。",
                zhHant: "「方位角分割分析」僅能在「同心積分」且 x 軸為「角度」(2θ) 時執行，因為各扇區的圖譜一律以 2θ 計算。\n分析未執行。請選擇「同心積分」和「角度」，或關閉「方位角分割分析」。",
                ko: "'방위각 분할 분석'은 '동심 적분'에서 x축이 '각도'(2θ)일 때만 실행할 수 있습니다. 섹터별 프로파일은 항상 2θ로 계산되기 때문입니다.\n분석이 실행되지 않았습니다. '동심 적분'과 '각도'를 선택하거나 '방위각 분할 분석'을 끄십시오."),
                toolStripMenuItemAzimuthalDivisionAnalysis.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            Cursor = Cursors.Default;
            toolStripSplitButtonGetProfile.Enabled = true;
            return;
        }

        sw.Restart();

        //パラメータをイメージ種ごとに保存
        FormProperty.SaveParameterForEachImageType(Ring.ImageType);

        //中心位置検索の必要があれば
        if (findCenterBeforeGetProfileToolStripMenuItem.Checked && !toolStripButtonFixCenter.Checked) //260712Cl == true/== false を除去
        {
            FormProperty.SkipEvent = true;
            toolStripSplitButtonFindCenter_ButtonClick(this, EventArgs.Empty);
            FormProperty.SkipEvent = false;
            toolStripSplitButtonFindCenter_ButtonClick(this, EventArgs.Empty);
        }
        //スポット検出の必要があれば
        if (maskSpotsBeforeGetProfileToolStripMenuItem.Checked && !toolStripButtonManualSpotMode.Checked) //260712Cl == true/== false を除去
            toolStripSplitButtonMaskSpots_ButtonClick(this, EventArgs.Empty);

        // 261105Cl 削除: 横軸モードは SetIntegralProperty() が Concentric/Radial と各単位のラジオボタンから決める (Length・Radial 側も含む)。
        //   この行は Concentric の「角度」ボタンだけを見て Angle/d に上書きしていた (Length が d になり、Radial も Concentric 側のボタンに従う)。
        //   2019 年の初版からあり (2023 の 307fc48 で if/else を三項演算子にしただけ)、直後の SetMask() → SetIntegralProperty() で毎回上書き
        //   し直されるので実害は出ていなかったが、SetIntegralProperty() の決定と食い違う誤った代入なので外す。
        //IP.Mode = FormProperty.radioButtonConcentricAngle.Checked ? HorizontalAxis.Angle : HorizontalAxis.d; // 261105Cl 削除
        // 261130Cl 追加: 方位角分割解析は全周の矩形 (Full) で計算するので、終わったら元の領域の指定に戻す
        bool wasRectangleRegion = FormProperty.radioButtonRectangle.Checked;
        int rectangleDirection = FormProperty.comboBoxRectangleDirection.SelectedIndex;
        decimal rectangleAngle = FormProperty.numericUpDownRectangleAngle.Value;
        bool rectangleBothSide = FormProperty.checkBoxRectangleIsBothSide.Checked;
        unrollSuspend++; // 261130Cl 追加: 連番のループの途中で切り開きの表示を作り直さない
        try
        {
            toolStripSplitButtonGetProfile.Enabled = false;
            var dpList = new List<DiffractionProfile2>();
            var azimuthalDivMode = toolStripMenuItemAzimuthalDivisionAnalysis.Checked;

            //通常積分モード
            if (!azimuthalDivMode)
            {
                SetMask();
                var diffractionProfile = new DiffractionProfile2
                {
                    Mode = FormProperty.radioButtonConcentric.Checked ? DiffractionProfileMode.Concentric : DiffractionProfileMode.Radial,
                };
                diffractionProfile.SrcProperty.AxisMode = IP.Mode;
                if (diffractionProfile.SrcProperty.AxisMode == HorizontalAxis.d)
                    diffractionProfile.SrcProperty.DspacingUnit = LengthUnitEnum.Angstrom;
                diffractionProfile.SrcProperty.WaveLength = IP.WaveLength;

                var targets = new int[] { -1 };

                if (toolStripButtonImageSequence.Enabled)
                {//シーケンシャルイメージモードの時の処理
                    if (toolStripMenuItemAllSequentialImages.Checked)
                        targets = [.. Enumerable.Range(0, FormSequentialImage.MaximumNumber)];
                    else if (toolStripMenuItemSelectedSequentialImages.Checked)
                        targets = FormSequentialImage.SelectedIndices;
                }

                for (int i = 0; i < targets.Length; i++)
                {

                    if (targets[0] != -1)
                    {//シーケンシャルイメージモードの時の処理
                        FormSequentialImage.SkipCalcFreq = i != targets.Length - 1;
                        FormSequentialImage.AverageMode = false;
                        FormSequentialImage.SelectedIndex = targets[i];
                        //if (Ring.ImageType == Ring.ImageTypeEnum.HDF5)
                        //    diffractionProfile.SrcProperty.WaveLength = UniversalConstants.Convert.EnergyToXrayWaveLength(Ring.SequentialImageEnergy[targets[i]]);
                        // 261124Cl 追加: HDF5 以外 (多ページ TIFF など) でもフレームごとのエネルギーがあれば、FormSequentialImage.SelectedIndex が波長欄に入れるのと同じ値を出力メタデータに入れる
                        //   (旧: HDF5 以外は開始時の IP.WaveLength のまま全フレームに付いていた)
                        //else if (Ring.SequentialImageEnergy != null && Ring.SequentialImageEnergy.Count == Ring.SequentialImageIntensities.Count)
                        //    diffractionProfile.SrcProperty.WaveLength = UniversalConstants.Convert.EnergyToXrayWaveLength(Ring.SequentialImageEnergy[targets[i]]); // 261125Cl 変更前
                        // 261125Cl 変更: 2 つの分岐の中身が同じなので 1 つの条件にまとめる (評価の順序・短絡は旧と同じ)
                        if (Ring.ImageType == Ring.ImageTypeEnum.HDF5
                            || (Ring.SequentialImageEnergy != null && Ring.SequentialImageEnergy.Count == Ring.SequentialImageIntensities.Count))
                        {
                            //diffractionProfile.SrcProperty.WaveLength = UniversalConstants.Convert.EnergyToXrayWaveLength(Ring.SequentialImageEnergy[targets[i]]); // 261125Cl 変更前
                            // 261125Cl 変更: 0 や負のエネルギーから求めた ±∞・負の波長は使わない (そのときは従来の値のまま。下の IP.WaveLength も同じ値になる)
                            var λ = UniversalConstants.Convert.EnergyToXrayWaveLength(Ring.SequentialImageEnergy[targets[i]]);
                            if (double.IsFinite(λ) && λ > 0)
                                diffractionProfile.SrcProperty.WaveLength = λ;
                        }
                        // 261124Cl 追加: 積分に使う IP.WaveLength もこのフレームの波長にする (作者判断 2026-11-24 /ask)。
                        //   SelectedIndex は波長欄 (FormProperty.WaveLength) を更新するが、IP は SetIntegralProperty() まで 1 フレーム前の値のままで、
                        //   d 値モードの積分に前のフレームの λ が使われていた。エネルギー情報が無い場合は開始時の IP.WaveLength のまま (従来どおり)
                        IP.WaveLength = diffractionProfile.SrcProperty.WaveLength;
                    }

                    if (toolStripButtonImageSequence.Enabled)
                        diffractionProfile.Name = FileName + "  " + FileNameSub;
                    else
                        diffractionProfile.Name = FileName;

                    //プロファイルを作成
                    diffractionProfile.SourceProfile = Ring.GetProfile(IP);

                    //必要であればKα2を除去
                    #region
                    // 261105Cl 変更: RemoveKalpha2 は横軸を 2θ[°] とみなすので、横軸が 2θ のとき (Concentric の角度モード) だけ適用する。
                    //   旧条件では d 値モードで親 (Kα1) ピークを d·λ2/λ1 でなく ≈d·λ1/λ2 側に取って逆向きに引き、Radial モードでは χ を 2θ とみなして引いていた。
                    //if (FormProperty.checkBoxTest.Checked) // 261105Cl 変更前
                    if (FormProperty.checkBoxTest.Checked && IP.ConcentricMode && IP.Mode == HorizontalAxis.Angle) // 261105Cl 変更
                    {
                        if (FormProperty.waveLengthControl.XrayWaveSourceElementNumber > 10 && FormProperty.waveLengthControl.XrayWaveSourceLine == XrayLine.Ka1)
                        {
                            var alpha1 = AtomStatic.CharacteristicXrayWavelength(FormProperty.waveLengthControl.XrayWaveSourceElementNumber, XrayLine.Ka1);
                            var alpha2 = AtomStatic.CharacteristicXrayWavelength(FormProperty.waveLengthControl.XrayWaveSourceElementNumber, XrayLine.Ka2);
                            var ratio = FormProperty.numericBoxTest.Value;
                            diffractionProfile.SourceProfile = DiffractionProfile2.RemoveKalpha2(diffractionProfile.SourceProfile, alpha1, alpha2, ratio);
                        }
                    }
                    #endregion

                    //必要であればUnrolledImageを作成
                    #region
                    //if (FormProperty.checkBoxSendUnrolledImageToPDIndexer.Checked) // 261130Cl 変更前
                    // 261130Cl 変更 (issue #11): PDIndexer は画像の左右の端をプロファイルの最初と最後の X に合わせて表示するので、横軸が 2θ のとき (同心円・角度) だけ添付する。
                    //   放射積分 (横軸は χ) や長さ・d では、2θ の画像が無関係な軸に重なっていた。1 点しか無いときは幅が決まらないので添付しない
                    if (FormProperty.checkBoxSendUnrolledImageToPDIndexer.Checked && IP.ConcentricMode && IP.Mode == HorizontalAxis.Angle && diffractionProfile.SourceProfile.Pt.Count > 1)
                    {
                        var chiDivision = 360;
                        diffractionProfile.ImageArray = Ring.GetUnrolledImageArray(IP, chiDivision, IP.StartAngle, IP.EndAngle, IP.StepAngle);
                        diffractionProfile.ImageScale = 1;
                        diffractionProfile.ImageWidth = diffractionProfile.ImageArray.Length / chiDivision;
                        diffractionProfile.ImageHeight = chiDivision;
                    }
                    else
                        diffractionProfile.ImageArray = null;
                    #endregion

                    dpList.Add((DiffractionProfile2)diffractionProfile.Clone());
                }
                graphControlProfile.Profile = diffractionProfile.SourceProfile;
                toolStripStatusLabel.Text = $"Calculating Time (Get Profile):  {sw.ElapsedMilliseconds} ms.";
            }
            else //LPOモードのとき
            {
                #region
                SetMask();
                FormProperty.radioButtonRectangle.Checked = true;
                FormProperty.comboBoxRectangleDirection.SelectedIndex = 0;

                var fn = FileName;
                if (toolStripButtonImageSequence.Enabled)
                    fn += "  " + FileNameSub;

                dpList.Add(new DiffractionProfile2
                {
                    SourceProfile = Ring.GetProfile(IP),
                    Name = fn + " -whole",
                    SrcProperty = new HorizontalAxisProperty(FormProperty.waveLengthControl.WaveSource, IP.WaveLength, AngleUnitEnum.Degree),
                    IsLPOmain = true,
                    IsLPOchild = false
                });

                //graphControlProfile.Profile = dpList[0].Profile; // 261130Cl 変更前 (Profile は変換後のプロファイルで、ここではまだ空)
                graphControlProfile.Profile = dpList[0].SourceProfile;

                //if (!int.TryParse(toolStripComboBoxAzimuthalDivisionNumber.Text, out int chiDiv)) // 261130Cl 変更前
                if (!int.TryParse(toolStripComboBoxAzimuthalDivisionNumber.Text, out int chiDiv) || chiDiv < 1 || chiDiv > 3600) // 261130Cl 変更: 0 以下や過大な分割数を除く
                    return;

                //アジマス方向に角度分割したプロファイル行列を一括で計算
                var profiles = Ring.GetConcenrticProfilesBySector(IP, chiDiv);

                for (int i = 0; i < profiles.Length; i++)
                {
                    dpList.Add(new DiffractionProfile2()
                    {
                        SourceProfile = profiles[i],
                        //Name = $"{fn} -{i * 360 / chiDiv:000}", // 261130Cl 変更前
                        // 261130Cl 変更: 360 を割り切らない分割数では、扇形の中心の χ を小数で書く (以前は切り捨てられ、別の扇形が同じ名前になってファイルが上書きされた)
                        Name = $"{fn} -{(360 % chiDiv == 0 ? $"{i * 360 / chiDiv:000}" : (i * 360.0 / chiDiv).ToString("000.###", System.Globalization.CultureInfo.InvariantCulture))}",
                        SrcProperty = new HorizontalAxisProperty(FormProperty.waveLengthControl.WaveSource, IP.WaveLength, AngleUnitEnum.Degree),
                        IsLPOmain = false,
                        IsLPOchild = true,
                    });
                }
                toolStripStatusLabel.Text = $"Calculating Time (Get Profiles by Sector):  {sw.ElapsedMilliseconds} ms.";
                #endregion
            }

            //ファイル保存
            if (FormProperty.checkBoxSaveFile.Checked)
                SaveProfile(dpList, fileName);

            //PDindexerへの送信
            if (FormProperty.checkBoxSendProfileToPDIndexer.Checked)
            {
                //260712Cl 未使用の result 変数と、using と重複する finally { mutex.Close(); } を削除
                using var mutex = new Mutex(false, "PDIndexer");
                if (mutex.WaitOne(azimuthalDivMode ? 5000 : 500, true))
                {
                    mutex.ReleaseMutex();
                    //Clipboard.SetDataObject(dpList.ToArray());
                    Clipboard.SetDataObject(MemoryPackEx.Serialize(DiffractionProfile2.ID, dpList.ToArray()));
                }
                Thread.Sleep(500);

                if (mutex.WaitOne(azimuthalDivMode ? 5000 : 500, false))
                    mutex.ReleaseMutex();
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message);
            MessageBox.Show(Crystallography.Localization.Loc(en: "Failed to processing. sorry.", ja: "処理に失敗しました。", de: "Verarbeitung fehlgeschlagen. Entschuldigung.", fr: "Échec du traitement. Désolé.", es: "Error en el procesamiento. Lo sentimos.", pt: "Falha no processamento. Desculpe.", it: "Elaborazione non riuscita. spiacenti.", ru: "Не удалось выполнить обработку. Извините.", zhHans: "处理失败。抱歉。", zhHant: "處理失敗。抱歉。", ko: "처리하지 못했습니다. 죄송합니다.")); // 260625Cl Loc化
        }
        finally
        {
            Cursor = Cursors.Default;
            toolStripSplitButtonGetProfile.Enabled = true;

            if (toolStripMenuItemAzimuthalDivisionAnalysis.Checked)
            {
                //FormProperty.radioButtonRectangle.Checked = true; // 261130Cl 変更前
                //FormProperty.comboBoxRectangleDirection.SelectedIndex = 0;
                FormProperty.comboBoxRectangleDirection.SelectedIndex = rectangleDirection; // 261130Cl 変更: 元の領域の指定に戻す
                FormProperty.numericUpDownRectangleAngle.Value = rectangleAngle; // 向きを変えると角度と「両側」が初期値になるので、その後で戻す
                FormProperty.checkBoxRectangleIsBothSide.Checked = rectangleBothSide;
                if (!wasRectangleRegion) FormProperty.radioButtonSector.Checked = true;
            }
            unrollSuspend--; // 261130Cl 追加
        }
    }



    private void toolStripMenuItemSendProfileToPDIndexer_Click(object sender, EventArgs e)
    {
        FormProperty.checkBoxSendProfileToPDIndexer.Checked = !FormProperty.checkBoxSendProfileToPDIndexer.Checked;
    }

    #endregion

    #region SaveProfile

    private void SaveProfile(List<DiffractionProfile2> dpList, string filename = "")
    {
        if (dpList == null || dpList.Count == 0) return;

        // 261105Cl 追加: GSAS 形式 (BANK … CONST 2θ×100 … FXYE) は横軸が 2θ のとき (Concentric の角度モード) だけ書く。
        //   ToGSAS は横軸を常に 2θ として書くので、d 値・Length・Radial (χ) の横軸では誤ったファイルになっていた。保存せずに知らせる
        if (FormProperty.radioButtonAsGSASformat.Checked && !(IP.ConcentricMode && IP.Mode == HorizontalAxis.Angle)) // 261105Cl 追加
        {
            MessageBox.Show(this, Crystallography.Localization.Loc( // 261105Cl 追加
                en: "The GSAS format can be saved only when the x-axis is 2θ ('Concentric integration' with 'Angle').\nThe profile was not saved. Choose PDI, CSV or TSV, or set the x-axis to 2θ.", // 261105Cl 追加
                ja: "GSAS 形式で保存できるのは、横軸が 2θ のとき (「散乱角(2θ)積算」の「角度」) だけです。\nプロファイルは保存されていません。PDI・CSV・TSV を選ぶか、横軸を 2θ にしてください。", // 261105Cl 追加
                de: "Das GSAS-Format kann nur gespeichert werden, wenn die x-Achse 2θ ist (\"Konzentrische Integration\" mit \"Winkel\").\nDas Profil wurde nicht gespeichert. Wählen Sie PDI, CSV oder TSV oder stellen Sie die x-Achse auf 2θ.", // 261105Cl 追加
                fr: "Le format GSAS ne peut être enregistré que si l'axe x est 2θ (« Intégration concentrique » avec « Angle »).\nLe profil n'a pas été enregistré. Choisissez PDI, CSV ou TSV, ou passez l'axe x en 2θ.", // 261105Cl 追加
                es: "El formato GSAS solo se puede guardar cuando el eje x es 2θ ('Integración concéntrica' con 'Ángulo').\nEl perfil no se ha guardado. Elija PDI, CSV o TSV, o cambie el eje x a 2θ.", // 261105Cl 追加
                pt: "O formato GSAS só pode ser salvo quando o eixo x é 2θ ('Integração concêntrica' com 'Ângulo').\nO perfil não foi salvo. Escolha PDI, CSV ou TSV, ou mude o eixo x para 2θ.", // 261105Cl 追加
                it: "Il formato GSAS può essere salvato solo quando l'asse x è 2θ ('Integrazione concentrica' con 'Angolo').\nIl profilo non è stato salvato. Scegli PDI, CSV o TSV, oppure imposta l'asse x su 2θ.", // 261105Cl 追加
                ru: "Формат GSAS можно сохранить, только если ось x — 2θ («Концентрическое интегрирование», «Угол»).\nПрофиль не сохранён. Выберите PDI, CSV или TSV либо переключите ось x на 2θ.", // 261105Cl 追加
                zhHans: "仅当 x 轴为 2θ 时（“同心积分”中选择“角度”）才能保存为 GSAS 格式。\n图谱未保存。请选择 PDI、CSV 或 TSV，或将 x 轴切换为 2θ。", // 261105Cl 追加
                zhHant: "僅當 x 軸為 2θ 時（「同心積分」中選取「角度」）才能儲存為 GSAS 格式。\n圖譜未儲存。請選擇 PDI、CSV 或 TSV，或將 x 軸切換為 2θ。", // 261105Cl 追加
                ko: "GSAS 형식은 x축이 2θ일 때('동심 적분'에서 '각도' 선택)만 저장할 수 있습니다.\n프로파일이 저장되지 않았습니다. PDI, CSV 또는 TSV를 선택하거나 x축을 2θ로 바꾸십시오."), // 261105Cl 追加
                "GSAS", MessageBoxButtons.OK, MessageBoxIcon.Warning); // 261105Cl 追加
            return; // 261105Cl 追加
        }

        string extension;
        #region 拡張子を設定
        if (FormProperty.radioButtonAsPDIformat.Checked) extension = ".pdi2";
        else if (FormProperty.radioButtonAsCSVformat.Checked) extension = ".csv";
        else if (FormProperty.radioButtonAsTSVformat.Checked) extension = ".tsv";
        else extension = ".gsa";
        #endregion

        //ファイル名を決定する
        if (FormProperty.radioButtonSetDirectoryEachTime.Checked)
        {
            using var dialog = new SaveFileDialog { Filter = $"{extension}|{extension}", FileName = FileName[..FileName.LastIndexOf('.')] }; //260712Cl using化+補間文字列
            if (dialog.ShowDialog() == DialogResult.OK)
                filename = dialog.FileName;
            else return;
        }
        else if (filename == "")
        {
            //if (Path.GetExtension(FileName)[1..].StartsWith("0"))//Ryonixデータ(0###のような拡張子)に対応
            //    filename = FilePath + FileName;
            //else
            //    filename = FilePath + FileName[..FileName.LastIndexOf('.')];
            // 261124Cl 変更: FileName は表示用で、画像名の表示方式が「フルパス」「親フォルダ\ファイル名」のときはフォルダを含むため、
            //   FilePath と連結すると "C:\data\C:\data\run" のような壊れたパスになっていた。実際のファイル名部分だけを使う (「ファイル名」表示では従来と同一)
            var imageFileName = Path.GetFileName(FileName);
            if (Path.GetExtension(imageFileName)[1..].StartsWith("0"))//Ryonixデータ(0###のような拡張子)に対応
                filename = FilePath + imageFileName;
            else
                filename = FilePath + imageFileName[..imageFileName.LastIndexOf('.')];
        }
        if (toolStripButtonImageSequence.Enabled)
            filename += FileNameSub;

        // 261125Cl 追加: PDI 保存に失敗したときの文言 (まとめ保存と個別保存の 2 か所で使う)
        var pdiSaveFailedMessage = Crystallography.Localization.Loc(en: "Failed to save the PDI file:\n", ja: "PDI ファイルを保存できませんでした:\n", de: "Die PDI-Datei konnte nicht gespeichert werden:\n", fr: "Impossible d'enregistrer le fichier PDI :\n", es: "No se pudo guardar el archivo PDI:\n", pt: "Não foi possível salvar o arquivo PDI:\n", it: "Impossibile salvare il file PDI:\n", ru: "Не удалось сохранить файл PDI:\n", zhHans: "无法保存 PDI 文件：\n", zhHant: "無法儲存 PDI 檔案：\n", ko: "PDI 파일을 저장하지 못했습니다:\n");

        //一つのファイルにまとめて保存する場合
        if (dpList.Count > 1 && FormProperty.radioButtonSaveInOneFile.Checked)
        {
            //PDI形式の場合
            if (FormProperty.radioButtonAsPDIformat.Checked)
            {
                //XYFile.SavePdi2File([.. dpList], filename + extension);
                // 261124Cl 変更: SavePdi2File は一時ファイルに書き切ってから置き換え、失敗すると false を返す (Crystallography 0fdc12c, C-03)。旧は戻り値を捨てていた
                if (!XYFile.SavePdi2File([.. dpList], filename + extension))
                    //MessageBox.Show(this, Crystallography.Localization.Loc(en: "Failed to save the PDI file:\n", ja: "PDI ファイルを保存できませんでした:\n", de: "Die PDI-Datei konnte nicht gespeichert werden:\n", fr: "Impossible d'enregistrer le fichier PDI :\n", es: "No se pudo guardar el archivo PDI:\n", pt: "Não foi possível salvar o arquivo PDI:\n", it: "Impossibile salvare il file PDI:\n", ru: "Не удалось сохранить файл PDI:\n", zhHans: "无法保存 PDI 文件：\n", zhHant: "無法儲存 PDI 檔案：\n", ko: "PDI 파일을 저장하지 못했습니다:\n") + filename + extension, "IPAnalyzer", MessageBoxButtons.OK, MessageBoxIcon.Warning); // 261125Cl 変更前
                    MessageBox.Show(this, pdiSaveFailedMessage + filename + extension, "IPAnalyzer", MessageBoxButtons.OK, MessageBoxIcon.Warning); // 261125Cl 変更: 文言はローカル変数で 1 回だけ作る
            }
            //CSVかTSVの場合
            else if (!FormProperty.radioButtonAsGSASformat.Checked)
            {
                using var sw = new StreamWriter(filename + extension);
                var s = FormProperty.radioButtonAsCSVformat.Checked ? "," : "\t";
                // 261105Cl 追加: 数値は地域設定 (CurrentCulture) に依らず InvariantCulture で書く。コンマ小数の地域設定 (de, fr など) では
                //   "12,5" が CSV の区切りと混ざって列が崩れていた。en/ja の地域設定での出力は従来と同じ
                var inv = System.Globalization.CultureInfo.InvariantCulture; // 261105Cl 追加

                //1行目
                //for (int j = 0; j < dpList.Count; j++)
                //    sw.Write(dpList[j].Name + (j == dpList.Count - 1 ? "\r\n" : s + s + s));
                // 261124Cl 変更: CSV では試料名を二重引用符で囲み、中の " は "" にする (PDIndexer と同じ規則。共有の結合 CSV リーダーは対応済み)。
                //   名前にコンマが入ると列がずれていた。TSV は従来どおり
                for (int j = 0; j < dpList.Count; j++)
                    sw.Write((s == "," ? "\"" + dpList[j].Name.Replace("\"", "\"\"") + "\"" : dpList[j].Name) + (j == dpList.Count - 1 ? "\r\n" : s + s + s));
                //2行目
                for (int j = 0; j < dpList.Count; j++)
                    sw.Write($"x{s}y{s}" + (j == dpList.Count - 1 ? "\r\n" : s));
                //3行目以降
                var length = dpList.Max(d => d.SourceProfile.Pt.Count);
                for (int i = 0; i < length; i++)
                    for (int j = 0; j < dpList.Count; j++)
                    {
                        if (i < dpList[j].SourceProfile.Pt.Count)
                            //sw.Write($"{dpList[j].SourceProfile.Pt[i].X}{s}{dpList[j].SourceProfile.Pt[i].Y}{s}"); // 261105Cl 変更前 (CurrentCulture で書式化)
                            sw.Write(string.Create(inv, $"{dpList[j].SourceProfile.Pt[i].X}{s}{dpList[j].SourceProfile.Pt[i].Y}{s}")); // 261105Cl 変更
                        else
                            sw.Write($"{s}{s}");
                        sw.Write(j == dpList.Count - 1 ? "\r\n" : s);
                    }
            }
            // 261124Cl 追加 (所見 12): GSAS 形式で複数プロファイルを 1 ファイルにまとめる場合は、旧は何も書かずに黙って終わっていた。
            //   今は未対応であることを知らせる (複数 BANK への対応は、PDIndexer 側の読込とあわせて後で考える)
            else
            {
                MessageBox.Show(this, Crystallography.Localization.Loc(
                    en: "Saving several profiles together in one GSAS file is not supported yet.\nThe profiles were not saved. Choose 'In separate files' to save one profile per file.",
                    ja: "GSAS 形式の 1 ファイルへのまとめ保存には、まだ対応していません。\nプロファイルは保存されていません。「個別のファイルに保存」を選び、1 プロファイル 1 ファイルで保存してください。",
                    de: "Das Speichern mehrerer Profile in einer GSAS-Datei wird noch nicht unterstützt.\nDie Profile wurden nicht gespeichert. Wählen Sie das Speichern in getrennten Dateien (ein Profil pro Datei).",
                    fr: "L'enregistrement de plusieurs profils dans un seul fichier GSAS n'est pas encore pris en charge.\nLes profils n'ont pas été enregistrés. Choisissez l'enregistrement en fichiers séparés (un profil par fichier).",
                    es: "Todavía no se admite guardar varios perfiles juntos en un solo archivo GSAS.\nLos perfiles no se han guardado. Elija guardar en archivos separados (un perfil por archivo).",
                    pt: "Ainda não é possível salvar vários perfis juntos em um único arquivo GSAS.\nOs perfis não foram salvos. Escolha salvar em arquivos separados (um perfil por arquivo).",
                    it: "Il salvataggio di più profili in un unico file GSAS non è ancora supportato.\nI profili non sono stati salvati. Scegli il salvataggio in file separati (un profilo per file).",
                    ru: "Сохранение нескольких профилей в одном файле GSAS пока не поддерживается.\nПрофили не сохранены. Выберите сохранение в отдельные файлы (один профиль на файл).",
                    zhHans: "尚不支持将多个剖面合并保存到一个 GSAS 文件中。\n剖面未保存。请选择保存为单独的文件（每个文件一个剖面）。",
                    zhHant: "尚不支援將多個剖面合併儲存到一個 GSAS 檔案中。\n剖面未儲存。請選擇儲存為個別檔案（每個檔案一個剖面）。",
                    ko: "여러 프로파일을 하나의 GSAS 파일로 묶어 저장하는 기능은 아직 지원되지 않습니다.\n프로파일이 저장되지 않았습니다. 개별 파일로 저장(파일당 프로파일 하나)을 선택하세요."));
                return;
            }
        }
        //個別のファイルに分けて保存する場合
        else
        {
            foreach (var dp in dpList)
            {
                var fn = filename;
                if (toolStripButtonImageSequence.Enabled && dp.Name.Contains('#'))//シーケンシャルイメージモードの時
                    fn += dp.Name[dp.Name.LastIndexOf('#')..].Replace(" ", "");
                else if (dpList[0].Name.EndsWith("-whole") && dp.Name.Contains('-'))//Azimuthal divison モードの時
                    fn += dp.Name[dp.Name.LastIndexOf('-')..].Replace(" ", "");

                if (FormProperty.radioButtonAsPDIformat.Checked)
                {
                    //XYFile.SavePdi2File([dp], fn + extension);
                    // 261124Cl 変更: 戻り値 false (保存失敗。旧ファイルは残る) を知らせる (Crystallography 0fdc12c, C-03)
                    if (!XYFile.SavePdi2File([dp], fn + extension))
                        //MessageBox.Show(this, Crystallography.Localization.Loc(en: "Failed to save the PDI file:\n", ja: "PDI ファイルを保存できませんでした:\n", de: "Die PDI-Datei konnte nicht gespeichert werden:\n", fr: "Impossible d'enregistrer le fichier PDI :\n", es: "No se pudo guardar el archivo PDI:\n", pt: "Não foi possível salvar o arquivo PDI:\n", it: "Impossibile salvare il file PDI:\n", ru: "Не удалось сохранить файл PDI:\n", zhHans: "无法保存 PDI 文件：\n", zhHant: "無法儲存 PDI 檔案：\n", ko: "PDI 파일을 저장하지 못했습니다:\n") + fn + extension, "IPAnalyzer", MessageBoxButtons.OK, MessageBoxIcon.Warning); // 261125Cl 変更前
                        MessageBox.Show(this, pdiSaveFailedMessage + fn + extension, "IPAnalyzer", MessageBoxButtons.OK, MessageBoxIcon.Warning); // 261125Cl 変更: 文言はローカル変数で 1 回だけ作る
                }
                // 261124Cl 追加: GSAS は ToGSAS が成功してから StreamWriter を開く (旧: 先にファイルを開いて切り詰めてから ToGSAS が
                //   2 点未満の入力で ArgumentException を投げ、既存ファイルを空にしていた)。共有の ToGSAS は不変カルチャで書くようになったので
                //   CurrentCulture の一時切り替えも不要 (Crystallography 0fdc12c, C-11)。σ が欠けた行だけ √I で補う規則も共有側 (36851fd)
                else if (FormProperty.radioButtonAsGSASformat.Checked)
                {
                    string[] gsasLines;
                    try { gsasLines = Profile.ToGSAS(fn, dp.SourceProfile, HorizontalAxis.Angle); }
                    catch (ArgumentException)
                    {
                        MessageBox.Show(this, Crystallography.Localization.Loc(en: "The GSAS file was not saved because the profile has fewer than two points:\n", ja: "点が 2 点未満のプロファイルなので、GSAS ファイルは保存されていません:\n", de: "Die GSAS-Datei wurde nicht gespeichert, weil das Profil weniger als zwei Punkte hat:\n", fr: "Le fichier GSAS n'a pas été enregistré car le profil compte moins de deux points :\n", es: "El archivo GSAS no se ha guardado porque el perfil tiene menos de dos puntos:\n", pt: "O arquivo GSAS não foi salvo porque o perfil tem menos de dois pontos:\n", it: "Il file GSAS non è stato salvato perché il profilo ha meno di due punti:\n", ru: "Файл GSAS не сохранён, так как в профиле меньше двух точек:\n", zhHans: "由于剖面少于两个点，未保存 GSAS 文件：\n", zhHant: "由於剖面少於兩個點，未儲存 GSAS 檔案：\n", ko: "프로파일의 점이 2개 미만이므로 GSAS 파일을 저장하지 않았습니다:\n") + fn + extension, "IPAnalyzer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                        continue;
                    }
                    //using var gsw = new StreamWriter(fn + extension);
                    //foreach (var line in gsasLines)
                    //    gsw.WriteLine(line); // 261125Cl 変更前
                    File.WriteAllLines(fn + extension, gsasLines); // 261125Cl 変更: 同じ UTF-8 (BOM なし)・同じ改行で書く
                }
                else
                {
                    using var sw = new StreamWriter(fn + extension);
                    #region 261125Cl 変更前 (GSAS は上の分岐で処理するので到達しない分岐。CSV/TSV の中身だけを実行コードとして残す)
                    //if (FormProperty.radioButtonAsGSASformat.Checked) // 261124Cl 注: GSAS は上の分岐で処理するので、ここには来ない (旧コードを残すため条件ごと残置)
                    //{
                    //    //var lines = Profile.ToGSAS(fn, dp.SourceProfile, HorizontalAxis.Angle); // 261105Cl 変更前
                    //    // 261105Cl 変更: Profile.ToGSAS (Crystallography) は数値を CurrentCulture で書式化する ("f2", "g12") ので、コンマ小数の
                    //    //   地域設定では "12,34" が出て GSAS 形式が壊れる。呼び出しの間だけ CurrentCulture を InvariantCulture にする
                    //    var culture = System.Globalization.CultureInfo.CurrentCulture; // 261105Cl 追加
                    //    System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture; // 261105Cl 追加
                    //    string[] lines; // 261105Cl 追加
                    //    try { lines = Profile.ToGSAS(fn, dp.SourceProfile, HorizontalAxis.Angle); } // 261105Cl 変更
                    //    finally { System.Globalization.CultureInfo.CurrentCulture = culture; } // 261105Cl 追加
                    //    for (int i = 0; i < lines.Length; i++)
                    //        sw.WriteLine(lines[i]);
                    //}
                    //else
                    #endregion
                    {
                        var s = FormProperty.radioButtonAsCSVformat.Checked ? "," : "\t";
                        //foreach (var p in dp.SourceProfile.Pt)
                        //    sw.WriteLine($"{p.X}{s}{p.Y}{s}{p.Y}"); // 261105Cl 変更前: 3 列目が Y の重複になっていた (2023-01 の書き換えで Err[i].Y から p.Y に)
                        // 261105Cl 変更: 3 列目を誤差 σ に戻す。Kα2 除去も誤差を保つようになった (Crystallography e13402f)。誤差が無いプロファイルでは空欄
                        var src = dp.SourceProfile; // 261105Cl
                        var hasErr = src.Err.Count == src.Pt.Count; // 261105Cl
                        var inv = System.Globalization.CultureInfo.InvariantCulture; // 261105Cl 追加: 数値は地域設定に依らず InvariantCulture で書く (コンマ小数の地域設定で列が崩れていた)
                        for (int i = 0; i < src.Pt.Count; i++) // 261105Cl
                            sw.WriteLine(string.Create(inv, $"{src.Pt[i].X}{s}{src.Pt[i].Y}{s}{(hasErr ? src.Err[i].Y.ToString(inv) : "")}")); // 261105Cl 変更: InvariantCulture で書式化
                    }
                }
            }
        }
    }
    #endregion

    #region IntegralArea_Changed
    public void IntegralArea_Changed(object sender, EventArgs e)
    {
        if (!IsImageReady || Skip) return;

        SetIntegralProperty();

        Stopwatch sw = new();
        sw.Start();

        if (FormFindParameter.Visible && FormFindParameter.backgroundWorkerRefine.IsBusy)
            Ring.SetInsideArea(IP, true, false, false);
        else
            Ring.SetInsideArea(IP);

        this.toolStripStatusLabel.Text = Crystallography.Localization.Loc(en: "Calculating Time (SetIntegralArea):  ", ja: "計算時間 (積算領域設定):  ", de: "Berechnungszeit (Integrationsbereich setzen):  ", fr: "Temps de calcul (SetIntegralArea) :  ", es: "Tiempo de cálculo (SetIntegralArea):  ", pt: "Tempo de cálculo (SetIntegralArea):  ", it: "Tempo di calcolo (SetIntegralArea):  ", ru: "Время вычисления (SetIntegralArea):  ", zhHans: "计算时间（SetIntegralArea）：  ", zhHant: "計算時間 (SetIntegralArea):  ", ko: "계산 시간 (SetIntegralArea):  ") + sw.ElapsedMilliseconds.ToString() + "ms";

        SetMask();
        RequestUnroll(); // 261130Cl 追加 (issue #11): 補正・幾何・領域・χ の変更はすべてここを通る
        Draw();
    }
    #endregion

    #region UnrolledImage
    private void toolStripMenuItemSendUnrolledImage_Click(object sender, EventArgs e)
    {
        FormProperty.checkBoxSendUnrolledImageToPDIndexer.Checked = !FormProperty.checkBoxSendUnrolledImageToPDIndexer.Checked;
    }

    private void toolStripButtonCircumferentialBlur_Click(object sender, EventArgs e)
    {
        using var formBlurAngle = new FormBlurAngle(); //260712Cl ShowDialog は自動 Dispose しないため using化
        if (formBlurAngle.ShowDialog() == DialogResult.OK)
        {
            Ring.CircumferentialBlur(formBlurAngle.BlurAngle);
            //initializeFilter(); // 261130Cl 変更前 (手動マスクが消え、積分領域も計算し直されなかった)
            //Draw();
            // 261130Cl 変更: 手動マスクは残し、変わった強度からしきい値マスク・強度頻度を、続けて積分領域を計算し直す
            initializeFilter(false);
            FormProperty.RecalcThresholdMasks();
            Ring.CalcFreq();
            SetFrequencyProfile();
            IntegralArea_Changed(this, EventArgs.Empty);
        }
    }
    #endregion

    #region 子フォームの立ち上げ、終了

    #region Intensity Table
    //private void toolStripButtonIntensityTable_CheckedChanged(object sender, EventArgs e)
    //    => FormIntTable.Visible = toolStripButtonIntensityTable.Checked;
    #endregion

    #region Auto Procedure
    private void toolStripButtonAutoProcedure_CheckedChanged(object sender, EventArgs e)
        => FormAutoProc.Visible = toolStripButtonAutoProcedure.Checked;
    #endregion

    #region Draw Ring
    private void toolStripButtonRing_CheckedChanged(object sender, EventArgs e)
    {
        var loc = FormDrawRing.Location;

        FormDrawRing.Visible = toolStripButtonRing.Checked;

        FormDrawRing.Location = loc;

    }
    #endregion

    private void toolStripButtonFindParameterBruteForce_CheckedChanged(object sender, EventArgs e)
    {
        FormFindParameterBruteForce.Visible = toolStripButtonFindParameterBruteForce.Checked;
    }

    private void toolStripButtonFindParameter_CheckedChanged(object sender, EventArgs e)
        => FormFindParameter.Visible = toolStripButtonFindParameter.Checked;

    private void toolStripButtonImageSequence_CheckedChanged(object sender, EventArgs e)
    {
        FormSequentialImage.Visible = toolStripButtonImageSequence.Checked;
        FormSequentialImage.Location = new Point(this.Location.X + 50, this.Location.Y + 50);
    }


    /// <summary>
    /// UnrolledImageの作成
    /// </summary>
    /// <param name="sender"></param>
    /// <param name="e"></param>
    private void toolStripSplitButtonUnroll_CheckChanged(object sender, EventArgs e)
    {
        if (toolStripButtonUnroll.Checked)
        {
            unrollDirty = true; // 画像がまだ無いときは、読込の最後で作る
            if (!IsImageReady) return;
            FormProperty.tabControl.SelectedIndex = 6;
            FormProperty.Visible = true;
            if (!EnsureUnrolledViewIsCurrent())
                unrollTimer.Start();
        }
        else
        {
            unrollTimer.Stop();
            unrollDirty = false;
            if (IsImageReady && IsUnrolledShown)
                ShowSourceImage();
        }
    }

    /// <summary>261130Cl 追加 (issue #11): 切り開き表示の条件が変わったことを知らせる。表示するボタンが押されていれば、200 ms 落ち着いてから作り直す</summary>
    public void RequestUnroll()
    {
        if (!toolStripButtonUnroll.Checked) return;
        unrollDirty = true;
        unrollTimer.Stop();
        unrollTimer.Start();
    }

    private void unrollTimer_Tick(object sender, EventArgs e)
    {
        unrollTimer.Stop();
        if (!EnsureUnrolledViewIsCurrent() && IsImageReady)
            unrollTimer.Start(); //今は更新できないので待つ (画像が無いときは、読込の最後で作るので待たない)
    }

    /// <summary>261130Cl 追加 (issue #11): 切り開きの表示を、ResumeUnroll までの間、自動で更新しない (探索など、条件を何度も変える処理のため)</summary>
    public void SuspendUnroll() => unrollSuspend++;
    public void ResumeUnroll() => unrollSuspend--;

    /// <summary>261130Cl 追加 (issue #11): 保存の前に、切り開き表示を最新にする。今は更新できないとき (パラメータの探索・精密化の途中など) は、古い画像を保存しないように理由を知らせて false を返す</summary>
    private bool PrepareImageForSaving()
    {
        if (EnsureUnrolledViewIsCurrent()) return true;
        MessageBox.Show(this, Crystallography.Localization.Loc(
            en: "The unrolled image cannot be updated now because another calculation is running. The image was not saved.",
            ja: "ほかの計算の途中なので、切り開き画像を更新できません。画像は保存されませんでした。",
            de: "Das abgewickelte Bild kann gerade nicht aktualisiert werden, da eine andere Berechnung läuft. Das Bild wurde nicht gespeichert.",
            fr: "L'image déroulée ne peut pas être mise à jour car un autre calcul est en cours. L'image n'a pas été enregistrée.",
            es: "La imagen desenrollada no se puede actualizar ahora porque hay otro cálculo en curso. La imagen no se ha guardado.",
            pt: "A imagem desenrolada não pode ser atualizada agora porque outro cálculo está em andamento. A imagem não foi salva.",
            it: "L'immagine srotolata non può essere aggiornata ora perché è in corso un altro calcolo. L'immagine non è stata salvata.",
            ru: "Развёрнутое изображение сейчас нельзя обновить, так как выполняется другое вычисление. Изображение не сохранено.",
            zhHans: "正在进行其他计算，无法更新展开图像。图像未保存。",
            zhHant: "正在進行其他計算，無法更新展開影像。影像未儲存。",
            ko: "다른 계산이 진행 중이어서 펼친 이미지를 업데이트할 수 없습니다. 이미지가 저장되지 않았습니다."),
            "IPAnalyzer", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        return false;
    }

    /// <summary>261130Cl 追加 (issue #11): 切り開き表示のボタンが押されていて、表示中の画像が古ければ、今の条件で作り直して表示する。
    /// 戻り値が false のときは、今は更新できない (途中の状態を拾わないため。パラメータの精密化は別スレッドで Ring を使う)。作り直しが必要な印 (unrollDirty) は残る</summary>
    public bool EnsureUnrolledViewIsCurrent()
    {
        if (!toolStripButtonUnroll.Checked || !unrollDirty) return true;
        if (!IsImageReady || Skip || SkipDrawing || unrollSuspend > 0 || FormFindParameter.backgroundWorkerRefine.IsBusy
            || Ring.IsOutsideOfIntegralRegion.Length != Ring.Intensity.Length || Ring.IsSpots.Length != Ring.Intensity.Length)
            return false;
        unrollTimer.Stop();
        unrollDirty = false;

        var chiDivision = (int)FormProperty.numericUpDownUnrollChiDivision.Value;
        var xStart = Math.PI * (double)FormProperty.numericUpDownUnrolledImageXstart.Value / 180.0;
        var xEnd = Math.PI * (double)FormProperty.numericUpDownUnrolledImageXend.Value / 180.0;
        var xStep = Math.PI * (double)FormProperty.numericUpDownUnrolledImageXstep.Value / 180.0;

        //作れない条件のときは、元画像の表示に戻して理由を示す (ボタンは押されたままなので、条件を直せば切り開きに戻る)
        var columns = Math.Floor((xEnd - xStart) / xStep + 1e-9) + 1;
        if (xEnd < xStart || columns * chiDivision > 40_000_000)
        {
            if (IsUnrolledShown)
                ShowSourceImage();
            toolStripStatusLabel.Text = Crystallography.Localization.Loc(
                en: "Unroll image: the 2θ range is reversed, or the image would be too large. Check 'Unrolled Image Option'.",
                ja: "画像の切り開き: 2θ の範囲が逆か、画像が大きすぎます。「切り開き画像」の設定を確認してください。",
                de: "Bild abrollen: Der 2θ-Bereich ist umgekehrt oder das Bild wäre zu groß. Bitte die Einstellungen des abgewickelten Bildes prüfen.",
                fr: "Déroulement de l'image : la plage de 2θ est inversée ou l'image serait trop grande. Vérifiez les options de l'image déroulée.",
                es: "Desenrollar imagen: el intervalo de 2θ está invertido o la imagen sería demasiado grande. Revise las opciones de la imagen desenrollada.",
                pt: "Desenrolar imagem: o intervalo de 2θ está invertido ou a imagem seria grande demais. Verifique as opções da imagem desenrolada.",
                it: "Srotola immagine: l'intervallo 2θ è invertito oppure l'immagine sarebbe troppo grande. Controllare le opzioni dell'immagine srotolata.",
                ru: "Развёртка изображения: диапазон 2θ задан в обратном порядке или изображение слишком велико. Проверьте параметры развёртки.",
                zhHans: "展开图像：2θ 范围颠倒，或图像过大。请检查展开图像的选项。",
                zhHant: "展開影像：2θ 範圍顛倒，或影像過大。請檢查展開影像的選項。",
                ko: "이미지 펼치기: 2θ 범위가 거꾸로이거나 이미지가 너무 큽니다. 펼친 이미지 옵션을 확인하십시오.");
            return true;
        }

        var sw = Stopwatch.StartNew();
        SetIntegralProperty();
        //1D の積分角度範囲では制限せず、積分領域・スポット・しきい値だけを引き継ぐ (作者の決定)
        var valid = Ring.GetValidPixelsInRegion(FormProperty.checkBoxOmitSpots.Checked, FormProperty.checkBoxThresholdMin.Checked, FormProperty.checkBoxThresholdMax.Checked);
        double[] imageArray = Ring.GetUnrolledImageArray(IP, chiDivision, xStart, xEnd, xStep, valid);
        var size = new Size(imageArray.Length / chiDivision, chiDivision);

        //元画像・切り開き画像それぞれの表示範囲を覚えておく
        (double Zoom, PointD Center)? view = null;
        if (IsUnrolledShown)
            (unrolledView, unrolledViewSize) = (scalablePictureBox.ZoomAndCenter, new Size(pseudoBitmap.Width, pseudoBitmap.Height));
        else
            sourceView = scalablePictureBox.ZoomAndCenter;
        if (unrolledViewSize == size)
            view = unrolledView;

        byte[] scale = new byte[256];
        for (int i = 0; i < 256; i++)
            scale[i] = (byte)i;
        var oldMain = scalablePictureBox.pictureBox.Image;
        var oldThumb = scalablePictureBoxThumbnail.pictureBox.Image;
        pseudoBitmap = new PseudoBitmap(imageArray, size.Width, scale, scale, scale, false);
        unrolled = (pseudoBitmap, xStart, xEnd, xStep, chiDivision, Ring.ChiRotation, Ring.ChiDirection);
        var skipDrawing = SkipDrawing;
        SkipDrawing = true;
        try
        {
            scalablePictureBox.PseudoBitmap = pseudoBitmap;
            scalablePictureBoxThumbnail.PseudoBitmap = pseudoBitmap;
            if (view != null)
                scalablePictureBox.ZoomAndCenter = view.Value;
            setScale(); //色と輝度の範囲は、元画像と共通の設定に従う
        }
        finally { SkipDrawing = skipDrawing; }
        //画面ごとの描画先 (mainViewBitmap / thumbViewBitmap) は使い回すので Dispose しない
        foreach (var old in new[] { oldMain, oldThumb })
            if (old != null && !ReferenceEquals(old, mainViewBitmap) && !ReferenceEquals(old, thumbViewBitmap))
                old.Dispose();

        toolStripStatusLabel.Text = Crystallography.Localization.Loc(en: "Calculating Time (Unroll Image):  ", ja: "計算時間 (画像の切り開き):  ", de: "Berechnungszeit (Bild abrollen):  ", fr: "Temps de calcul (Déroulement de l'image) :  ", es: "Tiempo de cálculo (Desenrollar imagen):  ", pt: "Tempo de cálculo (Desenrolar imagem):  ", it: "Tempo di calcolo (Srotola immagine):  ", ru: "Время вычисления (Развёртка изображения):  ", zhHans: "计算时间（展开图像）：  ", zhHant: "計算時間 (展開影像):  ", ko: "계산 시간 (Unroll Image):  ") + sw.ElapsedMilliseconds.ToString() + "ms";
        Draw();
        if (tabControl1.SelectedIndex == 2)
            SetStasticalInformation();
        return true;
    }

    /// <summary>261130Cl 追加 (issue #11): 元画像の表示に戻す</summary>
    private void ShowSourceImage()
    {
        unrollSuspend++;
        try
        {
            initializeFilter(false); // 261124Cl 変更: 展開表示を閉じるだけで未保存の手動マスク・しきい値マスクが消えていた。画像は読み替えていないので残す
            IntegralArea_Changed(this, EventArgs.Empty);
        }
        finally { unrollSuspend--; }
        unrollTimer.Stop(); //上の 2 つの処理は RequestUnroll を呼ぶが、条件は変わっていないので作り直さない
        unrollDirty = false;
        if (sourceView != null)
            scalablePictureBox.ZoomAndCenter = sourceView.Value;
        Draw();
        if (tabControl1.SelectedIndex == 2)
            SetStasticalInformation();
    }

    #region 261130Cl 変更前 (条件が変わっても作り直さず、連番送りなどで元画像が切り開きの座標で表示された)
    //private void toolStripSplitButtonUnroll_CheckChanged(object sender, EventArgs e)
    //{
    //    if (!IsImageReady) return;
    //    if (toolStripButtonUnroll.Checked)
    //    {
    //        //formProperty.radioButtonRadial.Checked = true;
    //        FormProperty.tabControl.SelectedIndex = 6;
    //        FormProperty.Visible = true;

    //        var chiDivision = (int)FormProperty.numericUpDownUnrollChiDivision.Value;
    //        var xStart = Math.PI * (double)FormProperty.numericUpDownUnrolledImageXstart.Value / 180.0;
    //        var xEnd = Math.PI * (double)FormProperty.numericUpDownUnrolledImageXend.Value / 180.0;
    //        var xStep = Math.PI * (double)FormProperty.numericUpDownUnrolledImageXstep.Value / 180.0;

    //        var sw = new Stopwatch();
    //        sw.Start();

    //        double[] imageArray = Ring.GetUnrolledImageArray(IP, chiDivision, xStart, xEnd, xStep);

    //        this.toolStripStatusLabel.Text = Crystallography.Localization.Loc(en: "Calculating Time (Unroll Image):  ", ja: "計算時間 (画像の切り開き):  ", de: "Berechnungszeit (Bild abrollen):  ", fr: "Temps de calcul (Déroulement de l'image) :  ", es: "Tiempo de cálculo (Desenrollar imagen):  ", pt: "Tempo de cálculo (Desenrolar imagem):  ", it: "Tempo di calcolo (Srotola immagine):  ", ru: "Время вычисления (Развёртка изображения):  ", zhHans: "计算时间（展开图像）：  ", zhHant: "計算時間 (展開影像):  ", ko: "계산 시간 (Unroll Image):  ") + sw.ElapsedMilliseconds.ToString() + "ms";

    //        byte[] scale = new byte[256];
    //        for (int i = 0; i < 256; i++)
    //            scale[i] = (byte)i;
    //        //260712Cl 同一引数で3個生成していた PseudoBitmap を1個に集約し共有 (通常経路の initializeFilter と同じパターン。
    //        //         Draw() は field pseudoBitmap を使い、各コントロールは repaint 用に参照を保持するだけなので挙動は不変)
    //        pseudoBitmap = new PseudoBitmap(imageArray, imageArray.Length / chiDivision, scale, scale, scale, false);
    //        unrolled = (pseudoBitmap, xStart, xEnd, xStep, chiDivision, Ring.ChiRotation, Ring.ChiDirection); // 261130Cl 追加 (issue #11)
    //        // 261125Cl 変更: initializeFilter と同じく、PseudoBitmap の setter が外すだけの旧 Image (Clone した自前の Bitmap) を Dispose する
    //        var oldMain = scalablePictureBox.pictureBox.Image;
    //        var oldThumb = scalablePictureBoxThumbnail.pictureBox.Image;
    //        scalablePictureBox.PseudoBitmap = pseudoBitmap;
    //        scalablePictureBoxThumbnail.PseudoBitmap = pseudoBitmap;
    //        //if (oldMain != null && !ReferenceEquals(oldMain, scalablePictureBox.pictureBox.Image) && !ReferenceEquals(oldMain, scalablePictureBoxThumbnail.pictureBox.Image))
    //        //    oldMain.Dispose();
    //        //if (oldThumb != null && !ReferenceEquals(oldThumb, oldMain) && !ReferenceEquals(oldThumb, scalablePictureBox.pictureBox.Image) && !ReferenceEquals(oldThumb, scalablePictureBoxThumbnail.pictureBox.Image))
    //        //    oldThumb.Dispose();
    //        // 261125Cl 変更: 画面ごとの描画先 (mainViewBitmap / thumbViewBitmap) は使い回すので Dispose しない。それ以外 (旧版の Clone など) だけを解放する
    //        if (oldMain != null && !ReferenceEquals(oldMain, mainViewBitmap) && !ReferenceEquals(oldMain, thumbViewBitmap) && !ReferenceEquals(oldMain, scalablePictureBox.pictureBox.Image) && !ReferenceEquals(oldMain, scalablePictureBoxThumbnail.pictureBox.Image))
    //            oldMain.Dispose();
    //        if (oldThumb != null && !ReferenceEquals(oldThumb, oldMain) && !ReferenceEquals(oldThumb, mainViewBitmap) && !ReferenceEquals(oldThumb, thumbViewBitmap) && !ReferenceEquals(oldThumb, scalablePictureBox.pictureBox.Image) && !ReferenceEquals(oldThumb, scalablePictureBoxThumbnail.pictureBox.Image))
    //            oldThumb.Dispose();
    //        Draw();
    //    }
    //    else
    //    {
    //        unrolled = default; // 261130Cl 追加 (issue #11)
    //        //initializeFilter();
    //        initializeFilter(false); // 261124Cl 変更: 展開表示を閉じるだけで未保存の手動マスク・しきい値マスクが消えていた。画像は読み替えていないので残す
    //        IntegralArea_Changed(this, EventArgs.Empty);
    //        Draw();
    //    }
    //}
    #endregion

    #endregion

    #region View関連
    private void toolStripComboBoxScale_SelectedIndexChanged(object sender, EventArgs e)
    {
        setScale();
        Draw();
    }

    private void toolStripComboBoxScale2_SelectedIndexChanged(object sender, EventArgs e)
    {
        setScale();
        Draw();
    }

    private void comboBoxGradient_SelectedIndexChanged_1(object sender, EventArgs e)
    {
        setScale();
        Draw();
    }

    private void comboBoxScaleLine_SelectedIndexChanged(object sender, EventArgs e)
    {
        if (FormProperty != null)
        {
            FormProperty.SkipEvent = true;
            FormProperty.comboBoxScaleLineDivisions.SelectedIndex = comboBoxScaleLine.SelectedIndex;
            FormProperty.SkipEvent = false;
        }
        Draw();
    }
    private void setScale()
    {
        pseudoBitmap.IsNegative = comboBoxGradient.SelectedIndex == 1;

        var linear = comboBoxScale1.SelectedIndex == 1;

        //スケールをセット
        switch (comboBoxScale2.SelectedIndex)
        {
            case 0: pseudoBitmap.SetScaleGray(linear); break;//グレー
            case 1: pseudoBitmap.SetScaleColdWarm(linear); break;//Cold-Warm
            case 2: pseudoBitmap.SetScaleSpectrum(linear); break;//Cold-Warm
            case 3: pseudoBitmap.SetScaleFire(linear); break;//Cold-Warm
        }

        trackBarAdvancedMaxInt_ValueChanged(new object(), 0);
        trackBarAdvancedMinInt_ValueChanged(new object(), 0);
    }

    #endregion

    #region Whole image / Near centerの切り替え
    public bool thumbnailmode = false;
    private void radioButton1_CheckedChanged(object sender, EventArgs e)
    {
        thumbnailmode = !thumbnailmode;
        Draw();
    }
    #endregion

    #region KeyDown, KeyUpイベント
    private void FormMain_KeyDown(object sender, KeyEventArgs e)
    {
        //bool left = GetAsyncKeyState(37) != 0, up = GetAsyncKeyState(38) != 0, right = GetAsyncKeyState(39) != 0, down = GetAsyncKeyState(40) != 0;
        // 261111Cl 変更: KeyDown の中で GetAsyncKeyState を P/Invoke していた → このイベントのキー (e.KeyCode) で判定。
        //   GetAsyncKeyState は「前回の問い合わせ以降に押された」ビットも拾うため、Ctrl を押しただけで以前の矢印キー操作に反応することがあった。
        //   矢印キーを 2 つ同時に押したときは、最後に押したキーだけが効く (旧: ↑ > ↓ > → > ← の優先で押されている全部を見ていた)
        bool left = e.KeyCode is Keys.Left, up = e.KeyCode is Keys.Up, right = e.KeyCode is Keys.Right, down = e.KeyCode is Keys.Down;

        if (e.Control)//コントロールが押されているとき
        {
            if (e.Shift)//シフトキーが押されているとき
            {
                if (e.KeyCode == Keys.F)
                    toolStripSplitButtonFindCenter_ButtonClick(this, EventArgs.Empty);//CTRL + SHIFT + F
                else if (e.KeyCode == Keys.S)
                    toolStripSplitButtonMaskSpots_ButtonClick(this, EventArgs.Empty);//CTRL + SHIFT + S
                else if (e.KeyCode == Keys.G)
                    toolStripSplitButtonGetProfileButtonClick(this, EventArgs.Empty);//CTRL + SHIFT + G
                else if (e.KeyCode == Keys.B)
                    toolStripSplitButtonBackground_ButtonClick(this, EventArgs.Empty);//CTRL + SHIFT + B
                else if (e.KeyCode == Keys.M)
                    FormProperty.checkBoxManualMaskMode.Checked = !FormProperty.checkBoxManualMaskMode.Checked;//CTRL + SHIFT + M
                else if (e.KeyCode == Keys.C)
                {
                    //StasticalInformationタブが開かれていて選択領域が有効な場合は、その領域をクリップボードにコピー
                    if (tabControl1.SelectedIndex == 2)
                    {
                        double _left = Math.Max((double)Math.Min(numericUpDownSelectedAreaX1.Value, numericUpDownSelectedAreaX2.Value), 0);
                        double _right = Math.Min((double)Math.Max(numericUpDownSelectedAreaX1.Value, numericUpDownSelectedAreaX2.Value), scalablePictureBox.PseudoBitmap.Width - 1); // 261130Cl 変更: 表示中の画像の幅 (旧 Ring.SrcImgSize.Width)
                        double _top = Math.Max((double)Math.Min(numericUpDownSelectedAreaY1.Value, numericUpDownSelectedAreaY2.Value), 0);
                        double _bottom = Math.Min((double)Math.Max(numericUpDownSelectedAreaY1.Value, numericUpDownSelectedAreaY2.Value), scalablePictureBox.PseudoBitmap.Height - 1); // 261130Cl 変更: 表示中の画像の高さ (旧 Ring.SrcImgSize.Height)
                        //scalablePictureBox.AreaRectangle
                        var rec = new RectangleD(_left, _top, _right - _left + 1, _bottom - _top + 1);
                        //Clipboard.SetDataObject(scalablePictureBox.PseudoBitmap.GetImage(rec, rec.ToSize()), true);
                        // 261124Cl 変更 (所見 11): キャッシュを直接渡さず複製を渡す (copy=true なのでクリップボードへ移した後は破棄してよい)
                        //using var clip = (Bitmap)scalablePictureBox.PseudoBitmap.GetImage(rec, rec.ToSize())?.Clone(); // 261125Cl 変更前
                        using var clip = scalablePictureBox.PseudoBitmap.CreateImage(rec, rec.ToSize()); // 261125Cl 変更: 呼び出し側が所有する画像を直接作る
                        if (clip != null) Clipboard.SetDataObject(clip, true);
                    }
                    else
                    {
                        //Clipboard.SetDataObject(scalablePictureBox.PseudoBitmap.GetImage(), true);
                        // 261124Cl 変更 (所見 11): 上と同じく複製を渡す
                        //using var clip = (Bitmap)scalablePictureBox.PseudoBitmap.GetImage()?.Clone(); // 261125Cl 変更前
                        var pb = scalablePictureBox.PseudoBitmap; // 261125Cl 変更: 全体範囲の所有画像を直接作る
                        using var clip = pb.CreateImage(new RectangleD(0, 0, pb.Width, pb.Height), new Size(pb.Width, pb.Height));
                        if (clip != null) Clipboard.SetDataObject(clip, true);
                    }
                }
                else
                {
                    var shift = 1 / scalablePictureBox.Zoom;
                    if (up)
                        FormProperty.DirectSpotPosition += new PointD(0, -shift);//CTRL + SHIFT + ↑
                    else if (down)
                        FormProperty.DirectSpotPosition += new PointD(0, shift);//CTRL + SHIFT + ↓
                    else if (right)
                        FormProperty.DirectSpotPosition += new PointD(shift, 0);//CTRL + SHIFT + →
                    else if (left)
                        FormProperty.DirectSpotPosition += new PointD(-shift, 0);//CTRL + SHIFT + ←
                }
            }
            else //シフトキーが押されていないとき
            {
                if (up || down || left || right)
                {
                    if (toolStripButtonImageSequence.Enabled) //シーケンシャルイメージモードの時
                    {
                        if ((left || up) && FormSequentialImage.SelectedIndex > 0)
                            FormSequentialImage.SelectedIndex--;// ←あるいは↑で イメージのインデックスを戻す
                        else if ((right || down) && FormSequentialImage.SelectedIndex < FormSequentialImage.MaximumNumber)
                            FormSequentialImage.SelectedIndex++;// →あるいは↓で イメージのインデックスを進める
                    }
                    else //現在読み込んでいる画像が存在するフォルダで、ファイル名順に画像を移動する
                    {
                        var files = Directory.GetFiles(FilePath);//まずフォルダ中の同じ拡張子のファイルを全部取得 260712Cl 配列のまま処理 (ToList コピー除去)
                        if (files.Length > 0)
                        {
                            Array.Sort(files);
                            var i = Array.IndexOf(files, FilePath + FileName);
                            if (i != -1)
                            {
                                if (i < files.Length - 1 && (right || down)) //260712Cl 配列化に伴い .Count→.Length
                                    ReadImage(files[i + 1]);
                                else if (i > 0 && (left || up))
                                    ReadImage(files[i - 1]);
                            }
                        }
                    }
                }
            }

            //else if (e.Control && scalablePictureBox.Focused)
            //{
            //    IsManualSpotMode = true;
            //    FormProperty.checkBoxManualMaskMode.Checked = true;
            //    Draw();
            //}

        }
    }

    private void FormMain_KeyUp(object sender, KeyEventArgs e)
    {
        if (e.KeyValue == 17 && IsManualSpotMode)
        {
            IsManualSpotMode = false;
            FormProperty.checkBoxManualMaskMode.Checked = false;
            Draw();
        }
    }

    #endregion

    #region 強度ヒストグラム関連


    public void SetFrequencyProfile()
    {
        maxIntensity = uint.MinValue;
        sumOfIntensity = 0;
        double sumOfSquare = 0;
        frequencyProfile = new Profile { Pt = new List<PointD>(Ring.Frequency.Count) }; //260712Cl 容量指定で再確保回避
        for (int i = 0; i < Ring.Intensity.Length; i++)
        {
            double intensity = Ring.Intensity[i];
            maxIntensity = Math.Max(maxIntensity, intensity);
            sumOfIntensity += intensity;
            sumOfSquare += intensity * intensity;
        }

        for (int i = 0; i < Ring.Frequency.Count; i++)
            frequencyProfile.Pt.Add(new PointD(Ring.Frequency.Keys[i], Ring.Frequency.Values[i])); //260712Cl 値を Values[i] で O(1) 参照 (旧: キー指定インデクサは毎回二分探索)
        graphControlFrequency.Profile = frequencyProfile;
        variance = Math.Sqrt((Ring.Intensity.Length * sumOfSquare - sumOfIntensity * sumOfIntensity) / Ring.Intensity.Length / (Ring.Intensity.Length - 1));
    }

    private void graphControlFrequency_LinePositionChanged()
    {
        if (graphControlFrequency.VerticalLines.Length == 2)
        {
            var max = Math.Max(graphControlFrequency.VerticalLines[0].X, graphControlFrequency.VerticalLines[1].X);
            if (trackBarAdvancedMaxInt.Maximum < max)
                trackBarAdvancedMaxInt.Value = trackBarAdvancedMaxInt.Maximum;
            else if (trackBarAdvancedMinInt.Minimum > max)
                trackBarAdvancedMaxInt.Value = trackBarAdvancedMaxInt.Minimum;
            else
                trackBarAdvancedMaxInt.Value = max;

            var min = Math.Min(graphControlFrequency.VerticalLines[0].X, graphControlFrequency.VerticalLines[1].X);
            if (trackBarAdvancedMinInt.Maximum < min)
                trackBarAdvancedMinInt.Value = trackBarAdvancedMinInt.Maximum;
            else if (trackBarAdvancedMinInt.Minimum > min)
                trackBarAdvancedMinInt.Value = trackBarAdvancedMinInt.Minimum;
            else
                trackBarAdvancedMinInt.Value = min;
        }
    }

    #endregion

    #region Program updates
    private async void programUpdatesToolStripMenuItem_Click(object sender, EventArgs e)
    {
        toolStripProgressBar.Visible = true;


        //260625Cl arm64 ビルドはアーキ専用インストーラ IPAnalyzer-setup_arm64.msi を取得する (WiX 移行 Phase C)。
        //         x64 (エミュ実行含む) は IPAnalyzer-setup.msi。旧名 IPAnalyzerSetup.msi は旧クライアント (installerAsset
        //         無し既定) 用に release.yml が同一バイトコピーを併置するため、新旧どちらの更新経路も到達可能。
        //         共有 ProgramUpdates.Check は資産存在 GET チェック付き (arm64 MSI が release 後に後付け添付される時間窓を案内)。
        //旧: (var Title, var Message, var NeedUpdate, var URL, var Path) = ProgramUpdates.Check(Version.Software, Version.VersionAndDate);
        var installerAsset = RuntimeInformation.ProcessArchitecture == Architecture.Arm64 ? "IPAnalyzer-setup_arm64.msi" : "IPAnalyzer-setup.msi";
        (var Title, var Message, var NeedUpdate, var URL, var Path) = ProgramUpdates.Check(Version.Software, Version.VersionAndDate, installerAsset);

        if (!NeedUpdate)
            MessageBox.Show(Message, Title, MessageBoxButtons.OK);
        else if (MessageBox.Show(Message, Title, MessageBoxButtons.YesNo) == DialogResult.Yes)
        {
            sw.Restart();
            try
            {
                //260712Cl ip 自体が IProgress<同型タプル> なので、Progress でラップし直す二重間接とクロージャを除去
                await ProgramUpdates.DownloadFileWithProgressAsync(URL, Path, ip, sw);
                if (ProgramUpdates.Execute(Path))
                    Close();
                else
                    MessageBox.Show(Crystallography.Localization.Loc(en: $"Failed to download {Path}. \r\nSorry!", ja: $"{Path} のダウンロードに失敗しました。\r\nすみません！", de: $"Download von {Path} fehlgeschlagen. \r\nEntschuldigung!", fr: $"Échec du téléchargement de {Path}. \r\nDésolé !", es: $"Error al descargar {Path}. \r\n¡Lo sentimos!", pt: $"Falha ao baixar {Path}. \r\nDesculpe!", it: $"Download di {Path} non riuscito. \r\nSpiacenti!", ru: $"Не удалось загрузить {Path}. \r\nИзвините!", zhHans: $"下载 {Path} 失败。\r\n抱歉！", zhHant: $"下載 {Path} 失敗。\r\n抱歉！", ko: $"{Path} 다운로드에 실패했습니다. \r\n죄송합니다!"), "Error!"); // 260625Cl Loc化
            }
            catch
            {
                MessageBox.Show(Crystallography.Localization.Loc(en: $"Failed update check. \r\nServer may be down. \r\nAccess https://github.com/seto77/{Version.Software}/releases/latest", ja: $"更新確認に失敗しました。\r\nサーバーがダウンしている可能性があります。\r\nhttps://github.com/seto77/{Version.Software}/releases/latest にアクセスしてください", de: $"Update-Prüfung fehlgeschlagen. \r\nDer Server ist möglicherweise nicht erreichbar. \r\nÖffnen Sie https://github.com/seto77/{Version.Software}/releases/latest", fr: $"Échec de la vérification des mises à jour. \r\nLe serveur est peut-être hors service. \r\nAccédez à https://github.com/seto77/{Version.Software}/releases/latest", es: $"Error al comprobar actualizaciones. \r\nEl servidor puede estar caído. \r\nAcceda a https://github.com/seto77/{Version.Software}/releases/latest", pt: $"Falha na verificação de atualizações. \r\nO servidor pode estar fora do ar. \r\nAcesse https://github.com/seto77/{Version.Software}/releases/latest", it: $"Controllo aggiornamenti non riuscito. \r\nIl server potrebbe non essere raggiungibile. \r\nVai su https://github.com/seto77/{Version.Software}/releases/latest", ru: $"Не удалось проверить обновления. \r\nСервер может быть недоступен. \r\nОткройте https://github.com/seto77/{Version.Software}/releases/latest", zhHans: $"检查更新失败。\r\n服务器可能已关闭。\r\n请访问 https://github.com/seto77/{Version.Software}/releases/latest", zhHant: $"檢查更新失敗。\r\n伺服器可能已關閉。\r\n請存取 https://github.com/seto77/{Version.Software}/releases/latest", ko: $"업데이트 확인에 실패했습니다. \r\n서버가 다운되었을 수 있습니다. \r\nhttps://github.com/seto77/{Version.Software}/releases/latest 에 접속하세요"), "Error"); // 260625Cl Loc化
            }
        }
    }

    private bool skipProgressEvent { get; set; } = false;
    /// <summary>
    /// 進捗状況を更新
    /// </summary>
    /// <param name="current"></param>
    /// <param name="total"></param>
    /// <param name="elapsedMilliseconds">経過時間</param>
    /// <param name="message">メッセージ</param>
    /// <param name="interval">何回に一回更新するか</param>
    /// <param name="sleep"></param>
    /// <param name="showPercentage"></param>
    /// <param name="showEllapsedTime"></param>
    /// <param name="showRemainTime"></param>
    /// <param name="digit"></param>
    private void reportProgress(long current, long total, long elapsedMilliseconds, string message,
        int sleep = 0, bool showPercentage = true, bool showEllapsedTime = true, bool showRemainTime = true, int digit = 1)
    {
        if (skipProgressEvent || current > total)
            return;
        skipProgressEvent = true;
        try
        {
            toolStripProgressBar.Maximum = int.MaxValue;
            var ratio = (double)current / total;
            toolStripProgressBar.Value = (int)(ratio * toolStripProgressBar.Maximum);
            var ellapsedSec = elapsedMilliseconds / 1000.0;
            var format = $"f{digit}";

            if (showPercentage) message += $" Completed: {(ratio * 100).ToString(format)} %.";
            if (showEllapsedTime) message += $" Elappsed: {ellapsedSec.ToString(format)} s.";
            if (showRemainTime) message += $" Remaining: {(ellapsedSec / current * (total - current)).ToString(format)} s.";

            toolStripStatusLabel.Text = message;

            //Application.DoEvents(); // 261111Cl コメントアウト: reportProgress は ip (コンストラクタで生成した Progress<T>) 経由でしか呼ばれず、UI スレッドへ非同期に Post 済み。再入の原因になるだけなので不要

            if (sleep != 0) Thread.Sleep(sleep);
        }
        catch (Exception ex) { Debug.WriteLine($"reportProgress failed: {ex}"); } //260712Cl 全例外黙殺をやめ最低限記録 (未使用変数警告も解消)
        skipProgressEvent = false;
    }
    private void reportProgress((long current, long total, long elapsedMilliseconds, string message) o)
        => reportProgress(o.current, o.total, o.elapsedMilliseconds, o.message);

    #endregion

    #region Sequential Image関連
    private void toolStripMenuItemAllSequentialImages_CheckedChanged(object sender, EventArgs e)
    {
        if (toolStripMenuItemAllSequentialImages.Checked)
            toolStripMenuItemSelectedSequentialImages.Checked = false;

        FormSequentialImage.setRadio();
    }

    private void toolStripMenuItemSelectedSequentialImages_CheckedChanged(object sender, EventArgs e)
    {
        if (toolStripMenuItemSelectedSequentialImages.Checked)
            toolStripMenuItemAllSequentialImages.Checked = false;
        FormSequentialImage.setRadio();
    }
    #endregion

    #region Rotate, Pollalization処理
    //public void FlipRotate_Pollalization_Background(bool zoomReset = true)
    /// <param name="calcFreq">261111Cl 追加: false なら強度頻度 (Ring.CalcFreq + SetFrequencyProfile) を計算しない。呼び出し側が直後に自分で計算する場合の二重計算を避ける</param>
    public void FlipRotate_Pollalization_Background(bool zoomReset = true, bool calcFreq = true) // 261111Cl 変更: calcFreq を追加
    {
        // 261125Cl 変更: 本体を TryApplyImageCorrections へ移した。外部 (マクロ・他フォーム) からの呼び出しはこのまま使えるよう、
        //   public void の入口として残す (戻り値は使わない)
        TryApplyImageCorrections(zoomReset, calcFreq);

        #region 261125Cl 変更前 (TryApplyImageCorrections へ移動)
        //if (Skip) return;

        //if (Ring.IntensityOriginal == null || Ring.Intensity.Length == 0 || pseudoBitmap.SrcValuesGray == null)
        //    return;

        //int originalWidth = Ring.SrcImgSizeOriginal.Width;
        //int originalHeight = Ring.SrcImgSizeOriginal.Height;

        //if (toolStripComboBoxRotate.SelectedIndex == 0 || toolStripComboBoxRotate.SelectedIndex == 2)
        //    Ring.SrcImgSize = new Size(Ring.SrcImgSizeOriginal.Width, Ring.SrcImgSizeOriginal.Height);
        //else
        //    Ring.SrcImgSize = new Size(Ring.SrcImgSizeOriginal.Height, Ring.SrcImgSizeOriginal.Width);

        //Ring.IP.SrcWidth = Ring.SrcImgSize.Width;
        //Ring.IP.SrcHeight = Ring.SrcImgSize.Height;
        //pseudoBitmap.Width = Ring.SrcImgSize.Width;
        //pseudoBitmap.Height = Ring.SrcImgSize.Height;
        //SrcImgSize = Ring.SrcImgSize;
        //scalablePictureBox.ResetMinimumZoomValue();

        ////Flip & Rotate処理ここから

        ////  Ring.Flip
        ////Ring.Intensity = Ring.FlipAndRotate(Ring.IntensityOriginal, Ring.IP.SrcWidth,
        ////    flipVerticallyToolStripMenuItem.Checked,
        ////    flipHorizontallyToolStripMenuItem.Checked,
        ////    toolStripComboBoxRotate.SelectedIndex);
        //// 261124Cl 変更: (1) Ring.Background は Ring.IntensityOriginal (変換前の座標) から登録されるので、反転・回転の前に原画像座標のまま引く
        ////               (2) FlipAndRotate の width は入力 (変換前) の行幅。90°/270°回転では Ring.IP.SrcWidth が既に交換済みなので originalWidth を渡す
        ////   反転・回転なし、または正方形画像では結果は従来と同一
        //var src = Ring.IntensityOriginal;
        //if (Ring.Background != null && Ring.Background.Length == src.Length)
        //    src = Ring.SubtractBackground(src, Ring.Background, FormProperty.numericBoxBackgroundCoeff.Value);
        //Ring.Intensity = Ring.FlipAndRotate(src, originalWidth,
        //    flipVerticallyToolStripMenuItem.Checked,
        //    flipHorizontallyToolStripMenuItem.Checked,
        //    toolStripComboBoxRotate.SelectedIndex);

        ////Flip & Rotate処理 ここまで

        ////Background補正ここから

        ////if (Ring.Background != null && Ring.Background.Length == Ring.Intensity.Length)
        ////    Ring.Intensity = Ring.SubtractBackground(Ring.Intensity, Ring.Background, FormProperty.numericBoxBackgroundCoeff.Value);
        //// 261124Cl 変更: Background 補正は上で反転・回転の前に済ませた
        ////Background補正ここまで

        ////偏光補正ここから
        //if (FormProperty != null && FormProperty.checkBoxCorrectPolarization.Checked)
        //{
        //    sw.Restart();
        //    #region Ringのスタティック関数に移動
        //    /*
        //    double SinTau = Math.Sin(IP.tau), CosTau = Math.Cos(IP.tau);
        //    double SinPhi = Math.Sin(IP.phi), CosPhi = Math.Cos(IP.phi), sinPhi2 = SinPhi * SinPhi, cosPhi2 = CosPhi * CosPhi, cosPhiSinPhi = CosPhi * SinPhi;
        //    double tanKsi = Math.Tan(IP.ksi);//
        //    double sinPhiSinTau = SinPhi * SinTau, cosPhiSinTau = CosPhi * SinTau;
        //    double numer1 = (cosPhiSinPhi - CosPhi * CosTau * SinPhi);
        //    double temp2 = (cosPhi2 + CosTau * sinPhi2);
        //    double temp3 = (cosPhi2 * CosTau + sinPhi2);
        //    double fd = IP.FilmDistance, fd2 = fd * fd;
        //    double sizeX = IP.PixSizeX, sizeY = IP.PixSizeY;
        //    double centX = IP.CenterX, centY = IP.CenterY;
        //    Func<double, double, double> coeff;
        //    if (FormProperty.radioButtonChiRight.Checked || FormProperty.radioButtonChiLeft.Checked)
        //        coeff = new Func<double, double, double>((x2, y2) => (1 - x2 / (x2 + y2 + fd2)));
        //    else
        //        coeff = new Func<double, double, double>((x2, y2) => (1 - y2 / (x2 + y2 + fd2)));

        //    //Parallel.Forを使わないほうが早い
        //    int i = 0;
        //    for (int pixY = 0; pixY < Ring.SrcImgSize.Height; pixY++)
        //    {
        //        double tempY = (pixY - centY) * sizeY;
        //        double temp4 = tempY * cosPhiSinTau + fd;
        //        double temp5 = tempY * numer1;
        //        double temp6 = tempY * temp3;
        //        double temp7 = tempY * tanKsi;

        //        for (int pixX = 0; pixX < Ring.SrcImgSize.Width; pixX++)
        //        {
        //            double tempX = (pixX - centX) * sizeX + temp7;
        //            double temp8 = fd / (temp4 - tempX * sinPhiSinTau);
        //            double x = (temp5 + tempX * temp2) * temp8;
        //            double y = (tempX * numer1 + temp6) * temp8;
        //            double x2 = x * x, y2 = y * y;
        //            Ring.Intensity[i] /= coeff(x2, y2);
        //            i++;
        //        }
        //    }
        //    */
        //    #endregion

        //    int index = FormProperty.radioButtonChiRight.Checked || FormProperty.radioButtonChiLeft.Checked ? 0 : 1;
        //    Ring.Intensity = Ring.CorrectPolarization(index);
        //    this.toolStripStatusLabel.Text = Crystallography.Localization.Loc(en: "Calculating Time (Polarization Correction):  ", ja: "計算時間 (偏光補正):  ", de: "Berechnungszeit (Polarisationskorrektur):  ", fr: "Temps de calcul (Correction de polarisation) :  ", es: "Tiempo de cálculo (Corrección de polarización):  ", pt: "Tempo de cálculo (Correção de polarização):  ", it: "Tempo di calcolo (Correzione di polarizzazione):  ", ru: "Время вычисления (Поляризационная коррекция):  ", zhHans: "计算时间（偏振校正）：  ", zhHant: "計算時間 (偏極化校正):  ", ko: "계산 시간 (Polarization Correction):  ") + (sw.ElapsedMilliseconds).ToString() + "ms";
        //}
        ////偏光補正ここまで

        ////Ring.CalcFreq();
        ////SetFrequencyProfile();//
        //if (calcFreq) // 261111Cl 変更: 全画素を処理する重い計算なので、呼び出し側が後で計算するときは省く
        //{
        //    Ring.CalcFreq();
        //    SetFrequencyProfile();
        //}

        ////pseudoBitmap.SrcValuesGray = [.. Ring.Intensity];
        ////pseudoBitmap.SrcValuesGrayOriginal = [.. Ring.Intensity];
        //// 261111Cl 変更: 全画素のコピーを 2 回 → 1 回にして両方に代入。どちらの配列も要素の書き換えは無い (PseudoBitmap のフィルタは新しい配列を返し、
        ////   SetOriginalGray は参照を戻すだけ。コンストラクタも同じ配列を両方に入れる設計)。Ring.Intensity とは別の配列のまま
        //double[] gray = [.. Ring.Intensity];
        //pseudoBitmap.SrcValuesGray = gray;
        //pseudoBitmap.SrcValuesGrayOriginal = gray;

        //// 261124Cl 追加 (C05, 作者判断 2026-11-24 推奨案 A): しきい値マスク (Ring.IsThresholdOver/Under) を、補正の済んだ Ring.Intensity で作り直す。
        ////   旧: しきい値欄の変更時と読込時 (反転・回転・補正の前の強度) にしか計算されず、連続画像でフレームを替えても前のフレームのマスクのままだった。
        ////   読込・反転・回転・背景・偏光の変更・フレーム切替はすべてここを通る。偏光補正オンのときは補正後の強度で判定するのでマスクが従来と少し変わる (作者了承済み)。
        ////   描画は直後の IntegralArea_Changed (SetMask → Draw) で 1 回だけ行うので、しきい値の計算の中の Draw は SkipDrawing で止める (261125Cl 以前の説明)
        ////   261125Cl 変更: 今は描画しない計算 (FormProperty.RecalcThresholdMasks) だけを呼ぶ (描画は直後の IntegralArea_Changed で 1 回だけ)
        //if (FormProperty != null && (FormProperty.checkBoxThresholdMax.Checked || FormProperty.checkBoxThresholdMin.Checked))
        //{
        //    //var skipDrawing = SkipDrawing;
        //    //SkipDrawing = true;
        //    //try { FormProperty.checkBoxThreshold_CheckedChanged(this, EventArgs.Empty); }
        //    //finally { SkipDrawing = skipDrawing; } // 261125Cl 変更前
        //    FormProperty.RecalcThresholdMasks(); // 261125Cl 変更: 描画しない計算だけを呼ぶので、SkipDrawing の一時切替は不要
        //}

        //IntegralArea_Changed(this, EventArgs.Empty);
        //if (zoomReset)
        //    scalablePictureBox.Zoom = 0;
        #endregion
    }

    /// <summary>
    /// 261125Cl 追加: 画像の補正 (背景・反転/回転・偏光補正・強度頻度・しきい値マスク) を行い、最後に積分領域を更新する (旧 FlipRotate_Pollalization_Background の本体)。
    /// 戻り値は末尾の IntegralArea_Changed まで走ったかどうか。false は旧 FlipRotate の早期 return と同じ条件 (Skip 中、または画像データなし) で何もせず抜けたことを表す。
    /// </summary>
    /// <param name="zoomReset">true なら最後にズームを全体表示へ戻す</param>
    /// <param name="calcFreq">261111Cl 追加: false なら強度頻度 (Ring.CalcFreq + SetFrequencyProfile) を計算しない。呼び出し側が直後に自分で計算する場合の二重計算を避ける</param>
    /// <param name="syncDetectorParameters">true なら偏光補正の前に SetIntegralProperty で IP (中心・カメラ長・ピクセルサイズ・傾き) を FormProperty の値へ同期する (IsImageReady のときだけ)。
    /// FormProperty.ApplyDetectorParameters から呼ぶとき用 (旧はその前の IntegralArea_Changed が同期していた)</param>
    internal bool TryApplyImageCorrections(bool zoomReset = true, bool calcFreq = true, bool syncDetectorParameters = false)
    {
        if (Skip) return false; // 261125Cl 変更: 旧と同じ条件で、戻り値 false を返す

        if (Ring.IntensityOriginal == null || Ring.Intensity.Length == 0 || pseudoBitmap.SrcValuesGray == null)
            return false; // 261125Cl 変更: 旧と同じ条件で、戻り値 false を返す

        int originalWidth = Ring.SrcImgSizeOriginal.Width;
        int originalHeight = Ring.SrcImgSizeOriginal.Height;

        if (toolStripComboBoxRotate.SelectedIndex == 0 || toolStripComboBoxRotate.SelectedIndex == 2)
            Ring.SrcImgSize = new Size(Ring.SrcImgSizeOriginal.Width, Ring.SrcImgSizeOriginal.Height);
        else
            Ring.SrcImgSize = new Size(Ring.SrcImgSizeOriginal.Height, Ring.SrcImgSizeOriginal.Width);

        Ring.IP.SrcWidth = Ring.SrcImgSize.Width;
        Ring.IP.SrcHeight = Ring.SrcImgSize.Height;
        //pseudoBitmap.Width = Ring.SrcImgSize.Width; // 261130Cl 変更前 (4 行)
        //pseudoBitmap.Height = Ring.SrcImgSize.Height;
        //SrcImgSize = Ring.SrcImgSize;
        //scalablePictureBox.ResetMinimumZoomValue();
        // 261130Cl 変更 (issue #11): 切り開き画像の表示中は、表示中の PseudoBitmap (切り開き画像) に元画像の寸法と強度を書き込まない。
        //   切り開きは末尾の IntegralArea_Changed → RequestUnroll で作り直され、元画像の表示に戻るときは initializeFilter が Ring.Intensity から作り直す
        SrcImgSize = Ring.SrcImgSize;
        if (!IsUnrolledShown)
        {
            pseudoBitmap.Width = Ring.SrcImgSize.Width;
            pseudoBitmap.Height = Ring.SrcImgSize.Height;
            scalablePictureBox.ResetMinimumZoomValue();
        }

        // 261125Cl 追加: 検出器パラメータの変更から呼ばれたときは、偏光補正 (Ring.CorrectPolarization が Ring.IP の幾何を読む) の前に IP を新しい値へ同期する。
        //   SrcImgSize が上で確定した後に行う。旧は呼び出し側 (DetectorParameters_Changed) の先の IntegralArea_Changed が同期していたので、
        //   その同期と同じく IsImageReady のときだけ行う (読込途中は従来どおり同期しない)
        if (syncDetectorParameters && IsImageReady)
            SetIntegralProperty();

        //Flip & Rotate処理ここから

        //  Ring.Flip
        //Ring.Intensity = Ring.FlipAndRotate(Ring.IntensityOriginal, Ring.IP.SrcWidth,
        //    flipVerticallyToolStripMenuItem.Checked,
        //    flipHorizontallyToolStripMenuItem.Checked,
        //    toolStripComboBoxRotate.SelectedIndex);
        // 261124Cl 変更: (1) Ring.Background は Ring.IntensityOriginal (変換前の座標) から登録されるので、反転・回転の前に原画像座標のまま引く
        //               (2) FlipAndRotate の width は入力 (変換前) の行幅。90°/270°回転では Ring.IP.SrcWidth が既に交換済みなので originalWidth を渡す
        //   反転・回転なし、または正方形画像では結果は従来と同一
        var src = Ring.IntensityOriginal;
        if (Ring.Background != null && Ring.Background.Length == src.Length)
            src = Ring.SubtractBackground(src, Ring.Background, FormProperty.numericBoxBackgroundCoeff.Value);
        Ring.Intensity = Ring.FlipAndRotate(src, originalWidth,
            flipVerticallyToolStripMenuItem.Checked,
            flipHorizontallyToolStripMenuItem.Checked,
            toolStripComboBoxRotate.SelectedIndex);

        //Flip & Rotate処理 ここまで

        //Background補正ここから

        //if (Ring.Background != null && Ring.Background.Length == Ring.Intensity.Length)
        //    Ring.Intensity = Ring.SubtractBackground(Ring.Intensity, Ring.Background, FormProperty.numericBoxBackgroundCoeff.Value);
        // 261124Cl 変更: Background 補正は上で反転・回転の前に済ませた
        //Background補正ここまで

        //偏光補正ここから
        if (FormProperty != null && FormProperty.checkBoxCorrectPolarization.Checked)
        {
            sw.Restart();
            #region Ringのスタティック関数に移動
            /*
            double SinTau = Math.Sin(IP.tau), CosTau = Math.Cos(IP.tau);
            double SinPhi = Math.Sin(IP.phi), CosPhi = Math.Cos(IP.phi), sinPhi2 = SinPhi * SinPhi, cosPhi2 = CosPhi * CosPhi, cosPhiSinPhi = CosPhi * SinPhi;
            double tanKsi = Math.Tan(IP.ksi);//
            double sinPhiSinTau = SinPhi * SinTau, cosPhiSinTau = CosPhi * SinTau;
            double numer1 = (cosPhiSinPhi - CosPhi * CosTau * SinPhi);
            double temp2 = (cosPhi2 + CosTau * sinPhi2);
            double temp3 = (cosPhi2 * CosTau + sinPhi2);
            double fd = IP.FilmDistance, fd2 = fd * fd;
            double sizeX = IP.PixSizeX, sizeY = IP.PixSizeY;
            double centX = IP.CenterX, centY = IP.CenterY;
            Func<double, double, double> coeff;
            if (FormProperty.radioButtonChiRight.Checked || FormProperty.radioButtonChiLeft.Checked)
                coeff = new Func<double, double, double>((x2, y2) => (1 - x2 / (x2 + y2 + fd2)));
            else
                coeff = new Func<double, double, double>((x2, y2) => (1 - y2 / (x2 + y2 + fd2)));

            //Parallel.Forを使わないほうが早い
            int i = 0;
            for (int pixY = 0; pixY < Ring.SrcImgSize.Height; pixY++)
            {
                double tempY = (pixY - centY) * sizeY;
                double temp4 = tempY * cosPhiSinTau + fd;
                double temp5 = tempY * numer1;
                double temp6 = tempY * temp3;
                double temp7 = tempY * tanKsi;

                for (int pixX = 0; pixX < Ring.SrcImgSize.Width; pixX++)
                {
                    double tempX = (pixX - centX) * sizeX + temp7;
                    double temp8 = fd / (temp4 - tempX * sinPhiSinTau);
                    double x = (temp5 + tempX * temp2) * temp8;
                    double y = (tempX * numer1 + temp6) * temp8;
                    double x2 = x * x, y2 = y * y;
                    Ring.Intensity[i] /= coeff(x2, y2);
                    i++;
                }
            }
            */
            #endregion

            int index = FormProperty.radioButtonChiRight.Checked || FormProperty.radioButtonChiLeft.Checked ? 0 : 1;
            Ring.Intensity = Ring.CorrectPolarization(index);
            this.toolStripStatusLabel.Text = Crystallography.Localization.Loc(en: "Calculating Time (Polarization Correction):  ", ja: "計算時間 (偏光補正):  ", de: "Berechnungszeit (Polarisationskorrektur):  ", fr: "Temps de calcul (Correction de polarisation) :  ", es: "Tiempo de cálculo (Corrección de polarización):  ", pt: "Tempo de cálculo (Correção de polarização):  ", it: "Tempo di calcolo (Correzione di polarizzazione):  ", ru: "Время вычисления (Поляризационная коррекция):  ", zhHans: "计算时间（偏振校正）：  ", zhHant: "計算時間 (偏極化校正):  ", ko: "계산 시간 (Polarization Correction):  ") + (sw.ElapsedMilliseconds).ToString() + "ms";
        }
        //偏光補正ここまで

        //Ring.CalcFreq();
        //SetFrequencyProfile();//
        if (calcFreq) // 261111Cl 変更: 全画素を処理する重い計算なので、呼び出し側が後で計算するときは省く
        {
            Ring.CalcFreq();
            SetFrequencyProfile();
        }

        //pseudoBitmap.SrcValuesGray = [.. Ring.Intensity];
        //pseudoBitmap.SrcValuesGrayOriginal = [.. Ring.Intensity];
        // 261111Cl 変更: 全画素のコピーを 2 回 → 1 回にして両方に代入。どちらの配列も要素の書き換えは無い (PseudoBitmap のフィルタは新しい配列を返し、
        //   SetOriginalGray は参照を戻すだけ。コンストラクタも同じ配列を両方に入れる設計)。Ring.Intensity とは別の配列のまま
        if (!IsUnrolledShown) // 261130Cl 追加
        {
        double[] gray = [.. Ring.Intensity];
        pseudoBitmap.SrcValuesGray = gray;
        pseudoBitmap.SrcValuesGrayOriginal = gray;
        }

        // 261124Cl 追加 (C05, 作者判断 2026-11-24 推奨案 A): しきい値マスク (Ring.IsThresholdOver/Under) を、補正の済んだ Ring.Intensity で作り直す。
        //   旧: しきい値欄の変更時と読込時 (反転・回転・補正の前の強度) にしか計算されず、連続画像でフレームを替えても前のフレームのマスクのままだった。
        //   読込・反転・回転・背景・偏光の変更・フレーム切替はすべてここを通る。偏光補正オンのときは補正後の強度で判定するのでマスクが従来と少し変わる (作者了承済み)。
        //   描画は直後の IntegralArea_Changed (SetMask → Draw) で 1 回だけ行うので、しきい値の計算の中の Draw は SkipDrawing で止める (261125Cl 以前の説明)
        //   261125Cl 変更: 今は描画しない計算 (FormProperty.RecalcThresholdMasks) だけを呼ぶ (描画は直後の IntegralArea_Changed で 1 回だけ)
        if (FormProperty != null && (FormProperty.checkBoxThresholdMax.Checked || FormProperty.checkBoxThresholdMin.Checked))
        {
            //var skipDrawing = SkipDrawing;
            //SkipDrawing = true;
            //try { FormProperty.checkBoxThreshold_CheckedChanged(this, EventArgs.Empty); }
            //finally { SkipDrawing = skipDrawing; } // 261125Cl 変更前
            FormProperty.RecalcThresholdMasks(); // 261125Cl 変更: 描画しない計算だけを呼ぶので、SkipDrawing の一時切替は不要
        }

        IntegralArea_Changed(this, EventArgs.Empty);
        //if (zoomReset) // 261130Cl 変更前
        if (zoomReset && IsUnrolledShown) // 261130Cl 追加: 元画像の表示範囲だけを、戻ったときに全体表示にする
            sourceView = null;
        else if (zoomReset)
            scalablePictureBox.Zoom = 0;
        return true; // 261125Cl 追加: 末尾の領域更新まで走った
    }

    #endregion

    #region 画像の統計情報関連

    private void tabControl1_Selected(object sender, TabControlEventArgs e)
    {
        scalablePictureBox.ShowAreaRectangle = tabControl1.SelectedIndex == 2;
    }
    public void SetStasticalInformation(bool renewArea = true)
    {
        #region 261111Cl 変更前
        ////矩形の大きさ情報
        //int left = Math.Max((int)(scalablePictureBox.AreaRectangle.X + 1), 0);
        //int top = Math.Max((int)(scalablePictureBox.AreaRectangle.Y + 1), 0);
        //int right = Math.Min((int)(scalablePictureBox.AreaRectangle.X + scalablePictureBox.AreaRectangle.Width), Ring.SrcImgSize.Width - 1);
        //int bottom = Math.Min((int)(scalablePictureBox.AreaRectangle.Y + scalablePictureBox.AreaRectangle.Height), Ring.SrcImgSize.Height - 1);
        //
        //var sb = new StringBuilder();
        //
        //var data = new List<double>();
        //for (int y = top; y <= bottom; y++)
        //    for (int x = left; x <= right; x++)
        //        data.Add(Ring.Intensity[Ring.SrcImgSize.Width * y + x]);
        //
        //if (data.Count == 0)
        //{
        //    textBoxStatisticsSelectedArea.Text = textBoxStatisticsSelectedAreaSequential.Text = "";
        //    return;
        //}
        //
        //sb.AppendLine($"Area:\t{data.Count.ToString()} pixels");
        //
        //double sumValue = data.Sum();
        //sb.AppendLine($"Sum:\t{sumValue.ToString("g9")}");
        //
        //double averageValue = data.Average();
        //sb.AppendLine($"Average:\t{averageValue.ToString("g9")}");
        //
        //double maxValue = data.Max();
        //int maxIndex = data.FindIndex(d1 => d1 == maxValue);
        //
        //Point maxValuePoint = new(maxIndex % (right - left + 1) + left, maxIndex / (right - left + 1) + top);
        //sb.AppendLine($"Max.:\t{maxValue.ToString("g9")} @ ({maxValuePoint.X}, {maxValuePoint.Y})");
        //
        //double minValue = data.Min();
        //int minIndex = data.FindIndex(d1 => d1 == minValue);
        //Point minValuePoint = new(minIndex % (right - left + 1) + left, minIndex / (right - left + 1) + top);
        //sb.AppendLine($"Min.:\t{minValue.ToString("g9")} @ ({minValuePoint.X}, {minValuePoint.Y})");
        //
        //double variance = data.Average(d => d * d) - sumValue * sumValue / data.Count / data.Count;
        //sb.AppendLine("Variance:\t" + variance.ToString("g9"));
        //
        //textBoxStatisticsSelectedArea.Text = sb.ToString();
        //
        //if (SequentialImageMode && renewArea)
        //{
        //    var dataList = new List<List<double>>();
        //    sb.Clear();
        //    for (int i = 0; i < Ring.SequentialImageIntensities.Count; i++)
        //    {
        //        dataList.Add([]);
        //        for (int y = top; y <= bottom; y++)
        //            for (int x = left; x <= right; x++)
        //                dataList[i].Add(Ring.SequentialImageIntensities[i][Ring.SrcImgSize.Width * y + x]);
        //    }
        //    sb.AppendLine("No.\tAverage\tMax.\tMin\tVariance");
        //    for (int i = 0; i < Ring.SequentialImageIntensities.Count; i++)
        //    {
        //        sumValue = dataList[i].Sum();
        //        averageValue = dataList[i].Average();
        //        variance = dataList[i].Average(d => d * d) - sumValue * sumValue / dataList[i].Count / dataList[i].Count;
        //        maxValue = dataList[i].Max();
        //        minValue = dataList[i].Min();
        //        sb.AppendLine($"#{i.ToString("000")}\t{averageValue.ToString("g6")}\t{maxValue.ToString("g6")}\t{minValue.ToString("g6")}\t{variance.ToString("g6")}");
        //
        //
        //    }
        //    textBoxStatisticsSelectedAreaSequential.Text = sb.ToString();
        //}
        #endregion
        // 261111Cl 変更: 矩形内を List<double> にコピーしてから LINQ を 7 パス (Sum/Average/Max/FindIndex/Min/FindIndex/Average) 回していた
        //   → 行の span を 1 パスで走査して、和・二乗和・最大・最小と、それぞれ最初に現れた位置を集計 (FindIndex と同じく最初の位置)。
        //   コピー (最大で画像全体 × 8 バイト) も無くなる。二乗和は元 (Average(selector) = 逐次和) と同じ順でビット一致。
        //   和は元が SimdLinq の SIMD 和だったので、逐次和とは丸め誤差の範囲で異なりうる (表示は g9)。NaN は最大・最小の候補から除く
        var area = scalablePictureBox.AreaRectangle;
        if (!double.IsFinite(area.X) || !double.IsFinite(area.Y) || !double.IsFinite(area.Width) || !double.IsFinite(area.Height)) // 261111Cl 追加: NaN の矩形が (int) 変換で 0 になり、画素 (0,0) の統計を出していた
        {
            textBoxStatisticsSelectedArea.Text = textBoxStatisticsSelectedAreaSequential.Text = "";
            return;
        }
        //矩形の大きさ情報
        int left = Math.Max((int)(area.X + 1), 0);
        int top = Math.Max((int)(area.Y + 1), 0);
        // 261130Cl 追加 (issue #11): 切り開き画像の表示中は、表示中の画像の寸法と強度で集計する (以前は元画像の同じ添字の画素を集計していた)
        var (statWidth, statHeight, statValues) = IsUnrolledShown ? (pseudoBitmap.Width, pseudoBitmap.Height, pseudoBitmap.SrcValuesGray) : (Ring.SrcImgSize.Width, Ring.SrcImgSize.Height, Ring.Intensity);
        //int right = Math.Min((int)(area.X + area.Width), Ring.SrcImgSize.Width - 1); // 261130Cl 変更前
        //int bottom = Math.Min((int)(area.Y + area.Height), Ring.SrcImgSize.Height - 1);
        int right = Math.Min((int)(area.X + area.Width), statWidth - 1);
        int bottom = Math.Min((int)(area.Y + area.Height), statHeight - 1);
        int areaWidth = right - left + 1;

        // 矩形内を行の順 (元の List への Add と同じ順) に 1 パスで集計する
        (int count, double sum, double sumSq, double max, int maxIndex, double min, int minIndex) areaStatistics(double[] src)
        {
            int count = 0, maxIndex = -1, minIndex = -1;
            double sum = 0, sumSq = 0, max = double.NaN, min = double.NaN;
            if (areaWidth <= 0) return (0, 0, 0, max, maxIndex, min, minIndex);
            for (int y = top; y <= bottom; y++)
                //foreach (var v in src.AsSpan(Ring.SrcImgSize.Width * y + left, areaWidth)) // 261130Cl 変更前
                foreach (var v in src.AsSpan(statWidth * y + left, areaWidth))
                {
                    sum += v;
                    sumSq += v * v;
                    if (maxIndex < 0 ? !double.IsNaN(v) : v > max) { max = v; maxIndex = count; }
                    if (minIndex < 0 ? !double.IsNaN(v) : v < min) { min = v; minIndex = count; }
                    count++;
                }
            return (count, sum, sumSq, max, maxIndex, min, minIndex);
        }

        var sb = new StringBuilder();

        //var (dataCount, sumValue, sumOfSquares, maxValue, maxIndex, minValue, minIndex) = areaStatistics(Ring.Intensity); // 261130Cl 変更前
        var (dataCount, sumValue, sumOfSquares, maxValue, maxIndex, minValue, minIndex) = areaStatistics(statValues);

        if (dataCount == 0)
        {
            textBoxStatisticsSelectedArea.Text = textBoxStatisticsSelectedAreaSequential.Text = "";
            return;
        }

        sb.AppendLine($"Area:\t{dataCount.ToString()} pixels");

        sb.AppendLine($"Sum:\t{sumValue.ToString("g9")}");

        double averageValue = sumValue / dataCount;
        sb.AppendLine($"Average:\t{averageValue.ToString("g9")}");

        Point maxValuePoint = new(maxIndex % areaWidth + left, maxIndex / areaWidth + top);
        sb.AppendLine($"Max.:\t{maxValue.ToString("g9")} @ ({maxValuePoint.X}, {maxValuePoint.Y})");

        Point minValuePoint = new(minIndex % areaWidth + left, minIndex / areaWidth + top);
        sb.AppendLine($"Min.:\t{minValue.ToString("g9")} @ ({minValuePoint.X}, {minValuePoint.Y})");

        double variance = sumOfSquares / dataCount - sumValue * sumValue / dataCount / dataCount;
        sb.AppendLine("Variance:\t" + variance.ToString("g9"));

        textBoxStatisticsSelectedArea.Text = sb.ToString();

        if (IsUnrolledShown) // 261130Cl 追加: 連番の表は元画像の各フレームの値なので、切り開き画像の表示中は出さない
            textBoxStatisticsSelectedAreaSequential.Text = "";
        //if (SequentialImageMode && renewArea) // 261130Cl 変更前
        else if (SequentialImageMode && renewArea)
        {
            sb.Clear();
            sb.AppendLine("No.\tAverage\tMax.\tMin\tVariance");
            for (int i = 0; i < Ring.SequentialImageIntensities.Count; i++)
            {
                (dataCount, sumValue, sumOfSquares, maxValue, _, minValue, _) = areaStatistics(Ring.SequentialImageIntensities[i]);
                averageValue = sumValue / dataCount;
                variance = sumOfSquares / dataCount - sumValue * sumValue / dataCount / dataCount;
                sb.AppendLine($"#{i.ToString("000")}\t{averageValue.ToString("g6")}\t{maxValue.ToString("g6")}\t{minValue.ToString("g6")}\t{variance.ToString("g6")}");
            }
            textBoxStatisticsSelectedAreaSequential.Text = sb.ToString();
        }
    }

    private void buttonMag_Click(object sender, EventArgs e)
    {
        var name = (sender as Button).Name;
        if (name.Contains("Mag1"))
            scalablePictureBox.Zoom = 1;
        else if (name.Contains("Mag2"))
            scalablePictureBox.Zoom = 2;
        else if (name.Contains("Mag4"))
            scalablePictureBox.Zoom = 4;
        else if (name.Contains("Mag_2"))
            scalablePictureBox.Zoom = 0.5;
        else if (name.Contains("Mag_4"))
            scalablePictureBox.Zoom = 0.25;
        else if (name.Contains("Mag_8"))
            scalablePictureBox.Zoom = 0.125;
        else if (name.Contains("Mag_16"))
            scalablePictureBox.Zoom = 0.0625;
    }



    bool skipSelectedAreaChangedEvent = false;
    private void numericUpDownSelectedArea_ValueChanged(object sender, EventArgs e)
    {
        if (skipSelectedAreaChangedEvent)
            return;
        double left = Math.Max((double)Math.Min(numericUpDownSelectedAreaX1.Value, numericUpDownSelectedAreaX2.Value), 0);
        double right = Math.Min((double)Math.Max(numericUpDownSelectedAreaX1.Value, numericUpDownSelectedAreaX2.Value), scalablePictureBox.PseudoBitmap.Width - 1); // 261130Cl 変更: 表示中の画像の幅 (旧 Ring.SrcImgSize.Width)
        double top = Math.Max((double)Math.Min(numericUpDownSelectedAreaY1.Value, numericUpDownSelectedAreaY2.Value), 0);
        double bottom = Math.Min((double)Math.Max(numericUpDownSelectedAreaY1.Value, numericUpDownSelectedAreaY2.Value), scalablePictureBox.PseudoBitmap.Height - 1); // 261130Cl 変更: 表示中の画像の高さ (旧 Ring.SrcImgSize.Height)

        scalablePictureBox.AreaRectangle = new RectangleD(left - 0.5, top - 0.5, right - left + 1, bottom - top + 1);
        scalablePictureBox.Refresh();

        SetStasticalInformation(true);
    }

    #endregion

    

  
}
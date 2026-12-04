# 更新履歴

<!-- 261202Cl 新設: GitHub の Release ページには 1 行の要約とダウンロードの表だけを載せ、各版の詳細はこの頁に書く (作者指示。ReciPro と同じ形)。
     v.3.983 以降の版は節を作って書く。「それ以前の版」は IPAnalyzer/Version.cs の History から機械で写した。 -->

IPAnalyzer の各版で何が変わったかをこの頁にまとめます。GitHub の [Release ページ](https://github.com/seto77/IPAnalyzer/releases) には各版の 1 行の要約とダウンロードのリンクだけを載せ、詳細はここに書きます。v.3.983 以降の版にはそれぞれ節があります。それより前の版は、バージョン履歴の 1 行の文を最後に並べます。

## v.3.984 (2026-12-04)

積分領域を非常に細い扇形 (0.01° など) にすると、プロファイルがすべて 0 になる不具合を修正しました。

- **扇形の積分 (修正)**: 積分領域 (**画像範囲の設定 (Integral Region)** → **扇形 (Sector)**) の扇形の幅がおよそ 1 画素より狭いところでは、画素の中心が扇形の中にあるときだけその画素を使っていたため、プロファイルがすべて 0 になったり、空のビン (プロファイルの点。横軸の 1 ステップ分) が多くなったりしました。幅 w 度の扇形は、中心から約 57/w 画素以内で 1 画素より狭くなります (0.01° ならほぼ全域、0.1° なら約 570 画素以内、1° なら約 60 画素以内)。扇形に少しでも掛かる画素はすべて領域に入れ、扇形の縁に掛かる画素は、扇形の中にある部分だけを積分に使うようにしました。散乱角積算 (横軸が 2θ・d 値・長さ)・偏角積算・切り開き画像のすべてで、フラットパネル (平面) とガンドルフィ (円筒) の両方の検出器に効きます。0.01° の扇形での試験では、強度のあるビンの割合が、傾きのほとんど無い検出器で 0 % から 93.5 % に、傾いた検出器で 7.8 % から 95.6 % に増えました (後者の全周は 96.9 %)。ほかの空のビンは、主に計数が 0 だった画素のところです。以前の版で細い扇形を積分した結果は、積分し直してください。
- **ふつうの幅の扇形**: 両側の縁の画素の数え方だけが変わるので、プロファイルはわずかに変わります。2 枚の画像での試験では、変化は、20° の扇形で最大強度の 0.13 % 以下、1° の扇形で 2.3 % 以下でした (散乱角積算)。偏角積算では、扇形の両端の 2 つのビンだけが変わりました。矩形の領域と方位角分割解析 (常に全周で積分します) は、扇形を使いません。
- **表示**: 画像の上に描く扇形は、扇形に少しでも掛かる画素をすべて含むようになりました (積分に使う画素と一致します)。そのため細い扇形は、角度で決まる幅より両側に 1 画素ほど (縁が斜めのところでは最大 1.4 画素ほど) 太く見えます。積分では、縁の画素のうち扇形の中にある部分だけを使います。
- **d 値 (修正)**: d の 1 ステップが検出器の上で約 0.7 画素より狭いところ (大きい d、または細かいステップ) では、画素の低角側の部分が、掛かっているビンに分けられず、1 つのビンにまとめて入っていました。細い扇形ではそこに空のビンができ、ほかの領域でも、その範囲のピークの形がわずかに崩れていました。CeO2 の 2 枚の画像の全周での試験では、ステップが 0.005 Å のとき、変わったのはピークの無い d = 3.3 Å より大きいところだけで、差は最大強度の 0.01 % 以下でした。ステップが 0.001 Å のときは、最も強いピーク (111、d = 3.12 Å) の高さが最大 1.1 %、面積が 0.05 % 以下、位置が 0.0003 Å 以下だけ変わりました。この精度が必要なら、大きい d や細かいステップの d 値プロファイルは積分し直してください。散乱角積算の 2θ・長さと偏角積算の全周のプロファイルは変わりません。
- **スポット検出 (Mask Spots) (修正)**: スポット検出は、各画素を、同じ半径の帯 (幅 1 画素の輪) のほかの画素と比べます。その帯に積分領域の画素が 2 個未満しかないとき (非常に細い扇形で起きる) は、その画素の強度が 0 より大きければスポットとみなし、周りの画素もマスクしていました。そのため扇形のほとんどがマスクされ、プロファイルがほとんど、またはすべて 0 になることがありました (**「１次元化」前にスポット検出** でも同じです)。そのような帯ではスポットを探さないようにしたので、非常に細い扇形では、スポットはほとんど見つかりません。強いスポットは、必要なら **マスクをマニュアル設定** でマスクしてください。
- **細い扇形の限界**: 非常に細い扇形では、各ビンに入る画素が少ないので、プロファイルのノイズが多くなり、強度が 0 の画素しか入らないビンは 0 になります。積分範囲の最初と最後のビンは、修正後も空になることがあります。範囲の端では、今も画素の中心が範囲の中にあるかどうかで画素を選ぶためです。範囲は必要より少し広めに取ってください。
- **ライブラリ**: 共有ライブラリ (Crystallography) を更新しました。ほかのソフトウェア向けの変更も入っていますが、それらは IPAnalyzer の動作に影響しません。

## v.3.983 (2026-12-02)

背景のある画像での **中心位置 (Find Center)** を改良しました。共有ライブラリを更新しました。

- **中心位置 (Find Center)**: 2 次元 Pseudo-Voigt フィッティングで、一定の背景をピークと一緒に求めるようにしました。v.3.982 では背景を 0 に固定していたため、ダイレクトスポットのまわりの背景が高いと中心がずれることがありました。マスクなしの 23 画像での試験では、既定の探索範囲 (±8 px) で、別に求めた基準の中心からの距離が最大 0.08 px (v.3.982 は 0.50 px)、46 条件 (1 画像につき初期位置 2 つ) のすべてで 0.1 px 以内でした (v.3.982 は 43 条件)。画像の中クリックと Auto Procedure も中心位置の検出を使うので、結果が v.3.982 と変わることがあります。
- **中心位置の限界**: 探索範囲が広く、ほかの明るい斑点が入るとき (試験では 12 px 以上) は、中心が外れることがあります。マスクがピークの近くまで掛かるとき (試験では、ピークの半値半幅の位置まで、または飽和したピークの中心から 2 px まで) は、v.3.982 より悪くなることがあります。そのようなときは、画像の上で位置を確かめてください。
- **起動 (修正)**: IPAnalyzer を 2 つ同時に起動すると、空フォルダの整理に失敗して、読み込みが途中で止まることがありました。整理に失敗しても起動を続けるようにしました。
- **ライブラリ**: 共有ライブラリ (Crystallography・Crystallography.Controls) を更新しました。結晶パネルの小さな修正を含みます。

## それ以前の版

### 2026

- **ver3.982** (2026/11/30) Migrated to .NET 11 (the MSI version requires .NET Desktop Runtime 11.0). Added nine GUI languages, corrected unrolled images and their chi settings, made brute-force optimization much faster, and fixed many bugs. (see <https://github.com/seto77/IPAnalyzer/issues/11>)
- **ver3.981** (2026/06/25) GUIのバグ修正。多言語対応.
- **ver3.980** (2026/06/08) Added support for the new image format: Rigaku 2D-PXD Image Header Format / d\*TREK extended.
- **ver3.979** (2026/06/02) Added a portable ZIP distribution (no-install, self-contained) in addition to the installer.
- **ver3.978** (2026/05/29) Enhanced the Auto Procedure feature (added keyword matching support).
- **ver3.977** (2026/04/14) Refactored Macro class with encapsulated FormMain API and migrated help to [Help] attributes.
- **ver3.976** (2026/04/13) Fixed bugs in the Find Parameter feature.
- **ver3.975** (2026/04/10) Added support for FlatPanel Rad-Xcam3030 and fixed bugs on Radicon1520.
- **ver3.974** (2026/04/06) Reduced the size of the installer package.
- **ver3.973** (2026/01/21) Fixed bugs on loading \*.nxs files.
- **ver3.972** (2026/01/16) Fixed bugs on loading \*.nxs files.

### 2025

- **ver3.971** (2025/12/12) Fixed bugs on program update and crysta database functions.
- **ver3.970** (2025/11/26) The framework has been changed to .Net Desktop Runtime 10.0.
- **ver3.969** (2025/11/06) Fixed minor bugs of 'Find Parameter (geometrically)'.
- **ver3.968** (2025/10/23) Fixed minor bugs. Added file name options.
- **ver3.967** (2025/09/26) Fixed a minor bug on load/save registry.
- **ver3.966** (2025/08/29) Fixed a bug on NeXus Data Format (\*.nxs).
- **ver3.965** (2025/05/20) Fixe minor bugs.
- **ver3.964** (2025/05/17) Compatible with NeXus Data Format (\*.nxs).
- **ver3.963** (2025/05/04) Fixed minor bugs (see <https://github.com/seto77/IPAnalyzer/issues/6>)
- **ver3.962** (2025/04/25) Merged the two pull requests (<https://github.com/seto77/IPAnalyzer/pull/3> and <https://github.com/seto77/IPAnalyzer/pull/5>) (thx to Tsuruoka-san!).
- **ver3.961** (2025/04/16) Compatible with Rad-icon detectors with a resolution of 2080 x 2238.

### 2024

- **ver3.960** (2024/12/07) The framework has been changed to .Net Desktop Runtime 9.0.
- **ver3.959** (2024/11/04) Improved the stability of the 'Auto Procedure' function.
- **ver3.957** (2024/11/01) Improved the stability of the 'Auto Procedure' function.
- **ver3.956** (2024/02/27) Minor change: The data of Rad-icon1520 (\*.raw) is treated as 16-bit signed integer.

### 2023

- **ver3.955** (2023/12/13) Fixed bugs on loading Rad-icon1520 files (\*.raw).
- **ver3.953** (2023/11/29) Fixed bugs on 'Azimuthal Division Analysis' mode.
- **ver3.952** (2023/11/27) The target framework has been changed to .Net Desktop Runtime 8.0. Fixed a minor bug (thx to Okazaki-san!).
- **ver3.951** (2023/10/07) The drawing range of the previous image can be inherited.
- **ver3.950** (2023/10/05) Improved 'Auto Procedure'.
- **ver3.948** (2023/07/18) Fixed a minor bug.
- **ver3.947** (2023/06/28) Improved compatibility for \*.img file output from ADXV
- **ver3.946** (2023/04/22) Changed profile format to '\*.pdi2'.
- **ver3.945** (2023/03/18) Fixed a minor bug.
- **ver3.944** (2023/03/07) Fixed a minor bug.
- **ver3.943** (2023/03/07) Fixed bugs on the 'Macro function'.
- **ver3.942** (2023/02/06) Improved 'Auto Procedure'
- **ver3.941** (2023/01/30) Added: Polygon mask mode for the mask option.
- **ver3.940** (2023/01/27) Improved azimuthal division analysis functionality.
- **ver3.939** (2023/01/23) Fixed minor bugs on 'Auto Procedure'.

### 2022

- **ver3.938** (2022/11/28) Fixed a minor bug on 'Find Parameter'.
- **ver3.937** (2022/11/16) Target framework has been changed to .Net Desktop Runtime 7.0.
- **ver3.936** (2022/11/07) Supported reading '\*.img' files output from ADXV.
- **ver3.935** (2022/10/15) Fixed a bug when saving Tiff file that contains multiple images.
- **ver3.933** (2022/07/20) Fixed a bug on Find Parameter (brute force).
- **ver3.932** (2022/06/29) Improved a sequential image loading.
- **ver3.931** (2022/06/26) Improved macro function and top form design.

### 2021

- **ver3.930** (2021/12/01) Fixed a bug on generating unrolled images.
- **ver3.929** (2021/11/30) Added color scales and scale line drawing.
- **ver3.928** (2021/11/23) Fixed a minor bug.
- **ver3.927** (2021/11/22) Fixed bugs on a GUI design.
- **ver3.926** (2021/11/18) Fixed bugs on loading a parameter file (\*.prm).
- **ver3.920** (2021/11/12) Target framework has been changed to .Net 6.0.
- **ver3.918** (2021/11/03) Fixed a minor bug on reading parameter files.
- **ver3.917** (2021/10/15) Fixed the problem on the Macro function.
- **ver3.916** (2021/10/12) Fixed the problem of broken design at high DPI.
- **ver3.915** (2021/10/11) Added the exporting function as GSAS format.
- **ver3.914** (2021/09/21) Fixed minor bugs about the sequential image mode.
- **ver3.913** (2021/09/08) Improved mask options. Fixed a bug on 'd-spacing mode'. Improved compatibility of HDF5.
- **ver3.912** (2021/08/17) Improved compatibility when importing HDF5 files.
- **ver3.911** (2021/08/10) Renewed 'Find parameter (brute force)'.
- **ver3.910** (2021/07/19) Fixed a minor bug on 'Fitting parameter'
- **ver3.909** (2021/07/10) Fixed a minor bug on 'Fitting parameter'
- **ver3.908** (2021/07/01) Target framework has been changed to .Net 5.0
- **ver3.907** (2021/05/02) Improved: Image rendering speed and processing speed of 'Find center'
- **ver3.906** (2021/05/01) Improved: Speeding up 'Get Profile' and GUI response. Added: mask options.

### 2020

- **ver3.904** (2020/12/18) Improved macro functions.
- **ver3.903** (2020/12/11) Fixed a bug when loading TIFF format.
- **ver3.902** (2020/12/02) Fixed minor bugs.
- **ver3.901** (2020/11/17) Added a new image format (\*.raw file used in PF)
- **ver3.900** (2020/11/16) Fixed a bug when loading Rad-icon file.
- **ver3.899** (2020/10/31) Improved: Speeding up 'Get Profile'.
- **ver3.898** (2020/10/25) Fixed a bug on loading ITEX image.
- **ver3.897** (2020/10/25) Improved SACLA EH5 mode.
- **ver3.896** (2020/10/15) Fixed minor bugs (Find Center, Correction of polarization, etc.).
- **ver3.895** (2020/08/13) Fixed bugs on Macro functions.
- **ver3.894** (2020/08/08) Improved SACLA EH5 mode.
- **ver3.893** (2020/07/28) Improved SACLA EH5 mode.
- **ver3.892** (2020/06/24) Added 'Summation' mode for a sequential image
- **ver3.891** (2020/04/10) Fixed a minor bug on 'Program update function'
- **ver3.890** (2020/04/09) Added an image format: 32 bit signed Tiff (output of PILATUS CdSe detector).
- **ver3.889** (2020/03/11) Minor improvements to the macro functions.
- **ver3.888** (2020/03/03) Fixed a minor bug on distribution problem.
- **ver3.887** (2020/03/01) Changed: Distribution site is changed to GitHub.
- **ver3.886** (2020/02/28) Improved: Sacla XFEL option.

### 2019

- **ver3.885** (2019/11/11) Fixed a minor bug on loading sequential image.
- **ver3.884** (2019/11/07) Fixed a minor bug on the ’Find parameter' function.
- **ver3.881** (2019/10/06) Fixed a minor bug on the ’Find parameter' function.
- **ver3.88** (2019/04/10) Changed the installer. ClickOnce version will be not maintained in the future.
- **ver3.875** (2019/03/21) Fixed a minor bug on a background subtraction option.
- **ver3.874** (2019/03/19) Added a background subtraction option.
- **ver3.873** (2019/03/18) Minor improvements for sequential image mode.
- **ver3.872** (2019/03/15) Added a new image format (Dexlea co, \*.smv file.).
- **ver3.871** (2019/03/03) Minor bug fixed: the definition of sector angle is modified correctly.
- **ver3.870** (2019/02/20) Changed .Net framework version to 4.7.2.

### 2018

- **ver3.869** (2018/11/20) Modified some incosistensies.
- **ver3.868** (2018/09/04) Renewed libraries.
- **ver3.867** (2018/09/04) Fixed a minor bug.
- **ver3.866** (2018/08/21) Fixed a minor bug.

### 2017

- **ver3.865** (2017/12/14) Fixed a minor bug.
- **ver3.864** (2017/12/03) Fixed a minor bug.
- **ver3.863** (2017/07/18) Added a new image format.
- **ver3.862** (2017/04/26) Fix a bug related with a change on 2016/12/28. Improved a SACLA EH5 optimization.
- **ver3.861** (2017/01/13) Fix a bug related with a change on 2016/12/28.

### 2016

- **ver3.86** (2016/12/28) Fix a bug on 'Get Profile' for diffraction patterns which include 2 theta \> 90 deg.
- **ver3.851** (2016/12/16) Bug fix for a function of rotate image. Improved a SACLA EH5 optimization.
- **ver3.85** (2016/12/04) Added options to rotate image. A rotation angle was automatically saved for each image format
- **ver3.84** (2016/12/02) Added readable image format: '\*.raw' file from RadIcon 2064x1548 detectors.
- **ver3.837** (2016/07/09) Improved: A color tiff format (RGB and ARGB) is possible to be read as a gray scale image, where red channel is only used.
- **ver3.836** (2016/07/06) Fixed a minor bug.
- **ver3.835** (2016/06/13) Fixed a problem on \*.h5 file loading, and improved saving/loading SACLA EH5 parameters.
- **ver3.834** (2016/05/31) Minor bug fixed.
- **ver3.832** (2016/05/31) Minor bug fixed.
- **ver3.83** (2016/05/21) Improved the unrolled image function for Gandolfi images.
- **ver3.82** (2016/04/18) Improved the save parameter option.
- **ver3.81** (2016/02/24) Added a 'Polarization Correction' option.
- **ver3.80** (2016/01/15) Fixed a major bug on the 'Get Profile' algorithm where cos\^3 correction had been not made. The present version fixed this problem.
- **ver3.79** (2016/01/06) Added gandolfi camera options.

### 2015

- **ver3.784** (2015/12/23) Fixed minor bugs on initial loading.
- **ver3.782** (2015/12/18) Fixed minor bugs.
- **ver3.781** (2015/11/30) Fixed minor bugs.
- **ver3.78** (2015/11/16) Added a new image format (\*.img) for CCD detector made by ADSC.
- **ver3.776** (2015/10/31) Fixed a minor bug on reading his (Perkin Elmer co.) files.
- **ver3.775** (2015/09/24) Fixed a minor bug on reading his (Perkin Elmer co.) files.
- **ver3.774** (2015/09/16) Fixed a minor bug on reading/writing TIFF files.
- **ver3.773** (2015/08/28) Fixed a minor bug on reading/writing TIFF files.
- **ver3.772** (2015/08/22) Fixed a minor bug on reading/writing TIFF files.
- **ver3.771** (2015/08/19) Fixed a minor bug on reading HDF5 files.
- **ver3.77** (2015/08/09) Added: Enabled to read multipule-image tiff file.
- **ver3.76** (2015/04/12) Improved 'Find Center' function.
- **ver3.753** (2015/04/05) Fixed a minor bug on 'Find Center'.
- **ver3.752** (2015/01/27) Added built-in functions to macro.
- **ver3.751** (2015/01/15) Fixed minor bugs on a calculation of the selected sector region.

### 2014

- **ver3.75** (2014/12/26) Improved macro functions (still under construction).
- **ver3.742** (2014/12/17) Improved macro functions (still under construction).
- **ver3.741** (2014/12/09) Added macro function (under construction).
- **ver3.74** (2014/12/03) Improved SACLA EH5 option.
- **ver3.732** (2014/12/02) Fixed a minor bug on 'Draw Ring'.
- **ver3.731** (2014/11/14) Improved: Enabled to translate image by mouse right drag.
- **ver3.73** (2014/11/13) Added: Statistical information for selected area.
- **ver3.724** (2014/11/12) Fixed minor bugs.
- **ver3.723** (2014/11/11) Fixed minor bugs.
- **ver3.722** (2014/11/11) Inproved input form for SACLA EH5 beamline.
- **ver3.721** (2014/11/10) Fixed minor bugs.
- **ver3.72** (2014/10/08) Added readable image format: HDF5 (\*.h5) from SACLA EH5 beamline
- **ver3.712** (2014/10/06) Added options for sequential image mode: Getting sequential or average profiles options
- **ver3.711** (2014/10/04) Improved for sequential image mode: serial number is displayed on menu and is also sent to PDIndexer
- **ver3.71** (2014/09/30) Added readable image format: tiff with 32-bit floating value.
- **ver3.70** (2014/09/29) Added Sequential Image mode (for \*.his image).
- **ver3.61** (2014/07/02) Added a new image format: '\*.his' file(Perkin Elmer co., Flat panel CCD).
- **ver3.603** (2014/03/13) Fixed a minor bug on 'Find Parameter'.

### 2013

- **ver3.602** (2013/12/17) Improved language option.
- **ver3.601** (2013/12/14) Fixed minor bugs.
- **ver3.60** (2013/12/08) Inproved stabilities and speed of 'Find Parameter'
- **ver3.595** (2013/11/11) Fixed a minor bug on 'Find Parameter'
- **ver3.594** (2013/11/10) Fixed a minor bug on whole design
- **ver3.593** (2013/11/06) Fixed a minor bug on clipboard operation
- **ver3.592** (2013/07/06) Fixed a minor bug in Find Parameter
- **ver3.591** (2013/02/26) Changed adress of help page.
- **ver3.59** (2013/02/25) Added: Update check function.

### 2012

- **ver3.582** (2012/12/27) Fixed minor bugs
- **ver3.581** (2012/12/05) Fixed minor bugs
- **ver3.58** (2012/11/12) Improved 'Find Parameter' appearance
- **ver3.57** (2012/11/11) Improved 'Find Parameter' stability (maybe)
- **ver3.56** (2012/09/24) Added a new image format: \*.mccd file (from SX-165 ccd camera)
- **ver3.551** (2012/08/21) Fixed: a minor bug.
- **ver3.55** (2012/08/21) Added: Chi-axis option.
- **ver3.542** (2012/08/20) Fixed: save the concentric/radial mode properly
- **ver3.541** (2012/08/12) Fixed: Unrolled image is now correctly calculated by a spherical correction parameter
- **ver3.54** (2012/08/11) Added: Circle, rectangle and spline curve mask mode
- **ver3.534** (2012/07/25) Fixed: Dtring size for customized setting
- **ver3.533** (2012/07/25) Fixed: Design of 'Find parameter' form
- **ver3.532** (2012/07/24) Improved: Design of 'Property' form
- **ver3.531** (2012/06/29) Fixed: Small problems on the 'Get Intensity' function.
- **ver3.53** (2012/06/05) Added: Spherical Correction parameter to the 'Find Parameter' function
- **ver3.522** (2012/05/15) Fixed a bug on 'FindParameter'
- **ver3.521** (2012/05/15) Fixed an error on reading MarCCD format.
- **ver3.52** (2012/02/10) Fixed a problem on inteinsity value on GEL format. (linear =\> square)

### 2011

- **ver3.512** (2011/12/19) Fixed bugs on find parameter on japanese mode.
- **ver3.511** (2011/10/20) Draw ring function was fixed.
- **ver3.51** (2011/10/12) Fixed problems on the FindParameter in Japanese language mode.
- **ver3.50** (2011/10/05) Supported language option (English or Japanese). Fixed the file-foemat problem on the FindParameter form.
- **ver3.43** (2011/08/30) supported mar345 IP format (\*.mar\*)
- **ver3.42** (2011/07/22) 入射線源部分の改良
- **ver3.412** (2011/07/12) Unrollled Imageの左端の部分が切れてしまう問題を解消。
- **ver3.411** (2011/07/12) 下の更新のバグ(横軸目盛がずれる)を修正しました。
- **ver3.41** (2011/07/12) Unrolled Imageを保存できるようにしました(Save Imageからtifまたはpng, pngの場合は目盛つき)。また、Unroll imageをBB光学系と一致するように強度補正しました。
- **ver3.401** (2011/07/06) 自動保存したプロファイルのファイル名から、元画像の拡張子を削除
- **ver3.40** (2011/07/05) 揺動したRAxisIVファイル(\*.osc)の読み込みに対応 && DrawRingのバグ修正
- **ver3.391** (2011/06/23) FindParameter部分のバグを修正(中野さま、有難うございます)
- **ver3.39** (2011/05/10) 画像を円周方向に沿ってにじませる機能(Circumferentialblur)を付けました。
- **ver3.38** (2011/04/01) 入射X線のエネルギーを入力できるようにしました。
- **ver3.37** (2011/03/24) Tiff形式、Png形式で保存できるようにしました。
- **ver3.36** (2011/03/22) GEヘルスケア社のFLA7000ファイル形式(gel)に対応。
- **ver3.352** (2011/01/24) デザインを再度変更

### 2010

- **ver3.351** (2010/12/08) デザインを若干変更
- **ver3.35** (2010/12/06) PDIndexerにUnrolled Imageを送信する機能を追加。Property=\>After GetProfileでSend also Unrolled Imageをチェックすると有効になります。
- **ver3.34** (2010/12/05) 拡張子の関連付けに対応(PropertyからAssociated Extensions)。AutoProcedureの改善。
- **ver3.33** (2010/11/29) MainFormのデザイン変更。パラメータファイルに中心位置を保存/読出。FixCenter機能(中心位置を固定する)を追加。
- **ver3.32** (2010/11/15) Help=\>Help(Web)のリンク先を変更。ヘルプ自体は鋭意作成中です。
- **ver3.31** (2010/11/15) 終了時のレジストリ操作で例外が発生するバグを修正＆メイン画面上部にchi角を表示
- **ver3.30** (2010/11/08) 初回起動時にバックグラウンドでネイティブコードを生成するように変更。二回目以降の起動が早くなります。
- **ver3.20** (2010/11/05) Rayonix社SX-200 (CCDカメラ) のファイル形式に対応しました。
- **ver3.192** (2010/11/02) 画像拡大縮小のオーバーヘッドを減らして処理を高速化
- **ver3.191** (2010/11/02) 画像読み込み時の処理を高速化
- **ver3.19** (2010/11/01) 浜ホトCCDの形式(ITEX形式)に対応しました。
- **ver3.18** (2010/10/29) 切り開きイメージ(Unrolled Image ?)の作成に対応。フォーム下の「Unroll」ボタンを押すと実行できます。
- **ver3.17** (2010/09/09) FujiのFDLを読み込めるように改良 + さまざまな媒体ごとの実験条件(波長、カメラ長など)を保存・読み込みするように修正
- **ver3.163** (2010/08/25) FindParameter からCopyToClipboardする時の表記間違いを修正(阪大・下堂さんありがとう)
- **ver3.162** (2010/05/29) FindParameter画面が開いているとき、メイン画面のGetProfileが距離モードになってしまう問題を修正
- **ver3.161** (2010/05/18) ver3.16の機能追加でFindParameterがうまく動いていなかったバグを修正 (阪大 下堂さん、ご指摘ありがとうございます。
- **ver3.16** (2010/05/09) Cake (あるいはRadial) Pattern の計算に対応しました。
- **ver3.152** (2010/04/19) ver3.151で送信データが最後に取得したパターンになってしまっていたバグを修正(久保さん、ご指摘有難うございます)
- **ver3.151** (2010/04/18) LPO(セクター)データを送信時、最後にまとめて送信するように仕様変更。PDIndexerが安定して受け取れると思います。
- **ver3.15** (2010/04/13) FindParameterの部分を久々に改良。IP Tiltパラメータや中心位置の誤差を表示できるようにしました。
- **ver3.141** (2010/03/31) GetProfile後にファイル保存する機能がLPOオン時にうまく動いていなかった問題を修正
- **ver3.14** (2010/03/31) FindParameter部分で標準結晶の回折線が消滅則を考慮していなかった問題を修正 + GetProfile後にファイル保存する機能を修正
- **ver3.13** (2010/03/29) LPO解析時、データをうまく送信できなかったバグを修正 (佐藤さん、ご指摘ありがとうございます)
- **ver3.12** (2010/02/23) FujiBAS2000の10bitデータを読み込めなかったバグを修正 (鍵様、ご迷惑をおかけしました)
- **ver3.11** (2010/01/25) RAXIS-Vのデータを読み込めるようにしました。+ FittingParameter中でピーク位置の読み取りができていなかったバグを修正

### 2009

- **ver3.10** (2009/10/20) アプリ間の結晶データ送信が正常に行えなかったバグを修正
- **ver3.09** (2009/09/24) 画像の明るさ設定を改良しました。画面下部のヒストグラムの上限、下限のラインをドラッグして明るさを調整できます
- **ver3.08** (2009/09/03) 64bit OS に対応しました。
- **ver3.07** (2009/08/18) FindParameterで、StandardCrystalを使わずに、ダブルカセット条件でカメラ長を求められるようになりました。
- **ver3.06** (2009/08/17) 出力プロファイルをブラッグブレンターノと一致するよう修正しました。今までより高角側の強度が若干高くなります。（小松さんに感謝)
- **ver3.05** (2009/06/13) 直前の更新にバグ(高さと幅が等しくない画像を読み込めない)がありましたので修正。(飯塚さんに感謝)
- **ver3.04** (2009/06/10) 画像の縁の部分をカットできるオプション(Exclude the edge of the image)を追加しました。

### 2008

- **ver3.03** (2008/12/25) FindParameter周りを修正 & ClickOnceが不調なので再発行しました。
- **ver3.02** (2008/10/30) 画像読み込み時のバグを修正
- **ver3.01** (2008/10/30) 起動を若干高速化しました。
- **ver3.00** (2008/10/30) マニュアルスポット切り替えボタンを表に出しました。
- **ver2.99** (2008/06/20) メールアドレスなど変更
- **ver2.97** (2008/06/11) 強度頻度図のバグを修正 & 画像表示のバグを修正
- **ver2.96** (2008/05/29) ManualSpotモードにすると強制終了してしまうバグを修正
- **ver2.95** (2008/03/08) FindParameter周りを安定化&精密化
- **ver2.94** (2008/02/27) 強度頻度図を計算する機能を追加＆デザイン変更
- **ver2.93** (2008/02/14) FindParameter周りのバグ修正
- **ver2.92** (2008/02/14) 巨大なファイルを読み込んでも強制終了しないように改良。(速度が若干落ちたかも)
- **ver2.91** (2008/01/26) 起動時にヒントを表示するようにしました。
- **ver2.90** (2008/01/22) 前回開いたディレクトリを記憶するようにしました。
- **ver2.89** (2008/01/21) 発行元を変えました
- **ver2.88** (2008/01/21) スクロールバーがおかしくなっていたのを修正。アイコンに絵をつける
- **ver2.87** (2008/01/16) 16bitグレースケールのTiff画像を読み込めるようにしました。
- **ver2.86** (2008/01/07) 内部形式を変更

### 2007

- **ver2.85** (2007/12/05) 内部形式を変更 PDIndexerのver3.22以下にはデータを送信できません。
- **ver2.84** (2007/11/24) 形式の違うデータを連続して読み込むときの異常終了を修正
- **ver2.83** (2007/11/14) 強度が飽和した点を含む画像を正常に読み込めなかったバグを修正
- **ver2.82** (2007/10/27) 共通フォーム&コントロールの部分を分離しDLL化した
- **ver2.81** (2007/10/25) 画像表示の部分を大幅変更。スクロールできるようになりました。拡大縮小は右クリックに変更
- **ver2.80** (2007/10/12) プロファイルの保存(Set a directory each time)がうまく動作していなかったのを修正
- **ver2.79** (2007/10/09) FindParameterがたまに止まってしまうバグを修正
- **ver2.78** (2007/10/08) Get Profile後の自動プロファイル保存を改良
- **ver2.77** (2007/08/10) PDIndexerへプロファイルデータの送信時、まれに止まってしまうバグを修正
- **ver2.76** (2007/08/06) AutoProcedure のバグ修正。ファイル更新を監視し、読み込み・積分を自動化できます。
- **ver2.75** (2007/07/25) Find Parameterが不安定になってしまうバグを改良
- **ver2.74** (2007/07/05) 結晶軸の計算がおかしかったのを修正
- **ver2.73** (2007/06/27) Find Parameterが不安定になってしまうバグを改良
- **ver2.72** (2007/06/25) Find Parameterで簡単にCameraLength, WaveLengthを求める機能を追加
- **ver2.71** (2007/06/25) マスク情報を保存できるようにしました。
- **ver2.70** (2007/06/24) Find parameterで結晶がうまく更新できないバグを修正
- **ver2.69** (2007/06/22) ホームページのアドレス変更
- **ver2.68** (2007/06/20) ショートカット機能をつけました。内容は画面下部を参照してください。
- **ver2.67** (2007/06/06) Drag&Dropで画像データ、パラメータデータを受け取れるようにした。
- **ver2.66** (2007/06/03) Brucker CCD ファイルを読み込み後、メモリを解放していなかったバグを修正
- **ver2.65** (2007/04/13) 積算横軸のステップ表示･設定を修正
- **ver2.64** (2007/04/09) 積算時の横軸を Angle,Length,d-spacingの三つに整理しました。
- **ver2.63** (2007/03/22) バックグラウンド減算機能を追加。まだまだ検討の余地あり。
- **ver2.62** (2007/03/10) 読み込んだイメージを保存できるようにしました＆DrawRingのバグ修正
- **ver2.61** (2007/03/09) FindParameterでスタンダード結晶をうまく設定できなかったのを修正
- **ver2.60** (2007/03/06) FujiのデータでFindSpotのmanual設定がうまくできなかったのを修正
- **ver2.59** (2007/03/06) 強度を擬似カラー化できるようにしました
- **ver2.58** (2007/03/02) FindParameterでセクターモードを選べるようにしました。
- **ver2.57** (2007/02/23) RAXISのデータがうまく読み込めない場合があったバグを修正
- **ver2.56** (2007/02/07) ↓の機能がうまく動いていなかったバグ修正
- **ver2.55** (2007/02/06) 前回起動時のフォームサイズ・位置や、波長・カメラ長といったパラメータを再現
- **ver2.54** (2007/02/03) プログラムの署名が期限切れになったため再発行しました。
- **ver2.53** (2007/01/12) FindParameter時にSpotsの情報を保存するようにした
- **ver2.52** (2007/01/12) 中心付近の画像表示する機能を追加

### 2006

- **ver2.51** (2006/12/23) FindParameterの結果をクリップボードにコピーする機能追加
- **ver2.50** (2006/12/20) FindParameterの改良&デザイン変更。 収束性が良くなった･･･はず
- **ver2.41** (2006/12/12) 画面上部にサムネイル画像を表示するようしました。
- **ver2.40** (2006/12/10) 画面上部に積算したプロファイルを表示するようしました。
- **ver2.30** (2006/11/19) こまかいバグ修正 + FindParameter時にピーク分離フィッティングを実装
- **ver2.27** (2006/11/07) セクター領域のバグを修正 + ツールチップを追加
- **ver2.26** (2006/11/05) 細かいバグ修正
- **ver2.25** (2006/11/01) バグ修正(マルチスレッドを有効にするのを忘れてました)
- **ver2.24** (2006/10/27) 細かいバグ修正
- **ver2.23** (2006/10/18) FindParameter改良 収束が早くなりました。
- **ver2.22** (2006/10/16) Find Center & Spots 高速化
- **ver2.21** (2006/10/14) GetProfileをわずかに高速化+バグ修正
- **ver2.20** (2006/10/12) FindParameter部分大幅改良 + PseudoVoigtのアルゴリズムを改良
- **ver2.12** (2006/09/12) FindParameter バックグラウンドフィッティング追加
- **ver2.11** (2006/09/08) FindCenter 改良
- **ver2.10** (2006/08/13) FindParameterを高速化 & 改良　角度表現をまた変えてしまいました
- **ver2.02** (2006/07/19) FindParameterを高速化 & Sector領域のバグを修正
- **ver2.01** (2006/07/11) DrawRingのバグ修正
- **ver2.0** (2006/07/06) FindParameterを改良 & DrawRingにバグ発見するも直せず･･･
- **ver1.83** (2006/06/28) R-Axis4の読み込みを修正
- **ver1.82** (2006/06/28) FindCenterを改良 & ファイル読み込み時に発生するエラーを修正
- **ver1.81** (2006/06/13) バグフィックス
- **ver1.8** (2006/06/09) DrawRing機能追加。画像中にリングを描くことができます
- **ver1.71** (2006/06/08) FindParameterを改良。途中でストップできるようにした
- **ver1.7** (2006/06/03) FindParameterを大きく変更。TiltCorrectionの自動計算を追加
- **ver1.6** (2006/05/12) GUIを大幅に変更
- **ver1.51** (2006/04/24) FittingParameterの結晶変更のところが動いてなかったのを修正
- **ver1.5** (2006/04/19) TiltCorrection機能追加。
- **ver1.41** (2006/04/09) バグフィックス＆Threshold機能追加
- **ver1.1-4** (2006年初) いろいろ追加(何をしたかわすれました)

### 2005

- **ver1.00** (2005年末) とりあえず動いた！！。

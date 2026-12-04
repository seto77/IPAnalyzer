# Release notes

<!-- 261202Cl 新設: GitHub の Release ページには 1 行の要約とダウンロードの表だけを載せ、各版の詳細はこの頁に書く (作者指示。ReciPro と同じ形)。
     v.3.983 以降の版は節を作って書く。「Earlier versions」は IPAnalyzer/Version.cs の History から機械で写した。
     日本語の 127 項目 (ver3.981 と ver3.42 以前) は、この英語の頁でだけ英訳に置き換えた (個人名は省いた。日本語の頁と Version.cs は原文のまま)。 -->

This page describes what changed in each version of IPAnalyzer. The [release page on GitHub](https://github.com/seto77/IPAnalyzer/releases) gives only a one-line summary and the download links for each version; the details are written here. Versions from v.3.983 on have their own sections; earlier versions are listed at the end as the one-line entries of the version history.

## v.3.984 (2026-12-04)

Fixed a bug where a very thin integration sector (e.g. 0.01°) gave an all-zero profile.

- **Sector integration (fix)**: where the sector of the integration region (**Integral Region** → **Sector**) was narrower than about one pixel, a pixel was used only when its center was inside the sector, so the profile could be all zero or have many empty bins (points of the profile). A sector w degrees wide is narrower than one pixel within about 57/w pixels of the center: almost everywhere for 0.01°, within about 570 pixels for 0.1° and about 60 pixels for 1°. Now every pixel that touches the sector is in the region, and of a pixel on the edge of the sector only the part inside the sector is used in the integration. This works in concentric integration (2θ, d-spacing and length), radial integration and unrolled images, for flat-panel and Gandolfi (cylindrical) detectors. In tests with a 0.01° sector, the share of bins with intensity rose from 0 % to 93.5 % on an almost untilted detector, and from 7.8 % to 95.6 % on a tilted one (96.9 % for its full circle); the other empty bins are mostly where pixels recorded zero counts. Integrate thin sectors from earlier versions again.
- **Sectors of ordinary width**: only the pixels on the two edges are counted differently, so their profiles change slightly. In a test on two images, the change was at most 0.13 % of the maximum intensity for a 20° sector and 2.3 % for a 1° sector (concentric integration); in radial integration only the two bins at the edges of the sector changed. Rectangle regions and Azimuthal Division Analysis (which always integrates the full circle) do not use the sector.
- **Display**: the sector drawn on the image now includes every pixel that touches it; these are the pixels used. So a thin sector looks about one pixel (up to about 1.4 pixels where its edge runs diagonally) wider on each side than its angles; in the integration, only the part of such an edge pixel inside the sector is used.
- **d-spacing (fix)**: where one d step is narrower than about 0.7 pixel on the detector (at large d, or with a fine d step), the part of a pixel on its low-angle side went into one bin instead of being spread over the bins it covers. In thin sectors this left empty bins; in other regions it slightly distorted the peaks in that range. In full-circle tests on two CeO2 images: with a d step of 0.005 Å, the profile changed only above d = 3.3 Å, where there is no peak, by at most 0.01 % of the maximum intensity; with a step of 0.001 Å, the strongest peak (111, d = 3.12 Å) changed in height by up to 1.1 %, in area by at most 0.05 % and in position by at most 0.0003 Å. If you need this precision, integrate d-spacing profiles at large d or with a fine step again. Full-circle profiles in 2θ and length (concentric integration) and of radial integration are unchanged.
- **Mask Spots (fix)**: Mask Spots compares each pixel with the other pixels at the same distance from the center (a ring one pixel wide). When such a ring had fewer than two pixels in the integration region, as in a very thin sector, that pixel was taken as a spot whenever its intensity was above zero, and the pixels around it were masked too, so most of the sector could be masked and the profile became nearly or entirely zero (also with **Mask Spots before Get Profile**). Such rings are now skipped, so almost no spots are found in a very thin sector; mask strong spots with **Manual Mode** if needed.
- **Thin sectors, limitations**: a very thin sector puts only a few pixels into each bin, so the profile is noisy, and a bin that receives only pixels of zero intensity is zero. The first and last bins of the profile range can still be empty, because at the ends of the range a pixel is still taken only when its center is inside the range; set the range a little wider than you need.
- **Libraries**: the shared library Crystallography was updated. It also includes changes for other software, which do not affect IPAnalyzer.

## v.3.983 (2026-12-02)

Improved 'Find Center' for images with background. Updated the shared libraries.

- **Find Center**: the 2D pseudo-Voigt fit now solves a constant background together with the peak. In v.3.982 the background was fixed at zero, and the center could shift when the background around the direct spot was high. In a test on 23 images without a mask, at the default search range (±8 px), the distance from the center of an independent reference fit was at most 0.08 px (0.50 px in v.3.982), and it was within 0.1 px in all 46 conditions (two starting positions per image; 43 in v.3.982). The middle click on the image and Auto Procedure also use Find Center, so their results can differ from v.3.982.
- **Find Center, limitations**: the center can still be wrong when the search range is wide enough to contain other bright spots (12 px or more in the test). When a mask reaches close to the peak (in the test, the half width of the peak, or 2 px from the center of a saturated peak), the result can be worse than in v.3.982. Check the position on the image in such cases.
- **Start-up (fix)**: when two instances of IPAnalyzer were started at the same time, the clean-up of empty folders could fail and loading stopped halfway. A failed clean-up no longer stops the start-up.
- **Libraries**: the shared libraries (Crystallography and Crystallography.Controls) were updated. This includes small fixes to the crystal panel.

## Earlier versions

### 2026

- **ver3.982** (2026/11/30) Migrated to .NET 11 (the MSI version requires .NET Desktop Runtime 11.0). Added nine GUI languages, corrected unrolled images and their chi settings, made brute-force optimization much faster, and fixed many bugs. (see <https://github.com/seto77/IPAnalyzer/issues/11>)
- **ver3.981** (2026/06/25) Fixed GUI bugs. Multilingual support.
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
- **ver3.42** (2011/07/22) Improved the incident source settings.
- **ver3.412** (2011/07/12) Fixed the left edge of the unrolled image being cut off.
- **ver3.411** (2011/07/12) Fixed a bug in the update below (shifted tick marks of the horizontal axis).
- **ver3.41** (2011/07/12) Unrolled images can be saved (from Save Image, as tif or png; png includes the scale). The intensity of the unrolled image is corrected to match the Bragg-Brentano geometry.
- **ver3.401** (2011/07/06) Removed the extension of the source image from the names of automatically saved profiles.
- **ver3.40** (2011/07/05) Supported reading oscillated R-AXIS IV files (\*.osc) && Fixed a bug in DrawRing.
- **ver3.391** (2011/06/23) Fixed a bug in FindParameter (thanks to a user report).
- **ver3.39** (2011/05/10) Added a function to blur the image along the circumference (Circumferential blur).
- **ver3.38** (2011/04/01) The energy of the incident X-rays can be entered.
- **ver3.37** (2011/03/24) Images can be saved in Tiff and Png formats.
- **ver3.36** (2011/03/22) Supported the FLA7000 file format (gel) of GE Healthcare.
- **ver3.352** (2011/01/24) Changed the design again.

### 2010

- **ver3.351** (2010/12/08) Slightly changed the design.
- **ver3.35** (2010/12/06) Added a function to send the unrolled image to PDIndexer. Enabled by checking 'Send also Unrolled Image' in Property =\> After GetProfile.
- **ver3.34** (2010/12/05) Supported file associations (Associated Extensions in Property). Improved AutoProcedure.
- **ver3.33** (2010/11/29) Changed the design of MainForm. The center position is saved to and read from the parameter file. Added the FixCenter function (fixes the center position).
- **ver3.32** (2010/11/15) Changed the link of Help =\> Help(Web). The help itself is under construction.
- **ver3.31** (2010/11/15) Fixed a bug where a registry operation at exit threw an exception & the chi angle is shown at the top of the main window.
- **ver3.30** (2010/11/08) Native code is now generated in the background at the first start. Later starts become faster.
- **ver3.20** (2010/11/05) Supported the file format of SX-200 (CCD camera) of Rayonix.
- **ver3.192** (2010/11/02) Sped up processing by reducing the overhead of zooming the image.
- **ver3.191** (2010/11/02) Sped up image loading.
- **ver3.19** (2010/11/01) Supported the format of Hamamatsu Photonics CCD (ITEX format).
- **ver3.18** (2010/10/29) Unrolled images can be created. Press the 'Unroll' button at the bottom of the form.
- **ver3.17** (2010/09/09) FDL of Fuji can be read + experimental conditions (wavelength, camera length, etc.) are saved and loaded for each detector medium.
- **ver3.163** (2010/08/25) Fixed a notation error in CopyToClipboard of FindParameter (thanks to a user report).
- **ver3.162** (2010/05/29) Fixed a problem where GetProfile of the main window switched to the length mode while the FindParameter window was open.
- **ver3.161** (2010/05/18) Fixed a bug, introduced by the functions added in ver3.16, that kept FindParameter from working properly (thanks to a user report).
- **ver3.16** (2010/05/09) Supported the calculation of cake (or radial) patterns.
- **ver3.152** (2010/04/19) Fixed a bug of ver3.151 where the sent data were all the last pattern obtained (thanks to a user report).
- **ver3.151** (2010/04/18) LPO (sector) data are now sent together at the end. PDIndexer should receive them more reliably.
- **ver3.15** (2010/04/13) Improved FindParameter for the first time in a while. The errors of the IP tilt parameters and of the center position can be displayed.
- **ver3.141** (2010/03/31) Fixed a problem where saving files after GetProfile did not work properly with LPO on.
- **ver3.14** (2010/03/31) Fixed a problem where the diffraction lines of the standard crystal in FindParameter did not take the extinction rules into account + fixed the function to save files after GetProfile.
- **ver3.13** (2010/03/29) Fixed a bug where data could not be sent properly in LPO analysis (thanks to a user report).
- **ver3.12** (2010/02/23) Fixed a bug where 10-bit data of Fuji BAS2000 could not be read (thanks to a user report).
- **ver3.11** (2010/01/25) R-AXIS V data can be read. + Fixed a bug where peak positions could not be read in FittingParameter.

### 2009

- **ver3.10** (2009/10/20) Fixed a bug where crystal data were not sent correctly between applications.
- **ver3.09** (2009/09/24) Improved the brightness settings of the image. The brightness can be adjusted by dragging the upper and lower limit lines of the histogram at the bottom of the window.
- **ver3.08** (2009/09/03) Supported 64-bit OS.
- **ver3.07** (2009/08/18) FindParameter can determine the camera length under the double-cassette condition without using StandardCrystal.
- **ver3.06** (2009/08/17) Modified the output profile to match the Bragg-Brentano geometry. High-angle intensities become slightly higher than before. (thanks to a user report)
- **ver3.05** (2009/06/13) Fixed a bug in the last update (images whose height and width differ could not be read) (thanks to a user report).
- **ver3.04** (2009/06/10) Added an option to cut off the edge of the image (Exclude the edge of the image).

### 2008

- **ver3.03** (2008/12/25) Modified FindParameter & republished because ClickOnce was not working well.
- **ver3.02** (2008/10/30) Fixed a bug in image loading.
- **ver3.01** (2008/10/30) Slightly sped up the start-up.
- **ver3.00** (2008/10/30) The button to switch to manual spots is now directly visible.
- **ver2.99** (2008/06/20) Changed the mail address and others.
- **ver2.97** (2008/06/11) Fixed a bug in the intensity histogram & a bug in image display.
- **ver2.96** (2008/05/29) Fixed a bug where switching to the ManualSpot mode terminated the program.
- **ver2.95** (2008/03/08) Made FindParameter more stable and precise.
- **ver2.94** (2008/02/27) Added a function to calculate the intensity histogram & changed the design.
- **ver2.93** (2008/02/14) Fixed bugs in FindParameter.
- **ver2.92** (2008/02/14) Reading huge files no longer terminates the program. (It may be slightly slower.)
- **ver2.91** (2008/01/26) A hint is shown at start-up.
- **ver2.90** (2008/01/22) The last opened directory is remembered.
- **ver2.89** (2008/01/21) Changed the publisher.
- **ver2.88** (2008/01/21) Fixed strange behavior of the scroll bars. Added a picture to the icon.
- **ver2.87** (2008/01/16) 16-bit grayscale Tiff images can be read.
- **ver2.86** (2008/01/07) Changed the internal format.

### 2007

- **ver2.85** (2007/12/05) Changed the internal format. Data cannot be sent to PDIndexer ver3.22 or earlier.
- **ver2.84** (2007/11/24) Fixed abnormal termination when data of different formats were read in succession.
- **ver2.83** (2007/11/14) Fixed a bug where images containing saturated points could not be read correctly.
- **ver2.82** (2007/10/27) Separated the common forms & controls into a DLL.
- **ver2.81** (2007/10/25) Largely changed the image display. Scrolling is supported. Zooming in/out was changed to right click.
- **ver2.80** (2007/10/12) Fixed saving of profiles (Set a directory each time), which did not work properly.
- **ver2.79** (2007/10/09) Fixed a bug where FindParameter occasionally stopped.
- **ver2.78** (2007/10/08) Improved the automatic saving of the profile after Get Profile.
- **ver2.77** (2007/08/10) Fixed a bug where sending profile data to PDIndexer rarely stopped.
- **ver2.76** (2007/08/06) Fixed bugs in AutoProcedure. It can watch for file updates and automate loading and integration.
- **ver2.75** (2007/07/25) Improved a bug that made Find Parameter unstable.
- **ver2.74** (2007/07/05) Fixed a wrong calculation of the crystal axes.
- **ver2.73** (2007/06/27) Improved a bug that made Find Parameter unstable.
- **ver2.72** (2007/06/25) Added a function to determine CameraLength and WaveLength easily in Find Parameter.
- **ver2.71** (2007/06/25) Mask information can be saved.
- **ver2.70** (2007/06/24) Fixed a bug where the crystal was not updated properly in Find parameter.
- **ver2.69** (2007/06/22) Changed the address of the home page.
- **ver2.68** (2007/06/20) Added shortcuts. See the bottom of the window for their contents.
- **ver2.67** (2007/06/06) Image data and parameter data can be received by Drag&Drop.
- **ver2.66** (2007/06/03) Fixed a bug where memory was not released after reading a Bruker CCD file.
- **ver2.65** (2007/04/13) Modified the display and setting of the step of the horizontal axis of integration.
- **ver2.64** (2007/04/09) The horizontal axis of integration was organized into three: Angle, Length, d-spacing.
- **ver2.63** (2007/03/22) Added a background subtraction function. There is still much room for consideration.
- **ver2.62** (2007/03/10) Loaded images can be saved & fixed a bug in DrawRing.
- **ver2.61** (2007/03/09) Fixed the standard crystal not being set properly in FindParameter.
- **ver2.60** (2007/03/06) Fixed the manual setting of FindSpot not working properly with Fuji data.
- **ver2.59** (2007/03/06) Intensities can be shown in pseudo color.
- **ver2.58** (2007/03/02) The sector mode can be selected in FindParameter.
- **ver2.57** (2007/02/23) Fixed a bug where R-AXIS data sometimes could not be read properly.
- **ver2.56** (2007/02/07) Fixed a bug where the function below did not work properly.
- **ver2.55** (2007/02/06) The size and position of the form and parameters such as wavelength and camera length are restored from the last session.
- **ver2.54** (2007/02/03) Reissued because the signature of the program had expired.
- **ver2.53** (2007/01/12) Spots information is saved during FindParameter.
- **ver2.52** (2007/01/12) Added a function to display the image around the center.

### 2006

- **ver2.51** (2006/12/23) Added a function to copy the results of FindParameter to the clipboard.
- **ver2.50** (2006/12/20) Improved FindParameter & changed its design. Convergence should be better...
- **ver2.41** (2006/12/12) A thumbnail image is shown at the top of the window.
- **ver2.40** (2006/12/10) The integrated profile is shown at the top of the window.
- **ver2.30** (2006/11/19) Minor bug fixes + peak-separation fitting implemented in FindParameter.
- **ver2.27** (2006/11/07) Fixed bugs in the sector region + added tooltips.
- **ver2.26** (2006/11/05) Minor bug fixes.
- **ver2.25** (2006/11/01) Bug fix (multithreading had not been enabled).
- **ver2.24** (2006/10/27) Minor bug fixes.
- **ver2.23** (2006/10/18) Improved FindParameter. Convergence is faster.
- **ver2.22** (2006/10/16) Sped up Find Center & Spots.
- **ver2.21** (2006/10/14) Slightly sped up GetProfile + bug fixes.
- **ver2.20** (2006/10/12) Greatly improved FindParameter + improved the PseudoVoigt algorithm.
- **ver2.12** (2006/09/12) Added background fitting to FindParameter.
- **ver2.11** (2006/09/08) Improved FindCenter.
- **ver2.10** (2006/08/13) Sped up & improved FindParameter. The angle notation was changed again.
- **ver2.02** (2006/07/19) Sped up FindParameter & fixed bugs in the sector region.
- **ver2.01** (2006/07/11) Fixed bugs in DrawRing.
- **ver2.0** (2006/07/06) Improved FindParameter & found a bug in DrawRing that could not be fixed yet...
- **ver1.83** (2006/06/28) Fixed the reading of R-Axis4.
- **ver1.82** (2006/06/28) Improved FindCenter & fixed errors that occurred when reading files.
- **ver1.81** (2006/06/13) Bug fixes.
- **ver1.8** (2006/06/09) Added the DrawRing function. Rings can be drawn in the image.
- **ver1.71** (2006/06/08) Improved FindParameter. It can be stopped midway.
- **ver1.7** (2006/06/03) Largely changed FindParameter. Added automatic calculation of TiltCorrection.
- **ver1.6** (2006/05/12) Largely changed the GUI.
- **ver1.51** (2006/04/24) Fixed the crystal change in FittingParameter, which did not work.
- **ver1.5** (2006/04/19) Added the TiltCorrection function.
- **ver1.41** (2006/04/09) Bug fixes & added the Threshold function.
- **ver1.1-4** (early 2006) Added various things (forgot what was done).

### 2005

- **ver1.00** (late 2005) It works, for now!!

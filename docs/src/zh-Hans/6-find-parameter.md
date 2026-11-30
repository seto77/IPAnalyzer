<!-- 261124Cl: Retranslated from en/6-find-parameter.md (UI labels follow the localized GUI). (2nd update: synced with en changes) -->

# 查找参数（暴力搜索）

暴力搜索模式对各参数进行穷举变化（网格搜索），以找出最能满足以下条件的值：

- 计算得到的峰位置与拟合得到的峰位置之间的偏差（以 2θ 计）小，并且
- 峰高（尖锐）。

对于几何法优化难以收敛的不完整圆环或噪声大的数据，该方法十分有效。工具概要请参见[工具](3-tools.md)，基本流程请参见[操作步骤](4-procedures.md)。

## 步骤

1. 载入图像数据和参数，然后单击 **查找参数 (穷举法) (Find parameter (brute force))**。

    ![Launching Find Parameter (brute force)](https://user-images.githubusercontent.com/44538886/180194930-bcefbf4f-7b61-4068-96d1-18bb29109411.png)
    ![Brute-force calibration window](../assets/cap-en-auto/FormFindParameterBruteForce.png)

2. 选择 **标准物质**。若列表中没有，请选择 **其他 (Other)** 并手动输入。
3. 用 **获取图谱 (Get Profile)** 显示谱线。
4. 双击不希望用于优化的峰线即可将其排除。
5. 设置选项后按 **优化 (Optimize)** 开始优化。

## 选项

![Option settings](https://user-images.githubusercontent.com/44538886/180196763-e707ea11-5594-4cfe-876b-6d7d28b775e8.png)

### Fitting Range

指定对每个峰进行拟合的角度范围。

### 迭代 (Iteration)

指定优化的循环次数。

### 各参数的选项

对勾选的项目进行优化。各参数以指定的步长（**初始步长 (Initial step)**）在指定的范围（**搜索范围 (Search range)**）内变化。

例如，若相机长度从 100 mm 开始，初始步长 (Initial step) 为 0.05 mm、搜索范围 (Search range) 为 4，则会尝试 9 (= Search range × 2 + 1) 个相机长度：99.80、99.85、99.90、99.95、100.00、100.05、100.10、100.15、100.20 mm。

当各参数的尝试次数为 N1、N2、N3、… 时，每个循环的总尝试次数为 N1 × N2 × N3 × …。在上例中，若四个参数的搜索范围分别为 4、4、3、6，则为 (4×2+1) × (4×2+1) × (3×2+1) × (6×2+1) = 7371 次尝试。也就是说，会尝试 7371 组参数，并从中选出评价值 R（见下文）最小的组合。

!!! warning "警告"
    增大 **搜索范围 (Search range)** 会使尝试次数急剧增加，并延长每个循环的时间。请谨慎使用。

## 状态界面

![Status screen](https://user-images.githubusercontent.com/44538886/180197340-efeb9fd5-4e38-4845-939e-1352903502d0.png)

校准过程中会显示如上所示的状态界面。

- **Cycle**：当前的循环编号。每个循环会并行评价最佳参数周围的所有网格点；如果最佳点发生移动，则沿同一方向继续搜索。随后，凡最佳值不在搜索范围边缘的参数，其步长减半。第一个循环之后和最后，会进行不依赖网格的微调（φ 和 τ 作为倾斜矢量一起移动）。如果连续三个循环没有改善，则跳过其余循环。
- **Current best values**：该时刻的最佳参数。
- **Current steps**：该时刻各参数的步长。
- **Score**：到目前为止的最佳评价值 R。按下停止按钮会结束搜索，并采用目前为止的最佳参数。搜索期间不会更改主窗口的设置（积分范围、掩模等）。

## 评价值 R

评价值 R 按如下方式计算。

![Formula for the evaluation value R](https://user-images.githubusercontent.com/44538886/180198715-04479da0-91dc-489b-b6b5-d80c2f88ea33.png)

其中 \(2\theta_{\mathrm{calc},i}\) 是由当前参数计算出的峰 \(i\) 的位置，\(2\theta_{\mathrm{fit},i}\) 是通过拟合谱线得到的位置（均以度为单位），*H* 是扣除背景后的峰高，*W* 是权重（100；当前版本中此设置不在界面上显示）。对于平板探测器，公式为：

$$
R = 1000\left[\sum_i \left(2\theta_{\mathrm{calc},i} - 2\theta_{\mathrm{fit},i}\right)^2 + \frac{W}{\sum_i H_i}\right]
$$

位置偏差越小、峰越高（越尖锐），R 就越小。FWHM 本身不用于评价。无法拟合的谱线（或位置超出拟合范围的谱线）按偏离整个拟合范围计算。

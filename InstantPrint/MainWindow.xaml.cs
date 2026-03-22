using InstantPrint.Models;
using InstantPrint.Services;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace InstantPrint
{
    /// <summary>
    /// 布尔到可见性转换器
    /// </summary>
    public class BoolToVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            bool boolValue = false;

            if (value is bool b)
            {
                boolValue = b;
            }
            else if (value is string str)
            {
                bool.TryParse(str, out boolValue);
            }

            return boolValue ? Visibility.Visible : Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is Visibility visibility)
            {
                return visibility == Visibility.Visible;
            }
            return true;
        }
    }

    /// <summary>
    /// MainWindow.xaml 的交互逻辑
    /// </summary>
    public partial class MainWindow : Window
    {
        private AppConfig _config;
        private FileSystemWatcher? _watcher;
        private DatabaseService _database;
        private string _outputFolder;
        private string? _lastSelectedPhotoPath;
        private string? _lastComposedImagePath;

        // 模板是否在上层
        private bool TemplateOnTop => CmbLayerOrder?.SelectedIndex == 1;

        public MainWindow()
        {
            InitializeComponent();
            _config = AppConfig.Load();
            _database = new DatabaseService();
            _outputFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
                "InstantPrint_Output"
            );
            InitializeUI();
        }

        /// <summary>
        /// 初始化 UI 控件
        /// </summary>
        private void InitializeUI()
        {
            // 加载配置到 UI
            TxtMonitorPath.Text = _config.MonitorFolderPath;
            TxtTemplatePath.Text = _config.TemplateImagePath;
            TxtPositionX.Text = _config.PhotoPositionX.ToString();
            TxtPositionY.Text = _config.PhotoPositionY.ToString();
            TxtTargetWidth.Text = _config.PhotoTargetWidth.ToString();
            TxtTargetHeight.Text = _config.PhotoTargetHeight.ToString();

            // 预览模板图片并分析透明区域
            if (!string.IsNullOrEmpty(_config.TemplateImagePath) &&
                File.Exists(_config.TemplateImagePath))
            {
                ShowTemplatePreview(_config.TemplateImagePath);
            }

            // 恢复监控状态
            if (!string.IsNullOrEmpty(_config.MonitorFolderPath) &&
                Directory.Exists(_config.MonitorFolderPath))
            {
                ChkAutoMonitor.IsChecked = true;
            }

            // 恢复图层顺序设置（放在最后，避免触发 SelectionChanged 事件）
            CmbLayerOrder.SelectedIndex = _config.LayerOrder;

            // 加载监控文件夹的第一张照片用于预览
            LoadFirstPhotoFromFolder();

            // 初始化打印机列表
            RefreshPrinterList();

            // 加载打印参数配置
            LoadPrintSettings();
        }

        /// <summary>
        /// 加载打印参数配置到 UI
        /// </summary>
        private void LoadPrintSettings()
        {
            if (CmbOrientation == null) return;

            CmbOrientation.SelectedIndex = _config.PrintOrientation;
            CmbScaleMode.SelectedIndex = _config.ScaleMode;
            CmbPrintMode.SelectedIndex = _config.PrintMode;
            TxtScalePercent.Text = _config.ScalePercent.ToString();
            TxtBorderSize.Text = _config.BorderSizeMm.ToString();
            TxtPaperWidth.Text = _config.PaperWidthMm.ToString();
            TxtPaperHeight.Text = _config.PaperHeightMm.ToString();
            ChkHighQuality.IsChecked = _config.HighQualityPrint;
            ChkColorAdjust.IsChecked = _config.AutoColorAdjust;
            ChkShowPreview.IsChecked = _config.ShowPrintPreview;

            // 根据缩放模式启用/禁用缩放比例输入框
            if (TxtScalePercent != null)
            {
                TxtScalePercent.IsEnabled = _config.ScaleMode == 3; // CustomPercent
            }

            // 根据纸张大小预设设置宽度高度
            SetPaperSizeFromPreset(_config.PaperSizePreset);
        }

        /// <summary>
        /// 根据纸张预设设置宽高
        /// </summary>
        private void SetPaperSizeFromPreset(string preset)
        {
            var paperSizes = new Dictionary<string, (int width, int height)>
            {
                { "A4", (210, 297) },
                { "A3", (297, 420) },
                { "A5", (148, 210) },
                { "B4", (250, 353) },
                { "B5", (176, 250) },
                { "Letter", (216, 279) },
                { "Legal", (216, 356) },
                { "4R", (102, 152) }
            };

            if (paperSizes.TryGetValue(preset, out var size))
            {
                TxtPaperWidth.Text = size.width.ToString();
                TxtPaperHeight.Text = size.height.ToString();
                TxtPaperWidth.IsEnabled = false;
                TxtPaperHeight.IsEnabled = false;
            }
            else
            {
                // Custom 或无效值
                TxtPaperWidth.IsEnabled = true;
                TxtPaperHeight.IsEnabled = true;
            }
        }

        /// <summary>
        /// 从 UI 保存打印参数配置
        /// </summary>
        private void SavePrintSettings()
        {
            if (CmbOrientation == null) return;

            _config.PrintOrientation = CmbOrientation.SelectedIndex;
            _config.ScaleMode = CmbScaleMode.SelectedIndex;
            _config.PrintMode = CmbPrintMode.SelectedIndex;

            if (int.TryParse(TxtScalePercent.Text, out int scalePercent))
                _config.ScalePercent = scalePercent;

            if (int.TryParse(TxtBorderSize.Text, out int borderSize))
                _config.BorderSizeMm = borderSize;

            if (int.TryParse(TxtPaperWidth.Text, out int paperWidth))
                _config.PaperWidthMm = paperWidth;

            if (int.TryParse(TxtPaperHeight.Text, out int paperHeight))
                _config.PaperHeightMm = paperHeight;

            _config.HighQualityPrint = ChkHighQuality.IsChecked ?? true;
            _config.AutoColorAdjust = ChkColorAdjust.IsChecked ?? false;
            _config.ShowPrintPreview = ChkShowPreview.IsChecked ?? false;

            // 根据 SelectedIndex 保存纸张大小预设
            _config.PaperSizePreset = CmbPaperSize?.SelectedIndex.ToString() ?? "0";
        }

        /// <summary>
        /// 刷新打印机列表
        /// </summary>
        private void RefreshPrinterList()
        {
            try
            {
                if (CmbPrinter == null) return;

                var printers = PrintService.GetAvailablePrinters();
                var defaultPrinter = PrintService.GetDefaultPrinterName();

                CmbPrinter.Items.Clear();
                foreach (var printer in printers)
                {
                    CmbPrinter.Items.Add(printer);
                }

                // 选择默认打印机
                if (!string.IsNullOrEmpty(defaultPrinter) && printers.Contains(defaultPrinter))
                {
                    CmbPrinter.SelectedItem = defaultPrinter;
                }
                else if (printers.Length > 0)
                {
                    CmbPrinter.SelectedIndex = 0;
                }

                AppendLog($"已加载 {printers.Length} 台打印机");
            }
            catch (Exception ex)
            {
                AppendLog($"加载打印机列表失败：{ex.Message}");
            }
        }

        /// <summary>
        /// 打印当前合成照片
        /// </summary>
        private void PrintCurrentImage()
        {
            try
            {
                if (string.IsNullOrEmpty(_lastComposedImagePath))
                {
                    AppendLog("没有可打印的合成照片，请先合成照片");
                    TxtPrintStatus.Text = "没有可打印的照片";
                    return;
                }

                if (!File.Exists(_lastComposedImagePath))
                {
                    AppendLog("合成照片文件不存在：{_lastComposedImagePath}");
                    TxtPrintStatus.Text = "文件不存在";
                    return;
                }

                // 获取打印参数
                var settings = GetPrintSettingsFromUI();

                var result = PrintService.PrintImage(_lastComposedImagePath, settings);

                if (result.Success)
                {
                    AppendLog($"已发送打印任务：{Path.GetFileName(_lastComposedImagePath)}{(string.IsNullOrEmpty(settings.PrinterName) ? "" : $" -> {settings.PrinterName}")}");
                    TxtPrintStatus.Text = $"打印成功：{Path.GetFileName(_lastComposedImagePath)}";

                    // 记录打印到数据库
                    _database.UpdatePrintRecord(_lastComposedImagePath);
                }
                else
                {
                    AppendLog($"打印失败：{result.ErrorMessage}");
                    TxtPrintStatus.Text = $"打印失败：{result.ErrorMessage}";
                }
            }
            catch (Exception ex)
            {
                AppendLog($"打印失败：{ex.Message}");
                TxtPrintStatus.Text = $"打印失败：{ex.Message}";
            }
        }

        /// <summary>
        /// 从 UI 获取打印参数
        /// </summary>
        private PrintSettings GetPrintSettingsFromUI()
        {
            var settings = new PrintSettings
            {
                PrinterName = CmbPrinter?.SelectedItem as string,
                Orientation = CmbOrientation?.SelectedIndex == 0 ? PrintOrientation.Landscape : PrintOrientation.Portrait,
                PaperWidthMm = int.TryParse(TxtPaperWidth.Text, out int w) ? w : 210,
                PaperHeightMm = int.TryParse(TxtPaperHeight.Text, out int h) ? h : 297,
                ScaleMode = (ScaleMode)(CmbScaleMode?.SelectedIndex ?? 0),
                ScalePercent = int.TryParse(TxtScalePercent.Text, out int p) ? p : 100,
                PrintMode = (PrintModeType)(CmbPrintMode?.SelectedIndex ?? 0),
                BorderSizeMm = int.TryParse(TxtBorderSize.Text, out int b) ? b : 0,
                HighQuality = ChkHighQuality.IsChecked ?? true,
                AutoColorAdjust = ChkColorAdjust.IsChecked ?? false
            };

            return settings;
        }

        /// <summary>
        /// 打印预览
        /// </summary>
        private void ShowPrintPreview()
        {
            try
            {
                if (string.IsNullOrEmpty(_lastComposedImagePath))
                {
                    System.Windows.MessageBox.Show("没有可预览的照片，请先合成照片", "提示",
                        System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                    return;
                }

                // 获取打印参数
                var settings = GetPrintSettingsFromUI();

                string orientationText = settings.Orientation == PrintOrientation.Landscape ? "横向" : "纵向";
                string message = $"""
                    打印预览设置

                    打印机：{settings.PrinterName ?? "默认"}
                    方向：{orientationText}
                    纸张：{settings.PaperWidthMm} x {settings.PaperHeightMm} mm
                    缩放模式：{settings.ScaleMode}
                    {(settings.ScaleMode == ScaleMode.CustomPercent ? $"缩放比例：{settings.ScalePercent}%" : "")}
                    打印模式：{settings.PrintMode}
                    边框：{settings.BorderSizeMm} mm
                    高质量：{(settings.HighQuality ? "是" : "否")}
                    色彩调整：{(settings.AutoColorAdjust ? "是" : "否")}
                    """;

                System.Windows.MessageBox.Show(message, "打印预览设置",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AppendLog($"显示预览失败：{ex.Message}");
            }
        }

        /// <summary>
        /// 显示模板预览并分析透明区域
        /// </summary>
        private void ShowTemplatePreview(string path)
        {
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.UriSource = new Uri(path);
                bitmap.DecodePixelHeight = 200;
                bitmap.CacheOption = BitmapCacheOption.OnLoad;
                bitmap.EndInit();
                bitmap.Freeze();

                ImgTemplatePreview.Source = bitmap;

                // 获取模板尺寸
                using var img = System.Drawing.Image.FromFile(path);
                if (TxtTemplateSize != null)
                {
                    TxtTemplateSize.Text = $"模板尺寸：{img.Width} x {img.Height} 像素";
                }

                // 分析透明区域
                var transparentArea = ImageCompositor.FindTransparentArea(path);
                if (TxtTransparentArea != null)
                {
                    if (transparentArea.Found)
                    {
                        TxtTransparentArea.Text = $"透明区域：X({transparentArea.MinX}-{transparentArea.MaxX}) Y({transparentArea.MinY}-{transparentArea.MaxY})  尺寸：{transparentArea.Width} x {transparentArea.Height}";

                        // 计算建议点位（透明区域中心）
                        int suggestedX = transparentArea.MinX;
                        int suggestedY = transparentArea.MinY;
                        int suggestedW = transparentArea.Width;
                        int suggestedH = transparentArea.Height;

                        if (TxtSuggestedPos != null)
                        {
                            TxtSuggestedPos.Text = $"建议点位：X={suggestedX}, Y={suggestedY}, 宽度={suggestedW}, 高度={suggestedH}";
                        }
                    }
                    else
                    {
                        TxtTransparentArea.Text = "未检测到透明区域";
                        if (TxtSuggestedPos != null)
                        {
                            TxtSuggestedPos.Text = "";
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                AppendLog($"加载模板预览失败：{ex.Message}");
                ImgTemplatePreview.Source = null;
                if (TxtTemplateSize != null) TxtTemplateSize.Text = "";
                if (TxtTransparentArea != null) TxtTransparentArea.Text = "";
                if (TxtSuggestedPos != null) TxtSuggestedPos.Text = "";
            }
        }

        /// <summary>
        /// 追加日志
        /// </summary>
        private void AppendLog(string message)
        {
            // 使用 Dispatcher 确保在 UI 线程上执行
            System.Windows.Application.Current.Dispatcher.Invoke(() =>
            {
                string timestamp = DateTime.Now.ToString("HH:mm:ss");
                TxtLog.AppendText($"[{timestamp}] {message}{Environment.NewLine}");
                TxtLog.ScrollToEnd();
            });
        }

        /// <summary>
        /// 加载监控文件夹的第一张照片用于预览
        /// </summary>
        private void LoadFirstPhotoFromFolder()
        {
            try
            {
                if (string.IsNullOrEmpty(TxtMonitorPath.Text) ||
                    !Directory.Exists(TxtMonitorPath.Text))
                {
                    return;
                }

                var photoFiles = Directory.GetFiles(TxtMonitorPath.Text, "*.jpg")
                    .Concat(Directory.GetFiles(TxtMonitorPath.Text, "*.jpeg"))
                    .Concat(Directory.GetFiles(TxtMonitorPath.Text, "*.png"))
                    .ToArray();

                if (photoFiles.Length > 0)
                {
                    _lastSelectedPhotoPath = photoFiles[0];
                    AppendLog($"已加载监控文件夹的第一张照片：{Path.GetFileName(_lastSelectedPhotoPath)}");
                    if (TxtPreviewStatus != null)
                    {
                        TxtPreviewStatus.Text = $"已加载照片：{Path.GetFileName(_lastSelectedPhotoPath)}，点击\"预览\"按钮查看合成效果";
                    }
                }
            }
            catch (Exception ex)
            {
                AppendLog($"加载第一张照片失败：{ex.Message}");
            }
        }

        /// <summary>
        /// 浏览监控文件夹
        /// </summary>
        private void BtnBrowseMonitorPath_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new System.Windows.Forms.FolderBrowserDialog
            {
                Description = "选择要监控的文件夹"
            };

            if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                TxtMonitorPath.Text = dialog.SelectedPath;
                LoadFirstPhotoFromFolder();
            }
        }

        /// <summary>
        /// 浏览模板文件
        /// </summary>
        private void BtnBrowseTemplatePath_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "选择模板图片",
                Filter = "图片文件|*.jpg;*.jpeg;*.png;*.bmp;*.gif|所有文件|*.*"
            };

            if (dialog.ShowDialog() == true)
            {
                TxtTemplatePath.Text = dialog.FileName;
                ShowTemplatePreview(dialog.FileName);
            }
        }

        /// <summary>
        /// 预览合成效果
        /// </summary>
        private void BtnPreview_Click(object sender, RoutedEventArgs e)
        {
            UpdatePreview();
        }

        /// <summary>
        /// 图层顺序变更
        /// </summary>
        private void CmbLayerOrder_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            // 只在用户操作时更新预览，初始化时不更新
            if (IsInitialized)
            {
                UpdatePreview();
            }
        }

        /// <summary>
        /// 启用/禁用自动监控
        /// </summary>
        private void ChkAutoMonitor_Checked(object sender, RoutedEventArgs e)
        {
            StartMonitoring();
        }

        private void ChkAutoMonitor_Unchecked(object sender, RoutedEventArgs e)
        {
            StopMonitoring();
        }

        /// <summary>
        /// 启动文件监控
        /// </summary>
        private void StartMonitoring()
        {
            string folderPath = TxtMonitorPath.Text.Trim();

            if (string.IsNullOrEmpty(folderPath) || !Directory.Exists(folderPath))
            {
                System.Windows.MessageBox.Show("请先选择有效的监控文件夹！", "提示",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                ChkAutoMonitor.IsChecked = false;
                return;
            }

            try
            {
                _watcher?.Dispose();

                _watcher = new FileSystemWatcher
                {
                    Path = folderPath,
                    Filter = "*.jpg",
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size
                };

                _watcher.Created += OnFileCreated;
                _watcher.EnableRaisingEvents = true;

                TxtMonitorStatus.Text = "监控运行中...";
                TxtMonitorStatus.Foreground = System.Windows.Media.Brushes.Green;
                AppendLog($"开始监控文件夹：{folderPath}");
            }
            catch (Exception ex)
            {
                AppendLog($"启动监控失败：{ex.Message}");
                ChkAutoMonitor.IsChecked = false;
            }
        }

        /// <summary>
        /// 停止文件监控
        /// </summary>
        private void StopMonitoring()
        {
            try
            {
                if (_watcher != null)
                {
                    _watcher.EnableRaisingEvents = false;
                    _watcher.Created -= OnFileCreated;
                    _watcher.Dispose();
                    _watcher = null;
                }

                TxtMonitorStatus.Text = "监控已停止";
                TxtMonitorStatus.Foreground = System.Windows.Media.Brushes.Gray;
                AppendLog("停止监控");
            }
            catch (Exception ex)
            {
                AppendLog($"停止监控失败：{ex.Message}");
            }
        }

        /// <summary>
        /// 文件创建事件处理
        /// </summary>
        private void OnFileCreated(object sender, FileSystemEventArgs e)
        {
            try
            {
                AppendLog($"检测到新文件：{e.Name}，等待写入完成...");

                if (!ImageCompositor.WaitForFileReady(e.FullPath))
                {
                    AppendLog($"文件 {e.Name} 等待超时，跳过处理");
                    return;
                }

                AppendLog($"文件就绪，开始处理：{e.Name}");

                // 在 UI 线程上读取配置参数
                string templatePath = "";
                int posX = 0, posY = 0, targetW = 0, targetH = 0;
                bool templateOnTop = false;

                System.Windows.Application.Current.Dispatcher.Invoke(() =>
                {
                    templatePath = TxtTemplatePath.Text;
                    int.TryParse(TxtPositionX.Text, out posX);
                    int.TryParse(TxtPositionY.Text, out posY);
                    int.TryParse(TxtTargetWidth.Text, out targetW);
                    int.TryParse(TxtTargetHeight.Text, out targetH);
                    templateOnTop = TemplateOnTop;
                });

                if (string.IsNullOrEmpty(templatePath) || !File.Exists(templatePath))
                {
                    AppendLog("模板文件未设置或不存在，跳过处理");
                    return;
                }

                if (posX == 0 && posY == 0 && targetW == 0 && targetH == 0)
                {
                    AppendLog("参数格式错误，跳过处理");
                    return;
                }

                // 检查是否已处理过该文件
                if (_database.IsFileProcessed(e.FullPath))
                {
                    AppendLog($"文件已处理过，跳过：{e.Name}");
                    return;
                }

                var result = ImageCompositor.ComposeImage(
                    templatePath,
                    e.FullPath,
                    _outputFolder,
                    positionX: posX,
                    positionY: posY,
                    targetWidth: targetW,
                    targetHeight: targetH,
                    templateOnTop: templateOnTop
                );

                if (result.Success)
                {
                    string orientation = result.Orientation == PhotoOrientation.Landscape ? "横版" : "竖版";
                    AppendLog($"合成成功 [{orientation}]: {Path.GetFileName(result.OutputPath)}");

                    // 记录到数据库
                    string templateName = Path.GetFileName(templatePath);
                    _database.AddCompositionRecord(e.FullPath, result.OutputPath, orientation, templateName);

                    // 更新最后合成图片路径
                    _lastComposedImagePath = result.OutputPath;

                    // 检查是否需要自动打印（在 UI 线程上访问 UI 控件）
                    bool shouldAutoPrint = false;
                    System.Windows.Application.Current.Dispatcher.Invoke(() =>
                    {
                        shouldAutoPrint = ChkAutoPrint?.IsChecked == true;
                    });

                    if (shouldAutoPrint)
                    {
                        AppendLog($"自动打印：{Path.GetFileName(result.OutputPath)}");

                        // 在 UI 线程上执行打印
                        System.Windows.Application.Current.Dispatcher.Invoke(() =>
                        {
                            PrintCurrentImage();
                        });
                    }
                }
                else
                {
                    AppendLog($"合成失败：{result.ErrorMessage}");
                }
            }
            catch (Exception ex)
            {
                AppendLog($"处理文件时出错：{ex.Message}");
            }
        }

        /// <summary>
        /// 更新合成预览
        /// </summary>
        private void UpdatePreview()
        {
            try
            {
                if (TxtPreviewStatus == null) return;

                if (string.IsNullOrEmpty(TxtTemplatePath.Text) ||
                    !File.Exists(TxtTemplatePath.Text))
                {
                    TxtPreviewStatus.Text = "请先选择模板";
                    return;
                }

                if (string.IsNullOrEmpty(_lastSelectedPhotoPath) ||
                    !File.Exists(_lastSelectedPhotoPath))
                {
                    TxtPreviewStatus.Text = "请先加载照片";
                    return;
                }

                if (!int.TryParse(TxtPositionX.Text, out int posX) ||
                    !int.TryParse(TxtPositionY.Text, out int posY) ||
                    !int.TryParse(TxtTargetWidth.Text, out int targetW) ||
                    !int.TryParse(TxtTargetHeight.Text, out int targetH))
                {
                    TxtPreviewStatus.Text = "参数格式错误";
                    return;
                }

                var result = ImageCompositor.ComposeImage(
                    TxtTemplatePath.Text,
                    _lastSelectedPhotoPath,
                    _outputFolder,
                    positionX: posX,
                    positionY: posY,
                    targetWidth: targetW,
                    targetHeight: targetH,
                    templateOnTop: TemplateOnTop
                );

                if (result.Success)
                {
                    var bitmap = new BitmapImage();
                    bitmap.BeginInit();
                    bitmap.UriSource = new Uri(result.OutputPath);
                    bitmap.DecodePixelWidth = 700;
                    bitmap.CacheOption = BitmapCacheOption.OnLoad;
                    bitmap.EndInit();
                    bitmap.Freeze();

                    ImgTemplatePreview.Source = bitmap;
                    TxtPreviewStatus.Text = $"预览已更新 (700x{bitmap.PixelHeight})";
                    AppendLog($"预览已更新");
                }
                else
                {
                    TxtPreviewStatus.Text = $"预览失败：{result.ErrorMessage}";
                }
            }
            catch (Exception ex)
            {
                if (TxtPreviewStatus != null)
                {
                    TxtPreviewStatus.Text = $"预览失败：{ex.Message}";
                }
                AppendLog($"更新预览失败：{ex.Message}");
            }
        }

        /// <summary>
        /// 查看预览大图
        /// </summary>
        private void BtnPreviewLarge_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (string.IsNullOrEmpty(TxtTemplatePath.Text) ||
                    !File.Exists(TxtTemplatePath.Text) ||
                    string.IsNullOrEmpty(_lastSelectedPhotoPath) ||
                    !File.Exists(_lastSelectedPhotoPath))
                {
                    System.Windows.MessageBox.Show("请先选择模板和照片！", "提示",
                        System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                    return;
                }

                if (!int.TryParse(TxtPositionX.Text, out int posX) ||
                    !int.TryParse(TxtPositionY.Text, out int posY) ||
                    !int.TryParse(TxtTargetWidth.Text, out int targetW) ||
                    !int.TryParse(TxtTargetHeight.Text, out int targetH))
                {
                    System.Windows.MessageBox.Show("参数格式错误！", "提示",
                        System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                    return;
                }

                var result = ImageCompositor.ComposeImage(
                    TxtTemplatePath.Text,
                    _lastSelectedPhotoPath,
                    _outputFolder,
                    positionX: posX,
                    positionY: posY,
                    targetWidth: targetW,
                    targetHeight: targetH,
                    templateOnTop: TemplateOnTop
                );

                if (result.Success)
                {
                    Process.Start("explorer.exe", result.OutputPath);
                    AppendLog($"已打开预览大图：{Path.GetFileName(result.OutputPath)}");
                }
                else
                {
                    System.Windows.MessageBox.Show($"生成预览失败：{result.ErrorMessage}", "错误",
                        System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
                }
            }
            catch (Exception ex)
            {
                AppendLog($"打开预览大图失败：{ex.Message}");
            }
        }

        /// <summary>
        /// 保存配置
        /// </summary>
        private void BtnSaveConfig_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                _config.MonitorFolderPath = TxtMonitorPath.Text.Trim();
                _config.TemplateImagePath = TxtTemplatePath.Text.Trim();

                if (int.TryParse(TxtPositionX.Text, out int x))
                    _config.PhotoPositionX = x;

                if (int.TryParse(TxtPositionY.Text, out int y))
                    _config.PhotoPositionY = y;

                if (int.TryParse(TxtTargetWidth.Text, out int w))
                    _config.PhotoTargetWidth = w;

                if (int.TryParse(TxtTargetHeight.Text, out int h))
                    _config.PhotoTargetHeight = h;

                _config.LayerOrder = CmbLayerOrder.SelectedIndex;

                // 保存打印参数
                SavePrintSettings();

                _config.Save();

                AppendLog("配置已保存");
                System.Windows.MessageBox.Show("配置已保存！", "提示",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                AppendLog($"保存配置失败：{ex.Message}");
                System.Windows.MessageBox.Show($"保存配置失败：{ex.Message}", "错误",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Error);
            }
        }

        /// <summary>
        /// 选择照片合成
        /// </summary>
        private void BtnCompose_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "选择要合成的照片",
                Filter = "图片文件|*.jpg;*.jpeg;*.png;*.bmp;*.gif|所有文件|*.*",
                Multiselect = true
            };

            if (dialog.ShowDialog() != true)
                return;

            if (string.IsNullOrEmpty(TxtTemplatePath.Text) ||
                !File.Exists(TxtTemplatePath.Text))
            {
                System.Windows.MessageBox.Show("请先选择模板图片！", "提示",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                return;
            }

            if (!int.TryParse(TxtPositionX.Text, out int posX) ||
                !int.TryParse(TxtPositionY.Text, out int posY) ||
                !int.TryParse(TxtTargetWidth.Text, out int targetW) ||
                !int.TryParse(TxtTargetHeight.Text, out int targetH))
            {
                System.Windows.MessageBox.Show("参数格式错误！", "提示",
                    System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Warning);
                return;
            }

            int successCount = 0;
            int failCount = 0;
            int skippedCount = 0;

            foreach (var file in dialog.FileNames)
            {
                AppendLog($"处理：{System.IO.Path.GetFileName(file)}");

                // 检查是否已处理过该文件
                if (_database.IsFileProcessed(file))
                {
                    AppendLog($"  文件已处理过，跳过");
                    skippedCount++;
                    continue;
                }

                var result = ImageCompositor.ComposeImage(
                    TxtTemplatePath.Text,
                    file,
                    _outputFolder,
                    positionX: posX,
                    positionY: posY,
                    targetWidth: targetW,
                    targetHeight: targetH,
                    templateOnTop: TemplateOnTop
                );

                if (result.Success)
                {
                    string orientation = result.Orientation == PhotoOrientation.Landscape ? "横版" : "竖版";
                    AppendLog($"  合成成功 [{orientation}]: {System.IO.Path.GetFileName(result.OutputPath)}");

                    // 记录到数据库
                    string templateName = Path.GetFileName(TxtTemplatePath.Text);
                    _database.AddCompositionRecord(file, result.OutputPath, orientation, templateName);

                    // 更新最后合成图片路径
                    _lastComposedImagePath = result.OutputPath;

                    successCount++;
                }
                else
                {
                    AppendLog($"  合成失败：{result.ErrorMessage}");
                    failCount++;
                }
            }

            string message = $"合成完成！\n\n成功：{successCount} 张\n失败：{failCount} 张\n跳过：{skippedCount} 张\n\n输出文件夹：{_outputFolder}";
            System.Windows.MessageBox.Show(message, "完成", System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);

            // 如果只成功合成了一张且开启了自动打印，则打印
            if (successCount == 1 && ChkAutoPrint?.IsChecked == true && !string.IsNullOrEmpty(_lastComposedImagePath))
            {
                AppendLog($"自动打印：{Path.GetFileName(_lastComposedImagePath)}");
                PrintCurrentImage();
            }

            try
            {
                Process.Start("explorer.exe", _outputFolder);
            }
            catch { }
        }

        /// <summary>
        /// 打开输出文件夹
        /// </summary>
        private void BtnOpenOutputFolder_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (Directory.Exists(_outputFolder))
                {
                    Process.Start("explorer.exe", _outputFolder);
                }
                else
                {
                    System.Windows.MessageBox.Show("输出文件夹不存在，请先合成照片。", "提示",
                        System.Windows.MessageBoxButton.OK, System.Windows.MessageBoxImage.Information);
                }
            }
            catch (Exception ex)
            {
                AppendLog($"打开文件夹失败：{ex.Message}");
            }
        }

        /// <summary>
        /// 退出
        /// </summary>
        private void BtnExit_Click(object sender, RoutedEventArgs e)
        {
            StopMonitoring();
            _database?.Dispose();
            System.Windows.Application.Current.Shutdown();
        }

        /// <summary>
        /// 窗口关闭时清理资源
        /// </summary>
        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            StopMonitoring();
            _database?.Dispose();
            _watcher?.Dispose();
        }

        /// <summary>
        /// GroupBox 标题栏点击事件 - 切换折叠状态
        /// </summary>
        private void HeaderBorder_MouseLeftButtonUp(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            if (sender is Border headerBorder)
            {
                // 向上查找 GroupBox
                var groupBox = FindParent<System.Windows.Controls.GroupBox>(headerBorder);
                if (groupBox != null)
                {
                    // 切换 Tag 值
                    groupBox.Tag = !(groupBox.Tag is bool boolValue) || !boolValue;
                }
            }
        }

        /// <summary>
        /// 刷新打印机列表
        /// </summary>
        private void BtnRefreshPrinters_Click(object sender, RoutedEventArgs e)
        {
            RefreshPrinterList();
            AppendLog("已刷新打印机列表");
        }

        /// <summary>
        /// 立即打印合成照片
        /// </summary>
        private void BtnPrint_Click(object sender, RoutedEventArgs e)
        {
            // 如果开启了打印前预览，则先显示预览
            if (ChkShowPreview?.IsChecked == true)
            {
                ShowPrintPreview();
            }
            PrintCurrentImage();
        }

        /// <summary>
        /// 打印预览
        /// </summary>
        private void BtnPrintPreview_Click(object sender, RoutedEventArgs e)
        {
            ShowPrintPreview();
        }

        /// <summary>
        /// 纸张大小选择改变
        /// </summary>
        private void CmbPaperSize_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // 确保文本框已初始化
            if (TxtPaperWidth == null || TxtPaperHeight == null)
                return;

            // 根据 SelectedIndex 更新纸张大小（0-7 是预设，8 是自定义）
            int selectedIndex = CmbPaperSize?.SelectedIndex ?? 0;

            var paperSizes = new Dictionary<int, (int width, int height)>
            {
                { 0, (210, 297) },  // A4
                { 1, (297, 420) },  // A3
                { 2, (148, 210) },  // A5
                { 3, (250, 353) },  // B4
                { 4, (176, 250) },  // B5
                { 5, (216, 279) },  // Letter
                { 6, (216, 356) },  // Legal
                { 7, (102, 152) }   // 4R
            };

            if (selectedIndex >= 0 && selectedIndex <= 7 && paperSizes.TryGetValue(selectedIndex, out var size))
            {
                TxtPaperWidth.Text = size.width.ToString();
                TxtPaperHeight.Text = size.height.ToString();
                TxtPaperWidth.IsEnabled = false;
                TxtPaperHeight.IsEnabled = false;
            }
            else if (selectedIndex == 8) // 自定义
            {
                TxtPaperWidth.IsEnabled = true;
                TxtPaperHeight.IsEnabled = true;
            }
        }

        /// <summary>
        /// 缩放模式选择改变
        /// </summary>
        private void CmbScaleMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // 只有在自定义比例模式时启用缩放比例输入框
            if (TxtScalePercent != null)
            {
                TxtScalePercent.IsEnabled = CmbScaleMode?.SelectedIndex == 3;
            }
        }

        /// <summary>
        /// 查找父控件
        /// </summary>
        private static T? FindParent<T>(DependencyObject child) where T : DependencyObject
        {
            DependencyObject parentObject = VisualTreeHelper.GetParent(child);
            if (parentObject == null)
            {
                return null;
            }

            if (parentObject is T parent)
            {
                return parent;
            }

            return FindParent<T>(parentObject);
        }
    }
}

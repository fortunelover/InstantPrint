using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Printing;
using System.IO;
using System.Linq;

namespace InstantPrint.Services
{
    /// <summary>
    /// 打印方向枚举
    /// </summary>
    public enum PrintOrientation
    {
        Landscape = 0,
        Portrait = 1
    }

    /// <summary>
    /// 缩放模式枚举
    /// </summary>
    public enum ScaleMode
    {
        FitPage = 0,      // 适应页面
        FillPage = 1,     // 填充页面
        OriginalSize = 2, // 原始尺寸
        CustomPercent = 3 // 自定义比例
    }

    /// <summary>
    /// 打印模式枚举
    /// </summary>
    public enum PrintModeType
    {
        Normal = 0,    // 普通打印
        FullBleed = 1, // 满版打印
        CenteredMargin = 2 // 居中留白
    }

    /// <summary>
    /// 打印参数配置
    /// </summary>
    public class PrintSettings
    {
        public string? PrinterName { get; set; }
        public PrintOrientation Orientation { get; set; } = PrintOrientation.Portrait;
        public int PaperWidthMm { get; set; } = 210;  // A4 默认宽度
        public int PaperHeightMm { get; set; } = 297; // A4 默认高度
        public ScaleMode ScaleMode { get; set; } = ScaleMode.FitPage;
        public int ScalePercent { get; set; } = 100;
        public PrintModeType PrintMode { get; set; } = PrintModeType.Normal;
        public int BorderSizeMm { get; set; } = 0;
        public bool HighQuality { get; set; } = true;
        public bool AutoColorAdjust { get; set; } = false;
    }

    /// <summary>
    /// 打印服务结果
    /// </summary>
    public class PrintResult
    {
        public bool Success { get; set; }
        public string? ErrorMessage { get; set; }
        public string? OutputPath { get; set; }
    }

    /// <summary>
    /// 打印服务
    /// </summary>
    public class PrintService
    {
        /// <summary>
        /// 使用默认打印机静默打印图片
        /// </summary>
        /// <param name="imagePath">图片路径</param>
        /// <param name="printerName">打印机名称（空字符串表示默认打印机）</param>
        /// <returns>打印结果</returns>
        public static PrintResult PrintImage(string imagePath, string? printerName = null)
        {
            return PrintImage(imagePath, new PrintSettings { PrinterName = printerName });
        }

        /// <summary>
        /// 使用指定参数打印图片
        /// </summary>
        /// <param name="imagePath">图片路径</param>
        /// <param name="settings">打印参数</param>
        /// <returns>打印结果</returns>
        public static PrintResult PrintImage(string imagePath, PrintSettings settings)
        {
            var result = new PrintResult();

            try
            {
                if (!File.Exists(imagePath))
                {
                    result.Success = false;
                    result.ErrorMessage = $"文件不存在：{imagePath}";
                    return result;
                }

                // 使用 PrintDocument 进行打印
                PrintDocument printDoc = new PrintDocument();

                // 设置打印机
                if (!string.IsNullOrEmpty(settings.PrinterName))
                {
                    printDoc.PrinterSettings.PrinterName = settings.PrinterName;
                }

                // 设置纸张方向
                printDoc.DefaultPageSettings.Landscape = settings.Orientation == PrintOrientation.Landscape;

                // 设置纸张大小（毫米转百分之一英寸）
                float paperWidthHundredths = MmToHundredthsOfInch(settings.PaperWidthMm);
                float paperHeightHundredths = MmToHundredthsOfInch(settings.PaperHeightMm);

                // 如果打印机支持自定义纸张大小，则设置
                foreach (PaperSize size in printDoc.PrinterSettings.PaperSizes)
                {
                    if (Math.Abs(size.Width - paperWidthHundredths) < 1 &&
                        Math.Abs(size.Height - paperHeightHundredths) < 1)
                    {
                        printDoc.DefaultPageSettings.PaperSize = size;
                        break;
                    }
                }

                // 如果没找到匹配的纸张大小，使用自定义设置
                if (printDoc.DefaultPageSettings.PaperSize.Width != (int)paperWidthHundredths ||
                    printDoc.DefaultPageSettings.PaperSize.Height != (int)paperHeightHundredths)
                {
                    // 尝试设置自定义纸张
                    var customPaper = new PaperSize("Custom", (int)paperWidthHundredths, (int)paperHeightHundredths);
                    printDoc.DefaultPageSettings.PaperSize = customPaper;
                }

                // 加载图片
                using var imageToPrint = Image.FromFile(imagePath);

                // 计算边框（毫米转像素）
                float borderPixels = MmToPixels(settings.BorderSizeMm, printDoc);

                // 设置打印事件处理
                printDoc.PrintPage += (sender, e) =>
                {
                    // 计算可打印区域（减去边框）
                    float printableX = e.PageBounds.X + borderPixels;
                    float printableY = e.PageBounds.Y + borderPixels;
                    float printableWidth = e.PageBounds.Width - 2 * borderPixels;
                    float printableHeight = e.PageBounds.Height - 2 * borderPixels;

                    // 根据缩放模式计算图片尺寸
                    float imgWidth, imgHeight, imgX, imgY;

                    switch (settings.ScaleMode)
                    {
                        case ScaleMode.FitPage:
                            // 适应页面（保持宽高比）
                            float scaleX = printableWidth / (float)imageToPrint.Width;
                            float scaleY = printableHeight / (float)imageToPrint.Height;
                            float scale = Math.Min(scaleX, scaleY);
                            imgWidth = imageToPrint.Width * scale;
                            imgHeight = imageToPrint.Height * scale;
                            imgX = printableX + (printableWidth - imgWidth) / 2;
                            imgY = printableY + (printableHeight - imgHeight) / 2;
                            break;

                        case ScaleMode.FillPage:
                            // 填充页面（裁剪）
                            float pageRatio = printableWidth / printableHeight;
                            float imgRatio = (float)imageToPrint.Width / imageToPrint.Height;
                            if (imgRatio > pageRatio)
                            {
                                imgHeight = printableHeight;
                                imgWidth = imageToPrint.Width * (printableHeight / imageToPrint.Height);
                            }
                            else
                            {
                                imgWidth = printableWidth;
                                imgHeight = imageToPrint.Height * (printableWidth / imageToPrint.Width);
                            }
                            imgX = printableX + (printableWidth - imgWidth) / 2;
                            imgY = printableY + (printableHeight - imgHeight) / 2;
                            break;

                        case ScaleMode.OriginalSize:
                            // 原始尺寸
                            imgWidth = imageToPrint.Width;
                            imgHeight = imageToPrint.Height;
                            imgX = printableX + (printableWidth - imgWidth) / 2;
                            imgY = printableY + (printableHeight - imgHeight) / 2;
                            break;

                        case ScaleMode.CustomPercent:
                            // 自定义比例
                            float customScale = settings.ScalePercent / 100f;
                            imgWidth = imageToPrint.Width * customScale;
                            imgHeight = imageToPrint.Height * customScale;
                            imgX = printableX + (printableWidth - imgWidth) / 2;
                            imgY = printableY + (printableHeight - imgHeight) / 2;
                            break;

                        default:
                            imgWidth = imageToPrint.Width;
                            imgHeight = imageToPrint.Height;
                            imgX = printableX;
                            imgY = printableY;
                            break;
                    }

                    // 根据打印模式调整
                    if (settings.PrintMode == PrintModeType.FullBleed)
                    {
                        // 满版打印，撑满整个页面
                        imgWidth = e.PageBounds.Width;
                        imgHeight = e.PageBounds.Height;
                        imgX = 0;
                        imgY = 0;
                    }

                    // 设置高质量渲染
                    if (settings.HighQuality)
                    {
                        e.Graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                        e.Graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                    }

                    // 色彩调整
                    if (settings.AutoColorAdjust)
                    {
                        var colorMatrix = new System.Drawing.Imaging.ColorMatrix(
                            new float[][]
                            {
                                new float[] {1.1f, 0, 0, 0, 0},
                                new float[] {0, 1.1f, 0, 0, 0},
                                new float[] {0, 0, 1.1f, 0, 0},
                                new float[] {0, 0, 0, 1, 0},
                                new float[] {0, 0, 0, 0, 1}
                            }
                        );
                        using var imgAttr = new System.Drawing.Imaging.ImageAttributes();
                        imgAttr.SetColorMatrix(colorMatrix);
                        e.Graphics.DrawImage(imageToPrint,
                            new Rectangle((int)imgX, (int)imgY, (int)imgWidth, (int)imgHeight),
                            0, 0, imageToPrint.Width, imageToPrint.Height,
                            GraphicsUnit.Pixel, imgAttr);
                    }
                    else
                    {
                        e.Graphics.DrawImage(imageToPrint, (int)imgX, (int)imgY, (int)imgWidth, (int)imgHeight);
                    }
                };

                // 同步打印
                printDoc.Print();

                result.Success = true;
                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = $"打印失败：{ex.Message}";
                return result;
            }
        }

        /// <summary>
        /// 毫米转换为百分之一英寸
        /// </summary>
        private static float MmToHundredthsOfInch(float mm)
        {
            return mm * 100 / 25.4f;
        }

        /// <summary>
        /// 毫米转换为像素
        /// </summary>
        private static float MmToPixels(float mm, PrintDocument printDoc)
        {
            // 使用标准打印 DPI (通常为 96 或 300)
            float dpi = 300f;
            return mm / 25.4f * dpi;
        }

        /// <summary>
        /// 获取默认打印机名称
        /// </summary>
        /// <returns>默认打印机名称</returns>
        public static string? GetDefaultPrinterName()
        {
            try
            {
                PrintDocument printDoc = new PrintDocument();
                return printDoc.PrinterSettings.PrinterName;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"获取默认打印机失败：{ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 获取所有可用打印机列表
        /// </summary>
        /// <returns>打印机名称数组</returns>
        public static string[] GetAvailablePrinters()
        {
            try
            {
                string[] printers = PrinterSettings.InstalledPrinters.Cast<string>().ToArray();
                return printers;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"获取打印机列表失败：{ex.Message}");
                return Array.Empty<string>();
            }
        }
    }
}

using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Threading;

namespace InstantPrint.Services
{
    /// <summary>
    /// 照片方向类型
    /// </summary>
    public enum PhotoOrientation
    {
        /// <summary>
        /// 横版（宽度 > 高度）
        /// </summary>
        Landscape,
        /// <summary>
        /// 竖版（高度 >= 宽度）
        /// </summary>
        Portrait
    }

    /// <summary>
    /// 图像合成结果
    /// </summary>
    public class ComposeResult
    {
        public bool Success { get; set; }
        public string? OutputPath { get; set; }
        public string? ErrorMessage { get; set; }
        public PhotoOrientation Orientation { get; set; }
    }

    /// <summary>
    /// 图像合成服务
    /// </summary>
    public class ImageCompositor
    {
        /// <summary>
        /// 透明区域信息
        /// </summary>
        public class TransparentAreaInfo
        {
            public int MinX { get; set; }
            public int MinY { get; set; }
            public int MaxX { get; set; }
            public int MaxY { get; set; }
            public int Width => MaxX - MinX + 1;
            public int Height => MaxY - MinY + 1;
            public bool Found { get; set; }
        }

        /// <summary>
        /// 检测透明区域（PNG alpha 通道）
        /// </summary>
        /// <param name="imagePath">图片路径</param>
        /// <param name="alphaThreshold">透明度阈值（0-255），小于此值视为透明</param>
        /// <returns>透明区域信息</returns>
        public static TransparentAreaInfo FindTransparentArea(string imagePath, int alphaThreshold = 128)
        {
            var info = new TransparentAreaInfo { Found = false };

            try
            {
                using var bitmap = new Bitmap(imagePath);
                int width = bitmap.Width;
                int height = bitmap.Height;

                int minX = width, maxX = 0, minY = height, maxY = 0;
                bool foundTransparent = false;

                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        Color pixel = bitmap.GetPixel(x, y);
                        // Alpha 值小于阈值的视为透明
                        if (pixel.A < alphaThreshold)
                        {
                            foundTransparent = true;
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                            if (y < minY) minY = y;
                            if (y > maxY) maxY = y;
                        }
                    }
                }

                if (foundTransparent)
                {
                    info.MinX = minX;
                    info.MinY = minY;
                    info.MaxX = maxX;
                    info.MaxY = maxY;
                    info.Found = true;
                }

                return info;
            }
            catch (Exception)
            {
                return info;
            }
        }

        /// <summary>
        /// 判断照片方向
        /// </summary>
        /// <param name="imagePath">图片路径</param>
        /// <returns>照片方向</returns>
        public static PhotoOrientation GetPhotoOrientation(string imagePath)
        {
            try
            {
                using var img = Image.FromFile(imagePath);
                if (img.Width > img.Height)
                {
                    return PhotoOrientation.Landscape;
                }
                return PhotoOrientation.Portrait;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"无法读取图片信息：{ex.Message}", ex);
            }
        }

        /// <summary>
        /// 合成图像
        /// </summary>
        /// <param name="templatePath">模板图片路径（PNG 透明背景）</param>
        /// <param name="photoPath">用户照片路径</param>
        /// <param name="outputDir">输出目录</param>
        /// <param name="positionX">照片 X 坐标</param>
        /// <param name="positionY">照片 Y 坐标</param>
        /// <param name="targetWidth">目标宽度</param>
        /// <param name="targetHeight">目标高度</param>
        /// <param name="templateOnTop">模板是否在上层（true=模板在上，false=照片在上）</param>
        /// <returns>合成结果</returns>
        public static ComposeResult ComposeImage(
            string templatePath,
            string photoPath,
            string outputDir,
            int positionX,
            int positionY,
            int targetWidth,
            int targetHeight,
            bool templateOnTop = false)
        {
            var result = new ComposeResult();

            try
            {
                // 判断照片方向
                result.Orientation = GetPhotoOrientation(photoPath);

                // 确保输出目录存在
                if (!Directory.Exists(outputDir))
                {
                    Directory.CreateDirectory(outputDir);
                }

                // 生成输出文件名（按日期时间命名）
                string fileName = $"Print_{DateTime.Now:yyyyMMdd_HHmmss}.png";
                string outputPath = Path.Combine(outputDir, fileName);

                // 加载模板和照片
                using var template = Image.FromFile(templatePath);
                using var photo = Image.FromFile(photoPath);

                // 创建画布（使用支持透明度的格式）
                using var bitmap = new Bitmap(template.Width, template.Height, PixelFormat.Format32bppArgb);
                using var graphics = Graphics.FromImage(bitmap);
                graphics.Clear(Color.White);
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
                graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;

                if (templateOnTop)
                {
                    // 模板在上：先画照片，再画模板（模板透明区域会透出照片）
                    graphics.DrawImage(photo, positionX, positionY, targetWidth, targetHeight);
                    graphics.DrawImage(template, 0, 0, template.Width, template.Height);
                }
                else
                {
                    // 照片在上：先画模板，再画照片
                    graphics.DrawImage(template, 0, 0, template.Width, template.Height);
                    graphics.DrawImage(photo, positionX, positionY, targetWidth, targetHeight);
                }

                // 保存合成图像
                bitmap.Save(outputPath, ImageFormat.Png);

                result.Success = true;
                result.OutputPath = outputPath;

                return result;
            }
            catch (FileNotFoundException ex)
            {
                result.Success = false;
                result.ErrorMessage = $"文件未找到：{ex.Message}";
                return result;
            }
            catch (Exception ex)
            {
                result.Success = false;
                result.ErrorMessage = $"图像合成失败：{ex.Message}";
                return result;
            }
        }

        /// <summary>
        /// 等待文件写入完成
        /// </summary>
        /// <param name="filePath">文件路径</param>
        /// <param name="timeoutMs">超时时间（毫秒）</param>
        /// <returns>是否成功等待文件写入完成</returns>
        public static bool WaitForFileReady(string filePath, int timeoutMs = 5000)
        {
            int elapsed = 0;
            int checkInterval = 100;

            while (elapsed < timeoutMs)
            {
                try
                {
                    using var stream = File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.None);
                    stream.Seek(0, SeekOrigin.End);
                    return true;
                }
                catch (IOException)
                {
                    Thread.Sleep(checkInterval);
                    elapsed += checkInterval;
                }
                catch (Exception)
                {
                    Thread.Sleep(checkInterval);
                    elapsed += checkInterval;
                }
            }

            return false;
        }
    }
}

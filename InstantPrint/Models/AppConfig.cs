using System.IO;
using Newtonsoft.Json;

namespace InstantPrint.Models
{
    /// <summary>
    /// 应用程序配置模型
    /// </summary>
    public class AppConfig
    {
        /// <summary>
        /// 监控文件夹路径
        /// </summary>
        public string MonitorFolderPath { get; set; } = string.Empty;

        /// <summary>
        /// 模板图片路径
        /// </summary>
        public string TemplateImagePath { get; set; } = string.Empty;

        /// <summary>
        /// 照片在模板上的 X 坐标
        /// </summary>
        public int PhotoPositionX { get; set; } = 100;

        /// <summary>
        /// 照片在模板上的 Y 坐标
        /// </summary>
        public int PhotoPositionY { get; set; } = 100;

        /// <summary>
        /// 照片合成后的目标宽度
        /// </summary>
        public int PhotoTargetWidth { get; set; } = 300;

        /// <summary>
        /// 照片合成后的目标高度
        /// </summary>
        public int PhotoTargetHeight { get; set; } = 400;

        /// <summary>
        /// 图层顺序（0=照片在上，1=模板在上）
        /// </summary>
        public int LayerOrder { get; set; } = 0;

        #region 打印配置

        /// <summary>
        /// 打印方向（0=横向，1=纵向）
        /// </summary>
        public int PrintOrientation { get; set; } = 1;

        /// <summary>
        /// 纸张大小预设
        /// </summary>
        public string PaperSizePreset { get; set; } = "A4";

        /// <summary>
        /// 自定义纸张宽度 (mm)
        /// </summary>
        public int PaperWidthMm { get; set; } = 210;

        /// <summary>
        /// 自定义纸张高度 (mm)
        /// </summary>
        public int PaperHeightMm { get; set; } = 297;

        /// <summary>
        /// 缩放模式（0=适应页面，1=填充页面，2=原始尺寸，3=自定义比例）
        /// </summary>
        public int ScaleMode { get; set; } = 0;

        /// <summary>
        /// 自定义缩放比例 (%)
        /// </summary>
        public int ScalePercent { get; set; } = 100;

        /// <summary>
        /// 打印模式（0=普通，1=满版，2=居中留白）
        /// </summary>
        public int PrintMode { get; set; } = 0;

        /// <summary>
        /// 边框大小 (mm)
        /// </summary>
        public int BorderSizeMm { get; set; } = 0;

        /// <summary>
        /// 是否高质量打印
        /// </summary>
        public bool HighQualityPrint { get; set; } = true;

        /// <summary>
        /// 是否自动色彩调整
        /// </summary>
        public bool AutoColorAdjust { get; set; } = false;

        /// <summary>
        /// 是否打印前预览
        /// </summary>
        public bool ShowPrintPreview { get; set; } = false;

        #endregion

        /// <summary>
        /// 配置文件路径
        /// </summary>
        private static string ConfigFilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "InstantPrint",
            "config.json"
        );

        /// <summary>
        /// 加载配置文件
        /// </summary>
        public static AppConfig Load()
        {
            try
            {
                if (File.Exists(ConfigFilePath))
                {
                    string json = File.ReadAllText(ConfigFilePath);
                    var config = JsonConvert.DeserializeObject<AppConfig>(json);
                    return config ?? new AppConfig();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"加载配置失败：{ex.Message}");
            }
            return new AppConfig();
        }

        /// <summary>
        /// 保存配置文件
        /// </summary>
        public void Save()
        {
            try
            {
                string? configDir = Path.GetDirectoryName(ConfigFilePath);
                if (!string.IsNullOrEmpty(configDir) && !Directory.Exists(configDir))
                {
                    Directory.CreateDirectory(configDir);
                }

                string json = JsonConvert.SerializeObject(this, Formatting.Indented);
                File.WriteAllText(ConfigFilePath, json);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"保存配置失败：{ex.Message}");
                throw;
            }
        }
    }
}

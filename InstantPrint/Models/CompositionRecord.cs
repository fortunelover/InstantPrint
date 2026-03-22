using System;

namespace InstantPrint.Models
{
    /// <summary>
    /// 合成记录模型
    /// </summary>
    public class CompositionRecord
    {
        /// <summary>
        /// 记录 ID
        /// </summary>
        public int Id { get; set; }

        /// <summary>
        /// 源文件路径
        /// </summary>
        public string SourcePath { get; set; } = string.Empty;

        /// <summary>
        /// 源文件哈希值（用于检测文件是否相同）
        /// </summary>
        public string FileHash { get; set; } = string.Empty;

        /// <summary>
        /// 输出文件路径
        /// </summary>
        public string OutputPath { get; set; } = string.Empty;

        /// <summary>
        /// 合成时间
        /// </summary>
        public DateTime CreatedAt { get; set; } = DateTime.Now;

        /// <summary>
        /// 照片方向
        /// </summary>
        public string Orientation { get; set; } = string.Empty;

        /// <summary>
        /// 模板名称
        /// </summary>
        public string TemplateName { get; set; } = string.Empty;

        /// <summary>
        /// 首次打印时间（可为空）
        /// </summary>
        public DateTime? PrintedAt { get; set; }

        /// <summary>
        /// 打印次数
        /// </summary>
        public int PrintCount { get; set; }
    }
}

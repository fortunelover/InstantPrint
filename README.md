# InstantPrint 照片合成打印系统

## 项目结构

```
InstantPrint/
├── InstantPrint.sln              # 解决方案文件
├── InstantPrint/
│   ├── InstantPrint.csproj       # 项目文件
│   ├── App.xaml                  # 应用程序入口
│   ├── App.xaml.cs
│   ├── MainWindow.xaml           # 主窗口界面
│   ├── MainWindow.xaml.cs        # 主窗口逻辑
│   ├── Models/
│   │   └── AppConfig.cs          # 配置模型类
│   └── Services/
│       ├── ImageCompositor.cs    # 图像合成服务
│       └── PrintService.cs       # 打印服务
```

## 添加 NuGet 包

项目已配置以下 NuGet 包（在 `.csproj` 文件中）：

1. **System.Drawing.Common** (v6.0.0) - 图像合成
2. **Newtonsoft.Json** (v13.0.3) - JSON 序列化

### 手动安装包（如果需要）

使用 .NET CLI：
```bash
cd InstantPrint
dotnet restore
```

或在 Visual Studio 中：
- 右键项目 → 管理 NuGet 程序包
- 搜索并安装上述包

## 编译运行

```bash
cd D:\Soft\InstantPrint
dotnet build
dotnet run
```

或在 Visual Studio 中打开 `InstantPrint.sln` 并按 F5 运行。

## 功能说明

### 1. 监控设置
- 选择要监控的文件夹
- 启用/禁用自动监控
- 当文件夹中出现新的 `.jpg` 文件时自动处理

### 2. 模板设置
- 选择背景模板图片
- 实时预览模板

### 3. 照片参数
- **X/Y 坐标**: 照片在模板上的粘贴位置
- **目标宽度/高度**: 照片缩放后的尺寸
- **自动打印**: 合成后是否自动打印

### 4. 打印设置
- 选择打印机（默认或指定打印机）

### 5. 配置保存
- 点击"保存配置"按钮保存到本地 JSON 文件
- 下次启动时自动加载配置
- 配置文件位置：`%LOCALAPPDATA%\InstantPrint\config.json`

## 照片方向判断逻辑

```csharp
if (图片宽度 > 图片高度) → 横版 (Landscape)
else → 竖版 (Portrait)
```

## 文件写入等待

使用 `ImageCompositor.WaitForFileReady()` 方法：
- 每 100ms 检查一次文件是否可独占读取
- 默认超时 5 秒
- 确保文件完全写入后再处理

## 输出文件

合成后的图片保存到：
- 桌面 `InstantPrint_Output` 文件夹
- 命名格式：`Print_yyyyMMdd_HHmmss.png`

## 异常处理

所有文件操作和图像合成操作都包含 try-catch：
- 文件不存在检查
- IO 异常处理
- 图像格式异常处理
- 详细的错误日志输出

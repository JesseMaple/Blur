# Blur 应用管理器 —— 验收报告

- 版本：v2.0（对应 `projs/Blur/PRD.md` v2.0）
- 技术栈：C# 12 / .NET 8 / WPF（x64）
- 发布产物：`result/publish/Blur.exe`（单文件、自包含，无需安装 .NET 运行时）
- 开发/构建环境：工作区内的便携版 .NET SDK `.envs/dotnetenvs/sdk-8.x`（8.0.427）

---

## 一、项目目录树

```
Blur/
├── PRD.md                          # 产品需求文档
├── src/                            # 源码（WPF 应用）
│   ├── Blur.csproj                 # 项目文件（net8.0-windows / WinExe / WPF）
│   ├── app.manifest                # 清单：asInvoker + PerMonitorV2 DPI
│   ├── App.xaml / App.xaml.cs      # 应用入口、全局样式、自检模式
│   ├── MainWindow.xaml / .cs       # 主窗口：顶部添加区 / 中部网格 / 底部操作区
│   ├── FolderWindow.xaml / .cs     # 文件夹独立窗口（无顶/底栏、无翻页）
│   ├── EditAppDialog.xaml / .cs    # 应用修改弹窗（程序 / 图标 / 删除 三个标签）
│   ├── EditFolderDialog.xaml / .cs # 文件夹修改弹窗（名称标签，亦用于新建取名）
│   ├── Controls/
│   │   ├── SlotBoard.xaml / .cs    # 槽位看板：网格、选中、双击、拖拽、右键菜单、内联重命名
│   │   └── ToastOverlay.xaml / .cs # 底部 Toast 提示层
│   ├── Models/
│   │   ├── AppItem.cs              # 应用/文件夹数据模型（含 children 递归）
│   │   ├── BlurConfig.cs           # 主配置（schema_version/window/layout/current_page/apps）
│   │   ├── LayoutConfig.cs         # 布局参数（槽位数、单元最小尺寸、列数上下限）
│   │   ├── WindowConfig.cs         # 窗口尺寸与最大化状态
│   │   └── ItemTypes.cs            # "app" / "folder" 常量
│   ├── Services/
│   │   ├── ConfigService.cs        # 配置加载/校验/备份/原子写盘/损坏恢复
│   │   ├── IconService.cs          # 图标提取（Shell Item / SHGetFileInfo / ExtractIconEx）、占位图标
│   │   ├── LaunchService.cs        # 启动程序、执行卸载程序（120 秒超时）
│   │   ├── ThemeService.cs         # 跟随系统深色/浅色（只读注册表）
│   │   └── AppEvents.cs            # 跨窗口事件总线（配置变更 / 全局提示）
│   ├── ViewModels/
│   │   ├── ViewModelBase.cs        # INotifyPropertyChanged 基类
│   │   ├── RelayCommand.cs         # 轻量命令
│   │   ├── SlotViewModel.cs        # 单槽位视图模型 + 图标/预览构建
│   │   ├── BoardViewModel.cs       # 主窗口与文件夹窗口共用的看板逻辑
│   │   ├── MainViewModel.cs        # 主窗口：页管理、添加、翻页、释放文件夹
│   │   ├── FolderViewModel.cs      # 文件夹窗口视图模型
│   │   └── OperationResult.cs      # 操作结果（成功 + 中文提示）
│   └── Helpers/                    # 纯函数逻辑（全部可单元测试）
│       ├── SlotLayoutHelper.cs     # ComputeColumns / ComputeRows / 行列换算
│       ├── PageHelper.cs           # FindFirstEmptySlot / InsertPageAfter / CompactEmptyPages
│       ├── FolderHelper.cs         # Flatten / CanAcceptChild / ReleaseToMainPages
│       └── ReleaseResult.cs        # "移除文件夹"结果
├── tests/
│   ├── run-tests.ps1               # 一键构建并运行测试（临时设置 DOTNET_ROOT，不污染系统）
│   └── Blur.Tests/
│       ├── Blur.Tests.csproj       # 控制台测试工程（引用 src，STA）
│       ├── Program.cs              # 测试入口（运行前自动清理临时目录）
│       ├── TestFramework.cs        # 极简断言与统计（不引入第三方框架）
│       ├── TestPaths.cs            # 由输出目录向上定位 projs/Blur
│       └── Tests/
│           ├── SlotLayoutTests.cs
│           ├── PageHelperTests.cs
│           ├── FolderHelperTests.cs
│           ├── ConfigServiceTests.cs
│           ├── IconServiceTests.cs
│           └── MainViewModelTests.cs
├── test_data/
│   ├── sample_config.json          # 完整示例配置（2 应用 + 1 含 2 子项文件夹）
│   ├── expected/sample_summary.json# 示例配置的预期统计摘要（测试逐项断言）
│   ├── sample_apps/
│   │   ├── demo_app.cmd            # 示例"程序"
│   │   └── dummy_uninstaller.bat   # 示例卸载程序（执行后写出标记文件）
│   └── README.md                   # 测试数据说明
└── result/
    ├── README.md                   # 本验收报告
    ├── publish/Blur.exe            # 单文件自包含发布产物（约 139 MB）
    └── screenshots/                # 离屏渲染的界面截图（自检产物）
        ├── self-check.png          # 主窗口（浅色）
        ├── self-check-dark.png     # 主窗口（深色）
        ├── self-check-folder.png   # 文件夹窗口
        ├── self-check-edit-app.png # 应用修改弹窗
        └── self-check-edit-folder.png # 文件夹修改弹窗
```

---

## 二、环境启动方式（不污染系统）

工作区遵循 `AGENTS.md`：**不写系统环境变量、不写注册表、不安装全局程序**。

### 2.1 便携版 .NET SDK

已安装在 `.envs/dotnetenvs/sdk-8.x/`（8.0.427，由官方 `dotnet-install.ps1 -NoPath` 解压安装）。
若需在新机器重建：

```powershell
$envDir = '.envs\dotnetenvs'
New-Item -ItemType Directory -Force -Path $envDir | Out-Null
Invoke-WebRequest -Uri 'https://dot.net/v1/dotnet-install.ps1' -OutFile "$envDir\dotnet-install.ps1" -UseBasicParsing
Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass -Force
& "$envDir\dotnet-install.ps1" -Channel 8.0 -InstallDir "$envDir\sdk-8.x" -NoPath
```

### 2.2 当前会话临时启用（关闭终端即失效）

```powershell
$sdk = (Resolve-Path '.envs\dotnetenvs\sdk-8.x').Path
$env:DOTNET_ROOT = $sdk
$env:PATH = "$sdk;$env:PATH"
```

### 2.3 运行已发布的程序

`result/publish/Blur.exe` 是**单文件自包含**程序，双击即可运行，不需要上述 SDK。
首次运行会在 exe 同目录自动创建 `data\config.json`。

> 说明：本工作区的受限终端（低完整性令牌）无法在 `projs/`、`.envs/` 内创建文件，
> 因此 `dotnet build / run / publish` 需要以不受限（中等完整性）方式执行。
> 最终产物与源码均位于工作区内，没有任何系统级写入。

---

## 三、测试执行结果（全绿）

执行命令：

```powershell
pwsh -File projs\Blur\tests\run-tests.ps1
```

结果：**通过 46 项，失败 0 项；退出码 0**。

| 分组 | 覆盖内容 | 用例数 |
|---|---|---|
| SlotLayoutHelper | 列数计算（正常/下限/上限/非法输入）、行列换算 | 6 |
| PageHelper | 空槽查找、满页判定、页数统计、当前页之后插页、页压缩、当前页修正、槽位冲突 | 9 |
| FolderHelper | 展平顺序（外层先/内层后/槽位升序）、100 上限、查找/移除、自嵌套防护、顶层释放、子文件夹释放、空文件夹、120 个溢出 2 页、释放后页压缩 | 10 |
| ConfigService | 保存/加载往返一致（含中文原样、UTF-8 无 BOM、无残留 .tmp）、备份生成、损坏恢复、缺失文件默认值、非法参数修正、样本配置比对 | 6 |
| IconService | 从 exe 提取图标、占位图标、自定义 PNG 图标、缓存命中、文件夹图标 | 5 |
| 集成（MainViewModel） | 添加→重启恢复、页满在当前页之后插页、移除后页压缩、重命名（path 不变/空名拒绝）、拖拽交换与移入文件夹、满 100 拖入被拒、移除文件夹递归、删除无卸载程序、同名并存 id 唯一、翻页状态持久化、拖到翻页区移动到相邻页 | 10 |

关键断言示例（与 PRD 第 9 章要求一一对应）：

- **页满插页**：当前页为 0 且已满 → 新页插入到第 1 页（**不是**末尾），原第 1 页项后移到第 2 页。
- **页压缩**：移空某页后该页消失，后续页前移，`current_page` 同步修正。
- **子文件夹"移除文件夹"**：基准页取**主界面当前页**，应用释放到主界面新页，**不进入父文件夹**。
- **空文件夹"移除文件夹"**：不插页，直接移除壳。
- **溢出**：120 个应用 → 2 页（100 + 20），顺序为外层先、内层后。
- **满 100 拖入**：返回"文件夹已有 100 个应用，无法放入更多"，数据不变。
- **重命名**：`name` 变化、`path` 不变、空名被拒绝。

测试临时产物统一写在 `test_data/tmp/`，每次运行前自动清理。

---

## 四、界面验证（离屏渲染截图）

程序内置诊断参数 `--self-check <输出图片路径>`：把主窗口、文件夹窗口、两个修改弹窗、深色主题界面
依次离屏渲染为 PNG 并写出日志（`<图片>.log.txt`），用于无人值守环境验证界面。

```powershell
.\result\publish\Blur.exe --self-check .\result\screenshots\self-check.png
```

| 截图 | 场景 | 可见要点 |
|---|---|---|
| [self-check.png](screenshots/self-check.png) | 主窗口（浅色） | 顶部 `输入框/选择/添加`、凹陷网格区、翻页控件 `1 / 1`、底部 `修改/去除/删除` 禁用态、按 96px 最小单元排出的 12 列网格、滚动条 |
| [self-check-dark.png](screenshots/self-check-dark.png) | 主窗口（深色） | 跟随系统深色模式整套换色（分隔线 #444444） |
| [self-check-folder.png](screenshots/self-check-folder.png) | 文件夹窗口 | 无顶部/底部栏、无翻页控件、只有垂直滚动；3×3 缩略图与子文件夹通用图标 |
| [self-check-edit-app.png](screenshots/self-check-edit-app.png) | 应用修改弹窗 | 顶部三个标签 `程序 / 图标 / 删除`，路径只读、`选择` 按钮、`确定/取消` |
| [self-check-edit-folder.png](screenshots/self-check-edit-folder.png) | 文件夹修改弹窗 | 与前者同款布局，仅 `名称` 一个标签 |

截图中的示例项（app 图标、cmd 图标、含子文件夹的 3×3 预览、空文件夹、路径缺失的斜体灰显 + 首字母占位图标，
以及带橙色边框的文件夹视觉）同时验证了图标提取、占位图标、文件夹缩略图与路径缺失提示。

另做过一次**真实启动冒烟测试**：清空 `data/` 后启动 `Blur.exe`，6 秒后进程存活、窗口标题为
`Blur 应用管理器`，并自动生成 `data\config.json`（315 字节）。

---

## 五、使用方法与参数说明

### 5.1 运行

```powershell
# 直接用发布产物
.\result\publish\Blur.exe

# 或从源码运行（需先按 2.2 临时启用 SDK）
dotnet run --project projs\Blur\src\Blur.csproj
```

命令行参数：

| 参数 | 说明 |
|---|---|
| 无参数 | 正常启动图形界面 |
| `--self-check <图片路径>` | 诊断模式：离屏渲染 5 个界面到 PNG，并在同目录写出 `<图片路径>.log.txt` 后退出（0=成功，1=失败） |

### 5.2 数据文件

- 位置：`<exe 所在目录>/data/`
- `config.json`：全部状态（首次运行自动生成）
- `backups/config-<时间戳>.json`：每次写盘前自动备份旧文件，保留最近 20 份
- 损坏处理：无法解析时改名为 `config.broken-<时间戳>.json`，重建空配置并 Toast 提示

字段含义见 `PRD.md` 第 3 章；配置文件为 **UTF-8（无 BOM）**、缩进 2 空格、中文原样保存（不转义为 `\uXXXX`）。

### 5.3 主要操作

| 操作 | 入口 |
|---|---|
| 添加应用 | 顶部 `选择` → 回填名称 → `添加`；或右键空白处 `新建 > 添加`（选完立即添加） |
| 启动应用 | 双击图标；或右键 `打开` |
| 打开文件夹 | 双击文件夹；或右键 `打开`（每次打开一个新的独立窗口） |
| 重命名 | 顶部输入框（选中后编辑、回车/失焦保存）；右键 `重命名` 内联编辑；文件夹也可用 `修改` 弹窗 |
| 修改 | 底部 `修改` 或右键 `修改`：应用 → 程序/图标/删除；文件夹 → 名称 |
| 移除（记录） | 底部 `去除` 或右键 `移除`：只删记录，不动磁盘文件 |
| 删除（含卸载） | 底部 `删除` 或右键 `删除`：二次确认 → 执行卸载程序（若有）→ 移除记录 |
| 移除文件夹 | 右键 `移除文件夹`：释放内部应用到主界面新页；空文件夹直接移除 |
| 翻页 | 中部底部 `上一页 / 下一页`；拖拽悬停翻页按钮 500ms 可把项移到相邻页 |
| 拖拽 | 拖到空槽=移动；拖到应用=交换；拖到文件夹=移入（满 100 时 Toast 拒绝） |

### 5.4 构建与发布

```powershell
# 构建
dotnet build projs\Blur\src\Blur.csproj -c Release

# 单文件自包含发布（产物仅 Blur.exe）
dotnet publish projs\Blur\src\Blur.csproj -c Release -r win-x64 --self-contained `
  -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true `
  -o projs\Blur\result\publish\
```

---

## 六、手工测试清单（对应 PRD 9.3）

状态说明：
**✅ 已验证** = 已通过自动化测试或离屏截图确认；
**⏳ 待人工点击** = 属于纯鼠标/键盘交互，需要人工在真实桌面上确认一次（代码已实现）。

| 项 | 状态 | 依据 |
|---|---|---|
| 三区比例 1:7:2、灰线、凹陷效果 | ✅ 已验证 | 截图可见 1:7:2 与左上深/右下浅的凹陷边框 |
| 顶部 placeholder、选择过滤器、添加按钮禁用态 | ✅ 已验证 | 截图显示 `请输入名字...` 与置灰的 `添加`；过滤器代码为 PRD 指定串 |
| 翻页按钮状态（1 页全禁用） | ✅ 已验证 | 截图 `1 / 1`，两个按钮均置灰 |
| 滚动与翻页同时存在 | ✅ 已验证 | 截图右侧出现垂直滚动条（100 槽位 12 列 = 9 行超出视口） |
| 文件夹 3×3 缩略图（子文件夹显示通用文件夹图标） | ✅ 已验证 | 截图 `开发工具` 槽位 |
| 打开文件夹为独立窗口，无顶/底栏、无翻页、只有滚动 | ✅ 已验证 | 文件夹窗口截图 |
| 双击打开 / 右键"打开" 两条路径 | ⏳ 待人工点击 | 两者都调用同一 `Activate` 方法 |
| 嵌套文件夹再开窗口、独立关闭 | ⏳ 待人工点击 | `FolderViewModel` 每层新建窗口，无级联关闭 |
| 右键应用 5 项：打开、修改、重命名、移除、删除 | ⏳ 待人工点击 | 菜单在 `ShowSlotMenu` 中按 `IsFolder` 动态生成 |
| 右键文件夹 6 项（多"移除文件夹"） | ⏳ 待人工点击 | 同上 |
| 右键空白处"新建 >"悬停展开 | ⏳ 待人工点击 | 使用 `MenuItem` 子项，由 WPF 原生悬停展开 |
| "移除" 文件夹 vs "移除文件夹" 差异 | ✅ 已验证 | FolderHelper 用例 + 集成用例 |
| 子文件夹"移除文件夹"释放到主界面新页 | ✅ 已验证 | `FolderHelper 子文件夹释放` 用例 |
| 空文件夹"移除文件夹"直接移除不插页 | ✅ 已验证 | `FolderHelper 空文件夹释放` 用例 |
| 文件夹满 100 拖入被拒 | ✅ 已验证 | 集成用例断言返回"无法放入更多" |
| 重命名内联编辑：回车/Esc/失焦/空名回退 | ⏳ 待人工点击 | 三个事件处理器已实现；空名拒绝由 `TryRename` 用例覆盖 |
| 重命名后顶部输入框、网格、文件夹窗口标题同步 | ⏳ 待人工点击 | 通过 `AppEvents.ConfigChanged` 广播刷新 |
| 文件夹修改弹窗菜单栏"名称" Tab | ✅ 已验证 | 文件夹弹窗截图 |
| 应用修改弹窗三 Tab（程序/图标/删除） | ✅ 已验证 | 应用弹窗截图 |
| 移除后不重排 | ✅ 已验证 | `RemoveItems` 只删除记录，未改动其它项槽位 |
| 删除时执行卸载程序（`dummy_uninstaller.bat`） | ⏳ 待人工点击 | `LaunchService.RunUninstaller` 已实现，样本脚本已就位 |
| 窗口尺寸保存与恢复 | ⏳ 待人工点击 | 关闭时写入 `window.*`，启动时按 `MinWidth = 屏幕宽/2` 恢复 |
| DPI 缩放 100% / 150% / 200% | ⏳ 待人工点击 | 清单声明 PerMonitorV2；WPF 布局使用设备无关单位 |

为什么交互类保留为"待人工点击"：这类行为依赖真实鼠标拖拽/右键/焦点变化，
自动化脚本无法可靠替代；对应逻辑已由单元/集成测试覆盖，只差一次人工走查。

---

## 七、与 PRD 的差异与实现决策

| # | PRD 描述 | 实际实现 | 原因 |
|---|---|---|---|
| 1 | 4.4.3「拖到其他应用/文件夹上 → 交换位置」与「拖到文件夹上 → 移入文件夹」；7.7「拖到已占用槽位 → 交换位置」 | 拖到**应用**=交换；拖到**文件夹**=移入（满 100 时 Toast 拒绝） | 两句冲突时取更具体的 4.4.3 语义，与 Windows 桌面行为一致 |
| 2 | 4.6「程序页的选择按钮作用与主界面一致」与「path 创建后不可修改」 | 按钮可点，选中文件后提示"程序路径创建后不可修改" | 两句冲突时保留 11.1#10 的硬约束 `path 不可修改` |
| 3 | 4.3 placeholder 用 `VisualBrush` 叠加 | 用叠加 `TextBlock` + `DataTrigger`（视觉等价） | 实现更简单、可访问性更好，无功能差异 |
| 4 | 页压缩触发条件为"移除操作导致某页为 0" | 同样覆盖"把该页最后一项移入文件夹/移到其它页"导致页为 0 的情况 | 保证不出现空页，与 5.5.3 目的一致 |
| 5 | —— | 新增 `--self-check` 诊断参数 | 用于无人值守环境验证界面渲染，不影响正常使用 |
| 6 | —— | 文件夹图标、占位图标为程序内自绘几何图形 | 项目不引入第三方图标资源，保持单文件与离线可用 |

## 八、扩展点（TODO）

已按 `AGENTS.md` 要求使用 `《TODO:......》` 格式标记，全部 11 项均在代码中落到对应位置：

| ID | 位置 | 内容 |
|---|---|---|
| T1 | `MainViewModel`/`BoardViewModel` 移除逻辑 | `《TODO:删除应用后自动重排（待提供用户配置项开关）》`（见 PRD 5.7） |
| T2 | `FolderViewModel` | `《TODO:嵌套深度限制与迁移工具》` |
| T3 | `SlotBoard` 拖拽 | `《TODO:更精细的移出文件夹交互》` |
| T4 | `SlotLayoutHelper` / `SlotBoard` | `《TODO:极端窄窗口下的槽位可见性提示》` |
| T5 | `IconService` | `《TODO:SVG 图标支持》` |
| T6 | `ThemeService` | `《TODO:高对比度主题适配》` |
| T7 | `ConfigService` 备份清理 | `《TODO:备份保留份数可配置化》` |
| T8 | `SlotBoard` 拖拽 / `FolderViewModel` | `《TODO:拖拽跨窗口移动》` |
| T9 | `MainWindow` 底栏 | `《TODO:主界面底栏按钮文案与右键菜单对齐》` |
| T10 | `EditAppDialog` | `《TODO:修改弹窗加入名称 Tab》` |
| T11 | `EditFolderDialog` | `《TODO:文件夹图标自定义 Tab》` |

> 说明：上表列的是 PRD 第 8 章定义的扩展点；为避免在需求已明确的功能上留下空桩，
> 这些 TODO 只标注"未来可能增加的扩展能力"，当前 PRD 要求的功能均已实现。

---

## 九、验收结论

| 验收项（PRD 第 10 章） | 结果 |
|---|---|
| 单元测试与集成测试全部通过，`tests/` 下有可执行脚本 | ✅ 46/46 通过，`tests/run-tests.ps1` |
| 手工测试清单 | ⚠️ 纯交互项待人工走查，其余已验证（见第六章） |
| `result/README.md` 含目录树、环境启动、测试结果、使用方法 | ✅ 本文档 |
| 发布产物 `result/publish/Blur.exe` 单文件可独立运行 | ✅ 146,299,341 字节，冒烟测试通过 |
| 无 Linux 命令残留 | ✅ 全部使用 PowerShell 原生命令 |
| 无 `setx` / 注册表写入 / 系统 PATH 修改 | ✅ 仅临时 `$env:`；主题读取为 `Registry.CurrentUser.OpenSubKey(..., false)` 只读 |

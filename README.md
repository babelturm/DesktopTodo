# DesktopTodo · 桌面待办

<img src="assets/icon.png" width="64" alt="DesktopTodo 图标">

DesktopTodo 是一个贴在 Windows 桌面层的独立待办小组件。可以用多个窗口同时查看不同清单，打开其他程序时，清单留在桌面上。

**当前版本 v2.2.5 · Windows 10 / 11 · MIT License**

[下载 v2.2.5](https://github.com/babelturm/DesktopTodo/releases/tag/v2.2.5) · [使用说明](docs/usage.zh-CN.md) · [版本更新](docs/release-v2.2.5.md)

## 功能

- **多窗口清单**。每个列表可在独立窗口显示，各窗口共享任务数据，也可以单独固定位置和大小。
- **任务排列与分类**。长按卡片拖动排序，右键可移到其他列表。已完成任务可以折叠。
- **任务详情**。添加步骤、备注、星标、提醒和截止日期。也可以直接在清单里展开步骤并勾选。
- **Windows 通知**。支持指定日期时间和倒计时。日期通过月历选择，时间可以用滚轮调整。提醒需要程序留在托盘运行。
- **本地保存**。无需账号，支持开机启动和备份。任务数据由 DesktopTodo 自己管理。

## 使用

在 Release 页面下载 `DesktopTodo-v2.2.5.zip`，解压后运行 `DesktopTodo.exe`。首次打开可在底部输入任务，按 Enter 添加。

升级前，从旧版托盘菜单选择“退出软件”。v2.2.x 共用 `%APPDATA%\DesktopTodo\Shared` 下的数据。从 v2.0.5 升级时，新版使用共享数据目录，旧任务文件仍留在原目录，需要备份后手动迁移。详见 [升级说明](docs/usage.zh-CN.md#升级)。

## 界面

<img src="assets/task-reordering.png" width="320" alt="拖动任务时其余卡片淡化">
<img src="assets/task-details-v2.2.5.png" width="320" alt="任务详情中的步骤、列表、提醒、截止日期和备注">

## 构建

在 Windows PowerShell 中运行以下命令，程序会输出到项目根目录。

```powershell
.\source\build.ps1
```

构建使用 Windows 的 .NET Framework C# 编译器及系统 WinRT 元数据。程序未数字签名。[检查记录](docs/verification-v2.2.5.txt)

## 许可

[MIT](LICENSE)。DesktopTodo 是个人独立作品，与 Microsoft 无隶属关系。

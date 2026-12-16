<p align="center">
  <img src="docs/images/cover.png" alt="刻度 · CodexMeter。在 Windows 任务栏显示 Codex 周额度、5 小时额度和重置时间，配有四款人物立绘。" width="100%">
</p>

<h1 align="center">刻度 · CodexMeter</h1>

<p align="center">
  <strong>看一眼任务栏，就知道 Codex 还剩多少额度、何时重置。</strong><br>
  Windows x64　·　单文件免安装　·　17 款主题　·　MIT 开源代码
</p>

<p align="center">
  <a href="https://github.com/guyu2166/CodexMeter/releases/download/v2.1.3/CodexMeter-v2.1.3-win-x64.exe"><strong>下载 v2.1.3 免安装 EXE</strong></a>　·　
  <a href="https://github.com/guyu2166/CodexMeter/releases/tag/v2.1.3">发布说明与校验值</a>　·　
  <a href="SECURITY.md">隐私与安全</a>　·　
  <a href="docs/images/themes-dual.png">双额度预览</a>
</p>

> **无需把密钥交给刻度。** 程序复用本机已登录的 Codex CLI，只查询额度，不读取聊天记录，不保存额度历史，也没有遥测、广告或自动更新。CLI 查询时可能联网。可直接检查 [查询代码](source/Quota.cs) 与 [本地存储说明](SECURITY.md)。

## 30 秒开始使用

1. 在 Windows x64 电脑上安装并登录 Codex 桌面版，确认本机有随附的 CLI。
2. 把 [CodexMeter-v2.1.3-win-x64.exe](https://github.com/guyu2166/CodexMeter/releases/download/v2.1.3/CodexMeter-v2.1.3-win-x64.exe) 放入自己的可写文件夹，双击运行。无需管理员权限。首次调整设置时会在同一目录写入 `appearance.ini`。
3. **右键额度**，选择「任务栏位置」和「主题预览与选择」。**左键额度**可请求刷新。正常情况下约每 5 分钟刷新一次。

在 Windows 10 x64 水平主任务栏上实测。遇到布局不兼容、可用宽度不足或暂时无法识别任务按钮时，程序会退回通知区。其他 Windows 版本的嵌入效果尚未充分验证。

## 左右都能跟随

| 右键 → 任务栏位置 | 适用场景 |
| --- | --- |
| **紧贴通知区左侧** | 默认方式。右侧托盘图标增加或关闭时，刻度跟随通知区移动。 |
| **跟随最后一个应用图标** | 打开或关闭应用窗口时，刻度跟着最后一个任务按钮移动。 |

v2.1.3 将窗口定位与额度查询分开处理。两个位置共用空间检查，保留与图标之间的间隔，无需等待下一次额度刷新。

## 读懂额度

- **周余与 5h 余** 代表当前窗口的剩余比例。仅显示服务实际返回的有效窗口。只有一个窗口时只显示一项，同时有两项时上行为周额度、下行为 5h 额度。
- **重置时间** 使用本机时区。`5d后重置` 表示还有 5 个完整日，不满 1 天改为小时，不满 1 小时改为分钟。右键可以看精确到秒的日期时间。
- **进度图形** 可选圆环、横条、两者兼用或隐藏。圆环对应第一行，两段横条从左至右分别对应第一行和第二行。横条有三档粗细，支持自定义颜色。
- 查询失败会标记旧值并自动重试。到达重置时间后会等待新读数，不预填 100%。

## 十款人物立绘，七款界面主题

主题窗口按 **T** 切换透明背景，按 **D** 切换动态光效。悬停可预览，单击卡片保存，按 **Esc** 放弃更改。透明模式不绘制固定色块和渐变。人物是静态半身立绘，独立背景光效默认关闭，开启后约每秒 8 帧。

<picture>
  <source media="(prefers-color-scheme: light)" srcset="docs/images/themes-light.png">
  <img src="docs/images/themes.png" alt="十款动漫人物主题，以及经典青绿、两款液态玻璃、机甲、科技、水墨、极光等主题，含背景开关" width="100%">
</picture>

所有图片使用演示数据。查看 [深色预览](docs/images/themes.png) · [浅色预览](docs/images/themes-light.png) · [周与 5h 双额度预览](docs/images/themes-dual.png)。

## 下载校验与源码构建

发布文件约 4.18 MiB，未做商业代码签名。下载后可在文件所在目录运行以下 PowerShell 命令，将结果与 [SHA256SUMS.txt](https://github.com/guyu2166/CodexMeter/releases/download/v2.1.3/SHA256SUMS.txt) 比对。

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath .\CodexMeter-v2.1.3-win-x64.exe
```

<details>
<summary>从源码编译和运行离线测试</summary>

请在带有 Windows .NET Framework 4.x 64 位编译器的机器上，从仓库根目录运行。脚本使用系统提供的 C# 编译器、Windows Forms、GDI+ 和辅助功能接口，不依赖第三方 NuGet 包。

```powershell
.\source\build.ps1
.\tests\test.ps1
```

产物为根目录下的 `CodexMeter.exe`。测试使用模拟额度，覆盖时间窗口解析、倒计时、图标增减、位置边界、主题、透明度和动效。测试图输出到 `work`。重新编译得到的文件哈希可能与 Release 不同。

</details>

<details>
<summary>常见问题、退出和升级</summary>

- **未找到 CLI 或签名未通过**　检查 Codex 桌面版及登录状态。不同安装渠道或签名变化可能影响识别，程序不会改用 PATH 中的任意同名文件。
- **任务栏上没有看到读数**　先到通知区查看。检查主任务栏是否为水平布局、是否有足够空位。若应用图标变化后希望读数跟着移动，请选「跟随最后一个应用图标」。
- **重复启动和升级**　同一会话只运行一个实例。先右键退出旧版，再替换 EXE，保留已有的 `appearance.ini`。如已启用登录启动且打算移动或改名，请先在原副本关闭登录启动，再在新副本开启。
- **停用**　取消登录启动并右键选择「退出刻度」。没有需要单独卸载的驱动或系统服务。

</details>

## 开源与素材

源代码采用 [MIT 许可](LICENSE)。人物立绘为 AI 辅助生成的非官方同人插画，角色、商标及相关图像不纳入代码的 MIT 授权。详情见 [素材说明](ARTWORK.md)。

这是独立社区项目，与 OpenAI 或各作品权利方没有隶属或背书关系。反馈问题前，请先阅读 [隐私与安全](SECURITY.md)，不要上传个人配置或含账户数据的截图。

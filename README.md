<p align="center">
  <img src="docs/banner.svg" width="100%" alt="时迹 · Windows Logger — 在桌面上回看每一次应用切换">
</p>

<p align="center">
  <a href="https://github.com/tob124/win-logger/releases/download/v0.1.0/win-logger.exe"><strong>下载 Windows x64 版 ↓</strong></a>
  &nbsp; · &nbsp; <a href="https://github.com/tob124/win-logger/releases/tag/v0.1.0">v0.1.0 预览版</a>
  &nbsp; · &nbsp; <a href="https://github.com/tob124/win-logger/issues">反馈问题</a>
</p>

<p align="center">免安装 &nbsp; · &nbsp; 托盘常驻 &nbsp; · &nbsp; 记录仅保存在本机</p>

## 刚才那一小时，时间花在哪了？

时迹自动记录当前在前台的应用。**横着看**，色块越长，连续使用的时间越久。**竖着看**，同一列对应同一时刻，能看出你从哪个应用切到了哪里。

[![时迹的完整时间线。上方色带展示切换顺序，下方按累计时长排列各个应用。](preview.png)](preview.png)

上图中，15:03 到 15:12 在用 VS Code，接着用了两分钟 Edge 和一分钟微信，15:15 又切回了 VS Code。想看清更短的切换，可以**拖选色带放大**，再点应用名筛选明细。

## 平时只留一个桌面挂件

<p align="center">
  <img src="widget.png" width="416" alt="桌面挂件显示最近一小时的活动色带、应用数量和使用时间最长的三个应用">
</p>

下载单个 [win-logger.exe](https://github.com/tob124/win-logger/releases/download/v0.1.0/win-logger.exe)，放在固定目录后双击。首次启动就会开始记录，挂件默认出现在桌面右下角。当前预览版未签名。

| 想做什么 | 怎么操作 |
| --- | --- |
| 移动或隐藏挂件 | 拖动挂件顶部，或在右上角的 **⋯** 菜单取消勾选「显示桌面挂件」 |
| 查看完整时间线 | 点击挂件色带或托盘图标，选择最近 15 分钟、1 小时、4 小时或全天 |
| 回看某一天 | 点击日期打开日历，选择有记录的日期 |
| 让它随登录启动 | 右键托盘图标，勾选「登录时自动启动」 |
| 暂停或结束记录 | 托盘菜单选择「暂停记录」或「退出时迹」。关闭详情窗口后仍会继续记录 |

> 页面配图均为模拟数据。时间线中的空白代表没有记录，不能据此判断人是否离开了电脑。

## 记录范围与隐私

时迹只保存**进程名和起止时间**，不保存窗口标题、网址、键盘输入或屏幕截图。记录从首次运行开始，无法补回之前的历史。

- **采样精度**　约每 750 毫秒检查一次前台应用，很快的切换可能漏记。
- **空闲判断**　连续 5 分钟没有键鼠操作后暂停计时，看视频或听会时可能少计。
- **本地存储**　每天一个明文文件，位于 `%LOCALAPPDATA%\ShijiTimeline\YYYY-MM-DD.tsv`。记录不会自动清理，反馈问题时请勿附上私人日志。

<details>
<summary><strong>如何移除程序或清理数据？</strong></summary>

先在托盘菜单取消登录自启，选择「退出时迹」，再删除程序。历史数据会保留。需要清理时，在资源管理器地址栏输入 `%LOCALAPPDATA%\ShijiTimeline`，按日期删除不再需要的 TSV 文件。`widget.ini` 保存挂件设置。

</details>

<details>
<summary><strong>如何从源码构建？</strong></summary>

使用 Windows x64、.NET Framework 4.8 和 PowerShell。若同一目录的程序正在运行，请先从托盘退出。在项目根目录执行以下命令。

```powershell
.\build.ps1
.\时迹.exe
```

脚本调用系统 C# 编译器生成多尺寸图标和独立的 Windows 程序，无需下载第三方包。桌面层定位和启动快捷方式代码沿用 [桌面日程表](https://github.com/tob124/desktop-schedule-tool) 的实现。

</details>

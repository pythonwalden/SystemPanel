<p align="center">
  <img src="docs/header.svg" width="100%" alt="SystemPanel · Windows 桌面监控条与联想拯救者风扇控制，图中为示例读数">
</p>

<p align="center">
  <a href="https://github.com/pythonwalden/SystemPanel/archive/refs/heads/main.zip"><strong>下载源码</strong></a>　 · 　
  <a href="#快速开始">快速开始</a>　 · 　
  <a href="#风扇控制">风扇控制</a>　 · 　
  <a href="https://github.com/pythonwalden/SystemPanel/issues">反馈问题</a>
</p>

**SystemPanel** 是常驻 Windows 桌面的硬件监控条。它在主屏顶部显示 CPU、内存和 GPU 占用率以及 CPU 温度，鼠标点击可穿透到桌面，普通应用窗口可以覆盖它。

硬件采样和风扇控制分别实现。程序先检测联想 GameZone WMI 接口，仅在兼容机型上启用拯救者风扇控制。具体实现见 [Services.cs](SystemPanel/Services.cs)。

<details>
<summary>查看程序原始预览与读数说明</summary>

![程序实际渲染的透明监控条](SystemPanel/preview.png)

每 2 秒刷新一次。读不到的数值显示为 `--`。

| 指标 | 数据来源 |
| :--- | :--- |
| CPU | 处理器总占用率 |
| RAM | 已用物理内存占比 |
| GPU | 显卡核心占用率，多显卡时优先读取 NVIDIA |
| 温度 | CPU 封装温度（CPU Package） |

</details>

## 快速开始

适用于 **Windows 10 1607 及以上版本或 Windows 11**，需要 x64 和 .NET Framework 4.8。

[下载源码 ZIP](https://github.com/pythonwalden/SystemPanel/archive/refs/heads/main.zip) 并解压，在包含 `README.md` 的仓库根目录打开 PowerShell，依次执行以下两行命令。

~~~powershell
.\SystemPanel\build.ps1
.\SystemPanel\SystemPanel.exe
~~~

首次构建会联网下载并校验 NuGet CLI，自动恢复依赖。启动后，右键任务栏通知区域的**三色柱形图标**即可控制风扇或退出程序。

> [!TIP]
> 想把程序移到其他目录？请将 `SystemPanel.exe` 和同目录的 DLL 一起移动，再设置登录自启。

## 风扇控制

启动程序时会保留当前风扇设置。右键托盘图标可以选择以下操作。

| 菜单项 | 执行效果 |
| :--- | :--- |
| **强制散热（性能模式）** | 切换到性能模式并开启强制散热 |
| **恢复默认散热** | 关闭强制散热并切回默认档 |
| **退出监控** | 如果本次运行中开启了强制散热，退出时恢复默认档 |

> [!IMPORTANT]
> 风扇控制依赖联想 `LENOVO_GAMEZONE_DATA` 接口，支持情况取决于机型和固件。恢复默认档不会还原此前的自定义模式。部分温度传感器和风扇控制需要管理员权限。

## 自启与调试

<details>
<summary><strong>设置或取消登录自启</strong></summary>

在 `SystemPanel.exe` 所在目录打开 PowerShell，按需选择一条命令。

**开启自启**会注册计划任务 `SystemPanelOverlay`，在当前用户登录 8 秒后启动程序。

~~~powershell
.\SystemPanel.exe --enable-autostart
~~~

**取消自启**会删除该计划任务。

~~~powershell
.\SystemPanel.exe --disable-autostart
~~~

</details>

<details>
<summary><strong>排查读数缺失或监控条位置异常</strong></summary>

先从托盘退出正在运行的程序，在仓库根目录构建并启动诊断版。

~~~powershell
.\SystemPanel\build.ps1 -Diagnostics
.\SystemPanel\SystemPanel.exe
~~~

在程序目录查看 `sample.txt` 中的前三次采样、窗口位置和桌面挂载状态，以及 `sample.png` 中的渲染预览。调试完成后，退出程序并按上方的快速开始步骤重新构建普通版。

</details>

---

<p align="center">
  <a href="https://github.com/pythonwalden">pythonwalden</a>　 · 　C# / WPF　 · 　
  <a href="https://github.com/LibreHardwareMonitor/LibreHardwareMonitor">LibreHardwareMonitor 0.9.6</a>　 · 　
  <a href="LICENSE">MIT License</a>
</p>

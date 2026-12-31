<p align="center">
  <img src="docs/media/icon.png" width="112" alt="CCursor">
</p>

<h1 align="center">CCursor</h1>

<p align="center">
  <b>鼠标点在哪，光圈中心就在哪。</b><br>
  给 Windows 原生指针加一个彩色光圈。
</p>

<p align="center">
  <a href="README.md">English</a> ·
  <a href="https://github.com/XinCiYR/CCursor/releases/latest/download/CCursor.exe">下载 Windows 版</a> ·
  <a href="#开始使用">开始使用</a> ·
  <a href="LICENSE">MIT 许可</a>
</p>

<p align="center">
  <a href="https://github.com/XinCiYR/CCursor/releases/download/v1.10.0/CCursor-clean.mp4"><img src="docs/media/full-demo.webp" width="704" alt="从托盘开启光圈、调整外观，再用鼠标选取网页文字和复制代码"></a>
</p>
<p align="center"><a href="https://github.com/XinCiYR/CCursor/releases/download/v1.10.0/CCursor-clean.mp4">下载演示 · 40 秒 · 1080p MP4</a></p>

共享屏幕时，观众很容易跟丢鼠标。CCursor 把光圈中心对准箭头尖端。拖选文字时，箭头变成竖线，移到链接上又变成手形，光圈始终对准实际点击位置。

光圈直接绘制在 Windows 指针图像里，支持 15 种静态指针和 2 种动画指针。一个文件即可运行，无需管理员权限、网络连接或鼠标钩子。

## 开始使用

1. 下载适用于 **Windows 11 x64** 的 [CCursor.exe](https://github.com/XinCiYR/CCursor/releases/latest/download/CCursor.exe)，放在固定位置。程序未签名。
2. 双击运行，在任务栏通知区域找到浅黄色圆环。图标可能收在“显示隐藏的图标”里。
3. 左键点击圆环，打开光圈开关。右键点击圆环即可调整外观。

首次手动运行会将程序加入当前用户的登录启动项。下次登录时只显示托盘图标，光圈开关保持原来的状态。可在 Windows「设置 → 应用 → 启动」中关闭自启动。程序跟随 Windows 显示语言，中文系统使用简体中文，其他系统使用英文。

## 托盘操作

| 操作 | 效果 |
| --- | --- |
| 左键点击 | 打开光圈开关。关闭光圈即可恢复首次启用前的指针。 |
| 右键点击 | 调整大小、透明度和颜色，也可查看版本、隐私说明及许可证。 |
| 拖动滑块 | 实时预览，松开后保存。光圈关闭时也能预设。 |
| 点击滑块左侧的图标 | 单独恢复该项默认值，依次为 82 px、68% 透明度和 `#FFF500`。 |
| 中键点击 | 退出托盘程序，保留当前系统指针。 |

按 Tab 切换控件，方向键调整滑块，空格键操作开关，Esc 关闭面板。运行 `CCursor.exe --toggle` 可切换一次光圈并退出。

## 恢复与卸载

**卸载前先关闭光圈，确认原指针已经恢复。** 直接退出程序或删除 EXE 会保留当前系统指针。

若程序无法启动，在资源管理器中打开 `%LOCALAPPDATA%\CCursor\Native`，运行其中的 `一键恢复原指针.exe` 或 `Restore Cursors.exe`。恢复前请保留 `Original.dat`、`Original.copy` 和原指针文件。

移动或删除程序前，在 EXE 所在文件夹打开 PowerShell，运行 `.\CCursor.exe --remove-startup` 移除该路径的启动项，然后退出托盘程序。

## 工作原理

首次启用时，CCursor 在本机备份原指针方案。生成的文件通过校验后，程序才会更新当前用户的 `HKCU\Control Panel\Cursors`。指针图像、偏好和备份只保存在 `%LOCALAPPDATA%\CCursor`。程序不记录鼠标轨迹、不截屏、不上传数据。

登录时只有托盘进程常驻。打开面板时，任务管理器中可能短暂出现两个 CCursor 进程。关闭所有面板和说明窗口并保存设置后，界面进程空闲 3 秒就会自动退出。

部分自定义指针主题可能不兼容。自行绘制指针的应用或游戏可能不会显示光圈。

## 从源码构建

在 Windows 11 x64 上退出正在运行的 CCursor，在项目根目录打开 PowerShell，运行以下命令。

```powershell
.\build.ps1
```

脚本使用系统自带的 .NET Framework 4.x C# 编译器，生成 `dist\CCursor.exe`，其中已嵌入图标、恢复工具和许可证。托盘程序以 32 位进程运行，独立恢复工具为 64 位。无需下载依赖或提供系统指针文件。

## 许可

源码和自绘托盘图标使用 [MIT 许可证](LICENSE)。Windows 和第三方指针素材归各自权利人所有，仓库不包含这些指针文件。

视频为交互动效演示，其中的资源用量格仅作示意，不代表实测数据。[音效来源](docs/media/FREESOUND-CREDITS.md)。

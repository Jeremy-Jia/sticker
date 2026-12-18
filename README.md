# 桌面便签 · DeskNotes

Windows 便携桌面便签。每张便签使用一个独立窗口，可全局置顶、拖拽缩放、换色和调字号。

[下载最新版 DeskNotes.exe](https://github.com/Jeremy-Jia/sticker/releases/latest/download/DeskNotes.exe) · [查看发布记录](https://github.com/Jeremy-Jia/sticker/releases)

## 使用

- 双击 `DeskNotes.exe`。在便签列表点「新建」，勾选要同时显示的便签。点便签右上角的关闭按钮会隐藏这张便签。
- 拖标题栏移动窗口，拖窗口边缘或右下角调整大小。点击图钉可切换当前便签的全局置顶。
- 点击右上角的「…」设置颜色和深浅纸面。点击底栏的「A 16」调字号，也可用 `Ctrl` 加鼠标滚轮调整。
- 底栏可切换 TXT 和 Markdown。Markdown 模式可切换编辑、预览。便签列表的「…」菜单可导入 TXT 或 Markdown 文件。
- 在便签列表点击「导出全部为 MD」或「导出全部为 PDF」。每次导出生成一个文件，包含隐藏的便签。PDF 使用本机的 Microsoft Edge 或 Google Chrome 生成。

内容、颜色、字号、置顶和窗口位置自动保存在 `%LOCALAPPDATA%\DeskNotes\notes.json`。Markdown 预览和 PDF 会以替代文字显示图片。

## 构建

需要 Windows、PowerShell 7 和系统自带的 .NET Framework 4.x WPF 桌面运行库。建议使用 Windows 10 或 Windows 11 上的 .NET Framework 4.8。首次构建从 NuGet 下载锁定版本的编译器与依赖，并通过 SHA-256 校验。

```powershell
git clone https://github.com/Jeremy-Jia/sticker.git
cd sticker
pwsh -NoProfile -File ./build.ps1
```

输出为 `dist/DeskNotes.exe`。`src` 目录包含应用源码，`scripts/packages.psd1` 保存构建依赖版本和校验值，`third-party` 保存随 EXE 分发的依赖许可证。

## 发布新版本

`main` 的提交和 PR 会自动构建。发布时更新 `src/Notes.cs` 中的程序集版本，提交并推送后，为需要发布的提交创建并推送 `v` 开头的版本标签。

```powershell
git tag -a v1.0.1 -m "DeskNotes v1.0.1"
git push origin v1.0.1
```

GitHub Actions 会从标签指向的源码构建 `DeskNotes.exe` 并上传到同名 Release。

# MiBuds Studio · 小米电脑管家耳机弹窗助手

<p align="center">
  <img src="screenshots/MiBudsStudio-v1.2.gif" width="800" alt="搜索 Redmi Buds 3，预览四段动画，修改弹窗名称并应用配置">
</p>

<h3 align="center">
  🎧 旧款耳机不再适配？新款耳机迟迟没有弹窗？
</h3>

<h2 align="center">
  让 MiPCBuds 帮你找回开盖即弹窗的体验！
</h2>

<p align="center">
  <a href="https://github.com/gethub-15/MiPCBuds/releases/latest"><strong>下载最新版</strong></a>　·　<a href="#图文教程">图文教程</a>　·　<a href="https://github.com/gethub-15/MiPCBuds/releases">历史版本</a>　·　<a href="https://github.com/gethub-15/MiPCBuds/issues">反馈问题</a>
</p>

选好耳机，自动下载并预览四段弹窗动画。支持自定义名称和素材。应用后由小米电脑管家弹窗，助手无需常驻。

**适用环境**　Windows x64 · .NET Framework 4.8 · 小米电脑管家 **5.8.1.140**（需自行安装）

> **非官方工具。** 首次写入会备份原件。修改管家组件会使原厂数字签名失效，更新管家前请在「管家与恢复」中备份并恢复原厂。

## v1.3 新增功能

- **摄像头弹窗**　使用伪装版小米电脑管家时，如果启动总提示「请确认摄像头状态」，点击首页紫色的「伪装版摄像头弹窗？」。检测到异常 3 后可一键隐藏或撤销。真正禁用摄像头时的同类提示也会被隐藏。
- **耳机弹窗检测**　首页用不同颜色和图标显示「耳机快连」「互联节能模式」和「电源连接状态」。开盖不弹窗时，请开启耳机快连。使用电池时，可关闭互联节能模式或接通电源。

## 图文教程

双击 `MiBudsStudio-v1.3.exe`，允许管理员权限。开启电脑蓝牙，在「小米电脑管家 → 设置 → 设备互联 → 更多功能」中打开「耳机快连」。

### 1. 搜索耳机

按型号或设备编号搜索，核对配色和地区后选中耳机。已有 `.buds` 文件，可直接点「导入配置」。

<p align="center">
  <img src="screenshots/v1.2-search.png" width="485" alt="搜索红米 Buds 3，区分白色中国版与全地区版">
</p>

<details>
<summary>搜不到型号，或提示「请先开盖识别」？</summary>

确认耳机支持小米快连广播，保持管家运行。点「开盖识别」，名称可以留空。合盖静置 20 秒后开始，继续合盖 9 秒。听到三音提示或看到绿色提示后，开盖 17 秒。助手会按编号查找素材，核对设备后再确认。

<p align="center">
  <img src="screenshots/v1.2-scan.png" width="760" alt="按编号匹配到 Redmi Buds 3 中国版，可保留自定义名称">
</p>

</details>

### 2. 预览和自定义

喜欢原版可直接应用。**点铅笔改名，点卡片换图**。想用同一张图片或动画，勾选「四段共用」。替换后可点卡片右下角恢复。

<p align="center">
  <img src="screenshots/v1.2-preview.png" width="800" alt="左侧修改弹窗名称，右侧预览发现、连接中、已连接和重置动画">
</p>

### 3. 应用并开盖测试

点 **「应用选定耳机配置」**，按提示退出管家。看到绿色提示可继续添加。全部完成后，**重启管家，再进行耳机开盖测试**。

<p align="center">
  <img src="screenshots/v1.2-applied.png" width="800" alt="顶部显示最近应用的名称，在已应用的配置中可以重新载入编辑">
</p>

点「重新载入编辑」可修改已应用的配置。分享单款耳机用 `.buds`，完整备份 `.zip` 仅供本机同版管家恢复。

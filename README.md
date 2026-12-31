<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/images/hero-dark.png">
    <img src="docs/images/hero-light.png" width="100%" alt="PinTask 轻记待办 · 写在桌面上，到点提醒你。周会和发纪要共用一个提醒时间。">
  </picture>
</p>

<p align="center">
  <a href="https://github.com/lsr-zbdx/PinTask/releases/latest/download/PinTask.exe"><strong>下载 PinTask.exe</strong></a>　 ·　
  <a href="docs/guide.md">使用指南</a>　 ·　
  <a href="docs/development.md">参与开发</a>　 ·　
  <a href="docs/README.en.md">English</a>
</p>

<p align="center"><sub>Windows 10 / 11　 ·　 免安装　 ·　 离线可用　 ·　 MIT 开源</sub></p>

待办写进记事本，切几个窗口就被盖住了。我想要一张能一直留在眼前的清单。

我把它做成了 **轻记待办**。没做完的几件事留在屏幕一角，切到哪个窗口都看得见。做完一件，桌面就少一行。过几天想找当时写下的细节，翻开笔记就能接着看。

## 先记一件小事

[下载轻记](https://github.com/lsr-zbdx/PinTask/releases/latest/download/PinTask.exe)，放到一个固定的文件夹，双击打开。把鼠标移到清单上，点「新增」，试着写一句话。

> 明天下午三点开项目周会

按 <kbd>Enter</kbd> 保存。这样写，轻记在本机就能认出时间，不用注册，也不用配 API。明天三点，屏幕右下角会安静地弹出提醒。手头还没忙完，点「10 分钟后」就好。

想现在看看提醒长什么样？打开「设置 → 提醒方式 → 立即测试」。

<details>
<summary>安装、升级和找回浮窗</summary>

- Windows 10（x86 / x64）和 Windows 11（x64）用同一个 EXE，需要 .NET Framework 4.8 或更高的 4.x 版本。程序未签名，[发布页](https://github.com/lsr-zbdx/PinTask/releases/latest)提供 SHA-256 校验值和带离线指南的 ZIP。
- 轻记常驻系统托盘。升级时从托盘退出，替换原位置的 `PinTask.exe` 即可，待办和历史单独保存。
- 开了鼠标穿透，点不到清单？单击系统托盘里的轻记图标，或按 <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>T</kbd>。再运行一次程序也能找回浮窗。
- 要准时收到提醒，请保持轻记运行。电脑休眠或程序退出时错过的提醒，会在恢复运行后补发。

</details>

## 清单怎么摆，按你的习惯来

**时间管提醒，顺序由你定。** 新待办默认追加到末尾。输入「2. 整理本周进度」就能把它插到第二行，拖动左侧的数字也能换顺序。完成一项，其余编号自动补齐。

想把「下班前写日报」一直留在最后？在桌面清单或笔记列表里右键点它，选 **「始终置底」**。它的编号会多一条下划线，后来加的事都排在它前面。再右键选「取消置底」就能自由拖动了。

| 想做什么 | 怎么操作 |
| --- | --- |
| 把清单挪到另一个角落 | 在任意一行按住鼠标右键拖动 |
| 多显示几行，或者把字一起缩小 | 拖边框只改宽高，拖四角连文字一起等比缩放 |
| 点到清单后面的窗口 | 打开「鼠标穿透」，需要编辑时点一下托盘图标 |
| 快速记一条，或者撤销刚才的操作 | 在清单里按 <kbd>Ctrl</kbd> + <kbd>N</kbd> 新增，<kbd>Ctrl</kbd> + <kbd>Z</kbd> 撤销完成或删除 |

## 一行写不下，就展开成笔记

在清单里按 <kbd>Ctrl</kbd> + <kbd>B</kbd>，就能在「开项目周会」下面写议程、记结论。正文会自动保存，桌面上依然只占一条待办。

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/images/notes-dark.png">
    <img src="docs/images/notes-light.png" width="100%" alt="在轻记笔记里整理独立书展的安排，左侧按标签查找，中间是清单，右侧编辑正文">
  </picture>
</p>

写长文时，按 <kbd>F11</kbd> 进入专注模式。想找上周做过的事，按 <kbd>Ctrl</kbd> + <kbd>H</kbd>，按日、周、月翻看，也能跨日期搜索。做完的事照样可以补写，改之前的内容在「变更记录」里。

## 周会改时间，发纪要也跟着改

如果你愿意接入 AI，可以在刚才那条周会下面再记一件事。

> 开完会把纪要发给小组

识别后，看看这条待办下面有没有出现 **「跟随第 1 项」**。有了这行字，周会从三点改到四点，发纪要的提醒也会跟到四点。两条共用同一个提醒时间，轻记不会猜会议几点结束。想五点再发，直接给第二条选个时间就能解除跟随。

AI 整理标题时，原话会留在描述最上方，之前写的正文也还在。想把一大段话拆成几件事，可以点「发送并拆分」，看过结果再勾选要留下的几条。

<details>
<summary>怎么接入豆包、Kimi、千问、DeepSeek 等服务？</summary>

打开「设置 → AI 服务与识别」，选择服务商，填入 API 密钥和模型 ID，点「保存并测试」。首次使用默认关闭自动识别。只想试一条，右键点它，选「AI 识别 → 识别并整理」。

还可以用 OpenAI、Gemini、智谱 GLM、硅基流动、OpenRouter，或自定义兼容 Chat Completions 的接口。连接测试只发固定示例。服务商可能会收取费用。

时间有冲突时，轻记会请你确认。网络超时后会自动重试。重要的事，记得核对一下铃铛旁的时间。[查看完整设置说明](docs/guide.md#ai-服务与识别)

</details>

<details>
<summary>哪些内容留在电脑上？哪些会发给 AI？</summary>

- 待办和历史以明文保存在 `%LOCALAPPDATA%\PinTask`，另有一份滚动备份。API 密钥由当前 Windows 账户加密保护。自动字色只在本机读取浮窗附近的背景像素，不保存截图。
- 本机识别可以离线使用。首次运行即使检测到 `OPENAI_API_KEY`，也不会自动提交待办。升级会沿用已有设置。
- 发起 AI 识别时，所选服务商可能收到当前标题、描述、提交时间、原提醒和必要的修改前内容。判断关联时，还可能附上最多 6 条相关未完成项的编号、标题和提醒时间，不含这些候选项的备注。启用自动识别后，笔记自动保存也可能触发请求。

</details>

## 有问题，随时找我

遇到问题欢迎[提个 Issue](https://github.com/lsr-zbdx/PinTask/issues/new)。有改进建议的话，我更推荐直接写信给我，**[1525566901@qq.com](mailto:1525566901@qq.com)**。

API 配不起来也可以直接问我。告诉我用的哪家服务、哪个模型、卡在哪一步就好。发截图前记得遮住密钥和私人待办。

## 打赏

如果轻记帮你记住了一件差点忘掉的事，欢迎请我喝杯咖啡。

<details>
<summary>微信支付 · 支付宝</summary>

<p align="center">
  <img src="docs/images/thanks.png" width="470" alt="谢谢你的支持">
  <br>
  <img src="https://github.com/lsr-zbdx/PinTask/releases/download/v3.4.5/support-wechat.png" width="228" alt="微信支付">
  &nbsp;
  <img src="https://github.com/lsr-zbdx/PinTask/releases/download/v3.4.5/support-alipay.png" width="228" alt="支付宝">
</p>

</details>

---

<details>
<summary>从源码构建与测试</summary>

在 64 位 Windows 上用 PowerShell 7 打开仓库根目录。轻记使用 C# 和 WPF，构建时无需下载 NuGet 包。

```powershell
pwsh -NoProfile -File ./build.ps1
.\build\PinTask.exe
```

完整测试需要可交互的 Windows 桌面，使用示例数据和模拟 API。运行时会短暂弹出测试窗口。

```powershell
pwsh -NoProfile -File ./VerifyAll.ps1
```

[查看开发文档](docs/development.md)

</details>

轻记采用 [MIT 许可](LICENSE)，个人和企业都可以免费使用、修改和商用。分发时请保留版权和许可声明。图标来自 [Lucide](src/Lucide-LICENSE.txt) 和 [Feather](src/Feather-LICENSE.txt)。

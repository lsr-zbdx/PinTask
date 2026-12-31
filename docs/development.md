# 轻记待办 3.5.0 构建与验证

`Model.BottomTaskId` 保存唯一置底项的 ID，旧版读取时默认为空。排序只移动未完成事项所在的槽位。置底操作不改提交时间、提醒和变更记录。运行 `./historyTest/check.ps1` 验证新增、恢复、移动、拆分和重启，`./qa/check.ps1 -Menu` 验证桌面和笔记的右键菜单，`./qa/check.ps1` 验证编辑和插入位置。

在安装了 .NET Framework 4.8 的 64 位 Windows 上，在仓库根目录运行 `pwsh -NoProfile -File ./build.ps1`。产物位于 `build\PinTask.exe`。程序使用 WPF 和系统自带的 C# 编译器，以 AnyCPU 编译。项目和图标许可均嵌入 EXE，可运行 `.\build\PinTask.exe --licenses` 查看。

发布时将单文件命名为 `PinTask.exe`，以保持 README 的直链有效。可另附包含同一 EXE、使用指南和三份许可的 ZIP，并为两种下载提供 SHA-256。完整验证会先构建程序，再用 64 位和 32 位 Windows PowerShell 运行 `qa/check-exe.ps1`，检查实际产物中的许可、托盘图标、通知结构、浮窗布局和鼠标穿透。

运行 `pwsh -NoProfile -File ./VerifyAll.ps1` 可执行回归检查。测试使用合成数据，会生成临时目录、离屏截图和测试程序，请在有交互桌面的 Windows 环境中运行。qa 和 overlayTest 包含会短暂显示窗口的真机验证。API 单元测试使用模拟响应。额外的颜色穷举测试可运行 .\overlayTest\run.ps1 -Exhaustive。

运行 .\qa\check.ps1 -Menu 可单独检查右键拖动、菜单取消、任务栏窗口属性和从托盘恢复笔记的行为。真实 WPF 窗口接收合成的鼠标路由事件，检查行标记、首次点击拦截、相邻行、右键释放、窗口外释放、再次点击与笔记选中状态。

运行 .\qa\check.ps1 -Resize 可单独验证四条边和四个角的拉伸、等比缩放、反向拖动、屏幕边界、退出时的状态回滚、尺寸记忆、缩小后的字距与滚动。

运行 .\qa\check.ps1 -Done 可检查已完成项的历史编辑、保留完成状态和时间、原始提醒、清单顺序与只读限制。

运行 .\qa\check.ps1 -NoteOrder 可验证全部笔记的分组、手动顺序、完成与恢复、搜索中的桌面编号。Notebook.cs 只在显示时分组，未完成项保留 m.Tasks 中的相对顺序。NotebookLayout.cs 用桌面编号表 shownNumbers 绘制编号，分组标题与可选中条目分离，键盘导航仍按 Shown 逐条跳转。

运行 .\historyTest\check.ps1 验证历史排序和界面。HistoryIndex.Query 在筛选之前按桌面顺序为未完成项分配序号。先列出所选范围内所有未完成项，再按首次提交时间及首次新建事件顺序排列其余条目。「变更记录」仍按事件写入顺序显示。分页在分组排序之后进行，恢复或另存会定位到对应条目。运行 .\qa\check.ps1 -Done 可验证跨页恢复。

## 提醒与 AI 识别

LocalReminder.cs 为 AI 筛选时间与依赖线索。按会后、培训后、写完、读完等语义寻找对应的未完成事件。OfflineClock.cs 仅在未配置密钥或关闭自动 AI 且允许本机识别时解析明确的未来时刻。TimeQueue.cs 使用现有任务的持久字段保存请求版本、重试时间、服务地址、原始时间基准和历史事件索引。每次只有一个后台识别请求。修改、完成、删除或手动覆盖会使旧回包失效。历史事件沿用原数据，未完成项的顺序不由模型修改。

SmartTime.cs 约束并校验模型的时间、关联、保持、无时间或冲突五种判定。明确时间或继承前置时在一个事务中更新标题、描述、提醒和变更记录。OriginalContent.cs 在描述前插入原始标题，旧描述原样保留。任务与变更记录中的 OriginalChars 记载前缀长度，在输入未改动的情况下跳过旧时间。旧版本数据读取时默认长度为零。TimeSource 始终使用本地稳定 ID，发出请求时才映射为当前列表序号。每次提交在写盘前同步关联提醒。Recognition.cs 与 SmartView.cs 单独处理需要勾选确认的多项拆分。

Providers.cs 读写独立配置。原 OpenAI 接口仍使用 Smart.cs，兼容接口由 ChatTransport.cs 转换并复用同一套解析校验。ProviderView.cs 提供服务切换、连接测试与密钥管理。服务、地址和密钥绑定，关闭自动重定向。首次使用时仅开启本机识别，即便存在 `OPENAI_API_KEY` 也不会自动发送待办。打包不含配置、历史和日志。

协议参考包括 [OpenAI](https://developers.openai.com/api/docs/guides/structured-outputs/)、[火山方舟](https://docs.volcengine.com/docs/ark/model-list?lang=zh)、[Kimi](https://platform.kimi.com/docs/guide/kimi-k3-2-flash-quickstart)、[阿里云百炼](https://help.aliyun.com/zh/model-studio/regions/)、[DeepSeek](https://api-docs.deepseek.com/zh-cn/)、[Gemini](https://ai.google.dev/gemini-api/docs/openai)、[智谱](https://docs.bigmodel.cn/cn/guide/start/quick-start)、[硅基流动](https://docs.siliconflow.cn/docs/userguide/capabilities/text-generation) 和 [OpenRouter](https://openrouter.ai/docs/api_reference/overview)。

运行 .\qa\check.ps1 -LocalReminder、-OfflineClock、-Recognition、-AiReview、-Profiles、-Transport 可分别验证候选筛选、本机解析、队列与改写、拆分预览、密钥与窗口、兼容服务协议。运行 .\testStore\VerifySmart.ps1 验证原生接口和决策格式。测试使用合成数据、模拟响应及隔离配置。

## 窗口操作

BoardMove.cs 处理桌面浮窗的右键手势。短按松开时，菜单以按下时的行作为操作对象。按住 220 毫秒或移动超过系统拖动阈值后，右键只移动窗口，松开保存位置。Esc 或丢失捕获会恢复起点。菜单打开时，MenuDismissal 先处理取消事件。左键拖动编号的排序逻辑独立保留在 Motion.cs。

BoardSize.cs 用 WPF 布局变换缩放清单，BoardResize.cs 处理四边和四角。四角缩放将指针位移投影到按下时的对角线上，固定对角。BoardScale 默认值 1，BoardHeight 默认值 0 表示自动高度。旧文件读取时在内存中补齐这两个值，首次保存时写入。字号小于常规大小时采用字体自身的字宽，按缩放比例收紧行距，65% 时达到最紧的行距。

## 界面约定

浮窗在静止时只显示编号、正文和已设置的提醒。操作栏从底部展开，不移动正文。深浅色均以低饱和靛蓝提示可操作状态，绿色标识已完成。数字使用等宽字体，正文优先使用系统中文字体。长文阅读区限制在 748 个逻辑像素内。

编号和列表重排采用 (0.22, 1, 0.36, 1) 的时间曲线。按钮按压 90 毫秒，底栏显示 155 毫秒，指针离开后保留 240 毫秒，再用 130 毫秒收起。排序时相邻行移动 185 毫秒，放下后用 210 毫秒归位。连续切换时从当前动画位置接续。系统关闭界面动画时直接呈现结束状态。

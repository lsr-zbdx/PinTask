<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="images/hero-dark.png">
    <img src="images/hero-light.png" width="100%" alt="PinTask, a floating Windows to-do list with a team meeting and a linked reminder to share the minutes">
  </picture>
</p>

<p align="center">
  <a href="https://github.com/lsr-zbdx/PinTask/releases/latest/download/PinTask.exe"><strong>Download PinTask.exe</strong></a>　·　
  <a href="../README.md">简体中文</a>　·　
  <a href="guide.md">User guide (中文)</a>　·　
  <a href="../LICENSE">MIT License</a>
</p>

I built **PinTask** because I kept losing my to-do list behind other windows. Now it stays in a corner of my desktop. When a task needs more than a line, I can open it as a note and keep writing.

PinTask runs on Windows 10 and 11. The interface and built-in time recognition use **Simplified Chinese**. You can use the list, notebook and reminders offline without an account.

## Try a meeting reminder

Save [PinTask.exe](https://github.com/lsr-zbdx/PinTask/releases/latest/download/PinTask.exe) somewhere you’ll keep it and double-click it. There’s nothing to install.

1. Hover over the list or press <kbd>F6</kbd> to show the toolbar. Press <kbd>Ctrl</kbd> + <kbd>N</kbd> to add a task.
2. Type `明天下午三点开周会` (“Team meeting tomorrow at 3 PM”) and press <kbd>Enter</kbd>. PinTask picks up the time locally and keeps your wording.
3. Leave PinTask running in the system tray. At 3 PM, a silent reminder appears in the bottom right. Mark it done, snooze for ten minutes, or dismiss it to keep the task on your list. Missed reminders appear when PinTask resumes.

<details>
<summary>Windows requirements, checksums and updates</summary>

The same file works on Windows 10 (x86 or x64) and Windows 11 (x64) with .NET Framework 4.8 or a newer 4.x release. The executable is unsigned. The [latest release](https://github.com/lsr-zbdx/PinTask/releases/latest) includes SHA-256 checksums and a ZIP with the offline guide.

To update, quit PinTask from the system tray and replace the executable. Your tasks, history and settings live in a separate folder.

</details>

## Make room for the work

Drag a number to move a task up or down. Reminders never change the order. Hold the right mouse button and drag to move the whole list. Drag an edge to resize it or a corner to scale the text along with it.

Want to keep “Write my daily report” last? Right-click it on the desktop or in the notebook and choose **始终置底**. Its number gets an underline and new tasks appear above it. Choose **取消置底** to move it freely again. Only one task can hold the last spot.

> **Can’t click the list?** Click the tray icon or press <kbd>Ctrl</kbd> + <kbd>Alt</kbd> + <kbd>T</kbd> to turn off click-through mode.

Press <kbd>Ctrl</kbd> + <kbd>B</kbd> on the list to open the notebook. Write the agenda, add links, then come back after the meeting to fill in the minutes. Notes save as you pause. Completed tasks stay editable, and <kbd>Ctrl</kbd> + <kbd>H</kbd> opens a searchable history of past tasks and edits.

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="images/notes-dark.png">
    <img src="images/notes-light.png" width="940" alt="PinTask notebook with tags, open and completed tasks, and a formatted note">
  </picture>
</p>

## Link a follow-up with AI

Add `开完会把纪要发给小组` (“Send the team the minutes after the meeting”). Once the AI links it to the meeting, both reminders share the same time. Move the meeting to 4 PM and the follow-up moves too. PinTask won’t guess when the meeting ends. Set a separate time on the follow-up to break the link.

In **设置 → AI 服务与识别**, choose a provider, enter your API key and model ID, then test the connection. Right-click a task and choose **AI 识别** to try it once. You can also split a long message into tasks or have AI shorten a title. The original title goes above your existing notes.

<details>
<summary>What stays on my computer, and what goes to the provider?</summary>

- PinTask stores tasks, history and one rolling backup as plain text in `%LOCALAPPDATA%\PinTask`. Windows encrypts saved API keys for your user account. Adaptive text contrast samples pixels locally without saving screenshots.
- Automatic AI processing is off by default, even if you’ve set `OPENAI_API_KEY`. Updates keep your preferences. If you enable automatic processing, a notebook autosave can trigger a request.
- A request may include the current title, description, submission time, previous reminder and relevant earlier wording. To find a match, PinTask can include the number, title and reminder time of up to six related open tasks. Their notes stay private.
- Connection tests use a fixed sample. Your provider may charge for tests and requests. Double-check important reminders.

</details>

## Build and test

Run these commands from the project root in PowerShell 7 on 64-bit Windows with .NET Framework 4.8. The build produces `build\PinTask.exe`. Tests use sample data and simulated API responses. The WPF checks need an interactive desktop.

```powershell
pwsh -NoProfile -File ./build.ps1
pwsh -NoProfile -File ./VerifyAll.ps1
```

See the [developer notes (中文)](development.md). PinTask is free for personal and commercial use under the [MIT License](../LICENSE). Keep the copyright and permission notices when distributing copies or substantial portions of the code. Icons retain their [Lucide](../src/Lucide-LICENSE.txt) and [Feather](../src/Feather-LICENSE.txt) licenses.

## Get in touch

If something breaks, [open an issue](https://github.com/lsr-zbdx/PinTask/issues/new). For suggestions or help setting up an API, the best way to reach me is [1525566901@qq.com](mailto:1525566901@qq.com). The provider, model name and a redacted error message are usually enough. Please leave out API keys, verification codes and private notes.

<details>
<summary>Buy me a coffee</summary>

<p align="center">
  <img src="images/thanks.png" width="470" alt="Thanks for supporting PinTask">
  <br>
  <img src="https://github.com/lsr-zbdx/PinTask/releases/download/v3.4.5/support-wechat.png" width="228" alt="WeChat Pay">
  &nbsp;
  <img src="https://github.com/lsr-zbdx/PinTask/releases/download/v3.4.5/support-alipay.png" width="228" alt="Alipay">
</p>

</details>

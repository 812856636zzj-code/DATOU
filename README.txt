Datou Desktop Pet

Start:
Double click DatouDesktopPet.exe.

Test reminder:
Double click Start-Datou-Demo.bat to trigger one reminder immediately.

Controls:
Drag Datou with left mouse.
Move mouse over Datou to show floating buttons:
- Blink: blink once.
- Sleep: lie down or wake up.
- Pet: pet Datou's head.
- Dodge: toggle mouse dodge.

Right click Datou:
- remind now
- pause or resume movement
- exit

Behavior:
Datou uses transparent cut-out PNG assets from assets/cat.
Datou is driven by a state machine: idle, walk_left, walk_right, sit, funny.
Movement tick and animation tick are separate.
The animation layer owns state, frameIndex, and animationTick.
Walk frames are loaded from cat_walk_0.png through cat_walk_3.png when present.
If those files are missing, Datou falls back to generated walk frames from the idle image.
The source walk frames are normalized to face right; walk left is displayed only by mirroring.
Idle has small breathing motion.
Walk changes texture frame, translateY, rotation, and scaleY every animation frame.
Only walk_left and walk_right move the real window X coordinate.
Walk movement is continuous, with randomized speed changes and edge pause before turning.
Each walking segment has a randomized distance, so Datou does not always walk to the screen edge.
Walk right uses scaleX(1); walk left uses scaleX(-1).
Floating buttons are hidden by default and fade in only when the cursor is over Datou or the buttons.
Hovering over a walking Datou stops movement, switches to sit, and shows the floating action buttons.
Use the size button to cycle Datou between 120px, 160px, and 220px.
Click Datou to show a short bubble and switch to funny.
Every 40 minutes Datou shows a reminder bubble.
Datou is clamped to the working area and will not cover the taskbar.

Desktop Agent:
Click Datou to open the input box.
Examples:
- 写周报 本周完成桌宠状态机优化；接入提醒和记录工具；整理 Agent 执行链路
- 45分钟后提醒我背Java八股
- 记录 今天完成了桌宠 Agent 原型

Local data:
data/reminders.json
data/notes.json
data/memory.json
data/traces.json
data/weekly_reports/*.md

Weekly report template:
templates/写周报.md

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new PetWindow(Array.Exists(args, a => string.Equals(a, "--demo", StringComparison.OrdinalIgnoreCase))));
    }
}

internal enum PetState
{
    Idle,
    WalkLeft,
    WalkRight,
    Sit,
    Funny
}

internal sealed class PetConfig
{
    public int PetSize = 180;
    public int MovementIntervalMs = 24;
    public int FrameIntervalMs = 120;
    public int ReminderMinutes = 40;
    public float WalkSpeedMin = 1.2f;
    public float WalkSpeedMax = 2.8f;
    public int WalkDistanceMin = 160;
    public int WalkDistanceMax = 520;
    public int EdgePadding = 8;
    public int TaskbarSafePadding = 40;
    public bool EnableDebugOutline = false;
    public string AssetDir;

    public static PetConfig Load()
    {
        return new PetConfig {
            AssetDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "assets", "cat")
        };
    }
}

internal sealed class PetFrame
{
    public float ScaleX = 1f;
    public float ScaleY = 1f;
    public float RotateDeg;
    public float OffsetY;
    public string ImageKey = "stand";
}

internal sealed class PetStateMachine
{
    private readonly Random random;
    private readonly PetConfig config;
    private PetState resumeState = PetState.Idle;
    private DateTime stateUntil;
    private DateTime lastReminder;
    private DateTime edgePauseUntil;
    private DateTime nextSpeedChange;
    private float walkSpeed;
    private float walkRemainingPx;

    public PetState State { get; private set; }
    public int FrameIndex { get; private set; }
    public int Facing { get; private set; }
    public string BubbleText { get; private set; }
    public DateTime BubbleUntil { get; private set; }

    public PetStateMachine(PetConfig config, bool demo, Random random)
    {
        this.config = config;
        this.random = random;
        lastReminder = demo ? DateTime.Now.AddMinutes(-config.ReminderMinutes) : DateTime.Now;
        Enter(PetState.Idle);
    }

    public bool IsMoving
    {
        get { return State == PetState.WalkLeft || State == PetState.WalkRight; }
    }

    public float CurrentSpeed
    {
        get
        {
            if (DateTime.Now < edgePauseUntil) return 0;
            if (State == PetState.WalkLeft) return -walkSpeed;
            if (State == PetState.WalkRight) return walkSpeed;
            return 0;
        }
    }

    public bool ConsumeMovement(float pixels)
    {
        if (!IsMoving || pixels <= 0) return false;
        walkRemainingPx -= pixels;
        if (walkRemainingPx <= 0)
        {
            PickNextLongState();
            return true;
        }
        return false;
    }

    public void AnimationTick()
    {
        DateTime now = DateTime.Now;
        FrameIndex++;

        if ((now - lastReminder).TotalMinutes >= config.ReminderMinutes)
        {
            lastReminder = now;
            ShowBubble("\u5927\u5934\u89c9\u5f97\u4f60\u8be5\u559d\u6c34\u4e86\u3002");
        }

        if (IsMoving && now >= nextSpeedChange)
        {
            PickWalkSpeed();
            nextSpeedChange = now.AddSeconds(random.Next(2, 5));
        }

        if (State == PetState.Funny)
        {
            if (now >= stateUntil) Enter(resumeState);
            return;
        }
        if (random.NextDouble() < 0.006)
        {
            EnterTemporary(PetState.Funny, State, random.Next(1000, 2000), RandomClickBubble());
            return;
        }
        if (now >= stateUntil) PickNextLongState();
    }

    public void TurnAtEdge()
    {
        if (DateTime.Now < edgePauseUntil) return;
        if (State == PetState.WalkLeft)
        {
            Enter(PetState.WalkRight, random.Next(4000, 10000));
            edgePauseUntil = DateTime.Now.AddMilliseconds(random.Next(300, 800));
        }
        else if (State == PetState.WalkRight)
        {
            Enter(PetState.WalkLeft, random.Next(4000, 10000));
            edgePauseUntil = DateTime.Now.AddMilliseconds(random.Next(300, 800));
        }
    }

    public void Click()
    {
        EnterTemporary(PetState.Funny, State, random.Next(1200, 1900), RandomClickBubble());
    }

    public void Hover(bool hovering)
    {
        if (hovering && IsMoving)
        {
            Enter(PetState.Sit, random.Next(3000, 6500));
        }
    }

    public PetFrame GetFrame()
    {
        int f = FrameIndex % 6;
        PetFrame frame = new PetFrame();
        if (State == PetState.Idle)
        {
            frame.ImageKey = "stand";
            frame.OffsetY = (float)Math.Sin(FrameIndex * 0.55) * 2f;
            frame.ScaleY = 1f + (float)Math.Sin(FrameIndex * 0.55) * 0.012f;
        }
        else if (State == PetState.WalkLeft || State == PetState.WalkRight)
        {
            int wf = FrameIndex % 4;
            float[] y = { 0f, -2f, 0f, -1f };
            float[] r = { -1f, 0.8f, 1f, -0.6f };
            float[] sy = { 1f, 1.018f, 0.992f, 1.012f };
            frame.ImageKey = "walk" + wf.ToString();
            frame.OffsetY = y[wf];
            frame.RotateDeg = r[wf];
            frame.ScaleY = sy[wf];
            frame.ScaleX = Facing;
        }
        else if (State == PetState.Sit)
        {
            frame.ImageKey = "sit";
            frame.OffsetY = (float)Math.Sin(FrameIndex * 0.35) * 1.4f;
            frame.ScaleY = 1f + (float)Math.Sin(FrameIndex * 0.35) * 0.006f;
        }
        else if (State == PetState.Funny)
        {
            frame.ImageKey = "funny";
            frame.OffsetY = (f % 2 == 0) ? -2f : 1f;
            frame.RotateDeg = (f % 2 == 0) ? -1.5f : 1.5f;
            frame.ScaleY = 1.01f;
        }
        if (frame.ScaleX == 0f) frame.ScaleX = Facing;
        return frame;
    }

    public string GetImageKey()
    {
        if (State == PetState.Sit) return "sit";
        if (State == PetState.Funny) return "funny";
        return "stand";
    }

    public void ManualSit()
    {
        Enter(PetState.Sit, random.Next(3000, 6500));
    }

    public void ManualFunny()
    {
        Click();
    }

    public void ManualRemind()
    {
        ShowBubble("\u5927\u5934\u89c9\u5f97\u4f60\u8be5\u559d\u6c34\u4e86\u3002");
    }

    public void ShowMessage(string message)
    {
        ShowBubble(message);
    }

    private void PickNextLongState()
    {
        double roll = random.NextDouble();
        if (roll < 0.34) Enter(PetState.Idle);
        else if (roll < 0.57) Enter(PetState.Sit);
        else if (roll < 0.785) Enter(PetState.WalkLeft);
        else Enter(PetState.WalkRight);
    }

    private void Enter(PetState state)
    {
        int ms;
        if (state == PetState.Idle) ms = random.Next(2000, 6000);
        else if (state == PetState.Sit) ms = random.Next(3000, 10000);
        else if (state == PetState.WalkLeft || state == PetState.WalkRight) ms = random.Next(3000, 8000);
        else ms = random.Next(1000, 2000);
        Enter(state, ms);
    }

    private void Enter(PetState state, int durationMs)
    {
        State = state;
        FrameIndex = 0;
        stateUntil = DateTime.Now.AddMilliseconds(durationMs);
        if (state == PetState.WalkLeft) Facing = -1;
        else if (state == PetState.WalkRight) Facing = 1;
        else if (Facing == 0) Facing = 1;
        if (state == PetState.WalkLeft || state == PetState.WalkRight)
        {
            PickWalkSpeed();
            walkRemainingPx = random.Next(config.WalkDistanceMin, config.WalkDistanceMax + 1);
            nextSpeedChange = DateTime.Now.AddSeconds(random.Next(2, 5));
        }
    }

    private void EnterTemporary(PetState state, PetState resume, int durationMs, string bubble)
    {
        resumeState = resume == PetState.Funny ? PetState.Idle : resume;
        Enter(state, durationMs);
        ShowBubble(bubble);
    }

    private void ShowBubble(string bubble)
    {
        BubbleText = bubble;
        BubbleUntil = DateTime.Now.AddSeconds(2.0);
    }

    private void PickWalkSpeed()
    {
        walkSpeed = config.WalkSpeedMin + (float)random.NextDouble() * (config.WalkSpeedMax - config.WalkSpeedMin);
    }

    private string RandomClickBubble()
    {
        string[] bubbles = {
            "\u5927\u5934\u7728\u4e86\u7728\u773c\u3002",
            "\u5927\u5934\u6b63\u5728\u5de1\u903b\u3002",
            "\u5927\u5934\u89c9\u5f97\u4f60\u8be5\u559d\u6c34\u4e86\u3002",
            "\u5927\u5934\u8def\u8fc7\uff0c\u5e76\u5047\u88c5\u5f88\u5fd9\u3002"
        };
        return bubbles[random.Next(bubbles.Length)];
    }
}

internal enum AgentIntent
{
    CreateReminder,
    SaveNote,
    WeeklyReport,
    Unknown
}

internal sealed class AgentResult
{
    public bool Success;
    public string Message;
    public AgentIntent Intent;
}

internal sealed class ReminderItem
{
    public DateTime DueAt;
    public string Content;
    public bool Done;
}

internal sealed class DesktopAgent
{
    private readonly string dataDir;
    private readonly string notesFile;
    private readonly string memoryFile;
    private readonly string tracesFile;
    private readonly string remindersFile;
    private readonly string weeklyReportsDir;
    private readonly string weeklyTemplateFile;
    private int nextReminderId;

    public DesktopAgent(string rootDir)
    {
        dataDir = Path.Combine(rootDir, "data");
        Directory.CreateDirectory(dataDir);
        notesFile = Path.Combine(dataDir, "notes.json");
        memoryFile = Path.Combine(dataDir, "memory.json");
        tracesFile = Path.Combine(dataDir, "traces.json");
        remindersFile = Path.Combine(dataDir, "reminders.json");
        weeklyReportsDir = Path.Combine(dataDir, "weekly_reports");
        weeklyTemplateFile = Path.Combine(rootDir, "templates", "写周报.md");
        Directory.CreateDirectory(weeklyReportsDir);
        EnsureArrayFile(notesFile);
        EnsureArrayFile(memoryFile);
        EnsureArrayFile(tracesFile);
        EnsureArrayFile(remindersFile);
        nextReminderId = Environment.TickCount & 0x3fffffff;
    }

    public AgentResult Execute(string userInput)
    {
        AgentIntent intent = Route(userInput);
        string tool = intent == AgentIntent.CreateReminder ? "ReminderTool" :
            (intent == AgentIntent.SaveNote ? "NoteTool" :
            (intent == AgentIntent.WeeklyReport ? "WeeklyReportTool" : "None"));
        string executeInput = "";
        string status = "success";
        string error = "";
        string message;
        try
        {
            if (intent == AgentIntent.CreateReminder)
            {
                int minutes;
                string content;
                if (!TryParseReminder(userInput, out minutes, out content))
                {
                    throw new InvalidOperationException("无法解析提醒时间，请试试：45分钟后提醒我背Java八股");
                }
                DateTime dueAt = DateTime.Now.AddMinutes(minutes);
                executeInput = "{\"delayMinutes\":" + minutes + ",\"content\":\"" + JsonEscape(content) + "\"}";
                AppendJsonObject(remindersFile, "{\"id\":" + (++nextReminderId) + ",\"delayMinutes\":" + minutes + ",\"content\":\"" + JsonEscape(content) + "\",\"dueAt\":\"" + dueAt.ToString("o") + "\",\"done\":false,\"createdAt\":\"" + DateTime.Now.ToString("o") + "\"}");
                AppendMemory(userInput, intent);
                message = "已创建提醒：" + content;
            }
            else if (intent == AgentIntent.SaveNote)
            {
                string note = ExtractNote(userInput);
                executeInput = "{\"text\":\"" + JsonEscape(note) + "\"}";
                AppendJsonObject(notesFile, "{\"text\":\"" + JsonEscape(note) + "\",\"createdAt\":\"" + DateTime.Now.ToString("o") + "\"}");
                AppendMemory(userInput, intent);
                message = "已保存记录";
            }
            else if (intent == AgentIntent.WeeklyReport)
            {
                string workContent = ExtractWeeklyContent(userInput);
                if (workContent.Length == 0)
                {
                    throw new InvalidOperationException("请在“写周报”后面输入本周工作内容。");
                }
                string report = BuildWeeklyReport(workContent);
                string fileName = "weekly_report_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".md";
                string outputPath = Path.Combine(weeklyReportsDir, fileName);
                File.WriteAllText(outputPath, report, Encoding.UTF8);
                executeInput = "{\"content\":\"" + JsonEscape(workContent) + "\",\"templatePath\":\"" + JsonEscape(weeklyTemplateFile) + "\",\"outputPath\":\"" + JsonEscape(outputPath) + "\"}";
                AppendJsonObject(notesFile, "{\"type\":\"weekly_report\",\"text\":\"" + JsonEscape(workContent) + "\",\"outputPath\":\"" + JsonEscape(outputPath) + "\",\"createdAt\":\"" + DateTime.Now.ToString("o") + "\"}");
                AppendMemory(userInput, intent);
                message = "已生成周报：" + fileName;
            }
            else
            {
                status = "unknown";
                message = "我现在只会创建提醒和保存记录。";
            }
        }
        catch (Exception ex)
        {
            status = "failed";
            error = ex.Message;
            message = "执行失败：" + ex.Message;
        }

        AppendTrace(userInput, intent, tool, executeInput, status, error);
        return new AgentResult { Success = status == "success", Message = message, Intent = intent };
    }

    public ReminderItem[] GetDueReminders()
    {
        string text = File.ReadAllText(remindersFile, Encoding.UTF8);
        System.Collections.Generic.List<ReminderItem> due = new System.Collections.Generic.List<ReminderItem>();
        string[] objects = SplitJsonObjects(text);
        bool changed = false;
        StringBuilder rebuilt = new StringBuilder();
        rebuilt.Append("[");
        for (int i = 0; i < objects.Length; i++)
        {
            string obj = objects[i];
            bool done = GetBool(obj, "done");
            DateTime dueAt;
            if (!done && DateTime.TryParse(GetString(obj, "dueAt"), out dueAt) && dueAt <= DateTime.Now)
            {
                due.Add(new ReminderItem { Content = GetString(obj, "content"), DueAt = dueAt, Done = true });
                obj = obj.Replace("\"done\":false", "\"done\":true");
                changed = true;
            }
            if (i > 0) rebuilt.Append(",");
            rebuilt.Append(obj);
        }
        rebuilt.Append("]");
        if (changed) File.WriteAllText(remindersFile, rebuilt.ToString(), Encoding.UTF8);
        return due.ToArray();
    }

    private AgentIntent Route(string input)
    {
        string s = (input ?? "").Trim().ToLowerInvariant();
        if (s.Contains("写周报") || s.Contains("周报") || s.Contains("weekly")) return AgentIntent.WeeklyReport;
        if (s.Contains("提醒") || s.Contains("分钟后") || s.Contains("小時后") || s.Contains("小时后")) return AgentIntent.CreateReminder;
        if (s.StartsWith("note") || s.Contains("记录") || s.Contains("记下") || s.Contains("保存")) return AgentIntent.SaveNote;
        return AgentIntent.Unknown;
    }

    private bool TryParseReminder(string input, out int minutes, out string content)
    {
        minutes = 0;
        content = (input ?? "").Trim();
        string digits = "";
        int minuteIndex = input.IndexOf("分钟", StringComparison.Ordinal);
        if (minuteIndex < 0) minuteIndex = input.IndexOf("分鐘", StringComparison.Ordinal);
        if (minuteIndex >= 0)
        {
            for (int i = minuteIndex - 1; i >= 0 && char.IsDigit(input[i]); i--) digits = input[i] + digits;
            int.TryParse(digits, out minutes);
            int remindIndex = input.IndexOf("提醒我", StringComparison.Ordinal);
            if (remindIndex >= 0) content = input.Substring(remindIndex + 3).Trim();
            else if (minuteIndex + 2 < input.Length) content = input.Substring(minuteIndex + 2).Replace("后", "").Replace("後", "").Replace("提醒", "").Trim();
        }
        return minutes > 0 && content.Length > 0;
    }

    private string ExtractNote(string input)
    {
        string s = (input ?? "").Trim();
        foreach (string prefix in new[] { "note", "记录", "记下", "保存" })
        {
            if (s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return s.Substring(prefix.Length).Trim(':', '：', ' ');
        }
        return s;
    }

    private string ExtractWeeklyContent(string input)
    {
        string s = (input ?? "").Trim();
        foreach (string prefix in new[] { "写周报", "周报", "weekly", "工作内容", "本周工作" })
        {
            if (s.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                s = s.Substring(prefix.Length).Trim(':', '：', ' ', '\r', '\n', '-', '，', ',');
            }
        }
        return s.Trim();
    }

    private string BuildWeeklyReport(string workContent)
    {
        string[] items = SplitWorkItems(workContent);
        StringBuilder sb = new StringBuilder();
        sb.AppendLine("# 周报");
        sb.AppendLine();
        sb.AppendLine("## 工作内容");
        for (int i = 0; i < items.Length; i++)
        {
            sb.AppendLine((i + 1) + ". " + NormalizeSentence(items[i]));
        }
        sb.AppendLine();
        sb.AppendLine("## 工作总结");
        sb.AppendLine(BuildSummary(items));
        sb.AppendLine();
        sb.AppendLine("## 下周计划");
        sb.AppendLine("1. 继续跟进本周已完成事项的反馈和验证结果。");
        sb.AppendLine("2. 梳理遗留问题和待优化点，按优先级推进处理。");
        sb.AppendLine("3. 结合实际使用情况完善相关记录，保持任务过程可追踪。");
        return sb.ToString();
    }

    private string[] SplitWorkItems(string workContent)
    {
        string normalized = (workContent ?? "").Replace("\r\n", "\n").Replace("\r", "\n");
        char[] separators = new[] { '\n', ';', '；' };
        string[] parts = normalized.Split(separators, StringSplitOptions.RemoveEmptyEntries);
        System.Collections.Generic.List<string> items = new System.Collections.Generic.List<string>();
        foreach (string part in parts)
        {
            string item = part.Trim(' ', '\t', '-', '*', '·', '。', '.', '，', ',');
            if (item.Length > 0) items.Add(item);
            if (items.Count >= 8) break;
        }
        if (items.Count == 0) items.Add(normalized.Trim());
        return items.ToArray();
    }

    private string BuildSummary(string[] items)
    {
        if (items.Length == 1)
        {
            return "本周主要围绕“" + TrimForSummary(items[0]) + "”开展工作，完成了相关功能推进和问题整理。后续将继续结合使用反馈进行验证和优化。";
        }
        return "本周主要围绕" + items.Length + "项工作推进，重点完成了“" + TrimForSummary(items[0]) + "”等内容，同时对相关问题进行了记录和跟进。整体工作为后续功能完善、联调验证和持续优化提供了基础。";
    }

    private string NormalizeSentence(string text)
    {
        string s = (text ?? "").Trim();
        if (s.Length == 0) return s;
        char last = s[s.Length - 1];
        if (last != '。' && last != '.' && last != '！' && last != '!' && last != '？' && last != '?') s += "。";
        return s;
    }

    private string TrimForSummary(string text)
    {
        string s = (text ?? "").Trim(' ', '\t', '。', '.', '，', ',');
        return s.Length <= 28 ? s : s.Substring(0, 28) + "...";
    }

    private void AppendMemory(string input, AgentIntent intent)
    {
        AppendJsonObject(memoryFile, "{\"type\":\"task_history\",\"intent\":\"" + intent + "\",\"text\":\"" + JsonEscape(input) + "\",\"createdAt\":\"" + DateTime.Now.ToString("o") + "\"}");
    }

    private void AppendTrace(string input, AgentIntent intent, string tool, string executeInput, string status, string error)
    {
        AppendJsonObject(tracesFile, "{\"userInput\":\"" + JsonEscape(input) + "\",\"intent\":\"" + intent + "\",\"tool\":\"" + tool + "\",\"executeInput\":" + (executeInput.Length == 0 ? "null" : executeInput) + ",\"status\":\"" + JsonEscape(status) + "\",\"error\":\"" + JsonEscape(error) + "\",\"createdAt\":\"" + DateTime.Now.ToString("o") + "\"}");
    }

    private static void EnsureArrayFile(string path)
    {
        if (!File.Exists(path)) File.WriteAllText(path, "[]", Encoding.UTF8);
    }

    private static void AppendJsonObject(string path, string jsonObject)
    {
        EnsureArrayFile(path);
        string text = File.ReadAllText(path, Encoding.UTF8).Trim();
        if (text.Length <= 2) text = "[" + jsonObject + "]";
        else text = text.Substring(0, text.Length - 1) + "," + jsonObject + "]";
        File.WriteAllText(path, text, Encoding.UTF8);
    }

    private static string JsonEscape(string value)
    {
        if (value == null) return "";
        return value.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\r", "\\r").Replace("\n", "\\n");
    }

    private static string[] SplitJsonObjects(string arrayText)
    {
        System.Collections.Generic.List<string> list = new System.Collections.Generic.List<string>();
        int depth = 0, start = -1;
        bool inString = false, escape = false;
        for (int i = 0; i < arrayText.Length; i++)
        {
            char c = arrayText[i];
            if (escape) { escape = false; continue; }
            if (c == '\\') { escape = true; continue; }
            if (c == '"') inString = !inString;
            if (inString) continue;
            if (c == '{') { if (depth == 0) start = i; depth++; }
            if (c == '}') { depth--; if (depth == 0 && start >= 0) list.Add(arrayText.Substring(start, i - start + 1)); }
        }
        return list.ToArray();
    }

    private static string GetString(string obj, string key)
    {
        string marker = "\"" + key + "\":\"";
        int start = obj.IndexOf(marker, StringComparison.Ordinal);
        if (start < 0) return "";
        start += marker.Length;
        int end = obj.IndexOf("\"", start, StringComparison.Ordinal);
        return end < 0 ? "" : obj.Substring(start, end - start).Replace("\\\"", "\"").Replace("\\n", "\n").Replace("\\r", "\r").Replace("\\\\", "\\");
    }

    private static bool GetBool(string obj, string key)
    {
        return obj.Contains("\"" + key + "\":true");
    }
}

internal sealed class AgentInputForm : Form
{
    private readonly TextBox input = new TextBox();
    private readonly Button submit = new Button();
    public string UserInput { get; private set; }

    public AgentInputForm()
    {
        Text = "大头 Agent";
        FormBorderStyle = FormBorderStyle.FixedToolWindow;
        StartPosition = FormStartPosition.CenterScreen;
        Width = 360;
        Height = 110;
        TopMost = true;
        input.Left = 12;
        input.Top = 12;
        input.Width = 320;
        input.Anchor = AnchorStyles.Left | AnchorStyles.Top | AnchorStyles.Right;
        submit.Text = "执行";
        submit.Left = 252;
        submit.Top = 40;
        submit.Width = 80;
        submit.Click += delegate { UserInput = input.Text; DialogResult = DialogResult.OK; Close(); };
        Controls.Add(input);
        Controls.Add(submit);
        AcceptButton = submit;
    }
}

internal sealed class PetWindow : Form
{
    private readonly PetConfig config;
    private readonly PetStateMachine machine;
    private readonly Timer positionTimer = new Timer();
    private readonly Timer animationTimer = new Timer();
    private readonly Timer agentTimer = new Timer();
    private readonly Random random = new Random();
    private readonly DesktopAgent agent;
    private readonly Bitmap sit;
    private readonly Bitmap stand;
    private readonly Bitmap funny;
    private readonly Bitmap walk0;
    private readonly Bitmap walk1;
    private readonly Bitmap walk2;
    private readonly Bitmap walk3;
    private readonly Rectangle[] buttonRects = new Rectangle[5];
    private readonly string[] buttonLabels = {
        "\u5750\u4e0b",
        "\u6478\u5934",
        "\u63d0\u9192",
        "\u5927\u5c0f",
        "\u9000\u51fa"
    };
    private Point dragMouse;
    private Point dragWindow;
    private bool dragging;
    private bool pendingPetClick;
    private int mouseDownTick;
    private const int DragStartDistance = 6;
    private const int ClickMaxDurationMs = 260;
    private bool hover;
    private float actionsOpacity;
    private int sizeIndex = 1;
    private readonly int[] petSizes = { 120, 160, 220 };

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= NativeMethods.WS_EX_LAYERED;
            return cp;
        }
    }

    public PetWindow(bool demo)
    {
        config = PetConfig.Load();
        ApplyWindowSize(false);
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        DoubleBuffered = true;

        sit = LoadTrimmed(Path.Combine(config.AssetDir, "sit.png"));
        stand = LoadTrimmed(Path.Combine(config.AssetDir, "stand.png"));
        funny = LoadTrimmed(Path.Combine(config.AssetDir, "funny.png"));
        walk0 = LoadTrimmed(Path.Combine(config.AssetDir, "cat_walk_0.png"));
        walk1 = LoadTrimmed(Path.Combine(config.AssetDir, "cat_walk_1.png"));
        walk2 = LoadTrimmed(Path.Combine(config.AssetDir, "cat_walk_2.png"));
        walk3 = LoadTrimmed(Path.Combine(config.AssetDir, "cat_walk_3.png"));
        machine = new PetStateMachine(config, demo, random);
        agent = new DesktopAgent(AppDomain.CurrentDomain.BaseDirectory);

        Rectangle work = Screen.PrimaryScreen.WorkingArea;
        Left = work.Right - Width - 24;
        Top = work.Bottom - Height - 8;
        for (int i = 0; i < buttonRects.Length; i++)
        {
            buttonRects[i] = new Rectangle(2 + i * 42, 58, 40, 30);
        }

        positionTimer.Interval = config.MovementIntervalMs;
        positionTimer.Tick += delegate { TickPosition(); };
        positionTimer.Start();
        animationTimer.Interval = config.FrameIntervalMs;
        animationTimer.Tick += delegate { TickAnimation(); };
        animationTimer.Start();
        agentTimer.Interval = 10000;
        agentTimer.Tick += delegate { TickAgentReminders(); };
        agentTimer.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            positionTimer.Dispose();
            animationTimer.Dispose();
            agentTimer.Dispose();
            sit.Dispose();
            stand.Dispose();
            funny.Dispose();
            walk0.Dispose();
            walk1.Dispose();
            walk2.Dispose();
            walk3.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        UpdateHoverFromCursor();
        base.OnMouseEnter(e);
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        UpdateHoverFromCursor();
        base.OnMouseLeave(e);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            int button = HitButton(e.Location);
            if (button >= 0)
            {
                RunButton(button);
                return;
            }
            if (IsOverPet(e.Location))
            {
                pendingPetClick = true;
                mouseDownTick = Environment.TickCount;
                dragMouse = Cursor.Position;
                dragWindow = Location;
                Capture = true;
                return;
            }
            BeginDrag();
        }
        base.OnMouseDown(e);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        UpdateHoverFromCursor();
        if (pendingPetClick && !dragging)
        {
            Point now = Cursor.Position;
            if (Math.Abs(now.X - dragMouse.X) >= DragStartDistance || Math.Abs(now.Y - dragMouse.Y) >= DragStartDistance)
            {
                BeginDrag();
            }
        }
        if (dragging)
        {
            Point now = Cursor.Position;
            Location = new Point(dragWindow.X + now.X - dragMouse.X, dragWindow.Y + now.Y - dragMouse.Y);
            ClampToWorkArea();
            RenderLayeredWindow();
        }
        base.OnMouseMove(e);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        bool shouldOpenAgent = false;
        if (e.Button == MouseButtons.Left && pendingPetClick && !dragging)
        {
            Point now = Cursor.Position;
            int heldMs = Environment.TickCount - mouseDownTick;
            bool shortPress = heldMs >= 0 && heldMs <= ClickMaxDurationMs;
            bool barelyMoved = Math.Abs(now.X - dragMouse.X) < DragStartDistance && Math.Abs(now.Y - dragMouse.Y) < DragStartDistance;
            shouldOpenAgent = shortPress && barelyMoved;
        }
        dragging = false;
        pendingPetClick = false;
        Capture = false;
        base.OnMouseUp(e);
        if (shouldOpenAgent) OpenAgentInput();
    }

    private void BeginDrag()
    {
        dragging = true;
        pendingPetClick = false;
        dragMouse = Cursor.Position;
        dragWindow = Location;
        Capture = true;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        DrawScene(g);
    }

    private void TickPosition()
    {
        UpdateHoverFromCursor();
        if (!hover && !dragging && machine.IsMoving)
        {
            float speed = machine.CurrentSpeed;
            Left += (int)Math.Round(speed);
            machine.ConsumeMovement(Math.Abs(speed));
        }
        float targetOpacity = hover ? 1f : 0f;
        actionsOpacity += (targetOpacity - actionsOpacity) * 0.35f;
        if (Math.Abs(actionsOpacity - targetOpacity) < 0.03f) actionsOpacity = targetOpacity;
        ClampToWorkArea();
        RenderLayeredWindow();
    }

    private void TickAnimation()
    {
        machine.AnimationTick();
        animationTimer.Interval = Math.Max(80, config.FrameIntervalMs + random.Next(-20, 41));
        RenderLayeredWindow();
    }

    private void TickAgentReminders()
    {
        ReminderItem[] due = agent.GetDueReminders();
        for (int i = 0; i < due.Length; i++)
        {
            string text = "提醒：" + due[i].Content;
            machine.ShowMessage(text);
            MessageBox.Show(text, "大头提醒", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        if (due.Length > 0) RenderLayeredWindow();
    }

    private void ClampToWorkArea()
    {
        Rectangle work = Screen.PrimaryScreen.WorkingArea;
        bool hit = false;
        int leftLimit = work.Left + config.EdgePadding;
        int rightLimit = work.Right - config.EdgePadding;
        int bottomLimit = work.Bottom - config.TaskbarSafePadding;
        if (Left < leftLimit)
        {
            Left = leftLimit;
            hit = true;
        }
        if (Right > rightLimit)
        {
            Left = rightLimit - Width;
            hit = true;
        }
        if (Top < work.Top) Top = work.Top;
        if (Bottom > bottomLimit) Top = bottomLimit - Height;
        if (hit) machine.TurnAtEdge();
    }

    private void DrawPet(Graphics g)
    {
        PetFrame frame = machine.GetFrame();
        Bitmap image = GetImage(frame.ImageKey);
        Rectangle target = GetPetRect(image);
        float cx = target.Left + target.Width / 2f;
        float cy = target.Bottom;

        GraphicsState state = g.Save();
        g.TranslateTransform(cx, cy);
        g.ScaleTransform(frame.ScaleX, frame.ScaleY);
        g.TranslateTransform(0, frame.OffsetY);
        g.RotateTransform(frame.RotateDeg);
        g.TranslateTransform(-cx, -cy);
        g.DrawImage(image, target);
        g.Restore(state);

    }

    private Rectangle GetPetRect(Bitmap image)
    {
        int maxH = config.PetSize;
        int maxW = config.PetSize + 52;
        float scale = Math.Min(maxW / (float)image.Width, maxH / (float)image.Height);
        int w = Math.Max(1, (int)Math.Round(image.Width * scale));
        int h = Math.Max(1, (int)Math.Round(image.Height * scale));
        int x = (Width - w) / 2;
        int y = Height - h - 12;
        if (machine.State == PetState.Sit) y += 4;
        return new Rectangle(x, y, w, h);
    }

    private void DrawBubble(Graphics g)
    {
        if (DateTime.Now > machine.BubbleUntil || string.IsNullOrEmpty(machine.BubbleText)) return;
        Rectangle rect = new Rectangle(12, 8, Width - 24, 48);
        using (GraphicsPath path = RoundedRect(rect, 16))
        using (SolidBrush fill = new SolidBrush(Color.FromArgb(250, 255, 255, 255)))
        using (Font font = new Font("Microsoft YaHei UI", 9.5f))
        using (SolidBrush text = new SolidBrush(Color.FromArgb(70, 45, 48)))
        using (StringFormat format = new StringFormat())
        {
            format.Alignment = StringAlignment.Center;
            format.LineAlignment = StringAlignment.Center;
            g.FillPath(fill, path);
            g.DrawString(machine.BubbleText, font, text, rect, format);
        }
    }

    private void DrawButtons(Graphics g)
    {
        if (actionsOpacity <= 0.02f) return;
        using (Font font = new Font("Microsoft YaHei UI", 9f))
        using (SolidBrush fill = new SolidBrush(Color.FromArgb((int)(250 * actionsOpacity), 255, 255, 255)))
        using (SolidBrush hot = new SolidBrush(Color.FromArgb((int)(255 * actionsOpacity), 255, 232, 240)))
        using (SolidBrush text = new SolidBrush(Color.FromArgb((int)(255 * actionsOpacity), 70, 45, 48)))
        using (StringFormat format = new StringFormat())
        {
            format.Alignment = StringAlignment.Center;
            format.LineAlignment = StringAlignment.Center;
            Point mouse = PointToClient(Cursor.Position);
            for (int i = 0; i < buttonRects.Length; i++)
            {
                Rectangle rect = buttonRects[i];
                rect.Offset(0, (int)Math.Round((1f - actionsOpacity) * 4f));
                using (GraphicsPath path = RoundedRect(rect, 14))
                {
                    g.FillPath(rect.Contains(mouse) ? hot : fill, path);
                    g.DrawString(buttonLabels[i], font, text, rect, format);
                }
            }
        }
    }

    private int HitButton(Point p)
    {
        if (actionsOpacity < 0.75f) return -1;
        for (int i = 0; i < buttonRects.Length; i++)
        {
            if (buttonRects[i].Contains(p)) return i;
        }
        return -1;
    }

    private void UpdateHoverFromCursor()
    {
        Point p = PointToClient(Cursor.Position);
        bool nextHover = IsOverPet(p) || IsOverButtons(p);
        if (nextHover && !hover && machine.IsMoving)
        {
            machine.Hover(true);
        }
        hover = nextHover;
    }

    private bool IsOverPet(Point p)
    {
        PetFrame frame = machine.GetFrame();
        Bitmap image = GetImage(frame.ImageKey);
        Rectangle rect = GetPetRect(image);
        return rect.Contains(p);
    }

    private bool IsOverButtons(Point p)
    {
        if (actionsOpacity <= 0.02f) return false;
        for (int i = 0; i < buttonRects.Length; i++)
        {
            if (buttonRects[i].Contains(p)) return true;
        }
        return false;
    }

    private void RunButton(int button)
    {
        if (button == 0) machine.ManualSit();
        else if (button == 1) machine.ManualFunny();
        else if (button == 2) machine.ManualRemind();
        else if (button == 3) CycleSize();
        else Close();
        RenderLayeredWindow();
    }

    private void OpenAgentInput()
    {
        machine.ShowMessage("思考中...");
        RenderLayeredWindow();
        using (AgentInputForm form = new AgentInputForm())
        {
            if (form.ShowDialog(this) != DialogResult.OK || string.IsNullOrWhiteSpace(form.UserInput)) return;
            machine.ShowMessage("思考中...");
            RenderLayeredWindow();
            AgentResult result = agent.Execute(form.UserInput);
            machine.ShowMessage(result.Message);
            RenderLayeredWindow();
        }
    }

    private void CycleSize()
    {
        sizeIndex = (sizeIndex + 1) % petSizes.Length;
        config.PetSize = petSizes[sizeIndex];
        ApplyWindowSize(true);
    }

    private void ApplyWindowSize(bool keepBottom)
    {
        int oldBottom = Bottom;
        int oldCenter = Left + Width / 2;
        Width = config.PetSize + 80;
        Height = config.PetSize + 112;
        if (keepBottom)
        {
            Left = oldCenter - Width / 2;
            Top = oldBottom - Height;
            ClampToWorkArea();
        }
        RenderLayeredWindow();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        RenderLayeredWindow();
    }

    private void DrawScene(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.CompositingQuality = CompositingQuality.HighQuality;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        DrawBubble(g);
        DrawButtons(g);
        DrawPet(g);
    }

    private void RenderLayeredWindow()
    {
        if (!IsHandleCreated || Width <= 0 || Height <= 0) return;
        using (Bitmap bitmap = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb))
        using (Graphics g = Graphics.FromImage(bitmap))
        {
            g.Clear(Color.Transparent);
            DrawScene(g);
            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            IntPtr memDc = NativeMethods.CreateCompatibleDC(screenDc);
            IntPtr hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
            IntPtr oldBitmap = NativeMethods.SelectObject(memDc, hBitmap);
            NativeMethods.Size size = new NativeMethods.Size(Width, Height);
            NativeMethods.Point source = new NativeMethods.Point(0, 0);
            NativeMethods.Point top = new NativeMethods.Point(Left, Top);
            NativeMethods.BlendFunction blend = new NativeMethods.BlendFunction {
                BlendOp = NativeMethods.AC_SRC_OVER,
                BlendFlags = 0,
                SourceConstantAlpha = 255,
                AlphaFormat = NativeMethods.AC_SRC_ALPHA
            };
            NativeMethods.UpdateLayeredWindow(Handle, screenDc, ref top, ref size, memDc, ref source, 0, ref blend, NativeMethods.ULW_ALPHA);
            NativeMethods.SelectObject(memDc, oldBitmap);
            NativeMethods.DeleteObject(hBitmap);
            NativeMethods.DeleteDC(memDc);
            NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private Bitmap GetImage(string key)
    {
        if (key == "sit") return sit;
        if (key == "funny") return funny;
        if (key == "walk1") return walk1;
        if (key == "walk2") return walk2;
        if (key == "walk3") return walk3;
        if (key == "walk0") return walk0;
        return stand;
    }

    private static Bitmap LoadTrimmed(string path)
    {
        using (Bitmap source = new Bitmap(path))
        {
            Rectangle bounds = FindOpaqueBounds(source);
            Bitmap trimmed = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format32bppArgb);
            using (Graphics g = Graphics.FromImage(trimmed))
            {
                g.Clear(Color.Transparent);
                g.DrawImage(source, new Rectangle(0, 0, trimmed.Width, trimmed.Height), bounds, GraphicsUnit.Pixel);
            }
            CleanAlphaEdges(trimmed);
            return trimmed;
        }
    }

    private static void CleanAlphaEdges(Bitmap bitmap)
    {
        for (int y = 0; y < bitmap.Height; y++)
        {
            for (int x = 0; x < bitmap.Width; x++)
            {
                Color c = bitmap.GetPixel(x, y);
                if (c.A == 0)
                {
                    bitmap.SetPixel(x, y, Color.FromArgb(0, 0, 0, 0));
                }
                else if (c.A < 24)
                {
                    bitmap.SetPixel(x, y, Color.FromArgb(0, 0, 0, 0));
                }
                else if (c.A < 180 && c.R > 150 && c.B > 130 && c.G < 170)
                {
                    int gray = (c.R + c.G + c.B) / 3;
                    bitmap.SetPixel(x, y, Color.FromArgb(c.A, gray, gray, gray));
                }
            }
        }
    }

    private static Rectangle FindOpaqueBounds(Bitmap bitmap)
    {
        int minX = bitmap.Width;
        int minY = bitmap.Height;
        int maxX = 0;
        int maxY = 0;
        for (int y = 0; y < bitmap.Height; y += 2)
        {
            for (int x = 0; x < bitmap.Width; x += 2)
            {
                if (bitmap.GetPixel(x, y).A > 10)
                {
                    if (x < minX) minX = x;
                    if (y < minY) minY = y;
                    if (x > maxX) maxX = x;
                    if (y > maxY) maxY = y;
                }
            }
        }
        if (minX > maxX) return new Rectangle(0, 0, bitmap.Width, bitmap.Height);
        minX = Math.Max(0, minX - 4);
        minY = Math.Max(0, minY - 4);
        maxX = Math.Min(bitmap.Width - 1, maxX + 4);
        maxY = Math.Min(bitmap.Height - 1, maxY + 4);
        return Rectangle.FromLTRB(minX, minY, maxX + 1, maxY + 1);
    }

    private static GraphicsPath RoundedRect(Rectangle bounds, int radius)
    {
        int d = radius * 2;
        GraphicsPath path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal static class GraphicsExtensions
{
    public static void FillRoundedRectangle(this Graphics graphics, Brush brush, Rectangle bounds, int radius)
    {
        using (GraphicsPath path = Rounded(bounds, radius))
        {
            graphics.FillPath(brush, path);
        }
    }

    private static GraphicsPath Rounded(Rectangle bounds, int radius)
    {
        int d = radius * 2;
        GraphicsPath path = new GraphicsPath();
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }
}

internal static class NativeMethods
{
    public const int WS_EX_LAYERED = 0x00080000;
    public const int ULW_ALPHA = 0x00000002;
    public const byte AC_SRC_OVER = 0x00;
    public const byte AC_SRC_ALPHA = 0x01;

    [StructLayout(LayoutKind.Sequential)]
    public struct Point
    {
        public int X;
        public int Y;
        public Point(int x, int y) { X = x; Y = y; }
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Size
    {
        public int Cx;
        public int Cy;
        public Size(int cx, int cy) { Cx = cx; Cy = cy; }
    }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    public struct BlendFunction
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    [DllImport("user32.dll", SetLastError = true)]
    public static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDc);

    [DllImport("gdi32.dll", SetLastError = true)]
    public static extern IntPtr CreateCompatibleDC(IntPtr hDc);

    [DllImport("gdi32.dll", SetLastError = true)]
    public static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll", SetLastError = true)]
    public static extern IntPtr SelectObject(IntPtr hdc, IntPtr hgdiobj);

    [DllImport("gdi32.dll", SetLastError = true)]
    public static extern bool DeleteObject(IntPtr hObject);

    [DllImport("user32.dll", SetLastError = true)]
    public static extern bool UpdateLayeredWindow(
        IntPtr hwnd,
        IntPtr hdcDst,
        ref Point pptDst,
        ref Size psize,
        IntPtr hdcSrc,
        ref Point pptSrc,
        int crKey,
        ref BlendFunction pblend,
        int dwFlags);
}

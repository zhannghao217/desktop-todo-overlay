using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows.Forms;

public class TodoOverlay : Form
{
    // P/Invoke
    [DllImport("user32.dll")]
    static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32.dll")]
    static extern int SetWindowLong(IntPtr h, int i, int dw);
    [DllImport("user32.dll")]
    static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")]
    static extern bool UnregisterHotKey(IntPtr h, int id);

    const int GWL_EXSTYLE = -20;
    const int WS_EX_TRANSPARENT = 0x20;
    const int WS_EX_TOOLWINDOW = 0x80;
    const int WM_HOTKEY = 0x0312;
    const uint MOD_ALT = 0x0001, MOD_CTRL = 0x0002;
    const int HK_TOGGLE = 1, HK_ADD = 2;

    // State
    List<TodoItem> todos = new List<TodoItem>();
    Panel listPanel;
    TextBox inputBox;
    Button addBtn;
    Label titleBar;
    bool collapsed = false;
    int collapsedH = 40;
    int expandedH = 380;
    string dataFile = "todos.json";

    class TodoItem
    {
        public string Text { get; set; }
        public bool Done { get; set; }
        public DateTime Added { get; set; }
    }

    public TodoOverlay()
    {
        Width = 280; Height = collapsedH;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.FromArgb(30, 30, 40);
        TransparencyKey = Color.Fuchsia;

        var scr = Screen.PrimaryScreen.WorkingArea;
        Left = scr.Width - 290;
        Top = scr.Height - 420;

        int ex = GetWindowLong(Handle, GWL_EXSTYLE);
        SetWindowLong(Handle, GWL_EXSTYLE, ex | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW);

        BuildUI();
        LoadTodos();
        RenderList();

        var animTimer = new Timer { Interval = 20 };
        animTimer.Tick += AnimateHeight;
        animTimer.Start();

        RegisterHotKey(Handle, HK_TOGGLE, MOD_ALT, (uint)Keys.T);
        RegisterHotKey(Handle, HK_ADD, MOD_CTRL | MOD_ALT, (uint)Keys.T);

        // Poll input since WS_EX_TRANSPARENT blocks events
        var pollTimer = new Timer { Interval = 50 };
        pollTimer.Tick += PollMouse;
        pollTimer.Start();
    }

    void BuildUI()
    {
        Padding = new Padding(2);

        // Title bar
        titleBar = new Label
        {
            Text = "📋 待办",
            Font = new Font("Microsoft YaHei", 12, FontStyle.Bold),
            ForeColor = Color.FromArgb(200, 200, 220),
            BackColor = Color.FromArgb(40, 40, 55),
            Width = Width - 10,
            Height = 34,
            TextAlign = ContentAlignment.MiddleCenter,
            Cursor = Cursors.Hand,
        };
        titleBar.Top = 4; titleBar.Left = 4;

        // Input
        inputBox = new TextBox
        {
            Font = new Font("Microsoft YaHei", 11),
            BackColor = Color.FromArgb(50, 50, 65),
            ForeColor = Color.White,
            BorderStyle = BorderStyle.None,
            Width = Width - 70,
            Height = 30,
        };
        inputBox.Top = 42; inputBox.Left = 6;
        inputBox.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) AddTodo(); };

        addBtn = new Button
        {
            Text = "+",
            Font = new Font("Arial", 14, FontStyle.Bold),
            FlatStyle = FlatStyle.Flat,
            BackColor = Color.FromArgb(34, 197, 94),
            ForeColor = Color.White,
            Width = 42,
            Height = 30,
        };
        addBtn.Top = 42; addBtn.Left = Width - 54;
        addBtn.FlatAppearance.BorderSize = 0;
        addBtn.Click += (s, e) => AddTodo();

        // List panel
        listPanel = new Panel
        {
            Top = 78,
            Left = 4,
            Width = Width - 14,
            Height = expandedH - 86,
            AutoScroll = true,
            BackColor = Color.Transparent,
        };

        Controls.Add(titleBar);
        Controls.Add(inputBox);
        Controls.Add(addBtn);
        Controls.Add(listPanel);
    }

    void AddTodo()
    {
        var text = inputBox.Text.Trim();
        if (string.IsNullOrEmpty(text)) return;
        todos.Add(new TodoItem { Text = text, Done = false, Added = DateTime.Now });
        inputBox.Text = "";
        RenderList();
        SaveTodos();
        if (collapsed) ToggleExpand();
    }

    void ToggleTodo(int idx)
    {
        if (idx < 0 || idx >= todos.Count) return;
        todos[idx].Done = !todos[idx].Done;
        RenderList();
        SaveTodos();
    }

    void DeleteTodo(int idx)
    {
        if (idx < 0 || idx >= todos.Count) return;
        todos.RemoveAt(idx);
        RenderList();
        SaveTodos();
    }

    void ToggleExpand()
    {
        collapsed = !collapsed;
    }

    void RenderList()
    {
        listPanel.Controls.Clear();
        int y = 2;
        for (int i = 0; i < todos.Count; i++)
        {
            var t = todos[i];
            // Checkbox
            var cb = new CheckBox
            {
                Text = t.Text,
                Checked = t.Done,
                Font = new Font("Microsoft YaHei", 10, t.Done ? FontStyle.Strikeout : FontStyle.Regular),
                ForeColor = t.Done ? Color.FromArgb(120, 120, 140) : Color.FromArgb(220, 220, 240),
                Width = listPanel.Width - 40,
                Height = 22,
                Top = y,
                Left = 4,
            };
            int idx = i;
            cb.CheckedChanged += (s, e) => ToggleTodo(idx);

            // Delete X
            var del = new Label
            {
                Text = "✕",
                Font = new Font("Arial", 9),
                ForeColor = Color.FromArgb(180, 60, 60),
                Width = 20, Height = 20,
                Top = y + 2,
                Left = listPanel.Width - 28,
                Cursor = Cursors.Hand,
                TextAlign = ContentAlignment.MiddleCenter,
            };
            del.Click += (s, e) => DeleteTodo(idx);

            listPanel.Controls.Add(cb);
            listPanel.Controls.Add(del);
            y += 24;
        }
    }

    // Animation
    int targetH = 40;
    void AnimateHeight(object sender, EventArgs e)
    {
        targetH = collapsed ? collapsedH : expandedH;
        if (Height == targetH && listPanel.Visible == !collapsed) return;
        listPanel.Visible = !collapsed;
        inputBox.Visible = !collapsed;
        addBtn.Visible = !collapsed;
        int delta = (targetH - Height) / 4;
        if (Math.Abs(delta) < 2) delta = Math.Sign(targetH - Height) * 2;
        Height = Math.Max(collapsedH, Math.Min(expandedH, Height + delta));
        if (Height == targetH)
        {
            listPanel.Visible = !collapsed;
            inputBox.Visible = !collapsed;
            addBtn.Visible = !collapsed;
        }
    }

    // Poll mouse for interaction (window is permanently WS_EX_TRANSPARENT)
    bool wasLDown = false;
    Point dragOffset;
    bool dragging = false;

    void PollMouse(object sender, EventArgs e)
    {
        bool lDown = (GetAsyncKeyState(0x01) & 0x8000) != 0;
        var cp = Cursor.Position;
        var inTitle = cp.X >= Left && cp.X < Right && cp.Y >= Top && cp.Y < Top + 40;

        if (lDown && !wasLDown && inTitle)
        {
            dragging = true;
            dragOffset = new Point(cp.X - Left, cp.Y - Top);
        }
        if (dragging && lDown)
            Location = new Point(cp.X - dragOffset.X, cp.Y - dragOffset.Y);
        if (!lDown && wasLDown && dragging)
            dragging = false;

        // Double-click title to toggle
        // (handled via title label double-click)

        wasLDown = lDown;
    }

    [DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int vk);

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == WM_HOTKEY)
        {
            switch (m.WParam.ToInt32())
            {
                case HK_TOGGLE: ToggleExpand(); break;
                case HK_ADD:
                    ToggleExpand();
                    if (collapsed) ToggleExpand();
                    BeginInvoke(new Action(() => inputBox.Focus()));
                    break;
            }
        }
        base.WndProc(ref m);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        UnregisterHotKey(Handle, HK_TOGGLE);
        UnregisterHotKey(Handle, HK_ADD);
        base.OnFormClosed(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Color.Fuchsia);

        // Main panel background
        using (var brush = new SolidBrush(Color.FromArgb(30, 30, 40)))
        {
            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = RoundRect(rect, 12))
            {
                g.FillPath(brush, path);
                using (var pen = new Pen(Color.FromArgb(60, 60, 80), 1))
                    g.DrawPath(pen, path);
            }
        }
    }

    static GraphicsPath RoundRect(Rectangle r, int radius)
    {
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, radius, radius, 180, 90);
        p.AddArc(r.Right - radius, r.Y, radius, radius, 270, 90);
        p.AddArc(r.Right - radius, r.Bottom - radius, radius, radius, 0, 90);
        p.AddArc(r.X, r.Bottom - radius, radius, radius, 90, 90);
        p.CloseFigure();
        return p;
    }

    // Persistence
    JavaScriptSerializer jss = new JavaScriptSerializer();
    void SaveTodos()
    {
        try
        {
            File.WriteAllText(dataFile, jss.Serialize(todos));
        }
        catch { }
    }

    void LoadTodos()
    {
        try
        {
            if (File.Exists(dataFile))
            {
                var json = File.ReadAllText(dataFile);
                todos = jss.Deserialize<List<TodoItem>>(json) ?? new List<TodoItem>();
            }
        }
        catch { todos = new List<TodoItem>(); }
    }

    [STAThread]
    public static void Main()
    {
        Application.EnableVisualStyles();
        Application.Run(new TodoOverlay());
    }
}

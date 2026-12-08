using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

internal sealed partial class MainForm : PaperWindow
{
    private const int WelcomeStep = -1;
    private readonly Panel rail = new BufferedPaperPanel();
    private readonly Panel workspace = new BufferedPaperPanel();
    private readonly Panel header = new BufferedPaperPanel();
    private readonly Panel pageHost = new BufferedPaperPanel();
    private readonly Panel footerHost = new BufferedPaperPanel();
    private readonly Dictionary<int, StepView> stepViews = new Dictionary<int, StepView>();
    private StepView activeView;
    private Panel page { get { return activeView.Body; } }
    private Panel pageFooter { get { return activeView.Footer; } }
    private readonly RowStyle footerRow;
    private Panel startTransition;
    private readonly Panel brandMark = new Panel();
    private readonly FlowLayoutPanel windowActions = ActionRow();
    private readonly ToolTip windowTips = new ToolTip();
    private readonly PaperButton[] railSteps = new PaperButton[4];
    private PaperButton presetsButton;
    private PaperButton animationsButton;
    private readonly Label brand;
    private readonly Label heading;
    private readonly Label subtitle;
    private readonly Panel headingRule;
    private readonly List<string> files = new List<string>();
    private readonly Font headingFont = PaperTheme.Serif(26f, FontStyle.Bold);
    private readonly Font brandFont = PaperTheme.SharedFont("Segoe UI Semibold", 11f, FontStyle.Regular);
    private readonly Font bodyFont = PaperTheme.Sans(12f, FontStyle.Regular);
    private readonly Font sectionFont = PaperTheme.Serif(15f, FontStyle.Bold);
    private readonly Font navigationFont = PaperTheme.Sans(11f, FontStyle.Regular);
    private readonly Font buttonFont = PaperTheme.Sans(10.5f, FontStyle.Regular);
    private readonly Font primaryFont = PaperTheme.Sans(10.5f, FontStyle.Bold);
    private readonly Font smallFont = PaperTheme.Sans(10.5f, FontStyle.Regular);
    private readonly Font fieldLabelFont = PaperTheme.Sans(10.5f, FontStyle.Bold);
    private readonly float scale;
    private readonly string motionPreferencePath;
    private bool animationsEnabled;

    private bool? computerUse;
    private bool? humanize;
    private bool autosubmit;
    private string material = "";
    private string instructions = "";
    private string answer = "";
    private string sessionId;
    private string cli;
    private string lastStatus;
    private bool cliChecked;
    private bool cliChecking;
    private bool? cliSignedIn;
    private bool desktopDetected;
    private Label codexReadiness;
    private bool closing;
    private int currentStep;
    private CancellationTokenSource running;
    private Label status;
    private Label attachmentTitle;
    private Panel attachmentList;
    private RichTextBox writingEditor;
    private Button nextButton;
    private Button runButton;
    private Button cancelButton;
    private Button desktopRunButton;
    private Button followUpButton;
    private Button tryAnywayButton;
    private Button copyAnswerButton;
    private RichTextBox answerBox;
    private string humanizedBatch = "";
    private string loadedDraftBatch = "";
    private string draftBatchPath;
    private TextBox followUpBox;
    private Label followUpHint;
    private Panel followUpInput;
    private readonly PaperButton maximizeButton;

    private sealed class StepView
    {
        public readonly Panel Body = new BufferedPaperPanel { Dock = DockStyle.Fill };
        public readonly Panel Footer = new BufferedPaperPanel { Dock = DockStyle.Fill };
        public string Title;
        public string Description;
        public Control Focus;
        public IButtonControl DefaultButton;
        public Action Refresh;

        public void Dispose()
        {
            Body.Dispose();
            Footer.Dispose();
        }
    }

    public MainForm()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "AssignmentDesk"))
    {
    }

    internal MainForm(string settingsDirectory)
    {
        presets = new PresetStore(settingsDirectory);
        motionPreferencePath = Path.Combine(settingsDirectory, "animations.txt");
        animationsEnabled = ReadMotionPreference();
        using (var graphics = Graphics.FromHwnd(IntPtr.Zero))
            scale = graphics.DpiX / 96f;

        Text = "Assignment Desk";
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = PaperTheme.Paper;
        ForeColor = PaperTheme.Ink;
        Font = smallFont;

        Rectangle workArea = Screen.FromPoint(Cursor.Position).WorkingArea;
        int width = Math.Min(Px(1158), Math.Max(Px(650), workArea.Width - Px(44)));
        int height = Math.Min(Px(646), Math.Max(Px(475), workArea.Height - Px(66)));
        ResizeEdge = Px(6);
        MinimumSize = new Size(Math.Min(Px(880), width), Math.Min(Px(584), height));
        Size = new Size(width, height);

        rail.Dock = DockStyle.Left;
        rail.Width = Px(274);
        rail.BackColor = PaperTheme.Rail;
        rail.Controls.Add(Rule(PaperTheme.Line, DockStyle.Right));
        workspace.Dock = DockStyle.Fill;
        Controls.Add(workspace);
        Controls.Add(rail);

        brand = LabelFor("Assignment Desk", brandFont, PaperTheme.Ink);
        brand.Dock = DockStyle.None;
        brand.AutoEllipsis = true;
        InitializeRail();

        heading = LabelFor("", headingFont, PaperTheme.Ink);
        heading.AccessibleRole = AccessibleRole.StaticText;
        subtitle = LabelFor("", PaperTheme.Sans(11.25f, FontStyle.Regular), PaperTheme.Muted);
        heading.Dock = DockStyle.None;
        subtitle.Dock = DockStyle.None;
        headingRule = Rule(PaperTheme.Line, DockStyle.None);
        header.Controls.AddRange(new Control[] { heading, headingRule, subtitle });
        header.Resize += (sender, e) => ArrangeHeading();

        foreach (Panel panel in new[] { header, pageHost, footerHost })
        {
            panel.Dock = DockStyle.Fill;
            panel.Margin = Padding.Empty;
        }

        footerRow = Fixed(62);
        var contents = Rows(workspace, Fixed(104), FillRow(), footerRow);
        contents.Controls.Add(header, 0, 0);
        contents.Controls.Add(pageHost, 0, 1);
        contents.Controls.Add(footerHost, 0, 2);

        windowActions.Dock = DockStyle.None;
        windowActions.Size = new Size(Px(114), Px(34));
        windowActions.BackColor = PaperTheme.Paper;
        windowActions.TabIndex = 3;
        AddWindowButton("Minimize", PaperIcon.Minimize, Minimize);
        maximizeButton = AddWindowButton("Maximize", PaperIcon.Maximize, ToggleMaximized);
        AddWindowButton("Close", PaperIcon.Close, Close);
        header.Controls.Add(windowActions);

        EnableWindowDrag(header, heading, headingRule, brand, brandMark);

        Resize += (sender, e) => ArrangeShell();
        ArrangeShell();
        RenderStep(WelcomeStep);
        if (animationsEnabled)
            PrepareLaunchAnimation();
        Shown += (sender, e) => DetectCli();
        Activated += (sender, e) =>
        {
            if (cliChecked && running == null)
                DetectCli();
        };
    }

    private void InitializeRail()
    {
        brandMark.SetBounds(Px(23), Px(27), Px(30), Px(30));
        brandMark.Paint += (sender, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using (var shape = PaperTheme.RoundedRectangle(brandMark.ClientRectangle, Px(7)))
            using (var fill = new SolidBrush(PaperTheme.Selection))
                e.Graphics.FillPath(fill, shape);
            var glyph = Rectangle.Inflate(brandMark.ClientRectangle, -Px(6), -Px(6));
            PaperGlyph.Draw(e.Graphics, glyph, PaperIcon.Document, PaperTheme.AccentDark);
        };
        rail.Controls.Add(brandMark);
        rail.Controls.Add(brand);

        var signature = Rule(PaperTheme.Line, DockStyle.None);
        signature.SetBounds(Px(27), rail.Height - Px(79), rail.Width - Px(47), Px(1));
        signature.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        rail.Controls.Add(signature);
        rail.Resize += (sender, e) => signature.Visible = rail.ClientSize.Height >= Px(502);

        var tagline = LabelFor("For students, by a student", PaperTheme.Serif(9.5f, FontStyle.Italic), PaperTheme.Muted);
        tagline.Dock = DockStyle.None;
        tagline.SetBounds(Px(27), rail.Height - Px(58), rail.Width - Px(28), Px(24));
        tagline.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        rail.Resize += (sender, e) => tagline.Visible = rail.ClientSize.Height >= Px(502);
        rail.Controls.Add(tagline);

        codexReadiness = LabelFor("Checking Codex…", PaperTheme.Sans(9f, FontStyle.Bold), PaperTheme.Muted);
        codexReadiness.Dock = DockStyle.None;
        codexReadiness.SetBounds(Px(27), rail.Height - Px(31), rail.Width - Px(83), Px(20));
        codexReadiness.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Bottom;
        rail.Controls.Add(codexReadiness);

        Version version = typeof(MainForm).Assembly.GetName().Version;
        string versionText = "v" + version.ToString(version.Revision == 0 ? 3 : 4);
        var release = LabelFor(versionText, PaperTheme.Sans(9f, FontStyle.Regular), PaperTheme.Muted);
        release.Dock = DockStyle.None;
        release.TextAlign = ContentAlignment.MiddleRight;
        release.AccessibleName = "Assignment Desk " + versionText;
        release.SetBounds(rail.Width - Px(77), rail.Height - Px(31), Px(57), Px(20));
        release.Anchor = AnchorStyles.Right | AnchorStyles.Bottom;
        rail.Controls.Add(release);

        var divider = Rule(PaperTheme.Line, DockStyle.None);
        divider.SetBounds(Px(23), Px(78), rail.Width - Px(43), Px(1));
        divider.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        rail.Controls.Add(divider);

        var setupDivider = Rule(PaperTheme.Line, DockStyle.None);
        setupDivider.SetBounds(Px(27), Px(288), rail.Width - Px(47), Px(1));
        setupDivider.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
        rail.Controls.Add(setupDivider);

        string[] names = { "Computer Use", "Assignment", "Writing options", "Run & review", "Presets", "Codex setup" };
        PaperIcon[] icons = { PaperIcon.Computer, PaperIcon.Document, PaperIcon.Pencil, PaperIcon.Play,
            PaperIcon.Bookmark, PaperIcon.Gear };
        for (int i = 0; i < names.Length; i++)
        {
            int step = i;
            var button = new PaperButton(names[i], PaperButtonStyle.Nav, icons[i])
            {
                Font = navigationFont,
                BackColor = PaperTheme.Rail,
                AccessibleName = names[i]
            };
            int top = i < railSteps.Length ? 100 + i * 45 : 301 + (i - railSteps.Length) * 44;
            button.SetBounds(Px(13), Px(top), rail.Width - Px(26), Px(40));
            button.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            if (i < railSteps.Length)
            {
                railSteps[i] = button;
                button.Click += (sender, e) => ShowSidebarStep(step);
            }
            else if (i == railSteps.Length)
            {
                presetsButton = button;
                windowTips.SetToolTip(button, "Presets (Ctrl+Shift+P)");
                button.Click += (sender, e) => ShowPresets(false);
            }
            else
            {
                button.Click += (sender, e) => ShowSetup();
            }
            rail.Controls.Add(button);
        }

        animationsButton = new PaperButton("", PaperButtonStyle.Nav, PaperIcon.Play)
        {
            Font = navigationFont,
            BackColor = PaperTheme.Rail,
            Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right
        };
        animationsButton.SetBounds(Px(13), Px(389), rail.Width - Px(26), Px(39));
        animationsButton.Click += (sender, e) => ToggleAnimations();
        UpdateAnimationsButton();
        rail.Controls.Add(animationsButton);
    }

    private void ArrangeShell()
    {
        bool maximized = WindowState == FormWindowState.Maximized;
        Padding = maximized ? Padding.Empty : new Padding(ResizeEdge);
        maximizeButton.Glyph = maximized ? PaperIcon.Restore : PaperIcon.Maximize;
        string windowAction = maximized ? "Restore down" : "Maximize";
        if (maximizeButton.AccessibleName != windowAction)
        {
            maximizeButton.AccessibleName = windowAction;
            windowTips.SetToolTip(maximizeButton, windowAction);
        }
        bool compact = ClientSize.Width < Px(1025);
        rail.Width = Px(compact ? 204 : 232);
        workspace.Padding = compact
            ? new Padding(Px(25), Px(20), Px(25), Px(13))
            : new Padding(Px(34), Px(20), Px(34), Px(13));
        int brandLeft = Px(57);
        brand.SetBounds(brandLeft, Px(29), rail.Width - brandLeft - Px(8), Px(30));
        ArrangeHeading();
    }

    private void ArrangeHeading()
    {
        int width = header.ClientSize.Width;
        windowActions.Location = new Point(Math.Max(0, width - windowActions.Width), 0);
        heading.SetBounds(0, 0, Math.Max(0, width - windowActions.Width - Px(10)), Px(47));
        subtitle.SetBounds(0, Px(44), width, Px(37));
        headingRule.SetBounds(0, Px(87), width, Px(1));
    }

    private PaperButton AddWindowButton(string name, PaperIcon icon, Action action)
    {
        var button = new PaperButton("", PaperButtonStyle.Quiet, icon)
        {
            Size = new Size(Px(38), Px(34)),
            Margin = Padding.Empty,
            AccessibleName = name,
            Cursor = Cursors.Default
        };
        button.Click += (sender, e) => action();
        windowTips.SetToolTip(button, name);
        windowActions.Controls.Add(button);
        return button;
    }

    private void RenderStep(int step)
    {
        if (running != null)
            return;

        AcceptButton = null;
        var layout = pageHost.Parent;
        layout.SuspendLayout();
        pageHost.SuspendLayout();
        footerHost.SuspendLayout();
        try
        {
            ReplaceStepContent(step);
        }
        finally
        {
            pageHost.ResumeLayout();
            footerHost.ResumeLayout();
            layout.ResumeLayout();
        }
        UpdateNavigation();
        AcceptButton = activeView.DefaultButton;
        if (activeView.Focus != null)
            ActiveControl = activeView.Focus;
    }

    private void ReplaceStepContent(int step)
    {
        var previous = activeView;
        int previousStep = currentStep;
        currentStep = step;
        UpdateCodexReadiness();
        bool hasFooter = step >= 0;
        footerHost.Visible = hasFooter;
        footerRow.Height = hasFooter ? Px(62) : 0;

        if (!stepViews.TryGetValue(step, out activeView))
        {
            activeView = new StepView();
            stepViews.Add(step, activeView);
            page.Size = pageHost.ClientSize;
            pageFooter.Size = new Size(footerHost.ClientSize.Width, Px(62));
            page.Visible = false;
            pageFooter.Visible = false;
            page.SuspendLayout();
            pageFooter.SuspendLayout();
            pageHost.Controls.Add(page);
            footerHost.Controls.Add(pageFooter);
            pageFooter.Controls.Add(Rule(PaperTheme.Line, DockStyle.Top));
            try { BuildStepView(step); }
            finally
            {
                page.ResumeLayout(false);
                pageFooter.ResumeLayout(false);
            }
        }
        if (activeView.Refresh != null)
            activeView.Refresh();
        heading.Text = activeView.Title;
        subtitle.Text = activeView.Description;

        page.BringToFront();
        pageFooter.BringToFront();
        page.Show();
        pageFooter.Show();
        if (previous != null && previous != activeView)
        {
            previous.Body.Hide();
            previous.Footer.Hide();
            StepView cached;
            if (!stepViews.TryGetValue(previousStep, out cached) || cached != previous)
                previous.Dispose();
        }
    }

    private void BuildStepView(int step)
    {
        switch (step)
        {
            case WelcomeStep:
                ShowWelcomeStep();
                break;
            case 0:
                ShowComputerStep();
                break;
            case 1:
                ShowAssignmentStep();
                break;
            case 2:
                ShowWritingStep();
                break;
            default:
                ShowReviewStep();
                break;
        }
    }

    private void ShowWelcomeStep()
    {
        Heading("Start an assignment", "Set up your assignment for Codex, or start with a preset you’ve saved.");
        var rows = Rows(page, Fixed(58), Fixed(155), FillRow());
        var actions = ActionRow();
        var start = AddRowButton(actions, "Get started", 148, true, PaperIcon.ArrowRight, () => ShowStep(0));
        AddRowButton(actions, "Browse presets", 146, false, PaperIcon.Bookmark, () => ShowPresets(false));
        rows.Controls.Add(actions, 0, 0);
        rows.Controls.Add(CreateWorkflowGuide(), 0, 1);
        activeView.DefaultButton = start;
        activeView.Focus = start;
    }

    private void ShowSidebarStep(int step)
    {
        if (startTransition == null && currentStep != step)
            RenderStep(step);
    }

    private void ShowStep(int step)
    {
        if (startTransition != null || running != null || currentStep == step)
            return;
        if (!animationsEnabled)
        {
            RenderStep(step);
            return;
        }

        const int coverTime = 365;
        const int holdTime = 45;
        const int revealTime = 390;
        int direction = step > currentStep ? 1 : -1;
        double offset = direction;
        bool showingNext = false;
        Bitmap previous = CaptureDesk();
        Bitmap next = null;
        var cover = AddAnimationCover("PageTransition");
        var sheet = new Bitmap(previous.Width, previous.Height);
        using (var graphics = Graphics.FromImage(sheet))
            DrawPageTurn(graphics, new Rectangle(Point.Empty, sheet.Size));
        cover.Disposed += (sender, e) =>
        {
            previous.Dispose();
            if (next != null)
                next.Dispose();
            sheet.Dispose();
        };
        cover.Paint += (sender, e) =>
        {
            Rectangle surface = cover.ClientRectangle;
            Rectangle sheetBounds = surface;
            sheetBounds.Offset((int)Math.Round(surface.Width * offset), 0);
            Rectangle exposed = offset >= 0
                ? Rectangle.FromLTRB(0, 0, sheetBounds.Left, surface.Bottom)
                : Rectangle.FromLTRB(sheetBounds.Right, 0, surface.Right, surface.Bottom);
            if (exposed.Width > 0)
            {
                var state = e.Graphics.Save();
                e.Graphics.SetClip(exposed, System.Drawing.Drawing2D.CombineMode.Intersect);
                DrawCapturedDesk(e.Graphics, showingNext ? next : previous, surface);
                e.Graphics.Restore(state);
            }
            DrawCapturedDesk(e.Graphics, sheet, sheetBounds);
        };

        // Lay out the destination behind the cover before capturing it.
        RenderStep(step);
        next = CaptureDesk(cover);
        AnimateCover(cover, coverTime + holdTime + revealTime, elapsed =>
        {
            offset = direction * (elapsed < coverTime
                ? 1 - SmoothMotion(elapsed / (double)coverTime)
                : -SmoothMotion((elapsed - coverTime - holdTime) / (double)revealTime));
            showingNext = elapsed >= coverTime;
        });
    }

    private void PrepareLaunchAnimation()
    {
        const int openingTime = 1320;
        const int holdTime = 300;
        const int liftTime = 780;
        var cover = AddAnimationCover("LaunchTransition");
        Bitmap welcome = null;
        double progress = 0;
        double lift = 0;
        cover.Disposed += (sender, e) => { if (welcome != null) welcome.Dispose(); };
        cover.Paint += (sender, e) =>
        {
            Rectangle surface = cover.ClientRectangle;
            if (lift > 0)
                DrawCapturedDesk(e.Graphics, welcome, surface);
            e.Graphics.TranslateTransform(0, -(int)Math.Round(surface.Height * lift));
            DrawLaunchAnimation(e.Graphics, surface, progress);
        };
        Shown += (sender, e) =>
        {
            welcome = CaptureDesk(cover);
            AnimateCover(cover, openingTime + holdTime + liftTime, elapsed =>
            {
                progress = SmoothMotion(elapsed / (double)openingTime);
                lift = SmoothMotion((elapsed - openingTime - holdTime) / (double)liftTime);
            });
        };
    }

    private Bitmap CaptureDesk(Control excluded = null)
    {
        var scene = new Bitmap(Math.Max(1, ClientSize.Width), Math.Max(1, ClientSize.Height));
        using (var graphics = Graphics.FromImage(scene))
            graphics.Clear(BackColor);
        for (int i = Controls.Count - 1; i >= 0; i--)
        {
            Control child = Controls[i];
            if (child != excluded && child.Visible && child.Width > 0 && child.Height > 0)
                child.DrawToBitmap(scene, child.Bounds);
        }
        return scene;
    }

    private static void DrawCapturedDesk(Graphics graphics, Bitmap scene, Rectangle surface)
    {
        if (scene.Size == surface.Size)
            graphics.DrawImageUnscaled(scene, surface.Location);
        else
            graphics.DrawImage(scene, surface);
    }

    private Panel AddAnimationCover(string name)
    {
        var cover = new AnimationPaperPanel
        {
            Name = name,
            BackColor = PaperTheme.Paper,
            TabStop = false,
            Bounds = ClientRectangle,
            Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
        };
        startTransition = cover;
        cover.Disposed += (sender, e) => startTransition = null;
        Controls.Add(cover);
        cover.BringToFront();
        return cover;
    }

    private static void AnimateCover(Panel cover, int duration, Action<long> frame)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        int pending = 0;
        bool finalFramePainted = false;
        Action paintFrame = () =>
        {
            try
            {
                if (cover.IsDisposed)
                    return;
                if (finalFramePainted)
                {
                    cover.Dispose();
                    return;
                }
                long elapsed = Math.Min(duration, clock.ElapsedMilliseconds);
                frame(elapsed);
                cover.Invalidate();
                cover.Update();
                finalFramePainted = elapsed >= duration;
            }
            finally { Interlocked.Exchange(ref pending, 0); }
        };
        var animation = new System.Threading.Timer(state =>
        {
            if (Interlocked.Exchange(ref pending, 1) != 0)
                return;
            try { cover.BeginInvoke(paintFrame); }
            catch (InvalidOperationException) { Interlocked.Exchange(ref pending, 0); }
        }, null, Timeout.Infinite, Timeout.Infinite);
        cover.Disposed += (sender, e) => animation.Dispose();
        animation.Change(0, 10);
    }

    protected override bool ProcessCmdKey(ref Message message, Keys keyData)
    {
        if (startTransition != null && keyData == Keys.Escape)
        {
            startTransition.Dispose();
            return true;
        }
        if (keyData == (Keys.Control | Keys.Shift | Keys.P))
        {
            ShowPresets(false);
            return true;
        }
        if (startTransition != null && keyData == Keys.Enter)
            return true;
        return base.ProcessCmdKey(ref message, keyData);
    }

    private bool ReadMotionPreference()
    {
        try { return File.ReadAllText(motionPreferencePath).Trim() != "off"; }
        catch (IOException) { return true; }
        catch (UnauthorizedAccessException) { return true; }
    }

    private void ToggleAnimations()
    {
        bool enabled = !animationsEnabled;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(motionPreferencePath));
            File.WriteAllText(motionPreferencePath, enabled ? "on" : "off");
        }
        catch (IOException)
        {
            MessageBox.Show(this, "The animation preference could not be saved.", "Animations",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (UnauthorizedAccessException)
        {
            MessageBox.Show(this, "The animation preference could not be saved.", "Animations",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        animationsEnabled = enabled;
        UpdateAnimationsButton();
    }

    private void UpdateAnimationsButton()
    {
        animationsButton.Text = animationsEnabled ? "Animations: On" : "Animations: Off";
        windowTips.SetToolTip(animationsButton, "Toggle the opening animation and page turns. Press Esc to skip one.");
    }

    private void DrawLaunchAnimation(Graphics graphics, Rectangle bounds, double progress)
    {
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using (var paper = new SolidBrush(PaperTheme.Paper))
            graphics.FillRectangle(paper, bounds);
        int middle = bounds.Width / 2;
        int gap = (int)Math.Round(middle * 0.81 * progress);
        using (var left = new SolidBrush(PaperTheme.Rail))
        using (var right = new SolidBrush(PaperTheme.Selection))
        using (var ink = new Pen(PaperTheme.Line, Px(1)))
        {
            graphics.FillRectangle(left, 0, 0, middle - gap, bounds.Height);
            graphics.FillRectangle(right, middle + gap, 0, bounds.Width - middle - gap, bounds.Height);
            for (int y = Px(24); y < bounds.Height; y += Px(24))
            {
                graphics.DrawLine(ink, 0, y, middle - gap, y);
                graphics.DrawLine(ink, middle + gap, y, bounds.Width, y);
            }
        }

        int iconTop = bounds.Height / 2 - Px(88) + (int)(Px(22) * (1 - progress));
        int alpha = (int)(255 * progress);
        PaperGlyph.Draw(graphics, new Rectangle(middle - Px(32), iconTop, Px(64), Px(64)),
            PaperIcon.Document, Color.FromArgb(alpha, PaperTheme.Accent));
        int titleAlpha = (int)(255 * SmoothMotion((progress - 0.35) / 0.65));
        using (var title = new SolidBrush(Color.FromArgb(titleAlpha, PaperTheme.Ink)))
        using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            graphics.DrawString("Assignment Desk", headingFont, title,
                new RectangleF(0, iconTop + Px(78), bounds.Width, Px(74)), format);
    }

    private static double SmoothMotion(double time)
    {
        double value = Math.Max(0, Math.Min(1, time));
        return value * value * (3 - 2 * value);
    }

    private void DrawPageTurn(Graphics graphics, Rectangle bounds)
    {
        graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        int centerX = bounds.Width / 2;
        int centerY = bounds.Height / 2;

        using (var paper = new SolidBrush(PaperTheme.Paper))
            graphics.FillRectangle(paper, bounds);
        using (var binding = new SolidBrush(PaperTheme.Selection))
        using (var rule = new Pen(PaperTheme.Line, Px(1)))
        using (var edge = new SolidBrush(PaperTheme.Accent))
        {
            graphics.FillRectangle(binding, 0, 0, Px(24), bounds.Height);
            graphics.FillRectangle(edge, bounds.Width - Px(5), 0, Px(5), bounds.Height);
            for (int y = centerY - Px(80); y <= centerY + Px(80); y += Px(20))
                graphics.DrawLine(rule, Px(24), y, bounds.Width, y);
        }

        using (var brush = new SolidBrush(PaperTheme.Selection))
            graphics.FillEllipse(brush, new Rectangle(centerX - Px(54), centerY - Px(54), Px(108), Px(108)));
        PaperGlyph.Draw(graphics, new Rectangle(centerX - Px(30), centerY - Px(30), Px(60), Px(60)),
            PaperIcon.Check, PaperTheme.Accent);
    }

    private void ShowComputerStep()
    {
        Heading("Computer Use", "Choose how Codex should work, or load a saved setup from Presets.");
        var rows = Rows(page, Fixed(104), FillRow());
        var desktop = ChoiceButton("Work in my apps", "Use an open browser tab or a desktop app.",
            PaperIcon.Computer, computerUse == true, () => ChooseComputerUse(true));
        var written = ChoiceButton("Written answers", "Use the questions or files I share here.",
            PaperIcon.Document, computerUse == false, () => ChooseComputerUse(false));
        AddChoices(rows, 0, desktop, written, 104, 80);
        AddFooterButton("Back", 0, 96, false, PaperIcon.None, () => ShowStep(WelcomeStep));
        var view = activeView;
        view.Refresh = () =>
        {
            desktop.Selected = computerUse == true;
            written.Selected = computerUse == false;
            view.Focus = computerUse == false ? written : desktop;
        };
    }

    private PaperFrame CreateWorkflowGuide()
    {
        var guide = new PaperFrame(PaperTheme.Rail, PaperTheme.Line)
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Padding = new Padding(Px(19), Px(11), Px(19), Px(11))
        };
        var content = Rows(guide, Fixed(31), Fixed(1), FillRow());
        content.Controls.Add(LabelFor("How it works", sectionFont, PaperTheme.Ink), 0, 0);
        content.Controls.Add(Rule(PaperTheme.Line, DockStyle.Fill), 0, 1);

        var steps = Table(3, 1);
        steps.RowStyles.Add(FillRow());
        content.Controls.Add(steps, 0, 2);
        string[] titles = { "Choose a work mode", "Add your assignment", "Review the prompt" };
        string[] details = {
            "Get written answers or have Codex work in your apps.",
            "Share a link, questions, or files and set your writing preferences.",
            "Check what Codex will receive before you send it."
        };
        for (int i = 0; i < titles.Length; i++)
        {
            steps.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f / titles.Length));
            var column = Table(1, 2);
            column.Margin = new Padding(0, Px(6), Px(12), 0);
            column.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            column.RowStyles.Add(Fixed(28));
            column.RowStyles.Add(FillRow());
            column.Controls.Add(LabelFor(titles[i], fieldLabelFont, PaperTheme.Ink), 0, 0);
            var detail = LabelFor(details[i], smallFont, PaperTheme.Muted);
            detail.TextAlign = ContentAlignment.TopLeft;
            column.Controls.Add(detail, 0, 1);
            steps.Controls.Add(column, i, 0);
        }
        return guide;
    }

    private void ShowAssignmentStep()
    {
        Heading("Assignment", "");

        var rows = Rows(page, Fixed(25), FillRow(), Fixed(14), Fixed(155), Fixed(15));
        rows.Controls.Add(LabelFor("Assignment details", fieldLabelFont, PaperTheme.Ink), 0, 0);
        RichTextBox assignmentBox;
        rows.Controls.Add(Editor(material, false, "Assignment link, questions, or description", bodyFont, out assignmentBox), 0, 1);
        assignmentBox.TextChanged += (sender, e) =>
        {
            material = assignmentBox.Text;
            ClearResult();
            UpdateAssignmentNext();
        };

        rows.Controls.Add(CreateAttachments(), 0, 3);
        AddFooterButton("Back", 0, 96, false, PaperIcon.None, () => ShowStep(0));
        nextButton = AddFooterButton("Continue", 0, 148, true, PaperIcon.ArrowRight, () => ShowStep(2), true);
        activeView.DefaultButton = nextButton;
        activeView.Focus = assignmentBox;
        activeView.Refresh = () =>
        {
            activeView.Description = computerUse == true
                ? "Paste a link or the questions, attach files, or describe the open tab."
                : "Paste a link or the questions, or attach the assignment files.";
            UpdateAssignmentNext();
        };
    }

    private PaperFrame CreateAttachments()
    {
        var frame = new PaperFrame(PaperTheme.Field, PaperTheme.Line)
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Padding = new Padding(Px(16), Px(4), Px(14), Px(6))
        };
        var rows = Rows(frame, Fixed(48), Fixed(1), FillRow());
        var titleRow = Columns(Px(126));
        attachmentTitle = LabelFor("Attachments", fieldLabelFont, PaperTheme.Ink);
        titleRow.Controls.Add(attachmentTitle, 0, 0);

        var attach = ActionButton("Attach files", false, PaperIcon.Clip, SelectFiles);
        attach.ForeColor = PaperTheme.AccentDark;
        attach.Dock = DockStyle.None;
        attach.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        attach.Height = Px(34);
        titleRow.Controls.Add(attach, 1, 0);

        rows.Controls.Add(titleRow, 0, 0);
        rows.Controls.Add(Rule(PaperTheme.Line, DockStyle.Fill), 0, 1);
        attachmentList = new Panel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Margin = new Padding(0, Px(3), 0, 0),
            AccessibleName = "Attached files",
            TabStop = false
        };
        rows.Controls.Add(attachmentList, 0, 2);
        RefreshFiles();
        return frame;
    }

    private void ShowWritingStep()
    {
        Heading("Writing options", "Set the length, format, or focus. Then choose how to handle the draft.");
        var rows = Rows(page, Fixed(25), FillRow(), Fixed(14), Fixed(94), Fixed(14));

        rows.Controls.Add(LabelFor("Writing instructions (optional)", fieldLabelFont, PaperTheme.Ink), 0, 0);
        RichTextBox editor;
        rows.Controls.Add(Editor(instructions, false, "Writing instructions", bodyFont, out editor), 0, 1);
        writingEditor = editor;
        editor.TextChanged += (sender, e) =>
        {
            if (instructions == editor.Text)
                return;
            instructions = editor.Text;
            ClearResult();
        };
        var draft = ChoiceButton("Keep draft", "Follow the writing instructions above.",
            PaperIcon.Document, humanize == false, () => ChooseHumanize(false));
        var humanizer = ChoiceButton("Humanize manually", "Review one batch of all textbox text before Codex enters it.",
            PaperIcon.Pencil, humanize == true, () => ChooseHumanize(true));
        AddChoices(rows, 3, draft, humanizer, 94, 70);
        AddFooterButton("Back", 0, 96, false, PaperIcon.None, () => ShowStep(1));
        AddFooterButton("Save as preset", 0, 148, false, PaperIcon.Bookmark, () => ShowPresets(true), true);
        activeView.Focus = editor;
        activeView.Refresh = () =>
        {
            draft.Selected = humanize == false;
            humanizer.Selected = humanize == true;
        };
    }

    private void ShowReviewStep()
    {
        string summary = computerUse == true ? "Computer Use on" : "Written answers";
        summary += humanize == true ? "  ·  Manual humanizing" : "  ·  Manual humanizing off";
        if (files.Count > 0)
            summary += "  ·  " + files.Count + (files.Count == 1 ? " attachment" : " attachments");
        Heading("Run & review", summary);

        AddFooterButton("Back", 0, 96, false, PaperIcon.None, () => ShowStep(2));
        AddFooterButton("New assignment", 106, 148, false, PaperIcon.None, ResetAssignment);
        activeView.Focus = AddFooterButton("Preview prompt", 0, 150, false, PaperIcon.Document, ShowPrompt, true);
        status = LabelFor("", smallFont, PaperTheme.Muted);
        status.AccessibleName = "Codex status";

        if (RequiresDesktop())
        {
            ShowDesktopReview();
            return;
        }

        var rows = Rows(page, Fixed(38), Fixed(31), FillRow(), Fixed(9), Fixed(36), Fixed(10), Fixed(36), Fixed(34));
        var runActions = ActionRow();
        runButton = AddRowButton(runActions, "Run in Codex", 151, true, PaperIcon.Play, async () => await StartRun(null));
        cancelButton = AddRowButton(runActions, "Cancel", 84, false, PaperIcon.None, CancelRun);
        desktopRunButton = AddRowButton(runActions, "Open Codex desktop", 170, false, PaperIcon.None, OpenInDesktop);
        rows.Controls.Add(runActions, 0, 0);

        rows.Controls.Add(LabelFor("Codex answer", fieldLabelFont, PaperTheme.Ink), 0, 1);
        rows.Controls.Add(Editor(answer, true, "Codex answer", bodyFont, out answerBox,
            "The answer will appear here after you run Codex."), 0, 2);

        var answerActions = ActionRow();
        copyAnswerButton = AddRowButton(answerActions, "Copy answer", 116, false, PaperIcon.None,
            () => CopyText(answer, "Answer copied."));
        tryAnywayButton = AddRowButton(answerActions, "Try anyway", 116, false, PaperIcon.None,
            async () => await StartRun("Try anyway. Complete the items you left unfinished due to complexity."));
        rows.Controls.Add(answerActions, 0, 4);

        var followUp = Columns(Px(118));
        var entry = new PaperFrame(PaperTheme.Field, PaperTheme.Line)
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(Px(11), Px(2), Px(11), Px(2)),
            Margin = new Padding(0, 0, Px(10), 0)
        };
        followUpBox = new TextBox
        {
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            BorderStyle = BorderStyle.None,
            BackColor = PaperTheme.Field,
            ForeColor = PaperTheme.Ink,
            Font = smallFont,
            AccessibleName = "Ask a follow-up"
        };
        var followUpEntry = Rows(entry, FillRow());
        followUpInput = followUpEntry;
        followUpEntry.Controls.Add(followUpBox, 0, 0);
        followUpHint = LabelFor("Ask a follow-up after the first run.", smallFont, PaperTheme.Muted);
        entry.Controls.Add(followUpHint);
        followUpHint.BringToFront();
        followUpBox.Enter += (sender, e) => entry.Active = true;
        followUpBox.Leave += (sender, e) => entry.Active = false;
        followUp.Controls.Add(entry, 0, 0);
        followUpButton = ActionButton("Follow up", false, PaperIcon.None, async () => await SendFollowUp());
        followUp.Controls.Add(followUpButton, 1, 0);
        followUpBox.TextChanged += (sender, e) => UpdateRunControls();
        followUpBox.KeyDown += async (sender, e) =>
        {
            if (e.KeyCode == Keys.Enter && followUpButton.Enabled)
            {
                e.SuppressKeyPress = true;
                await SendFollowUp();
            }
        };
        rows.Controls.Add(followUp, 0, 6);
        rows.Controls.Add(status, 0, 7);
        SetTextCue(followUpBox, "Ask a follow-up");
        UpdateRunControls();
        SetStatus(lastStatus ?? CliStatus());
        activeView.Refresh = UpdateRunControls;
        if (!cliChecked && !cliChecking)
            DetectCli();
    }

    private void ShowDesktopReview()
    {
        var card = new PaperFrame(PaperTheme.Field, PaperTheme.Line)
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Padding = new Padding(Px(18), Px(12), Px(18), Px(14))
        };
        var rows = Rows(page, Fixed(humanize == true || computerUse == true ? 235 : 194), Fixed(39), FillRow());
        rows.Controls.Add(card, 0, 0);
        rows.Controls.Add(status, 0, 1);
        var content = Rows(card, Fixed(31), FillRow(), Fixed(41), Fixed(38));
        content.Controls.Add(LabelFor("Continue in Codex desktop", sectionFont, PaperTheme.Ink), 0, 0);
        string details = "Review the prepared prompt in Codex before you send it.";
        if (humanize == true)
            details += " Open the Humanizing panel when Codex has a draft.";
        if (computerUse == true)
            details += " Choose @Chrome for browser work or @Computer for desktop apps.";
        if (humanize == true)
            details += " Codex checks the final wording with ZeroGPT in your open Chrome window.";
        if (computerUse == true)
            details += " Autosubmit applies to this assignment only.";
        if (files.Count != 0)
            details += " Attach your files in Codex if it needs access to them.";
        content.Controls.Add(LabelFor(details, smallFont, PaperTheme.Muted), 0, 1);
        var actions = ActionRow();
        AddRowButton(actions, "Open Codex", 151, true, PaperIcon.Play, OpenInDesktop);
        AddRowButton(actions, "Copy prompt", 118, false, PaperIcon.None, CopyPrompt);
        content.Controls.Add(actions, 0, 2);
        var options = ActionRow();
        if (computerUse == true)
        {
            PaperButton submit = null;
            submit = AddRowButton(options, "Autosubmit", 141, false, PaperIcon.None, () =>
            {
                autosubmit = !autosubmit;
                UpdateAutosubmitButton(submit);
            });
            UpdateAutosubmitButton(submit);
        }
        if (humanize == true)
            AddRowButton(options, "Humanizing panel", 156, false, PaperIcon.Pencil, ShowHumanizingPanel);
        content.Controls.Add(options, 0, 3);
    }

    private void ShowHumanizingPanel()
    {
        string batchPath = GetDraftBatchPath();
        using (var dialog = CreateDeskDialog("Humanizing panel", 820, 650, 620, 510))
        {
            var rows = Rows(dialog, Fixed(32), Fixed(79), Fixed(25), FillRow(), Fixed(43),
                Fixed(25), FillRow(), Fixed(30), Fixed(39));
            rows.Controls.Add(LabelFor("Humanize text", sectionFont, PaperTheme.Ink), 0, 0);
            rows.Controls.Add(LabelFor(
                "Copy the draft into your editor and keep each field number as you revise. " +
                "Paste your revision into Humanized text, then use Copy for Codex to send it back in the same chat.",
                smallFont, PaperTheme.Muted), 0, 1);

            RichTextBox draft;
            RichTextBox edited;
            rows.Controls.Add(LabelFor("Codex draft", fieldLabelFont, PaperTheme.Ink), 0, 2);
            rows.Controls.Add(Editor(loadedDraftBatch, true, "Codex draft", bodyFont, out draft,
                "Load the draft file or import the batch copied from Codex."), 0, 3);
            rows.Controls.Add(LabelFor("Humanized text", fieldLabelFont, PaperTheme.Ink), 0, 5);
            rows.Controls.Add(Editor(humanizedBatch, false, "Humanized text", bodyFont, out edited), 0, 6);
            var feedback = LabelFor("", smallFont, PaperTheme.Muted);
            rows.Controls.Add(feedback, 0, 7);

            var draftActions = ActionRow();
            draftActions.Padding = new Padding(0, Px(6), 0, 0);
            Action load = () =>
            {
                try
                {
                    draft.Text = File.ReadAllText(batchPath);
                    feedback.Text = String.IsNullOrWhiteSpace(draft.Text) ? "The draft file is empty." : "Draft loaded.";
                }
                catch (FileNotFoundException)
                {
                    feedback.Text = "Waiting for Codex to prepare the draft.";
                }
                catch (IOException)
                {
                    feedback.Text = "Couldn't read the draft file. Try Load draft again.";
                }
                catch (UnauthorizedAccessException)
                {
                    feedback.Text = "Assignment Desk can't access the draft file.";
                }
            };
            AddRowButton(draftActions, "Copy draft", 116, false, PaperIcon.None, () =>
            {
                if (String.IsNullOrWhiteSpace(draft.Text))
                    load();
                if (!String.IsNullOrWhiteSpace(draft.Text))
                    CopyPanelText(draft.Text, "Draft copied. Paste it into your editor.", feedback);
                else
                    feedback.Text += " If Codex posted a draft in chat, use Import copied draft.";
            });
            AddRowButton(draftActions, "Load draft", 116, false, PaperIcon.None, load);
            AddRowButton(draftActions, "Import copied draft", 165, false, PaperIcon.None, () =>
            {
                try
                {
                    string copied = Clipboard.GetText();
                    if (!String.IsNullOrWhiteSpace(copied))
                        draft.Text = copied;
                    feedback.Text = String.IsNullOrWhiteSpace(copied) ? "Copy the draft block in Codex first." : "Draft imported.";
                }
                catch (System.Runtime.InteropServices.ExternalException) { feedback.Text = "Clipboard is busy. Try again."; }
            });
            rows.Controls.Add(draftActions, 0, 4);
            load();

            var actions = ActionRow();
            var copy = AddRowButton(actions, "Copy for Codex", 155, true, PaperIcon.None, () =>
                CopyPanelText("Here is the complete humanized batch. Continue from step 3.\r\n\r\n" + edited.Text,
                    "Copied. Paste and send it in the same Codex chat.", feedback));
            copy.Enabled = !String.IsNullOrWhiteSpace(edited.Text);
            edited.TextChanged += (sender, e) => copy.Enabled = !String.IsNullOrWhiteSpace(edited.Text);
            dialog.CancelButton = AddRowButton(actions, "Close", 88, false, PaperIcon.None, dialog.Close);
            rows.Controls.Add(actions, 0, 8);
            dialog.ShowDialog(this);
            loadedDraftBatch = draft.Text;
            humanizedBatch = edited.Text;
        }
    }

    private static void CopyPanelText(string text, string message, Label feedback)
    {
        try
        {
            Clipboard.SetDataObject(new DataObject(DataFormats.UnicodeText, text), true, 8, 75);
            feedback.Text = message;
        }
        catch (System.Runtime.InteropServices.ExternalException) { feedback.Text = "Clipboard is busy. Try again."; }
    }

    private void UpdateAutosubmitButton(PaperButton button)
    {
        button.Text = autosubmit ? "Autosubmit: On" : "Autosubmit: Off";
        button.AccessibleName = button.Text;
        button.Selected = autosubmit;
        button.ForeColor = autosubmit ? PaperTheme.AccentDark : PaperTheme.Ink;
    }

    private string CliStatus()
    {
        if (!cliChecked)
            return "Checking for Codex CLI…";
        return string.IsNullOrEmpty(cli)
            ? "Codex CLI unavailable. See Codex setup or open the desktop app."
            : cliSignedIn == true ? "Codex CLI is signed in."
            : cliSignedIn == false ? "Sign in to Codex CLI from Codex setup."
            : "Codex CLI found. Sign-in could not be verified.";
    }

    private async void DetectCli()
    {
        if (cliChecking)
            return;
        cliChecking = true;
        UpdateCodexReadiness();
        try
        {
            cli = await Task.Run(() => CodexBackend.FindCli());
        }
        catch
        {
            cli = null;
        }
        try { desktopDetected = await Task.Run(() => CodexBackend.HasDesktopApp()); }
        catch { desktopDetected = false; }
        string executable = cli;
        try { cliSignedIn = await Task.Run(() => CodexBackend.CheckCliSignIn(executable)); }
        catch { cliSignedIn = null; }
        cliChecking = false;
        cliChecked = true;
        if (IsDisposed || Disposing)
            return;
        UpdateCodexReadiness();
        if (closing || currentStep != 3 || RequiresDesktop() || running != null)
            return;
        SetStatus(lastStatus ?? CliStatus());
        UpdateRunControls();
    }

    private void UpdateCodexReadiness()
    {
        bool desktop = RequiresDesktop() || (currentStep != 3 && cliSignedIn != true && desktopDetected);
        string label = !cliChecked ? "Checking Codex…"
            : desktop ? (desktopDetected ? "Desktop ready" : "Check desktop")
            : cliSignedIn == true ? "CLI signed in"
            : cliSignedIn == false ? "Sign in to CLI"
            : cli == null ? "Set up Codex" : "Sign-in unverified";
        codexReadiness.Text = label;
        bool available = desktop ? desktopDetected : cliSignedIn == true;
        codexReadiness.ForeColor = cliChecked && available
            ? Color.FromArgb(38, 100, 65) : PaperTheme.Muted;
        windowTips.SetToolTip(codexReadiness, desktop
            ? "Open Codex desktop to verify sign-in."
            : CliStatus());
    }

    private async Task SendFollowUp()
    {
        string message = followUpBox.Text.Trim();
        if (message.Length == 0)
            return;
        await StartRun(message);
    }

    private async Task StartRun(string followUp)
    {
        if (running != null || string.IsNullOrEmpty(cli))
            return;

        var cancellation = new CancellationTokenSource();
        running = cancellation;
        var progress = new Progress<string>(message =>
        {
            if (!closing && running == cancellation && !cancellation.IsCancellationRequested)
                SetStatus(message);
        });
        SetStatus("Starting Codex…");
        UpdateRunControls();
        try
        {
            AssignmentRequest request = GetRequest();
            CodexResult result = await CodexBackend.RunAsync(
                cli, request, followUp == null ? null : sessionId, followUp, ((IProgress<string>)progress).Report, cancellation.Token);
            cancellation.Token.ThrowIfCancellationRequested();
            if (closing)
                return;

            answer = result.Answer ?? "";
            sessionId = result.SessionId;
            answerBox.Text = answer;
            followUpBox.Clear();
            lastStatus = "Codex finished. Review the answer before using it.";
        }
        catch (OperationCanceledException)
        {
            lastStatus = "Run canceled.";
        }
        catch (Exception ex)
        {
            lastStatus = "Codex couldn’t complete the run. You can retry or open Codex desktop.";
            if (!closing)
                MessageBox.Show(this, ex.Message, "Codex run", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        finally
        {
            running = null;
            cancellation.Dispose();
            if (!closing)
            {
                SetStatus(lastStatus);
                UpdateRunControls();
            }
        }
    }

    private void CancelRun()
    {
        if (running == null || running.IsCancellationRequested)
            return;

        SetStatus("Canceling Codex…");
        cancelButton.Enabled = false;
        running.Cancel();
    }

    private void UpdateRunControls()
    {
        bool busy = running != null;
        bool canFollowUp = !busy && !string.IsNullOrWhiteSpace(sessionId);
        runButton.Enabled = !busy && !string.IsNullOrWhiteSpace(cli);
        cancelButton.Visible = busy;
        cancelButton.Enabled = busy && !running.IsCancellationRequested;
        desktopRunButton.Enabled = !busy;
        followUpBox.Enabled = canFollowUp;
        followUpInput.Visible = canFollowUp;
        followUpHint.Visible = !canFollowUp;
        followUpHint.Text = busy ? "Follow-up is available when the run finishes."
            : "Ask a follow-up after the first run.";
        followUpButton.Enabled = canFollowUp && !string.IsNullOrWhiteSpace(followUpBox.Text);
        tryAnywayButton.Visible = answer.IndexOf("try anyway", StringComparison.OrdinalIgnoreCase) >= 0;
        tryAnywayButton.Enabled = canFollowUp;
        copyAnswerButton.Enabled = !string.IsNullOrWhiteSpace(answer);
        foreach (Control control in pageFooter.Controls)
            if (control is Button)
                control.Enabled = !busy;
        UpdateNavigation();
    }

    private void SelectFiles()
    {
        using (var dialog = new OpenFileDialog
        {
            Title = "Attach assignment files",
            Filter = "All files (*.*)|*.*",
            Multiselect = true,
            CheckFileExists = true
        })
        {
            if (dialog.ShowDialog(this) != DialogResult.OK)
                return;
            foreach (string path in dialog.FileNames)
            {
                if (!files.Exists(existing => string.Equals(existing, path, StringComparison.OrdinalIgnoreCase)))
                {
                    files.Add(path);
                    ClearResult();
                }
            }
        }
        RefreshFiles();
        UpdateAssignmentNext();
    }

    private void RemoveFile(string path)
    {
        if (!files.Remove(path))
            return;
        ClearResult();
        RefreshFiles();
        UpdateAssignmentNext();
    }

    private void RefreshFiles()
    {
        attachmentTitle.Text = files.Count == 0 ? "Attachments" : "Attachments (" + files.Count + ")";
        attachmentList.SuspendLayout();
        ClearControls(attachmentList);
        attachmentList.AutoScrollPosition = Point.Empty;
        if (files.Count == 0)
        {
            attachmentList.Controls.Add(LabelFor("No files attached.", smallFont, PaperTheme.Muted));
        }
        else
        {
            // A top-docked row is placed ahead of the previous row in z-order.
            for (int i = files.Count - 1; i >= 0; i--)
            {
                string path = files[i];
                var row = new PaperAttachmentRow(path, () => RemoveFile(path), scale * 96f)
                {
                    Dock = DockStyle.Top,
                    Height = Px(55),
                    TabIndex = i
                };
                attachmentList.Controls.Add(row);
            }
        }
        attachmentList.ResumeLayout();
    }

    private bool HasAssignment()
    {
        return files.Count != 0 || !string.IsNullOrWhiteSpace(material);
    }

    private void UpdateAssignmentNext()
    {
        if (nextButton != null)
            nextButton.Enabled = HasAssignment();
        UpdateNavigation();
    }

    private void UpdateNavigation()
    {
        presetsButton.Enabled = running == null;
        int availableStep = 0;
        if (computerUse.HasValue)
        {
            availableStep = 1;
            if (HasAssignment())
                availableStep = humanize.HasValue ? 3 : 2;
        }
        for (int i = 0; i < railSteps.Length; i++)
        {
            railSteps[i].Selected = currentStep == i;
            railSteps[i].Enabled = currentStep != WelcomeStep && running == null && i <= availableStep;
        }
    }

    private string GetDraftBatchPath()
    {
        if (draftBatchPath == null)
            draftBatchPath = Path.Combine(Path.GetTempPath(), "AssignmentDesk-" + Guid.NewGuid().ToString("N") + ".txt");
        return draftBatchPath;
    }

    private AssignmentRequest GetRequest()
    {
        return new AssignmentRequest
        {
            ComputerUse = computerUse == true,
            Humanize = humanize == true,
            DraftBatchPath = humanize == true ? GetDraftBatchPath() : null,
            Autosubmit = computerUse == true && autosubmit,
            Material = material.Trim(),
            Instructions = instructions.Trim(),
            Files = files.ToArray()
        };
    }

    private bool RequiresDesktop()
    {
        return computerUse == true || humanize == true;
    }

    private void OpenInDesktop()
    {
        try
        {
            bool prefilled = CodexBackend.OpenDesktop(CodexBackend.BuildPrompt(GetRequest()));
            SetStatus(prefilled
                ? "Codex opened. Review and send the message. Copy the prompt if it opens blank."
                : "Prompt copied. Paste it into Codex desktop, review it, and press Send.");
        }
        catch (Exception ex)
        {
            SetStatus("Couldn’t open Codex desktop. Preview and copy the prompt, or see Codex setup.");
            MessageBox.Show(this, ex.Message, "Codex desktop", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    private void CopyPrompt()
    {
        PreparePrompt(prompt => CopyText(prompt, "Prompt copied."));
    }

    private void CopyText(string content, string feedback)
    {
        try
        {
            Clipboard.SetText(content);
            SetStatus(feedback);
        }
        catch (Exception)
        {
            SetStatus("The clipboard is busy. Try copying again.");
        }
    }

    private void ShowPrompt()
    {
        PreparePrompt(ShowPromptDialog);
    }

    private void PreparePrompt(Action<string> usePrompt)
    {
        string prompt;
        try
        {
            prompt = CodexBackend.BuildPrompt(GetRequest());
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(this, ex.Message, "Prepare Codex prompt", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        usePrompt(prompt);
    }

    private void ShowSetup()
    {
        using (var dialog = CreateDeskDialog("Codex setup", 710, 446, 570, 415))
        {
            var rows = Rows(dialog, Fixed(37), Fixed(13), Fixed(27), FillRow(), Fixed(13),
                Fixed(27), FillRow(), Fixed(13), Fixed(39));
            rows.Controls.Add(LabelFor("Codex setup", sectionFont, PaperTheme.Ink), 0, 0);
            rows.Controls.Add(Rule(PaperTheme.Line, DockStyle.Top), 0, 1);
            rows.Controls.Add(LabelFor("Codex desktop", fieldLabelFont, PaperTheme.Ink), 0, 2);
            rows.Controls.Add(SetupText(
                "Install the ChatGPT desktop app and sign in. Turn on the browser extension in Settings > Computer Use " +
                "for existing tabs, or enable Computer Use for desktop apps. In Codex, choose @Chrome or @Computer " +
                "as needed. If the composer opens blank, copy the message from Preview prompt."), 0, 3);
            rows.Controls.Add(Rule(PaperTheme.Line, DockStyle.Top), 0, 4);
            rows.Controls.Add(LabelFor("Codex CLI", fieldLabelFont, PaperTheme.Ink), 0, 5);
            rows.Controls.Add(SetupText(
                "Install the CLI with npm install -g @openai/codex if needed. Run codex login, then reopen Assignment Desk. " +
                "You can also open Codex desktop from Run & review."), 0, 6);
            var actions = ActionRow();
            dialog.CancelButton = AddRowButton(actions, "Close", 88, false, PaperIcon.None, dialog.Close);
            rows.Controls.Add(actions, 0, 8);
            dialog.ShowDialog(this);
        }
    }

    private RichTextBox SetupText(string text)
    {
        return new RichTextBox
        {
            Text = text,
            Dock = DockStyle.Fill,
            Margin = new Padding(Px(3), 0, 0, 0),
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            DetectUrls = false,
            BackColor = PaperTheme.Paper,
            ForeColor = PaperTheme.Muted,
            Font = smallFont
        };
    }

    private void ShowPromptDialog(string text)
    {
        const string title = "Prepared Codex prompt";
        using (var dialog = CreateDeskDialog(title, 720, 520, 440, 340))
        {
            var rows = Rows(dialog, Fixed(35), Fixed(10), FillRow(), Fixed(13), Fixed(39));
            rows.Controls.Add(LabelFor(title, sectionFont, PaperTheme.Ink), 0, 0);
            RichTextBox area;
            rows.Controls.Add(Editor(text, true, title, smallFont, out area), 0, 2);
            var actions = ActionRow();
            Button close = AddRowButton(actions, "Close", 88, false, PaperIcon.None, dialog.Close);
            dialog.CancelButton = close;
            AddRowButton(actions, "Copy prompt", 132, true, PaperIcon.None, () =>
            {
                CopyText(text, "Prompt copied.");
                dialog.Close();
            });
            rows.Controls.Add(actions, 0, 4);
            dialog.ShowDialog(this);
        }
    }

    private Form CreateDeskDialog(string title, int width, int height, int minimumWidth, int minimumHeight)
    {
        Screen screen = Screen.FromControl(this);
        return new Form
        {
            Text = title,
            Size = new Size(Math.Min(Px(width), screen.WorkingArea.Width),
                Math.Min(Px(height), screen.WorkingArea.Height)),
            MinimumSize = new Size(Math.Min(Px(minimumWidth), screen.WorkingArea.Width),
                Math.Min(Px(minimumHeight), screen.WorkingArea.Height)),
            StartPosition = FormStartPosition.CenterParent,
            AutoScaleMode = AutoScaleMode.None,
            ShowInTaskbar = false,
            ShowIcon = false,
            MinimizeBox = false,
            MaximizeBox = false,
            BackColor = PaperTheme.Paper,
            ForeColor = PaperTheme.Ink,
            Font = smallFont,
            Padding = new Padding(Px(20))
        };
    }

    private void ResetAssignment()
    {
        computerUse = null;
        humanize = null;
        material = "";
        instructions = "";
        files.Clear();
        ClearResult();
        foreach (var view in stepViews.Values)
        {
            if (view != activeView)
                view.Dispose();
        }
        stepViews.Clear();
        nextButton = null;
        writingEditor = null;
        ShowStep(0);
    }

    private void ChooseComputerUse(bool enabled)
    {
        if (computerUse != enabled)
            ClearResult();
        computerUse = enabled;
        ShowStep(1);
    }

    private void ChooseHumanize(bool enabled)
    {
        if (humanize != enabled)
            ClearResult();
        humanize = enabled;
        ShowStep(3);
    }

    private void ClearResult()
    {
        autosubmit = false;
        answer = "";
        sessionId = null;
        humanizedBatch = "";
        loadedDraftBatch = "";
        draftBatchPath = null;
        lastStatus = null;
        StepView review;
        if (stepViews.TryGetValue(3, out review))
        {
            stepViews.Remove(3);
            if (review != activeView)
                review.Dispose();
            status = null;
        }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (e.Cancel || running == null)
            return;

        if (closing)
        {
            e.Cancel = true;
            return;
        }
        if (MessageBox.Show(this, "Cancel the current Codex run and close Assignment Desk?", "Codex is running",
                MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.No)
        {
            e.Cancel = true;
            return;
        }
        e.Cancel = true;
        closing = true;
        running.Cancel();
        var waitUntilCanceled = new System.Windows.Forms.Timer { Interval = 100 };
        waitUntilCanceled.Tick += (sender, args) =>
        {
            if (running != null)
                return;
            waitUntilCanceled.Dispose();
            Close();
        };
        waitUntilCanceled.Start();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            windowTips.Dispose();
        base.Dispose(disposing);
    }

    private void Heading(string title, string description)
    {
        activeView.Title = title;
        activeView.Description = description;
    }

    private void SetStatus(string message)
    {
        if (status != null && !status.IsDisposed)
            status.Text = message ?? "";
    }

    private static void ClearControls(Control parent)
    {
        while (parent.Controls.Count != 0)
            parent.Controls[0].Dispose();
    }

    private int Px(int logicalPixels)
    {
        return (int)Math.Round(logicalPixels * scale);
    }

    private RowStyle Fixed(int logicalHeight)
    {
        return new RowStyle(SizeType.Absolute, Px(logicalHeight));
    }

    private static RowStyle FillRow()
    {
        return new RowStyle(SizeType.Percent, 100f);
    }

    private static TableLayoutPanel Table(int columns, int rows)
    {
        return new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            ColumnCount = columns,
            RowCount = rows,
            GrowStyle = TableLayoutPanelGrowStyle.FixedSize
        };
    }

    private static TableLayoutPanel Rows(Control parent, params RowStyle[] styles)
    {
        var table = Table(1, styles.Length);
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        foreach (RowStyle style in styles)
            table.RowStyles.Add(style);
        parent.Controls.Add(table);
        return table;
    }

    private static TableLayoutPanel Columns(int fixedRightWidth)
    {
        var table = Table(2, 1);
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
        table.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, fixedRightWidth));
        table.RowStyles.Add(FillRow());
        return table;
    }

    private Panel Rule(Color color, DockStyle dock)
    {
        return new Panel
        {
            BackColor = color,
            Dock = dock,
            Width = Px(1),
            Height = Px(1),
            Margin = Padding.Empty,
            TabStop = false
        };
    }

    private static Label LabelFor(string text, Font font, Color color)
    {
        return new Label
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Text = text,
            Font = font,
            ForeColor = color,
            TextAlign = ContentAlignment.MiddleLeft,
            UseMnemonic = false
        };
    }

    private PaperFrame Editor(string text, bool readOnly, string name, Font font, out RichTextBox textBox,
        string emptyMessage = null)
    {
        var frame = new PaperFrame(PaperTheme.Field, PaperTheme.Line)
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Padding = new Padding(Px(13), Px(10), Px(12), Px(9))
        };
        textBox = new RichTextBox
        {
            Dock = DockStyle.Fill,
            Text = text,
            ReadOnly = readOnly,
            DetectUrls = false,
            BackColor = PaperTheme.Field,
            ForeColor = PaperTheme.Ink,
            BorderStyle = BorderStyle.None,
            Font = font,
            ScrollBars = RichTextBoxScrollBars.Vertical,
            AccessibleName = name
        };
        frame.Controls.Add(textBox);
        if (emptyMessage != null)
        {
            var editor = textBox;
            var empty = LabelFor(emptyMessage, smallFont, PaperTheme.Muted);
            empty.TextAlign = ContentAlignment.TopLeft;
            frame.Controls.Add(empty);
            empty.BringToFront();
            Action refreshEmpty = () =>
            {
                bool hasText = !String.IsNullOrWhiteSpace(editor.Text);
                empty.Visible = !hasText;
                editor.Visible = hasText;
            };
            editor.TextChanged += (sender, e) => refreshEmpty();
            refreshEmpty();
        }
        if (!readOnly)
        {
            textBox.Enter += (sender, e) => frame.Active = true;
            textBox.Leave += (sender, e) => frame.Active = false;
        }
        return frame;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr parameter, string text);

    private static void SetTextCue(TextBox box, string text)
    {
        Action set = () => SendMessage(box.Handle, 0x1501, IntPtr.Zero, text);
        box.HandleCreated += (sender, e) => set();
        if (box.IsHandleCreated)
            set();
    }

    private PaperButton ChoiceButton(string title, string description, PaperIcon glyph, bool selected, Action action)
    {
        var button = new PaperButton(title, PaperButtonStyle.Choice, glyph)
        {
            Selected = selected,
            Margin = Padding.Empty,
            AccessibleName = title,
            AccessibleDescription = description,
            Font = PaperTheme.Serif(14f, FontStyle.Bold)
        };
        button.Click += (sender, e) => action();
        return button;
    }

    private void AddChoices(TableLayoutPanel rows, int row, PaperButton first, PaperButton second, int wideHeight, int stackedHeight)
    {
        var group = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty, TabStop = false };
        group.Controls.Add(first);
        group.Controls.Add(second);
        Action arrange = () =>
        {
            int width = group.ClientSize.Width;
            if (width <= 0)
                return;
            bool wide = width >= Px(570);
            int gap = Px(14);
            int height = Px(wide ? wideHeight : stackedHeight);
            int rowHeight = wide ? height : height * 2 + gap;
            if (rows.RowStyles[row].Height != rowHeight)
                rows.RowStyles[row].Height = rowHeight;
            int firstWidth = wide ? (width - gap) / 2 : width;
            first.SetBounds(0, 0, firstWidth, height);
            if (wide)
                second.SetBounds(firstWidth + gap, 0, width - firstWidth - gap, height);
            else
                second.SetBounds(0, height + gap, width, height);
        };
        group.Resize += (sender, e) => arrange();
        rows.Controls.Add(group, 0, row);
        arrange();
    }

    private PaperButton ActionButton(string text, bool primary, PaperIcon icon, Action action)
    {
        var button = new PaperButton(text, primary ? PaperButtonStyle.Primary : PaperButtonStyle.Outline, icon)
        {
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Font = primary ? primaryFont : buttonFont
        };
        button.Click += (sender, e) => action();
        return button;
    }

    private static FlowLayoutPanel ActionRow()
    {
        return new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false,
            Margin = Padding.Empty
        };
    }

    private PaperButton AddRowButton(FlowLayoutPanel row, string text, int width, bool primary, PaperIcon icon, Action action)
    {
        var button = ActionButton(text, primary, icon, action);
        button.Dock = DockStyle.None;
        button.Size = new Size(Px(width), Px(36));
        button.Margin = new Padding(0, 0, Px(9), 0);
        row.Controls.Add(button);
        return button;
    }

    private PaperButton AddFooterButton(string text, int left, int width, bool primary, PaperIcon icon, Action action, bool rightAligned = false)
    {
        var button = ActionButton(text, primary, icon, action);
        button.Dock = DockStyle.None;
        int buttonWidth = Px(width);
        int x = rightAligned ? Math.Max(0, pageFooter.ClientSize.Width - buttonWidth) : Px(left);
        button.SetBounds(x, Px(12), buttonWidth, Px(40));
        button.Anchor = AnchorStyles.Top | (rightAligned ? AnchorStyles.Right : AnchorStyles.Left);
        pageFooter.Controls.Add(button);
        return button;
    }
}

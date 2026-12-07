using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

internal sealed partial class MainForm
{
    private readonly PresetStore presets;

    private void ShowPresets(bool saveCurrent)
    {
        if (running != null || startTransition != null)
            return;

        List<AssignmentPreset> saved;
        try { saved = presets.Load(); }
        catch (IOException ex)
        {
            MessageBox.Show(this, "Couldn’t open presets. " + ex.Message, "Presets",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        catch (UnauthorizedAccessException)
        {
            MessageBox.Show(this, "Assignment Desk can’t access the presets folder.", "Presets",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        using (var dialog = CreateDeskDialog("Presets", 790, 540, 700, 475))
        {
            var rows = Rows(dialog, Fixed(36), Fixed(36), Fixed(12), FillRow(), Fixed(35), Fixed(39));
            rows.Controls.Add(LabelFor("Presets", sectionFont, PaperTheme.Ink), 0, 0);
            rows.Controls.Add(LabelFor("Save a work mode, writing mode, and instructions to use on future assignments.",
                smallFont, PaperTheme.Muted), 0, 1);
            rows.Controls.Add(Rule(PaperTheme.Line, DockStyle.Top), 0, 2);

            var columns = Table(3, 1);
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(204)));
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, Px(18)));
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            columns.RowStyles.Add(FillRow());
            rows.Controls.Add(columns, 0, 3);

            var left = Table(1, 3);
            left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100f));
            left.RowStyles.Add(Fixed(28));
            left.RowStyles.Add(FillRow());
            left.RowStyles.Add(Fixed(46));
            columns.Controls.Add(left, 0, 0);
            left.Controls.Add(LabelFor("Saved presets", fieldLabelFont, PaperTheme.Ink), 0, 0);

            var listFrame = new PaperFrame(PaperTheme.Field, PaperTheme.Line)
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Padding = new Padding(Px(5))
            };
            var list = new ListBox
            {
                Dock = DockStyle.Fill,
                BorderStyle = BorderStyle.None,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = Px(33),
                IntegralHeight = false,
                BackColor = PaperTheme.Field,
                ForeColor = PaperTheme.Ink,
                AccessibleName = "Saved presets"
            };
            list.DrawItem += (sender, e) =>
            {
                if (e.Index < 0)
                    return;
                bool selected = (e.State & DrawItemState.Selected) != 0;
                using (var fill = new SolidBrush(selected ? PaperTheme.Selection : PaperTheme.Field))
                    e.Graphics.FillRectangle(fill, e.Bounds);
                var textBounds = Rectangle.Inflate(e.Bounds, -Px(7), 0);
                TextRenderer.DrawText(e.Graphics, list.Items[e.Index].ToString(), list.Font, textBounds,
                    PaperTheme.Ink, TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
                e.DrawFocusRectangle();
            };
            var empty = LabelFor("No saved presets yet.", smallFont, PaperTheme.Muted);
            empty.TextAlign = ContentAlignment.TopLeft;
            empty.Padding = new Padding(Px(7), Px(6), Px(5), 0);
            listFrame.Controls.Add(list);
            listFrame.Controls.Add(empty);
            empty.BringToFront();
            left.Controls.Add(listFrame, 0, 1);
            var listActions = ActionRow();
            listActions.Padding = new Padding(0, Px(8), 0, 0);
            left.Controls.Add(listActions, 0, 2);

            var editorHost = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
            columns.Controls.Add(editorHost, 2, 0);
            var details = Rows(editorHost, Fixed(28), Fixed(36), Fixed(11), Fixed(26), Fixed(33),
                Fixed(11), Fixed(25), FillRow());
            details.Controls.Add(LabelFor("Preset name", fieldLabelFont, PaperTheme.Ink), 0, 0);
            var nameFrame = new PaperFrame(PaperTheme.Field, PaperTheme.Line)
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Padding = new Padding(Px(10), Px(2), Px(10), Px(2))
            };
            var name = new TextBox
            {
                Anchor = AnchorStyles.Left | AnchorStyles.Right,
                BorderStyle = BorderStyle.None,
                BackColor = PaperTheme.Field,
                ForeColor = PaperTheme.Ink,
                MaxLength = PresetStore.NameLimit,
                AccessibleName = "Preset name"
            };
            var nameRow = Rows(nameFrame, FillRow());
            nameRow.Controls.Add(name, 0, 0);
            name.Enter += (sender, e) => nameFrame.Active = true;
            name.Leave += (sender, e) => nameFrame.Active = false;
            SetTextCue(name, "e.g. History short answers");
            details.Controls.Add(nameFrame, 0, 1);

            var modes = Table(2, 2);
            modes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            modes.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50f));
            modes.RowStyles.Add(Fixed(26));
            modes.RowStyles.Add(Fixed(33));
            details.Controls.Add(modes, 0, 3);
            details.SetRowSpan(modes, 2);
            ComboBox workMode = AddPresetMode(modes, 0, "Work mode", "Written answers", "Work in my apps");
            ComboBox writingMode = AddPresetMode(modes, 1, "Writing mode", "Keep draft", "Humanize manually");

            details.Controls.Add(LabelFor("Writing instructions (optional)", fieldLabelFont, PaperTheme.Ink), 0, 6);
            RichTextBox instructionsEditor;
            details.Controls.Add(Editor("", false, "Preset writing instructions", bodyFont, out instructionsEditor), 0, 7);

            var feedback = LabelFor("", smallFont, PaperTheme.Muted);
            rows.Controls.Add(feedback, 0, 4);
            var actions = ActionRow();
            actions.FlowDirection = FlowDirection.RightToLeft;
            rows.Controls.Add(actions, 0, 5);
            AssignmentPreset baseline = null;
            AssignmentPreset applied = null;
            bool updating = false;

            Func<AssignmentPreset> readFields = () => new AssignmentPreset
            {
                Id = baseline.Id,
                Name = name.Text.Trim(),
                ComputerUse = workMode.SelectedIndex == 1,
                Humanize = writingMode.SelectedIndex == 1,
                Instructions = instructionsEditor.Text
            };
            Func<bool> changed = () => baseline != null && (name.Text.Trim() != baseline.Name ||
                (workMode.SelectedIndex == 1) != baseline.ComputerUse ||
                (writingMode.SelectedIndex == 1) != baseline.Humanize ||
                instructionsEditor.Text != (baseline.Instructions ?? ""));
            Func<bool> discardEdits = () => !changed() || MessageBox.Show(dialog,
                "Discard your unsaved preset changes?", "Unsaved preset", MessageBoxButtons.YesNo,
                MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) == DialogResult.Yes;

            Action<string, bool> showFeedback = (message, error) =>
            {
                feedback.Text = message;
                feedback.ForeColor = error ? PaperTheme.AccentDark : PaperTheme.Muted;
            };
            Action<string> selectSaved = id =>
            {
                list.SelectedIndex = id == null ? -1 : saved.FindIndex(item => item.Id == id);
            };
            Action reloadList = () =>
            {
                updating = true;
                list.BeginUpdate();
                list.Items.Clear();
                foreach (AssignmentPreset preset in saved)
                    list.Items.Add(preset);
                list.EndUpdate();
                empty.Visible = saved.Count == 0;
                list.Visible = saved.Count != 0;
                updating = false;
            };

            PaperButton use = null;
            PaperButton save = null;
            PaperButton delete = null;
            Action refreshActions = () =>
            {
                bool isSaved = baseline.Id != null;
                use.Enabled = isSaved && !changed();
                save.Enabled = name.Text.Trim().Length > 0 && (!isSaved || changed());
                save.Text = isSaved ? "Save changes" : "Save preset";
                delete.Enabled = isSaved;
                dialog.AcceptButton = use.Enabled ? use : save.Enabled ? save : null;
            };
            Action<AssignmentPreset> display = preset =>
            {
                updating = true;
                selectSaved(preset.Id);
                name.Text = preset.Name;
                workMode.SelectedIndex = preset.ComputerUse ? 1 : 0;
                writingMode.SelectedIndex = preset.Humanize ? 1 : 0;
                instructionsEditor.Text = preset.Instructions ?? "";
                baseline = new AssignmentPreset
                {
                    Id = preset.Id,
                    Name = preset.Name,
                    ComputerUse = preset.ComputerUse,
                    Humanize = preset.Humanize,
                    Instructions = instructionsEditor.Text
                };
                updating = false;
                showFeedback(preset.Id != null
                    ? "Using a preset replaces the current writing options."
                    : "Name the preset and choose what you want to reuse.", false);
                refreshActions();
            };
            Action newPreset = () =>
            {
                display(new AssignmentPreset
                {
                    Name = "",
                    ComputerUse = computerUse == true,
                    Humanize = humanize == true,
                    Instructions = instructions
                });
                name.Focus();
            };
            Action<Exception> saveError = ex => showFeedback("Couldn’t update presets. " + ex.Message, true);

            use = AddRowButton(actions, "Use preset", 124, true, PaperIcon.ArrowRight, () =>
            {
                bool hasResult = !String.IsNullOrEmpty(answer) || !String.IsNullOrEmpty(sessionId) ||
                    !String.IsNullOrEmpty(humanizedBatch) || !String.IsNullOrEmpty(loadedDraftBatch);
                if (hasResult && MessageBox.Show(dialog, "Using this preset will clear the current run. Continue?",
                        "Use preset", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                        MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                    return;
                applied = readFields();
                dialog.Close();
            });
            use.Margin = Padding.Empty;
            save = AddRowButton(actions, "Save preset", 120, false, PaperIcon.None, () =>
            {
                AssignmentPreset candidate = readFields();
                try
                {
                    saved = presets.Save(candidate);
                    reloadList();
                    display(candidate);
                    showFeedback("Preset saved.", false);
                }
                catch (InvalidOperationException ex) { showFeedback(ex.Message, true); }
                catch (IOException ex) { saveError(ex); }
                catch (UnauthorizedAccessException ex) { saveError(ex); }
            });
            save.Margin = new Padding(Px(9), 0, Px(9), 0);
            dialog.CancelButton = AddRowButton(actions, "Close", 78, false, PaperIcon.None, dialog.Close);
            AddRowButton(listActions, "New preset", 102, false, PaperIcon.None, () =>
            {
                if (discardEdits())
                    newPreset();
            });
            delete = AddRowButton(listActions, "Delete", 74, false, PaperIcon.None, () =>
            {
                string suffix = changed() ? " and discard its unsaved changes?" : "?";
                if (MessageBox.Show(dialog, "Delete “" + baseline.Name + "”" + suffix,
                        "Delete preset", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                        MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                    return;
                try
                {
                    saved = presets.Delete(baseline.Id);
                    reloadList();
                    if (saved.Count == 0)
                        newPreset();
                    else
                        display(saved[0]);
                    showFeedback("Preset deleted.", false);
                }
                catch (IOException ex) { saveError(ex); }
                catch (UnauthorizedAccessException ex) { saveError(ex); }
            });

            EventHandler onEdit = (sender, e) =>
            {
                if (updating)
                    return;
                showFeedback(changed() ? "Save your changes to keep them." : "", false);
                refreshActions();
            };
            name.TextChanged += onEdit;
            workMode.SelectedIndexChanged += onEdit;
            writingMode.SelectedIndexChanged += onEdit;
            instructionsEditor.TextChanged += onEdit;
            list.SelectedIndexChanged += (sender, e) =>
            {
                if (updating || list.SelectedIndex < 0)
                    return;
                if (discardEdits())
                    display(saved[list.SelectedIndex]);
                else
                {
                    updating = true;
                    selectSaved(baseline.Id);
                    updating = false;
                }
            };
            list.DoubleClick += (sender, e) => use.PerformClick();
            dialog.FormClosing += (sender, e) => e.Cancel = applied == null && !discardEdits();

            reloadList();
            if (saveCurrent || saved.Count == 0)
            {
                newPreset();
                dialog.ActiveControl = name;
            }
            else
            {
                display(saved[0]);
                dialog.ActiveControl = list;
            }
            dialog.ShowDialog(this);

            if (applied != null)
                ApplyPreset(applied);
        }
    }

    private ComboBox AddPresetMode(TableLayoutPanel modes, int column, string label, string first, string second)
    {
        var caption = LabelFor(label, fieldLabelFont, PaperTheme.Ink);
        modes.Controls.Add(caption, column, 0);
        var combo = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList,
            FlatStyle = FlatStyle.Flat,
            Anchor = AnchorStyles.Left | AnchorStyles.Right,
            Margin = new Padding(0, 0, column == 0 ? Px(10) : 0, 0),
            BackColor = PaperTheme.Field,
            ForeColor = PaperTheme.Ink,
            AccessibleName = label
        };
        combo.Items.AddRange(new object[] { first, second });
        modes.Controls.Add(combo, column, 1);
        return combo;
    }

    private void ApplyPreset(AssignmentPreset preset)
    {
        computerUse = preset.ComputerUse;
        humanize = preset.Humanize;
        instructions = preset.Instructions ?? "";
        if (writingEditor != null && !writingEditor.IsDisposed)
            writingEditor.Text = instructions;
        ClearResult();
        RenderStep(HasAssignment() ? 3 : 1);
        SetStatus("Using preset “" + preset.Name + "”.");
    }
}

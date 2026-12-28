using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace ScreenMimic
{
    internal sealed class BufferedListView : ListView
    {
        public BufferedListView()
        {
            DoubleBuffered = true;
        }
    }

    public sealed class MainForm : Form
    {
        private readonly InputHookManager _hooks = new InputHookManager();
        private readonly PlaybackEngine _playback = new PlaybackEngine();
        private readonly List<MacroAction> _actions = new List<MacroAction>();
        private readonly System.Windows.Forms.Timer _countdownTimer = new System.Windows.Forms.Timer();
        private readonly System.Windows.Forms.Timer _cursorTimer = new System.Windows.Forms.Timer();

        private bool _isRecording;
        private int _recordCountdownRemaining;
        private bool _isClosing;

        // Top bar buttons
        private Button _btnRecord;
        private Button _btnPlayPause;
        private Button _btnStop;
        private Button _btnOpen;
        private Button _btnSave;
        private Button _btnClear;

        // Recording options
        private CheckBox _chkRecClicks;
        private CheckBox _chkRecWheel;
        private CheckBox _chkRecMoves;
        private CheckBox _chkRecKeys;
        private CheckBox _chkAppendRecord;
        private NumericUpDown _numRecDelay;

        // Playback options
        private NumericUpDown _numRepeat;
        private CheckBox _chkInfinite;
        private NumericUpDown _numInterval;
        private ComboBox _cmbIntervalUnit;
        private ComboBox _cmbFrequencyMode;
        private ComboBox _cmbSpeed;
        private CheckBox _chkFixedDelay;
        private NumericUpDown _numFixedDelay;
        private NumericUpDown _numJitter;
        private NumericUpDown _numPlayDelay;

        // Safety & Window options
        private CheckBox _chkFailsafe;
        private CheckBox _chkAlwaysOnTop;
        private CheckBox _chkMinimizeOnPlay;

        // Action list & editing
        private Label _lblActionsHeader;
        private BufferedListView _listActions;
        private Button _btnAddWait;
        private Button _btnEditDelay;
        private Button _btnDeleteSelected;
        private Button _btnMoveUp;
        private Button _btnMoveDown;

        // Status & tray
        private StatusStrip _statusStrip;
        private ToolStripStatusLabel _lblStatus;
        private ToolStripStatusLabel _lblCursorPos;
        private NotifyIcon _trayIcon;
        private Icon _appIcon;

        public MainForm()
        {
            Text = "ScreenMimic — Lightweight Macro Recorder & Auto-Clicker";
            MinimumSize = new Size(860, 620);
            Size = new Size(940, 670);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Segoe UI", 9F, FontStyle.Regular);
            BackColor = Color.FromArgb(245, 247, 250);
            AutoScaleMode = AutoScaleMode.Dpi;

            _appIcon = CreateAppIcon(Color.FromArgb(37, 99, 235));
            Icon = _appIcon;

            BuildUi();
            SetupTray();
            WireEvents();

            _hooks.Install(Handle);
            _hooks.ActionRecorded += OnHookActionRecorded;
            _hooks.HotkeyRecordToggle += () => BeginInvoke((Action)ToggleRecord);
            _hooks.HotkeyPlayPauseToggle += () => BeginInvoke((Action)TogglePlayPause);
            _hooks.HotkeyEmergencyStop += () => BeginInvoke((Action)EmergencyStop);

            _playback.ProgressChanged += (loop, total, step, totalSteps) =>
            {
                if (IsDisposed) return;
                BeginInvoke((Action)(() =>
                {
                    string loopStr = total == 0 ? (loop + "/∞") : (loop + "/" + total);
                    SetStatus("Playing — Loop " + loopStr + " | Step " + step + "/" + totalSteps + " (F10 Pause, Esc Stop)");
                }));
            };
            _playback.StatusChanged += msg =>
            {
                if (IsDisposed) return;
                BeginInvoke((Action)(() => SetStatus(msg)));
            };
            _playback.PlaybackCompleted += reason =>
            {
                if (IsDisposed) return;
                BeginInvoke((Action)(() => OnPlaybackFinished(reason)));
            };

            _countdownTimer.Interval = 1000;
            _countdownTimer.Tick += OnRecordCountdownTick;

            _cursorTimer.Interval = 100;
            _cursorTimer.Tick += OnCursorTimerTick;
            _cursorTimer.Start();

            UpdateUiState();
        }

        private void BuildUi()
        {
            var root = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 3,
                ColumnCount = 1,
                Padding = new Padding(0),
                Margin = new Padding(0)
            };
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));
            root.RowStyles.Add(new RowStyle(SizeType.AutoSize));

            // 1. Top Toolbar
            var topBar = new Panel
            {
                Dock = DockStyle.Top,
                Height = 56,
                BackColor = Color.FromArgb(24, 30, 41),
                Padding = new Padding(12, 10, 12, 10)
            };

            _btnRecord = CreateActionButton("● Record (F9)", Color.FromArgb(220, 38, 38), Color.White, 132);
            _btnRecord.Location = new Point(12, 10);

            _btnPlayPause = CreateActionButton("▶ Play (F10)", Color.FromArgb(22, 163, 74), Color.White, 132);
            _btnPlayPause.Location = new Point(152, 10);

            _btnStop = CreateActionButton("■ Stop (Esc)", Color.FromArgb(71, 85, 105), Color.White, 118);
            _btnStop.Location = new Point(292, 10);

            _btnOpen = CreateActionButton("Open...", Color.FromArgb(51, 65, 85), Color.White, 84);
            _btnOpen.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnOpen.Location = new Point(topBar.Width - 282, 10);

            _btnSave = CreateActionButton("Save...", Color.FromArgb(51, 65, 85), Color.White, 84);
            _btnSave.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnSave.Location = new Point(topBar.Width - 190, 10);

            _btnClear = CreateActionButton("Clear", Color.FromArgb(51, 65, 85), Color.White, 80);
            _btnClear.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnClear.Location = new Point(topBar.Width - 98, 10);

            topBar.Controls.AddRange(new Control[] { _btnRecord, _btnPlayPause, _btnStop, _btnOpen, _btnSave, _btnClear });
            root.Controls.Add(topBar, 0, 0);

            // 2. Main Split Content
            var contentGrid = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                RowCount = 1,
                Padding = new Padding(10, 10, 10, 6)
            };
            contentGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 355F));
            contentGrid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            contentGrid.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            // Left Options Column (scrollable if needed on smaller screens)
            var leftScroll = new Panel
            {
                Dock = DockStyle.Fill,
                AutoScroll = true,
                Padding = new Padding(0, 0, 6, 0)
            };

            var leftStack = new FlowLayoutPanel
            {
                Dock = DockStyle.Top,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                AutoSizeMode = AutoSizeMode.GrowAndShrink
            };

            leftStack.Controls.Add(BuildRecordingGroup());
            leftStack.Controls.Add(BuildPlaybackGroup());
            leftStack.Controls.Add(BuildSafetyGroup());
            leftScroll.Controls.Add(leftStack);

            // Right Actions Panel
            var rightPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                RowCount = 2,
                ColumnCount = 1,
                BackColor = Color.White,
                Padding = new Padding(10)
            };
            rightPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            rightPanel.RowStyles.Add(new RowStyle(SizeType.Percent, 100F));

            var rightHeader = new Panel { Dock = DockStyle.Top, Height = 34 };
            _lblActionsHeader = new Label
            {
                Text = "Recorded Actions (0)",
                Font = new Font("Segoe UI Semibold", 10F, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                AutoSize = true,
                Location = new Point(0, 6)
            };

            var editBar = new FlowLayoutPanel
            {
                Dock = DockStyle.Right,
                AutoSize = true,
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = false
            };
            _btnAddWait = CreateSmallButton("+ Wait");
            _btnEditDelay = CreateSmallButton("Edit Delay");
            _btnMoveUp = CreateSmallButton("↑");
            _btnMoveDown = CreateSmallButton("↓");
            _btnDeleteSelected = CreateSmallButton("Delete");
            editBar.Controls.AddRange(new Control[] { _btnAddWait, _btnEditDelay, _btnMoveUp, _btnMoveDown, _btnDeleteSelected });

            rightHeader.Controls.Add(_lblActionsHeader);
            rightHeader.Controls.Add(editBar);

            _listActions = new BufferedListView
            {
                Dock = DockStyle.Fill,
                View = View.Details,
                FullRowSelect = true,
                GridLines = true,
                HideSelection = false,
                BorderStyle = BorderStyle.FixedSingle
            };
            _listActions.Columns.Add("#", 46, HorizontalAlignment.Right);
            _listActions.Columns.Add("Delay (ms)", 82, HorizontalAlignment.Right);
            _listActions.Columns.Add("Action", 112, HorizontalAlignment.Left);
            _listActions.Columns.Add("Details / Position / Key", 270, HorizontalAlignment.Left);

            rightPanel.Controls.Add(rightHeader, 0, 0);
            rightPanel.Controls.Add(_listActions, 0, 1);

            contentGrid.Controls.Add(leftScroll, 0, 0);
            contentGrid.Controls.Add(rightPanel, 1, 0);
            root.Controls.Add(contentGrid, 0, 1);

            // 3. Status Strip
            _statusStrip = new StatusStrip { SizingGrip = true };
            _lblStatus = new ToolStripStatusLabel("Ready — Press F9 to Record, F10 to Play/Pause, Esc to Stop")
            {
                Spring = true,
                TextAlign = ContentAlignment.MiddleLeft
            };
            _lblCursorPos = new ToolStripStatusLabel("Cursor: (0, 0)")
            {
                BorderSides = ToolStripStatusLabelBorderSides.Left,
                AutoSize = false,
                Width = 140,
                TextAlign = ContentAlignment.MiddleRight
            };
            _statusStrip.Items.AddRange(new ToolStripItem[] { _lblStatus, _lblCursorPos });
            root.Controls.Add(_statusStrip, 0, 2);

            Controls.Add(root);
        }

        private GroupBox BuildRecordingGroup()
        {
            var grp = new GroupBox
            {
                Text = "Recording Options",
                Width = 328,
                Height = 136,
                Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                BackColor = Color.White,
                Margin = new Padding(0, 0, 0, 8)
            };

            var regular = new Font("Segoe UI", 9F, FontStyle.Regular);
            _chkRecClicks = new CheckBox { Text = "Mouse clicks", Checked = true, Location = new Point(14, 24), AutoSize = true, Font = regular };
            _chkRecWheel = new CheckBox { Text = "Scroll wheel", Checked = true, Location = new Point(160, 24), AutoSize = true, Font = regular };
            _chkRecMoves = new CheckBox { Text = "Mouse moves", Checked = false, Location = new Point(14, 50), AutoSize = true, Font = regular };
            _chkRecKeys = new CheckBox { Text = "Keyboard keys", Checked = true, Location = new Point(160, 50), AutoSize = true, Font = regular };
            _chkAppendRecord = new CheckBox { Text = "Append to current list", Checked = false, Location = new Point(14, 76), AutoSize = true, Font = regular };

            var lblDelay = new Label { Text = "Start delay (sec):", Location = new Point(14, 104), AutoSize = true, Font = regular };
            _numRecDelay = new NumericUpDown { Location = new Point(125, 101), Width = 64, Minimum = 0, Maximum = 30, Value = 0, Font = regular };

            grp.Controls.AddRange(new Control[]
            {
                _chkRecClicks, _chkRecWheel, _chkRecMoves, _chkRecKeys, _chkAppendRecord, lblDelay, _numRecDelay
            });
            return grp;
        }

        private GroupBox BuildPlaybackGroup()
        {
            var grp = new GroupBox
            {
                Text = "Repeat, Interval & Speed",
                Width = 328,
                Height = 266,
                Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                BackColor = Color.White,
                Margin = new Padding(0, 0, 0, 8)
            };

            var regular = new Font("Segoe UI", 9F, FontStyle.Regular);

            var lblRepeat = new Label { Text = "Repeat count:", Location = new Point(14, 27), AutoSize = true, Font = regular };
            _numRepeat = new NumericUpDown { Location = new Point(132, 24), Width = 74, Minimum = 1, Maximum = 1000000, Value = 1, Font = regular };
            _chkInfinite = new CheckBox { Text = "Infinite", Location = new Point(216, 26), AutoSize = true, Font = regular };

            var lblInterval = new Label { Text = "Interval:", Location = new Point(14, 60), AutoSize = true, Font = regular };
            _numInterval = new NumericUpDown { Location = new Point(132, 57), Width = 74, Minimum = 0, Maximum = 86400000, DecimalPlaces = 1, Value = 1000, Font = regular };
            _cmbIntervalUnit = new ComboBox
            {
                Location = new Point(214, 57),
                Width = 98,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = regular
            };
            _cmbIntervalUnit.Items.AddRange(new object[] { "ms", "seconds", "minutes" });
            _cmbIntervalUnit.SelectedIndex = 0;

            var lblFreq = new Label { Text = "How often:", Location = new Point(14, 93), AutoSize = true, Font = regular };
            _cmbFrequencyMode = new ComboBox
            {
                Location = new Point(132, 90),
                Width = 180,
                DropDownStyle = ComboBoxStyle.DropDownList,
                Font = regular
            };
            _cmbFrequencyMode.Items.AddRange(new object[]
            {
                "Wait interval after each run",
                "Run every interval (schedule)"
            });
            _cmbFrequencyMode.SelectedIndex = 0;

            var lblSpeed = new Label { Text = "Playback speed:", Location = new Point(14, 127), AutoSize = true, Font = regular };
            _cmbSpeed = new ComboBox
            {
                Location = new Point(132, 124),
                Width = 180,
                DropDownStyle = ComboBoxStyle.DropDown,
                Font = regular
            };
            _cmbSpeed.Items.AddRange(new object[] { "0.25x", "0.5x", "1.0x", "1.5x", "2.0x", "5.0x", "10.0x" });
            _cmbSpeed.SelectedIndex = 2;

            _chkFixedDelay = new CheckBox { Text = "Fixed delay (ms):", Location = new Point(14, 160), AutoSize = true, Font = regular };
            _numFixedDelay = new NumericUpDown { Location = new Point(148, 158), Width = 74, Minimum = 0, Maximum = 60000, Value = 50, Enabled = false, Font = regular };

            var lblJitter = new Label { Text = "Random jitter (± ms):", Location = new Point(14, 194), AutoSize = true, Font = regular };
            _numJitter = new NumericUpDown { Location = new Point(148, 191), Width = 74, Minimum = 0, Maximum = 10000, Value = 0, Font = regular };

            var lblPlayDelay = new Label { Text = "Start delay (sec):", Location = new Point(14, 227), AutoSize = true, Font = regular };
            _numPlayDelay = new NumericUpDown { Location = new Point(148, 224), Width = 74, Minimum = 0, Maximum = 60, Value = 1, Font = regular };

            grp.Controls.AddRange(new Control[]
            {
                lblRepeat, _numRepeat, _chkInfinite,
                lblInterval, _numInterval, _cmbIntervalUnit,
                lblFreq, _cmbFrequencyMode,
                lblSpeed, _cmbSpeed,
                _chkFixedDelay, _numFixedDelay,
                lblJitter, _numJitter,
                lblPlayDelay, _numPlayDelay
            });
            return grp;
        }

        private GroupBox BuildSafetyGroup()
        {
            var grp = new GroupBox
            {
                Text = "Safety & Window",
                Width = 328,
                Height = 106,
                Font = new Font("Segoe UI Semibold", 9F, FontStyle.Bold),
                ForeColor = Color.FromArgb(30, 41, 59),
                BackColor = Color.White,
                Margin = new Padding(0)
            };

            var regular = new Font("Segoe UI", 9F, FontStyle.Regular);
            _chkFailsafe = new CheckBox { Text = "Corner failsafe (move mouse to 0,0 to abort)", Checked = true, Location = new Point(14, 24), AutoSize = true, Font = regular };
            _chkAlwaysOnTop = new CheckBox { Text = "Always on top", Checked = false, Location = new Point(14, 50), AutoSize = true, Font = regular };
            _chkMinimizeOnPlay = new CheckBox { Text = "Minimize window while playing", Checked = false, Location = new Point(14, 76), AutoSize = true, Font = regular };

            grp.Controls.AddRange(new Control[] { _chkFailsafe, _chkAlwaysOnTop, _chkMinimizeOnPlay });
            return grp;
        }

        private static Button CreateActionButton(string text, Color back, Color fore, int width)
        {
            var btn = new Button
            {
                Text = text,
                Width = width,
                Height = 36,
                FlatStyle = FlatStyle.Flat,
                BackColor = back,
                ForeColor = fore,
                Font = new Font("Segoe UI Semibold", 9.5F, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btn.FlatAppearance.BorderSize = 0;
            return btn;
        }

        private static Button CreateSmallButton(string text)
        {
            return new Button
            {
                Text = text,
                AutoSize = true,
                Height = 26,
                FlatStyle = FlatStyle.System,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Regular),
                Margin = new Padding(4, 0, 0, 0)
            };
        }

        private void SetupTray()
        {
            var menu = new ContextMenuStrip();
            menu.Items.Add("Show Window", null, (s, e) => RestoreFromTray());
            menu.Items.Add("Record / Stop (F9)", null, (s, e) => ToggleRecord());
            menu.Items.Add("Play / Pause (F10)", null, (s, e) => TogglePlayPause());
            menu.Items.Add("Emergency Stop (Esc)", null, (s, e) => EmergencyStop());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, (s, e) => { _isClosing = true; Close(); });

            _trayIcon = new NotifyIcon
            {
                Icon = _appIcon,
                Text = "ScreenMimic",
                Visible = true,
                ContextMenuStrip = menu
            };
            _trayIcon.DoubleClick += (s, e) => RestoreFromTray();
        }

        private void WireEvents()
        {
            _btnRecord.Click += (s, e) => ToggleRecord();
            _btnPlayPause.Click += (s, e) => TogglePlayPause();
            _btnStop.Click += (s, e) => EmergencyStop();
            _btnOpen.Click += (s, e) => OpenMacro();
            _btnSave.Click += (s, e) => SaveMacro();
            _btnClear.Click += (s, e) => ClearActions();

            _chkInfinite.CheckedChanged += (s, e) => _numRepeat.Enabled = !_chkInfinite.Checked;
            _chkFixedDelay.CheckedChanged += (s, e) =>
            {
                _numFixedDelay.Enabled = _chkFixedDelay.Checked;
                _cmbSpeed.Enabled = !_chkFixedDelay.Checked;
            };
            _chkAlwaysOnTop.CheckedChanged += (s, e) => TopMost = _chkAlwaysOnTop.Checked;

            _btnAddWait.Click += (s, e) => AddWaitAction();
            _btnEditDelay.Click += (s, e) => EditSelectedDelay();
            _btnDeleteSelected.Click += (s, e) => DeleteSelectedActions();
            _btnMoveUp.Click += (s, e) => MoveSelected(-1);
            _btnMoveDown.Click += (s, e) => MoveSelected(1);
            _listActions.DoubleClick += (s, e) => EditSelectedDelay();
        }

        private void ToggleRecord()
        {
            if (_playback.IsRunning) return;

            if (_isRecording || _countdownTimer.Enabled)
            {
                StopRecording();
            }
            else
            {
                StartRecordingFlow();
            }
        }

        private void StartRecordingFlow()
        {
            if (!_chkAppendRecord.Checked)
            {
                _actions.Clear();
                RefreshActionList();
            }

            int delaySec = (int)_numRecDelay.Value;
            if (delaySec > 0)
            {
                _recordCountdownRemaining = delaySec;
                SetStatus("Recording starts in " + _recordCountdownRemaining + "s... (Esc to cancel)");
                _countdownTimer.Start();
                UpdateUiState();
            }
            else
            {
                BeginActualRecording();
            }
        }

        private void OnRecordCountdownTick(object sender, EventArgs e)
        {
            _recordCountdownRemaining--;
            if (_recordCountdownRemaining <= 0)
            {
                _countdownTimer.Stop();
                BeginActualRecording();
            }
            else
            {
                SetStatus("Recording starts in " + _recordCountdownRemaining + "s... (Esc to cancel)");
            }
        }

        private void BeginActualRecording()
        {
            _hooks.SetIgnoredWindow(Handle);
            _hooks.StartRecording(new RecordOptions
            {
                RecordClicks = _chkRecClicks.Checked,
                RecordWheel = _chkRecWheel.Checked,
                RecordMouseMove = _chkRecMoves.Checked,
                RecordDragMoves = true,
                RecordKeyboard = _chkRecKeys.Checked,
                MinMoveIntervalMs = 16,
                MinMoveDistancePx = 4,
                StartDelaySec = (int)_numRecDelay.Value
            });
            _isRecording = true;
            SetStatus("Recording... Perform your clicks/actions (Press F9 or Esc to stop)");
            UpdateUiState();
        }

        private void StopRecording()
        {
            _countdownTimer.Stop();
            _hooks.StopRecording();
            _isRecording = false;
            SetStatus("Recorded " + _actions.Count + " action(s). Ready to play (F10).");
            UpdateUiState();
        }

        private void OnHookActionRecorded(MacroAction action)
        {
            if (IsDisposed) return;
            BeginInvoke((Action)(() =>
            {
                if (!_isRecording) return;
                _actions.Add(action);
                AppendActionRow(_actions.Count, action);
                _lblActionsHeader.Text = "Recorded Actions (" + _actions.Count + ")";
            }));
        }

        private void TogglePlayPause()
        {
            if (_isRecording || _countdownTimer.Enabled) return;

            if (_playback.IsRunning)
            {
                _playback.TogglePause();
                UpdateUiState();
                return;
            }

            if (_actions.Count == 0)
            {
                SetStatus("No actions recorded yet. Press F9 to record first.");
                return;
            }

            var opts = BuildPlaybackOptions();
            if (opts.MinimizeDuringPlay && WindowState != FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Minimized;
            }

            _hooks.SetPlaybackState(true);
            _playback.Start(_actions, opts);
            SetStatus("Playing... (F10 to Pause, Esc to Stop)");
            UpdateUiState();
        }

        private void EmergencyStop()
        {
            if (_isRecording || _countdownTimer.Enabled)
            {
                StopRecording();
                return;
            }
            if (_playback.IsRunning)
            {
                _playback.Stop();
                SetStatus("Stopping playback...");
            }
        }

        private void OnPlaybackFinished(string reason)
        {
            _hooks.SetPlaybackState(false);
            if (_chkMinimizeOnPlay.Checked && WindowState == FormWindowState.Minimized)
            {
                RestoreFromTray();
            }
            SetStatus("Playback finished: " + reason);
            UpdateUiState();
        }

        private PlaybackOptions BuildPlaybackOptions()
        {
            TimeUnit unit = TimeUnit.Milliseconds;
            if (_cmbIntervalUnit.SelectedIndex == 1) unit = TimeUnit.Seconds;
            else if (_cmbIntervalUnit.SelectedIndex == 2) unit = TimeUnit.Minutes;

            FrequencyMode freq = _cmbFrequencyMode.SelectedIndex == 1
                ? FrequencyMode.ScheduleEveryInterval
                : FrequencyMode.WaitAfterEachRun;

            return new PlaybackOptions
            {
                Infinite = _chkInfinite.Checked,
                RepeatCount = (int)_numRepeat.Value,
                IntervalValue = (double)_numInterval.Value,
                IntervalUnit = unit,
                Frequency = freq,
                SpeedMultiplier = ParseSpeedMultiplier(_cmbSpeed.Text),
                UseFixedDelay = _chkFixedDelay.Checked,
                FixedDelayMs = (int)_numFixedDelay.Value,
                JitterMs = (int)_numJitter.Value,
                StartDelaySec = (int)_numPlayDelay.Value,
                CornerFailsafe = _chkFailsafe.Checked,
                MinimizeDuringPlay = _chkMinimizeOnPlay.Checked
            };
        }

        private static double ParseSpeedMultiplier(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return 1.0;
            string cleaned = text.Trim().TrimEnd('x', 'X');
            double val;
            if (double.TryParse(cleaned, NumberStyles.Float, CultureInfo.InvariantCulture, out val) && val > 0.01 && val <= 100.0)
            {
                return val;
            }
            return 1.0;
        }

        private void UpdateUiState()
        {
            bool playing = _playback.IsRunning;
            bool recording = _isRecording || _countdownTimer.Enabled;
            bool busy = playing || recording;

            _btnRecord.Enabled = !playing;
            _btnRecord.Text = recording ? "■ Stop Rec (F9)" : "● Record (F9)";
            _btnRecord.BackColor = recording ? Color.FromArgb(153, 27, 27) : Color.FromArgb(220, 38, 38);

            _btnPlayPause.Enabled = !recording;
            if (!playing)
            {
                _btnPlayPause.Text = "▶ Play (F10)";
                _btnPlayPause.BackColor = Color.FromArgb(22, 163, 74);
            }
            else if (_playback.IsPaused)
            {
                _btnPlayPause.Text = "▶ Resume (F10)";
                _btnPlayPause.BackColor = Color.FromArgb(217, 119, 6);
            }
            else
            {
                _btnPlayPause.Text = "⏸ Pause (F10)";
                _btnPlayPause.BackColor = Color.FromArgb(234, 88, 12);
            }

            _btnStop.Enabled = busy;
            _btnStop.BackColor = busy ? Color.FromArgb(30, 41, 59) : Color.FromArgb(100, 116, 139);

            _btnOpen.Enabled = !busy;
            _btnSave.Enabled = !busy && _actions.Count > 0;
            _btnClear.Enabled = !busy && _actions.Count > 0;

            _btnAddWait.Enabled = !busy;
            _btnEditDelay.Enabled = !busy;
            _btnDeleteSelected.Enabled = !busy;
            _btnMoveUp.Enabled = !busy;
            _btnMoveDown.Enabled = !busy;

            _lblActionsHeader.Text = "Recorded Actions (" + _actions.Count + ")";
        }

        private void AppendActionRow(int index, MacroAction act)
        {
            var item = new ListViewItem(index.ToString());
            item.SubItems.Add(act.DelayMs.ToString());
            item.SubItems.Add(act.GetCategoryLabel());
            item.SubItems.Add(act.GetDetailsLabel());
            _listActions.Items.Add(item);
            if (_listActions.Items.Count > 0)
            {
                item.EnsureVisible();
            }
        }

        private void RefreshActionList()
        {
            _listActions.BeginUpdate();
            _listActions.Items.Clear();
            for (int i = 0; i < _actions.Count; i++)
            {
                var act = _actions[i];
                var item = new ListViewItem((i + 1).ToString());
                item.SubItems.Add(act.DelayMs.ToString());
                item.SubItems.Add(act.GetCategoryLabel());
                item.SubItems.Add(act.GetDetailsLabel());
                _listActions.Items.Add(item);
            }
            _listActions.EndUpdate();
            UpdateUiState();
        }

        private void AddWaitAction()
        {
            int? ms = PromptForMilliseconds("Add Wait Step", "Wait duration (ms):", 500);
            if (!ms.HasValue) return;

            var wait = new MacroAction { Kind = ActionKind.Wait, DelayMs = ms.Value };
            int insertIndex = _listActions.SelectedIndices.Count > 0
                ? _listActions.SelectedIndices[0] + 1
                : _actions.Count;
            _actions.Insert(insertIndex, wait);
            RefreshActionList();
            if (insertIndex < _listActions.Items.Count)
            {
                _listActions.Items[insertIndex].Selected = true;
            }
        }

        private void EditSelectedDelay()
        {
            if (_listActions.SelectedIndices.Count == 0) return;
            int firstIdx = _listActions.SelectedIndices[0];
            int current = _actions[firstIdx].DelayMs;
            int? updated = PromptForMilliseconds("Edit Delay", "Delay before step (ms):", current);
            if (!updated.HasValue) return;

            foreach (int idx in _listActions.SelectedIndices)
            {
                _actions[idx].DelayMs = updated.Value;
            }
            RefreshActionList();
        }

        private void DeleteSelectedActions()
        {
            if (_listActions.SelectedIndices.Count == 0) return;
            var toRemove = new List<int>();
            foreach (int idx in _listActions.SelectedIndices) toRemove.Add(idx);
            toRemove.Sort();
            for (int i = toRemove.Count - 1; i >= 0; i--)
            {
                _actions.RemoveAt(toRemove[i]);
            }
            RefreshActionList();
        }

        private void MoveSelected(int delta)
        {
            if (_listActions.SelectedIndices.Count != 1) return;
            int idx = _listActions.SelectedIndices[0];
            int target = idx + delta;
            if (target < 0 || target >= _actions.Count) return;

            var tmp = _actions[idx];
            _actions[idx] = _actions[target];
            _actions[target] = tmp;
            RefreshActionList();
            _listActions.Items[target].Selected = true;
            _listActions.Items[target].EnsureVisible();
        }

        private void ClearActions()
        {
            _actions.Clear();
            RefreshActionList();
            SetStatus("Cleared all recorded actions.");
        }

        private void SaveMacro()
        {
            if (_actions.Count == 0) return;
            using (var dlg = new SaveFileDialog())
            {
                dlg.Filter = "ScreenMimic Macro (*.mimic;*.json)|*.mimic;*.json|All Files (*.*)|*.*";
                dlg.DefaultExt = "mimic";
                dlg.FileName = "macro.mimic";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                var doc = new MacroDocument
                {
                    Name = Path.GetFileNameWithoutExtension(dlg.FileName),
                    Actions = new List<MacroAction>(_actions)
                };
                doc.SaveToFile(dlg.FileName);
                SetStatus("Saved " + _actions.Count + " action(s) to " + Path.GetFileName(dlg.FileName));
            }
        }

        private void OpenMacro()
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Filter = "ScreenMimic Macro (*.mimic;*.json)|*.mimic;*.json|All Files (*.*)|*.*";
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                try
                {
                    MacroDocument doc = MacroDocument.LoadFromFile(dlg.FileName);
                    _actions.Clear();
                    if (doc != null && doc.Actions != null)
                    {
                        _actions.AddRange(doc.Actions);
                    }
                    RefreshActionList();
                    SetStatus("Loaded " + _actions.Count + " action(s) from " + Path.GetFileName(dlg.FileName));
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this, "Could not open macro file:\n" + ex.Message, "Open Error",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private int? PromptForMilliseconds(string title, string label, int initialValue)
        {
            using (var form = new Form())
            {
                form.Text = title;
                form.FormBorderStyle = FormBorderStyle.FixedDialog;
                form.MaximizeBox = false;
                form.MinimizeBox = false;
                form.StartPosition = FormStartPosition.CenterParent;
                form.ClientSize = new Size(290, 120);
                form.Font = Font;

                var lbl = new Label { Text = label, Location = new Point(14, 16), AutoSize = true };
                var num = new NumericUpDown
                {
                    Location = new Point(14, 40),
                    Width = 260,
                    Minimum = 0,
                    Maximum = 3600000,
                    Value = Math.Min(3600000, Math.Max(0, initialValue))
                };
                var ok = new Button { Text = "OK", DialogResult = DialogResult.OK, Location = new Point(116, 80), Width = 75 };
                var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Location = new Point(199, 80), Width = 75 };

                form.Controls.AddRange(new Control[] { lbl, num, ok, cancel });
                form.AcceptButton = ok;
                form.CancelButton = cancel;

                if (form.ShowDialog(this) == DialogResult.OK)
                {
                    return (int)num.Value;
                }
                return null;
            }
        }

        private void OnCursorTimerTick(object sender, EventArgs e)
        {
            NativeMethods.POINT pt;
            if (NativeMethods.GetCursorPos(out pt))
            {
                _lblCursorPos.Text = "Cursor: (" + pt.x + ", " + pt.y + ")";
            }
        }

        private void SetStatus(string text)
        {
            _lblStatus.Text = text;
            if (_trayIcon != null)
            {
                string tray = "ScreenMimic: " + text;
                _trayIcon.Text = tray.Length > 63 ? tray.Substring(0, 63) : tray;
            }
        }

        private void RestoreFromTray()
        {
            Show();
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }
            Activate();
        }

        private static Icon CreateAppIcon(Color bg)
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using (var brush = new SolidBrush(bg))
                {
                    g.FillEllipse(brush, 1, 1, 30, 30);
                }
                // Draw a crisp cursor pointer silhouette inside
                var pts = new[]
                {
                    new Point(11, 7),
                    new Point(11, 23),
                    new Point(15, 19),
                    new Point(19, 25),
                    new Point(22, 23),
                    new Point(18, 17),
                    new Point(23, 17)
                };
                g.FillPolygon(Brushes.White, pts);
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_isClosing && e.CloseReason == CloseReason.UserClosing && (_isRecording || _playback.IsRunning))
            {
                EmergencyStop();
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _countdownTimer.Dispose();
                _cursorTimer.Dispose();
                _playback.Stop();
                _hooks.Dispose();
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                }
                if (_appIcon != null)
                {
                    _appIcon.Dispose();
                }
            }
            base.Dispose(disposing);
        }
    }
}

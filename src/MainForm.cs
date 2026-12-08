using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AulaSocdSwitcher
{
    public class MainForm : Form
    {
        private const string StartupRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupValueName = "AulaSocdSwitcher";

        private static readonly Color BgWindow = Color.FromArgb(18, 21, 28);
        private static readonly Color BgCard = Color.FromArgb(26, 31, 42);
        private static readonly Color BgInput = Color.FromArgb(34, 40, 54);
        private static readonly Color BorderCard = Color.FromArgb(46, 54, 72);
        private static readonly Color TextPrimary = Color.FromArgb(240, 244, 250);
        private static readonly Color TextMuted = Color.FromArgb(156, 168, 190);
        private static readonly Color AccentBlue = Color.FromArgb(59, 130, 246);
        private static readonly Color AccentGreen = Color.FromArgb(34, 197, 94);
        private static readonly Color AccentRed = Color.FromArgb(239, 68, 68);
        private static readonly Color AccentAmber = Color.FromArgb(245, 158, 11);

        private readonly string _baseDir;
        private readonly string _configPath;
        private readonly string _logPath;
        private readonly AppConfig _config;
        private readonly bool _startMinimized;
        private readonly EventWaitHandle _showUiEvent;

        private readonly NotifyIcon _notify;
        private readonly ToolStripMenuItem _trayStatus;
        private readonly ToolStripMenuItem _trayToggleMonitor;
        private readonly System.Windows.Forms.Timer _pollTimer;

        private readonly Icon _iconSocdOn;
        private readonly Icon _iconSocdOff;
        private readonly Icon _iconWarn;

        // UI Controls
        private Label _lblBadge;
        private Label _lblDeviceSubtitle;
        private Label _lblProfileStatus;
        private Button _btnSocdOn;
        private Button _btnSocdOff;
        private Button _btnRefreshDevice;
        private Button _btnSaveNormal;
        private Button _btnSaveCs2;

        private CheckBox _chkAutoMonitor;
        private ComboBox _cmbIdleDefault;
        private ListView _lvRules;
        private TextBox _txtNewProcess;
        private ComboBox _cmbNewAction;
        private Button _btnToggleAction;
        private Button _btnRemoveRule;

        private CheckBox _chkStartup;
        private CheckBox _chkMinToTray;
        private CheckBox _chkNotifications;
        private TextBox _txtLog;

        private bool _allowClose = false;
        private bool _updatingUi = false;
        private bool _busy = false;
        private string _appliedAction = ""; // ACTION_ENABLE_SOCD | ACTION_DISABLE_SOCD
        private DateTime _lastErrorAt = DateTime.MinValue;
        private volatile bool _stopSignalThread = false;

        public MainForm(string baseDir, AppConfig config, bool startMinimized, EventWaitHandle showUiEvent)
        {
            _baseDir = baseDir;
            _configPath = Path.Combine(baseDir, "config.json");
            _logPath = Path.Combine(baseDir, "watcher.log");
            _config = config;
            _startMinimized = startMinimized;
            _showUiEvent = showUiEvent;

            _iconSocdOn = CreateCircleIcon(AccentRed);    // Vermelho: SOCD ON (Normal / Valorant)
            _iconSocdOff = CreateCircleIcon(AccentGreen); // Verde: SOCD OFF (CS2 / seguro)
            _iconWarn = CreateCircleIcon(AccentAmber);    // Amarelo: aguardando/erro

            Text = "AULA HE SOCD & Profile Switcher";
            Icon = _iconSocdOn;
            Size = new Size(760, 680);
            MinimumSize = new Size(740, 640);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgWindow;
            ForeColor = TextPrimary;
            Font = new Font("Segoe UI", 9.5f);

            BuildLayout();

            // Tray Icon
            var trayMenu = new ContextMenuStrip();
            _trayStatus = new ToolStripMenuItem("Status: iniciando...") { Enabled = false };
            trayMenu.Items.Add(_trayStatus);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Abrir janela", null, (s, e) => RestoreFromTray());
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Ativar SOCD agora (Normal)", null, (s, e) => ApplySocdAsync(true, "manual"));
            trayMenu.Items.Add("Desativar SOCD agora (CS2)", null, (s, e) => ApplySocdAsync(false, "manual"));
            _trayToggleMonitor = new ToolStripMenuItem("Monitoramento automatico")
            {
                CheckOnClick = true,
                Checked = _config.AutoMonitorEnabled
            };
            _trayToggleMonitor.Click += (s, e) =>
            {
                _chkAutoMonitor.Checked = _trayToggleMonitor.Checked;
            };
            trayMenu.Items.Add(_trayToggleMonitor);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Sair", null, (s, e) => ExitApplication());

            _notify = new NotifyIcon
            {
                Icon = _iconSocdOn,
                Text = "AULA HE SOCD Switcher",
                Visible = true,
                ContextMenuStrip = trayMenu
            };
            _notify.DoubleClick += (s, e) => RestoreFromTray();

            LoadConfigIntoUi();
            UpdateProfileStatusLabel();

            // Estado inicial sem trafego HID desnecessario se nenhum processo de desativacao estiver aberto
            var initEval = ProcessMonitor.Evaluate(_config);
            if (_config.AutoMonitorEnabled && initEval.DesiredAction == AppConfig.ACTION_DISABLE_SOCD)
            {
                Log("Iniciado com " + initEval.MatchedProcess + " aberto — aplicara SOCD OFF.");
                UpdateStatusIndicator("DESATIVANDO...", AccentAmber, _iconWarn);
            }
            else
            {
                _appliedAction = AppConfig.ACTION_ENABLE_SOCD;
                UpdateStatusIndicator("SOCD LIGADO", AccentRed, _iconSocdOn);
                Log("Watcher pronto. Monitoramento automatico: " + (_config.AutoMonitorEnabled ? "ATIVO" : "PAUSADO") + ".");
            }

            RefreshRulesRunningStatus(initEval.RunningRuleProcesses);
            RefreshDeviceInfoAsync(silent: true);

            _pollTimer = new System.Windows.Forms.Timer { Interval = _config.PollIntervalMs };
            _pollTimer.Tick += OnPollTick;
            _pollTimer.Start();

            StartSecondInstanceListener();

            if (_startMinimized)
            {
                WindowState = FormWindowState.Minimized;
                ShowInTaskbar = false;
                Load += (s, e) => Hide();
            }
        }

        private void BuildLayout()
        {
            // ---- Header ----
            var header = new Panel
            {
                Location = new Point(16, 12),
                Size = new Size(712, 58),
                Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                BackColor = BgWindow
            };
            var lblTitle = new Label
            {
                Text = "AULA HE SOCD & Profile Switcher",
                Font = new Font("Segoe UI", 14f, FontStyle.Bold),
                ForeColor = TextPrimary,
                Location = new Point(0, 2),
                AutoSize = true
            };
            _lblDeviceSubtitle = new Label
            {
                Text = "Detectando teclado AULA/SONiX HE...",
                Font = new Font("Segoe UI", 9f),
                ForeColor = TextMuted,
                Location = new Point(2, 32),
                Size = new Size(520, 20)
            };
            _lblBadge = new Label
            {
                Text = "SOCD LIGADO",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.White,
                BackColor = AccentRed,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(552, 12),
                Size = new Size(158, 32),
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            header.Controls.Add(lblTitle);
            header.Controls.Add(_lblDeviceSubtitle);
            header.Controls.Add(_lblBadge);
            Controls.Add(header);

            // ---- Card 1: Controle Manual & Perfis ----
            var cardControl = CreateCard(16, 76, 712, 118);
            cardControl.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;

            var lblCard1 = new Label
            {
                Text = "CONTROLE MANUAL DE SOCD E PERFIS",
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = TextMuted,
                Location = new Point(14, 10),
                AutoSize = true
            };
            _lblProfileStatus = new Label
            {
                Text = "Modo: automatico",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(147, 197, 253),
                Location = new Point(320, 10),
                Size = new Size(378, 18),
                TextAlign = ContentAlignment.MiddleRight,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };

            _btnSocdOn = CreateStyledButton("ATIVAR SOCD  (Normal)", 14, 36, 210, 38, AccentRed);
            _btnSocdOn.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _btnSocdOn.Click += (s, e) => ApplySocdAsync(true, "manual");

            _btnSocdOff = CreateStyledButton("DESATIVAR SOCD  (CS2)", 234, 36, 210, 38, AccentGreen);
            _btnSocdOff.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _btnSocdOff.Click += (s, e) => ApplySocdAsync(false, "manual");

            _btnRefreshDevice = CreateStyledButton("Verificar teclado", 566, 36, 132, 38, BgInput, true);
            _btnRefreshDevice.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            _btnRefreshDevice.Click += (s, e) => RefreshDeviceInfoAsync(silent: false);

            var lblSnapHint = new Label
            {
                Text = "Snapshots completos (opcional, inclui cores LED):",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = TextMuted,
                Location = new Point(14, 86),
                AutoSize = true
            };
            _btnSaveNormal = CreateStyledButton("Salvar atual como Normal (SOCD ON)", 296, 80, 198, 28, BgInput, true);
            _btnSaveNormal.Font = new Font("Segoe UI", 8.5f);
            _btnSaveNormal.Click += (s, e) => CaptureProfileAsync("normal");

            _btnSaveCs2 = CreateStyledButton("Salvar atual como CS2 (SOCD OFF)", 502, 80, 196, 28, BgInput, true);
            _btnSaveCs2.Font = new Font("Segoe UI", 8.5f);
            _btnSaveCs2.Click += (s, e) => CaptureProfileAsync("cs2");

            cardControl.Controls.AddRange(new Control[] { lblCard1, _lblProfileStatus, _btnSocdOn, _btnSocdOff, _btnRefreshDevice, lblSnapHint, _btnSaveNormal, _btnSaveCs2 });
            Controls.Add(cardControl);

            // ---- Card 2: Regras por Processo ----
            var cardRules = CreateCard(16, 204, 712, 272);
            cardRules.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            var lblCard2 = new Label
            {
                Text = "REGRAS POR PROCESSO (AUTOMACAO)",
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                ForeColor = TextMuted,
                Location = new Point(14, 10),
                AutoSize = true
            };

            _chkAutoMonitor = new CheckBox
            {
                Text = "Monitoramento automatico ativo",
                Location = new Point(14, 32),
                AutoSize = true,
                ForeColor = TextPrimary
            };
            _chkAutoMonitor.CheckedChanged += (s, e) =>
            {
                if (_updatingUi) return;
                _config.AutoMonitorEnabled = _chkAutoMonitor.Checked;
                if (_trayToggleMonitor != null) _trayToggleMonitor.Checked = _config.AutoMonitorEnabled;
                SaveConfig();
                Log("Monitoramento automatico: " + (_config.AutoMonitorEnabled ? "ATIVADO" : "PAUSADO"));
            };

            var lblIdle = new Label
            {
                Text = "Quando nenhum processo estiver aberto:",
                Location = new Point(282, 34),
                AutoSize = true,
                ForeColor = TextMuted
            };

            _cmbIdleDefault = new ComboBox
            {
                Location = new Point(518, 30),
                Size = new Size(180, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = BgInput,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat,
                Anchor = AnchorStyles.Top | AnchorStyles.Right
            };
            _cmbIdleDefault.Items.Add("Ativar SOCD (Normal)");
            _cmbIdleDefault.Items.Add("Desativar SOCD (CS2)");
            _cmbIdleDefault.Items.Add("Manter estado atual");
            _cmbIdleDefault.SelectedIndexChanged += (s, e) =>
            {
                if (_updatingUi) return;
                if (_cmbIdleDefault.SelectedIndex == 0) _config.DefaultWhenIdle = AppConfig.ACTION_ENABLE_SOCD;
                else if (_cmbIdleDefault.SelectedIndex == 1) _config.DefaultWhenIdle = AppConfig.ACTION_DISABLE_SOCD;
                else _config.DefaultWhenIdle = AppConfig.ACTION_KEEP_CURRENT;
                SaveConfig();
                Log("Padrao sem jogos abertos alterado para: " + _cmbIdleDefault.Text);
            };

            _lvRules = new ListView
            {
                Location = new Point(14, 64),
                Size = new Size(684, 152),
                View = View.Details,
                CheckBoxes = true,
                FullRowSelect = true,
                MultiSelect = false,
                HideSelection = false,
                BackColor = Color.FromArgb(20, 24, 33),
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };
            _lvRules.Columns.Add("Ativo / Processo", 300);
            _lvRules.Columns.Add("Acao quando aberto", 210);
            _lvRules.Columns.Add("Status agora", 148);
            _lvRules.ItemChecked += OnRuleItemChecked;
            _lvRules.DoubleClick += (s, e) => ToggleSelectedRuleAction();
            _lvRules.SelectedIndexChanged += (s, e) =>
            {
                bool hasSel = _lvRules.SelectedItems.Count > 0;
                _btnToggleAction.Enabled = hasSel;
                _btnRemoveRule.Enabled = hasSel;
            };

            // Add / Edit Row
            _txtNewProcess = new TextBox
            {
                Location = new Point(14, 228),
                Size = new Size(194, 26),
                BackColor = BgInput,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.FixedSingle,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };
            _txtNewProcess.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    AddProcessRuleFromInputs();
                }
            };

            var btnPick = CreateStyledButton("Escolher aberto...", 214, 227, 118, 28, BgInput, true);
            btnPick.Font = new Font("Segoe UI", 8.5f);
            btnPick.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnPick.Click += (s, e) =>
            {
                using (var picker = new ProcessPickerForm())
                {
                    if (picker.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(picker.SelectedProcessName))
                        _txtNewProcess.Text = picker.SelectedProcessName;
                }
            };

            _cmbNewAction = new ComboBox
            {
                Location = new Point(338, 228),
                Size = new Size(134, 26),
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = BgInput,
                ForeColor = TextPrimary,
                FlatStyle = FlatStyle.Flat,
                Anchor = AnchorStyles.Bottom | AnchorStyles.Left
            };
            _cmbNewAction.Items.Add("Desativar SOCD");
            _cmbNewAction.Items.Add("Ativar SOCD");
            _cmbNewAction.SelectedIndex = 0;

            var btnAdd = CreateStyledButton("Adicionar", 478, 227, 74, 28, AccentBlue);
            btnAdd.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            btnAdd.Anchor = AnchorStyles.Bottom | AnchorStyles.Left;
            btnAdd.Click += (s, e) => AddProcessRuleFromInputs();

            _btnToggleAction = CreateStyledButton("Alternar", 558, 227, 68, 28, BgInput, true);
            _btnToggleAction.Font = new Font("Segoe UI", 8.5f);
            _btnToggleAction.Enabled = false;
            _btnToggleAction.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _btnToggleAction.Click += (s, e) => ToggleSelectedRuleAction();

            _btnRemoveRule = CreateStyledButton("Remover", 630, 227, 68, 28, Color.FromArgb(127, 29, 29));
            _btnRemoveRule.Font = new Font("Segoe UI", 8.5f);
            _btnRemoveRule.Enabled = false;
            _btnRemoveRule.Anchor = AnchorStyles.Bottom | AnchorStyles.Right;
            _btnRemoveRule.Click += (s, e) => RemoveSelectedRule();

            cardRules.Controls.AddRange(new Control[]
            {
                lblCard2, _chkAutoMonitor, lblIdle, _cmbIdleDefault, _lvRules,
                _txtNewProcess, btnPick, _cmbNewAction, btnAdd, _btnToggleAction, _btnRemoveRule
            });
            Controls.Add(cardRules);

            // ---- Card 3: Preferencias & Log ----
            var cardBottom = CreateCard(16, 486, 712, 144);
            cardBottom.Anchor = AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;

            _chkStartup = new CheckBox
            {
                Text = "Iniciar com o Windows (na bandeja)",
                Location = new Point(14, 10),
                AutoSize = true,
                ForeColor = TextPrimary
            };
            _chkStartup.CheckedChanged += (s, e) =>
            {
                if (_updatingUi) return;
                SetStartupEnabled(_chkStartup.Checked);
            };

            _chkMinToTray = new CheckBox
            {
                Text = "Minimizar para bandeja ao fechar",
                Location = new Point(268, 10),
                AutoSize = true,
                ForeColor = TextPrimary
            };
            _chkMinToTray.CheckedChanged += (s, e) =>
            {
                if (_updatingUi) return;
                _config.MinimizeToTrayOnClose = _chkMinToTray.Checked;
                SaveConfig();
            };

            _chkNotifications = new CheckBox
            {
                Text = "Notificacoes",
                Location = new Point(504, 10),
                AutoSize = true,
                ForeColor = TextPrimary
            };
            _chkNotifications.CheckedChanged += (s, e) =>
            {
                if (_updatingUi) return;
                _config.ShowNotifications = _chkNotifications.Checked;
                SaveConfig();
            };

            var btnOpenDir = CreateStyledButton("Pasta", 626, 7, 72, 24, BgInput, true);
            btnOpenDir.Font = new Font("Segoe UI", 8f);
            btnOpenDir.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            btnOpenDir.Click += (s, e) => Process.Start("explorer.exe", _baseDir);

            _txtLog = new TextBox
            {
                Location = new Point(14, 38),
                Size = new Size(684, 94),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(14, 17, 23),
                ForeColor = Color.FromArgb(180, 192, 212),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 8.5f),
                Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right
            };

            cardBottom.Controls.AddRange(new Control[] { _chkStartup, _chkMinToTray, _chkNotifications, btnOpenDir, _txtLog });
            Controls.Add(cardBottom);
        }

        private Panel CreateCard(int x, int y, int w, int h)
        {
            var p = new Panel
            {
                Location = new Point(x, y),
                Size = new Size(w, h),
                BackColor = BgCard
            };
            p.Paint += (s, e) =>
            {
                using (var pen = new Pen(BorderCard, 1f))
                    e.Graphics.DrawRectangle(pen, 0, 0, p.Width - 1, p.Height - 1);
            };
            return p;
        }

        private Button CreateStyledButton(string text, int x, int y, int w, int h, Color bg, bool border = false)
        {
            var b = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = bg,
                ForeColor = Color.White,
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderSize = border ? 1 : 0;
            if (border) b.FlatAppearance.BorderColor = Color.FromArgb(64, 74, 98);
            return b;
        }

        private void LoadConfigIntoUi()
        {
            _updatingUi = true;
            try
            {
                _chkAutoMonitor.Checked = _config.AutoMonitorEnabled;
                if (_config.DefaultWhenIdle == AppConfig.ACTION_DISABLE_SOCD) _cmbIdleDefault.SelectedIndex = 1;
                else if (_config.DefaultWhenIdle == AppConfig.ACTION_KEEP_CURRENT) _cmbIdleDefault.SelectedIndex = 2;
                else _cmbIdleDefault.SelectedIndex = 0;

                _chkStartup.Checked = IsStartupEnabled();
                _chkMinToTray.Checked = _config.MinimizeToTrayOnClose;
                _chkNotifications.Checked = _config.ShowNotifications;

                RebuildRulesListView();
            }
            finally
            {
                _updatingUi = false;
            }
        }

        private void RebuildRulesListView()
        {
            _updatingUi = true;
            try
            {
                _lvRules.BeginUpdate();
                _lvRules.Items.Clear();
                foreach (var rule in _config.ProcessRules)
                {
                    var item = new ListViewItem(rule.ProcessName + ".exe")
                    {
                        Checked = rule.Enabled,
                        Tag = rule
                    };
                    bool isDisable = rule.Action == AppConfig.ACTION_DISABLE_SOCD;
                    item.SubItems.Add(isDisable ? "Desativar SOCD" : "Ativar SOCD");
                    item.SubItems.Add("Parado");
                    item.ForeColor = rule.Enabled ? (isDisable ? Color.FromArgb(134, 239, 172) : Color.FromArgb(252, 165, 165)) : TextMuted;
                    _lvRules.Items.Add(item);
                }
                _lvRules.EndUpdate();
                _btnToggleAction.Enabled = false;
                _btnRemoveRule.Enabled = false;
            }
            finally
            {
                _updatingUi = false;
            }
        }

        private void RefreshRulesRunningStatus(HashSet<string> runningSet)
        {
            if (runningSet == null) return;
            foreach (ListViewItem item in _lvRules.Items)
            {
                var rule = item.Tag as ProcessRule;
                if (rule == null) continue;
                bool running = runningSet.Contains(rule.ProcessName);
                string statusText = running ? "Rodando agora" : "Parado";
                if (item.SubItems[2].Text != statusText)
                    item.SubItems[2].Text = statusText;
            }
        }

        private void OnRuleItemChecked(object sender, ItemCheckedEventArgs e)
        {
            if (_updatingUi) return;
            var rule = e.Item.Tag as ProcessRule;
            if (rule == null) return;
            rule.Enabled = e.Item.Checked;
            bool isDisable = rule.Action == AppConfig.ACTION_DISABLE_SOCD;
            e.Item.ForeColor = rule.Enabled ? (isDisable ? Color.FromArgb(134, 239, 172) : Color.FromArgb(252, 165, 165)) : TextMuted;
            SaveConfig();
            Log(string.Format("Regra '{0}.exe' {1}.", rule.ProcessName, rule.Enabled ? "ativada" : "desativada"));
        }

        private void AddProcessRuleFromInputs()
        {
            string norm = ProcessRule.NormalizeProcessName(_txtNewProcess.Text);
            if (string.IsNullOrEmpty(norm))
            {
                MessageBox.Show(this, "Digite o nome do processo (ex.: cs2) ou clique em 'Escolher aberto...'.", "Processo vazio", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string action = _cmbNewAction.SelectedIndex == 1 ? AppConfig.ACTION_ENABLE_SOCD : AppConfig.ACTION_DISABLE_SOCD;
            foreach (var r in _config.ProcessRules)
            {
                if (string.Equals(r.ProcessName, norm, StringComparison.OrdinalIgnoreCase))
                {
                    r.Action = action;
                    r.Enabled = true;
                    SaveConfig();
                    RebuildRulesListView();
                    _txtNewProcess.Clear();
                    Log(string.Format("Regra '{0}.exe' atualizada para {1}.", norm, action == AppConfig.ACTION_DISABLE_SOCD ? "Desativar SOCD" : "Ativar SOCD"));
                    return;
                }
            }

            _config.ProcessRules.Add(new ProcessRule
            {
                ProcessName = norm,
                Action = action,
                Enabled = true
            });
            SaveConfig();
            RebuildRulesListView();
            _txtNewProcess.Clear();
            Log(string.Format("Regra adicionada: '{0}.exe' -> {1}.", norm, action == AppConfig.ACTION_DISABLE_SOCD ? "Desativar SOCD" : "Ativar SOCD"));
        }

        private void ToggleSelectedRuleAction()
        {
            if (_lvRules.SelectedItems.Count == 0) return;
            var rule = _lvRules.SelectedItems[0].Tag as ProcessRule;
            if (rule == null) return;
            rule.Action = rule.Action == AppConfig.ACTION_DISABLE_SOCD ? AppConfig.ACTION_ENABLE_SOCD : AppConfig.ACTION_DISABLE_SOCD;
            SaveConfig();
            RebuildRulesListView();
            Log(string.Format("Acao de '{0}.exe' alterada para {1}.", rule.ProcessName, rule.Action == AppConfig.ACTION_DISABLE_SOCD ? "Desativar SOCD" : "Ativar SOCD"));
        }

        private void RemoveSelectedRule()
        {
            if (_lvRules.SelectedItems.Count == 0) return;
            var rule = _lvRules.SelectedItems[0].Tag as ProcessRule;
            if (rule == null) return;
            _config.ProcessRules.Remove(rule);
            SaveConfig();
            RebuildRulesListView();
            Log(string.Format("Regra removida: '{0}.exe'.", rule.ProcessName));
        }

        private void OnPollTick(object sender, EventArgs e)
        {
            var eval = ProcessMonitor.Evaluate(_config);
            RefreshRulesRunningStatus(eval.RunningRuleProcesses);

            if (!_config.AutoMonitorEnabled || _busy) return;
            if (eval.DesiredAction == AppConfig.ACTION_KEEP_CURRENT) return;
            if (eval.DesiredAction == _appliedAction) return;
            if ((DateTime.Now - _lastErrorAt).TotalSeconds < 4) return;

            bool enableSocd = eval.DesiredAction == AppConfig.ACTION_ENABLE_SOCD;
            string reason = string.IsNullOrEmpty(eval.MatchedProcess) ? "auto (idle)" : ("auto: " + eval.MatchedProcess);
            ApplySocdAsync(enableSocd, reason);
        }

        private void ApplySocdAsync(bool enableSocd, string reason)
        {
            if (_busy) return;
            _busy = true;
            SetActionButtonsEnabled(false);
            UpdateStatusIndicator("APLICANDO...", AccentAmber, _iconWarn);

            Task.Run(() =>
            {
                try
                {
                    var res = ProfileManager.ApplyMode(_config, _baseDir, enableSocd);
                    _appliedAction = enableSocd ? AppConfig.ACTION_ENABLE_SOCD : AppConfig.ACTION_DISABLE_SOCD;
                    _lastErrorAt = DateTime.MinValue;

                    string modeLabel = enableSocd ? "SOCD LIGADO" : "SOCD DESLIGADO";
                    Log(string.Format("OK ({0}) via {1}: {2} [{3}]", reason, res.Connection, modeLabel, res.AppliedBlocks));

                    BeginUi(() =>
                    {
                        UpdateStatusIndicator(modeLabel, enableSocd ? AccentRed : AccentGreen, enableSocd ? _iconSocdOn : _iconSocdOff);
                        if (_config.ShowNotifications)
                        {
                            _notify.BalloonTipTitle = "AULA HE Switcher";
                            _notify.BalloonTipText = string.Format("{0} ({1})", modeLabel, reason);
                            _notify.ShowBalloonTip(2500);
                        }
                    });
                }
                catch (Exception ex)
                {
                    _lastErrorAt = DateTime.Now;
                    Log("ERRO (" + reason + "): " + ex.Message);
                    BeginUi(() =>
                    {
                        UpdateStatusIndicator("AGUARDANDO TECLADO", AccentAmber, _iconWarn);
                        if (reason == "manual")
                            MessageBox.Show(this, "Nao foi possivel comunicar com o teclado:\n\n" + ex.Message, "Erro HID", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    });
                }
                finally
                {
                    _busy = false;
                    BeginUi(() => SetActionButtonsEnabled(true));
                }
            });
        }

        private void CaptureProfileAsync(string name)
        {
            if (_busy) return;
            _busy = true;
            SetActionButtonsEnabled(false);
            Log("Capturando perfil '" + name + "' do teclado...");

            Task.Run(() =>
            {
                try
                {
                    var snap = ProfileManager.CaptureProfile(_config, _baseDir, name, includeCustomLed: true, includeRt: false);
                    Log(string.Format("Perfil '{0}' salvo ({1}): SOCD={2}, LED Mode={3}, RGB={4}", name, snap.Connection, snap.Summary.SocdEnabled ? "ON" : "OFF", snap.Summary.LedMode, snap.Summary.Rgb));
                    BeginUi(() =>
                    {
                        UpdateProfileStatusLabel();
                        MessageBox.Show(this,
                            string.Format("Perfil '{0}' salvo com sucesso!\n\nSOCD: {1}\nLED Mode: {2} ({3})",
                                name, snap.Summary.SocdEnabled ? "LIGADO" : "DESLIGADO", snap.Summary.LedMode, snap.Summary.Rgb),
                            "Perfil capturado", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    });
                }
                catch (Exception ex)
                {
                    Log("ERRO ao salvar perfil '" + name + "': " + ex.Message);
                    BeginUi(() => MessageBox.Show(this, "Erro ao capturar perfil:\n\n" + ex.Message, "Erro HID", MessageBoxButtons.OK, MessageBoxIcon.Warning));
                }
                finally
                {
                    _busy = false;
                    BeginUi(() => SetActionButtonsEnabled(true));
                }
            });
        }

        private void RefreshDeviceInfoAsync(bool silent)
        {
            Task.Run(() =>
            {
                try
                {
                    var dev = HidProtocol.FindPrimaryDevice(_config);
                    var info = HidProtocol.GetDeviceInfo(dev, _config.ChunkDelayMs);
                    string subtitle = string.Format("{0}  •  FW {1}  •  Bateria {2}%{3}",
                        info.ConnectionLabel, info.FirmwareVersion, info.BatteryPercent, info.Charging ? " (carregando)" : "");
                    BeginUi(() => _lblDeviceSubtitle.Text = subtitle);
                    if (!silent) Log("Teclado detectado: " + subtitle);
                }
                catch (Exception ex)
                {
                    BeginUi(() => _lblDeviceSubtitle.Text = "Teclado desconectado ou em sleep (" + ex.Message + ")");
                    if (!silent) Log("Verificacao do teclado: " + ex.Message);
                }
            });
        }

        private void UpdateProfileStatusLabel()
        {
            bool hasNorm = File.Exists(ProfileManager.GetProfilePath(_baseDir, "normal"));
            bool hasCs2 = File.Exists(ProfileManager.GetProfilePath(_baseDir, "cs2"));
            if (hasNorm && hasCs2)
            {
                _lblProfileStatus.Text = "Perfis completos ativos (normal.json + cs2.json)";
                _lblProfileStatus.ForeColor = AccentGreen;
            }
            else
            {
                _lblProfileStatus.Text = string.Format("Modo SOCD automatico (Normal: {0} | CS2: {1})", hasNorm ? "OK" : "nao salvo", hasCs2 ? "OK" : "nao salvo");
                _lblProfileStatus.ForeColor = Color.FromArgb(147, 197, 253);
            }
        }

        private void UpdateStatusIndicator(string text, Color badgeColor, Icon trayIcon)
        {
            _lblBadge.Text = text;
            _lblBadge.BackColor = badgeColor;
            _notify.Icon = trayIcon;
            Icon = trayIcon;
            _trayStatus.Text = "Status: " + text;
            string tip = "AULA HE - " + text;
            _notify.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
        }

        private void SetActionButtonsEnabled(bool enabled)
        {
            _btnSocdOn.Enabled = enabled;
            _btnSocdOff.Enabled = enabled;
            _btnSaveNormal.Enabled = enabled;
            _btnSaveCs2.Enabled = enabled;
            _btnRefreshDevice.Enabled = enabled;
        }

        private void SaveConfig()
        {
            try { _config.Save(_configPath); } catch { }
        }

        private void Log(string msg)
        {
            string line = string.Format("[{0:HH:mm:ss}] {1}", DateTime.Now, msg);
            try { File.AppendAllText(_logPath, string.Format("{0:yyyy-MM-dd HH:mm:ss} {1}{2}", DateTime.Now, msg, Environment.NewLine)); } catch { }
            BeginUi(() =>
            {
                if (_txtLog == null || _txtLog.IsDisposed) return;
                if (_txtLog.TextLength > 12000) _txtLog.Clear();
                _txtLog.AppendText(line + Environment.NewLine);
            });
        }

        private void BeginUi(Action action)
        {
            if (IsDisposed) return;
            if (InvokeRequired)
            {
                try { BeginInvoke(action); } catch { }
            }
            else
            {
                action();
            }
        }

        private void StartSecondInstanceListener()
        {
            if (_showUiEvent == null) return;
            var t = new Thread(() =>
            {
                while (!_stopSignalThread)
                {
                    if (_showUiEvent.WaitOne(500))
                    {
                        if (_stopSignalThread) break;
                        BeginUi(() => RestoreFromTray());
                    }
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        private void RestoreFromTray()
        {
            ShowInTaskbar = true;
            Show();
            if (WindowState == FormWindowState.Minimized)
                WindowState = FormWindowState.Normal;
            Activate();
            BringToFront();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_allowClose && _config.MinimizeToTrayOnClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                ShowInTaskbar = false;
                if (_config.ShowNotifications)
                {
                    _notify.BalloonTipTitle = "AULA HE Switcher";
                    _notify.BalloonTipText = "Continua rodando na bandeja monitorando os processos.";
                    _notify.ShowBalloonTip(2000);
                }
                return;
            }
            base.OnFormClosing(e);
        }

        private void ExitApplication()
        {
            _allowClose = true;
            _stopSignalThread = true;
            _pollTimer.Stop();
            _notify.Visible = false;
            _notify.Dispose();
            Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _stopSignalThread = true;
                if (_pollTimer != null) _pollTimer.Dispose();
                if (_notify != null)
                {
                    _notify.Visible = false;
                    _notify.Dispose();
                }
            }
            base.Dispose(disposing);
        }

        private bool IsStartupEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(StartupRegPath, false))
                    return key != null && key.GetValue(StartupValueName) != null;
            }
            catch { return false; }
        }

        private void SetStartupEnabled(bool enable)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(StartupRegPath, true))
                {
                    if (key == null) return;
                    if (enable)
                        key.SetValue(StartupValueName, "\"" + Application.ExecutablePath + "\" --minimized");
                    else
                        key.DeleteValue(StartupValueName, false);
                }
                Log("Inicializacao com o Windows: " + (enable ? "ATIVADA (--minimized)" : "DESATIVADA"));
            }
            catch (Exception ex)
            {
                Log("Erro ao alterar inicializacao: " + ex.Message);
            }
        }

        private static Icon CreateCircleIcon(Color fill)
        {
            using (var bmp = new Bitmap(16, 16))
            using (var g = Graphics.FromImage(bmp))
            using (var brush = new SolidBrush(fill))
            using (var pen = new Pen(Color.FromArgb(220, 20, 20, 20), 1.2f))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                g.FillEllipse(brush, 1, 1, 13, 13);
                g.DrawEllipse(pen, 1, 1, 13, 13);
                return Icon.FromHandle(bmp.GetHicon());
            }
        }
    }
}

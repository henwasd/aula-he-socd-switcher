using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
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

        private static readonly Color BgWindow = Color.FromArgb(20, 22, 27);
        private static readonly Color BgSurface = Color.FromArgb(29, 32, 40);
        private static readonly Color BgSurfaceHover = Color.FromArgb(38, 42, 52);
        private static readonly Color BorderSubtle = Color.FromArgb(46, 51, 64);
        private static readonly Color TextPrimary = Color.FromArgb(242, 244, 248);
        private static readonly Color TextMuted = Color.FromArgb(148, 156, 174);
        private static readonly Color ColorGreen = Color.FromArgb(34, 197, 94);
        private static readonly Color ColorRed = Color.FromArgb(239, 68, 68);
        private static readonly Color ColorAmber = Color.FromArgb(245, 158, 11);
        private static readonly Color ColorBlue = Color.FromArgb(59, 130, 246);

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        private readonly string _baseDir;
        private readonly string _configPath;
        private readonly string _logPath;
        private readonly AppConfig _config;
        private readonly bool _startMinimized;
        private readonly EventWaitHandle _showUiEvent;

        private readonly NotifyIcon _notify;
        private readonly ToolStripMenuItem _trayStatus;
        private readonly System.Windows.Forms.Timer _pollTimer;

        private readonly Icon _iconSocdOn;
        private readonly Icon _iconSocdOff;
        private readonly Icon _iconWarn;

        // UI limpa e minimalista
        private Label _lblDevice;
        private RoundedButton _btnSocdToggle;
        private Label _lblStatusHint;
        private FlowLayoutPanel _rulesPanel;
        private TextBox _txtProcess;
        private RoundedButton _btnAdd;
        private RoundedButton _btnPick;
        private CheckBox _chkStartup;
        private Button _btnMore;
        private ContextMenuStrip _moreMenu;
        private ToolStripMenuItem _menuAutoMonitor;

        private bool _allowClose = false;
        private bool _updatingUi = false;
        private bool _initialHiddenApplied = false;
        private bool _busy = false;
        private bool _socdCurrentlyOn = true;
        private string _appliedAction = "";
        private DateTime _lastErrorAt = DateTime.MinValue;
        private volatile bool _stopSignalThread = false;
        private HashSet<string> _lastRunning = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        private float _dpiScale = 1.0f;

        private int S(int px) { return (int)Math.Round(px * _dpiScale); }

        public MainForm(string baseDir, AppConfig config, bool startMinimized, EventWaitHandle showUiEvent)
        {
            _baseDir = baseDir;
            _configPath = Path.Combine(baseDir, "config.json");
            _logPath = Path.Combine(baseDir, "watcher.log");
            _config = config;
            _startMinimized = startMinimized;
            _showUiEvent = showUiEvent;

            using (var g = CreateGraphics())
            {
                _dpiScale = Math.Max(1.0f, g.DpiX / 96f);
            }

            _iconSocdOn = CreateCircleIcon(ColorRed);
            _iconSocdOff = CreateCircleIcon(ColorGreen);
            _iconWarn = CreateCircleIcon(ColorAmber);

            Text = "AULA SOCD";
            Icon = _iconSocdOn;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(S(400), S(470));
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = BgWindow;
            ForeColor = TextPrimary;
            Font = new Font("Segoe UI", 9.5f);
            DoubleBuffered = true;

            BuildUi();
            BuildMoreMenu();

            // Tray Icon
            var trayMenu = new ContextMenuStrip();
            _trayStatus = new ToolStripMenuItem("SOCD: LIGADO") { Enabled = false };
            trayMenu.Items.Add(_trayStatus);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Abrir", null, (s, e) => RestoreFromTray());
            trayMenu.Items.Add("Ativar SOCD", null, (s, e) => ApplySocdAsync(true, "manual"));
            trayMenu.Items.Add("Desativar SOCD", null, (s, e) => ApplySocdAsync(false, "manual"));
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Sair", null, (s, e) => ExitApplication());

            _notify = new NotifyIcon
            {
                Icon = _iconSocdOn,
                Text = "AULA SOCD",
                Visible = true,
                ContextMenuStrip = trayMenu
            };
            _notify.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left) RestoreFromTray();
            };
            _notify.DoubleClick += (s, e) => RestoreFromTray();

            _updatingUi = true;
            _chkStartup.Checked = IsStartupEnabled();
            _updatingUi = false;

            var initEval = ProcessMonitor.Evaluate(_config);
            _lastRunning = initEval.RunningRuleProcesses ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (_config.AutoMonitorEnabled && initEval.DesiredAction == AppConfig.ACTION_DISABLE_SOCD)
            {
                _socdCurrentlyOn = false;
                UpdateToggleVisual("APLICANDO...", "Detectado: " + initEval.MatchedProcess, ColorAmber, _iconWarn);
            }
            else
            {
                _appliedAction = AppConfig.ACTION_ENABLE_SOCD;
                _socdCurrentlyOn = true;
                UpdateToggleVisual("SOCD: LIGADO", "Clique para desativar manualmente", ColorRed, _iconSocdOn);
            }

            RenderRuleRows();
            RefreshDeviceAsync();

            _pollTimer = new System.Windows.Forms.Timer { Interval = _config.PollIntervalMs };
            _pollTimer.Tick += OnPollTick;
            _pollTimer.Start();

            StartSecondInstanceListener();

            if (_startMinimized) ShowInTaskbar = false;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ApplyDarkTitleBar(Handle);
        }

        public static void ApplyDarkTitleBar(IntPtr hwnd)
        {
            try
            {
                int val = 1;
                DwmSetWindowAttribute(hwnd, 20, ref val, sizeof(int));
            }
            catch { }
        }

        protected override void SetVisibleCore(bool value)
        {
            if (_startMinimized && !_initialHiddenApplied)
            {
                _initialHiddenApplied = true;
                if (!IsHandleCreated) CreateHandle();
                base.SetVisibleCore(false);
                return;
            }
            base.SetVisibleCore(value);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized)
            {
                Hide();
                ShowInTaskbar = false;
            }
        }

        private void BuildUi()
        {
            // 1. Dispositivo (linha sutil no topo)
            _lblDevice = new Label
            {
                Text = "Conectando ao teclado...",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = TextMuted,
                Location = new Point(S(22), S(16)),
                Size = new Size(S(356), S(20)),
                TextAlign = ContentAlignment.MiddleCenter
            };
            Controls.Add(_lblDevice);

            // 2. Botao principal grande de SOCD (1 clique liga/desliga)
            _btnSocdToggle = new RoundedButton
            {
                Text = "SOCD: LIGADO",
                Location = new Point(S(22), S(42)),
                Size = new Size(S(356), S(56)),
                Font = new Font("Segoe UI", 13f, FontStyle.Bold),
                FillColor = ColorRed,
                ForeColor = Color.White,
                CornerRadius = S(12),
                Cursor = Cursors.Hand
            };
            _btnSocdToggle.Click += (s, e) => ApplySocdAsync(!_socdCurrentlyOn, "manual");
            Controls.Add(_btnSocdToggle);

            _lblStatusHint = new Label
            {
                Text = "Clique para alternar manualmente",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = TextMuted,
                Location = new Point(S(22), S(104)),
                Size = new Size(S(356), S(18)),
                TextAlign = ContentAlignment.MiddleCenter
            };
            Controls.Add(_lblStatusHint);

            // Divisor sutil
            var div = new Panel
            {
                Location = new Point(S(22), S(132)),
                Size = new Size(S(356), 1),
                BackColor = BorderSubtle
            };
            Controls.Add(div);

            // 3. Secao de Processos
            var lblProcTitle = new Label
            {
                Text = "Processos monitorados",
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = TextPrimary,
                Location = new Point(S(22), S(146)),
                AutoSize = true
            };
            var lblProcTip = new Label
            {
                Text = "Clique na tag para alternar Desativar / Ativar",
                Font = new Font("Segoe UI", 8f),
                ForeColor = TextMuted,
                Location = new Point(S(22), S(167)),
                AutoSize = true
            };
            Controls.Add(lblProcTitle);
            Controls.Add(lblProcTip);

            _rulesPanel = new FlowLayoutPanel
            {
                Location = new Point(S(22), S(192)),
                Size = new Size(S(356), S(172)),
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = BgWindow,
                Padding = new Padding(0)
            };
            Controls.Add(_rulesPanel);

            // Campo para adicionar processo
            var inputBox = new Panel
            {
                Location = new Point(S(22), S(374)),
                Size = new Size(S(192), S(34)),
                BackColor = BgSurface
            };
            inputBox.Paint += (s, e) =>
            {
                using (var pen = new Pen(BorderSubtle, 1f))
                    e.Graphics.DrawRectangle(pen, 0, 0, inputBox.Width - 1, inputBox.Height - 1);
            };
            _txtProcess = new TextBox
            {
                Location = new Point(S(8), S(7)),
                Size = new Size(S(176), S(20)),
                BackColor = BgSurface,
                ForeColor = TextPrimary,
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9.5f)
            };
            _txtProcess.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    AddProcess(_txtProcess.Text);
                }
            };
            inputBox.Controls.Add(_txtProcess);
            Controls.Add(inputBox);

            _btnAdd = new RoundedButton
            {
                Text = "+",
                Location = new Point(S(222), S(374)),
                Size = new Size(S(44), S(34)),
                Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                FillColor = ColorBlue,
                ForeColor = Color.White,
                CornerRadius = S(8),
                Cursor = Cursors.Hand
            };
            _btnAdd.Click += (s, e) => AddProcess(_txtProcess.Text);
            Controls.Add(_btnAdd);

            _btnPick = new RoundedButton
            {
                Text = "Escolher...",
                Location = new Point(S(274), S(374)),
                Size = new Size(S(104), S(34)),
                Font = new Font("Segoe UI", 9f),
                FillColor = BgSurface,
                ForeColor = TextPrimary,
                CornerRadius = S(8),
                Cursor = Cursors.Hand
            };
            _btnPick.Click += (s, e) =>
            {
                using (var picker = new ProcessPickerForm())
                {
                    if (picker.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(picker.SelectedProcessName))
                        AddProcess(picker.SelectedProcessName);
                }
            };
            Controls.Add(_btnPick);

            // 4. Rodape minimalista
            var div2 = new Panel
            {
                Location = new Point(S(22), S(422)),
                Size = new Size(S(356), 1),
                BackColor = BorderSubtle
            };
            Controls.Add(div2);

            _chkStartup = new CheckBox
            {
                Text = "Iniciar com o Windows",
                Location = new Point(S(22), S(434)),
                AutoSize = true,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 9f)
            };
            _chkStartup.CheckedChanged += (s, e) =>
            {
                if (_updatingUi) return;
                SetStartupEnabled(_chkStartup.Checked);
            };
            Controls.Add(_chkStartup);

            _btnMore = new Button
            {
                Text = "Opções ▾",
                Location = new Point(S(294), S(430)),
                Size = new Size(S(84), S(28)),
                FlatStyle = FlatStyle.Flat,
                BackColor = BgWindow,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 8.5f),
                Cursor = Cursors.Hand
            };
            _btnMore.FlatAppearance.BorderColor = BorderSubtle;
            _btnMore.FlatAppearance.MouseOverBackColor = BgSurface;
            _btnMore.Click += (s, e) => _moreMenu.Show(_btnMore, new Point(0, _btnMore.Height));
            Controls.Add(_btnMore);
        }

        private void BuildMoreMenu()
        {
            _moreMenu = new ContextMenuStrip();

            _menuAutoMonitor = new ToolStripMenuItem("Monitoramento automático")
            {
                CheckOnClick = true,
                Checked = _config.AutoMonitorEnabled
            };
            _menuAutoMonitor.Click += (s, e) =>
            {
                _config.AutoMonitorEnabled = _menuAutoMonitor.Checked;
                SaveConfig();
                _lblStatusHint.Text = _config.AutoMonitorEnabled ? "Monitoramento automático ativo" : "Monitoramento automático pausado";
            };
            _moreMenu.Items.Add(_menuAutoMonitor);

            var idleMenu = new ToolStripMenuItem("Sem jogos abertos");
            var idleOn = new ToolStripMenuItem("Ativar SOCD", null, (s, e) => { _config.DefaultWhenIdle = AppConfig.ACTION_ENABLE_SOCD; SaveConfig(); });
            var idleOff = new ToolStripMenuItem("Desativar SOCD", null, (s, e) => { _config.DefaultWhenIdle = AppConfig.ACTION_DISABLE_SOCD; SaveConfig(); });
            var idleKeep = new ToolStripMenuItem("Manter como está", null, (s, e) => { _config.DefaultWhenIdle = AppConfig.ACTION_KEEP_CURRENT; SaveConfig(); });
            idleMenu.DropDownOpening += (s, e) =>
            {
                idleOn.Checked = _config.DefaultWhenIdle == AppConfig.ACTION_ENABLE_SOCD;
                idleOff.Checked = _config.DefaultWhenIdle == AppConfig.ACTION_DISABLE_SOCD;
                idleKeep.Checked = _config.DefaultWhenIdle == AppConfig.ACTION_KEEP_CURRENT;
            };
            idleMenu.DropDownItems.AddRange(new ToolStripItem[] { idleOn, idleOff, idleKeep });
            _moreMenu.Items.Add(idleMenu);

            _moreMenu.Items.Add(new ToolStripSeparator());
            _moreMenu.Items.Add("Salvar perfil atual como SOCD ON", null, (s, e) => CaptureProfileAsync("normal"));
            _moreMenu.Items.Add("Salvar perfil atual como SOCD OFF", null, (s, e) => CaptureProfileAsync("cs2"));
            _moreMenu.Items.Add("Atualizar status do teclado", null, (s, e) => RefreshDeviceAsync());
            _moreMenu.Items.Add(new ToolStripSeparator());
            _moreMenu.Items.Add("Abrir pasta de configuração", null, (s, e) => Process.Start("explorer.exe", _baseDir));
            _moreMenu.Items.Add("Sair completamente", null, (s, e) => ExitApplication());
        }

        private void RenderRuleRows()
        {
            _rulesPanel.SuspendLayout();
            _rulesPanel.Controls.Clear();

            int rowWidth = _config.ProcessRules.Count > 4 ? S(334) : S(352);
            if (_config.ProcessRules.Count == 0)
            {
                var empty = new Label
                {
                    Text = "Nenhum processo adicionado.\nDigite abaixo (ex.: cs2) ou clique em Escolher...",
                    ForeColor = TextMuted,
                    Size = new Size(S(340), S(48)),
                    TextAlign = ContentAlignment.MiddleCenter,
                    Margin = new Padding(S(4), S(24), 0, 0)
                };
                _rulesPanel.Controls.Add(empty);
            }
            else
            {
                foreach (var rule in _config.ProcessRules)
                {
                    _rulesPanel.Controls.Add(CreateRuleRow(rule, rowWidth));
                }
            }
            _rulesPanel.ResumeLayout();
        }

        private Control CreateRuleRow(ProcessRule rule, int width)
        {
            bool running = _lastRunning.Contains(rule.ProcessName);
            bool isDisable = rule.Action == AppConfig.ACTION_DISABLE_SOCD;

            var row = new Panel
            {
                Size = new Size(width, S(38)),
                BackColor = BgSurface,
                Margin = new Padding(0, 0, 0, S(6))
            };

            var lblName = new Label
            {
                Text = (running ? "● " : "") + rule.ProcessName + ".exe",
                Location = new Point(S(12), 0),
                Size = new Size(width - S(162), S(38)),
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = running ? ColorGreen : TextPrimary,
                Font = new Font("Segoe UI", 9.5f, running ? FontStyle.Bold : FontStyle.Regular)
            };

            var btnAction = new RoundedButton
            {
                Text = isDisable ? "Desativar SOCD" : "Ativar SOCD",
                Location = new Point(width - S(146), S(6)),
                Size = new Size(S(110), S(26)),
                Font = new Font("Segoe UI", 8f, FontStyle.Bold),
                FillColor = isDisable ? Color.FromArgb(22, 101, 52) : Color.FromArgb(127, 29, 29),
                ForeColor = Color.White,
                CornerRadius = S(6),
                Cursor = Cursors.Hand
            };
            btnAction.Click += (s, e) =>
            {
                rule.Action = rule.Action == AppConfig.ACTION_DISABLE_SOCD ? AppConfig.ACTION_ENABLE_SOCD : AppConfig.ACTION_DISABLE_SOCD;
                rule.Enabled = true;
                SaveConfig();
                RenderRuleRows();
            };

            var btnDel = new Button
            {
                Text = "×",
                Location = new Point(width - S(30), S(5)),
                Size = new Size(S(24), S(28)),
                FlatStyle = FlatStyle.Flat,
                BackColor = BgSurface,
                ForeColor = TextMuted,
                Font = new Font("Segoe UI", 11f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            btnDel.FlatAppearance.BorderSize = 0;
            btnDel.FlatAppearance.MouseOverBackColor = BgSurfaceHover;
            btnDel.Click += (s, e) =>
            {
                _config.ProcessRules.Remove(rule);
                SaveConfig();
                RenderRuleRows();
            };

            row.Controls.Add(lblName);
            row.Controls.Add(btnAction);
            row.Controls.Add(btnDel);
            return row;
        }

        private void AddProcess(string rawName)
        {
            string norm = ProcessRule.NormalizeProcessName(rawName);
            if (string.IsNullOrEmpty(norm)) return;

            foreach (var r in _config.ProcessRules)
            {
                if (string.Equals(r.ProcessName, norm, StringComparison.OrdinalIgnoreCase))
                {
                    r.Enabled = true;
                    SaveConfig();
                    _txtProcess.Clear();
                    RenderRuleRows();
                    return;
                }
            }

            _config.ProcessRules.Add(new ProcessRule
            {
                ProcessName = norm,
                Action = AppConfig.ACTION_DISABLE_SOCD,
                Enabled = true
            });
            SaveConfig();
            _txtProcess.Clear();
            RenderRuleRows();
        }

        private void OnPollTick(object sender, EventArgs e)
        {
            var eval = ProcessMonitor.Evaluate(_config);
            if (!SetsEqual(_lastRunning, eval.RunningRuleProcesses))
            {
                _lastRunning = eval.RunningRuleProcesses;
                if (Visible) RenderRuleRows();
            }

            if (!_config.AutoMonitorEnabled || _busy) return;
            if (eval.DesiredAction == AppConfig.ACTION_KEEP_CURRENT) return;
            if (eval.DesiredAction == _appliedAction) return;
            if ((DateTime.Now - _lastErrorAt).TotalSeconds < 4) return;

            bool enableSocd = eval.DesiredAction == AppConfig.ACTION_ENABLE_SOCD;
            string reason = string.IsNullOrEmpty(eval.MatchedProcess) ? "automático" : eval.MatchedProcess;
            ApplySocdAsync(enableSocd, reason);
        }

        private static bool SetsEqual(HashSet<string> a, HashSet<string> b)
        {
            if (a == null && b == null) return true;
            if (a == null || b == null || a.Count != b.Count) return false;
            return a.SetEquals(b);
        }

        private void ApplySocdAsync(bool enableSocd, string reason)
        {
            if (_busy) return;
            _busy = true;
            _btnSocdToggle.Enabled = false;
            UpdateToggleVisual("APLICANDO...", "Comunicando com o teclado...", ColorAmber, _iconWarn);

            Task.Run(() =>
            {
                try
                {
                    var res = ProfileManager.ApplyMode(_config, _baseDir, enableSocd);
                    _socdCurrentlyOn = enableSocd;
                    _appliedAction = enableSocd ? AppConfig.ACTION_ENABLE_SOCD : AppConfig.ACTION_DISABLE_SOCD;
                    _lastErrorAt = DateTime.MinValue;
                    Log(string.Format("OK ({0}) via {1}: SOCD={2} [{3}]", reason, res.Connection, enableSocd ? "ON" : "OFF", res.AppliedBlocks));

                    BeginUi(() =>
                    {
                        if (enableSocd)
                            UpdateToggleVisual("SOCD: LIGADO", reason == "manual" ? "Alterado manualmente" : ("Ativado (" + reason + ")"), ColorRed, _iconSocdOn);
                        else
                            UpdateToggleVisual("SOCD: DESLIGADO", reason == "manual" ? "Alterado manualmente" : ("Desativado por " + reason), ColorGreen, _iconSocdOff);

                        if (_config.ShowNotifications)
                        {
                            _notify.BalloonTipTitle = "AULA SOCD";
                            _notify.BalloonTipText = enableSocd ? "SOCD LIGADO" : ("SOCD DESLIGADO (" + reason + ")");
                            _notify.ShowBalloonTip(2000);
                        }
                    });
                }
                catch (Exception ex)
                {
                    _lastErrorAt = DateTime.Now;
                    Log("ERRO (" + reason + "): " + ex.Message);
                    BeginUi(() =>
                    {
                        UpdateToggleVisual("TECLADO OFFLINE", "Toque uma tecla para acordar o 2.4GHz", ColorAmber, _iconWarn);
                    });
                }
                finally
                {
                    _busy = false;
                    BeginUi(() => _btnSocdToggle.Enabled = true);
                }
            });
        }

        private void CaptureProfileAsync(string name)
        {
            if (_busy) return;
            _busy = true;
            _btnSocdToggle.Enabled = false;
            UpdateToggleVisual("SALVANDO...", "Lendo perfil atual do teclado...", ColorAmber, _iconWarn);

            Task.Run(() =>
            {
                try
                {
                    var snap = ProfileManager.CaptureProfile(_config, _baseDir, name, includeCustomLed: true, includeRt: false);
                    Log(string.Format("Perfil '{0}' salvo: SOCD={1}, RGB={2}", name, snap.Summary.SocdEnabled, snap.Summary.Rgb));
                    BeginUi(() =>
                    {
                        UpdateToggleVisual(_socdCurrentlyOn ? "SOCD: LIGADO" : "SOCD: DESLIGADO", "Perfil '" + name + "' salvo com sucesso!", _socdCurrentlyOn ? ColorRed : ColorGreen, _socdCurrentlyOn ? _iconSocdOn : _iconSocdOff);
                    });
                }
                catch (Exception ex)
                {
                    Log("ERRO ao salvar perfil: " + ex.Message);
                    BeginUi(() => MessageBox.Show(this, ex.Message, "Erro ao salvar perfil", MessageBoxButtons.OK, MessageBoxIcon.Warning));
                }
                finally
                {
                    _busy = false;
                    BeginUi(() => _btnSocdToggle.Enabled = true);
                }
            });
        }

        private void RefreshDeviceAsync()
        {
            Task.Run(() =>
            {
                try
                {
                    var dev = HidProtocol.FindPrimaryDevice(_config);
                    var info = HidProtocol.GetDeviceInfo(dev, _config.ChunkDelayMs);
                    string name = string.IsNullOrEmpty(info.Product) ? "AULA HE" : info.Product;
                    string text = string.Format("● {0}  •  FW {1}  •  {2}%", name, info.FirmwareVersion, info.BatteryPercent);
                    BeginUi(() =>
                    {
                        _lblDevice.Text = text;
                        _lblDevice.ForeColor = Color.FromArgb(134, 239, 172);
                    });
                }
                catch
                {
                    BeginUi(() =>
                    {
                        _lblDevice.Text = "○ Teclado não detectado (ou em sleep 2.4GHz)";
                        _lblDevice.ForeColor = TextMuted;
                    });
                }
            });
        }

        private void UpdateToggleVisual(string mainText, string hint, Color color, Icon icon)
        {
            _btnSocdToggle.Text = mainText;
            _btnSocdToggle.FillColor = color;
            _btnSocdToggle.Invalidate();
            _lblStatusHint.Text = hint;
            _notify.Icon = icon;
            Icon = icon;
            _trayStatus.Text = mainText;
            _notify.Text = "AULA - " + mainText;
        }

        private void SaveConfig()
        {
            try { _config.Save(_configPath); } catch { }
        }

        private void Log(string msg)
        {
            try { File.AppendAllText(_logPath, string.Format("{0:yyyy-MM-dd HH:mm:ss} {1}{2}", DateTime.Now, msg, Environment.NewLine)); } catch { }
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
            RenderRuleRows();
            Activate();
            BringToFront();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_allowClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                ShowInTaskbar = false;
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
            }
            catch { }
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

    public class RoundedButton : Control
    {
        public Color FillColor { get; set; }
        public int CornerRadius { get; set; }
        private bool _hover;

        public RoundedButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            FillColor = Color.FromArgb(59, 130, 246);
            ForeColor = Color.White;
            CornerRadius = 10;
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Color c = FillColor;
            if (!Enabled) c = Color.FromArgb(60, 64, 76);
            else if (_hover) c = ControlPaint.Light(c, 0.08f);

            var rect = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = CreateRoundPath(rect, CornerRadius))
            using (var brush = new SolidBrush(c))
            {
                e.Graphics.FillPath(brush, path);
            }
            TextRenderer.DrawText(e.Graphics, Text, Font, rect, Enabled ? ForeColor : Color.FromArgb(140, 145, 160),
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }

        private static GraphicsPath CreateRoundPath(Rectangle r, int radius)
        {
            int d = radius * 2;
            var p = new GraphicsPath();
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }
    }
}

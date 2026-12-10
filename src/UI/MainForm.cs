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

namespace AulaSocdSwitcher
{
    public class MainForm : Form
    {
        private readonly string _baseDir;
        private readonly string _configPath;
        private readonly AppConfig _config;
        private readonly bool _startMinimized;
        private readonly EventWaitHandle _showUiEvent;
        private readonly float _dpiScale;

        private readonly LogService _log;
        private readonly LiveLedStreamer _ledStreamer;
        private readonly DeviceCommandQueue _queue;
        private readonly ProfileService _profiles;

        private readonly System.Windows.Forms.Timer _pollTimer;
        private readonly NotifyIcon _notify;
        private readonly Icon _iconSocdOn;
        private readonly Icon _iconSocdOff;
        private readonly Icon _iconWarn;

        private volatile bool _busy = false;
        private volatile bool _stopSignalThread = false;
        private bool _allowClose = false;
        private bool _updatingUi = false;
        private int _activePageIndex = 0;

        private bool _socdCurrentlyOn = true;
        private string _activeProfileId;
        private bool? _appliedSocd = null;
        private string _appliedProfileId = null;
        private DateTime _lastErrorAt = DateTime.MinValue;
        private HashSet<string> _lastRunning = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        // UI Shell (Gruvbox Dark Sidebar + Content Host)
        private Label _lblDevName;
        private Label _lblDevMeta;
        private GruvboxButton _btnRefreshDevice;
        private GruvboxNavButton[] _navButtons;
        private UserControl[] _pages;
        private GruvboxButton _btnSidebarSocd;
        private CheckBox _chkStartup;
        private GruvboxButton _btnMore;
        private ContextMenuStrip _moreMenu;
        private ToolStripMenuItem _menuAutoMonitor;
        private ToolStripMenuItem _trayStatus;
        private ToolStripMenuItem _trayProfilesMenu;
        private Label _lblStatusBar;

        private OverviewTab _overviewTab;
        private LightingTab _lightingTab;
        private ActuationTab _actuationTab;
        private KeysSocdTab _keysSocdTab;
        private PerformanceTab _performanceTab;

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr hIcon);

        private int S(int px) { return (int)Math.Round(px * _dpiScale); }

        public MainForm(string baseDir, AppConfig config, bool startMinimized, EventWaitHandle showUiEvent)
        {
            _baseDir = baseDir;
            _configPath = Path.Combine(baseDir, "config.json");
            _config = config;
            _startMinimized = startMinimized;
            _showUiEvent = showUiEvent;

            _log = new LogService(baseDir);
            _ledStreamer = new LiveLedStreamer();
            _queue = new DeviceCommandQueue(_config, _ledStreamer);
            _profiles = new ProfileService(_baseDir, _config, _queue);
            _activeProfileId = _profiles.GetActiveOrFirstProfile().Id;
            _config.ActiveProfileId = _activeProfileId;

            using (var g = CreateGraphics())
                _dpiScale = Math.Max(1.0f, g.DpiX / 96f);

            _iconSocdOn = CreateStatusIcon(GruvboxTheme.Red);
            _iconSocdOff = CreateStatusIcon(GruvboxTheme.Blue);
            _iconWarn = CreateStatusIcon(GruvboxTheme.Yellow);

            Text = "AULA HE Control";
            Icon = _iconSocdOn;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(S(936), S(588));
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = GruvboxTheme.Bg0;
            ForeColor = GruvboxTheme.Fg1;
            Font = new Font("Segoe UI", 9f);
            DoubleBuffered = true;

            BuildUi();
            BuildMenus();

            var trayMenu = new ContextMenuStrip();
            trayMenu.Renderer = GruvboxTheme.CreateMenuRenderer();
            _trayStatus = new ToolStripMenuItem("Status: aguardando...") { Enabled = false };
            trayMenu.Items.Add(_trayStatus);
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Abrir AULA HE Control", null, (s, e) => RestoreFromTray());

            _trayProfilesMenu = new ToolStripMenuItem("Perfis");
            _trayProfilesMenu.DropDownOpening += (s, e) => RebuildTrayProfilesMenu();
            trayMenu.Items.Add(_trayProfilesMenu);

            trayMenu.Items.Add("Ligar SOCD", null, (s, e) => ApplyStateAsync(_activeProfileId, true, "manual", false, false, false));
            trayMenu.Items.Add("Desligar SOCD", null, (s, e) => ApplyStateAsync(_activeProfileId, false, "manual", false, false, false));
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Sair", null, (s, e) => ExitApplication());

            _notify = new NotifyIcon
            {
                Icon = _iconSocdOn,
                Text = "AULA HE Control",
                ContextMenuStrip = trayMenu,
                Visible = true
            };
            _notify.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left) RestoreFromTray();
            };
            _notify.DoubleClick += (s, e) => RestoreFromTray();

            _pollTimer = new System.Windows.Forms.Timer { Interval = Math.Max(400, _config.PollIntervalMs) };
            _pollTimer.Tick += OnPollTick;

            LoadInitialUiState();
            SwitchPage(0);
            StartSecondInstanceListener();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            GruvboxTheme.ApplyDarkTitleBar(Handle);
        }

        private void BuildUi()
        {
            // ---- Sidebar Esquerda (176 x 564) ----
            var sidebar = new Panel
            {
                Location = new Point(0, 0),
                Size = new Size(S(176), S(564)),
                BackColor = GruvboxTheme.Bg0Hard
            };
            sidebar.Paint += (s, e) =>
            {
                using (var p = new Pen(GruvboxTheme.Bg1))
                    e.Graphics.DrawLine(p, sidebar.Width - 1, 0, sidebar.Width - 1, sidebar.Height);
            };
            Controls.Add(sidebar);

            var lblBrand = new Label
            {
                Text = "AULA HE",
                Location = new Point(S(14), S(12)),
                Size = new Size(S(148), S(24)),
                ForeColor = GruvboxTheme.Orange,
                Font = new Font("Segoe UI", 13f, FontStyle.Bold)
            };
            sidebar.Controls.Add(lblBrand);

            var lblSubBrand = new Label
            {
                Text = "Control Hub  v2.0",
                Location = new Point(S(15), S(35)),
                Size = new Size(S(148), S(16)),
                ForeColor = GruvboxTheme.Fg4,
                Font = new Font("Segoe UI", 7.75f)
            };
            sidebar.Controls.Add(lblSubBrand);

            // Card compacto do dispositivo
            var devCard = new GruvboxCard
            {
                Location = new Point(S(12), S(58)),
                Size = new Size(S(152), S(48)),
                BackColor = GruvboxTheme.Bg0,
                BorderColor = GruvboxTheme.Bg1,
                CornerRadius = 5
            };
            _lblDevName = new Label
            {
                Text = "Procurando...",
                Location = new Point(S(8), S(6)),
                Size = new Size(S(108), S(18)),
                ForeColor = GruvboxTheme.Fg0,
                Font = new Font("Segoe UI", 8.25f, FontStyle.Bold),
                AutoEllipsis = true
            };
            devCard.Controls.Add(_lblDevName);

            _lblDevMeta = new Label
            {
                Text = "2.4GHz ou USB",
                Location = new Point(S(8), S(24)),
                Size = new Size(S(112), S(16)),
                ForeColor = GruvboxTheme.Fg4,
                Font = new Font("Segoe UI", 7.5f),
                AutoEllipsis = true
            };
            devCard.Controls.Add(_lblDevMeta);

            _btnRefreshDevice = new GruvboxButton
            {
                Text = "↻",
                Location = new Point(S(122), S(11)),
                Size = new Size(S(24), S(24)),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                FillColor = GruvboxTheme.Bg1
            };
            _btnRefreshDevice.Click += (s, e) => RefreshDeviceAsync();
            devCard.Controls.Add(_btnRefreshDevice);
            sidebar.Controls.Add(devCard);

            // Navegacao principal (5 abas)
            string[] navTitles = new string[]
            {
                "Geral & Automação",
                "Iluminação (LEDs)",
                "Atuação & RT",
                "Teclas & SOCD",
                "Desempenho"
            };
            _navButtons = new GruvboxNavButton[navTitles.Length];
            int navY = S(118);
            for (int i = 0; i < navTitles.Length; i++)
            {
                int idx = i;
                var nb = new GruvboxNavButton
                {
                    Text = navTitles[i],
                    Location = new Point(S(10), navY),
                    Size = new Size(S(156), S(38))
                };
                nb.Click += (s, e) => SwitchPage(idx);
                sidebar.Controls.Add(nb);
                _navButtons[i] = nb;
                navY += S(42);
            }

            // Bloco inferior da sidebar: SOCD rapido + Startup + Opcoes
            _btnSidebarSocd = new GruvboxButton
            {
                Text = "SOCD: ON",
                Location = new Point(S(12), S(450)),
                Size = new Size(S(152), S(34)),
                FillColor = GruvboxTheme.RedDark,
                BorderColor = GruvboxTheme.Red,
                ForeColor = GruvboxTheme.Fg0,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            };
            _btnSidebarSocd.Click += (s, e) =>
            {
                bool targetOn = !_socdCurrentlyOn;
                ApplyStateAsync(_activeProfileId, targetOn, "manual", false, false, false);
            };
            sidebar.Controls.Add(_btnSidebarSocd);

            _chkStartup = new CheckBox
            {
                Text = "Iniciar com Windows",
                Location = new Point(S(14), S(494)),
                AutoSize = true,
                ForeColor = GruvboxTheme.Fg3,
                BackColor = GruvboxTheme.Bg0Hard,
                Font = new Font("Segoe UI", 8.25f)
            };
            _chkStartup.CheckedChanged += (s, e) =>
            {
                if (_updatingUi) return;
                try { StartupService.SetEnabled(_chkStartup.Checked); }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
            };
            sidebar.Controls.Add(_chkStartup);

            _btnMore = new GruvboxButton
            {
                Text = "Opções ▾",
                Location = new Point(S(12), S(522)),
                Size = new Size(S(152), S(28)),
                FillColor = GruvboxTheme.Bg1,
                Font = new Font("Segoe UI", 8.5f)
            };
            _btnMore.Click += (s, e) => _moreMenu.Show(_btnMore, new Point(0, -_moreMenu.Height));
            sidebar.Controls.Add(_btnMore);

            // ---- Area de Conteudo (760 x 564) ----
            var contentHost = new Panel
            {
                Location = new Point(S(176), 0),
                Size = new Size(S(760), S(564)),
                BackColor = GruvboxTheme.Bg0
            };
            Controls.Add(contentHost);

            _overviewTab = new OverviewTab(_config, _profiles, _dpiScale);
            _overviewTab.ProfileSelectedAndApplyRequested += (s, profileId) =>
            {
                var p = _profiles.LoadProfile(profileId);
                if (p == null) return;
                _activeProfileId = p.Id;
                _config.ActiveProfileId = p.Id;
                SaveConfig();
                LoadProfileIntoTabs(p);
                ApplyStateAsync(p.Id, p.DefaultSocdEnabled, "perfil", true, false, false);
            };
            _overviewTab.ProfilesListChanged += (s, e) =>
            {
                var active = _profiles.GetActiveOrFirstProfile();
                _activeProfileId = active.Id;
                LoadProfileIntoTabs(active);
            };
            _overviewTab.SocdToggleRequested += (s, wantOn) => ApplyStateAsync(_activeProfileId, wantOn, "manual", false, false, false);
            _overviewTab.IndicatorConfigChanged += (s, e) =>
            {
                SaveConfig();
                _lightingTab.SetSocdState(_socdCurrentlyOn);
                ApplyStateAsync(_activeProfileId, _socdCurrentlyOn, "indicador", true, false, false);
            };
            _overviewTab.RulesChanged += (s, e) => SaveConfig();
            _overviewTab.CaptureKeyboardRequested += (s, name) => CaptureProfileFromKeyboardAsync(name);

            _lightingTab = new LightingTab(_config, _profiles, _dpiScale);
            _lightingTab.ApplyLightingRequested += (s, profile) =>
            {
                ApplyStateAsync(profile.Id, _socdCurrentlyOn, "leds", true, false, false);
            };

            _actuationTab = new ActuationTab(_config, _profiles, _dpiScale);
            _actuationTab.ReadActuationFromKeyboardRequested += (s, e) => ReadActuationAsync();
            _actuationTab.ApplyActuationRequested += (s, profile) =>
            {
                ApplyStateAsync(profile.Id, _socdCurrentlyOn, "atuacao", false, false, true);
            };

            _keysSocdTab = new KeysSocdTab(_config, _profiles, _dpiScale);
            _keysSocdTab.ReadKeysFromKeyboardRequested += (s, e) => ReadKeysAsync();
            _keysSocdTab.ApplyKeysRequested += (s, args) =>
            {
                ApplyStateAsync(args.Profile.Id, _socdCurrentlyOn, "teclas", false, false, false, args.MainChanged, args.FnChanged);
            };

            _performanceTab = new PerformanceTab(_profiles, _dpiScale);
            _performanceTab.ReadPerformanceFromKeyboardRequested += (s, e) => ReadPerformanceAsync();
            _performanceTab.ApplyPerformanceRequested += (s, profile) =>
            {
                ApplyStateAsync(profile.Id, _socdCurrentlyOn, "desempenho", false, true, false);
            };

            _pages = new UserControl[] { _overviewTab, _lightingTab, _actuationTab, _keysSocdTab, _performanceTab };
            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i].Dock = DockStyle.Fill;
                _pages[i].Visible = false;
                contentHost.Controls.Add(_pages[i]);
            }

            // ---- Barra de Status Inferior (936 x 24) ----
            var statusBar = new Panel
            {
                Location = new Point(0, S(564)),
                Size = new Size(S(936), S(24)),
                BackColor = GruvboxTheme.Bg0Hard,
                Padding = new Padding(S(14), 0, S(12), 0)
            };
            statusBar.Paint += (s, e) =>
            {
                using (var p = new Pen(GruvboxTheme.Bg1))
                    e.Graphics.DrawLine(p, 0, 0, statusBar.Width, 0);
            };
            _lblStatusBar = new Label
            {
                Text = "Pronto  •  Minimizar ou fechar (X) mantém ativo na bandeja do Windows",
                Dock = DockStyle.Fill,
                ForeColor = GruvboxTheme.Fg4,
                Font = new Font("Segoe UI", 8f),
                TextAlign = ContentAlignment.MiddleLeft
            };
            statusBar.Controls.Add(_lblStatusBar);
            Controls.Add(statusBar);
        }

        private void SwitchPage(int index)
        {
            if (index < 0 || index >= _pages.Length) return;
            _activePageIndex = index;
            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i].Visible = (i == index);
                _navButtons[i].IsActive = (i == index);
            }

            if (_busy) return;
            if (index == 2 && _actuationTab.NeedsInitialHardwareRead)
                ReadActuationAsync();
            else if (index == 3 && _keysSocdTab.NeedsInitialHardwareRead)
                ReadKeysAsync();
            else if (index == 4 && _performanceTab.NeedsInitialHardwareRead)
                ReadPerformanceAsync();
        }

        private void LoadProfileIntoTabs(KeyboardProfile p)
        {
            _lightingTab.LoadProfile(p, _socdCurrentlyOn);
            _actuationTab.LoadProfile(p);
            _keysSocdTab.LoadProfile(p);
            _performanceTab.LoadProfile(p);
        }

        private void BuildMenus()
        {
            _moreMenu = new ContextMenuStrip();
            _moreMenu.Renderer = GruvboxTheme.CreateMenuRenderer();

            _menuAutoMonitor = new ToolStripMenuItem("Monitoramento automático por processo")
            {
                CheckOnClick = true,
                Checked = _config.AutoMonitorEnabled
            };
            _menuAutoMonitor.Click += (s, e) =>
            {
                _config.AutoMonitorEnabled = _menuAutoMonitor.Checked;
                SaveConfig();
                _lblStatusBar.Text = _config.AutoMonitorEnabled
                    ? "Monitoramento automático ATIVO"
                    : "Monitoramento automático PAUSADO";
            };
            _moreMenu.Items.Add(_menuAutoMonitor);

            _moreMenu.Items.Add(new ToolStripSeparator());
            _moreMenu.Items.Add("Atualizar status do teclado", null, (s, e) => RefreshDeviceAsync());
            _moreMenu.Items.Add("Abrir pasta de configuração e perfis", null, (s, e) => Process.Start("explorer.exe", _baseDir));
            _moreMenu.Items.Add(new ToolStripSeparator());
            _moreMenu.Items.Add("Sair completamente", null, (s, e) => ExitApplication());
        }

        private void RebuildTrayProfilesMenu()
        {
            _trayProfilesMenu.DropDownItems.Clear();
            foreach (var p in _profiles.ListProfiles())
            {
                string id = p.Id;
                bool socdDef = p.DefaultSocdEnabled;
                var item = new ToolStripMenuItem(p.Name, null, (s, e) =>
                {
                    _activeProfileId = id;
                    _config.ActiveProfileId = id;
                    SaveConfig();
                    BeginUi(() =>
                    {
                        var loaded = _profiles.LoadProfile(id);
                        _overviewTab.RefreshAll(_lastRunning);
                        LoadProfileIntoTabs(loaded);
                    });
                    ApplyStateAsync(id, socdDef, "bandeja", true, false, false);
                });
                item.Checked = string.Equals(p.Id, _activeProfileId, StringComparison.OrdinalIgnoreCase);
                _trayProfilesMenu.DropDownItems.Add(item);
            }
        }

        private void LoadInitialUiState()
        {
            _updatingUi = true;
            try
            {
                _chkStartup.Checked = StartupService.IsEnabled();
                _menuAutoMonitor.Checked = _config.AutoMonitorEnabled;
                var active = _profiles.GetActiveOrFirstProfile();
                _activeProfileId = active.Id;
                _socdCurrentlyOn = active.DefaultSocdEnabled;
                _overviewTab.RefreshAll(_lastRunning);
                LoadProfileIntoTabs(active);
            }
            finally
            {
                _updatingUi = false;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (_startMinimized)
            {
                Hide();
                ShowInTaskbar = false;
            }
            RefreshDeviceAsync();
            _pollTimer.Start();
            OnPollTick(this, EventArgs.Empty);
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

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            if (_activePageIndex == 1 && _lightingTab != null)
            {
                if (_lightingTab.ForwardMouseWheel(Cursor.Position, e.Delta))
                    return;
            }
            base.OnMouseWheel(e);
        }

        private void OnPollTick(object sender, EventArgs e)
        {
            var eval = AutomationService.Evaluate(_config);
            if (!SetsEqual(_lastRunning, eval.RunningRuleProcesses))
            {
                _lastRunning = eval.RunningRuleProcesses;
                if (Visible) _overviewTab.UpdateRunningProcesses(_lastRunning);
            }

            if (!_config.AutoMonitorEnabled || _busy) return;
            if ((DateTime.Now - _lastErrorAt).TotalSeconds < 4) return;

            string wantProfileId = string.IsNullOrEmpty(eval.DesiredProfileId) ? _activeProfileId : eval.DesiredProfileId;
            bool wantSocd = eval.DesiredSocd.HasValue ? eval.DesiredSocd.Value : _socdCurrentlyOn;

            bool profileDiff = !string.Equals(wantProfileId, _appliedProfileId, StringComparison.OrdinalIgnoreCase);
            bool socdDiff = !_appliedSocd.HasValue || (_appliedSocd.Value != wantSocd);

            if (!profileDiff && !socdDiff) return;

            string reason = string.IsNullOrEmpty(eval.MatchedProcess) ? "automático" : eval.MatchedProcess;
            ApplyStateAsync(wantProfileId, wantSocd, reason, profileDiff, false, false);
        }

        private static bool SetsEqual(HashSet<string> a, HashSet<string> b)
        {
            if (a == null && b == null) return true;
            if (a == null || b == null || a.Count != b.Count) return false;
            return a.SetEquals(b);
        }

        private void SetAllTabsBusy(bool busy)
        {
            _lightingTab.SetApplyingBusy(busy);
            _actuationTab.SetBusy(busy);
            _keysSocdTab.SetBusy(busy);
            _performanceTab.SetBusy(busy);
            _btnSidebarSocd.Enabled = !busy;
        }

        private void ApplyStateAsync(
            string profileId,
            bool enableSocd,
            string reason,
            bool forceLed,
            bool forceGameMode,
            bool forceRt,
            bool forceKey = false,
            bool forceFn = false)
        {
            if (_busy) return;
            _busy = true;
            _overviewTab.UpdateSocdVisual("APLICANDO...", "Comunicando com o teclado...", GruvboxTheme.OrangeDark, false);
            _btnSidebarSocd.Text = "APLICANDO...";
            _btnSidebarSocd.FillColor = GruvboxTheme.OrangeDark;
            _btnSidebarSocd.BorderColor = GruvboxTheme.Orange;
            SetAllTabsBusy(true);

            Task.Run(() =>
            {
                try
                {
                    var profile = _profiles.LoadProfile(profileId) ?? _profiles.GetActiveOrFirstProfile();
                    var res = _profiles.ApplyEffectiveState(
                        profile,
                        enableSocd,
                        forceLedWrite: forceLed,
                        forceKeyWrite: forceKey,
                        forceGameModeWrite: forceGameMode,
                        forceRtWrite: forceRt,
                        forceFnWrite: forceFn);

                    _activeProfileId = profile.Id;
                    _socdCurrentlyOn = enableSocd;
                    _appliedProfileId = profile.Id;
                    _appliedSocd = enableSocd;
                    _lastErrorAt = DateTime.MinValue;

                    _log.Write(string.Format("OK ({0}) via {1}: Perfil='{2}', SOCD={3} [{4}]",
                        reason, res.Connection, profile.Name, enableSocd ? "ON" : "OFF", res.AppliedBlocks));

                    BeginUi(() =>
                    {
                        if (enableSocd)
                            UpdateStatusVisual("SOCD: LIGADO", reason == "manual" ? "Alterado manualmente" : ("Ativado (" + reason + ")"), GruvboxTheme.RedDark, _iconSocdOn, profile.Name, res.Connection);
                        else
                            UpdateStatusVisual("SOCD: DESLIGADO", reason == "manual" ? "Alterado manualmente" : ("Desativado por " + reason), GruvboxTheme.BlueDark, _iconSocdOff, profile.Name, res.Connection);

                        _lightingTab.SetSocdState(enableSocd);

                        if (_config.ShowNotifications && reason != "leds" && reason != "indicador" && reason != "atuacao" && reason != "desempenho" && reason != "teclas")
                        {
                            _notify.BalloonTipTitle = "AULA HE Control — " + profile.Name;
                            _notify.BalloonTipText = enableSocd ? "SOCD LIGADO" : ("SOCD DESLIGADO (" + reason + ")");
                            _notify.ShowBalloonTip(2000);
                        }
                    });
                }
                catch (Exception ex)
                {
                    _lastErrorAt = DateTime.Now;
                    _log.Write("ERRO (" + reason + "): " + ex.Message);
                    BeginUi(() =>
                    {
                        _overviewTab.UpdateSocdVisual("TECLADO OFFLINE", "Toque uma tecla para acordar o 2.4GHz ou conecte o USB.", GruvboxTheme.OrangeDark, true);
                        _btnSidebarSocd.Text = "OFFLINE";
                        _btnSidebarSocd.FillColor = GruvboxTheme.Bg1;
                        _btnSidebarSocd.BorderColor = GruvboxTheme.Yellow;
                        _lblStatusBar.Text = "Aguardando teclado acordar: " + ex.Message;
                        _notify.Icon = _iconWarn;
                        Icon = _iconWarn;
                    });
                }
                finally
                {
                    _busy = false;
                    BeginUi(() => SetAllTabsBusy(false));
                }
            });
        }

        private void ReadActuationAsync()
        {
            if (_busy) return;
            _busy = true;
            SetAllTabsBusy(true);
            _lblStatusBar.Text = "Lendo atuação e Rapid Trigger (1024B) do teclado...";

            Task.Run(() =>
            {
                try
                {
                    byte[] raw = _profiles.ReadLiveMagneticRt();
                    _log.Write("Atuação/RT lidos do teclado (1024B).");
                    BeginUi(() =>
                    {
                        _actuationTab.SetLiveBytesFromHardware(raw);
                        _lblStatusBar.Text = "Atuação e Rapid Trigger carregados do teclado.";
                    });
                }
                catch (Exception ex)
                {
                    _log.Write("ERRO ao ler atuação/RT: " + ex.Message);
                    BeginUi(() => _lblStatusBar.Text = "Erro ao ler atuação (teclado em sleep 2.4GHz): " + ex.Message);
                }
                finally
                {
                    _busy = false;
                    BeginUi(() => SetAllTabsBusy(false));
                }
            });
        }

        private void ReadKeysAsync()
        {
            if (_busy) return;
            _busy = true;
            SetAllTabsBusy(true);
            _lblStatusBar.Text = "Lendo camada principal (0x12) e camada FN (0x16) do teclado...";

            Task.Run(() =>
            {
                try
                {
                    byte[] key512;
                    byte[] fn512;
                    _profiles.ReadLiveKeyAndFnMatrices(out key512, out fn512);
                    _log.Write("Matrizes de teclas (Principal 512B + FN 512B) lidas do teclado.");
                    BeginUi(() =>
                    {
                        _keysSocdTab.SetLiveMatricesFromHardware(key512, fn512);
                        _lblStatusBar.Text = "Teclas (camada Principal e FN) carregadas do teclado.";
                    });
                }
                catch (Exception ex)
                {
                    _log.Write("ERRO ao ler teclas/FN: " + ex.Message);
                    BeginUi(() => _lblStatusBar.Text = "Erro ao ler teclas (teclado em sleep 2.4GHz): " + ex.Message);
                }
                finally
                {
                    _busy = false;
                    BeginUi(() => SetAllTabsBusy(false));
                }
            });
        }

        private void ReadPerformanceAsync()
        {
            if (_busy) return;
            _busy = true;
            SetAllTabsBusy(true);
            _lblStatusBar.Text = "Lendo desempenho e travas (0x11) do teclado...";

            Task.Run(() =>
            {
                try
                {
                    byte[] raw = _profiles.ReadLiveGameMode();
                    _log.Write("Configurações de desempenho lidas do teclado (56B).");
                    BeginUi(() =>
                    {
                        _performanceTab.SetLiveBytesFromHardware(raw);
                        _lblStatusBar.Text = "Configurações de desempenho carregadas do teclado.";
                    });
                }
                catch (Exception ex)
                {
                    _log.Write("ERRO ao ler desempenho: " + ex.Message);
                    BeginUi(() => _lblStatusBar.Text = "Erro ao ler desempenho (teclado em sleep 2.4GHz): " + ex.Message);
                }
                finally
                {
                    _busy = false;
                    BeginUi(() => SetAllTabsBusy(false));
                }
            });
        }

        private void CaptureProfileFromKeyboardAsync(string name)
        {
            if (_busy) return;
            _busy = true;
            _overviewTab.UpdateSocdVisual("LENDO...", "Lendo perfil atual do teclado...", GruvboxTheme.OrangeDark, false);
            SetAllTabsBusy(true);

            Task.Run(() =>
            {
                try
                {
                    var captured = _profiles.CaptureFromKeyboard(null, name, includeRt: true);
                    _activeProfileId = captured.Id;
                    _config.ActiveProfileId = captured.Id;
                    SaveConfig();
                    _socdCurrentlyOn = captured.DefaultSocdEnabled;

                    _log.Write(string.Format("Perfil '{0}' ({1}) capturado do teclado (SOCD={2}).", captured.Name, captured.Id, captured.DefaultSocdEnabled));
                    BeginUi(() =>
                    {
                        _overviewTab.RefreshAll(_lastRunning);
                        LoadProfileIntoTabs(captured);
                        UpdateStatusVisual(
                            _socdCurrentlyOn ? "SOCD: LIGADO" : "SOCD: DESLIGADO",
                            "Perfil '" + captured.Name + "' capturado do teclado!",
                            _socdCurrentlyOn ? GruvboxTheme.RedDark : GruvboxTheme.BlueDark,
                            _socdCurrentlyOn ? _iconSocdOn : _iconSocdOff,
                            captured.Name,
                            captured.Connection);
                    });
                }
                catch (Exception ex)
                {
                    _log.Write("ERRO ao capturar perfil: " + ex.Message);
                    BeginUi(() => MessageBox.Show(this, ex.Message, "Erro ao ler teclado", MessageBoxButtons.OK, MessageBoxIcon.Warning));
                }
                finally
                {
                    _busy = false;
                    BeginUi(() =>
                    {
                        _overviewTab.UpdateSocdVisual(_socdCurrentlyOn ? "SOCD: LIGADO" : "SOCD: DESLIGADO", "Pronto", _socdCurrentlyOn ? GruvboxTheme.RedDark : GruvboxTheme.BlueDark, true);
                        SetAllTabsBusy(false);
                    });
                }
            });
        }

        private void RefreshDeviceAsync()
        {
            Task.Run(() =>
            {
                try
                {
                    var info = _queue.Run(dev => AulaProtocol.GetDeviceInfo(dev, _config.ChunkDelayMs));
                    string name = string.IsNullOrEmpty(info.Product) ? "AULA HE" : info.Product;
                    string meta = string.Format("FW {0}  •  Bat {1}%", info.FirmwareVersion, info.BatteryPercent);
                    BeginUi(() =>
                    {
                        _lblDevName.Text = name;
                        _lblDevName.ForeColor = GruvboxTheme.Green;
                        _lblDevMeta.Text = meta;
                    });
                }
                catch
                {
                    BeginUi(() =>
                    {
                        _lblDevName.Text = "Desconectado";
                        _lblDevName.ForeColor = GruvboxTheme.Yellow;
                        _lblDevMeta.Text = "Toque p/ acordar";
                    });
                }
            });
        }

        private void UpdateStatusVisual(string socdText, string hint, Color color, Icon icon, string profileName, string connection)
        {
            _overviewTab.UpdateSocdVisual(socdText, hint, color, true);
            _btnSidebarSocd.Text = _socdCurrentlyOn ? "SOCD: LIGADO" : "SOCD: DESLIGADO";
            _btnSidebarSocd.FillColor = _socdCurrentlyOn ? GruvboxTheme.RedDark : GruvboxTheme.BlueDark;
            _btnSidebarSocd.BorderColor = _socdCurrentlyOn ? GruvboxTheme.Red : GruvboxTheme.Blue;
            _btnSidebarSocd.Invalidate();

            _notify.Icon = icon;
            Icon = icon;
            _trayStatus.Text = profileName + " | " + socdText;
            _notify.Text = "AULA HE - " + socdText;
            _lblStatusBar.Text = string.Format("Perfil: {0}  •  {1}  •  {2}", profileName, socdText, connection);
        }

        private void SaveConfig()
        {
            try { _config.Save(_configPath); } catch { }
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
            _overviewTab.UpdateRunningProcesses(_lastRunning);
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
            _ledStreamer.Dispose();
            _notify.Visible = false;
            _notify.Dispose();
            Close();
            Application.Exit();
        }

        private static Icon CreateStatusIcon(Color dotColor)
        {
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                using (var b = new SolidBrush(GruvboxTheme.Bg0Hard))
                    g.FillEllipse(b, 2, 2, 28, 28);
                using (var p = new Pen(GruvboxTheme.Bg2, 2f))
                    g.DrawEllipse(p, 2, 2, 27, 27);
                using (var dot = new SolidBrush(dotColor))
                    g.FillEllipse(dot, 7, 7, 18, 18);
                IntPtr hIcon = bmp.GetHicon();
                try { return (Icon)Icon.FromHandle(hIcon).Clone(); }
                finally { DestroyIcon(hIcon); }
            }
        }
    }
}

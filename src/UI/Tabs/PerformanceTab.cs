using System;
using System.Drawing;
using System.Windows.Forms;

namespace AulaSocdSwitcher
{
    public class PerformanceTab : UserControl
    {
        private readonly ProfileService _profiles;
        private readonly float _dpiScale;

        private KeyboardProfile _profile;
        private GameModeSettings _settings;
        private bool _busy = false;

        private Label _lblProfile;
        private ComboBox _cmbReportRate;
        private NumericUpDown _numSleepMinutes;
        private GruvboxSegment _segSystemMode;

        private CheckBox _chkDisableWin;
        private CheckBox _chkDisableAltTab;
        private CheckBox _chkDisableAltF4;
        private CheckBox _chkNkro;

        private NumericUpDown _numTopDeadzone;
        private NumericUpDown _numBotDeadzone;
        private CheckBox _chkStability;
        private CheckBox _chkAutoCalib;

        private Label _lblHint;
        private GruvboxButton _btnReadKb;
        private GruvboxButton _btnApply;

        public event EventHandler<KeyboardProfile> ApplyPerformanceRequested;
        public event EventHandler ReadPerformanceFromKeyboardRequested;

        private int S(int px) { return (int)Math.Round(px * _dpiScale); }

        public PerformanceTab(ProfileService profiles, float dpiScale)
        {
            _profiles = profiles;
            _dpiScale = dpiScale;

            BackColor = GruvboxTheme.Bg0;
            ForeColor = GruvboxTheme.Fg1;
            Font = new Font("Segoe UI", 9f);
            Dock = DockStyle.Fill;

            BuildUi();
        }

        public bool NeedsInitialHardwareRead
        {
            get { return _profile == null || string.IsNullOrEmpty(_profile.GameModeB64); }
        }

        private void BuildUi()
        {
            // ---- Header ----
            _lblProfile = new Label
            {
                Text = "Desempenho do Hardware — Perfil: Padrão",
                Location = new Point(S(14), S(14)),
                Size = new Size(S(590), S(24)),
                ForeColor = GruvboxTheme.Yellow,
                Font = new Font("Segoe UI", 10.5f, FontStyle.Bold)
            };
            Controls.Add(_lblProfile);

            _btnReadKb = new GruvboxButton
            {
                Text = "Ler do Teclado",
                Location = new Point(S(626), S(10)),
                Size = new Size(S(120), S(32))
            };
            _btnReadKb.Click += (s, e) =>
            {
                var h = ReadPerformanceFromKeyboardRequested;
                if (h != null) h(this, EventArgs.Empty);
            };
            Controls.Add(_btnReadKb);

            // ---- Card 1: Taxa de Resposta e Energia ----
            var cardPoll = new GruvboxCard
            {
                Title = "Polling Rate & Energia Sem Fio (2.4GHz)",
                Location = new Point(S(14), S(52)),
                Size = new Size(S(732), S(138))
            };
            Controls.Add(cardPoll);

            cardPoll.Controls.Add(new Label
            {
                Text = "Polling Rate:",
                Location = new Point(S(16), S(46)),
                AutoSize = true,
                ForeColor = GruvboxTheme.Fg1,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            });

            _cmbReportRate = new ComboBox
            {
                Location = new Point(S(112), S(42)),
                Size = new Size(S(162), S(24)),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            GruvboxTheme.StyleCombo(_cmbReportRate);
            _cmbReportRate.Items.AddRange(GameModeSettings.ReportRateLabels);
            cardPoll.Controls.Add(_cmbReportRate);

            cardPoll.Controls.Add(new Label
            {
                Text = "Suspensão 2.4GHz (min):",
                Location = new Point(S(312), S(46)),
                AutoSize = true,
                ForeColor = GruvboxTheme.Fg3
            });

            _numSleepMinutes = new NumericUpDown
            {
                Location = new Point(S(468), S(43)),
                Size = new Size(S(62), S(24)),
                Minimum = 0,
                Maximum = 30,
                Value = 10
            };
            GruvboxTheme.StyleNumeric(_numSleepMinutes);
            cardPoll.Controls.Add(_numSleepMinutes);

            cardPoll.Controls.Add(new Label
            {
                Text = "(0 = nunca entrar em sleep)",
                Location = new Point(S(538), S(46)),
                AutoSize = true,
                ForeColor = GruvboxTheme.Fg4,
                Font = new Font("Segoe UI", 8.25f)
            });

            cardPoll.Controls.Add(new Label
            {
                Text = "Layout do sistema:",
                Location = new Point(S(16), S(92)),
                AutoSize = true,
                ForeColor = GruvboxTheme.Fg3
            });

            _segSystemMode = new GruvboxSegment
            {
                Items = new string[] { "Windows", "macOS" },
                Location = new Point(S(134), S(86)),
                Size = new Size(S(210), S(30)),
                SelectedIndex = 0
            };
            cardPoll.Controls.Add(_segSystemMode);

            // ---- Card 2: Travas de Jogo (Game Mode) ----
            var cardLocks = new GruvboxCard
            {
                Title = "Travas de Jogo & N-Key Rollover (Game Mode)",
                Location = new Point(S(14), S(200)),
                Size = new Size(S(732), S(124))
            };
            Controls.Add(cardLocks);

            _chkDisableWin = new CheckBox { Text = "Bloquear tecla Windows (Win Lock)", Location = new Point(S(16), S(44)), AutoSize = true };
            GruvboxTheme.StyleCheckBox(_chkDisableWin);
            cardLocks.Controls.Add(_chkDisableWin);

            _chkDisableAltTab = new CheckBox { Text = "Bloquear atalho Alt + Tab", Location = new Point(S(340), S(44)), AutoSize = true };
            GruvboxTheme.StyleCheckBox(_chkDisableAltTab);
            cardLocks.Controls.Add(_chkDisableAltTab);

            _chkDisableAltF4 = new CheckBox { Text = "Bloquear atalho Alt + F4", Location = new Point(S(16), S(82)), AutoSize = true };
            GruvboxTheme.StyleCheckBox(_chkDisableAltF4);
            cardLocks.Controls.Add(_chkDisableAltF4);

            _chkNkro = new CheckBox { Text = "Ativar NKRO completo (N-Key Rollover)", Location = new Point(S(340), S(82)), AutoSize = true };
            GruvboxTheme.StyleCheckBox(_chkNkro);
            cardLocks.Controls.Add(_chkNkro);

            // ---- Card 3: Sensores Magneticos & Estabilidade ----
            var cardSensor = new GruvboxCard
            {
                Title = "Deadzones dos Switches Magnéticos & Estabilidade",
                Location = new Point(S(14), S(334)),
                Size = new Size(S(732), S(162))
            };
            Controls.Add(cardSensor);

            cardSensor.Controls.Add(new Label
            {
                Text = "Deadzone superior (topo, mm):",
                Location = new Point(S(16), S(48)),
                AutoSize = true,
                ForeColor = GruvboxTheme.Fg3
            });

            _numTopDeadzone = new NumericUpDown
            {
                Location = new Point(S(212), S(44)),
                Size = new Size(S(72), S(24)),
                DecimalPlaces = 2,
                Increment = 0.05m,
                Minimum = 0.00m,
                Maximum = 1.00m
            };
            GruvboxTheme.StyleNumeric(_numTopDeadzone);
            cardSensor.Controls.Add(_numTopDeadzone);

            cardSensor.Controls.Add(new Label
            {
                Text = "Deadzone inferior (fundo, mm):",
                Location = new Point(S(340), S(48)),
                AutoSize = true,
                ForeColor = GruvboxTheme.Fg3
            });

            _numBotDeadzone = new NumericUpDown
            {
                Location = new Point(S(536), S(44)),
                Size = new Size(S(72), S(24)),
                DecimalPlaces = 2,
                Increment = 0.05m,
                Minimum = 0.00m,
                Maximum = 1.00m
            };
            GruvboxTheme.StyleNumeric(_numBotDeadzone);
            cardSensor.Controls.Add(_numBotDeadzone);

            _chkStability = new CheckBox { Text = "Modo Estabilidade magnética (reduz trepidação em cursos curtos)", Location = new Point(S(16), S(98)), AutoSize = true };
            GruvboxTheme.StyleCheckBox(_chkStability);
            cardSensor.Controls.Add(_chkStability);

            _chkAutoCalib = new CheckBox { Text = "Calibração adaptativa automática", Location = new Point(S(462), S(98)), AutoSize = true };
            GruvboxTheme.StyleCheckBox(_chkAutoCalib);
            cardSensor.Controls.Add(_chkAutoCalib);

            // ---- Rodape ----
            _lblHint = new Label
            {
                Text = "Ajuste polling rate, travas de jogo e deadzones e clique em Salvar.",
                Location = new Point(S(14), S(524)),
                Size = new Size(S(508), S(22)),
                ForeColor = GruvboxTheme.Fg4,
                Font = new Font("Segoe UI", 8.25f),
                TextAlign = ContentAlignment.MiddleLeft
            };
            Controls.Add(_lblHint);

            _btnApply = new GruvboxButton
            {
                Text = "Salvar e Aplicar Desempenho",
                IsPrimary = true,
                Location = new Point(S(534), S(518)),
                Size = new Size(S(212), S(34))
            };
            _btnApply.Click += (s, e) => SaveAndApply();
            Controls.Add(_btnApply);
        }

        public void LoadProfile(KeyboardProfile profile)
        {
            _profile = profile;
            if (_profile == null) return;
            _profile.Normalize();
            _lblProfile.Text = "Desempenho do Hardware — Perfil: " + _profile.Name;

            if (!string.IsNullOrEmpty(_profile.GameModeB64))
            {
                _settings = GameModeSettings.FromBytes(Convert.FromBase64String(_profile.GameModeB64));
                SyncControlsFromSettings();
                _lblHint.Text = "Desempenho carregado do perfil '" + _profile.Name + "'.";
            }
            else
            {
                _settings = GameModeSettings.FromBytes(new byte[56]);
                SyncControlsFromSettings();
                _lblHint.Text = "Clique em 'Ler do Teclado' para ler o desempenho atual do hardware.";
            }
        }

        public void SetLiveBytesFromHardware(byte[] gameMode56)
        {
            if (gameMode56 == null || gameMode56.Length < 56) return;
            _settings = GameModeSettings.FromBytes(gameMode56);
            if (_profile != null)
            {
                _profile.GameModeB64 = Convert.ToBase64String(_settings.ToBytes());
                _profiles.SaveProfile(_profile);
            }
            SyncControlsFromSettings();
            _lblHint.Text = "Desempenho lido direto do teclado!";
        }

        public void SetBusy(bool busy)
        {
            _busy = busy;
            _btnApply.Enabled = !busy;
            _btnReadKb.Enabled = !busy;
            _btnApply.Text = busy ? "Aplicando..." : "Salvar e Aplicar Desempenho";
        }

        private void SyncControlsFromSettings()
        {
            if (_settings == null) return;
            _cmbReportRate.SelectedIndex = Math.Max(0, Math.Min(6, _settings.ReportRateIndex));
            _numSleepMinutes.Value = Math.Max(0, Math.Min(30, _settings.SleepTimeMinutes));
            _segSystemMode.SelectedIndex = _settings.SystemMode == 1 ? 1 : 0;

            _chkDisableWin.Checked = _settings.DisableWinKey;
            _chkDisableAltTab.Checked = _settings.DisableAltTab;
            _chkDisableAltF4.Checked = _settings.DisableAltF4;
            _chkNkro.Checked = _settings.NkroEnabled;

            _numTopDeadzone.Value = (decimal)Math.Max(0.0, Math.Min(1.0, _settings.TopDeadZoneMm));
            _numBotDeadzone.Value = (decimal)Math.Max(0.0, Math.Min(1.0, _settings.BottomDeadZoneMm));
            _chkStability.Checked = _settings.StabilityMode;
            _chkAutoCalib.Checked = _settings.AutoCalibration;
        }

        private void SaveAndApply()
        {
            if (_busy || _profile == null || _settings == null) return;

            _settings.ReportRateIndex = Math.Max(0, _cmbReportRate.SelectedIndex);
            _settings.SleepTimeMinutes = (int)_numSleepMinutes.Value;
            _settings.SystemMode = _segSystemMode.SelectedIndex == 1 ? 1 : 0;

            _settings.DisableWinKey = _chkDisableWin.Checked;
            _settings.DisableAltTab = _chkDisableAltTab.Checked;
            _settings.DisableAltF4 = _chkDisableAltF4.Checked;
            _settings.NkroEnabled = _chkNkro.Checked;

            _settings.TopDeadZoneMm = (double)_numTopDeadzone.Value;
            _settings.BottomDeadZoneMm = (double)_numBotDeadzone.Value;
            _settings.StabilityMode = _chkStability.Checked;
            _settings.AutoCalibration = _chkAutoCalib.Checked;

            _profile.GameModeB64 = Convert.ToBase64String(_settings.ToBytes());
            _profiles.SaveProfile(_profile);

            var h = ApplyPerformanceRequested;
            if (h != null) h(this, _profile);
        }
    }
}

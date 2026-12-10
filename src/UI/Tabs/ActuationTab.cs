using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace AulaSocdSwitcher
{
    public class ActuationTab : UserControl
    {
        private readonly AppConfig _config;
        private readonly ProfileService _profiles;
        private readonly float _dpiScale;

        private KeyboardProfile _profile;
        private MagneticRtTable _rtTable;
        private readonly HashSet<int> _selectedSlots = new HashSet<int>();
        private bool _syncing = false;
        private bool _dirtyEditor = false;
        private bool _busy = false;

        private Label _lblProfile;
        private GruvboxButton _btnSelAll;
        private GruvboxButton _btnSelWasd;
        private GruvboxButton _btnSelMove;
        private GruvboxButton _btnSelClear;
        private GruvboxButton _btnReadKb;

        private KeyboardViewControl _kbView;

        private GruvboxSlider _sldActuation;
        private NumericUpDown _numActuation;
        private CheckBox _chkRtEnabled;
        private NumericUpDown _numPressRt;
        private NumericUpDown _numReleaseRt;
        private CheckBox _chkContinuous;
        private CheckBox _chkRampage;
        private GruvboxButton _btnApplySelected;
        private GruvboxButton _btnSaveSend;
        private Label _lblHint;

        public event EventHandler<KeyboardProfile> ApplyActuationRequested;
        public event EventHandler ReadActuationFromKeyboardRequested;

        private int S(int px) { return (int)Math.Round(px * _dpiScale); }

        public ActuationTab(AppConfig config, ProfileService profiles, float dpiScale)
        {
            _config = config;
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
            get { return _profile == null || string.IsNullOrEmpty(_profile.MagneticRtB64); }
        }

        private void BuildUi()
        {
            // ---- 1. Barra de Selecao Rapida ----
            _btnSelAll = new GruvboxButton { Text = "Todas (61)", Location = new Point(S(14), S(10)), Size = new Size(S(86), S(32)) };
            _btnSelAll.Click += (s, e) => SelectSlots(GetAllLayoutSlots());
            Controls.Add(_btnSelAll);

            _btnSelWasd = new GruvboxButton { Text = "WASD", Location = new Point(S(106), S(10)), Size = new Size(S(68), S(32)) };
            _btnSelWasd.Click += (s, e) => SelectSlots(new int[] { 34, 49, 50, 51 });
            Controls.Add(_btnSelWasd);

            _btnSelMove = new GruvboxButton { Text = "Movimento FPS", Location = new Point(S(180), S(10)), Size = new Size(S(126), S(32)) };
            _btnSelMove.Click += (s, e) => SelectSlots(new int[] { 33, 34, 35, 49, 50, 51, 64, 80, 82, 83 });
            Controls.Add(_btnSelMove);

            _btnSelClear = new GruvboxButton { Text = "Limpar", Location = new Point(S(312), S(10)), Size = new Size(S(70), S(32)) };
            _btnSelClear.Click += (s, e) => { _selectedSlots.Clear(); RefreshKeyboardOverlay(); UpdateApplySelectedLabel(); };
            Controls.Add(_btnSelClear);

            _lblProfile = new Label
            {
                Text = "Perfil: Padrão",
                Location = new Point(S(392), S(16)),
                Size = new Size(S(226), S(20)),
                ForeColor = GruvboxTheme.Yellow,
                Font = new Font("Segoe UI", 8.75f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleRight,
                AutoEllipsis = true
            };
            Controls.Add(_lblProfile);

            _btnReadKb = new GruvboxButton { Text = "Ler do Teclado", Location = new Point(S(626), S(10)), Size = new Size(S(120), S(32)) };
            _btnReadKb.Click += (s, e) =>
            {
                var h = ReadActuationFromKeyboardRequested;
                if (h != null) h(this, EventArgs.Empty);
            };
            Controls.Add(_btnReadKb);

            // ---- 2. Teclado Visual (ActuationMap) ----
            var kbCard = new GruvboxCard
            {
                Location = new Point(S(14), S(50)),
                Size = new Size(S(732), S(244)),
                BackColor = GruvboxTheme.Bg0Hard,
                BorderColor = GruvboxTheme.Bg2,
                Padding = new Padding(S(6))
            };
            _kbView = new KeyboardViewControl
            {
                Dock = DockStyle.Fill,
                Mode = KeyboardViewControl.ViewMode.ActuationMap,
                BackColor = GruvboxTheme.Bg0Hard
            };
            _kbView.KeyLeftDown += OnKeyLeftDown;
            _kbView.KeyRightDown += OnKeyRightDown;
            _kbView.KeyDrag += OnKeyDrag;
            _kbView.KeyHoverChanged += OnKeyHover;
            kbCard.Controls.Add(_kbView);
            Controls.Add(kbCard);

            // ---- 3. Card Parametros de Atuacao & Rapid Trigger ----
            var cardCfg = new GruvboxCard
            {
                Title = "Ponto de Atuação e Rapid Trigger (switches magnéticos)",
                Location = new Point(S(14), S(302)),
                Size = new Size(S(732), S(206))
            };
            Controls.Add(cardCfg);

            cardCfg.Controls.Add(new Label
            {
                Text = "Atuação (mm):",
                Location = new Point(S(14), S(44)),
                AutoSize = true,
                ForeColor = GruvboxTheme.Fg1,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold)
            });

            _sldActuation = new GruvboxSlider
            {
                Location = new Point(S(112), S(40)),
                Size = new Size(S(294), S(24)),
                Minimum = 10,
                Maximum = 380,
                Value = 100,
                StepSnap = 5,
                AccentColor = GruvboxTheme.Orange
            };
            _sldActuation.ValueChanged += (s, e) =>
            {
                if (_syncing) return;
                _syncing = true;
                _numActuation.Value = (decimal)(_sldActuation.Value / 100.0);
                _syncing = false;
                _dirtyEditor = true;
            };
            cardCfg.Controls.Add(_sldActuation);

            _numActuation = new NumericUpDown
            {
                Location = new Point(S(414), S(40)),
                Size = new Size(S(68), S(24)),
                DecimalPlaces = 2,
                Increment = 0.05m,
                Minimum = 0.10m,
                Maximum = 3.80m,
                Value = 1.00m
            };
            GruvboxTheme.StyleNumeric(_numActuation);
            _numActuation.ValueChanged += (s, e) =>
            {
                if (_syncing) return;
                _syncing = true;
                _sldActuation.Value = (int)Math.Round((double)_numActuation.Value * 100.0);
                _syncing = false;
                _dirtyEditor = true;
            };
            cardCfg.Controls.Add(_numActuation);

            _btnApplySelected = new GruvboxButton
            {
                Text = "Aplicar nas selecionadas (0)",
                Location = new Point(S(494), S(37)),
                Size = new Size(S(224), S(30))
            };
            _btnApplySelected.Click += (s, e) => ApplyEditorValuesToSelection();
            cardCfg.Controls.Add(_btnApplySelected);

            // Linha 2: Rapid Trigger
            _chkRtEnabled = new CheckBox
            {
                Text = "Rapid Trigger (RT)",
                Location = new Point(S(14), S(94)),
                AutoSize = true,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                Checked = true
            };
            GruvboxTheme.StyleCheckBox(_chkRtEnabled);
            _chkRtEnabled.ForeColor = GruvboxTheme.Green;
            _chkRtEnabled.CheckedChanged += (s, e) =>
            {
                UpdateRtEnableState();
                if (!_syncing) _dirtyEditor = true;
            };
            cardCfg.Controls.Add(_chkRtEnabled);

            cardCfg.Controls.Add(new Label { Text = "Pressionar (mm):", Location = new Point(S(164), S(96)), AutoSize = true, ForeColor = GruvboxTheme.Fg3 });

            _numPressRt = new NumericUpDown
            {
                Location = new Point(S(268), S(93)),
                Size = new Size(S(68), S(24)),
                DecimalPlaces = 2,
                Increment = 0.05m,
                Minimum = 0.02m,
                Maximum = 2.00m,
                Value = 0.10m
            };
            GruvboxTheme.StyleNumeric(_numPressRt);
            _numPressRt.ValueChanged += (s, e) => { if (!_syncing) _dirtyEditor = true; };
            cardCfg.Controls.Add(_numPressRt);

            cardCfg.Controls.Add(new Label { Text = "Soltar (mm):", Location = new Point(S(350), S(96)), AutoSize = true, ForeColor = GruvboxTheme.Fg3 });

            _numReleaseRt = new NumericUpDown
            {
                Location = new Point(S(424), S(93)),
                Size = new Size(S(68), S(24)),
                DecimalPlaces = 2,
                Increment = 0.05m,
                Minimum = 0.02m,
                Maximum = 2.00m,
                Value = 0.10m
            };
            GruvboxTheme.StyleNumeric(_numReleaseRt);
            _numReleaseRt.ValueChanged += (s, e) => { if (!_syncing) _dirtyEditor = true; };
            cardCfg.Controls.Add(_numReleaseRt);

            _chkContinuous = new CheckBox { Text = "RT Contínuo", Location = new Point(S(508), S(95)), AutoSize = true };
            GruvboxTheme.StyleCheckBox(_chkContinuous);
            _chkContinuous.CheckedChanged += (s, e) => { if (!_syncing) _dirtyEditor = true; };
            cardCfg.Controls.Add(_chkContinuous);

            _chkRampage = new CheckBox { Text = "Modo Turbo", Location = new Point(S(616), S(95)), AutoSize = true };
            GruvboxTheme.StyleCheckBox(_chkRampage);
            _chkRampage.CheckedChanged += (s, e) => { if (!_syncing) _dirtyEditor = true; };
            cardCfg.Controls.Add(_chkRampage);

            cardCfg.Controls.Add(new Label
            {
                Text = "Laranja = Selecionada  •  Verde = Rapid Trigger ativo  •  Clique ou arraste no teclado acima (botão direito desmarca).",
                Location = new Point(S(14), S(168)),
                Size = new Size(S(704), S(20)),
                ForeColor = GruvboxTheme.Fg4,
                Font = new Font("Segoe UI", 8f)
            });

            // ---- 4. Rodape ----
            _lblHint = new Label
            {
                Text = "Selecione as teclas acima e ajuste a atuação em milímetros.",
                Location = new Point(S(14), S(524)),
                Size = new Size(S(510), S(22)),
                ForeColor = GruvboxTheme.Fg4,
                Font = new Font("Segoe UI", 8.25f),
                TextAlign = ContentAlignment.MiddleLeft
            };
            Controls.Add(_lblHint);

            _btnSaveSend = new GruvboxButton
            {
                Text = "Salvar e Enviar Atuação",
                IsPrimary = true,
                Location = new Point(S(542), S(518)),
                Size = new Size(S(204), S(34))
            };
            _btnSaveSend.Click += (s, e) => SaveAndSend();
            Controls.Add(_btnSaveSend);
        }

        public void LoadProfile(KeyboardProfile profile)
        {
            _profile = profile;
            if (_profile == null) return;
            _profile.Normalize();
            _lblProfile.Text = "Perfil: " + _profile.Name;

            if (!string.IsNullOrEmpty(_profile.MagneticRtB64))
            {
                byte[] raw = Convert.FromBase64String(_profile.MagneticRtB64);
                _rtTable = MagneticRtTable.FromBytes(raw);
                LoadKeyIntoEditor(KeyboardLayout.Mini60HeMax.Keys[0].Slot);
                _lblHint.Text = "Valores magnéticos carregados do perfil '" + _profile.Name + "'.";
            }
            else
            {
                _rtTable = MagneticRtTable.FromBytes(new byte[1024]);
                _lblHint.Text = "Clique em 'Ler do Teclado' para ler a atuação atual dos switches magnéticos.";
            }

            _dirtyEditor = false;
            RefreshKeyboardOverlay();
            UpdateApplySelectedLabel();
        }

        public void SetLiveBytesFromHardware(byte[] rt1024)
        {
            if (rt1024 == null || rt1024.Length < 1024) return;
            _rtTable = MagneticRtTable.FromBytes(rt1024);
            if (_profile != null)
            {
                _profile.MagneticRtB64 = Convert.ToBase64String(_rtTable.ToBytes());
                _profiles.SaveProfile(_profile);
            }

            int refSlot = 34; // W
            foreach (int s in _selectedSlots) { refSlot = s; break; }
            LoadKeyIntoEditor(refSlot);
            _dirtyEditor = false;
            RefreshKeyboardOverlay();
            _lblHint.Text = "Atuação e Rapid Trigger lidos direto do teclado!";
        }

        public void SetBusy(bool busy)
        {
            _busy = busy;
            _btnSaveSend.Enabled = !busy && _rtTable != null;
            _btnReadKb.Enabled = !busy;
            _btnSaveSend.Text = busy ? "Enviando..." : "Salvar e Enviar Atuação";
        }

        private static int[] GetAllLayoutSlots()
        {
            var keys = KeyboardLayout.Mini60HeMax.Keys;
            int[] arr = new int[keys.Length];
            for (int i = 0; i < keys.Length; i++) arr[i] = keys[i].Slot;
            return arr;
        }

        private void SelectSlots(int[] slots)
        {
            _selectedSlots.Clear();
            foreach (int s in slots) _selectedSlots.Add(s);
            if (slots.Length > 0) LoadKeyIntoEditor(slots[0]);
            RefreshKeyboardOverlay();
            UpdateApplySelectedLabel();
        }

        private void LoadKeyIntoEditor(int slot)
        {
            if (_rtTable == null) return;
            var cfg = _rtTable.GetKey(slot);
            _syncing = true;
            try
            {
                double act = cfg.ActuationMm >= 0.10 && cfg.ActuationMm <= 3.80 ? cfg.ActuationMm : 1.00;
                _numActuation.Value = (decimal)act;
                _sldActuation.Value = (int)Math.Round(act * 100.0);

                _chkRtEnabled.Checked = cfg.RapidTriggerEnabled;
                double pr = cfg.PressRtMm >= 0.02 && cfg.PressRtMm <= 2.00 ? cfg.PressRtMm : 0.10;
                double rl = cfg.ReleaseRtMm >= 0.02 && cfg.ReleaseRtMm <= 2.00 ? cfg.ReleaseRtMm : 0.10;
                _numPressRt.Value = (decimal)pr;
                _numReleaseRt.Value = (decimal)rl;
                _chkContinuous.Checked = cfg.ContinuousRt;
                _chkRampage.Checked = cfg.RampageMode;
                UpdateRtEnableState();
                _dirtyEditor = false;
            }
            finally
            {
                _syncing = false;
            }
        }

        private void UpdateRtEnableState()
        {
            bool on = _chkRtEnabled.Checked;
            _numPressRt.Enabled = on;
            _numReleaseRt.Enabled = on;
            _chkContinuous.Enabled = on;
            _chkRampage.Enabled = on;
        }

        private void UpdateApplySelectedLabel()
        {
            _btnApplySelected.Text = string.Format("Aplicar nas selecionadas ({0})", _selectedSlots.Count);
            _btnApplySelected.Enabled = _selectedSlots.Count > 0;
        }

        private void RefreshKeyboardOverlay()
        {
            var sub = new Dictionary<int, string>();
            var rtOn = new HashSet<int>();
            if (_rtTable != null)
            {
                foreach (var k in KeyboardLayout.Mini60HeMax.Keys)
                {
                    var cfg = _rtTable.GetKey(k.Slot);
                    if (cfg.ActuationMm > 0)
                        sub[k.Slot] = cfg.ActuationMm.ToString("0.00", CultureInfo.InvariantCulture);
                    if (cfg.RapidTriggerEnabled)
                        rtOn.Add(k.Slot);
                }
            }
            _kbView.SetActuationOverlay(sub, rtOn, _selectedSlots);
        }

        private void OnKeyLeftDown(object sender, KeySlotMouseEventArgs e)
        {
            if (_selectedSlots.Contains(e.Key.Slot))
            {
                _selectedSlots.Remove(e.Key.Slot);
            }
            else
            {
                _selectedSlots.Add(e.Key.Slot);
                LoadKeyIntoEditor(e.Key.Slot);
            }
            RefreshKeyboardOverlay();
            UpdateApplySelectedLabel();
        }

        private void OnKeyRightDown(object sender, KeySlotMouseEventArgs e)
        {
            _selectedSlots.Remove(e.Key.Slot);
            RefreshKeyboardOverlay();
            UpdateApplySelectedLabel();
        }

        private void OnKeyDrag(object sender, KeySlotMouseEventArgs e)
        {
            if ((e.Button & MouseButtons.Right) == MouseButtons.Right)
                _selectedSlots.Remove(e.Key.Slot);
            else
                _selectedSlots.Add(e.Key.Slot);
            RefreshKeyboardOverlay();
            UpdateApplySelectedLabel();
        }

        private void OnKeyHover(object sender, KeyCoord k)
        {
            if (k == null || _rtTable == null) return;
            var cfg = _rtTable.GetKey(k.Slot);
            if (cfg.ActuationMm <= 0)
            {
                _lblHint.Text = string.Format("Tecla {0} — Clique em 'Ler do Teclado' para ler os valores atuais.", k.Label);
                return;
            }
            if (cfg.RapidTriggerEnabled)
            {
                _lblHint.Text = string.Format("Tecla {0}  •  Atuação: {1:0.00} mm  •  RT: ON ({2:0.00} / {3:0.00} mm){4}",
                    k.Label, cfg.ActuationMm, cfg.PressRtMm, cfg.ReleaseRtMm, cfg.ContinuousRt ? "  [Contínuo]" : "");
            }
            else
            {
                _lblHint.Text = string.Format("Tecla {0}  •  Atuação: {1:0.00} mm  •  Rapid Trigger: OFF", k.Label, cfg.ActuationMm);
            }
        }

        private void ApplyEditorValuesToSelection()
        {
            if (_rtTable == null || _selectedSlots.Count == 0) return;
            foreach (int slot in _selectedSlots)
            {
                _rtTable.SetKey(new MagneticRtKeyConfig
                {
                    Slot = slot,
                    AxisType = _rtTable.DominantAxisType,
                    ActuationMm = (double)_numActuation.Value,
                    RapidTriggerEnabled = _chkRtEnabled.Checked,
                    PressRtMm = (double)_numPressRt.Value,
                    ReleaseRtMm = (double)_numReleaseRt.Value,
                    ContinuousRt = _chkContinuous.Checked,
                    RampageMode = _chkRampage.Checked
                });
            }
            _dirtyEditor = false;
            RefreshKeyboardOverlay();
            _lblHint.Text = string.Format("Aplicado em {0} tecla(s). Clique em 'Salvar e Enviar Atuação'.", _selectedSlots.Count);
        }

        private void SaveAndSend()
        {
            if (_busy || _profile == null || _rtTable == null) return;
            if (_dirtyEditor && _selectedSlots.Count > 0)
                ApplyEditorValuesToSelection();

            _profile.MagneticRtB64 = Convert.ToBase64String(_rtTable.ToBytes());
            _profiles.SaveProfile(_profile);
            var h = ApplyActuationRequested;
            if (h != null) h(this, _profile);
        }
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace AulaSocdSwitcher
{
    public class LightingTab : UserControl
    {
        private static readonly string[] UsbEffectIds = new string[]
        {
            "RainbowWave", "SpectrumCycle", "Breathing", "DualWave", "Rain", "Starlight", "PulseCenter", "Static"
        };
        private static readonly string[] UsbEffectLabels = new string[]
        {
            "Onda Arco-íris", "Ciclo de Cores", "Respiração", "Onda Duas Cores", "Chuva / Matrix", "Estrelas", "Onda Radial", "Estático"
        };

        private readonly AppConfig _config;
        private readonly ProfileService _profiles;
        private readonly float _dpiScale;
        private readonly Stopwatch _previewClock = Stopwatch.StartNew();
        private readonly System.Windows.Forms.Timer _previewTimer;
        private readonly byte[] _previewFrame = new byte[512];

        private KeyboardProfile _profile;
        private LedLayerConfig _layers;
        private bool _currentSocdOn = true;
        private bool _syncing = false;
        private bool _busy = false;

        private Color _brushColor = Color.FromArgb(255, 0, 0);
        private int _brushBrightness = 100;
        private bool _replaceMode = false;

        // UI Controls
        private GruvboxSegment _segLedMode;
        private Label _lblProfileName;
        private CheckBox _chkShowIndicator;

        private KeyboardViewControl _kbView;

        // Painel Custom / UsbLive (1 UNICO slider de brilho!)
        private GruvboxCard _cardCustomControls;
        private GruvboxButton _btnBrushColor;
        private GruvboxSlider _sldBrightness;
        private Label _lblBrightnessVal;
        private GruvboxSegment _segPaintTool;
        private GruvboxButton _btnFillAll;

        // Extras apenas para UsbLive
        private Label _lblUsbFx;
        private ComboBox _cmbUsbFx;
        private Label _lblColor2;
        private GruvboxButton _btnColor2;
        private Label _lblUsbSpeed;
        private ComboBox _cmbUsbSpeed;

        // Painel Efeitos Nativos do Firmware (1..19, funciona no Dongle & USB)
        private GruvboxCard _cardNativeControls;
        private ComboBox _cmbNativeMode;
        private GruvboxButton _btnNativeColor;
        private CheckBox _chkNativeRandom;
        private ComboBox _cmbNativeBright;
        private ComboBox _cmbNativeSpeed;
        private ComboBox _cmbNativeDir;

        private Label _lblHint;
        private GruvboxButton _btnApply;

        public event EventHandler<KeyboardProfile> ApplyLightingRequested;

        private int S(int px) { return (int)Math.Round(px * _dpiScale); }

        public LightingTab(AppConfig config, ProfileService profiles, float dpiScale)
        {
            _config = config;
            _profiles = profiles;
            _dpiScale = dpiScale;

            BackColor = GruvboxTheme.Bg0;
            ForeColor = GruvboxTheme.Fg1;
            Font = new Font("Segoe UI", 9f);
            Dock = DockStyle.Fill;

            BuildUi();

            _previewTimer = new System.Windows.Forms.Timer { Interval = 33 };
            _previewTimer.Tick += (s, e) =>
            {
                if (_layers == null) return;
                if (_layers.IsUsbLiveAnimated() || (_layers.IsNativeFirmwareMode() && _layers.NativeMode >= 2))
                    RenderKeyboardPreview();
            };
            _previewTimer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _previewTimer != null)
            {
                _previewTimer.Stop();
                _previewTimer.Dispose();
            }
            base.Dispose(disposing);
        }

        private void BuildUi()
        {
            // ---- 1. Barra Superior ----
            _segLedMode = new GruvboxSegment
            {
                Items = new string[] { "Por Tecla (Dongle / USB)", "Efeitos do Teclado (1–19)", "Ao Vivo + Fixas (USB)" },
                Location = new Point(S(14), S(10)),
                Size = new Size(S(558), S(32)),
                SelectedIndex = 0
            };
            _segLedMode.SelectedIndexChanged += (s, e) =>
            {
                if (_syncing) return;
                if (_segLedMode.SelectedIndex == 0) SetModeType(LedLayerConfig.MODE_CUSTOM);
                else if (_segLedMode.SelectedIndex == 1) SetModeType(LedLayerConfig.MODE_NATIVE);
                else SetModeType(LedLayerConfig.MODE_USB_LIVE);
            };
            Controls.Add(_segLedMode);

            _lblProfileName = new Label
            {
                Text = "Padrão",
                Location = new Point(S(580), S(16)),
                Size = new Size(S(166), S(20)),
                ForeColor = GruvboxTheme.Yellow,
                Font = new Font("Segoe UI", 8.75f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleRight,
                AutoEllipsis = true
            };
            Controls.Add(_lblProfileName);

            // ---- 2. Teclado Visual ----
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
                Mode = KeyboardViewControl.ViewMode.LedPreview,
                BackColor = GruvboxTheme.Bg0Hard
            };
            _kbView.KeyLeftDown += OnKeyLeftDown;
            _kbView.KeyRightDown += OnKeyRightDown;
            _kbView.KeyDrag += OnKeyDrag;
            _kbView.KeyWheel += OnKeyWheel;
            _kbView.KeyHoverChanged += OnKeyHoverChanged;
            kbCard.Controls.Add(_kbView);
            Controls.Add(kbCard);

            // ---- 3A. Card Pintura + Brilho Unico (Custom / UsbLive) ----
            _cardCustomControls = new GruvboxCard
            {
                Title = "Cor e Brilho por Tecla (clique ou arraste nas teclas acima)",
                Location = new Point(S(14), S(302)),
                Size = new Size(S(732), S(206))
            };
            Controls.Add(_cardCustomControls);

            _cardCustomControls.Controls.Add(new Label
            {
                Text = "Cor:",
                Location = new Point(S(14), S(42)),
                AutoSize = true,
                ForeColor = GruvboxTheme.Fg3
            });

            _btnBrushColor = new GruvboxButton
            {
                Text = "Escolher...",
                FillColor = _brushColor,
                ForeColor = Color.White,
                Location = new Point(S(50), S(36)),
                Size = new Size(S(98), S(28)),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            _btnBrushColor.Click += (s, e) =>
            {
                using (var dlg = new ColorDialog { FullOpen = true, Color = _brushColor })
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK) SetBrush(dlg.Color, _brushBrightness);
                }
            };
            _cardCustomControls.Controls.Add(_btnBrushColor);

            Color[] presets = new Color[]
            {
                Color.FromArgb(255, 0, 0),
                Color.FromArgb(0, 100, 255),
                Color.FromArgb(0, 220, 70),
                Color.FromArgb(255, 255, 255),
                Color.FromArgb(168, 85, 247),
                Color.FromArgb(0, 200, 220),
                Color.FromArgb(250, 204, 21),
                Color.FromArgb(255, 110, 0)
            };
            int px = S(156);
            foreach (Color pc in presets)
            {
                Color captured = pc;
                var sw = new GruvboxButton
                {
                    Text = "",
                    FillColor = captured,
                    CornerRadius = 4,
                    Location = new Point(px, S(38)),
                    Size = new Size(S(24), S(24))
                };
                sw.Click += (s, e) => SetBrush(captured, _brushBrightness == 0 ? 100 : _brushBrightness);
                _cardCustomControls.Controls.Add(sw);
                px += S(27);
            }

            _cardCustomControls.Controls.Add(new Label
            {
                Text = "Brilho:",
                Location = new Point(S(382), S(42)),
                AutoSize = true,
                ForeColor = GruvboxTheme.Fg1,
                Font = new Font("Segoe UI", 8.75f, FontStyle.Bold)
            });

            _sldBrightness = new GruvboxSlider
            {
                Location = new Point(S(430), S(38)),
                Size = new Size(S(240), S(24)),
                Minimum = 0,
                Maximum = 100,
                Value = _brushBrightness,
                AccentColor = _brushColor
            };
            _sldBrightness.ValueChanged += (s, e) => { _brushBrightness = _sldBrightness.Value; UpdateBrushPreview(); };
            _cardCustomControls.Controls.Add(_sldBrightness);

            _lblBrightnessVal = new Label
            {
                Text = "100%",
                Location = new Point(S(674), S(41)),
                Size = new Size(S(44), S(18)),
                ForeColor = GruvboxTheme.Fg0,
                Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleRight
            };
            _cardCustomControls.Controls.Add(_lblBrightnessVal);

            // Linha 2: ferramenta de pintura e pintar tudo
            _segPaintTool = new GruvboxSegment
            {
                Items = new string[] { "Pintar tecla", "Trocar cor igual" },
                Location = new Point(S(14), S(82)),
                Size = new Size(S(236), S(28)),
                SelectedIndex = 0
            };
            _segPaintTool.SelectedIndexChanged += (s, e) => { _replaceMode = (_segPaintTool.SelectedIndex == 1); };
            _cardCustomControls.Controls.Add(_segPaintTool);

            _btnFillAll = new GruvboxButton
            {
                Text = "Pintar Tudo com Esta Cor",
                Location = new Point(S(260), S(82)),
                Size = new Size(S(172), S(28))
            };
            _btnFillAll.Click += (s, e) =>
            {
                if (_layers == null) return;
                _layers.Color1 = LedEffectsRenderer.ToHex(_brushColor);
                _layers.BgBrightness = _brushBrightness;
                _layers.PinnedKeys.Clear();
                RenderKeyboardPreview();
                _lblHint.Text = string.Format("Todas as teclas pintadas de {0} ({1}%).", _layers.Color1, _brushBrightness);
            };
            _cardCustomControls.Controls.Add(_btnFillAll);

            // Linha 3: Controles extras USB Live
            _lblUsbFx = new Label { Text = "Efeito Ao Vivo (USB):", Location = new Point(S(14), S(132)), AutoSize = true, ForeColor = GruvboxTheme.Aqua, Visible = false };
            _cardCustomControls.Controls.Add(_lblUsbFx);

            _cmbUsbFx = new ComboBox { Location = new Point(S(136), S(128)), Size = new Size(S(176), S(24)), DropDownStyle = ComboBoxStyle.DropDownList, Visible = false };
            GruvboxTheme.StyleCombo(_cmbUsbFx);
            _cmbUsbFx.Items.AddRange(UsbEffectLabels);
            _cmbUsbFx.SelectedIndexChanged += (s, e) =>
            {
                if (_syncing || _layers == null || _cmbUsbFx.SelectedIndex < 0) return;
                _layers.Effect = UsbEffectIds[_cmbUsbFx.SelectedIndex];
                RenderKeyboardPreview();
            };
            _cardCustomControls.Controls.Add(_cmbUsbFx);

            _lblColor2 = new Label { Text = "Cor 2:", Location = new Point(S(330), S(132)), AutoSize = true, ForeColor = GruvboxTheme.Fg3, Visible = false };
            _cardCustomControls.Controls.Add(_lblColor2);

            _btnColor2 = new GruvboxButton { Text = "", Location = new Point(S(374), S(128)), Size = new Size(S(38), S(26)), Visible = false };
            _btnColor2.Click += (s, e) =>
            {
                using (var dlg = new ColorDialog { FullOpen = true, Color = LedEffectsRenderer.ParseHex(_layers.Color2, Color.Blue) })
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        _layers.Color2 = LedEffectsRenderer.ToHex(dlg.Color);
                        _btnColor2.FillColor = dlg.Color;
                        _btnColor2.Invalidate();
                        RenderKeyboardPreview();
                    }
                }
            };
            _cardCustomControls.Controls.Add(_btnColor2);

            _lblUsbSpeed = new Label { Text = "Velocidade:", Location = new Point(S(430), S(132)), AutoSize = true, ForeColor = GruvboxTheme.Fg3, Visible = false };
            _cardCustomControls.Controls.Add(_lblUsbSpeed);

            _cmbUsbSpeed = new ComboBox { Location = new Point(S(508), S(128)), Size = new Size(S(64), S(24)), DropDownStyle = ComboBoxStyle.DropDownList, Visible = false };
            GruvboxTheme.StyleCombo(_cmbUsbSpeed);
            for (int i = 1; i <= 10; i++) _cmbUsbSpeed.Items.Add(i.ToString());
            _cmbUsbSpeed.SelectedIndexChanged += (s, e) =>
            {
                if (_syncing || _layers == null || _cmbUsbSpeed.SelectedIndex < 0) return;
                _layers.Speed = _cmbUsbSpeed.SelectedIndex + 1;
            };
            _cardCustomControls.Controls.Add(_cmbUsbSpeed);

            _cardCustomControls.Controls.Add(new Label
            {
                Text = "Dica: clique esquerdo pinta • roda do mouse (scroll) ajusta o brilho da tecla • clique direito apaga.",
                Location = new Point(S(14), S(176)),
                Size = new Size(S(704), S(18)),
                ForeColor = GruvboxTheme.Fg4,
                Font = new Font("Segoe UI", 8f)
            });

            // ---- 3B. Card Efeitos Nativos do Firmware (Dongle & USB) ----
            _cardNativeControls = new GruvboxCard
            {
                Title = "Efeitos Nativos do Hardware (funciona no Dongle 2.4GHz e Cabo USB)",
                Location = new Point(S(14), S(302)),
                Size = new Size(S(732), S(206)),
                Visible = false
            };
            Controls.Add(_cardNativeControls);

            _cardNativeControls.Controls.Add(new Label { Text = "Efeito:", Location = new Point(S(14), S(50)), AutoSize = true, ForeColor = GruvboxTheme.Fg3 });

            _cmbNativeMode = new ComboBox { Location = new Point(S(72), S(46)), Size = new Size(S(240), S(24)), DropDownStyle = ComboBoxStyle.DropDownList };
            GruvboxTheme.StyleCombo(_cmbNativeMode);
            _cmbNativeMode.Items.AddRange(NativeLedModeInfo.AllHfdModes);
            _cmbNativeMode.SelectedIndexChanged += (s, e) =>
            {
                if (_syncing || _layers == null || _cmbNativeMode.SelectedIndex < 0) return;
                _layers.NativeMode = NativeLedModeInfo.AllHfdModes[_cmbNativeMode.SelectedIndex].ModeId;
                RenderKeyboardPreview();
            };
            _cardNativeControls.Controls.Add(_cmbNativeMode);

            _cardNativeControls.Controls.Add(new Label { Text = "Cor:", Location = new Point(S(334), S(50)), AutoSize = true, ForeColor = GruvboxTheme.Fg3 });

            _btnNativeColor = new GruvboxButton { Text = "Cor...", Location = new Point(S(370), S(45)), Size = new Size(S(96), S(28)), Font = new Font("Segoe UI", 8.5f, FontStyle.Bold) };
            _btnNativeColor.Click += (s, e) =>
            {
                using (var dlg = new ColorDialog { FullOpen = true, Color = LedEffectsRenderer.ParseHex(_layers.Color1, Color.Cyan) })
                {
                    if (dlg.ShowDialog(this) == DialogResult.OK)
                    {
                        _layers.Color1 = LedEffectsRenderer.ToHex(dlg.Color);
                        _layers.NativeRandomColor = false;
                        _chkNativeRandom.Checked = false;
                        UpdateNativeColorButton();
                        RenderKeyboardPreview();
                    }
                }
            };
            _cardNativeControls.Controls.Add(_btnNativeColor);

            _chkNativeRandom = new CheckBox { Text = "Multicor (Arco-íris)", Location = new Point(S(486), S(49)), AutoSize = true };
            GruvboxTheme.StyleCheckBox(_chkNativeRandom);
            _chkNativeRandom.CheckedChanged += (s, e) =>
            {
                if (_syncing || _layers == null) return;
                _layers.NativeRandomColor = _chkNativeRandom.Checked;
                RenderKeyboardPreview();
            };
            _cardNativeControls.Controls.Add(_chkNativeRandom);

            _cardNativeControls.Controls.Add(new Label { Text = "Brilho:", Location = new Point(S(14), S(104)), AutoSize = true, ForeColor = GruvboxTheme.Fg3 });

            _cmbNativeBright = new ComboBox { Location = new Point(S(72), S(100)), Size = new Size(S(110), S(24)), DropDownStyle = ComboBoxStyle.DropDownList };
            GruvboxTheme.StyleCombo(_cmbNativeBright);
            for (int i = 0; i <= 5; i++) _cmbNativeBright.Items.Add((i * 20) + "%");
            _cmbNativeBright.SelectedIndexChanged += (s, e) =>
            {
                if (_syncing || _layers == null || _cmbNativeBright.SelectedIndex < 0) return;
                _layers.NativeBrightness = _cmbNativeBright.SelectedIndex;
                RenderKeyboardPreview();
            };
            _cardNativeControls.Controls.Add(_cmbNativeBright);

            _cardNativeControls.Controls.Add(new Label { Text = "Velocidade:", Location = new Point(S(210), S(104)), AutoSize = true, ForeColor = GruvboxTheme.Fg3 });

            _cmbNativeSpeed = new ComboBox { Location = new Point(S(290), S(100)), Size = new Size(S(110), S(24)), DropDownStyle = ComboBoxStyle.DropDownList };
            GruvboxTheme.StyleCombo(_cmbNativeSpeed);
            for (int i = 0; i <= 5; i++) _cmbNativeSpeed.Items.Add("Nível " + i);
            _cmbNativeSpeed.SelectedIndexChanged += (s, e) =>
            {
                if (_syncing || _layers == null || _cmbNativeSpeed.SelectedIndex < 0) return;
                _layers.NativeSpeed = _cmbNativeSpeed.SelectedIndex;
            };
            _cardNativeControls.Controls.Add(_cmbNativeSpeed);

            _cardNativeControls.Controls.Add(new Label { Text = "Direção:", Location = new Point(S(426), S(104)), AutoSize = true, ForeColor = GruvboxTheme.Fg3 });

            _cmbNativeDir = new ComboBox { Location = new Point(S(486), S(100)), Size = new Size(S(140), S(24)), DropDownStyle = ComboBoxStyle.DropDownList };
            GruvboxTheme.StyleCombo(_cmbNativeDir);
            _cmbNativeDir.Items.AddRange(new object[] { "Esquerda → Dir.", "Direita → Esq." });
            _cmbNativeDir.SelectedIndexChanged += (s, e) =>
            {
                if (_syncing || _layers == null || _cmbNativeDir.SelectedIndex < 0) return;
                _layers.NativeDirection = _cmbNativeDir.SelectedIndex == 1 ? 1 : 0;
            };
            _cardNativeControls.Controls.Add(_cmbNativeDir);

            // ---- 4. Rodape ----
            _lblHint = new Label
            {
                Text = "Passe o mouse nas teclas para inspecionar cor e brilho individual.",
                Location = new Point(S(14), S(524)),
                Size = new Size(S(382), S(22)),
                ForeColor = GruvboxTheme.Fg4,
                Font = new Font("Segoe UI", 8.25f),
                TextAlign = ContentAlignment.MiddleLeft
            };
            Controls.Add(_lblHint);

            _chkShowIndicator = new CheckBox
            {
                Text = "Mostrar indicador SOCD",
                Location = new Point(S(402), S(525)),
                AutoSize = true,
                Checked = true
            };
            GruvboxTheme.StyleCheckBox(_chkShowIndicator);
            _chkShowIndicator.CheckedChanged += (s, e) => RenderKeyboardPreview();
            Controls.Add(_chkShowIndicator);

            _btnApply = new GruvboxButton
            {
                Text = "Salvar e Aplicar LEDs",
                IsPrimary = true,
                Location = new Point(S(566), S(518)),
                Size = new Size(S(180), S(34))
            };
            _btnApply.Click += (s, e) => TriggerApply();
            Controls.Add(_btnApply);

            UpdateBrushPreview();
        }

        public void LoadProfile(KeyboardProfile profile, bool socdOn)
        {
            _profile = profile;
            _currentSocdOn = socdOn;
            if (_profile == null) return;
            _profile.Normalize();
            _layers = _profile.LedLayers;
            _layers.Brightness = 5;

            _syncing = true;
            try
            {
                _lblProfileName.Text = _profile.Name;
                string modeType = _layers.GetEffectiveModeType();
                if (modeType == LedLayerConfig.MODE_NATIVE) _segLedMode.SelectedIndex = 1;
                else if (modeType == LedLayerConfig.MODE_USB_LIVE) _segLedMode.SelectedIndex = 2;
                else _segLedMode.SelectedIndex = 0;

                int fxIdx = Array.IndexOf(UsbEffectIds, _layers.Effect ?? "RainbowWave");
                _cmbUsbFx.SelectedIndex = fxIdx >= 0 ? fxIdx : 0;

                _btnColor2.FillColor = LedEffectsRenderer.ParseHex(_layers.Color2, Color.FromArgb(0, 100, 255));
                _btnColor2.Invalidate();
                _cmbUsbSpeed.SelectedIndex = Math.Max(0, Math.Min(9, _layers.Speed - 1));

                int natIdx = 0;
                for (int i = 0; i < NativeLedModeInfo.AllHfdModes.Length; i++)
                {
                    if (NativeLedModeInfo.AllHfdModes[i].ModeId == _layers.NativeMode) { natIdx = i; break; }
                }
                _cmbNativeMode.SelectedIndex = natIdx;
                _chkNativeRandom.Checked = _layers.NativeRandomColor;
                _cmbNativeBright.SelectedIndex = Math.Max(0, Math.Min(5, _layers.NativeBrightness));
                _cmbNativeSpeed.SelectedIndex = Math.Max(0, Math.Min(5, _layers.NativeSpeed));
                _cmbNativeDir.SelectedIndex = _layers.NativeDirection == 1 ? 1 : 0;
                UpdateNativeColorButton();

                UpdateModePanels();
            }
            finally
            {
                _syncing = false;
            }
            RenderKeyboardPreview();
        }

        public void SetSocdState(bool socdOn)
        {
            _currentSocdOn = socdOn;
            RenderKeyboardPreview();
        }

        public bool ForwardMouseWheel(Point screenPt, int delta)
        {
            return _kbView.HandleScreenMouseWheel(screenPt, delta);
        }

        public void SetApplyingBusy(bool busy)
        {
            _busy = busy;
            _btnApply.Enabled = !busy;
            _btnApply.Text = busy ? "Aplicando..." : "Salvar e Aplicar LEDs";
        }

        private void SetModeType(string modeType)
        {
            if (_layers == null) return;
            _layers.ModeType = modeType;
            if (modeType == LedLayerConfig.MODE_USB_LIVE && (string.IsNullOrEmpty(_layers.Effect) || _layers.Effect == "Static"))
            {
                _layers.Effect = "RainbowWave";
                _syncing = true;
                _cmbUsbFx.SelectedIndex = 0;
                _syncing = false;
            }
            else if (modeType == LedLayerConfig.MODE_CUSTOM)
            {
                _layers.Effect = "Static";
            }
            UpdateModePanels();
            RenderKeyboardPreview();
        }

        private void UpdateModePanels()
        {
            if (_layers == null) return;
            string modeType = _layers.GetEffectiveModeType();
            bool isNative = modeType == LedLayerConfig.MODE_NATIVE;
            bool isUsbLive = modeType == LedLayerConfig.MODE_USB_LIVE;

            _cardCustomControls.Visible = !isNative;
            _cardNativeControls.Visible = isNative;

            _lblUsbFx.Visible = isUsbLive;
            _cmbUsbFx.Visible = isUsbLive;
            _lblColor2.Visible = isUsbLive;
            _btnColor2.Visible = isUsbLive;
            _lblUsbSpeed.Visible = isUsbLive;
            _cmbUsbSpeed.Visible = isUsbLive;
        }

        private void SetBrush(Color c, int brightnessPercent)
        {
            _brushColor = c;
            _brushBrightness = Math.Max(0, Math.Min(100, brightnessPercent));
            if (_sldBrightness.Value != _brushBrightness) _sldBrightness.Value = _brushBrightness;
            UpdateBrushPreview();
        }

        private void UpdateBrushPreview()
        {
            Color eff = LedEffectsRenderer.ScaleByPercent(_brushColor, _brushBrightness);
            _btnBrushColor.FillColor = eff;
            _btnBrushColor.ForeColor = GruvboxTheme.GetContrastTextColor(eff);
            _btnBrushColor.Invalidate();

            _sldBrightness.AccentColor = _brushColor;
            _sldBrightness.Invalidate();
            _lblBrightnessVal.Text = _brushBrightness + "%";
        }

        private void UpdateNativeColorButton()
        {
            Color c = LedEffectsRenderer.ParseHex(_layers.Color1, Color.Cyan);
            _btnNativeColor.FillColor = c;
            _btnNativeColor.ForeColor = GruvboxTheme.GetContrastTextColor(c);
            _btnNativeColor.Invalidate();
        }

        private void RenderKeyboardPreview()
        {
            if (_layers == null) return;
            _layers.Brightness = 5;
            bool showInd = _chkShowIndicator.Checked && !_layers.IsNativeFirmwareMode();
            SocdIndicatorConfig indCfg = showInd ? _config.SocdIndicator : null;
            bool? socdArg = showInd ? (bool?)_currentSocdOn : null;

            LedEffectsRenderer.RenderFrame(_layers, _previewClock.Elapsed.TotalSeconds, _previewFrame, applyGlobalBrightness: true, indicator: indCfg, socdState: socdArg);

            var pctMap = new Dictionary<int, int>();
            int bgBr = _layers.GetBgBrightness();
            if (!_layers.IsNativeFirmwareMode())
            {
                if (!_layers.IsUsbLiveAnimated() && bgBr < 100)
                {
                    foreach (var k in KeyboardLayout.Mini60HeMax.Keys) pctMap[k.Slot] = bgBr;
                }
                foreach (var pk in _layers.PinnedKeys)
                    pctMap[pk.Slot] = pk.GetBrightness();
            }

            var indSlots = new HashSet<int>();
            if (showInd && _config.SocdIndicator != null && _config.SocdIndicator.Enabled && _config.SocdIndicator.IndicatorSlots != null)
            {
                int indBr = _currentSocdOn ? _config.SocdIndicator.BrightnessWhenOn : _config.SocdIndicator.BrightnessWhenOff;
                foreach (int s in _config.SocdIndicator.IndicatorSlots)
                {
                    indSlots.Add(s);
                    pctMap[s] = indBr;
                }
            }

            _kbView.SetLedFrame(_previewFrame, pctMap, indSlots, !_layers.IsNativeFirmwareMode());
        }

        private PinnedKeyColor FindPinned(int slot)
        {
            foreach (var pk in _layers.PinnedKeys)
                if (pk.Slot == slot) return pk;
            return null;
        }

        private void PinKey(int slot, Color c, int brightnessPercent)
        {
            string hex = LedEffectsRenderer.ToHex(c);
            int br = Math.Max(0, Math.Min(100, brightnessPercent));
            var existing = FindPinned(slot);
            if (existing != null)
            {
                existing.Hex = hex;
                existing.Brightness = br;
            }
            else
            {
                _layers.PinnedKeys.Add(new PinnedKeyColor { Slot = slot, Hex = hex, Brightness = br });
            }
        }

        private void UnpinKey(int slot)
        {
            var existing = FindPinned(slot);
            if (existing != null) _layers.PinnedKeys.Remove(existing);
        }

        private int ReplaceMatchingKeys(Color fromColor, int fromBrightness, Color toColor, int toBrightness)
        {
            string toHex = LedEffectsRenderer.ToHex(toColor);
            int toBr = Math.Max(0, Math.Min(100, toBrightness));
            int count = 0;

            foreach (var pk in _layers.PinnedKeys)
            {
                Color cur = LedEffectsRenderer.ParseHex(pk.Hex, Color.Black);
                int curBr = pk.GetBrightness();
                bool colorMatch = Math.Abs(cur.R - fromColor.R) <= 15 && Math.Abs(cur.G - fromColor.G) <= 15 && Math.Abs(cur.B - fromColor.B) <= 15;
                bool brightMatch = Math.Abs(curBr - fromBrightness) <= 15;
                if (colorMatch && brightMatch)
                {
                    pk.Hex = toHex;
                    pk.Brightness = toBr;
                    count++;
                }
            }

            Color bg = LedEffectsRenderer.ParseHex(_layers.Color1, Color.Black);
            int bgBr = _layers.GetBgBrightness();
            if (Math.Abs(bg.R - fromColor.R) <= 15 && Math.Abs(bg.G - fromColor.G) <= 15 && Math.Abs(bg.B - fromColor.B) <= 15
                && Math.Abs(bgBr - fromBrightness) <= 15)
            {
                _layers.Color1 = toHex;
                _layers.BgBrightness = toBr;
                if (count == 0) count = KeyboardLayout.Mini60HeMax.Keys.Length - _layers.PinnedKeys.Count;
            }
            return count;
        }

        private void OnKeyLeftDown(object sender, KeySlotMouseEventArgs e)
        {
            if (_layers == null || _layers.IsNativeFirmwareMode()) return;
            bool useReplace = _replaceMode || ((e.Modifiers & Keys.Shift) == Keys.Shift);
            if (useReplace)
            {
                var pk = FindPinned(e.Key.Slot);
                Color fromCol = pk != null ? LedEffectsRenderer.ParseHex(pk.Hex, Color.White) : LedEffectsRenderer.ParseHex(_layers.Color1, Color.White);
                int fromBr = pk != null ? pk.GetBrightness() : _layers.GetBgBrightness();
                int n = ReplaceMatchingKeys(fromCol, fromBr, _brushColor, _brushBrightness);
                _lblHint.Text = string.Format("Trocadas {0} tecla(s) para {1} ({2}%).", n, LedEffectsRenderer.ToHex(_brushColor), _brushBrightness);
            }
            else
            {
                PinKey(e.Key.Slot, _brushColor, _brushBrightness);
                ShowKeyHint(e.Key);
            }
            RenderKeyboardPreview();
        }

        private void OnKeyRightDown(object sender, KeySlotMouseEventArgs e)
        {
            if (_layers == null || _layers.IsNativeFirmwareMode()) return;
            if (_layers.IsUsbLiveAnimated())
            {
                UnpinKey(e.Key.Slot);
                _lblHint.Text = "Tecla " + e.Key.Label + " voltou para o efeito ao vivo.";
            }
            else
            {
                PinKey(e.Key.Slot, Color.Black, 0);
                _lblHint.Text = "Tecla " + e.Key.Label + " apagada (0%).";
            }
            RenderKeyboardPreview();
        }

        private void OnKeyDrag(object sender, KeySlotMouseEventArgs e)
        {
            if (_layers == null || _layers.IsNativeFirmwareMode()) return;
            if ((e.Button & MouseButtons.Right) == MouseButtons.Right)
            {
                if (_layers.IsUsbLiveAnimated()) UnpinKey(e.Key.Slot);
                else PinKey(e.Key.Slot, Color.Black, 0);
            }
            else if (!_replaceMode)
            {
                PinKey(e.Key.Slot, _brushColor, _brushBrightness);
                ShowKeyHint(e.Key);
            }
            RenderKeyboardPreview();
        }

        private void OnKeyWheel(object sender, KeySlotWheelEventArgs e)
        {
            if (_layers == null || _layers.IsNativeFirmwareMode()) return;
            int delta = e.Delta > 0 ? 10 : -10;
            var pk = FindPinned(e.Key.Slot);
            if (pk != null)
            {
                pk.Brightness = Math.Max(0, Math.Min(100, pk.GetBrightness() + delta));
            }
            else
            {
                Color bgCol = LedEffectsRenderer.ParseHex(_layers.Color1, Color.White);
                int nextBr = Math.Max(0, Math.Min(100, _layers.GetBgBrightness() + delta));
                PinKey(e.Key.Slot, bgCol, nextBr);
            }
            ShowKeyHint(e.Key);
            RenderKeyboardPreview();
        }

        private void OnKeyHoverChanged(object sender, KeyCoord k)
        {
            if (k == null || _layers == null) return;
            if (_layers.IsNativeFirmwareMode())
            {
                _lblHint.Text = "Modo nativo selecionado — clique em Salvar e Aplicar LEDs.";
                return;
            }
            ShowKeyHint(k);
        }

        private void ShowKeyHint(KeyCoord k)
        {
            if (_config.SocdIndicator != null && _config.SocdIndicator.Enabled && _config.SocdIndicator.IndicatorSlots != null
                && _config.SocdIndicator.IndicatorSlots.Contains(k.Slot))
            {
                _lblHint.Text = string.Format("Tecla {0}  —  Indicador SOCD (cor controlada na aba Geral)", k.Label);
                return;
            }

            var pk = FindPinned(k.Slot);
            if (pk != null)
                _lblHint.Text = string.Format("Tecla {0}  —  Cor {1}  |  Brilho: {2}%", k.Label, pk.Hex, pk.GetBrightness());
            else if (_layers.IsUsbLiveAnimated())
                _lblHint.Text = string.Format("Tecla {0}  —  Efeito ao vivo USB (clique p/ fixar cor)", k.Label);
            else
                _lblHint.Text = string.Format("Tecla {0}  —  Fundo {1}  |  Brilho: {2}%", k.Label, _layers.Color1, _layers.GetBgBrightness());
        }

        private void TriggerApply()
        {
            if (_busy || _profile == null) return;
            _profiles.SaveProfile(_profile);
            var h = ApplyLightingRequested;
            if (h != null) h(this, _profile);
        }
    }
}

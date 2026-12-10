using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace AulaSocdSwitcher
{
    public class KeysApplyEventArgs : EventArgs
    {
        public KeyboardProfile Profile { get; private set; }
        public bool MainChanged { get; private set; }
        public bool FnChanged { get; private set; }

        public KeysApplyEventArgs(KeyboardProfile profile, bool mainChanged, bool fnChanged)
        {
            Profile = profile;
            MainChanged = mainChanged;
            FnChanged = fnChanged;
        }
    }

    public class KeysSocdTab : UserControl
    {
        private readonly AppConfig _config;
        private readonly ProfileService _profiles;
        private readonly float _dpiScale;

        private KeyboardProfile _profile;
        private KeyMatrixTable _mainTable;
        private KeyMatrixTable _fnTable;

        private int _selectedSlot = 49; // A
        private readonly HashSet<int> _highlightedSlots = new HashSet<int>();
        private int _socdSlot1 = 49; // A
        private int _socdSlot2 = 51; // D
        private int _nextSocdClickTarget = 1; // 1 ou 2

        private bool _syncing = false;
        private bool _mainDirty = false;
        private bool _fnDirty = false;
        private bool _busy = false;

        // Top Bar
        private GruvboxSegment _segMode;   // 0 = Remapear Teclas | 1 = Pares SOCD
        private GruvboxSegment _segLayer;  // 0 = Principal | 1 = Camada FN
        private Label _lblProfile;
        private GruvboxButton _btnReadKb;

        private KeyboardViewControl _kbView;

        // Painel A: Remapear Teclas
        private GruvboxCard _cardRemap;
        private Label _lblSelectedKey;
        private GruvboxButton _btnRestoreDefault;
        private GruvboxButton _btnDisableKey;
        private GruvboxSegment _segCategory;
        private FlowLayoutPanel _flowChips;
        private Panel _pnlAllKeys;
        private ComboBox _cmbAllKeys;
        private GruvboxButton _btnAssignAllKey;

        // Painel B: Pares SOCD
        private GruvboxCard _cardSocd;
        private GruvboxButton _btnTarget1;
        private GruvboxButton _btnTarget2;
        private ComboBox _cmbSocdKey1;
        private ComboBox _cmbSocdKey2;
        private ComboBox _cmbSocdMode;
        private GruvboxButton _btnAddSocd;
        private FlowLayoutPanel _flowSocdPairs;

        // Rodape
        private Label _lblHint;
        private GruvboxButton _btnSaveSend;

        public event EventHandler ReadKeysFromKeyboardRequested;
        public event EventHandler<KeysApplyEventArgs> ApplyKeysRequested;

        private int S(int px) { return (int)Math.Round(px * _dpiScale); }

        public KeysSocdTab(AppConfig config, ProfileService profiles, float dpiScale)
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
            get
            {
                return _profile == null
                    || string.IsNullOrEmpty(_profile.KeyMatrixB64)
                    || string.IsNullOrEmpty(_profile.FnMatrixB64);
            }
        }

        private bool IsSocdModeActive
        {
            get { return _segMode != null && _segMode.SelectedIndex == 1; }
        }

        private bool IsFnLayerActive
        {
            get { return !IsSocdModeActive && _segLayer != null && _segLayer.SelectedIndex == 1; }
        }

        private KeyMatrixTable ActiveTable
        {
            get { return IsFnLayerActive ? _fnTable : _mainTable; }
        }

        private void BuildUi()
        {
            // ---- 1. Barra Superior ----
            _segMode = new GruvboxSegment
            {
                Items = new string[] { "Remapear Teclas", "Pares SOCD (Snap Tap)" },
                Location = new Point(S(14), S(10)),
                Size = new Size(S(292), S(32)),
                SelectedIndex = 0
            };
            _segMode.SelectedIndexChanged += (s, e) => OnModeChanged();
            Controls.Add(_segMode);

            _segLayer = new GruvboxSegment
            {
                Items = new string[] { "Principal (0x22)", "Camada FN (0x26)" },
                Location = new Point(S(316), S(10)),
                Size = new Size(S(212), S(32)),
                SelectedIndex = 0
            };
            _segLayer.SelectedIndexChanged += (s, e) => { if (!_syncing) OnLayerSwitched(); };
            Controls.Add(_segLayer);

            _lblProfile = new Label
            {
                Text = "Padrão",
                Location = new Point(S(532), S(16)),
                Size = new Size(S(88), S(20)),
                ForeColor = GruvboxTheme.Fg3,
                Font = new Font("Segoe UI", 8.25f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleRight,
                AutoEllipsis = true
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
                var h = ReadKeysFromKeyboardRequested;
                if (h != null) h(this, EventArgs.Empty);
            };
            Controls.Add(_btnReadKb);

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
                Mode = KeyboardViewControl.ViewMode.KeyMap,
                BackColor = GruvboxTheme.Bg0Hard
            };
            _kbView.KeyLeftDown += OnKeyClicked;
            kbCard.Controls.Add(_kbView);
            Controls.Add(kbCard);

            // ---- 3A. Card Contexto: Remapear Teclas ----
            _cardRemap = new GruvboxCard
            {
                Location = new Point(S(14), S(302)),
                Size = new Size(S(732), S(210))
            };
            Controls.Add(_cardRemap);

            _lblSelectedKey = new Label
            {
                Text = "Tecla: A  →  Padrão de fábrica",
                Location = new Point(S(14), S(12)),
                Size = new Size(S(444), S(22)),
                ForeColor = GruvboxTheme.Fg0,
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                AutoEllipsis = true
            };
            _cardRemap.Controls.Add(_lblSelectedKey);

            _btnRestoreDefault = new GruvboxButton
            {
                Text = "Restaurar Padrão",
                Location = new Point(S(468), S(9)),
                Size = new Size(S(122), S(28))
            };
            _btnRestoreDefault.Click += (s, e) => AssignDefaultToSelected();
            _cardRemap.Controls.Add(_btnRestoreDefault);

            _btnDisableKey = new GruvboxButton
            {
                Text = "Desativar Tecla",
                Location = new Point(S(598), S(9)),
                Size = new Size(S(120), S(28))
            };
            _btnDisableKey.Click += (s, e) => AssignDisabledToSelected();
            _cardRemap.Controls.Add(_btnDisableKey);

            _segCategory = new GruvboxSegment
            {
                Items = new string[]
                {
                    "Setas & Navegação",
                    "F1 – F12 & Especiais",
                    "Mídia & Volume",
                    "Mouse",
                    "Todas as Teclas (HID)"
                },
                Location = new Point(S(14), S(44)),
                Size = new Size(S(704), S(28)),
                SelectedIndex = 0
            };
            _segCategory.SelectedIndexChanged += (s, e) => PopulateCategoryArea();
            _cardRemap.Controls.Add(_segCategory);

            _flowChips = new FlowLayoutPanel
            {
                Location = new Point(S(14), S(80)),
                Size = new Size(S(704), S(96)),
                BackColor = GruvboxTheme.Bg0Hard,
                Padding = new Padding(S(6)),
                AutoScroll = true
            };
            _cardRemap.Controls.Add(_flowChips);

            _pnlAllKeys = new Panel
            {
                Location = new Point(S(14), S(80)),
                Size = new Size(S(704), S(96)),
                BackColor = GruvboxTheme.Bg0Hard,
                Visible = false
            };
            _cardRemap.Controls.Add(_pnlAllKeys);

            _pnlAllKeys.Controls.Add(new Label
            {
                Text = "Escolha qualquer tecla USB HID para atribuir à tecla selecionada:",
                Location = new Point(S(14), S(14)),
                Size = new Size(S(460), S(20)),
                ForeColor = GruvboxTheme.Fg3
            });

            _cmbAllKeys = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(S(14), S(42)),
                Size = new Size(S(280), S(24))
            };
            GruvboxTheme.StyleCombo(_cmbAllKeys);
            for (int i = 0; i < HidKeyCatalog.KeyboardKeys.Length; i++)
                _cmbAllKeys.Items.Add(HidKeyCatalog.KeyboardKeys[i]);
            if (_cmbAllKeys.Items.Count > 0) _cmbAllKeys.SelectedIndex = 0;
            _pnlAllKeys.Controls.Add(_cmbAllKeys);

            _btnAssignAllKey = new GruvboxButton
            {
                Text = "Atribuir Tecla",
                IsPrimary = true,
                Location = new Point(S(306), S(39)),
                Size = new Size(S(136), S(30))
            };
            _btnAssignAllKey.Click += (s, e) =>
            {
                var opt = _cmbAllKeys.SelectedItem as HidKeyOption;
                if (opt != null) AssignKeyboardToSelected((byte)opt.Code);
            };
            _pnlAllKeys.Controls.Add(_btnAssignAllKey);

            var lblRemapTip = new Label
            {
                Text = "Clique em qualquer tecla no teclado acima e depois escolha em 1 clique acima.",
                Location = new Point(S(14), S(182)),
                Size = new Size(S(704), S(18)),
                ForeColor = GruvboxTheme.Fg4,
                Font = new Font("Segoe UI", 8f)
            };
            _cardRemap.Controls.Add(lblRemapTip);

            // ---- 3B. Card Contexto: Pares SOCD (Snap Tap) ----
            _cardSocd = new GruvboxCard
            {
                Location = new Point(S(14), S(302)),
                Size = new Size(S(732), S(210)),
                Visible = false
            };
            _cardSocd.Paint += (s, e) =>
            {
                using (var p = new Pen(GruvboxTheme.Bg2))
                    e.Graphics.DrawLine(p, S(360), S(14), S(360), _cardSocd.Height - S(14));
            };
            Controls.Add(_cardSocd);

            _cardSocd.Controls.Add(new Label
            {
                Text = "Criar Novo Par SOCD (Snap Tap)",
                Location = new Point(S(14), S(10)),
                Size = new Size(S(336), S(20)),
                ForeColor = GruvboxTheme.Yellow,
                Font = new Font("Segoe UI", 9.25f, FontStyle.Bold)
            });

            _cardSocd.Controls.Add(new Label
            {
                Text = "Clique nas 2 teclas no teclado acima (ou escolha abaixo):",
                Location = new Point(S(14), S(32)),
                Size = new Size(S(336), S(18)),
                ForeColor = GruvboxTheme.Fg4,
                Font = new Font("Segoe UI", 8f)
            });

            _btnTarget1 = new GruvboxButton
            {
                Text = "1ª: Clique ou escolha",
                Location = new Point(S(14), S(54)),
                Size = new Size(S(150), S(28)),
                FillColor = GruvboxTheme.Bg1,
                BorderColor = GruvboxTheme.Orange,
                Font = new Font("Segoe UI", 8.25f, FontStyle.Bold)
            };
            _btnTarget1.Click += (s, e) => { _nextSocdClickTarget = 1; UpdateSocdTargetButtons(); };
            _cardSocd.Controls.Add(_btnTarget1);

            _cardSocd.Controls.Add(new Label
            {
                Text = "↔",
                Location = new Point(S(168), S(56)),
                Size = new Size(S(26), S(24)),
                ForeColor = GruvboxTheme.Yellow,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleCenter
            });

            _btnTarget2 = new GruvboxButton
            {
                Text = "2ª: Clique ou escolha",
                Location = new Point(S(198), S(54)),
                Size = new Size(S(150), S(28)),
                FillColor = GruvboxTheme.Bg1,
                BorderColor = GruvboxTheme.Bg2,
                Font = new Font("Segoe UI", 8.25f, FontStyle.Bold)
            };
            _btnTarget2.Click += (s, e) => { _nextSocdClickTarget = 2; UpdateSocdTargetButtons(); };
            _cardSocd.Controls.Add(_btnTarget2);

            _cmbSocdKey1 = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(S(14), S(88)),
                Size = new Size(S(150), S(24))
            };
            GruvboxTheme.StyleCombo(_cmbSocdKey1);
            _cmbSocdKey1.SelectedIndexChanged += (s, e) =>
            {
                if (_syncing) return;
                var item = _cmbSocdKey1.SelectedItem as SocdKeyItem;
                if (item != null) { _socdSlot1 = item.Coord.Slot; UpdateSocdTargetButtons(); RefreshKeyboardOverlay(); }
            };
            _cardSocd.Controls.Add(_cmbSocdKey1);

            _cmbSocdKey2 = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(S(198), S(88)),
                Size = new Size(S(150), S(24))
            };
            GruvboxTheme.StyleCombo(_cmbSocdKey2);
            _cmbSocdKey2.SelectedIndexChanged += (s, e) =>
            {
                if (_syncing) return;
                var item = _cmbSocdKey2.SelectedItem as SocdKeyItem;
                if (item != null) { _socdSlot2 = item.Coord.Slot; UpdateSocdTargetButtons(); RefreshKeyboardOverlay(); }
            };
            _cardSocd.Controls.Add(_cmbSocdKey2);

            foreach (var k in KeyboardLayout.Mini60HeMax.Keys)
            {
                if (k.DefaultHidUsage == 0) continue;
                _cmbSocdKey1.Items.Add(new SocdKeyItem(k));
                _cmbSocdKey2.Items.Add(new SocdKeyItem(k));
            }

            _cardSocd.Controls.Add(new Label
            {
                Text = "Prioridade:",
                Location = new Point(S(14), S(124)),
                Size = new Size(S(68), S(20)),
                ForeColor = GruvboxTheme.Fg3
            });

            _cmbSocdMode = new ComboBox
            {
                DropDownStyle = ComboBoxStyle.DropDownList,
                Location = new Point(S(84), S(121)),
                Size = new Size(S(264), S(24))
            };
            GruvboxTheme.StyleCombo(_cmbSocdMode);
            for (int i = 0; i < SocdModeInfo.AllModes.Length; i++)
                _cmbSocdMode.Items.Add(SocdModeInfo.AllModes[i]);
            _cmbSocdMode.SelectedIndex = 0;
            _cardSocd.Controls.Add(_cmbSocdMode);

            _btnAddSocd = new GruvboxButton
            {
                Text = "+ Adicionar Par SOCD",
                IsPrimary = true,
                Location = new Point(S(14), S(160)),
                Size = new Size(S(334), S(34))
            };
            _btnAddSocd.Click += (s, e) => AddSocdPairFromSelection();
            _cardSocd.Controls.Add(_btnAddSocd);

            // Direita: Pares Ativos
            _cardSocd.Controls.Add(new Label
            {
                Text = "Pares Ativos (Automação liga/desliga todos)",
                Location = new Point(S(374), S(10)),
                Size = new Size(S(344), S(20)),
                ForeColor = GruvboxTheme.Yellow,
                Font = new Font("Segoe UI", 9.25f, FontStyle.Bold)
            });

            _flowSocdPairs = new FlowLayoutPanel
            {
                Location = new Point(S(374), S(36)),
                Size = new Size(S(344), S(158)),
                BackColor = GruvboxTheme.Bg0Hard,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                Padding = new Padding(S(6))
            };
            _cardSocd.Controls.Add(_flowSocdPairs);

            // ---- 4. Rodape ----
            _lblHint = new Label
            {
                Text = "Selecione uma tecla acima para ver ou editar sua função.",
                Location = new Point(S(14), S(524)),
                Size = new Size(S(500), S(22)),
                ForeColor = GruvboxTheme.Fg4,
                Font = new Font("Segoe UI", 8.25f),
                TextAlign = ContentAlignment.MiddleLeft
            };
            Controls.Add(_lblHint);

            _btnSaveSend = new GruvboxButton
            {
                Text = "Salvar e Enviar ao Teclado",
                IsPrimary = true,
                Location = new Point(S(526), S(518)),
                Size = new Size(S(220), S(34))
            };
            _btnSaveSend.Click += (s, e) => SaveAndSend();
            Controls.Add(_btnSaveSend);

            PopulateCategoryArea();
            SyncSocdCombosFromSlots();
            UpdateSocdTargetButtons();
        }

        public void LoadProfile(KeyboardProfile profile)
        {
            _profile = profile;
            _mainDirty = false;
            _fnDirty = false;
            _lblProfile.Text = _profile != null ? _profile.Name : "-";

            byte[] rawMain = null;
            if (_profile != null && !string.IsNullOrEmpty(_profile.KeyMatrixB64))
            {
                try { rawMain = Convert.FromBase64String(_profile.KeyMatrixB64); }
                catch { rawMain = null; }
            }
            _mainTable = rawMain != null ? KeyMatrixTable.FromBytes(rawMain) : KeyMatrixTable.FromBytes(null);
            if (_profile != null && _profile.SocdSlots != null)
            {
                foreach (var s in _profile.SocdSlots)
                {
                    if (s.Slot >= 0 && s.Slot < 128)
                    {
                        int off = s.Slot * 4;
                        if (_mainTable.Raw512[off] == 0)
                        {
                            _mainTable.Raw512[off] = 0x0B;
                            _mainTable.Raw512[off + 1] = (byte)s.Mode;
                            _mainTable.Raw512[off + 2] = (byte)s.Key1;
                            _mainTable.Raw512[off + 3] = (byte)s.Key2;
                        }
                    }
                }
            }

            byte[] rawFn = null;
            if (_profile != null && !string.IsNullOrEmpty(_profile.FnMatrixB64))
            {
                try { rawFn = Convert.FromBase64String(_profile.FnMatrixB64); }
                catch { rawFn = null; }
            }
            _fnTable = rawFn != null ? KeyMatrixTable.FromBytes(rawFn) : null;

            bool adUsed = _mainTable.GetSlot(49).IsSocd || _mainTable.GetSlot(51).IsSocd;
            _socdSlot1 = adUsed ? 34 : 49;
            _socdSlot2 = adUsed ? 50 : 51;
            _nextSocdClickTarget = 1;
            SyncSocdCombosFromSlots();
            UpdateSocdTargetButtons();

            RebuildHighlightedSlots();
            RefreshSocdPairsList();
            RefreshKeyboardOverlay();
            SyncSelectedKeyLabel();
            UpdateActionButtons();
        }

        public void SetLiveMatricesFromHardware(byte[] key512, byte[] fn512)
        {
            if (_profile == null) return;
            if (key512 != null && key512.Length >= 512)
            {
                _mainTable = KeyMatrixTable.FromBytes(key512);
                _profile.KeyMatrixB64 = Convert.ToBase64String(_mainTable.ToBytes());
                var socd = _mainTable.ExtractSocdSlots();
                _profile.SocdSlots = socd;
                if (socd.Count > 0)
                {
                    _config.AutoDetectedSocdSlots = socd;
                    try { _config.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.json")); } catch { }
                }
            }
            if (fn512 != null && fn512.Length >= 512)
            {
                _fnTable = KeyMatrixTable.FromBytes(fn512);
                _profile.FnMatrixB64 = Convert.ToBase64String(_fnTable.ToBytes());
            }

            _profiles.SaveProfile(_profile);
            _mainDirty = false;
            _fnDirty = false;
            RebuildHighlightedSlots();
            RefreshSocdPairsList();
            RefreshKeyboardOverlay();
            SyncSelectedKeyLabel();
            UpdateActionButtons();
        }

        public void SetBusy(bool busy)
        {
            _busy = busy;
            UpdateActionButtons();
        }

        private void OnModeChanged()
        {
            bool socdMode = IsSocdModeActive;
            _cardRemap.Visible = !socdMode;
            _cardSocd.Visible = socdMode;
            _segLayer.Visible = !socdMode;

            RebuildHighlightedSlots();
            RefreshKeyboardOverlay();
            SyncSelectedKeyLabel();
            UpdateActionButtons();
        }

        private void OnLayerSwitched()
        {
            RebuildHighlightedSlots();
            RefreshKeyboardOverlay();
            SyncSelectedKeyLabel();
            UpdateActionButtons();
        }

        private void OnKeyClicked(object sender, KeySlotMouseEventArgs e)
        {
            if (e == null || e.Key == null) return;

            if (IsSocdModeActive)
            {
                if (e.Key.DefaultHidUsage == 0) return; // Ignora tecla Fn fisica
                if (_nextSocdClickTarget == 1)
                {
                    _socdSlot1 = e.Key.Slot;
                    _nextSocdClickTarget = 2;
                }
                else
                {
                    if (e.Key.Slot != _socdSlot1)
                        _socdSlot2 = e.Key.Slot;
                    _nextSocdClickTarget = 1;
                }
                SyncSocdCombosFromSlots();
                UpdateSocdTargetButtons();
                RebuildHighlightedSlots();
                RefreshKeyboardOverlay();
                return;
            }

            _selectedSlot = e.Key.Slot;
            RebuildHighlightedSlots();
            RefreshKeyboardOverlay();
            SyncSelectedKeyLabel();
            UpdateActionButtons();
        }

        private void RebuildHighlightedSlots()
        {
            _highlightedSlots.Clear();
            if (IsSocdModeActive)
            {
                _highlightedSlots.Add(_socdSlot1);
                _highlightedSlots.Add(_socdSlot2);
                return;
            }

            _highlightedSlots.Add(_selectedSlot);
            if (!IsFnLayerActive && _mainTable != null)
            {
                var entry = _mainTable.GetSlot(_selectedSlot);
                if (entry.IsSocd)
                {
                    int partner = FindSocdPartnerSlot(_mainTable, entry);
                    if (partner >= 0) _highlightedSlots.Add(partner);
                }
            }
        }

        private void UpdateActionButtons()
        {
            bool hasActiveTable = ActiveTable != null;
            bool editableKey = hasActiveTable && !(IsFnLayerActive && _selectedSlot == 85);

            _btnReadKb.Enabled = !_busy;
            _btnRestoreDefault.Enabled = !_busy && editableKey;
            _btnDisableKey.Enabled = !_busy && editableKey;
            _flowChips.Enabled = !_busy && editableKey;
            _cmbAllKeys.Enabled = !_busy && editableKey;
            _btnAssignAllKey.Enabled = !_busy && editableKey;
            _btnAddSocd.Enabled = !_busy && _mainTable != null;
            _btnSaveSend.Enabled = !_busy && _profile != null;

            if (IsFnLayerActive && _fnTable == null)
            {
                _lblHint.ForeColor = GruvboxTheme.Yellow;
                _lblHint.Text = "Camada FN ainda não lida deste perfil — clique em 'Ler do Teclado'.";
            }
            else if (_mainDirty || _fnDirty)
            {
                _lblHint.ForeColor = GruvboxTheme.Yellow;
                _lblHint.Text = "Alterações prontas — clique em 'Salvar e Enviar ao Teclado' para gravar.";
            }
            else
            {
                _lblHint.ForeColor = GruvboxTheme.Fg4;
                _lblHint.Text = IsSocdModeActive
                    ? "Clique em duas teclas no teclado para selecionar o par e clique em '+ Adicionar Par SOCD'."
                    : "Laranja = Selecionada  •  Vermelho = SOCD  •  Verde-azulado = Remapeada  •  Escura = Desativada";
            }
        }

        private void RefreshKeyboardOverlay()
        {
            var sub = new Dictionary<int, string>();
            var remapped = new HashSet<int>();
            var socd = new HashSet<int>();
            var disabled = new HashSet<int>();

            var table = ActiveTable;
            if (table != null)
            {
                foreach (var k in KeyboardLayout.Mini60HeMax.Keys)
                {
                    var entry = table.GetSlot(k.Slot);
                    if (entry.IsDefault) continue;

                    string badge = entry.GetShortBadge();
                    if (!string.IsNullOrEmpty(badge))
                        sub[k.Slot] = badge;

                    if (entry.IsSocd) socd.Add(k.Slot);
                    else if (entry.IsDisabled) disabled.Add(k.Slot);
                    else remapped.Add(k.Slot);
                }
            }

            _kbView.SetKeyMapOverlay(sub, remapped, socd, disabled, _highlightedSlots);
        }

        private void SyncSelectedKeyLabel()
        {
            var k = KeyboardLayout.Mini60HeMax.FindBySlot(_selectedSlot);
            string keyName = k != null ? k.Label : ("Slot " + _selectedSlot);
            var table = ActiveTable;
            if (table == null)
            {
                _lblSelectedKey.Text = "Tecla: " + keyName + "  →  Camada não carregada";
                return;
            }
            var entry = table.GetSlot(_selectedSlot);
            _lblSelectedKey.Text = "Tecla: " + keyName + "   →   " + entry.GetFriendlyDescription();
        }

        private void PopulateCategoryArea()
        {
            int cat = _segCategory.SelectedIndex;
            bool isAll = (cat == 4);
            _flowChips.Visible = !isAll;
            _pnlAllKeys.Visible = isAll;
            if (isAll) return;

            _flowChips.SuspendLayout();
            _flowChips.Controls.Clear();

            HidKeyOption[] list = null;
            int chipCategory = 0; // 0=kb, 1=consumer, 2=mouse

            if (cat == 0)
            {
                chipCategory = 0;
                list = new HidKeyOption[]
                {
                    new HidKeyOption(0x52, "↑ Cima", "↑"),
                    new HidKeyOption(0x51, "↓ Baixo", "↓"),
                    new HidKeyOption(0x50, "← Esq", "←"),
                    new HidKeyOption(0x4F, "→ Dir", "→"),
                    new HidKeyOption(0x4A, "Home", "Home"),
                    new HidKeyOption(0x4D, "End", "End"),
                    new HidKeyOption(0x4B, "PgUp", "PgUp"),
                    new HidKeyOption(0x4E, "PgDn", "PgDn"),
                    new HidKeyOption(0x49, "Insert", "Ins"),
                    new HidKeyOption(0x4C, "Delete", "Del"),
                    new HidKeyOption(0x46, "PrtSc", "PrtSc"),
                    new HidKeyOption(0x29, "Esc", "Esc"),
                    new HidKeyOption(0x2A, "Bksp", "Bksp"),
                    new HidKeyOption(0x2B, "Tab", "Tab"),
                    new HidKeyOption(0x28, "Enter", "Ent"),
                    new HidKeyOption(0x2C, "Espaço", "Spc"),
                    new HidKeyOption(0x35, "` / ~", "~")
                };
            }
            else if (cat == 1)
            {
                chipCategory = 0;
                list = new HidKeyOption[]
                {
                    new HidKeyOption(0x3A, "F1", "F1"),
                    new HidKeyOption(0x3B, "F2", "F2"),
                    new HidKeyOption(0x3C, "F3", "F3"),
                    new HidKeyOption(0x3D, "F4", "F4"),
                    new HidKeyOption(0x3E, "F5", "F5"),
                    new HidKeyOption(0x3F, "F6", "F6"),
                    new HidKeyOption(0x40, "F7", "F7"),
                    new HidKeyOption(0x41, "F8", "F8"),
                    new HidKeyOption(0x42, "F9", "F9"),
                    new HidKeyOption(0x43, "F10", "F10"),
                    new HidKeyOption(0x44, "F11", "F11"),
                    new HidKeyOption(0x45, "F12", "F12"),
                    new HidKeyOption(0x65, "Menu", "Menu"),
                    new HidKeyOption(0x39, "Caps Lock", "Caps"),
                    new HidKeyOption(0x47, "ScrLk", "ScrLk"),
                    new HidKeyOption(0x48, "Pause", "Pause")
                };
            }
            else if (cat == 2)
            {
                chipCategory = 1;
                list = HidKeyCatalog.ConsumerKeys;
            }
            else if (cat == 3)
            {
                chipCategory = 2;
                list = HidKeyCatalog.MouseButtons;
            }

            if (list != null)
            {
                for (int i = 0; i < list.Length; i++)
                {
                    HidKeyOption opt = list[i];
                    int chipW = cat == 0 ? S(72) : (cat == 1 ? S(72) : S(128));
                    var btn = new GruvboxButton
                    {
                        Text = opt.Label,
                        Size = new Size(chipW, S(28)),
                        Margin = new Padding(S(3)),
                        Font = new Font("Segoe UI", 8.25f, FontStyle.Bold),
                        FillColor = GruvboxTheme.Bg1,
                        BorderColor = GruvboxTheme.Bg2
                    };
                    btn.Click += (s, e) =>
                    {
                        if (chipCategory == 0) AssignKeyboardToSelected((byte)opt.Code);
                        else if (chipCategory == 1) AssignConsumerToSelected(opt.Code);
                        else AssignMouseToSelected((byte)opt.Code);
                    };
                    _flowChips.Controls.Add(btn);
                }
            }

            _flowChips.ResumeLayout();
        }

        private bool CanEditSelected()
        {
            if (ActiveTable == null) return false;
            if (IsFnLayerActive && _selectedSlot == 85)
            {
                MessageBox.Show(this, "A própria tecla FN (slot 85) deve permanecer na camada FN para ativar as combinações.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return false;
            }
            return true;
        }

        private void AssignKeyboardToSelected(byte hidCode)
        {
            if (!CanEditSelected()) return;
            if (!IsFnLayerActive) ClearPartnerIfSocd(_mainTable, _selectedSlot);
            ActiveTable.SetKeyboardKey(_selectedSlot, hidCode);
            CommitLocalKeyEdit();
        }

        private void AssignConsumerToSelected(ushort usage)
        {
            if (!CanEditSelected()) return;
            if (!IsFnLayerActive) ClearPartnerIfSocd(_mainTable, _selectedSlot);
            ActiveTable.SetConsumerKey(_selectedSlot, usage);
            CommitLocalKeyEdit();
        }

        private void AssignMouseToSelected(byte mask)
        {
            if (!CanEditSelected()) return;
            if (!IsFnLayerActive) ClearPartnerIfSocd(_mainTable, _selectedSlot);
            ActiveTable.SetMouseButton(_selectedSlot, mask);
            CommitLocalKeyEdit();
        }

        private void AssignDisabledToSelected()
        {
            if (!CanEditSelected()) return;
            if (!IsFnLayerActive) ClearPartnerIfSocd(_mainTable, _selectedSlot);
            ActiveTable.SetDisabled(_selectedSlot);
            CommitLocalKeyEdit();
        }

        private void AssignDefaultToSelected()
        {
            if (!CanEditSelected()) return;
            if (!IsFnLayerActive) ClearPartnerIfSocd(_mainTable, _selectedSlot);
            ActiveTable.SetDefault(_selectedSlot);
            CommitLocalKeyEdit();
        }

        private void CommitLocalKeyEdit()
        {
            if (IsFnLayerActive) _fnDirty = true;
            else _mainDirty = true;
            RebuildHighlightedSlots();
            if (!IsFnLayerActive) RefreshSocdPairsList();
            RefreshKeyboardOverlay();
            SyncSelectedKeyLabel();
            UpdateActionButtons();
        }

        private static int FindSocdPartnerSlot(KeyMatrixTable table, KeySlotEntry entry)
        {
            if (table == null || entry == null || !entry.IsSocd) return -1;
            for (int i = 0; i < 128; i++)
            {
                if (i == entry.Slot) continue;
                var other = table.GetSlot(i);
                if (other.IsSocd && other.Param1 == entry.Param1 && other.Param2 == entry.Param2 && other.Param3 == entry.Param3)
                    return i;
            }
            return -1;
        }

        private static void ClearPartnerIfSocd(KeyMatrixTable table, int slot)
        {
            var cur = table.GetSlot(slot);
            if (!cur.IsSocd) return;
            int partner = FindSocdPartnerSlot(table, cur);
            if (partner >= 0) table.SetDefault(partner);
        }

        private void SyncSocdCombosFromSlots()
        {
            _syncing = true;
            try
            {
                SelectSlotInCombo(_cmbSocdKey1, _socdSlot1);
                SelectSlotInCombo(_cmbSocdKey2, _socdSlot2);
            }
            finally
            {
                _syncing = false;
            }
        }

        private static void SelectSlotInCombo(ComboBox cmb, int slot)
        {
            for (int i = 0; i < cmb.Items.Count; i++)
            {
                var item = cmb.Items[i] as SocdKeyItem;
                if (item != null && item.Coord.Slot == slot)
                {
                    cmb.SelectedIndex = i;
                    return;
                }
            }
            if (cmb.Items.Count > 0) cmb.SelectedIndex = 0;
        }

        private void UpdateSocdTargetButtons()
        {
            var k1 = KeyboardLayout.Mini60HeMax.FindBySlot(_socdSlot1);
            var k2 = KeyboardLayout.Mini60HeMax.FindBySlot(_socdSlot2);
            _btnTarget1.Text = "1ª Tecla: " + (k1 != null ? k1.Label : "?");
            _btnTarget2.Text = "2ª Tecla: " + (k2 != null ? k2.Label : "?");

            _btnTarget1.BorderColor = (_nextSocdClickTarget == 1) ? GruvboxTheme.Orange : GruvboxTheme.Bg2;
            _btnTarget2.BorderColor = (_nextSocdClickTarget == 2) ? GruvboxTheme.Orange : GruvboxTheme.Bg2;
            _btnTarget1.Invalidate();
            _btnTarget2.Invalidate();
        }

        private void AddSocdPairFromSelection()
        {
            if (_mainTable == null) return;
            var k1 = KeyboardLayout.Mini60HeMax.FindBySlot(_socdSlot1);
            var k2 = KeyboardLayout.Mini60HeMax.FindBySlot(_socdSlot2);
            if (k1 == null || k2 == null || k1.Slot == k2.Slot || k1.DefaultHidUsage == 0 || k2.DefaultHidUsage == 0)
            {
                MessageBox.Show(this, "Selecione duas teclas físicas diferentes para formar o par SOCD.", "Aviso", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var modeInfo = _cmbSocdMode.SelectedItem as SocdModeInfo;
            byte mode = modeInfo != null ? modeInfo.Mode : (byte)3;

            ClearPartnerIfSocd(_mainTable, k1.Slot);
            ClearPartnerIfSocd(_mainTable, k2.Slot);
            _mainTable.SetSocdPair(k1.Slot, k2.Slot, k1.DefaultHidUsage, k2.DefaultHidUsage, mode);

            _mainDirty = true;
            RebuildHighlightedSlots();
            RefreshSocdPairsList();
            RefreshKeyboardOverlay();
            SyncSelectedKeyLabel();
            UpdateActionButtons();
        }

        private void RefreshSocdPairsList()
        {
            _flowSocdPairs.SuspendLayout();
            _flowSocdPairs.Controls.Clear();

            if (_mainTable == null)
            {
                _flowSocdPairs.ResumeLayout();
                return;
            }

            var pairs = _mainTable.ListSocdPairs(KeyboardLayout.Mini60HeMax);
            if (pairs.Count == 0)
            {
                _flowSocdPairs.Controls.Add(new Label
                {
                    Text = "Nenhum par SOCD configurado.\nSelecione 2 teclas à esquerda para adicionar.",
                    Size = new Size(S(318), S(60)),
                    ForeColor = GruvboxTheme.Fg4,
                    TextAlign = ContentAlignment.MiddleCenter
                });
                _flowSocdPairs.ResumeLayout();
                return;
            }

            int rowW = pairs.Count > 3 ? S(308) : S(324);
            foreach (var p in pairs)
            {
                var pair = p;
                var row = new GruvboxCard
                {
                    Size = new Size(rowW, S(44)),
                    BackColor = GruvboxTheme.BgCard,
                    BorderColor = GruvboxTheme.Bg2,
                    Margin = new Padding(0, 0, 0, S(5)),
                    Cursor = Cursors.Hand
                };
                row.Click += (s, e) => HighlightPair(pair);

                string l1 = string.IsNullOrEmpty(pair.Label1) ? HidKeyCatalog.GetKeyboardShort(pair.Key1) : pair.Label1;
                string l2 = string.IsNullOrEmpty(pair.Label2) ? HidKeyCatalog.GetKeyboardShort(pair.Key2) : pair.Label2;

                var lblPair = new Label
                {
                    Text = l1 + "  ↔  " + l2,
                    Location = new Point(S(10), S(4)),
                    Size = new Size(rowW - S(50), S(18)),
                    ForeColor = GruvboxTheme.Fg0,
                    Font = new Font("Segoe UI", 9.25f, FontStyle.Bold),
                    BackColor = Color.Transparent
                };
                lblPair.Click += (s, e) => HighlightPair(pair);
                row.Controls.Add(lblPair);

                var lblMode = new Label
                {
                    Text = SocdModeInfo.GetLabel(pair.Mode),
                    Location = new Point(S(10), S(23)),
                    Size = new Size(rowW - S(50), S(16)),
                    ForeColor = GruvboxTheme.Yellow,
                    Font = new Font("Segoe UI", 7.75f),
                    BackColor = Color.Transparent,
                    AutoEllipsis = true
                };
                lblMode.Click += (s, e) => HighlightPair(pair);
                row.Controls.Add(lblMode);

                var btnDel = new GruvboxButton
                {
                    Text = "×",
                    IsDanger = true,
                    Location = new Point(rowW - S(34), S(9)),
                    Size = new Size(S(26), S(26)),
                    Font = new Font("Segoe UI", 10f, FontStyle.Bold)
                };
                btnDel.Click += (s, e) =>
                {
                    _mainTable.RemoveSocdPair(pair.Slot1, pair.Slot2);
                    _mainDirty = true;
                    RebuildHighlightedSlots();
                    RefreshSocdPairsList();
                    RefreshKeyboardOverlay();
                    SyncSelectedKeyLabel();
                    UpdateActionButtons();
                };
                row.Controls.Add(btnDel);

                _flowSocdPairs.Controls.Add(row);
            }

            _flowSocdPairs.ResumeLayout();
        }

        private void HighlightPair(SocdPairSummary pair)
        {
            if (pair == null) return;
            _socdSlot1 = pair.Slot1;
            if (pair.Slot2 >= 0) _socdSlot2 = pair.Slot2;
            SyncSocdCombosFromSlots();
            UpdateSocdTargetButtons();
            _highlightedSlots.Clear();
            _highlightedSlots.Add(pair.Slot1);
            if (pair.Slot2 >= 0) _highlightedSlots.Add(pair.Slot2);
            RefreshKeyboardOverlay();
        }

        private void SaveAndSend()
        {
            if (_profile == null || _mainTable == null) return;

            bool mainChanged = _mainDirty;
            bool fnChanged = _fnDirty && _fnTable != null;

            _profile.KeyMatrixB64 = Convert.ToBase64String(_mainTable.ToBytes());
            if (_fnTable != null)
                _profile.FnMatrixB64 = Convert.ToBase64String(_fnTable.ToBytes());

            var socdSlots = _mainTable.ExtractSocdSlots();
            _profile.SocdSlots = socdSlots;

            _config.AutoDetectedSocdSlots = new List<SocdSlotEntry>();
            foreach (var s in socdSlots)
                _config.AutoDetectedSocdSlots.Add(s.Clone());

            try { _config.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.json")); } catch { }
            _profiles.SaveProfile(_profile);

            _mainDirty = false;
            _fnDirty = false;
            UpdateActionButtons();

            if (!mainChanged && !fnChanged)
                mainChanged = true;

            var h = ApplyKeysRequested;
            if (h != null) h(this, new KeysApplyEventArgs(_profile, mainChanged, fnChanged));
        }

        private class SocdKeyItem
        {
            public KeyCoord Coord { get; private set; }
            public SocdKeyItem(KeyCoord coord) { Coord = coord; }
            public override string ToString()
            {
                return string.Format("{0} (0x{1:X2})", Coord.Label, Coord.DefaultHidUsage);
            }
        }
    }
}

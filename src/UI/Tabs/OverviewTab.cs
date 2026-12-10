using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace AulaSocdSwitcher
{
    public class RuleItemTag
    {
        public string Action;
        public string ProfileId;
        public string Display;
        public override string ToString() { return Display; }
    }

    public class OverviewTab : UserControl
    {
        private readonly float _dpiScale;
        private readonly AppConfig _config;
        private readonly ProfileService _profiles;

        private ComboBox _cmbProfile;
        private GruvboxButton _btnApplyProfile;
        private GruvboxButton _btnNewProfile;
        private GruvboxButton _btnDupProfile;
        private GruvboxButton _btnRenameProfile;
        private GruvboxButton _btnDeleteProfile;
        private GruvboxButton _btnCaptureProfile;

        private GruvboxButton _btnSocdToggle;
        private Label _lblSocdHint;
        private CheckBox _chkIndEnabled;
        private GruvboxButton _btnIndColorOn;
        private GruvboxButton _btnIndColorOff;
        private GruvboxButton _btnIndKeys;

        private FlowLayoutPanel _rulesPanel;
        private TextBox _txtProcess;
        private GruvboxButton _btnAddProc;
        private GruvboxButton _btnPickProc;
        private ComboBox _cmbIdle;

        private bool _syncing = false;
        private List<KeyboardProfile> _profileCache = new List<KeyboardProfile>();
        private HashSet<string> _runningProcs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public event EventHandler<string> ProfileSelectedAndApplyRequested;
        public event EventHandler ProfilesListChanged;
        public event EventHandler<bool> SocdToggleRequested;
        public event EventHandler IndicatorConfigChanged;
        public event EventHandler RulesChanged;
        public event EventHandler<string> CaptureKeyboardRequested;

        private int S(int px) { return (int)Math.Round(px * _dpiScale); }

        public OverviewTab(AppConfig config, ProfileService profiles, float dpiScale)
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

        private void BuildUi()
        {
            // ---- 1. Card: Perfis do Teclado ----
            var cardProf = new GruvboxCard
            {
                Title = "Perfis do Teclado",
                Location = new Point(S(14), S(10)),
                Size = new Size(S(732), S(78))
            };
            Controls.Add(cardProf);

            cardProf.Controls.Add(new Label
            {
                Text = "Ativo:",
                Location = new Point(S(14), S(40)),
                AutoSize = true,
                ForeColor = GruvboxTheme.Fg3
            });

            _cmbProfile = new ComboBox
            {
                Location = new Point(S(56), S(36)),
                Size = new Size(S(172), S(24)),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            GruvboxTheme.StyleCombo(_cmbProfile);
            _cmbProfile.SelectedIndexChanged += (s, e) =>
            {
                if (_syncing || _cmbProfile.SelectedIndex < 0) return;
                var sel = _profileCache[_cmbProfile.SelectedIndex];
                if (sel != null)
                {
                    _config.ActiveProfileId = sel.Id;
                    var h = ProfileSelectedAndApplyRequested;
                    if (h != null) h(this, sel.Id);
                }
            };
            cardProf.Controls.Add(_cmbProfile);

            _btnApplyProfile = new GruvboxButton { Text = "Aplicar", IsPrimary = true, Location = new Point(S(236), S(35)), Size = new Size(S(68), S(28)) };
            _btnApplyProfile.Click += (s, e) =>
            {
                var h = ProfileSelectedAndApplyRequested;
                if (h != null) h(this, _config.ActiveProfileId);
            };
            cardProf.Controls.Add(_btnApplyProfile);

            _btnNewProfile = new GruvboxButton { Text = "Novo", Location = new Point(S(310), S(35)), Size = new Size(S(60), S(28)) };
            _btnNewProfile.Click += (s, e) => CreateNewProfile();
            cardProf.Controls.Add(_btnNewProfile);

            _btnDupProfile = new GruvboxButton { Text = "Duplicar", Location = new Point(S(376), S(35)), Size = new Size(S(68), S(28)) };
            _btnDupProfile.Click += (s, e) => DuplicateCurrentProfile();
            cardProf.Controls.Add(_btnDupProfile);

            _btnRenameProfile = new GruvboxButton { Text = "Renomear", Location = new Point(S(450), S(35)), Size = new Size(S(74), S(28)) };
            _btnRenameProfile.Click += (s, e) => RenameCurrentProfile();
            cardProf.Controls.Add(_btnRenameProfile);

            _btnDeleteProfile = new GruvboxButton { Text = "Excluir", IsDanger = true, Location = new Point(S(530), S(35)), Size = new Size(S(62), S(28)) };
            _btnDeleteProfile.Click += (s, e) => DeleteCurrentProfile();
            cardProf.Controls.Add(_btnDeleteProfile);

            _btnCaptureProfile = new GruvboxButton { Text = "Ler do Teclado", Location = new Point(S(598), S(35)), Size = new Size(S(120), S(28)) };
            _btnCaptureProfile.Click += (s, e) => CaptureNewFromKeyboard();
            cardProf.Controls.Add(_btnCaptureProfile);

            // ---- 2. Card: SOCD e Indicador Visual ----
            var cardSocd = new GruvboxCard
            {
                Title = "SOCD & Indicação Visual no Teclado",
                Location = new Point(S(14), S(96)),
                Size = new Size(S(732), S(122))
            };
            Controls.Add(cardSocd);

            _btnSocdToggle = new GruvboxButton
            {
                Text = "SOCD: LIGADO",
                Location = new Point(S(14), S(34)),
                Size = new Size(S(244), S(44)),
                Font = new Font("Segoe UI", 11.5f, FontStyle.Bold),
                FillColor = GruvboxTheme.RedDark,
                BorderColor = GruvboxTheme.Red,
                ForeColor = GruvboxTheme.Fg0
            };
            _btnSocdToggle.Click += (s, e) =>
            {
                bool targetOn = _btnSocdToggle.FillColor != GruvboxTheme.RedDark;
                var h = SocdToggleRequested;
                if (h != null) h(this, targetOn);
            };
            cardSocd.Controls.Add(_btnSocdToggle);

            _lblSocdHint = new Label
            {
                Text = "Clique para alternar manualmente ou configure regras automáticas abaixo.",
                Location = new Point(S(272), S(38)),
                Size = new Size(S(446), S(38)),
                ForeColor = GruvboxTheme.Fg3,
                TextAlign = ContentAlignment.MiddleLeft
            };
            cardSocd.Controls.Add(_lblSocdHint);

            _chkIndEnabled = new CheckBox
            {
                Text = "Mostrar estado do SOCD nas teclas indicadoras:",
                Location = new Point(S(14), S(90)),
                AutoSize = true
            };
            GruvboxTheme.StyleCheckBox(_chkIndEnabled);
            _chkIndEnabled.CheckedChanged += (s, e) =>
            {
                if (_syncing) return;
                _config.SocdIndicator.Enabled = _chkIndEnabled.Checked;
                var h = IndicatorConfigChanged;
                if (h != null) h(this, EventArgs.Empty);
            };
            cardSocd.Controls.Add(_chkIndEnabled);

            cardSocd.Controls.Add(new Label { Text = "Cor ON:", Location = new Point(S(318), S(91)), AutoSize = true, ForeColor = GruvboxTheme.Fg3 });

            _btnIndColorOn = new GruvboxButton { Text = "", Location = new Point(S(368), S(87)), Size = new Size(S(36), S(24)), FillColor = GruvboxTheme.Red };
            _btnIndColorOn.Click += (s, e) => PickIndicatorColor(true);
            cardSocd.Controls.Add(_btnIndColorOn);

            cardSocd.Controls.Add(new Label { Text = "Cor OFF:", Location = new Point(S(414), S(91)), AutoSize = true, ForeColor = GruvboxTheme.Fg3 });

            _btnIndColorOff = new GruvboxButton { Text = "", Location = new Point(S(468), S(87)), Size = new Size(S(36), S(24)), FillColor = Color.FromArgb(0, 100, 255) };
            _btnIndColorOff.Click += (s, e) => PickIndicatorColor(false);
            cardSocd.Controls.Add(_btnIndColorOff);

            _btnIndKeys = new GruvboxButton
            {
                Text = "Escolher teclas (0)...",
                Location = new Point(S(516), S(86)),
                Size = new Size(S(202), S(26))
            };
            _btnIndKeys.Click += (s, e) => EditIndicatorKeys();
            cardSocd.Controls.Add(_btnIndKeys);

            // ---- 3. Card: Automacao por Processo ----
            var cardRules = new GruvboxCard
            {
                Title = "Automação por Jogo / Programa (detecção passiva segura para anti-cheat)",
                Location = new Point(S(14), S(226)),
                Size = new Size(S(732), S(326))
            };
            Controls.Add(cardRules);

            _rulesPanel = new FlowLayoutPanel
            {
                Location = new Point(S(14), S(34)),
                Size = new Size(S(704), S(240)),
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoScroll = true,
                BackColor = GruvboxTheme.Bg0Hard,
                Padding = new Padding(S(6))
            };
            cardRules.Controls.Add(_rulesPanel);

            cardRules.Controls.Add(new Label { Text = "Processo:", Location = new Point(S(14), S(288)), AutoSize = true, ForeColor = GruvboxTheme.Fg3 });

            _txtProcess = new TextBox
            {
                Location = new Point(S(76), S(285)),
                Size = new Size(S(154), S(24))
            };
            GruvboxTheme.StyleTextBox(_txtProcess);
            _txtProcess.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    e.SuppressKeyPress = true;
                    AddRule(_txtProcess.Text);
                }
            };
            cardRules.Controls.Add(_txtProcess);

            _btnAddProc = new GruvboxButton { Text = "Adicionar", IsPrimary = true, Location = new Point(S(236), S(284)), Size = new Size(S(78), S(28)) };
            _btnAddProc.Click += (s, e) => AddRule(_txtProcess.Text);
            cardRules.Controls.Add(_btnAddProc);

            _btnPickProc = new GruvboxButton { Text = "Escolher aberto...", Location = new Point(S(320), S(284)), Size = new Size(S(120), S(28)) };
            _btnPickProc.Click += (s, e) =>
            {
                using (var picker = new ProcessPickerForm())
                {
                    if (picker.ShowDialog(this) == DialogResult.OK && !string.IsNullOrEmpty(picker.SelectedProcessName))
                        AddRule(picker.SelectedProcessName);
                }
            };
            cardRules.Controls.Add(_btnPickProc);

            cardRules.Controls.Add(new Label { Text = "Sem jogos:", Location = new Point(S(462), S(288)), AutoSize = true, ForeColor = GruvboxTheme.Fg3 });

            _cmbIdle = new ComboBox
            {
                Location = new Point(S(532), S(285)),
                Size = new Size(S(186), S(24)),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            GruvboxTheme.StyleCombo(_cmbIdle);
            _cmbIdle.Items.AddRange(new object[] { "Ativar SOCD", "Desativar SOCD", "Manter como está" });
            _cmbIdle.SelectedIndexChanged += (s, e) =>
            {
                if (_syncing) return;
                if (_cmbIdle.SelectedIndex == 0) _config.DefaultWhenIdle = AppConfig.ACTION_ENABLE_SOCD;
                else if (_cmbIdle.SelectedIndex == 1) _config.DefaultWhenIdle = AppConfig.ACTION_DISABLE_SOCD;
                else _config.DefaultWhenIdle = AppConfig.ACTION_KEEP_CURRENT;
                var h = RulesChanged;
                if (h != null) h(this, EventArgs.Empty);
            };
            cardRules.Controls.Add(_cmbIdle);
        }

        public void RefreshAll(HashSet<string> runningProcesses)
        {
            if (runningProcesses != null) _runningProcs = runningProcesses;
            _syncing = true;
            try
            {
                _profileCache = _profiles.ListProfiles();
                _cmbProfile.Items.Clear();
                int activeIdx = 0;
                for (int i = 0; i < _profileCache.Count; i++)
                {
                    _cmbProfile.Items.Add(_profileCache[i].Name);
                    if (string.Equals(_profileCache[i].Id, _config.ActiveProfileId, StringComparison.OrdinalIgnoreCase))
                        activeIdx = i;
                }
                if (_cmbProfile.Items.Count > 0) _cmbProfile.SelectedIndex = activeIdx;
                _btnDeleteProfile.Enabled = _profileCache.Count > 1;

                var ind = _config.SocdIndicator;
                _chkIndEnabled.Checked = ind.Enabled;
                _btnIndColorOn.FillColor = LedEffectsRenderer.ParseHex(ind.ColorWhenOn, Color.Red);
                _btnIndColorOn.Invalidate();
                _btnIndColorOff.FillColor = LedEffectsRenderer.ParseHex(ind.ColorWhenOff, Color.FromArgb(0, 100, 255));
                _btnIndColorOff.Invalidate();
                int cnt = ind.IndicatorSlots != null ? ind.IndicatorSlots.Count : 0;
                _btnIndKeys.Text = string.Format("Escolher teclas ({0})...", cnt);

                if (_config.DefaultWhenIdle == AppConfig.ACTION_ENABLE_SOCD) _cmbIdle.SelectedIndex = 0;
                else if (_config.DefaultWhenIdle == AppConfig.ACTION_DISABLE_SOCD) _cmbIdle.SelectedIndex = 1;
                else _cmbIdle.SelectedIndex = 2;

                RenderRuleRows();
            }
            finally
            {
                _syncing = false;
            }
        }

        public void UpdateSocdVisual(string text, string hint, Color fill, bool buttonEnabled)
        {
            _btnSocdToggle.Text = text;
            _btnSocdToggle.FillColor = fill;
            _btnSocdToggle.BorderColor = GruvboxTheme.ShiftColor(fill, 35);
            _btnSocdToggle.ForeColor = GruvboxTheme.Fg0;
            _btnSocdToggle.Enabled = buttonEnabled;
            _btnSocdToggle.Invalidate();
            _lblSocdHint.Text = hint;
        }

        public void UpdateRunningProcesses(HashSet<string> runningProcesses)
        {
            _runningProcs = runningProcesses ?? new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            RenderRuleRows();
        }

        private void RenderRuleRows()
        {
            _rulesPanel.SuspendLayout();
            _rulesPanel.Controls.Clear();

            int rowWidth = _config.ProcessRules.Count > 5 ? S(672) : S(690);
            if (_config.ProcessRules.Count == 0)
            {
                var empty = new Label
                {
                    Text = "Nenhuma regra configurada.\nDigite um processo abaixo (ex.: cs2) ou clique em Escolher aberto...",
                    ForeColor = GruvboxTheme.Fg4,
                    Size = new Size(S(680), S(76)),
                    TextAlign = ContentAlignment.MiddleCenter,
                    Margin = new Padding(S(4), S(68), 0, 0)
                };
                _rulesPanel.Controls.Add(empty);
            }
            else
            {
                foreach (var rule in _config.ProcessRules)
                    _rulesPanel.Controls.Add(CreateRuleRow(rule, rowWidth));
            }
            _rulesPanel.ResumeLayout();
        }

        private Control CreateRuleRow(ProcessRule rule, int width)
        {
            bool running = _runningProcs.Contains(rule.ProcessName);

            var row = new GruvboxCard
            {
                Size = new Size(width, S(36)),
                BackColor = running ? Color.FromArgb(50, 62, 46) : GruvboxTheme.BgCard,
                BorderColor = running ? GruvboxTheme.GreenDark : GruvboxTheme.Bg1,
                Margin = new Padding(0, 0, 0, S(4))
            };

            var chk = new CheckBox
            {
                Checked = rule.Enabled,
                Location = new Point(S(10), S(10)),
                Size = new Size(S(18), S(16)),
                BackColor = row.BackColor
            };
            chk.CheckedChanged += (s, e) =>
            {
                rule.Enabled = chk.Checked;
                var h = RulesChanged;
                if (h != null) h(this, EventArgs.Empty);
            };
            row.Controls.Add(chk);

            var lblName = new Label
            {
                Text = rule.ProcessName + ".exe" + (running ? "  ● ATIVO" : ""),
                Location = new Point(S(32), S(9)),
                Size = new Size(width - S(300), S(18)),
                ForeColor = rule.Enabled ? (running ? GruvboxTheme.Green : GruvboxTheme.Fg0) : GruvboxTheme.Fg4,
                Font = new Font("Segoe UI", 8.75f, running ? FontStyle.Bold : FontStyle.Regular),
                BackColor = Color.Transparent,
                AutoEllipsis = true
            };
            row.Controls.Add(lblName);

            var cmbAction = new ComboBox
            {
                Location = new Point(width - S(262), S(6)),
                Size = new Size(S(218), S(24)),
                DropDownStyle = ComboBoxStyle.DropDownList
            };
            GruvboxTheme.StyleCombo(cmbAction);

            var options = new List<RuleItemTag>
            {
                new RuleItemTag { Action = AppConfig.ACTION_DISABLE_SOCD, Display = "Desligar SOCD (seguro VAC)" },
                new RuleItemTag { Action = AppConfig.ACTION_ENABLE_SOCD, Display = "Ligar SOCD" }
            };
            foreach (var p in _profileCache)
                options.Add(new RuleItemTag { Action = AppConfig.ACTION_APPLY_PROFILE, ProfileId = p.Id, Display = "Aplicar perfil: " + p.Name });

            int selIdx = 0;
            for (int i = 0; i < options.Count; i++)
            {
                cmbAction.Items.Add(options[i]);
                if (rule.Action == AppConfig.ACTION_APPLY_PROFILE && options[i].Action == AppConfig.ACTION_APPLY_PROFILE
                    && string.Equals(rule.ProfileId, options[i].ProfileId, StringComparison.OrdinalIgnoreCase))
                    selIdx = i;
                else if (rule.Action == options[i].Action && options[i].Action != AppConfig.ACTION_APPLY_PROFILE)
                    selIdx = i;
            }
            cmbAction.SelectedIndex = selIdx;

            cmbAction.SelectedIndexChanged += (s, e) =>
            {
                var chosen = cmbAction.SelectedItem as RuleItemTag;
                if (chosen == null) return;
                rule.Action = chosen.Action;
                rule.ProfileId = chosen.ProfileId;
                var h = RulesChanged;
                if (h != null) h(this, EventArgs.Empty);
            };
            row.Controls.Add(cmbAction);

            var btnDel = new GruvboxButton
            {
                Text = "×",
                IsDanger = true,
                Location = new Point(width - S(36), S(6)),
                Size = new Size(S(26), S(24)),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            btnDel.Click += (s, e) =>
            {
                _config.ProcessRules.Remove(rule);
                var h = RulesChanged;
                if (h != null) h(this, EventArgs.Empty);
                RenderRuleRows();
            };
            row.Controls.Add(btnDel);

            return row;
        }

        private void AddRule(string rawName)
        {
            string norm = ProcessRule.NormalizeProcessName(rawName);
            if (string.IsNullOrEmpty(norm)) return;

            foreach (var r in _config.ProcessRules)
            {
                if (string.Equals(r.ProcessName, norm, StringComparison.OrdinalIgnoreCase))
                {
                    r.Enabled = true;
                    _txtProcess.Clear();
                    var h1 = RulesChanged;
                    if (h1 != null) h1(this, EventArgs.Empty);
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
            _txtProcess.Clear();
            var h = RulesChanged;
            if (h != null) h(this, EventArgs.Empty);
            RenderRuleRows();
        }

        private void PickIndicatorColor(bool forOn)
        {
            string hex = forOn ? _config.SocdIndicator.ColorWhenOn : _config.SocdIndicator.ColorWhenOff;
            Color cur = LedEffectsRenderer.ParseHex(hex, forOn ? Color.Red : Color.FromArgb(0, 100, 255));
            using (var dlg = new ColorDialog { FullOpen = true, Color = cur })
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                string newHex = LedEffectsRenderer.ToHex(dlg.Color);
                if (forOn) _config.SocdIndicator.ColorWhenOn = newHex;
                else _config.SocdIndicator.ColorWhenOff = newHex;
                RefreshAll(_runningProcs);
                var h = IndicatorConfigChanged;
                if (h != null) h(this, EventArgs.Empty);
            }
        }

        private void EditIndicatorKeys()
        {
            var selected = new HashSet<int>(_config.SocdIndicator.IndicatorSlots ?? new List<int>());
            using (var dlg = new Form())
            {
                int w = S(756), h = S(374);
                dlg.Text = "Escolher teclas do Indicador de SOCD";
                dlg.ClientSize = new Size(w, h);
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.BackColor = GruvboxTheme.Bg0;
                dlg.ForeColor = GruvboxTheme.Fg1;
                dlg.Font = new Font("Segoe UI", 9f);
                dlg.HandleCreated += (s, ev) => GruvboxTheme.ApplyDarkTitleBar(dlg.Handle);

                var lbl = new Label
                {
                    Text = "Clique ou arraste nas teclas que devem mudar de cor quando o SOCD ligar/desligar (botão direito remove):",
                    Location = new Point(S(14), S(12)),
                    Size = new Size(w - S(28), S(20)),
                    ForeColor = GruvboxTheme.Fg3
                };
                dlg.Controls.Add(lbl);

                var card = new GruvboxCard
                {
                    Location = new Point(S(14), S(38)),
                    Size = new Size(w - S(28), S(276)),
                    BackColor = GruvboxTheme.Bg0Hard,
                    BorderColor = GruvboxTheme.Bg2,
                    Padding = new Padding(S(6))
                };
                var kb = new KeyboardViewControl
                {
                    Dock = DockStyle.Fill,
                    Mode = KeyboardViewControl.ViewMode.SlotSelection,
                    BackColor = GruvboxTheme.Bg0Hard
                };
                kb.SetSelectedSlots(selected);
                kb.KeyLeftDown += (s, ev) =>
                {
                    if (selected.Contains(ev.Key.Slot)) selected.Remove(ev.Key.Slot);
                    else selected.Add(ev.Key.Slot);
                    kb.SetSelectedSlots(selected);
                };
                kb.KeyRightDown += (s, ev) =>
                {
                    selected.Remove(ev.Key.Slot);
                    kb.SetSelectedSlots(selected);
                };
                kb.KeyDrag += (s, ev) =>
                {
                    if ((ev.Button & MouseButtons.Right) == MouseButtons.Right)
                        selected.Remove(ev.Key.Slot);
                    else
                        selected.Add(ev.Key.Slot);
                    kb.SetSelectedSlots(selected);
                };
                card.Controls.Add(kb);
                dlg.Controls.Add(card);

                var btnClear = new GruvboxButton { Text = "Limpar tudo", Location = new Point(S(14), h - S(44)), Size = new Size(S(102), S(30)) };
                btnClear.Click += (s, ev) => { selected.Clear(); kb.SetSelectedSlots(selected); };
                dlg.Controls.Add(btnClear);

                var btnOk = new GruvboxButton { Text = "Salvar", IsPrimary = true, Location = new Point(w - S(198), h - S(44)), Size = new Size(S(88), S(30)) };
                btnOk.Click += (s, ev) => { dlg.DialogResult = DialogResult.OK; dlg.Close(); };
                var btnCancel = new GruvboxButton { Text = "Cancelar", Location = new Point(w - S(102), h - S(44)), Size = new Size(S(88), S(30)) };
                btnCancel.Click += (s, ev) => { dlg.DialogResult = DialogResult.Cancel; dlg.Close(); };
                dlg.Controls.Add(btnOk);
                dlg.Controls.Add(btnCancel);

                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    _config.SocdIndicator.IndicatorSlots = new List<int>(selected);
                    if (selected.Count > 0) _config.SocdIndicator.Enabled = true;
                    RefreshAll(_runningProcs);
                    var evh = IndicatorConfigChanged;
                    if (evh != null) evh(this, EventArgs.Empty);
                }
            }
        }

        private void CreateNewProfile()
        {
            string name = GruvboxTheme.PromptText(this, "Novo Perfil", "Nome do novo perfil:", "Novo Perfil");
            if (string.IsNullOrEmpty(name)) return;
            var cur = _profiles.GetActiveOrFirstProfile();
            var created = _profiles.CreateProfile(name, cur);
            _config.ActiveProfileId = created.Id;
            RefreshAll(_runningProcs);
            var hList = ProfilesListChanged;
            if (hList != null) hList(this, EventArgs.Empty);
            var h = ProfileSelectedAndApplyRequested;
            if (h != null) h(this, created.Id);
        }

        private void DuplicateCurrentProfile()
        {
            var cur = _profiles.GetActiveOrFirstProfile();
            string name = GruvboxTheme.PromptText(this, "Duplicar Perfil", "Nome da cópia:", cur.Name + " (Cópia)");
            if (string.IsNullOrEmpty(name)) return;
            var created = _profiles.DuplicateProfile(cur.Id, name);
            _config.ActiveProfileId = created.Id;
            RefreshAll(_runningProcs);
            var hList = ProfilesListChanged;
            if (hList != null) hList(this, EventArgs.Empty);
            var h = ProfileSelectedAndApplyRequested;
            if (h != null) h(this, created.Id);
        }

        private void RenameCurrentProfile()
        {
            var cur = _profiles.GetActiveOrFirstProfile();
            string name = GruvboxTheme.PromptText(this, "Renomear Perfil", "Novo nome para '" + cur.Name + "':", cur.Name);
            if (string.IsNullOrEmpty(name)) return;
            _profiles.RenameProfile(cur.Id, name);
            RefreshAll(_runningProcs);
            var hList = ProfilesListChanged;
            if (hList != null) hList(this, EventArgs.Empty);
        }

        private void DeleteCurrentProfile()
        {
            var cur = _profiles.GetActiveOrFirstProfile();
            if (_profileCache.Count <= 1) return;
            var res = MessageBox.Show(this, "Excluir o perfil '" + cur.Name + "'?", "Confirmar exclusão", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (res != DialogResult.Yes) return;
            if (_profiles.DeleteProfile(cur.Id))
            {
                RefreshAll(_runningProcs);
                var hList = ProfilesListChanged;
                if (hList != null) hList(this, EventArgs.Empty);
                var h = ProfileSelectedAndApplyRequested;
                if (h != null) h(this, _config.ActiveProfileId);
            }
        }

        private void CaptureNewFromKeyboard()
        {
            string name = GruvboxTheme.PromptText(this, "Ler do Teclado", "Salvar a configuração atual do teclado com qual nome?", "Capturado");
            if (string.IsNullOrEmpty(name)) return;
            var h = CaptureKeyboardRequested;
            if (h != null) h(this, name);
        }
    }
}

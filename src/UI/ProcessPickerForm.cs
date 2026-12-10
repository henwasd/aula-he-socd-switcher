using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace AulaSocdSwitcher
{
    public class ProcessPickerForm : Form
    {
        private class ProcItem
        {
            public string Name;
            public string Title;
            public bool HasWindow;
        }

        private readonly List<ProcItem> _allItems = new List<ProcItem>();
        private readonly float _dpiScale;
        private readonly TextBox _txtSearch;
        private readonly ListView _listView;
        private readonly GruvboxButton _btnSelect;

        public string SelectedProcessName { get; private set; }

        private int S(int px) { return (int)Math.Round(px * _dpiScale); }

        public ProcessPickerForm()
        {
            using (var g = CreateGraphics())
                _dpiScale = Math.Max(1.0f, g.DpiX / 96f);

            Text = "Escolher programa em execução";
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(S(520), S(422));
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = GruvboxTheme.Bg0;
            ForeColor = GruvboxTheme.Fg1;
            Font = new Font("Segoe UI", 9f);

            var lbl = new Label
            {
                Text = "Selecione um jogo ou programa em execução (duplo clique para adicionar):",
                Location = new Point(S(14), S(12)),
                Size = new Size(S(492), S(20)),
                ForeColor = GruvboxTheme.Fg1
            };
            Controls.Add(lbl);

            var lblBuscar = new Label
            {
                Text = "Filtrar:",
                Location = new Point(S(14), S(40)),
                AutoSize = true,
                ForeColor = GruvboxTheme.Fg3
            };
            Controls.Add(lblBuscar);

            _txtSearch = new TextBox
            {
                Location = new Point(S(62), S(37)),
                Size = new Size(S(352), S(24))
            };
            GruvboxTheme.StyleTextBox(_txtSearch);
            _txtSearch.TextChanged += (s, e) => PopulateList(_txtSearch.Text);
            Controls.Add(_txtSearch);

            var btnRefresh = new GruvboxButton
            {
                Text = "Atualizar",
                Location = new Point(S(422), S(36)),
                Size = new Size(S(84), S(26))
            };
            btnRefresh.Click += (s, e) => { LoadProcesses(); PopulateList(_txtSearch.Text); };
            Controls.Add(btnRefresh);

            _listView = new ListView
            {
                Location = new Point(S(14), S(70)),
                Size = new Size(S(492), S(300)),
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                HideSelection = false,
                BackColor = GruvboxTheme.Bg0Hard,
                ForeColor = GruvboxTheme.Fg1,
                BorderStyle = BorderStyle.FixedSingle
            };
            _listView.Columns.Add("Processo", S(190));
            _listView.Columns.Add("Janela", S(280));
            _listView.DoubleClick += (s, e) => ConfirmSelection();
            _listView.SelectedIndexChanged += (s, e) => { _btnSelect.Enabled = _listView.SelectedItems.Count > 0; };
            Controls.Add(_listView);

            _btnSelect = new GruvboxButton
            {
                Text = "Selecionar",
                IsPrimary = true,
                Location = new Point(S(318), S(380)),
                Size = new Size(S(96), S(30)),
                Enabled = false
            };
            _btnSelect.Click += (s, e) => ConfirmSelection();
            Controls.Add(_btnSelect);

            var btnCancel = new GruvboxButton
            {
                Text = "Cancelar",
                Location = new Point(S(422), S(380)),
                Size = new Size(S(84), S(30))
            };
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(btnCancel);

            LoadProcesses();
            PopulateList("");
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            GruvboxTheme.ApplyDarkTitleBar(Handle);
        }

        private void LoadProcesses()
        {
            _allItems.Clear();
            var map = new Dictionary<string, ProcItem>(StringComparer.OrdinalIgnoreCase);

            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    string name = p.ProcessName;
                    if (string.IsNullOrEmpty(name)) continue;
                    string title = "";
                    try { title = p.MainWindowTitle ?? ""; } catch { }

                    ProcItem existing;
                    if (map.TryGetValue(name, out existing))
                    {
                        if (string.IsNullOrEmpty(existing.Title) && !string.IsNullOrEmpty(title))
                        {
                            existing.Title = title;
                            existing.HasWindow = true;
                        }
                    }
                    else
                    {
                        map[name] = new ProcItem
                        {
                            Name = name,
                            Title = title,
                            HasWindow = !string.IsNullOrEmpty(title)
                        };
                    }
                }
                catch { }
                finally
                {
                    try { p.Dispose(); } catch { }
                }
            }

            _allItems.AddRange(map.Values);
            _allItems.Sort(delegate(ProcItem a, ProcItem b)
            {
                if (a.HasWindow != b.HasWindow) return a.HasWindow ? -1 : 1;
                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
        }

        private void PopulateList(string filter)
        {
            string f = (filter ?? "").Trim();
            _listView.BeginUpdate();
            _listView.Items.Clear();
            foreach (var item in _allItems)
            {
                if (!string.IsNullOrEmpty(f))
                {
                    bool matchName = item.Name.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0;
                    bool matchTitle = item.Title.IndexOf(f, StringComparison.OrdinalIgnoreCase) >= 0;
                    if (!matchName && !matchTitle) continue;
                }
                var lvi = new ListViewItem(item.Name + ".exe");
                lvi.SubItems.Add(item.Title);
                lvi.Tag = item.Name;
                if (item.HasWindow) lvi.ForeColor = GruvboxTheme.Yellow;
                _listView.Items.Add(lvi);
            }
            _listView.EndUpdate();
            _btnSelect.Enabled = _listView.SelectedItems.Count > 0;
        }

        private void ConfirmSelection()
        {
            if (_listView.SelectedItems.Count == 0) return;
            SelectedProcessName = (string)_listView.SelectedItems[0].Tag;
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}

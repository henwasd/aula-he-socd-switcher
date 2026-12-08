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
        private readonly TextBox _txtSearch;
        private readonly ListView _listView;
        private readonly Button _btnSelect;

        public string SelectedProcessName { get; private set; }

        public ProcessPickerForm()
        {
            Text = "Escolher processo em execucao";
            Size = new Size(520, 440);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = Color.FromArgb(18, 21, 28);
            ForeColor = Color.FromArgb(235, 240, 248);
            Font = new Font("Segoe UI", 9.5f);

            var lbl = new Label
            {
                Text = "Selecione um jogo ou aplicativo rodando agora (duplo clique para escolher):",
                Location = new Point(14, 12),
                Size = new Size(476, 22),
                ForeColor = Color.FromArgb(180, 190, 208)
            };
            Controls.Add(lbl);

            _txtSearch = new TextBox
            {
                Location = new Point(14, 38),
                Size = new Size(390, 26),
                BackColor = Color.FromArgb(28, 33, 45),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
            _txtSearch.TextChanged += (s, e) => PopulateList(_txtSearch.Text);
            Controls.Add(_txtSearch);

            var btnRefresh = new Button
            {
                Text = "Atualizar",
                Location = new Point(410, 37),
                Size = new Size(80, 26),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(42, 49, 66),
                ForeColor = Color.White
            };
            btnRefresh.FlatAppearance.BorderColor = Color.FromArgb(62, 72, 95);
            btnRefresh.Click += (s, e) => { LoadProcesses(); PopulateList(_txtSearch.Text); };
            Controls.Add(btnRefresh);

            _listView = new ListView
            {
                Location = new Point(14, 72),
                Size = new Size(476, 282),
                View = View.Details,
                FullRowSelect = true,
                MultiSelect = false,
                HideSelection = false,
                BackColor = Color.FromArgb(24, 28, 38),
                ForeColor = Color.FromArgb(235, 240, 248),
                BorderStyle = BorderStyle.FixedSingle
            };
            _listView.Columns.Add("Processo", 210);
            _listView.Columns.Add("Janela", 242);
            _listView.DoubleClick += (s, e) => ConfirmSelection();
            _listView.SelectedIndexChanged += (s, e) => { _btnSelect.Enabled = _listView.SelectedItems.Count > 0; };
            Controls.Add(_listView);

            _btnSelect = new Button
            {
                Text = "Selecionar",
                Location = new Point(316, 364),
                Size = new Size(86, 30),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(59, 130, 246),
                ForeColor = Color.White,
                Enabled = false
            };
            _btnSelect.FlatAppearance.BorderSize = 0;
            _btnSelect.Click += (s, e) => ConfirmSelection();
            Controls.Add(_btnSelect);

            var btnCancel = new Button
            {
                Text = "Cancelar",
                Location = new Point(408, 364),
                Size = new Size(82, 30),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(42, 49, 66),
                ForeColor = Color.White,
                DialogResult = DialogResult.Cancel
            };
            btnCancel.FlatAppearance.BorderColor = Color.FromArgb(62, 72, 95);
            Controls.Add(btnCancel);

            AcceptButton = _btnSelect;
            CancelButton = btnCancel;

            LoadProcesses();
            PopulateList("");
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            MainForm.ApplyDarkTitleBar(Handle);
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
                if (item.HasWindow) lvi.ForeColor = Color.FromArgb(147, 197, 253);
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

using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AulaSocdSwitcher
{
    public static class GruvboxTheme
    {
        // Superficies Gruvbox Dark
        public static readonly Color Bg0Hard = Color.FromArgb(0x1D, 0x20, 0x21); // #1D2021
        public static readonly Color Bg0 = Color.FromArgb(0x28, 0x28, 0x28);     // #282828
        public static readonly Color BgCard = Color.FromArgb(0x32, 0x30, 0x2F);  // #32302F
        public static readonly Color Bg1 = Color.FromArgb(0x3C, 0x38, 0x36);     // #3C3836
        public static readonly Color Bg2 = Color.FromArgb(0x50, 0x49, 0x45);     // #504945
        public static readonly Color Bg3 = Color.FromArgb(0x66, 0x5C, 0x54);     // #665C54

        // Textos
        public static readonly Color Fg0 = Color.FromArgb(0xFB, 0xF1, 0xC7);     // #FBF1C7
        public static readonly Color Fg1 = Color.FromArgb(0xEB, 0xDB, 0xB2);     // #EBDBB2
        public static readonly Color Fg3 = Color.FromArgb(0xBD, 0xAE, 0x93);     // #BDAE93
        public static readonly Color Fg4 = Color.FromArgb(0xA8, 0x99, 0x84);     // #A89984

        // Acentos
        public static readonly Color Orange = Color.FromArgb(0xFE, 0x80, 0x19);     // #FE8019
        public static readonly Color OrangeDark = Color.FromArgb(0xD6, 0x5D, 0x0E); // #D65D0E
        public static readonly Color Yellow = Color.FromArgb(0xFA, 0xBD, 0x2F);     // #FABD2F
        public static readonly Color Green = Color.FromArgb(0xB8, 0xBB, 0x26);      // #B8BB26
        public static readonly Color GreenDark = Color.FromArgb(0x79, 0x74, 0x0E);  // #79740E
        public static readonly Color Aqua = Color.FromArgb(0x8E, 0xC0, 0x7C);       // #8EC07C
        public static readonly Color AquaDark = Color.FromArgb(0x42, 0x7B, 0x58);   // #427B58
        public static readonly Color Blue = Color.FromArgb(0x83, 0xA5, 0x98);       // #83A598
        public static readonly Color BlueDark = Color.FromArgb(0x45, 0x85, 0x88);   // #458588
        public static readonly Color Red = Color.FromArgb(0xFB, 0x49, 0x34);        // #FB4934
        public static readonly Color RedDark = Color.FromArgb(0xCC, 0x24, 0x1D);    // #CC241D
        public static readonly Color Purple = Color.FromArgb(0xD3, 0x86, 0x9B);     // #D3869B

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        public static void ApplyDarkTitleBar(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                int val = 1;
                if (DwmSetWindowAttribute(hwnd, 20, ref val, sizeof(int)) != 0)
                    DwmSetWindowAttribute(hwnd, 19, ref val, sizeof(int));
            }
            catch { }
        }

        public static Color GetContrastTextColor(Color bg)
        {
            double lum = (0.299 * bg.R + 0.587 * bg.G + 0.114 * bg.B) / 255.0;
            return lum > 0.54 ? Bg0Hard : Fg0;
        }

        public static Color ShiftColor(Color c, int delta)
        {
            return Color.FromArgb(
                Math.Max(0, Math.Min(255, c.R + delta)),
                Math.Max(0, Math.Min(255, c.G + delta)),
                Math.Max(0, Math.Min(255, c.B + delta)));
        }

        public static GraphicsPath CreateRoundedRectPath(RectangleF rect, float radius)
        {
            var path = new GraphicsPath();
            float r = Math.Min(radius, Math.Min(rect.Width, rect.Height) * 0.5f);
            if (r <= 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }
            float d = r * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static void StyleCombo(ComboBox cmb)
        {
            cmb.BackColor = Bg0Hard;
            cmb.ForeColor = Fg1;
            cmb.FlatStyle = FlatStyle.Flat;
        }

        public static void StyleTextBox(TextBox txt)
        {
            txt.BackColor = Bg0Hard;
            txt.ForeColor = Fg0;
            txt.BorderStyle = BorderStyle.FixedSingle;
        }

        public static void StyleNumeric(NumericUpDown num)
        {
            num.BackColor = Bg0Hard;
            num.ForeColor = Fg0;
            num.BorderStyle = BorderStyle.FixedSingle;
        }

        public static void StyleCheckBox(CheckBox chk)
        {
            chk.ForeColor = Fg1;
            chk.BackColor = Color.Transparent;
            chk.Cursor = Cursors.Hand;
        }

        public static ToolStripProfessionalRenderer CreateMenuRenderer()
        {
            return new GruvboxMenuRenderer();
        }

        public static string PromptText(IWin32Window owner, string title, string prompt, string defaultText)
        {
            using (var f = new Form())
            {
                float dpiScale;
                using (var g = f.CreateGraphics()) dpiScale = Math.Max(1.0f, g.DpiX / 96f);
                int w = (int)Math.Round(368 * dpiScale);
                int h = (int)Math.Round(138 * dpiScale);

                f.Text = title;
                f.ClientSize = new Size(w, h);
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.MaximizeBox = false;
                f.MinimizeBox = false;
                f.StartPosition = FormStartPosition.CenterParent;
                f.BackColor = Bg0;
                f.ForeColor = Fg1;
                f.Font = new Font("Segoe UI", 9f);
                f.HandleCreated += (s, e) => ApplyDarkTitleBar(f.Handle);

                var lbl = new Label
                {
                    Text = prompt,
                    Location = new Point((int)(14 * dpiScale), (int)(14 * dpiScale)),
                    Size = new Size(w - (int)(28 * dpiScale), (int)(20 * dpiScale)),
                    ForeColor = Fg1
                };
                f.Controls.Add(lbl);

                var txt = new TextBox
                {
                    Text = defaultText ?? "",
                    Location = new Point((int)(14 * dpiScale), (int)(40 * dpiScale)),
                    Size = new Size(w - (int)(28 * dpiScale), (int)(24 * dpiScale))
                };
                StyleTextBox(txt);
                txt.SelectAll();
                f.Controls.Add(txt);

                var btnOk = new GruvboxButton
                {
                    Text = "OK",
                    IsPrimary = true,
                    Location = new Point(w - (int)(188 * dpiScale), (int)(84 * dpiScale)),
                    Size = new Size((int)(82 * dpiScale), (int)(30 * dpiScale)),
                    Cursor = Cursors.Hand
                };
                btnOk.Click += (s, e) => { f.DialogResult = DialogResult.OK; f.Close(); };

                var btnCancel = new GruvboxButton
                {
                    Text = "Cancelar",
                    Location = new Point(w - (int)(98 * dpiScale), (int)(84 * dpiScale)),
                    Size = new Size((int)(84 * dpiScale), (int)(30 * dpiScale)),
                    Cursor = Cursors.Hand
                };
                btnCancel.Click += (s, e) => { f.DialogResult = DialogResult.Cancel; f.Close(); };

                f.Controls.Add(btnOk);
                f.Controls.Add(btnCancel);

                txt.KeyDown += (s, e) =>
                {
                    if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; f.DialogResult = DialogResult.OK; f.Close(); }
                    else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; f.DialogResult = DialogResult.Cancel; f.Close(); }
                };

                if (f.ShowDialog(owner) == DialogResult.OK)
                    return txt.Text.Trim();
                return null;
            }
        }

        private class GruvboxMenuColorTable : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Bg0Hard; } }
            public override Color ImageMarginGradientBegin { get { return Bg0Hard; } }
            public override Color ImageMarginGradientMiddle { get { return Bg0Hard; } }
            public override Color ImageMarginGradientEnd { get { return Bg0Hard; } }
            public override Color MenuBorder { get { return Bg2; } }
            public override Color MenuItemBorder { get { return OrangeDark; } }
            public override Color MenuItemSelected { get { return Bg1; } }
            public override Color MenuItemSelectedGradientBegin { get { return Bg1; } }
            public override Color MenuItemSelectedGradientEnd { get { return Bg1; } }
            public override Color SeparatorDark { get { return Bg2; } }
            public override Color SeparatorLight { get { return Bg2; } }
            public override Color CheckBackground { get { return BgCard; } }
            public override Color CheckSelectedBackground { get { return OrangeDark; } }
        }

        private class GruvboxMenuRenderer : ToolStripProfessionalRenderer
        {
            public GruvboxMenuRenderer() : base(new GruvboxMenuColorTable())
            {
                RoundedEdges = false;
            }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = e.Item.Enabled ? Fg1 : Fg4;
                base.OnRenderItemText(e);
            }
        }
    }

    public class GruvboxCard : Panel
    {
        public string Title { get; set; }
        public Color BorderColor { get; set; }
        public Color TitleColor { get; set; }
        public int CornerRadius { get; set; }

        public GruvboxCard()
        {
            BackColor = GruvboxTheme.BgCard;
            ForeColor = GruvboxTheme.Fg1;
            BorderColor = GruvboxTheme.Bg2;
            TitleColor = GruvboxTheme.Yellow;
            CornerRadius = 6;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color parentBg = Parent != null ? Parent.BackColor : GruvboxTheme.Bg0;
            g.Clear(parentBg);

            var rect = new RectangleF(0.5f, 0.5f, Math.Max(2f, Width - 1.5f), Math.Max(2f, Height - 1.5f));
            using (var path = GruvboxTheme.CreateRoundedRectPath(rect, CornerRadius))
            using (var fill = new SolidBrush(BackColor))
            using (var border = new Pen(BorderColor, 1f))
            {
                g.FillPath(fill, path);
                g.DrawPath(border, path);
            }

            if (!string.IsNullOrEmpty(Title))
            {
                using (var f = new Font("Segoe UI", 8.75f, FontStyle.Bold))
                {
                    var titleRect = new Rectangle(12, 8, Math.Max(10, Width - 24), 20);
                    TextRenderer.DrawText(g, Title, f, titleRect, TitleColor,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                }
            }
        }
    }

    public class GruvboxButton : Control
    {
        private Color _fillColor = GruvboxTheme.Bg1;
        private Color _borderColor = GruvboxTheme.Bg2;
        private bool _isPrimary = false;
        private bool _isDanger = false;
        private bool _hovered = false;
        private bool _pressed = false;
        private int _cornerRadius = 5;

        public Color FillColor
        {
            get { return _fillColor; }
            set { _fillColor = value; Invalidate(); }
        }

        public Color BorderColor
        {
            get { return _borderColor; }
            set { _borderColor = value; Invalidate(); }
        }

        public int CornerRadius
        {
            get { return _cornerRadius; }
            set { _cornerRadius = value; Invalidate(); }
        }

        public bool ShowBorder { get; set; }

        public bool IsPrimary
        {
            get { return _isPrimary; }
            set
            {
                _isPrimary = value;
                if (value)
                {
                    _fillColor = GruvboxTheme.OrangeDark;
                    _borderColor = GruvboxTheme.Orange;
                    ForeColor = GruvboxTheme.Fg0;
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold);
                }
                Invalidate();
            }
        }

        public bool IsDanger
        {
            get { return _isDanger; }
            set
            {
                _isDanger = value;
                if (value)
                {
                    _fillColor = GruvboxTheme.RedDark;
                    _borderColor = GruvboxTheme.Red;
                    ForeColor = GruvboxTheme.Fg0;
                }
                Invalidate();
            }
        }

        public GruvboxButton()
        {
            ShowBorder = true;
            ForeColor = GruvboxTheme.Fg1;
            Font = new Font("Segoe UI", 8.75f);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; _pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _pressed = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            Color bg = _fillColor;
            Color bd = _borderColor;
            Color txt = ForeColor;

            if (!Enabled)
            {
                bg = GruvboxTheme.BgCard;
                bd = GruvboxTheme.Bg1;
                txt = GruvboxTheme.Bg3;
            }
            else if (_pressed)
            {
                bg = GruvboxTheme.ShiftColor(_fillColor, -14);
            }
            else if (_hovered)
            {
                bg = GruvboxTheme.ShiftColor(_fillColor, 16);
                if (_isPrimary) bg = GruvboxTheme.Orange;
                else if (_isDanger) bg = GruvboxTheme.Red;
            }

            var rect = new RectangleF(0.5f, 0.5f, Math.Max(2f, Width - 1.5f), Math.Max(2f, Height - 1.5f));
            using (var path = GruvboxTheme.CreateRoundedRectPath(rect, _cornerRadius))
            using (var fill = new SolidBrush(bg))
            {
                g.FillPath(fill, path);
                if (ShowBorder)
                {
                    using (var pen = new Pen(_hovered && Enabled && !_isPrimary && !_isDanger ? GruvboxTheme.Fg4 : bd, 1f))
                        g.DrawPath(pen, path);
                }
            }

            var txtRect = _pressed ? new Rectangle(1, 1, Width, Height) : ClientRectangle;
            TextRenderer.DrawText(g, Text, Font, txtRect, txt,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    public class GruvboxNavButton : Control
    {
        private bool _isActive = false;
        private bool _hovered = false;

        public bool IsActive
        {
            get { return _isActive; }
            set { _isActive = value; Invalidate(); }
        }

        public GruvboxNavButton()
        {
            ForeColor = GruvboxTheme.Fg3;
            Font = new Font("Segoe UI", 9.25f);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnMouseEnter(EventArgs e) { _hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            if (_isActive)
            {
                var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
                using (var path = GruvboxTheme.CreateRoundedRectPath(r, 5f))
                using (var fill = new SolidBrush(GruvboxTheme.Bg1))
                    g.FillPath(fill, path);

                using (var bar = new SolidBrush(GruvboxTheme.Orange))
                    g.FillRectangle(bar, 2, 7, 3, Math.Max(8, Height - 14));
            }
            else if (_hovered)
            {
                var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
                using (var path = GruvboxTheme.CreateRoundedRectPath(r, 5f))
                using (var fill = new SolidBrush(GruvboxTheme.Bg0))
                    g.FillPath(fill, path);
            }

            Color txtCol = _isActive ? GruvboxTheme.Fg0 : (_hovered ? GruvboxTheme.Fg1 : GruvboxTheme.Fg3);
            using (var f = new Font("Segoe UI", 9.25f, _isActive ? FontStyle.Bold : FontStyle.Regular))
            {
                var tr = new Rectangle(12, 0, Math.Max(10, Width - 16), Height);
                TextRenderer.DrawText(g, Text, f, tr, txtCol,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }
    }

    public class GruvboxSegment : Control
    {
        private string[] _items = new string[0];
        private int _selectedIndex = 0;
        private int _hoverIndex = -1;

        public event EventHandler SelectedIndexChanged;

        public string[] Items
        {
            get { return _items; }
            set
            {
                _items = value ?? new string[0];
                if (_selectedIndex >= _items.Length) _selectedIndex = 0;
                Invalidate();
            }
        }

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int next = (_items.Length == 0) ? 0 : Math.Max(0, Math.Min(_items.Length - 1, value));
                if (next != _selectedIndex)
                {
                    _selectedIndex = next;
                    Invalidate();
                    var h = SelectedIndexChanged;
                    if (h != null) h(this, EventArgs.Empty);
                }
                else
                {
                    Invalidate();
                }
            }
        }

        public GruvboxSegment()
        {
            Font = new Font("Segoe UI", 8.5f);
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        private int HitSegment(int x)
        {
            if (_items == null || _items.Length == 0 || Width <= 0) return -1;
            float segW = (float)Width / _items.Length;
            int idx = (int)(x / segW);
            return Math.Max(0, Math.Min(_items.Length - 1, idx));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int idx = HitSegment(e.X);
            if (idx != _hoverIndex) { _hoverIndex = idx; Invalidate(); }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hoverIndex = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left && Enabled)
            {
                int idx = HitSegment(e.X);
                if (idx >= 0) SelectedIndex = idx;
            }
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            var outer = new RectangleF(0.5f, 0.5f, Math.Max(2f, Width - 1.5f), Math.Max(2f, Height - 1.5f));
            using (var outerPath = GruvboxTheme.CreateRoundedRectPath(outer, 5f))
            using (var bgBrush = new SolidBrush(GruvboxTheme.Bg0Hard))
            using (var borderPen = new Pen(GruvboxTheme.Bg2, 1f))
            {
                g.FillPath(bgBrush, outerPath);
                g.DrawPath(borderPen, outerPath);
            }

            if (_items == null || _items.Length == 0) return;
            float segW = (Width - 4f) / _items.Length;

            for (int i = 0; i < _items.Length; i++)
            {
                var segRect = new RectangleF(2f + i * segW, 2f, segW, Math.Max(4f, Height - 4f));
                bool active = (i == _selectedIndex);
                bool hover = (i == _hoverIndex);

                if (active)
                {
                    using (var sp = GruvboxTheme.CreateRoundedRectPath(segRect, 4f))
                    using (var sb = new SolidBrush(Enabled ? GruvboxTheme.OrangeDark : GruvboxTheme.Bg2))
                        g.FillPath(sb, sp);
                }
                else if (hover && Enabled)
                {
                    using (var sp = GruvboxTheme.CreateRoundedRectPath(segRect, 4f))
                    using (var sb = new SolidBrush(GruvboxTheme.BgCard))
                        g.FillPath(sb, sp);
                }

                Color txtCol = !Enabled ? GruvboxTheme.Bg3 : (active ? GruvboxTheme.Fg0 : (hover ? GruvboxTheme.Fg1 : GruvboxTheme.Fg3));
                using (var f = new Font(Font.FontFamily, Font.Size, active ? FontStyle.Bold : FontStyle.Regular))
                {
                    TextRenderer.DrawText(g, _items[i], f, Rectangle.Round(segRect), txtCol,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                }
            }
        }
    }

    public class GruvboxSlider : Control
    {
        private int _min = 0;
        private int _max = 100;
        private int _val = 100;
        private bool _dragging = false;

        public event EventHandler ValueChanged;

        public int Minimum { get { return _min; } set { _min = value; Invalidate(); } }
        public int Maximum { get { return _max; } set { _max = value; Invalidate(); } }
        public Color AccentColor { get; set; }
        public int StepSnap { get; set; }

        public int Value
        {
            get { return _val; }
            set
            {
                int clamped = Math.Max(_min, Math.Min(_max, value));
                if (clamped != _val)
                {
                    _val = clamped;
                    Invalidate();
                    var h = ValueChanged;
                    if (h != null) h(this, EventArgs.Empty);
                }
            }
        }

        public GruvboxSlider()
        {
            AccentColor = GruvboxTheme.Orange;
            StepSnap = 5;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        private void UpdateFromX(int x)
        {
            int pad = 9;
            int trackW = Math.Max(1, Width - pad * 2);
            double ratio = (double)(x - pad) / trackW;
            if (ratio < 0) ratio = 0;
            if (ratio > 1) ratio = 1;
            int raw = (int)Math.Round(_min + ratio * (_max - _min));
            if (StepSnap > 1)
                raw = ((raw + (StepSnap / 2)) / StepSnap) * StepSnap;
            Value = raw;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left) { _dragging = true; UpdateFromX(e.X); }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging) UpdateFromX(e.X);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _dragging = false;
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            int pad = 9;
            int trackH = 6;
            int trackY = (Height - trackH) / 2;
            int trackW = Math.Max(4, Width - pad * 2);
            var trackRect = new RectangleF(pad, trackY, trackW, trackH);

            using (var trackPath = GruvboxTheme.CreateRoundedRectPath(trackRect, 3f))
            using (var trackBg = new SolidBrush(GruvboxTheme.Bg0Hard))
            using (var border = new Pen(GruvboxTheme.Bg2, 1f))
            {
                g.FillPath(trackBg, trackPath);
                g.DrawPath(border, trackPath);
            }

            float ratio = (_max > _min) ? (float)(_val - _min) / (_max - _min) : 0f;
            int fillW = Math.Max(0, (int)Math.Round(ratio * trackW));
            if (fillW > 2)
            {
                var fillRect = new RectangleF(pad, trackY, fillW, trackH);
                using (var fillPath = GruvboxTheme.CreateRoundedRectPath(fillRect, 3f))
                using (var fillBrush = new LinearGradientBrush(trackRect, GruvboxTheme.ShiftColor(AccentColor, -35), AccentColor, 0f))
                    g.FillPath(fillBrush, fillPath);
            }

            int thumbX = pad + fillW;
            int thumbSize = 14;
            var thumbRect = new RectangleF(thumbX - thumbSize / 2f, (Height - thumbSize) / 2f, thumbSize, thumbSize);
            using (var tb = new SolidBrush(GruvboxTheme.Fg0))
            using (var tp = new Pen(AccentColor, 2f))
            {
                g.FillEllipse(tb, thumbRect);
                g.DrawEllipse(tp, thumbRect);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AulaSocdSwitcher
{
    public class KeySlotMouseEventArgs : EventArgs
    {
        public KeyCoord Key { get; private set; }
        public MouseButtons Button { get; private set; }
        public Keys Modifiers { get; private set; }

        public KeySlotMouseEventArgs(KeyCoord key, MouseButtons button, Keys modifiers)
        {
            Key = key;
            Button = button;
            Modifiers = modifiers;
        }
    }

    public class KeySlotWheelEventArgs : EventArgs
    {
        public KeyCoord Key { get; private set; }
        public int Delta { get; private set; }

        public KeySlotWheelEventArgs(KeyCoord key, int delta)
        {
            Key = key;
            Delta = delta;
        }
    }

    // Controle visual reutilizavel do teclado 60% (usado na aba LEDs, seletor de indicador SOCD e fases futuras Atuacao/Teclas)
    public class KeyboardViewControl : Panel
    {
        public enum ViewMode { LedPreview, SlotSelection, ActuationMap, KeyMap }

        private KeyboardLayout _layout = KeyboardLayout.Mini60HeMax;
        private ViewMode _mode = ViewMode.LedPreview;
        private float _dpiScale = 1.0f;

        private readonly byte[] _frame512 = new byte[512];
        private Dictionary<int, int> _brightnessPct = new Dictionary<int, int>();
        private HashSet<int> _indicatorSlots = new HashSet<int>();
        private HashSet<int> _selectedSlots = new HashSet<int>();
        private Dictionary<int, string> _subLabels = new Dictionary<int, string>();
        private HashSet<int> _rtEnabledSlots = new HashSet<int>();
        private HashSet<int> _remappedSlots = new HashSet<int>();
        private HashSet<int> _socdSlots = new HashSet<int>();
        private HashSet<int> _disabledSlots = new HashSet<int>();
        private bool _showBrightnessBadges = true;

        private RectangleF[] _keyRects;
        private bool _dragging = false;
        private int _hoverSlot = -1;

        public event EventHandler<KeySlotMouseEventArgs> KeyLeftDown;
        public event EventHandler<KeySlotMouseEventArgs> KeyRightDown;
        public event EventHandler<KeySlotMouseEventArgs> KeyDrag;
        public event EventHandler<KeySlotWheelEventArgs> KeyWheel;
        public event EventHandler<KeyCoord> KeyHoverChanged;

        public KeyboardViewControl()
        {
            using (var g = CreateGraphics())
                _dpiScale = Math.Max(1.0f, g.DpiX / 96f);

            _keyRects = new RectangleF[_layout.Keys.Length];
            BackColor = GruvboxTheme.Bg0Hard;
            Cursor = Cursors.Hand;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public ViewMode Mode
        {
            get { return _mode; }
            set { _mode = value; Invalidate(); }
        }

        public KeyboardLayout LayoutModel
        {
            get { return _layout; }
            set
            {
                _layout = value ?? KeyboardLayout.Mini60HeMax;
                _keyRects = new RectangleF[_layout.Keys.Length];
                Invalidate();
            }
        }

        public void SetLedFrame(byte[] rgb512, Dictionary<int, int> brightnessPct, HashSet<int> indicatorSlots, bool showBrightnessBadges)
        {
            if (rgb512 != null && rgb512.Length >= 512)
                Buffer.BlockCopy(rgb512, 0, _frame512, 0, 512);
            _brightnessPct = brightnessPct ?? new Dictionary<int, int>();
            _indicatorSlots = indicatorSlots ?? new HashSet<int>();
            _showBrightnessBadges = showBrightnessBadges;
            Invalidate();
        }

        public void SetSelectedSlots(HashSet<int> selectedSlots)
        {
            _selectedSlots = selectedSlots ?? new HashSet<int>();
            Invalidate();
        }

        public void SetActuationOverlay(Dictionary<int, string> subLabels, HashSet<int> rtEnabledSlots, HashSet<int> selectedSlots)
        {
            _subLabels = subLabels ?? new Dictionary<int, string>();
            _rtEnabledSlots = rtEnabledSlots ?? new HashSet<int>();
            _selectedSlots = selectedSlots ?? new HashSet<int>();
            Invalidate();
        }

        public void SetKeyMapOverlay(
            Dictionary<int, string> subLabels,
            HashSet<int> remappedSlots,
            HashSet<int> socdSlots,
            HashSet<int> disabledSlots,
            HashSet<int> selectedSlots)
        {
            _subLabels = subLabels ?? new Dictionary<int, string>();
            _remappedSlots = remappedSlots ?? new HashSet<int>();
            _socdSlots = socdSlots ?? new HashSet<int>();
            _disabledSlots = disabledSlots ?? new HashSet<int>();
            _selectedSlots = selectedSlots ?? new HashSet<int>();
            Invalidate();
        }

        public bool HandleScreenMouseWheel(Point screenPt, int delta)
        {
            if (!Visible || IsDisposed) return false;
            Point pt = PointToClient(screenPt);
            if (!ClientRectangle.Contains(pt)) return false;
            int idx = HitTest(pt);
            if (idx < 0) return false;
            var h = KeyWheel;
            if (h != null) h(this, new KeySlotWheelEventArgs(_layout.Keys[idx], delta));
            return true;
        }

        private int S(int px) { return (int)Math.Round(px * _dpiScale); }

        private int HitTest(Point pt)
        {
            for (int i = 0; i < _keyRects.Length; i++)
                if (_keyRects[i].Contains(pt.X, pt.Y)) return i;
            return -1;
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            int idx = HitTest(e.Location);
            if (idx < 0) return;
            var k = _layout.Keys[idx];

            if (e.Button == MouseButtons.Right)
            {
                _dragging = true;
                var h = KeyRightDown;
                if (h != null) h(this, new KeySlotMouseEventArgs(k, e.Button, ModifierKeys));
            }
            else if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                var h = KeyLeftDown;
                if (h != null) h(this, new KeySlotMouseEventArgs(k, e.Button, ModifierKeys));
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int idx = HitTest(e.Location);
            int slot = idx >= 0 ? _layout.Keys[idx].Slot : -1;

            if (_dragging && idx >= 0)
            {
                _hoverSlot = slot;
                var h = KeyDrag;
                if (h != null) h(this, new KeySlotMouseEventArgs(_layout.Keys[idx], e.Button, ModifierKeys));
            }
            else if (slot != _hoverSlot)
            {
                _hoverSlot = slot;
                var hh = KeyHoverChanged;
                if (hh != null) hh(this, idx >= 0 ? _layout.Keys[idx] : null);
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            _dragging = false;
            base.OnMouseUp(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _dragging = false;
            if (_hoverSlot != -1)
            {
                _hoverSlot = -1;
                var hh = KeyHoverChanged;
                if (hh != null) hh(this, null);
                Invalidate();
            }
            base.OnMouseLeave(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float pad = S(10);
            float gap = S(4);
            float unit = Math.Min((Width - pad * 2) / 15f, (Height - pad * 2) / 5f);
            float offsetX = (Width - unit * 15f) / 2f;
            float offsetY = (Height - unit * 5f) / 2f;

            using (var keyFont = new Font("Segoe UI", 8.25f, FontStyle.Bold))
            using (var badgeFont = new Font("Segoe UI", 6.75f, FontStyle.Bold))
            {
                for (int i = 0; i < _layout.Keys.Length; i++)
                {
                    var k = _layout.Keys[i];
                    float rx = offsetX + k.X * unit + gap / 2f;
                    float ry = offsetY + k.Y * unit + gap / 2f;
                    float rw = k.W * unit - gap;
                    float rh = unit - gap;
                    _keyRects[i] = new RectangleF(rx, ry, rw, rh);
                    Rectangle rect = Rectangle.Round(_keyRects[i]);

                    Color fill;
                    Color border = GruvboxTheme.Bg2;
                    if (_mode == ViewMode.SlotSelection)
                    {
                        bool sel = _selectedSlots.Contains(k.Slot);
                        fill = sel ? GruvboxTheme.OrangeDark : GruvboxTheme.Bg1;
                        if (sel) border = GruvboxTheme.Orange;
                    }
                    else if (_mode == ViewMode.ActuationMap)
                    {
                        bool sel = _selectedSlots.Contains(k.Slot);
                        bool rt = _rtEnabledSlots.Contains(k.Slot);
                        fill = sel ? GruvboxTheme.OrangeDark : (rt ? Color.FromArgb(58, 79, 56) : GruvboxTheme.Bg1);
                        if (sel) border = GruvboxTheme.Orange;
                        else if (rt) border = GruvboxTheme.GreenDark;
                    }
                    else if (_mode == ViewMode.KeyMap)
                    {
                        bool sel = _selectedSlots.Contains(k.Slot);
                        bool socd = _socdSlots.Contains(k.Slot);
                        bool dis = _disabledSlots.Contains(k.Slot);
                        bool remap = _remappedSlots.Contains(k.Slot);
                        if (sel) { fill = GruvboxTheme.OrangeDark; border = GruvboxTheme.Orange; }
                        else if (socd) { fill = Color.FromArgb(122, 36, 32); border = GruvboxTheme.Red; }
                        else if (dis) { fill = Color.FromArgb(36, 35, 34); border = GruvboxTheme.Bg1; }
                        else if (remap) { fill = Color.FromArgb(46, 82, 79); border = GruvboxTheme.AquaDark; }
                        else { fill = GruvboxTheme.Bg1; border = GruvboxTheme.Bg2; }
                    }
                    else
                    {
                        byte r = _frame512[k.Slot * 4 + 1];
                        byte gr = _frame512[k.Slot * 4 + 2];
                        byte b = _frame512[k.Slot * 4 + 3];

                        int bgR = 32, bgG = 34, bgB = 36;
                        int fr = Math.Min(255, bgR + (int)Math.Round(r * (255 - bgR) / 255.0));
                        int fg = Math.Min(255, bgG + (int)Math.Round(gr * (255 - bgG) / 255.0));
                        int fb = Math.Min(255, bgB + (int)Math.Round(b * (255 - bgB) / 255.0));
                        fill = Color.FromArgb(fr, fg, fb);
                        border = Color.FromArgb(Math.Min(255, fill.R + 30), Math.Min(255, fill.G + 30), Math.Min(255, fill.B + 30));
                    }

                    if (k.Slot == _hoverSlot) border = GruvboxTheme.Fg0;

                    var rf = new RectangleF(rect.X, rect.Y, rect.Width, rect.Height);
                    using (var path = GruvboxTheme.CreateRoundedRectPath(rf, 5f))
                    using (var brush = new SolidBrush(fill))
                    using (var bPen = new Pen(border, k.Slot == _hoverSlot ? 1.4f : 1f))
                    {
                        g.FillPath(brush, path);
                        g.DrawPath(bPen, path);
                    }

                    Color txtColor = GruvboxTheme.GetContrastTextColor(fill);

                    if (_mode == ViewMode.LedPreview)
                    {
                        int pct;
                        if (_showBrightnessBadges && _brightnessPct.TryGetValue(k.Slot, out pct) && pct < 100)
                        {
                            var pctRect = new Rectangle(rect.X + 2, rect.Y + 1, rect.Width - 4, S(12));
                            TextRenderer.DrawText(g, pct + "%", badgeFont, pctRect, txtColor,
                                TextFormatFlags.Right | TextFormatFlags.Top);
                        }

                        if (_indicatorSlots.Contains(k.Slot))
                        {
                            int d = S(4);
                            using (var dotB = new SolidBrush(txtColor))
                                g.FillEllipse(dotB, rect.X + S(4), rect.Y + S(4), d, d);
                        }

                        TextRenderer.DrawText(g, k.Label, keyFont, rect, txtColor,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                    }
                    else if (_mode == ViewMode.ActuationMap)
                    {
                        if (_rtEnabledSlots.Contains(k.Slot))
                        {
                            int d = S(4);
                            using (var rtB = new SolidBrush(GruvboxTheme.Green))
                                g.FillEllipse(rtB, rect.Right - d - S(4), rect.Y + S(4), d, d);
                        }

                        var topRect = new Rectangle(rect.X + 1, rect.Y + S(2), rect.Width - 2, rect.Height / 2);
                        TextRenderer.DrawText(g, k.Label, keyFont, topRect, txtColor,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.EndEllipsis);

                        string sub;
                        if (_subLabels.TryGetValue(k.Slot, out sub) && !string.IsNullOrEmpty(sub))
                        {
                            var botRect = new Rectangle(rect.X + 1, rect.Y + rect.Height / 2 - S(1), rect.Width - 2, rect.Height / 2);
                            Color subCol = _selectedSlots.Contains(k.Slot)
                                ? GruvboxTheme.Fg0
                                : (_rtEnabledSlots.Contains(k.Slot) ? GruvboxTheme.Green : GruvboxTheme.Fg3);
                            TextRenderer.DrawText(g, sub, badgeFont, botRect, subCol,
                                TextFormatFlags.HorizontalCenter | TextFormatFlags.Bottom);
                        }
                    }
                    else if (_mode == ViewMode.KeyMap)
                    {
                        if (_socdSlots.Contains(k.Slot))
                        {
                            int d = S(4);
                            using (var dotB = new SolidBrush(GruvboxTheme.Yellow))
                                g.FillEllipse(dotB, rect.Right - d - S(4), rect.Y + S(4), d, d);
                        }
                        else if (_remappedSlots.Contains(k.Slot))
                        {
                            int d = S(4);
                            using (var dotB = new SolidBrush(GruvboxTheme.Aqua))
                                g.FillEllipse(dotB, rect.Right - d - S(4), rect.Y + S(4), d, d);
                        }

                        var topRect = new Rectangle(rect.X + 1, rect.Y + S(2), rect.Width - 2, rect.Height / 2);
                        TextRenderer.DrawText(g, k.Label, keyFont, topRect, txtColor,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.Top | TextFormatFlags.EndEllipsis);

                        string sub;
                        if (_subLabels.TryGetValue(k.Slot, out sub) && !string.IsNullOrEmpty(sub))
                        {
                            var botRect = new Rectangle(rect.X + 1, rect.Y + rect.Height / 2 - S(1), rect.Width - 2, rect.Height / 2);
                            Color subCol = _selectedSlots.Contains(k.Slot)
                                ? GruvboxTheme.Fg0
                                : (_socdSlots.Contains(k.Slot) ? GruvboxTheme.Yellow
                                    : (_disabledSlots.Contains(k.Slot) ? GruvboxTheme.Fg4 : GruvboxTheme.Aqua));
                            TextRenderer.DrawText(g, sub, badgeFont, botRect, subCol,
                                TextFormatFlags.HorizontalCenter | TextFormatFlags.Bottom | TextFormatFlags.EndEllipsis);
                        }
                    }
                    else
                    {
                        TextRenderer.DrawText(g, k.Label, keyFont, rect, txtColor,
                            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                    }
                }
            }
        }
    }
}

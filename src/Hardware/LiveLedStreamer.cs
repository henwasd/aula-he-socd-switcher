using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Threading;

namespace AulaSocdSwitcher
{
    public static class LedEffectsRenderer
    {
        public static Color ParseHex(string hex, Color fallback)
        {
            if (string.IsNullOrWhiteSpace(hex)) return fallback;
            string s = hex.Trim();
            if (s.StartsWith("#")) s = s.Substring(1);
            if (s.Length != 6) return fallback;
            try
            {
                return Color.FromArgb(
                    Convert.ToInt32(s.Substring(0, 2), 16),
                    Convert.ToInt32(s.Substring(2, 2), 16),
                    Convert.ToInt32(s.Substring(4, 2), 16));
            }
            catch { return fallback; }
        }

        public static string ToHex(Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        public static Color HsvToRgb(double h, double s, double v)
        {
            h = ((h % 360.0) + 360.0) % 360.0;
            double c = v * s;
            double x = c * (1.0 - Math.Abs((h / 60.0) % 2.0 - 1.0));
            double m = v - c;
            double r = 0, g = 0, b = 0;
            if (h < 60) { r = c; g = x; }
            else if (h < 120) { r = x; g = c; }
            else if (h < 180) { g = c; b = x; }
            else if (h < 240) { g = x; b = c; }
            else if (h < 300) { r = x; b = c; }
            else { r = c; b = x; }
            return Color.FromArgb(
                ClampByte((r + m) * 255.0),
                ClampByte((g + m) * 255.0),
                ClampByte((b + m) * 255.0));
        }

        private static Color LerpColor(Color a, Color b, double t)
        {
            if (t < 0) t = 0;
            if (t > 1) t = 1;
            return Color.FromArgb(
                ClampByte(a.R + (b.R - a.R) * t),
                ClampByte(a.G + (b.G - a.G) * t),
                ClampByte(a.B + (b.B - a.B) * t));
        }

        private static byte ClampByte(double v)
        {
            if (v <= 0) return 0;
            if (v >= 255) return 255;
            return (byte)Math.Round(v);
        }

        public static Color ScaleByPercent(Color c, int percent)
        {
            if (percent <= 0 || (c.R == 0 && c.G == 0 && c.B == 0)) return Color.Black;
            if (percent >= 100) return c;
            double factor = Math.Pow(percent / 100.0, 1.5);
            byte r = ClampByte(c.R * factor);
            byte g = ClampByte(c.G * factor);
            byte b = ClampByte(c.B * factor);
            if (r == 0 && g == 0 && b == 0)
            {
                if (c.R >= c.G && c.R >= c.B) r = 3;
                else if (c.G >= c.R && c.G >= c.B) g = 3;
                else b = 3;
            }
            return Color.FromArgb(r, g, b);
        }

        // Renderiza 1 frame completo de 128 slots [slot, R, G, B]
        // Opcionalmente sobrepoe o indicador visual de SOCD (cor/brilho ON ou OFF) nas teclas configuradas.
        public static void RenderFrame(
            LedLayerConfig cfg,
            double timeSec,
            byte[] outRgb512,
            bool applyGlobalBrightness,
            SocdIndicatorConfig indicator = null,
            bool? socdState = null)
        {
            Array.Clear(outRgb512, 0, outRgb512.Length);
            for (int i = 0; i < 128; i++) outRgb512[i * 4] = (byte)i;
            if (cfg == null) return;

            string modeType = cfg.GetEffectiveModeType();
            string effect = string.IsNullOrEmpty(cfg.Effect) ? "Static" : cfg.Effect;
            Color c1 = ParseHex(cfg.Color1, Color.FromArgb(255, 255, 255));
            Color c2 = ParseHex(cfg.Color2, Color.FromArgb(0, 100, 255));
            double speed = Math.Max(1, Math.Min(10, cfg.Speed <= 0 ? 5 : cfg.Speed)) * 0.35;
            int bgBright = cfg.GetBgBrightness();

            double globalBright = 1.0;
            if (applyGlobalBrightness)
            {
                int brLevel = cfg.IsNativeFirmwareMode() ? cfg.NativeBrightness : cfg.Brightness;
                globalBright = brLevel <= 0 ? 0.0 : Math.Pow(Math.Max(0, Math.Min(5, brLevel)) / 5.0, 1.35);
            }

            var pinnedMap = new Dictionary<int, Color>();
            if (cfg.PinnedKeys != null && !cfg.IsNativeFirmwareMode())
            {
                foreach (var pk in cfg.PinnedKeys)
                {
                    if (pk.Slot >= 0 && pk.Slot < 128)
                    {
                        Color baseCol = ParseHex(pk.Hex, Color.White);
                        pinnedMap[pk.Slot] = ScaleByPercent(baseCol, pk.GetBrightness());
                    }
                }
            }

            // Sobreposicao do indicador de SOCD (ex.: coracao vermelho ON / azul OFF)
            if (indicator != null && indicator.Enabled && socdState.HasValue && indicator.IndicatorSlots != null)
            {
                Color indBase = socdState.Value
                    ? ParseHex(indicator.ColorWhenOn, Color.Red)
                    : ParseHex(indicator.ColorWhenOff, Color.FromArgb(0, 100, 255));
                int indBright = socdState.Value ? indicator.BrightnessWhenOn : indicator.BrightnessWhenOff;
                Color indScaled = ScaleByPercent(indBase, indBright);
                foreach (int s in indicator.IndicatorSlots)
                {
                    if (s >= 0 && s < 128) pinnedMap[s] = indScaled;
                }
            }

            foreach (var k in KeyboardLayout.Mini60HeMax.Keys)
            {
                Color finalColor;
                Color pinned;
                if (pinnedMap.TryGetValue(k.Slot, out pinned))
                {
                    finalColor = pinned;
                }
                else if (modeType == LedLayerConfig.MODE_NATIVE)
                {
                    finalColor = ComputeNativePreviewColor(cfg, k, timeSec);
                }
                else if (modeType == LedLayerConfig.MODE_USB_LIVE)
                {
                    Color bgCol = ComputeBackgroundKeyColor(effect, k, c1, c2, timeSec * speed);
                    finalColor = ScaleByPercent(bgCol, bgBright);
                }
                else
                {
                    finalColor = ScaleByPercent(c1, bgBright);
                }

                outRgb512[k.Slot * 4] = (byte)k.Slot;
                outRgb512[k.Slot * 4 + 1] = ClampByte(finalColor.R * globalBright);
                outRgb512[k.Slot * 4 + 2] = ClampByte(finalColor.G * globalBright);
                outRgb512[k.Slot * 4 + 3] = ClampByte(finalColor.B * globalBright);
            }
        }

        private static Color ComputeNativePreviewColor(LedLayerConfig cfg, KeyCoord k, double timeSec)
        {
            double sp = (Math.Max(0, Math.Min(5, cfg.NativeSpeed)) + 1) * 0.45;
            double dir = cfg.NativeDirection == 1 ? -1.0 : 1.0;
            Color c1 = ParseHex(cfg.Color1, Color.FromArgb(0, 140, 255));
            int mode = cfg.NativeMode;

            if (mode == 1) return cfg.NativeRandomColor ? HsvToRgb(k.CenterX * 24.0, 1.0, 1.0) : c1;
            if (mode == 2)
            {
                double w = (Math.Sin(timeSec * sp * 2.0) + 1.0) * 0.5;
                Color baseC = cfg.NativeRandomColor ? HsvToRgb((timeSec * 30.0) % 360.0, 1.0, 1.0) : c1;
                return LerpColor(Color.Black, baseC, w);
            }
            if (mode == 4) return HsvToRgb(timeSec * sp * 45.0, 1.0, 1.0);
            // Ondas / efeitos dinamicos gerais
            double hue = (k.CenterX * 22.0 * dir + k.CenterY * 14.0 - timeSec * sp * 90.0 + mode * 15.0);
            if (!cfg.NativeRandomColor)
            {
                double wave = (Math.Sin(k.CenterX * 0.6 * dir - timeSec * sp * 2.5) + 1.0) * 0.5;
                return LerpColor(ScaleByPercent(c1, 20), c1, wave);
            }
            return HsvToRgb(hue, 1.0, 1.0);
        }

        private static Color ComputeBackgroundKeyColor(string effect, KeyCoord k, Color c1, Color c2, double t)
        {
            switch (effect)
            {
                case "RainbowWave":
                {
                    double hue = (k.CenterX * 22.0 + k.CenterY * 14.0 - t * 90.0);
                    return HsvToRgb(hue, 1.0, 1.0);
                }
                case "SpectrumCycle":
                {
                    return HsvToRgb(t * 45.0, 1.0, 1.0);
                }
                case "Breathing":
                {
                    double wave = (Math.Sin(t * 2.2) + 1.0) * 0.5;
                    bool hasC2 = (c2.R > 0 || c2.G > 0 || c2.B > 0);
                    return hasC2 ? LerpColor(c2, c1, wave) : LerpColor(Color.Black, c1, wave);
                }
                case "DualWave":
                {
                    double wave = (Math.Sin(k.CenterX * 0.55 + k.CenterY * 0.35 - t * 2.6) + 1.0) * 0.5;
                    return LerpColor(c1, c2, wave);
                }
                case "Rain":
                {
                    int col = (int)Math.Floor(k.CenterX);
                    double seed = ((col * 37 + 13) % 19) * 0.37;
                    double dropY = ((t * 3.0 + seed) % 7.5) - 1.5;
                    double dist = dropY - k.CenterY;
                    if (dist >= 0 && dist < 2.2)
                    {
                        double intensity = 1.0 - (dist / 2.2);
                        return LerpColor(c2, c1, intensity * intensity);
                    }
                    return Color.FromArgb(ClampByte(c2.R * 0.15), ClampByte(c2.G * 0.15), ClampByte(c2.B * 0.15));
                }
                case "Starlight":
                {
                    double phase = (k.Slot * 2.39996) + t * (1.2 + (k.Slot % 5) * 0.35);
                    double s = Math.Max(0.0, Math.Sin(phase));
                    double sparkle = Math.Pow(s, 6.0);
                    Color baseCol = Color.FromArgb(ClampByte(c2.R * 0.25), ClampByte(c2.G * 0.25), ClampByte(c2.B * 0.25));
                    return LerpColor(baseCol, c1, sparkle);
                }
                case "PulseCenter":
                {
                    double dx = k.CenterX - 7.5;
                    double dy = (k.CenterY - 2.5) * 1.4;
                    double dist = Math.Sqrt(dx * dx + dy * dy);
                    double wave = (Math.Sin(dist * 0.85 - t * 3.4) + 1.0) * 0.5;
                    return LerpColor(c2, c1, wave);
                }
                default:
                    return c1;
            }
        }
    }

    // Streamer em segundo plano em RAM (SOMENTE USB cabeado >= 65B via 0x32!)
    public class LiveLedStreamer : IDisposable
    {
        private readonly object _stateLock = new object();
        private readonly object _hidLock = new object();
        private AppConfig _appConfig;
        private LedLayerConfig _activeLayers;
        private SocdIndicatorConfig _indicator;
        private bool? _socdState;
        private Thread _thread;
        private volatile bool _running = false;
        private volatile bool _paused = false;

        private IntPtr _streamHandle = IntPtr.Zero;

        public void SetActiveState(AppConfig appConfig, LedLayerConfig layers, SocdIndicatorConfig indicator, bool? socdState)
        {
            lock (_stateLock)
            {
                _appConfig = appConfig;
                _activeLayers = layers != null ? layers.Clone() : null;
                _indicator = indicator;
                _socdState = socdState;
            }

            if (layers != null && layers.IsUsbLiveAnimated())
            {
                EnsureThreadStarted();
            }
            else
            {
                StopStreaming(clearHardwareStream: true);
            }
        }

        public void PauseForHidCommand()
        {
            _paused = true;
            Monitor.Enter(_hidLock);
            CloseHandleLocked();
            Thread.Sleep(25);
        }

        public void ResumeAfterHidCommand()
        {
            try { Monitor.Exit(_hidLock); } catch { }
            _paused = false;
        }

        private void CloseHandleLocked()
        {
            if (HidTransport.IsValidHandle(_streamHandle))
            {
                HidTransport.CloseStreamHandle(_streamHandle);
                _streamHandle = IntPtr.Zero;
            }
        }

        private void EnsureThreadStarted()
        {
            if (_running && _thread != null && _thread.IsAlive) return;
            _running = true;
            _thread = new Thread(StreamLoop) { IsBackground = true, Name = "AulaUsbLiveLedStreamer" };
            _thread.Start();
        }

        public void StopStreaming(bool clearHardwareStream)
        {
            _running = false;
            var t = _thread;
            if (t != null && t.IsAlive && Thread.CurrentThread != t)
            {
                try { t.Join(800); } catch { }
            }
            _thread = null;

            lock (_hidLock)
            {
                CloseHandleLocked();
                if (clearHardwareStream)
                {
                    AppConfig cfg;
                    lock (_stateLock) cfg = _appConfig;
                    if (cfg != null)
                    {
                        try
                        {
                            var dev = HidTransport.FindPrimaryDevice(cfg);
                            HidTransport.ClearLiveRgbStream(dev);
                        }
                        catch { }
                    }
                }
            }
        }

        private void StreamLoop()
        {
            var sw = Stopwatch.StartNew();
            byte[] frame = new byte[512];
            int reportLen = 0;
            int consecutiveErrors = 0;

            try
            {
                while (_running)
                {
                    if (_paused)
                    {
                        Thread.Sleep(50);
                        continue;
                    }

                    AppConfig cfg;
                    LedLayerConfig layers;
                    SocdIndicatorConfig indicator;
                    bool? socdState;
                    lock (_stateLock)
                    {
                        cfg = _appConfig;
                        layers = _activeLayers;
                        indicator = _indicator;
                        socdState = _socdState;
                    }

                    if (cfg == null || layers == null || !layers.IsUsbLiveAnimated())
                    {
                        Thread.Sleep(100);
                        continue;
                    }

                    bool sentOk = false;
                    bool skippedDongle = false;
                    lock (_hidLock)
                    {
                        if (_paused || !_running) continue;
                        try
                        {
                            if (!HidTransport.IsValidHandle(_streamHandle))
                            {
                                var dev = HidTransport.FindPrimaryDevice(cfg);
                                if (dev.OutputReportLength < 65)
                                {
                                    // Dongle 2.4GHz: nunca envia streaming -> standby silencioso
                                    skippedDongle = true;
                                }
                                else
                                {
                                    _streamHandle = HidTransport.OpenStreamHandle(dev);
                                    reportLen = dev.OutputReportLength;
                                }
                            }

                            if (!skippedDongle && HidTransport.IsValidHandle(_streamHandle))
                            {
                                LedEffectsRenderer.RenderFrame(layers, sw.Elapsed.TotalSeconds, frame, applyGlobalBrightness: true, indicator: indicator, socdState: socdState);
                                sentOk = HidTransport.SendUsbLiveRgbFrame(_streamHandle, reportLen, frame, KeyboardLayout.Mini60HeMax.SortedSlots);
                            }
                        }
                        catch
                        {
                            sentOk = false;
                        }

                        if (!sentOk && !skippedDongle)
                        {
                            CloseHandleLocked();
                        }
                    }

                    if (skippedDongle)
                    {
                        Thread.Sleep(1500);
                    }
                    else if (sentOk)
                    {
                        consecutiveErrors = 0;
                        Thread.Sleep(30);
                    }
                    else
                    {
                        consecutiveErrors++;
                        Thread.Sleep(consecutiveErrors > 3 ? 2500 : 600);
                    }
                }
            }
            finally
            {
                lock (_hidLock)
                {
                    CloseHandleLocked();
                }
            }
        }

        public void Dispose()
        {
            StopStreaming(clearHardwareStream: true);
        }
    }
}

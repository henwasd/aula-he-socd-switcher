using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AulaSocdSwitcher
{
    public class TrayApplication : ApplicationContext
    {
        private const string StartupRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupValueName = "AulaSocdSwitcher";

        private readonly string _baseDir;
        private readonly string _configPath;
        private readonly string _logPath;
        private AppConfig _config;

        private readonly NotifyIcon _notify;
        private readonly ToolStripMenuItem _itemStatus;
        private readonly ToolStripMenuItem _itemStartup;
        private readonly Timer _timer;

        private readonly Icon _iconNormal;
        private readonly Icon _iconCs2;
        private readonly Icon _iconWarn;

        private string _appliedMode = "";
        private DateTime _lastErrorAt = DateTime.MinValue;
        private bool _busy = false;

        public TrayApplication(string baseDir, AppConfig config)
        {
            _baseDir = baseDir;
            _configPath = Path.Combine(baseDir, "config.json");
            _logPath = Path.Combine(baseDir, "watcher.log");
            _config = config;

            _iconNormal = CreateCircleIcon(Color.FromArgb(231, 76, 60));   // Vermelho: Normal (SOCD ON)
            _iconCs2 = CreateCircleIcon(Color.FromArgb(46, 204, 113));     // Verde: CS2 (SOCD OFF)
            _iconWarn = CreateCircleIcon(Color.FromArgb(241, 196, 15));    // Amarelo: Aguardando

            var menu = new ContextMenuStrip();
            _itemStatus = new ToolStripMenuItem("Status: iniciando...") { Enabled = false };
            menu.Items.Add(_itemStatus);
            menu.Items.Add(new ToolStripSeparator());

            menu.Items.Add("Aplicar modo CS2 (SOCD OFF)", null, (s, e) => RunAsyncAction("cs2", "manual"));
            menu.Items.Add("Aplicar modo Normal (SOCD ON)", null, (s, e) => RunAsyncAction("default", "manual"));
            menu.Items.Add(new ToolStripSeparator());

            menu.Items.Add("Salvar perfil atual como Normal (SOCD ON)", null, (s, e) => RunCaptureProfile("normal"));
            menu.Items.Add("Salvar perfil atual como CS2 (SOCD OFF)", null, (s, e) => RunCaptureProfile("cs2"));
            menu.Items.Add("Verificar teclado e bateria", null, (s, e) => RunCheckStatus());
            menu.Items.Add(new ToolStripSeparator());

            _itemStartup = new ToolStripMenuItem("Iniciar com o Windows")
            {
                CheckOnClick = true,
                Checked = IsStartupEnabled()
            };
            _itemStartup.Click += (s, e) => ToggleStartup(_itemStartup.Checked);
            menu.Items.Add(_itemStartup);

            menu.Items.Add("Abrir pasta / config.json", null, (s, e) => Process.Start("explorer.exe", _baseDir));
            menu.Items.Add("Abrir watcher.log", null, (s, e) =>
            {
                if (!File.Exists(_logPath)) File.WriteAllText(_logPath, "");
                Process.Start("notepad.exe", _logPath);
            });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Sair", null, (s, e) => ExitApp());

            _notify = new NotifyIcon
            {
                Icon = _iconNormal,
                Text = "AULA HE SOCD Switcher",
                Visible = true,
                ContextMenuStrip = menu
            };

            if (IsTargetGameRunning())
            {
                Log("Iniciado com jogo alvo ja aberto - ira aplicar modo CS2 (SOCD OFF).");
                UpdateTray("Detectando CS2...", _iconWarn);
            }
            else
            {
                _appliedMode = "default";
                string profNote = ProfileManager.HasFullProfilePair(_baseDir) ? "Perfis completos" : "SOCD automatico";
                Log("Watcher iniciado (" + profNote + "). Aguardando " + string.Join(", ", _config.ProcessNames) + "...");
                UpdateTray("Normal (SOCD ON)", _iconNormal);
            }

            _timer = new Timer { Interval = _config.PollIntervalMs };
            _timer.Tick += OnTimerTick;
            _timer.Start();
        }

        private void OnTimerTick(object sender, EventArgs e)
        {
            if (_busy) return;
            string desired = IsTargetGameRunning() ? "cs2" : "default";
            if (desired == _appliedMode) return;
            if ((DateTime.Now - _lastErrorAt).TotalSeconds < 4) return;
            RunAsyncAction(desired, "auto");
        }

        private bool IsTargetGameRunning()
        {
            foreach (var name in _config.ProcessNames)
            {
                if (string.IsNullOrWhiteSpace(name)) continue;
                string clean = name.Trim();
                if (clean.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                    clean = clean.Substring(0, clean.Length - 4);
                try
                {
                    if (Process.GetProcessesByName(clean).Length > 0) return true;
                }
                catch { }
            }
            return false;
        }

        private void RunAsyncAction(string mode, string reason)
        {
            if (_busy) return;
            _busy = true;
            bool enableSocd = mode == "default";

            Task.Run(() =>
            {
                try
                {
                    var res = ProfileManager.ApplyMode(_config, _baseDir, enableSocd);
                    _appliedMode = mode;
                    _lastErrorAt = DateTime.MinValue;
                    Log(string.Format("OK ({0}) via {1}: {2} [{3}]", reason, res.Connection, enableSocd ? "Normal (SOCD ON)" : "CS2 (SOCD OFF)", res.AppliedBlocks));
                    BeginUi(() =>
                    {
                        if (enableSocd)
                            UpdateTray("Normal (SOCD ON)", _iconNormal, "AULA HE Switcher", "Modo Normal aplicado (SOCD LIGADO).");
                        else
                            UpdateTray("CS2 (SOCD OFF)", _iconCs2, "AULA HE Switcher", "CS2 detectado: modo CS2 aplicado (SOCD DESLIGADO).");
                    });
                }
                catch (Exception ex)
                {
                    _lastErrorAt = DateTime.Now;
                    Log("ERRO (" + reason + "): " + ex.Message);
                    BeginUi(() =>
                    {
                        UpdateTray("Aguardando teclado...", _iconWarn, reason == "manual" ? "AULA HE Switcher" : "", reason == "manual" ? "Erro: " + ex.Message : "");
                    });
                }
                finally
                {
                    _busy = false;
                }
            });
        }

        private void RunCaptureProfile(string name)
        {
            if (_busy) return;
            _busy = true;
            UpdateTray("Salvando perfil " + name + "...", _iconWarn);

            Task.Run(() =>
            {
                try
                {
                    var snap = ProfileManager.CaptureProfile(_config, _baseDir, name, includeCustomLed: true, includeRt: false);
                    Log(string.Format("Perfil '{0}' salvo ({1}): SOCD={2}, LED Mode={3}, RGB={4}", name, snap.Connection, snap.Summary.SocdEnabled, snap.Summary.LedMode, snap.Summary.Rgb));
                    BeginUi(() =>
                    {
                        UpdateTray(_appliedMode == "cs2" ? "CS2 (SOCD OFF)" : "Normal (SOCD ON)", _appliedMode == "cs2" ? _iconCs2 : _iconNormal,
                            "Perfil salvo!", string.Format("Perfil '{0}' capturado (SOCD={1}, RGB={2}).", name, snap.Summary.SocdEnabled ? "ON" : "OFF", snap.Summary.Rgb));
                    });
                }
                catch (Exception ex)
                {
                    Log("ERRO ao salvar perfil '" + name + "': " + ex.Message);
                    BeginUi(() => UpdateTray("Erro ao salvar", _iconWarn, "Erro ao salvar perfil", ex.Message));
                }
                finally
                {
                    _busy = false;
                }
            });
        }

        private void RunCheckStatus()
        {
            if (_busy) return;
            _busy = true;
            Task.Run(() =>
            {
                try
                {
                    var dev = HidProtocol.FindPrimaryDevice(_config);
                    var info = HidProtocol.GetDeviceInfo(dev, _config.ChunkDelayMs);
                    BeginUi(() =>
                    {
                        string msg = string.Format("{0}\nFirmware: {1} | Bateria: {2}%{3}",
                            info.ConnectionLabel, info.FirmwareVersion, info.BatteryPercent, info.Charging ? " (carregando)" : "");
                        UpdateTray(_appliedMode == "cs2" ? "CS2 (SOCD OFF)" : "Normal (SOCD ON)", _appliedMode == "cs2" ? _iconCs2 : _iconNormal, "Teclado conectado", msg);
                    });
                }
                catch (Exception ex)
                {
                    BeginUi(() => UpdateTray("Teclado indisponivel", _iconWarn, "Teclado indisponivel", ex.Message));
                }
                finally
                {
                    _busy = false;
                }
            });
        }

        private void UpdateTray(string statusText, Icon icon, string balloonTitle = "", string balloonText = "")
        {
            _itemStatus.Text = "Status: " + statusText;
            _notify.Icon = icon;
            string tip = "AULA HE - " + statusText;
            _notify.Text = tip.Length > 63 ? tip.Substring(0, 63) : tip;
            if (_config.ShowNotifications && !string.IsNullOrEmpty(balloonText))
            {
                _notify.BalloonTipTitle = balloonTitle;
                _notify.BalloonTipText = balloonText;
                _notify.ShowBalloonTip(2500);
            }
        }

        private void BeginUi(Action action)
        {
            if (_notify.ContextMenuStrip != null && _notify.ContextMenuStrip.IsHandleCreated)
                _notify.ContextMenuStrip.BeginInvoke(action);
            else
                action();
        }

        private bool IsStartupEnabled()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(StartupRegPath, false))
                    return key != null && key.GetValue(StartupValueName) != null;
            }
            catch { return false; }
        }

        private void ToggleStartup(bool enable)
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(StartupRegPath, true))
                {
                    if (key == null) return;
                    if (enable)
                        key.SetValue(StartupValueName, "\"" + Application.ExecutablePath + "\"");
                    else
                        key.DeleteValue(StartupValueName, false);
                }
                Log("Inicializacao com o Windows: " + (enable ? "ATIVADA" : "DESATIVADA"));
            }
            catch (Exception ex)
            {
                Log("Erro ao alterar inicializacao com o Windows: " + ex.Message);
            }
        }

        private void Log(string msg)
        {
            try
            {
                string line = string.Format("{0:yyyy-MM-dd HH:mm:ss} {1}{2}", DateTime.Now, msg, Environment.NewLine);
                File.AppendAllText(_logPath, line);
            }
            catch { }
        }

        private static Icon CreateCircleIcon(Color fill)
        {
            using (var bmp = new Bitmap(16, 16))
            using (var g = Graphics.FromImage(bmp))
            using (var brush = new SolidBrush(fill))
            using (var pen = new Pen(Color.FromArgb(220, 20, 20, 20), 1.2f))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                g.FillEllipse(brush, 1, 1, 13, 13);
                g.DrawEllipse(pen, 1, 1, 13, 13);
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        private void ExitApp()
        {
            _timer.Stop();
            _notify.Visible = false;
            _notify.Dispose();
            ExitThread();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Dispose();
                _notify.Visible = false;
                _notify.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}

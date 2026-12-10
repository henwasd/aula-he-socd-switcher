using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AulaSocdInstaller
{
    internal static class SetupProgram
    {
        private const string AppName = "AULA HE Control";
        private const string LegacyAppName = "AULA HE SOCD Switcher";
        private const string AppVersion = "2.0.0";
        private const string ExeName = "AulaSocdSwitcher.exe";
        private const string RunRegPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string UninstallRegPath = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\AulaSocdSwitcher";
        private const string StartupValueName = "AulaSocdSwitcher";

        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [STAThread]
        private static int Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            if (args != null && args.Length > 0)
            {
                string first = args[0].Trim().ToLowerInvariant();
                if (first == "--help" || first == "-h")
                {
                    AttachConsole(-1);
                    Console.WriteLine(AppName + " Installer v" + AppVersion);
                    Console.WriteLine("  (sem argumentos)  Abre o assistente grafico de instalacao");
                    Console.WriteLine("  --uninstall       Remove o aplicativo, atalhos e inicializacao automatica");
                    return 0;
                }
                if (first == "--uninstall")
                {
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    RunUninstallInteractive();
                    return 0;
                }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new InstallerForm());
            return 0;
        }

        public static string GetInstallDir()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(Path.Combine(localAppData, "Programs"), "AulaSocdSwitcher");
        }

        public static void StopRunningApp()
        {
            foreach (var p in Process.GetProcessesByName("AulaSocdSwitcher"))
            {
                try
                {
                    p.Kill();
                    p.WaitForExit(2000);
                }
                catch { }
                finally
                {
                    try { p.Dispose(); } catch { }
                }
            }
            Thread.Sleep(250);
        }

        public static void CreateShortcut(string shortcutPath, string targetPath, string arguments, string workingDir, string description)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) return;
            object shell = Activator.CreateInstance(shellType);
            try
            {
                object sc = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
                Type scType = sc.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, sc, new object[] { targetPath });
                if (!string.IsNullOrEmpty(arguments))
                    scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, sc, new object[] { arguments });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, sc, new object[] { workingDir });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, sc, new object[] { description });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, sc, null);
                Marshal.FinalReleaseComObject(sc);
            }
            finally
            {
                Marshal.FinalReleaseComObject(shell);
            }
        }

        public static void PerformInstall(string installDir, bool enableStartup, bool createDesktopShortcut, bool launchAfter)
        {
            StopRunningApp();
            Directory.CreateDirectory(installDir);

            string targetExe = Path.Combine(installDir, ExeName);
            using (Stream res = Assembly.GetExecutingAssembly().GetManifestResourceStream(ExeName))
            {
                if (res == null)
                    throw new Exception("Recurso embutido '" + ExeName + "' não encontrado no instalador.");
                using (FileStream fs = new FileStream(targetExe, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    res.CopyTo(fs);
                }
            }

            // Copia o proprio instalador como Uninstall.exe
            string uninstallExe = Path.Combine(installDir, "Uninstall.exe");
            string selfPath = Application.ExecutablePath;
            if (!string.Equals(selfPath, uninstallExe, StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(selfPath, uninstallExe, true);
            }

            // Remove atalho PowerShell legado se existir (para nao duplicar watcher)
            try
            {
                string legacyLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "AULA-MINI60HE-SOCD-Watcher.lnk");
                if (File.Exists(legacyLnk)) File.Delete(legacyLnk);
            }
            catch { }

            string startMenuDir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

            // Remove atalho v1.x antigo para nao duplicar
            try
            {
                string oldStartLnk = Path.Combine(startMenuDir, LegacyAppName + ".lnk");
                if (File.Exists(oldStartLnk)) File.Delete(oldStartLnk);
                string oldDesktopLnk = Path.Combine(desktopDir, LegacyAppName + ".lnk");
                if (File.Exists(oldDesktopLnk)) File.Delete(oldDesktopLnk);
            }
            catch { }

            // Atalho no Menu Iniciar
            string startMenuLnk = Path.Combine(startMenuDir, AppName + ".lnk");
            CreateShortcut(startMenuLnk, targetExe, "", installDir, "Central de controle completo (SOCD, LEDs, Atuação/RT, Teclas e Desempenho) para teclados AULA HE");

            // Atalho na Area de Trabalho (opcional)
            if (createDesktopShortcut)
            {
                string desktopLnk = Path.Combine(desktopDir, AppName + ".lnk");
                CreateShortcut(desktopLnk, targetExe, "", installDir, "Central de controle completo (SOCD, LEDs, Atuação/RT, Teclas e Desempenho) para teclados AULA HE");
            }

            // Inicializacao automatica com o Windows (minimizado na bandeja)
            using (var runKey = Registry.CurrentUser.CreateSubKey(RunRegPath))
            {
                if (runKey != null)
                {
                    if (enableStartup)
                        runKey.SetValue(StartupValueName, "\"" + targetExe + "\" --minimized");
                    else
                        runKey.DeleteValue(StartupValueName, false);
                }
            }

            // Registro em Aplicativos / Desinstalar Programas do Windows
            using (var unKey = Registry.CurrentUser.CreateSubKey(UninstallRegPath))
            {
                if (unKey != null)
                {
                    unKey.SetValue("DisplayName", AppName);
                    unKey.SetValue("DisplayVersion", AppVersion);
                    unKey.SetValue("Publisher", "henwasd");
                    unKey.SetValue("InstallLocation", installDir);
                    unKey.SetValue("DisplayIcon", targetExe);
                    unKey.SetValue("UninstallString", "\"" + uninstallExe + "\" --uninstall");
                    unKey.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    unKey.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }
            }

            if (launchAfter)
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = targetExe,
                    WorkingDirectory = installDir,
                    UseShellExecute = true
                });
            }
        }

        private static void RunUninstallInteractive()
        {
            var confirm = MessageBox.Show(
                "Deseja desinstalar o " + AppName + " e remover a inicialização automática?",
                "Desinstalar " + AppName,
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (confirm != DialogResult.Yes) return;

            StopRunningApp();

            try
            {
                using (var runKey = Registry.CurrentUser.OpenSubKey(RunRegPath, true))
                    if (runKey != null) runKey.DeleteValue(StartupValueName, false);
            }
            catch { }

            try { Registry.CurrentUser.DeleteSubKeyTree(UninstallRegPath, false); } catch { }

            string startMenuDir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            string desktopDir = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
            string[] shortcutPaths = new string[]
            {
                Path.Combine(startMenuDir, AppName + ".lnk"),
                Path.Combine(desktopDir, AppName + ".lnk"),
                Path.Combine(startMenuDir, LegacyAppName + ".lnk"),
                Path.Combine(desktopDir, LegacyAppName + ".lnk")
            };
            for (int i = 0; i < shortcutPaths.Length; i++)
            {
                try { if (File.Exists(shortcutPaths[i])) File.Delete(shortcutPaths[i]); } catch { }
            }

            string installDir = GetInstallDir();
            try
            {
                string exePath = Path.Combine(installDir, ExeName);
                if (File.Exists(exePath)) File.Delete(exePath);
            }
            catch { }

            // Agenda limpeza da propria pasta apos o fechamento do Uninstall.exe
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = "/C ping 127.0.0.1 -n 3 > nul & rd /S /Q \"" + installDir + "\"",
                    WindowStyle = ProcessWindowStyle.Hidden,
                    CreateNoWindow = true
                });
            }
            catch { }

            MessageBox.Show(AppName + " foi desinstalado com sucesso.", "Desinstalação concluída", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private class InstallerForm : Form
        {
            private static readonly Color Bg0Hard = Color.FromArgb(0x1D, 0x20, 0x21);
            private static readonly Color Bg0 = Color.FromArgb(0x28, 0x28, 0x28);
            private static readonly Color BgCard = Color.FromArgb(0x32, 0x30, 0x2F);
            private static readonly Color Bg1 = Color.FromArgb(0x3C, 0x38, 0x36);
            private static readonly Color Bg2 = Color.FromArgb(0x50, 0x49, 0x45);
            private static readonly Color Fg0 = Color.FromArgb(0xFB, 0xF1, 0xC7);
            private static readonly Color Fg1 = Color.FromArgb(0xEB, 0xDB, 0xB2);
            private static readonly Color Fg4 = Color.FromArgb(0xA8, 0x99, 0x84);
            private static readonly Color Orange = Color.FromArgb(0xFE, 0x80, 0x19);
            private static readonly Color OrangeDark = Color.FromArgb(0xD6, 0x5D, 0x0E);
            private static readonly Color Yellow = Color.FromArgb(0xFA, 0xBD, 0x2F);

            private readonly CheckBox _chkStartup;
            private readonly CheckBox _chkDesktop;
            private readonly CheckBox _chkLaunch;
            private readonly Button _btnInstall;
            private readonly float _dpiScale;

            private int S(int px) { return (int)Math.Round(px * _dpiScale); }

            public InstallerForm()
            {
                using (var g = CreateGraphics())
                    _dpiScale = Math.Max(1.0f, g.DpiX / 96f);

                Text = "Instalar " + AppName + " v" + AppVersion;
                AutoScaleMode = AutoScaleMode.None;
                ClientSize = new Size(S(486), S(320));
                StartPosition = FormStartPosition.CenterScreen;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false;
                MinimizeBox = false;
                BackColor = Bg0;
                ForeColor = Fg1;
                Font = new Font("Segoe UI", 9f);

                var banner = new Panel
                {
                    Location = new Point(0, 0),
                    Size = new Size(S(486), S(46)),
                    BackColor = Bg0Hard
                };
                banner.Paint += (s, e) =>
                {
                    using (var p = new Pen(Bg1))
                        e.Graphics.DrawLine(p, 0, banner.Height - 1, banner.Width, banner.Height - 1);
                };
                banner.Controls.Add(new Label
                {
                    Text = AppName + " v" + AppVersion,
                    Location = new Point(S(16), S(10)),
                    Size = new Size(S(454), S(26)),
                    ForeColor = Orange,
                    Font = new Font("Segoe UI", 12f, FontStyle.Bold),
                    TextAlign = ContentAlignment.MiddleLeft
                });
                Controls.Add(banner);

                var lblSub = new Label
                {
                    Text = "Central de controle para teclados magnéticos AULA / SONiX HE (2.4GHz e USB):\nPerfis, Automação SOCD, LEDs, Atuação / Rapid Trigger, Teclas e Desempenho.",
                    Location = new Point(S(16), S(56)),
                    Size = new Size(S(454), S(36)),
                    ForeColor = Fg4,
                    Font = new Font("Segoe UI", 8.5f)
                };
                Controls.Add(lblSub);

                var pnlDest = new Panel
                {
                    Location = new Point(S(16), S(98)),
                    Size = new Size(S(454), S(62)),
                    BackColor = BgCard
                };
                pnlDest.Paint += (s, e) =>
                {
                    using (var p = new Pen(Bg2))
                        e.Graphics.DrawRectangle(p, 0, 0, pnlDest.Width - 1, pnlDest.Height - 1);
                };
                pnlDest.Controls.Add(new Label
                {
                    Text = "Pasta de destino (perfis existentes serão preservados e migrados)",
                    Location = new Point(S(10), S(7)),
                    Size = new Size(S(434), S(18)),
                    ForeColor = Yellow,
                    Font = new Font("Segoe UI", 8.25f, FontStyle.Bold)
                });
                var txtPath = new TextBox
                {
                    Text = GetInstallDir(),
                    ReadOnly = true,
                    BorderStyle = BorderStyle.FixedSingle,
                    BackColor = Bg0Hard,
                    ForeColor = Fg0,
                    Location = new Point(S(10), S(29)),
                    Size = new Size(S(434), S(24))
                };
                pnlDest.Controls.Add(txtPath);
                Controls.Add(pnlDest);

                var pnlOpts = new Panel
                {
                    Location = new Point(S(16), S(168)),
                    Size = new Size(S(454), S(94)),
                    BackColor = BgCard
                };
                pnlOpts.Paint += (s, e) =>
                {
                    using (var p = new Pen(Bg2))
                        e.Graphics.DrawRectangle(p, 0, 0, pnlOpts.Width - 1, pnlOpts.Height - 1);
                };
                _chkStartup = new CheckBox
                {
                    Text = "Iniciar automaticamente com o Windows (minimizado na bandeja)",
                    Checked = true,
                    Location = new Point(S(12), S(12)),
                    AutoSize = true,
                    ForeColor = Fg1
                };
                _chkDesktop = new CheckBox
                {
                    Text = "Criar atalho na Área de Trabalho",
                    Checked = true,
                    Location = new Point(S(12), S(38)),
                    AutoSize = true,
                    ForeColor = Fg1
                };
                _chkLaunch = new CheckBox
                {
                    Text = "Abrir o aplicativo após concluir a instalação",
                    Checked = true,
                    Location = new Point(S(12), S(64)),
                    AutoSize = true,
                    ForeColor = Fg1
                };
                pnlOpts.Controls.Add(_chkStartup);
                pnlOpts.Controls.Add(_chkDesktop);
                pnlOpts.Controls.Add(_chkLaunch);
                Controls.Add(pnlOpts);

                _btnInstall = new Button
                {
                    Text = "Instalar",
                    Location = new Point(S(266), S(276)),
                    Size = new Size(S(108), S(32)),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = OrangeDark,
                    ForeColor = Fg0,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                _btnInstall.FlatAppearance.BorderColor = Orange;
                _btnInstall.FlatAppearance.MouseOverBackColor = Orange;
                _btnInstall.Click += OnInstallClick;

                var btnCancel = new Button
                {
                    Text = "Cancelar",
                    Location = new Point(S(382), S(276)),
                    Size = new Size(S(88), S(32)),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Bg1,
                    ForeColor = Fg1,
                    DialogResult = DialogResult.Cancel,
                    Cursor = Cursors.Hand
                };
                btnCancel.FlatAppearance.BorderColor = Bg2;

                Controls.Add(_btnInstall);
                Controls.Add(btnCancel);
                AcceptButton = _btnInstall;
                CancelButton = btnCancel;
            }

            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                try
                {
                    int v = 1;
                    if (DwmSetWindowAttribute(Handle, 20, ref v, sizeof(int)) != 0)
                        DwmSetWindowAttribute(Handle, 19, ref v, sizeof(int));
                }
                catch { }
            }

            private void OnInstallClick(object sender, EventArgs e)
            {
                _btnInstall.Enabled = false;
                _btnInstall.Text = "Instalando...";
                try
                {
                    PerformInstall(GetInstallDir(), _chkStartup.Checked, _chkDesktop.Checked, _chkLaunch.Checked);
                    MessageBox.Show(this,
                        AppName + " v" + AppVersion + " instalado com sucesso!\n\nDica: ao minimizar ou fechar a janela (X), o aplicativo continua ativo na bandeja do Windows.",
                        "Instalação concluída", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    Close();
                }
                catch (Exception ex)
                {
                    _btnInstall.Enabled = true;
                    _btnInstall.Text = "Instalar";
                    MessageBox.Show(this, "Erro durante a instalação:\n\n" + ex.Message, "Erro", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}

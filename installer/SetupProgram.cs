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
        private const string AppName = "AULA HE SOCD Switcher";
        private const string AppVersion = "1.2.0";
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

            // Atalho no Menu Iniciar
            string startMenuDir = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            string startMenuLnk = Path.Combine(startMenuDir, AppName + ".lnk");
            CreateShortcut(startMenuLnk, targetExe, "", installDir, "Alternador automático de SOCD e perfis para teclados AULA HE");

            // Atalho na Area de Trabalho (opcional)
            if (createDesktopShortcut)
            {
                string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk");
                CreateShortcut(desktopLnk, targetExe, "", installDir, "Alternador automático de SOCD e perfis para teclados AULA HE");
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

            string startMenuLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk");
            string desktopLnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk");
            try { if (File.Exists(startMenuLnk)) File.Delete(startMenuLnk); } catch { }
            try { if (File.Exists(desktopLnk)) File.Delete(desktopLnk); } catch { }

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
            private readonly CheckBox _chkStartup;
            private readonly CheckBox _chkDesktop;
            private readonly CheckBox _chkLaunch;
            private readonly Label _lblPath;
            private readonly Button _btnInstall;

            public InstallerForm()
            {
                Text = "Instalar " + AppName + " v" + AppVersion;
                Size = new Size(490, 320);
                StartPosition = FormStartPosition.CenterScreen;
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false;
                BackColor = Color.FromArgb(18, 21, 28);
                ForeColor = Color.FromArgb(240, 244, 250);
                Font = new Font("Segoe UI", 9.5f);

                var lblTitle = new Label
                {
                    Text = AppName + " v" + AppVersion,
                    Font = new Font("Segoe UI", 13.5f, FontStyle.Bold),
                    Location = new Point(22, 18),
                    AutoSize = true
                };
                var lblSub = new Label
                {
                    Text = "Alternador automático de SOCD e perfis via HID (2.4GHz e USB)\npara teclados magnéticos AULA / SONiX HE.",
                    ForeColor = Color.FromArgb(160, 172, 194),
                    Location = new Point(22, 50),
                    Size = new Size(430, 38)
                };

                _lblPath = new Label
                {
                    Text = "Pasta de instalação:\n" + GetInstallDir(),
                    ForeColor = Color.FromArgb(147, 197, 253),
                    Font = new Font("Segoe UI", 8.5f),
                    Location = new Point(22, 96),
                    Size = new Size(430, 36)
                };

                _chkStartup = new CheckBox
                {
                    Text = "Iniciar automaticamente com o Windows (minimizado na bandeja)",
                    Checked = true,
                    Location = new Point(22, 140),
                    AutoSize = true
                };
                _chkDesktop = new CheckBox
                {
                    Text = "Criar atalho na Área de Trabalho",
                    Checked = true,
                    Location = new Point(22, 168),
                    AutoSize = true
                };
                _chkLaunch = new CheckBox
                {
                    Text = "Abrir o aplicativo após a instalação",
                    Checked = true,
                    Location = new Point(22, 196),
                    AutoSize = true
                };

                _btnInstall = new Button
                {
                    Text = "Instalar",
                    Location = new Point(268, 234),
                    Size = new Size(100, 34),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(59, 130, 246),
                    ForeColor = Color.White,
                    Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                    Cursor = Cursors.Hand
                };
                _btnInstall.FlatAppearance.BorderSize = 0;
                _btnInstall.Click += OnInstallClick;

                var btnCancel = new Button
                {
                    Text = "Cancelar",
                    Location = new Point(376, 234),
                    Size = new Size(82, 34),
                    FlatStyle = FlatStyle.Flat,
                    BackColor = Color.FromArgb(42, 49, 66),
                    ForeColor = Color.White,
                    DialogResult = DialogResult.Cancel
                };
                btnCancel.FlatAppearance.BorderColor = Color.FromArgb(64, 74, 98);

                Controls.AddRange(new Control[] { lblTitle, lblSub, _lblPath, _chkStartup, _chkDesktop, _chkLaunch, _btnInstall, btnCancel });
                AcceptButton = _btnInstall;
                CancelButton = btnCancel;
            }

            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                try { int v = 1; DwmSetWindowAttribute(Handle, 20, ref v, sizeof(int)); } catch { }
            }

            private void OnInstallClick(object sender, EventArgs e)
            {
                _btnInstall.Enabled = false;
                _btnInstall.Text = "Instalando...";
                try
                {
                    PerformInstall(GetInstallDir(), _chkStartup.Checked, _chkDesktop.Checked, _chkLaunch.Checked);
                    MessageBox.Show(this,
                        AppName + " instalado com sucesso!\n\nDica: ao minimizar ou fechar a janela, o aplicativo vai direto para a bandeja do sistema (perto do relógio).",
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

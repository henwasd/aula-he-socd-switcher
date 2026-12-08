using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace AulaSocdSwitcher
{
    internal static class Program
    {
        private const string MutexName = @"Local\AulaHeSocdSwitcherExeMutex";
        private const string ShowUiEventName = @"Local\AulaHeSocdSwitcherShowUiEvent";

        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(int dwProcessId);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static int Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string configPath = Path.Combine(baseDir, "config.json");
            var config = AppConfig.LoadOrCreate(configPath);

            bool startMinimized = false;
            if (args != null && args.Length > 0)
            {
                string first = args[0].Trim().ToLowerInvariant();
                if (first == "--minimized" || first == "--tray")
                {
                    startMinimized = true;
                }
                else
                {
                    AttachConsole(-1);
                    return RunCli(args, config, baseDir);
                }
            }

            bool createdNew;
            using (var mutex = new Mutex(true, MutexName, out createdNew))
            using (var showEvent = new EventWaitHandle(false, EventResetMode.AutoReset, ShowUiEventName))
            {
                if (!createdNew)
                {
                    if (!startMinimized) showEvent.Set();
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm(baseDir, config, startMinimized, showEvent));
                GC.KeepAlive(mutex);
                return 0;
            }
        }

        private static int RunCli(string[] args, AppConfig config, string baseDir)
        {
            string cmd = args[0].Trim().ToLowerInvariant();
            try
            {
                switch (cmd)
                {
                    case "--help":
                    case "-h":
                        Console.WriteLine("AULA HE SOCD & Profile Switcher v1.2.0");
                        Console.WriteLine("Uso sem argumentos: abre a interface grafica e monitora as regras de processos.");
                        Console.WriteLine("Comandos CLI:");
                        Console.WriteLine("  --minimized    Inicia minimizado direto na bandeja do Windows");
                        Console.WriteLine("  --list         Lista teclados AULA/SONiX HE suportados conectados");
                        Console.WriteLine("  --status       Mostra conexao, firmware e bateria do teclado");
                        Console.WriteLine("  --cs2          Aplica modo CS2 / desliga SOCD agora");
                        Console.WriteLine("  --normal       Aplica modo Normal / liga SOCD agora");
                        Console.WriteLine("  --save-normal  Salva snapshot completo atual como profiles\\normal.json");
                        Console.WriteLine("  --save-cs2     Salva snapshot completo atual como profiles\\cs2.json");
                        return 0;

                    case "--list":
                        var devs = HidProtocol.FindSupportedDevices(config);
                        Console.WriteLine("Dispositivos suportados encontrados: " + devs.Count);
                        foreach (var d in devs)
                        {
                            Console.WriteLine("  VID=0x{0:X4} PID=0x{1:X4} UP=0x{2:X4} U=0x{3:X4} In={4} Out={5} Product='{6}'",
                                d.VendorId, d.ProductId, d.UsagePage, d.Usage, d.InputReportLength, d.OutputReportLength, d.Product);
                        }
                        return 0;

                    case "--status":
                        var dev = HidProtocol.FindPrimaryDevice(config);
                        var info = HidProtocol.GetDeviceInfo(dev, config.ChunkDelayMs);
                        Console.WriteLine("Conexao  : " + info.ConnectionLabel);
                        Console.WriteLine("VID/PID  : 0x{0:X4}:0x{1:X4}", info.VendorId, info.ProductId);
                        Console.WriteLine("Firmware : " + info.FirmwareVersion);
                        Console.WriteLine("Bateria  : {0}%{1}", info.BatteryPercent, info.Charging ? " (carregando)" : "");
                        return 0;

                    case "--cs2":
                        var rCs2 = ProfileManager.ApplyMode(config, baseDir, enableSocd: false);
                        Console.WriteLine("Modo CS2 aplicado via {0} [{1}]", rCs2.Connection, rCs2.AppliedBlocks);
                        return 0;

                    case "--normal":
                        var rNorm = ProfileManager.ApplyMode(config, baseDir, enableSocd: true);
                        Console.WriteLine("Modo Normal aplicado via {0} [{1}]", rNorm.Connection, rNorm.AppliedBlocks);
                        return 0;

                    case "--save-normal":
                        var sn = ProfileManager.CaptureProfile(config, baseDir, "normal", includeCustomLed: true, includeRt: false);
                        Console.WriteLine("Perfil normal salvo: SOCD={0}, LED Mode={1}, RGB={2}", sn.Summary.SocdEnabled, sn.Summary.LedMode, sn.Summary.Rgb);
                        return 0;

                    case "--save-cs2":
                        var sc = ProfileManager.CaptureProfile(config, baseDir, "cs2", includeCustomLed: true, includeRt: false);
                        Console.WriteLine("Perfil cs2 salvo: SOCD={0}, LED Mode={1}, RGB={2}", sc.Summary.SocdEnabled, sc.Summary.LedMode, sc.Summary.Rgb);
                        return 0;

                    default:
                        Console.Error.WriteLine("Comando desconhecido: " + cmd + " (use --help)");
                        return 1;
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("Erro: " + ex.Message);
                return 1;
            }
        }
    }
}

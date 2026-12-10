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
            LegacyMigrator.MigrateIfNeeded(baseDir, config);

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
                var queue = new DeviceCommandQueue(config, null);
                var profiles = new ProfileService(baseDir, config, queue);

                switch (cmd)
                {
                    case "--help":
                    case "-h":
                        Console.WriteLine("AULA HE Control v2.0.0");
                        Console.WriteLine("Uso sem argumentos: abre o Hub e monitora as regras de processos.");
                        Console.WriteLine("Comandos CLI:");
                        Console.WriteLine("  --minimized    Inicia minimizado direto na bandeja do Windows");
                        Console.WriteLine("  --list         Lista teclados AULA/SONiX HE suportados conectados");
                        Console.WriteLine("  --status       Mostra conexao, firmware e bateria do teclado");
                        Console.WriteLine("  --cs2          Desliga SOCD no perfil ativo (compativel v1.x)");
                        Console.WriteLine("  --normal       Liga SOCD no perfil ativo (compativel v1.x)");
                        Console.WriteLine("  --save-normal  Captura estado atual do teclado para o perfil Padrao");
                        return 0;

                    case "--list":
                        var devs = HidTransport.FindSupportedDevices(config);
                        Console.WriteLine("Dispositivos suportados encontrados: " + devs.Count);
                        foreach (var d in devs)
                        {
                            Console.WriteLine("  VID=0x{0:X4} PID=0x{1:X4} UP=0x{2:X4} U=0x{3:X4} In={4} Out={5} Product='{6}'",
                                d.VendorId, d.ProductId, d.UsagePage, d.Usage, d.InputReportLength, d.OutputReportLength, d.Product);
                        }
                        return 0;

                    case "--status":
                        var info = queue.Run(dev => AulaProtocol.GetDeviceInfo(dev, config.ChunkDelayMs));
                        Console.WriteLine("Conexao  : " + info.ConnectionLabel);
                        Console.WriteLine("VID/PID  : 0x{0:X4}:0x{1:X4}", info.VendorId, info.ProductId);
                        Console.WriteLine("Firmware : " + info.FirmwareVersion);
                        Console.WriteLine("Bateria  : {0}%{1}", info.BatteryPercent, info.Charging ? " (carregando)" : "");
                        return 0;

                    case "--cs2":
                    {
                        var active = profiles.GetActiveOrFirstProfile();
                        var res = profiles.ApplyEffectiveState(active, socdOn: false, forceLedWrite: true, forceKeyWrite: true);
                        Console.WriteLine("SOCD DESLIGADO em '{0}' via {1} [{2}]", res.ProfileName, res.Connection, res.AppliedBlocks);
                        return 0;
                    }

                    case "--normal":
                    {
                        var active = profiles.GetActiveOrFirstProfile();
                        var res = profiles.ApplyEffectiveState(active, socdOn: true, forceLedWrite: true, forceKeyWrite: true);
                        Console.WriteLine("SOCD LIGADO em '{0}' via {1} [{2}]", res.ProfileName, res.Connection, res.AppliedBlocks);
                        return 0;
                    }

                    case "--save-normal":
                    {
                        var p = profiles.CaptureFromKeyboard("padrao", "Padrão", includeRt: false);
                        Console.WriteLine("Perfil '{0}' salvo (SOCD={1}).", p.Name, p.DefaultSocdEnabled);
                        return 0;
                    }

                    case "--save-cs2":
                    {
                        var p = profiles.CaptureFromKeyboard("sem-socd", "Sem SOCD", includeRt: false);
                        Console.WriteLine("Perfil '{0}' salvo (SOCD={1}).", p.Name, p.DefaultSocdEnabled);
                        return 0;
                    }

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

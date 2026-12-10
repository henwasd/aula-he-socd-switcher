using System;

namespace AulaSocdSwitcher
{
    // Fila/Barreira UNICA serializada para TODO acesso HID ao teclado.
    // Garante no maximo 1 transacao por vez e pausa automaticamente o streamer USB antes de ler/gravar.
    public class DeviceCommandQueue
    {
        private readonly object _lock = new object();
        private readonly AppConfig _config;
        private readonly LiveLedStreamer _streamer;

        public DeviceCommandQueue(AppConfig config, LiveLedStreamer streamer)
        {
            _config = config;
            _streamer = streamer;
        }

        public AppConfig Config { get { return _config; } }
        public LiveLedStreamer Streamer { get { return _streamer; } }

        public T Run<T>(Func<HidInterfaceInfo, T> work)
        {
            lock (_lock)
            {
                if (_streamer != null) _streamer.PauseForHidCommand();
                try
                {
                    var dev = HidTransport.FindPrimaryDevice(_config);
                    return work(dev);
                }
                finally
                {
                    if (_streamer != null) _streamer.ResumeAfterHidCommand();
                }
            }
        }

        public void Run(Action<HidInterfaceInfo> work)
        {
            lock (_lock)
            {
                if (_streamer != null) _streamer.PauseForHidCommand();
                try
                {
                    var dev = HidTransport.FindPrimaryDevice(_config);
                    work(dev);
                }
                finally
                {
                    if (_streamer != null) _streamer.ResumeAfterHidCommand();
                }
            }
        }
    }
}

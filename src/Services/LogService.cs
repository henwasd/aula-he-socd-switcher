using System;
using System.IO;
using System.Text;

namespace AulaSocdSwitcher
{
    public class LogService
    {
        private readonly object _lock = new object();
        private readonly string _logPath;

        public LogService(string baseDir)
        {
            _logPath = Path.Combine(baseDir, "watcher.log");
        }

        public void Write(string msg)
        {
            lock (_lock)
            {
                try
                {
                    File.AppendAllText(
                        _logPath,
                        string.Format("{0:yyyy-MM-dd HH:mm:ss} {1}{2}", DateTime.Now, msg, Environment.NewLine),
                        new UTF8Encoding(false));
                }
                catch { }
            }
        }
    }
}

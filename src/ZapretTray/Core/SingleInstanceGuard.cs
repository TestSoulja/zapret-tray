using System;
using System.Threading;

namespace ZapretTray.Core
{
    /// <summary>Именованный мьютекс на пользовательскую сессию: второй экземпляр трея не запускается.</summary>
    public sealed class SingleInstanceGuard : IDisposable
    {
        public const string DefaultMutexName = @"Local\ZapretTray.SingleInstance.{B1F5B2F7-6E8B-4E44-9F1C-4A9C3D2C7A10}";

        private Mutex _mutex;
        private bool _owns;
        private bool _disposed;

        public bool IsOwner { get { return _owns; } }

        public SingleInstanceGuard() : this(DefaultMutexName) { }

        public SingleInstanceGuard(string name)
        {
            bool createdNew;
            _mutex = new Mutex(true, name, out createdNew);
            _owns = createdNew;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            try
            {
                if (_owns)
                {
                    try { _mutex.ReleaseMutex(); }
                    catch (ApplicationException) { }
                }
            }
            finally
            {
                _mutex.Dispose();
                _mutex = null;
            }
        }
    }
}

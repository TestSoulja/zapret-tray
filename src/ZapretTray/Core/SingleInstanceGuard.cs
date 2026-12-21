using System;
using System.Threading;

namespace ZapretTray.Core
{
    /// <summary>Передача single-instance мьютекса при self-update: освободить перед запуском нового exe и вернуть при откате.</summary>
    public interface ISingleInstanceLease
    {
        void Release();
        bool Reacquire();
    }

    /// <summary>
    /// Обёртка, вызывающая Release/Reacquire в потоке-владельце мьютекса (UI-поток):
    /// владение именованным мьютексом привязано к потоку, а self-update идёт в фоновом.
    /// </summary>
    public sealed class UiThreadLease : ISingleInstanceLease
    {
        private readonly ISingleInstanceLease _inner;
        private readonly SynchronizationContext _context;

        public UiThreadLease(ISingleInstanceLease inner, SynchronizationContext context)
        {
            if (inner == null) throw new ArgumentNullException("inner");
            _inner = inner;
            _context = context;
        }

        public void Release()
        {
            Invoke(delegate { _inner.Release(); });
        }

        public bool Reacquire()
        {
            bool result = false;
            Invoke(delegate { result = _inner.Reacquire(); });
            return result;
        }

        private void Invoke(Action action)
        {
            if (_context != null && !ReferenceEquals(SynchronizationContext.Current, _context))
                _context.Send(delegate { action(); }, null);
            else
                action();
        }
    }

    /// <summary>Именованный мьютекс на пользовательскую сессию: второй экземпляр трея не запускается.</summary>
    public sealed class SingleInstanceGuard : ISingleInstanceLease, IDisposable
    {
        public const string DefaultMutexName = @"Local\ZapretTray.SingleInstance.{B1F5B2F7-6E8B-4E44-9F1C-4A9C3D2C7A10}";

        private readonly string _name;
        private Mutex _mutex;
        private bool _owns;
        private bool _disposed;

        public bool IsOwner { get { return _owns; } }

        public SingleInstanceGuard() : this(DefaultMutexName) { }

        public SingleInstanceGuard(string name)
        {
            _name = string.IsNullOrEmpty(name) ? DefaultMutexName : name;
            bool createdNew;
            _mutex = new Mutex(true, _name, out createdNew);
            _owns = createdNew;
        }

        /// <summary>Освободить мьютекс перед передачей управления новому процессу (self-update).</summary>
        public void Release()
        {
            if (_disposed) return;
            ReleaseMutexOnly();
        }

        /// <summary>Повторно занять мьютекс после неудачной передачи управления. true — снова владелец.</summary>
        public bool Reacquire()
        {
            if (_disposed) return false;
            if (_owns) return true;
            ReleaseMutexOnly();
            try
            {
                bool createdNew;
                _mutex = new Mutex(true, _name, out createdNew);
                _owns = createdNew;
                return _owns;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void ReleaseMutexOnly()
        {
            if (_mutex == null) return;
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
                _owns = false;
                try { _mutex.Dispose(); }
                catch (Exception) { }
                _mutex = null;
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            ReleaseMutexOnly();
        }
    }
}

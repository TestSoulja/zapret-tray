using System;

namespace ZapretTray.Core
{
    /// <summary>
    /// 0.6.0: политика фоновых опросов. Когда окно статуса скрыто, нет активной операции
    /// и меню не открыто — опрос реже, только иконка/тултип; при открытом окне/операции/меню — 2 с.
    /// </summary>
    public static class BackgroundPolling
    {
        public const int ForegroundIntervalMs = 2000;
        public const int BackgroundIntervalMs = 10000;

        public static bool IsOperationActive(AppState state)
        {
            if (state == null) return false;
            return state.IsBusy || state.BusyKind != OperationKind.None || state.ChainRunning || state.AutoSelectRunning;
        }

        public static bool IsForeground(bool windowVisible, bool operationActive, bool menuOpen)
        {
            return windowVisible || operationActive || menuOpen;
        }

        public static bool IsForeground(bool windowVisible, AppState state, bool menuOpen)
        {
            return IsForeground(windowVisible, IsOperationActive(state), menuOpen);
        }

        public static int PollIntervalMs(bool windowVisible, bool operationActive, bool menuOpen)
        {
            return IsForeground(windowVisible, operationActive, menuOpen)
                ? ForegroundIntervalMs
                : BackgroundIntervalMs;
        }

        public static int PollIntervalMs(bool windowVisible, AppState state, bool menuOpen)
        {
            return PollIntervalMs(windowVisible, IsOperationActive(state), menuOpen);
        }
    }
}

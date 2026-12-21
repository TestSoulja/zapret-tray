using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace ZapretTray.Core
{
    /// <summary>
    /// 0.6.2: скрывает консольное окно ручного обхода (winws/winws2), не трогая окна службы и чужих процессов.
    /// Вызывается только с PID процесса, который трей/цепочка сами запустили и запомнили.
    /// </summary>
    public interface IConsoleWindowHider
    {
        int HideForProcess(int processId);
    }

    public sealed class ConsoleWindowHider : IConsoleWindowHider
    {
        public const string ConsoleClassName = "ConsoleWindowClass";
        public const string CascadiaClassName = "CASCADIA_HOSTING_WINDOW_CLASS";
        public const int SW_HIDE = 0;
        private const uint GW_OWNER = 4;

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        public static bool IsConsoleClass(string className)
        {
            if (string.IsNullOrEmpty(className)) return false;
            return string.Equals(className, ConsoleClassName, StringComparison.OrdinalIgnoreCase)
                || string.Equals(className, CascadiaClassName, StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsBypassProcessName(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string value = name.Trim();
            if (value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                value = value.Substring(0, value.Length - 4);
            return string.Equals(value, "winws", StringComparison.OrdinalIgnoreCase)
                || string.Equals(value, "winws2", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Находит top-level окна классов ConsoleWindowClass/CASCADIA_HOSTING_WINDOW_CLASS
        /// процесса processId (и их owned-окна) и скрывает их через ShowWindow(SW_HIDE).
        /// SW_HIDE убирает окно и кнопку с панели задач. Ошибки Win32 не пробрасываются.
        /// </summary>
        public int HideForProcess(int processId)
        {
            if (processId <= 0) return 0;
            List<IntPtr> all = new List<IntPtr>();
            List<IntPtr> roots = new List<IntPtr>();
            try
            {
                EnumWindows(delegate (IntPtr hWnd, IntPtr lParam)
                {
                    all.Add(hWnd);
                    if (GetProcessIdOf(hWnd) == processId && IsConsoleClass(ClassNameOf(hWnd))) roots.Add(hWnd);
                    return true;
                }, IntPtr.Zero);
            }
            catch (Exception)
            {
                return 0;
            }

            if (roots.Count == 0) return 0;
            int hidden = 0;
            for (int i = 0; i < all.Count; i++)
            {
                IntPtr hWnd = all[i];
                if (!roots.Contains(hWnd) && !IsOwnedByAny(hWnd, roots)) continue;
                try
                {
                    if (ShowWindow(hWnd, SW_HIDE)) hidden++;
                }
                catch (Exception)
                {
                    // Окно могло закрыться между EnumWindows и ShowWindow.
                }
            }
            return hidden;
        }

        private static int GetProcessIdOf(IntPtr hWnd)
        {
            uint pid;
            try
            {
                GetWindowThreadProcessId(hWnd, out pid);
            }
            catch (Exception)
            {
                return 0;
            }
            return unchecked((int)pid);
        }

        private static string ClassNameOf(IntPtr hWnd)
        {
            StringBuilder buffer = new StringBuilder(256);
            try
            {
                int length = GetClassName(hWnd, buffer, buffer.Capacity);
                if (length <= 0) return "";
                return buffer.ToString(0, length);
            }
            catch (Exception)
            {
                return "";
            }
        }

        private static bool IsOwnedByAny(IntPtr hWnd, List<IntPtr> roots)
        {
            IntPtr current = hWnd;
            for (int depth = 0; depth < 8; depth++)
            {
                IntPtr owner;
                try
                {
                    owner = GetWindow(current, GW_OWNER);
                }
                catch (Exception)
                {
                    return false;
                }
                if (owner == IntPtr.Zero) return false;
                if (roots.Contains(owner)) return true;
                current = owner;
            }
            return false;
        }
    }
}

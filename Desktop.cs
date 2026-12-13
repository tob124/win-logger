using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace Shiji
{
    internal static class NativeWindow
    {
        private const uint NoMoveSizeOrActivate = 0x1 | 0x2 | 0x10 | 0x200;
        private delegate bool EnumWindowsCallback(IntPtr window, IntPtr parameter);
        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")]
        private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsCallback callback, IntPtr parameter);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string caption);
        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr window, uint flags);
        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr window, uint command);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr window, StringBuilder name, int length);
        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y,
            int width, int height, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowStyle(IntPtr window, int index);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowStyle(IntPtr window, int index, IntPtr style);
        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr window, int command);
        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr window);
        public static bool IsInWindow(IntPtr window, IntPtr widget)
        {
            return window != IntPtr.Zero && (window == widget || GetAncestor(window, 2) == widget);
        }

        public static IntPtr GetOwner(IntPtr window)
        {
            return GetWindow(window, 4); // GW_OWNER
        }

        public static bool SetOwner(IntPtr window, IntPtr owner)
        {
            if (GetOwner(window) != owner)
                SetWindowStyle(window, -8, owner); // GWLP_HWNDPARENT on a top-level window
            return GetOwner(window) == owner;
        }

        public static IntPtr GetDesktopOwner()
        {
            IntPtr desktop = DesktopIconsHost();
            return IsDesktop(desktop) ? desktop : GetShellWindow();
        }

        public static bool IsDesktop(IntPtr window)
        {
            if (window == IntPtr.Zero) return false;
            if (window == GetShellWindow()) return true;
            var className = new StringBuilder(64);
            GetClassName(window, className, className.Capacity);
            return className.ToString() == "Progman" || className.ToString() == "WorkerW";
        }

        public static bool SetDesktopOrder(IntPtr widget, IntPtr externalForeground, bool lowering)
        {
            IntPtr foreground = GetForegroundWindow();
            if (IsInWindow(foreground, widget))
            {
                if (!lowering) return false;
                foreground = externalForeground;
            }

            IntPtr root = GetAncestor(foreground, 2);
            bool shellForeground = IsDesktop(root);
            IntPtr desktop = shellForeground ? root : DesktopIconsHost();
            if (desktop != IntPtr.Zero)
            {
                bool restored = shellForeground && IsIconic(widget);
                if (restored) ShowWindow(widget, 4);
                IntPtr aboveDesktop = GetWindow(desktop, 3);
                if (aboveDesktop == widget) return restored;
                bool wasBehindDesktop = shellForeground && IsBelow(widget, desktop);
                if (!SetWindowPos(widget, aboveDesktop, 0, 0, 0, 0, NoMoveSizeOrActivate))
                    SetWindowPos(widget, shellForeground ? IntPtr.Zero : new IntPtr(1), 0, 0, 0, 0, NoMoveSizeOrActivate);
                return restored || wasBehindDesktop;
            }
            SetWindowPos(widget, new IntPtr(1), 0, 0, 0, 0, NoMoveSizeOrActivate);
            return false;
        }

        private static bool IsBelow(IntPtr widget, IntPtr desktop)
        {
            for (IntPtr window = GetWindow(desktop, 2); window != IntPtr.Zero; window = GetWindow(window, 2))
                if (window == widget) return true;
            return false;
        }

        private static IntPtr DesktopIconsHost()
        {
            IntPtr iconsHost = IntPtr.Zero;
            EnumWindows(delegate(IntPtr window, IntPtr parameter)
            {
                if (FindWindowEx(window, IntPtr.Zero, "SHELLDLL_DefView", null) == IntPtr.Zero)
                    return true;
                iconsHost = window;
                return false;
            }, IntPtr.Zero);
            return iconsHost == IntPtr.Zero ? GetShellWindow() : iconsHost;
        }

    }
}

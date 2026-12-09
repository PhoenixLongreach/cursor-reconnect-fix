using System;
using System.Runtime.InteropServices;
using BepInEx;
using RoR2;
using UnityEngine;

namespace CursorReconnectFix
{
    [BepInPlugin("com.teamdoublesunrise.ror2.cursorreconnectfix", "Cursor Reconnect Fix", "1.0.1")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const float CheckInterval = 2f;
        private const uint CursorShowing = 1;
        private const int MaxHideAdjustments = 8;
        private static readonly int CursorInfoSize = Marshal.SizeOf<CursorInfo>();

        private float nextCheck;
        private int hideAdjustments;

        private void Awake()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer || Application.isBatchMode || IsRunningUnderWine())
                return;

            RoR2Application.onLateUpdate += CheckCursor;
        }

        private static bool IsRunningUnderWine()
        {
            // Proton runs the Windows player, but Wine's ntdll has this additional export.
            IntPtr ntdll = GetModuleHandle("ntdll.dll");
            return ntdll != IntPtr.Zero && GetProcAddress(ntdll, "wine_get_version") != IntPtr.Zero;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
                UndoHideAdjustments();
        }

        private void OnDestroy()
        {
            RoR2Application.onLateUpdate -= CheckCursor;
            UndoHideAdjustments();
        }

        private void CheckCursor()
        {
            if (!Application.isFocused || Cursor.visible)
            {
                UndoHideAdjustments();
                return;
            }

            float now = Time.realtimeSinceStartup;
            if (now < nextCheck)
                return;

            nextCheck = now + CheckInterval;

            var info = new CursorInfo { Size = CursorInfoSize };
            if (!GetCursorInfo(ref info))
            {
                UndoHideAdjustments();
                return;
            }

            bool pointerShowing = (info.Flags & CursorShowing) != 0 && info.Handle != IntPtr.Zero;
            if (!pointerShowing && hideAdjustments == 0)
                return;

            if (!IsInsideFocusedGameWindow(info.Position))
            {
                UndoHideAdjustments();
                return;
            }

            if (!pointerShowing)
                return;

            // Windows hides the pointer when its display count is negative.
            while (hideAdjustments < MaxHideAdjustments)
            {
                int displayCount = ShowCursor(false);
                hideAdjustments++;
                if (displayCount < 0)
                    break;
            }
        }

        private static bool IsInsideFocusedGameWindow(Point position)
        {
            IntPtr window = GetForegroundWindow();
            uint windowProcess;
            if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out windowProcess) == 0 ||
                windowProcess != GetCurrentProcessId())
                return false;

            Rect client;
            return GetClientRect(window, out client) && ScreenToClient(window, ref position) &&
                   client.Contains(position) && GetForegroundWindow() == window;
        }

        private void UndoHideAdjustments()
        {
            // Balance only the calls made by this plugin.
            while (hideAdjustments > 0)
            {
                ShowCursor(true);
                hideAdjustments--;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Point
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct Rect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;

            public bool Contains(Point point)
            {
                return point.X >= Left && point.X < Right && point.Y >= Top && point.Y < Bottom;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CursorInfo
        {
            public int Size;
            public uint Flags;
            public IntPtr Handle;
            public Point Position;
        }

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr window, out uint processId);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetClientRect(IntPtr window, out Rect rect);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ScreenToClient(IntPtr window, ref Point position);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorInfo(ref CursorInfo info);

        [DllImport("user32.dll")]
        private static extern int ShowCursor([MarshalAs(UnmanagedType.Bool)] bool show);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();

        [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern IntPtr GetModuleHandle(string moduleName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true,
            BestFitMapping = false, ThrowOnUnmappableChar = true)]
        private static extern IntPtr GetProcAddress(IntPtr module, [MarshalAs(UnmanagedType.LPStr)] string exportName);
    }
}

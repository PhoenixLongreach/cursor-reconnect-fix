using System;
using System.Runtime.InteropServices;
using BepInEx;
using RoR2;
using UnityEngine;

namespace CursorReconnectFix
{
    [BepInPlugin("com.teamdoublesunrise.ror2.cursorreconnectfix", "Cursor Reconnect Fix", "0.1.2")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const float CheckInterval = 0.1f;
        private const uint CursorShowing = 1;
        private const uint WmSetCursor = 0x0020;
        private const uint WmNcDestroy = 0x0082;
        private const int HitClient = 1;
        private static readonly int CursorInfoSize = Marshal.SizeOf(typeof(CursorInfo));

        private float nextCheck;
        private Rect appliedClip;
        private CursorLockMode appliedMode;
        private bool hidePointer;
        private IntPtr subclassedWindow;
        private WindowSubclass windowSubclass;

        private void Awake()
        {
            if (Application.platform == RuntimePlatform.WindowsPlayer && !Application.isBatchMode)
                RoR2Application.onLateUpdate += CheckCursor;
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus)
            {
                hidePointer = false;
                ReleaseClip();
            }
        }

        private void OnDestroy()
        {
            RoR2Application.onLateUpdate -= CheckCursor;
            RemoveCursorSubclass();
            ReleaseClip();
        }

        private void CheckCursor()
        {
            // Read the mode after RoR2 and other cursor mods have updated it.
            CursorLockMode mode = Cursor.lockState;
            bool focused = Application.isFocused;
            hidePointer = focused && !Cursor.visible;
            if (!focused || mode == CursorLockMode.None)
                ReleaseClip();

            float now = Time.realtimeSinceStartup;
            if (!focused || now < nextCheck)
                return;

            nextCheck = now + CheckInterval;

            IntPtr window = GetForegroundWindow();
            uint windowProcess;
            if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out windowProcess) == 0 ||
                windowProcess != GetCurrentProcessId())
            {
                ReleaseClip();
                return;
            }

            Rect client;
            var origin = new Point();
            if (!GetClientRect(window, out client) || client.Right <= 0 || client.Bottom <= 0 ||
                !ClientToScreen(window, ref origin))
                return;

            client.Left += origin.X;
            client.Right += origin.X;
            client.Top += origin.Y;
            client.Bottom += origin.Y;

            if (mode != CursorLockMode.None)
                RestoreClip(window, mode, client);

            var info = new CursorInfo { Size = CursorInfoSize };
            if (!hidePointer || !GetCursorInfo(ref info) || (info.Flags & CursorShowing) == 0 ||
                info.Handle == IntPtr.Zero || !client.Contains(info.Position) || GetForegroundWindow() != window)
                return;

            // The next mouse movement may select the desktop cursor again. Keep it hidden in the client area.
            EnsureCursorSubclass(window);
            SetCursor(IntPtr.Zero);
        }

        private void EnsureCursorSubclass(IntPtr window)
        {
            if (subclassedWindow == window)
                return;

            RemoveCursorSubclass();
            if (windowSubclass == null)
                windowSubclass = HandleWindowMessage;

            if (SetWindowSubclass(window, windowSubclass, UIntPtr.Zero, UIntPtr.Zero))
            {
                subclassedWindow = window;
                Logger.LogInfo("Restored Windows pointer hiding for the game window.");
            }
        }

        private IntPtr HandleWindowMessage(IntPtr window, uint message, UIntPtr wParam,
            IntPtr lParam, UIntPtr subclassId, UIntPtr referenceData)
        {
            if (message == WmSetCursor && hidePointer && (lParam.ToInt64() & 0xffff) == HitClient &&
                GetForegroundWindow() == window)
            {
                SetCursor(IntPtr.Zero);
                return new IntPtr(1);
            }

            if (message == WmNcDestroy)
                RemoveCursorSubclass();

            return DefSubclassProc(window, message, wParam, lParam);
        }

        private void RemoveCursorSubclass()
        {
            if (subclassedWindow == IntPtr.Zero)
                return;

            RemoveWindowSubclass(subclassedWindow, windowSubclass, UIntPtr.Zero);
            subclassedWindow = IntPtr.Zero;
        }

        private void RestoreClip(IntPtr window, CursorLockMode mode, Rect client)
        {
            Rect current;
            if (!GetClipCursor(out current))
                return;

            Rect expected = client;
            if (mode == CursorLockMode.Locked)
            {
                expected.Left = client.Left + (client.Right - client.Left) / 2;
                expected.Top = client.Top + (client.Bottom - client.Top) / 2;
                expected.Right = expected.Left + 1;
                expected.Bottom = expected.Top + 1;
            }

            // Unity's client coordinates can differ by a pixel from the Win32 clip.
            if (current.Matches(expected, 2) || GetForegroundWindow() != window)
                return;

            if (ClipCursor(ref expected))
            {
                if (appliedMode != mode || !appliedClip.Matches(expected, 0))
                    Logger.LogInfo("Restored Windows cursor confinement (" + mode + ").");

                appliedClip = expected;
                appliedMode = mode;
            }
        }

        private void ReleaseClip()
        {
            if (appliedMode == CursorLockMode.None)
                return;

            // The game or Windows may have already replaced our clip.
            Rect current;
            if (GetClipCursor(out current) && current.Matches(appliedClip, 0))
                ReleaseCursorClip(IntPtr.Zero);

            appliedMode = CursorLockMode.None;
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

            public bool Matches(Rect other, int tolerance)
            {
                return Math.Abs(Left - other.Left) <= tolerance && Math.Abs(Top - other.Top) <= tolerance &&
                       Math.Abs(Right - other.Right) <= tolerance && Math.Abs(Bottom - other.Bottom) <= tolerance;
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
        private static extern bool ClientToScreen(IntPtr window, ref Point point);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetClipCursor(out Rect rect);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ClipCursor(ref Rect rect);

        [DllImport("user32.dll", EntryPoint = "ClipCursor")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool ReleaseCursorClip(IntPtr rect);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetCursorInfo(ref CursorInfo info);

        [DllImport("user32.dll")]
        private static extern IntPtr SetCursor(IntPtr cursor);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        private delegate IntPtr WindowSubclass(IntPtr window, uint message, UIntPtr wParam,
            IntPtr lParam, UIntPtr subclassId, UIntPtr referenceData);

        [DllImport("comctl32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetWindowSubclass(IntPtr window, WindowSubclass callback,
            UIntPtr subclassId, UIntPtr referenceData);

        [DllImport("comctl32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool RemoveWindowSubclass(IntPtr window, WindowSubclass callback, UIntPtr subclassId);

        [DllImport("comctl32.dll")]
        private static extern IntPtr DefSubclassProc(IntPtr window, uint message, UIntPtr wParam, IntPtr lParam);
    }
}

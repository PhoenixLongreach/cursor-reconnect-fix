using System;
using System.Runtime.InteropServices;
using BepInEx;
using RoR2;
using UnityEngine;

namespace CursorReconnectFix
{
    [BepInPlugin("com.teamdoublesunrise.ror2.cursorreconnectfix", "Cursor Reconnect Fix", "0.1.4")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private const float CheckInterval = 0.1f;
        private const uint CursorShowing = 1;
        private const int MaxHideAdjustments = 8;
        private static readonly int CursorInfoSize = Marshal.SizeOf(typeof(CursorInfo));

        private float nextCheck;
        private Rect appliedClip;
        private CursorLockMode appliedMode;
        private int hideAdjustments;

        private void Awake()
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer || Application.isBatchMode)
                return;

            if (IsRunningUnderWine())
            {
                Logger.LogInfo("Cursor recovery is disabled under Wine and Proton.");
                return;
            }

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
            {
                ReleasePointer();
                ReleaseClip();
            }
        }

        private void OnDestroy()
        {
            RoR2Application.onLateUpdate -= CheckCursor;
            ReleasePointer();
            ReleaseClip();
        }

        private void CheckCursor()
        {
            // Read the mode after RoR2 and other cursor mods have updated it.
            CursorLockMode mode = Cursor.lockState;
            bool focused = Application.isFocused;
            bool hidePointer = focused && !Cursor.visible;
            if (!hidePointer)
                ReleasePointer();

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
                ReleasePointer();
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
            if (!hidePointer || !GetCursorInfo(ref info))
                return;

            if (!client.Contains(info.Position) || GetForegroundWindow() != window)
            {
                ReleasePointer();
                return;
            }

            if ((info.Flags & CursorShowing) == 0 || info.Handle == IntPtr.Zero ||
                hideAdjustments == MaxHideAdjustments)
                return;

            // Mouse movement can replace a cursor shape. A negative display count hides any shape.
            int previousAdjustments = hideAdjustments;
            int displayCount;
            do
            {
                displayCount = ShowCursor(false);
                hideAdjustments++;
            } while (displayCount >= 0 && hideAdjustments < MaxHideAdjustments);

            if (previousAdjustments == 0 || hideAdjustments == MaxHideAdjustments)
                Logger.LogInfo("Adjusted Windows cursor visibility (display count " + displayCount + ").");
        }

        private void ReleasePointer()
        {
            // Balance only the calls made by this plugin.
            while (hideAdjustments > 0)
            {
                ShowCursor(true);
                hideAdjustments--;
            }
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
        private static extern int ShowCursor([MarshalAs(UnmanagedType.Bool)] bool show);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentProcessId();

        [DllImport("kernel32.dll", EntryPoint = "GetModuleHandleW", CharSet = CharSet.Unicode, ExactSpelling = true)]
        private static extern IntPtr GetModuleHandle(string moduleName);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, ExactSpelling = true)]
        private static extern IntPtr GetProcAddress(IntPtr module, string exportName);
    }
}

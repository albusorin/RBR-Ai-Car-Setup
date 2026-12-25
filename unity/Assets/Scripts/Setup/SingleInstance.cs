#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
using System;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;

namespace RbrSetup.App
{
    /// <summary>
    /// Prevents running more than one copy of the app. Runs before the first scene loads: takes a
    /// named mutex, and if another instance already holds it, shows a message box and exits.
    /// </summary>
    public static class SingleInstance
    {
        private const string MutexName = @"Local\RbrSetupEditor.SingleInstance";

        // Held for the lifetime of the process so the mutex stays owned.
        private static Mutex _mutex;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);

        private const uint MB_OK = 0x0, MB_ICONINFORMATION = 0x40, MB_TOPMOST = 0x40000;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Check()
        {
            try
            {
                _mutex = new Mutex(true, MutexName, out bool createdNew);
                if (createdNew) return;
            }
            catch (Exception e)
            {
                Debug.LogWarning("Single-instance check failed: " + e.Message);
                return; // fail open: don't block the app if the check itself breaks
            }

            MessageBoxW(IntPtr.Zero,
                "RBR Setup Editor is already running.\n\nOnly one instance can be open at a time.",
                "RBR Setup Editor", MB_OK | MB_ICONINFORMATION | MB_TOPMOST);

            // Hard-terminate: a managed/Unity shutdown this early can hang with "Not responding".
            TerminateProcess(GetCurrentProcess(), 0);
        }

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("kernel32.dll")]
        private static extern bool TerminateProcess(IntPtr hProcess, uint exitCode);
    }
}
#endif

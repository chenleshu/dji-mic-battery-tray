using System;
using System.Runtime.InteropServices;
using System.Text;

namespace DjiMicBattery
{
    internal static class ChatterflyVoiceBridge
    {
        internal const string IpcWindowTitle = "__chatterfly_VoiceInputMessageIpcWnd__";
        internal const string VoiceBarWindowTitle = "VoiceBarWnd";
        private const uint WmCopyData = 0x004A;
        private const uint SmtoAbortIfHung = 0x0002;
        private const uint SmtoBlock = 0x0001;
        private const uint SendTimeoutMilliseconds = 1000;
        private const int ErrorFileNotFound = 2;

        internal static string BuildCommandPayload(bool stopRecording)
        {
            return stopRecording ? "3\n1\n" : "2\n1\n";
        }

        internal static bool IsRecording()
        {
            IntPtr voiceBar = FindWindowW(null, VoiceBarWindowTitle);
            return voiceBar != IntPtr.Zero && IsWindowVisible(voiceBar);
        }

        internal static bool Toggle(out bool stopRecording, out int errorCode)
        {
            stopRecording = false;
            errorCode = 0;

            IntPtr ipcWindow = FindWindowW(null, IpcWindowTitle);
            if (ipcWindow == IntPtr.Zero)
            {
                errorCode = ErrorFileNotFound;
                return false;
            }

            stopRecording = IsRecording();
            byte[] bytes = Encoding.ASCII.GetBytes(BuildCommandPayload(stopRecording));
            IntPtr buffer = Marshal.AllocHGlobal(bytes.Length);
            try
            {
                Marshal.Copy(bytes, 0, buffer, bytes.Length);
                CopyDataStruct copyData = new CopyDataStruct {
                    DataType = new UIntPtr(1),
                    ByteCount = (uint)bytes.Length,
                    DataPointer = buffer
                };
                UIntPtr result;
                IntPtr sent = SendMessageTimeoutW(
                    ipcWindow,
                    WmCopyData,
                    IntPtr.Zero,
                    ref copyData,
                    SmtoBlock | SmtoAbortIfHung,
                    SendTimeoutMilliseconds,
                    out result
                );
                if (sent == IntPtr.Zero)
                {
                    errorCode = Marshal.GetLastWin32Error();
                    return false;
                }
                return true;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct CopyDataStruct
        {
            public UIntPtr DataType;
            public uint ByteCount;
            public IntPtr DataPointer;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowW(string className, string windowName);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool IsWindowVisible(IntPtr window);

        [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr SendMessageTimeoutW(
            IntPtr window,
            uint message,
            IntPtr wParam,
            ref CopyDataStruct lParam,
            uint flags,
            uint timeout,
            out UIntPtr result
        );
    }
}

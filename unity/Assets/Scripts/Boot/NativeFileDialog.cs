using System;
using System.Runtime.InteropServices;

namespace Kunio.Client.Boot
{
    /// <summary>The Windows "Open file" dialog (comdlg32), for picking the ROM in the player and the editor.</summary>
    internal static class NativeFileDialog
    {
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct OpenFileName
        {
            public int structSize;
            public IntPtr owner;
            public IntPtr instance;
            public string filter;
            public string customFilter;
            public int maxCustomFilter;
            public int filterIndex;
            public IntPtr file;
            public int maxFile;
            public string fileTitle;
            public int maxFileTitle;
            public string initialDir;
            public string title;
            public int flags;
            public short fileOffset;
            public short fileExtension;
            public string defExt;
            public IntPtr custData;
            public IntPtr hook;
            public string templateName;
            public IntPtr reservedPtr;
            public int reservedInt;
            public int flagsEx;
        }

        [DllImport("comdlg32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool GetOpenFileNameW(ref OpenFileName ofn);

        private const int OfnFileMustExist = 0x00001000, OfnPathMustExist = 0x00000800, OfnNoChangeDir = 0x00000008;

        public static bool IsSupported => true;

        /// <summary>Returns the chosen path, or null when cancelled.</summary>
        public static string OpenNesFile(string initialDirectory)
        {
            const int size = 4096;
            IntPtr buffer = Marshal.AllocHGlobal(size * 2);
            try
            {
                Marshal.WriteInt16(buffer, 0);
                var ofn = new OpenFileName
                {
                    structSize = Marshal.SizeOf<OpenFileName>(),
                    filter = "NES ROM (*.nes)\0*.nes\0All files (*.*)\0*.*\0\0",
                    file = buffer,
                    maxFile = size,
                    initialDir = initialDirectory,
                    title = "Choose your Kunio-kun no Nekketsu Soccer League ROM",
                    flags = OfnFileMustExist | OfnPathMustExist | OfnNoChangeDir,
                };
                return GetOpenFileNameW(ref ofn) ? Marshal.PtrToStringUni(buffer) : null;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }
#else
        public static bool IsSupported => false;

        public static string OpenNesFile(string initialDirectory) => null;
#endif
    }
}

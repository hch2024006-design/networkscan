// SecretStore - mã hóa bí mật (Slack Bot Token) bằng Windows DPAPI, gắn với tài khoản Windows hiện tại.
// Gọi trực tiếp crypt32.dll nên không cần thêm tham chiếu System.Security.dll vào dự án / script biên dịch.
using System;
using System.Runtime.InteropServices;
using System.Text;

namespace HachihiNetworkScanner.Core
{
    public static class SecretStore
    {
        const string Prefix = "dpapi:";
        const int CRYPTPROTECT_UI_FORBIDDEN = 0x1;
        static readonly byte[] Entropy = Encoding.UTF8.GetBytes("HachihiNetworkScanner.Secret.v1");

        [StructLayout(LayoutKind.Sequential)]
        struct DataBlob
        {
            public int cbData;
            public IntPtr pbData;
        }

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool CryptProtectData(ref DataBlob pDataIn, string szDataDescr, ref DataBlob pOptionalEntropy,
            IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, out DataBlob pDataOut);

        [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        static extern bool CryptUnprotectData(ref DataBlob pDataIn, IntPtr ppszDataDescr, ref DataBlob pOptionalEntropy,
            IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, out DataBlob pDataOut);

        [DllImport("kernel32.dll")]
        static extern IntPtr LocalFree(IntPtr hMem);

        /// <summary>Mã hóa. Trả "" nếu đầu vào rỗng; trả null nếu không mã hóa được (khi đó KHÔNG được lưu dạng văn bản thuần).</summary>
        public static string Protect(string plain)
        {
            if (string.IsNullOrEmpty(plain)) return "";
            byte[] data = null;
            try
            {
                data = Encoding.UTF8.GetBytes(plain);
                byte[] enc = Crypt(data, true);
                return enc == null ? null : Prefix + Convert.ToBase64String(enc);
            }
            catch
            {
                return null;
            }
            finally
            {
                if (data != null) Array.Clear(data, 0, data.Length);
            }
        }

        /// <summary>Giải mã. Trả "" nếu rỗng, sai định dạng hoặc không giải mã được (ví dụ đổi tài khoản Windows).</summary>
        public static string Unprotect(string stored)
        {
            if (string.IsNullOrEmpty(stored) || !stored.StartsWith(Prefix, StringComparison.Ordinal)) return "";
            byte[] plain = null;
            try
            {
                byte[] enc = Convert.FromBase64String(stored.Substring(Prefix.Length));
                plain = Crypt(enc, false);
                return plain == null ? "" : Encoding.UTF8.GetString(plain);
            }
            catch
            {
                return "";
            }
            finally
            {
                if (plain != null) Array.Clear(plain, 0, plain.Length);
            }
        }

        static byte[] Crypt(byte[] input, bool protect)
        {
            DataBlob inBlob = new DataBlob();
            DataBlob entBlob = new DataBlob();
            DataBlob outBlob;
            IntPtr pIn = IntPtr.Zero, pEnt = IntPtr.Zero;
            try
            {
                pIn = Marshal.AllocHGlobal(Math.Max(1, input.Length));
                Marshal.Copy(input, 0, pIn, input.Length);
                inBlob.cbData = input.Length;
                inBlob.pbData = pIn;

                pEnt = Marshal.AllocHGlobal(Entropy.Length);
                Marshal.Copy(Entropy, 0, pEnt, Entropy.Length);
                entBlob.cbData = Entropy.Length;
                entBlob.pbData = pEnt;

                bool ok = protect
                    ? CryptProtectData(ref inBlob, "Hachihi", ref entBlob, IntPtr.Zero, IntPtr.Zero, CRYPTPROTECT_UI_FORBIDDEN, out outBlob)
                    : CryptUnprotectData(ref inBlob, IntPtr.Zero, ref entBlob, IntPtr.Zero, IntPtr.Zero, CRYPTPROTECT_UI_FORBIDDEN, out outBlob);
                if (!ok) return null;

                byte[] result = new byte[outBlob.cbData];
                Marshal.Copy(outBlob.pbData, result, 0, outBlob.cbData);
                LocalFree(outBlob.pbData);
                return result;
            }
            finally
            {
                if (pIn != IntPtr.Zero) Marshal.FreeHGlobal(pIn);
                if (pEnt != IntPtr.Zero) Marshal.FreeHGlobal(pEnt);
            }
        }
    }
}

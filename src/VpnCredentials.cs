using System.ComponentModel;
using System.Runtime.InteropServices;

namespace DesktopCommanderManager;

// Current-user Windows Credential Manager, isolated by installation path.
internal static class VpnCredentials
{
    const uint Generic=1, PersistLocalMachine=2;
    const int NotFound=1168;
    internal static string Target => "DesktopCommanderManager/L2TP/"+PerAppVpn.InstallationId;
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    struct Credential
    {
        internal uint Flags,Type;
        [MarshalAs(UnmanagedType.LPWStr)] internal string TargetName;
        internal IntPtr Comment;
        internal System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
        internal uint CredentialBlobSize;
        internal IntPtr CredentialBlob;
        internal uint Persist,AttributeCount;
        internal IntPtr Attributes,TargetAlias;
        [MarshalAs(UnmanagedType.LPWStr)] internal string UserName;
    }
    [DllImport("advapi32.dll",EntryPoint="CredWriteW",CharSet=CharSet.Unicode,SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool CredWrite(ref Credential credential,uint flags);
    [DllImport("advapi32.dll",EntryPoint="CredReadW",CharSet=CharSet.Unicode,SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool CredRead(string target,uint type,uint flags,out IntPtr credential);
    [DllImport("advapi32.dll",EntryPoint="CredDeleteW",CharSet=CharSet.Unicode,SetLastError=true)]
    [return:MarshalAs(UnmanagedType.Bool)]
    static extern bool CredDelete(string target,uint type,uint flags);
    [DllImport("advapi32.dll")] static extern void CredFree(IntPtr credential);
    internal static void Save(string username,string password)
    {
        PerAppVpn.ValidateCredentials(username,password);
        IntPtr blob=Marshal.StringToCoTaskMemUni(password);
        try
        {
            var item=new Credential {Type=Generic,TargetName=Target,UserName=username,CredentialBlob=blob,
                CredentialBlobSize=checked((uint)password.Length*2),Persist=PersistLocalMachine};
            if(!CredWrite(ref item,0))throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        finally {Marshal.ZeroFreeCoTaskMemUnicode(blob);}
    }
    internal static (string Username,string Password)? Read()
    {
        if(!CredRead(Target,Generic,0,out var pointer))
        {
            int error=Marshal.GetLastWin32Error();
            if(error==NotFound)return null;
            throw new Win32Exception(error);
        }
        try
        {
            var item=Marshal.PtrToStructure<Credential>(pointer);
            if(item.CredentialBlob==IntPtr.Zero || item.CredentialBlobSize==0 || item.CredentialBlobSize%2!=0 || item.CredentialBlobSize>512)
                throw new InvalidOperationException("Stored VPN credentials are invalid.");
            string secret=Marshal.PtrToStringUni(item.CredentialBlob,checked((int)item.CredentialBlobSize/2))??"";
            PerAppVpn.ValidateCredentials(item.UserName,secret);
            return (item.UserName,secret);
        }
        finally {CredFree(pointer);}
    }
    internal static void Forget()
    {
        if(!CredDelete(Target,Generic,0))
        {
            int error=Marshal.GetLastWin32Error();
            if(error!=NotFound)throw new Win32Exception(error);
        }
    }
}

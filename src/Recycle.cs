using System;
using System.IO;
using System.Runtime.InteropServices;
namespace RightClickUninstall
{
    // 仅允许带回收标志的 Shell 操作。拒绝永久删除回退。
    public static class Recycle
    {
        [ComImport,Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface Ops
        {
            void Advise();void Unadvise();void SetOperationFlags(uint flags);
            void SetProgressMessage();void SetProgressDialog();void SetProperties();void SetOwnerWindow();
            void ApplyPropertiesToItem();void ApplyPropertiesToItems();void RenameItem();void RenameItems();
            void MoveItem();void MoveItems();void CopyItem();void CopyItems();
            void DeleteItem(IntPtr item,[MarshalAs(UnmanagedType.Interface)] IGuard guard);
            void DeleteItems();void NewItem();void PerformOperations();
            void GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)]out bool aborted);
        }
        [ComVisible(true),Guid("04B0F1A7-9490-44BC-96E1-4296A31252E2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IGuard
        {
            void StartOperations();void FinishOperations(int hr);
            void PreRenameItem(uint f,IntPtr i,IntPtr n);void PostRenameItem(uint f,IntPtr i,IntPtr n,int hr,IntPtr r);
            void PreMoveItem(uint f,IntPtr i,IntPtr d,IntPtr n);void PostMoveItem(uint f,IntPtr i,IntPtr d,IntPtr n,int hr,IntPtr r);
            void PreCopyItem(uint f,IntPtr i,IntPtr d,IntPtr n);void PostCopyItem(uint f,IntPtr i,IntPtr d,IntPtr n,int hr,IntPtr r);
            [PreserveSig]int PreDeleteItem(uint flags,IntPtr item);
            void PostDeleteItem(uint flags,IntPtr item,int hr,IntPtr result);
            void PreNewItem(uint f,IntPtr d,IntPtr n);void PostNewItem(uint f,IntPtr d,IntPtr n,IntPtr t,uint a,int hr,IntPtr r);
            void UpdateProgress(uint total,uint done);void ResetTimer();void PauseTimer();void ResumeTimer();
        }
        [ComVisible(true),ClassInterface(ClassInterfaceType.None)]
        public sealed class Guard:IGuard
        {
            internal bool Done;
            public void StartOperations(){}public void FinishOperations(int hr){}
            public void PreRenameItem(uint f,IntPtr i,IntPtr n){}public void PostRenameItem(uint f,IntPtr i,IntPtr n,int hr,IntPtr r){}
            public void PreMoveItem(uint f,IntPtr i,IntPtr d,IntPtr n){}public void PostMoveItem(uint f,IntPtr i,IntPtr d,IntPtr n,int hr,IntPtr r){}
            public void PreCopyItem(uint f,IntPtr i,IntPtr d,IntPtr n){}public void PostCopyItem(uint f,IntPtr i,IntPtr d,IntPtr n,int hr,IntPtr r){}
            public int PreDeleteItem(uint flags,IntPtr item){return (flags&0x80)!=0?0:unchecked((int)0x80004004);}
            public void PostDeleteItem(uint flags,IntPtr item,int hr,IntPtr result){Done=hr>=0 && result!=IntPtr.Zero;}
            public void PreNewItem(uint f,IntPtr d,IntPtr n){}public void PostNewItem(uint f,IntPtr d,IntPtr n,IntPtr t,uint a,int hr,IntPtr r){}
            public void UpdateProgress(uint total,uint done){}public void ResetTimer(){}public void PauseTimer(){}public void ResumeTimer(){}
        }
        [DllImport("shell32.dll",CharSet=CharSet.Unicode,PreserveSig=false,ExactSpelling=true)]
        static extern void SHCreateItemFromParsingName(string path,IntPtr ctx,ref Guid iid,out IntPtr item);
        internal static void Send(string path)
        {
            Vault.Guard(path);
            if(!File.Exists(path) || new DriveInfo(Path.GetPathRoot(path)).DriveType!=DriveType.Fixed)throw new IOException();
            var op=(Ops)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("3AD05575-8857-4850-9277-11B85BDB8E09")));
            var iid=new Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE");
            IntPtr item=IntPtr.Zero;
            try
            {
                SHCreateItemFromParsingName(path,IntPtr.Zero,ref iid,out item);
                var guard=new Guard();
                // FOFX_RECYCLEONDELETE、FOF_WANTNUKEWARNING、FOF_NOERRORUI、FOF_SILENT
                op.SetOperationFlags(0x80000|0x4000|0x400|4|0x10);
                op.DeleteItem(item,guard);op.PerformOperations();
                bool aborted;op.GetAnyOperationsAborted(out aborted);
                if(aborted || !guard.Done || File.Exists(path))throw new IOException();
            }
            finally{if(item!=IntPtr.Zero)Marshal.Release(item);Marshal.ReleaseComObject(op);}
        }
    }
}

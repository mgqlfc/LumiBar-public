using System.Runtime.InteropServices;

namespace LumiBar;

// The managed System.Windows.Automation wrapper does not expose timeout controls.
// Keep this native client private to the browser probe's MTA worker.
internal sealed class BrowserAutomationClient:IDisposable
{
    private static readonly Guid AutomationClass=new("e22ad333-b25f-460c-83d0-0581107395c9"); // CUIAutomation8
    private static readonly Guid AutomationInterface=new("34723aff-0c9d-49d0-9896-7ab52df8cd8a"); // IUIAutomation2
    private nint _client;
    internal readonly ITreeWalker Walker;

    internal BrowserAutomationClient()
    {
        Marshal.ThrowExceptionForHR(CoCreateInstance(in AutomationClass,0,1,in AutomationInterface,out _client));
        try
        {
            // SDK UIAutomationClient.h vtable slots, including IUnknown.
            Marshal.ThrowExceptionForHR(Method<SetTimeout>(61)(_client,650)); // put_ConnectionTimeout
            Marshal.ThrowExceptionForHR(Method<SetTimeout>(63)(_client,650)); // put_TransactionTimeout
            Marshal.ThrowExceptionForHR(Method<GetWalker>(14)(_client,out Walker)); // get_ControlViewWalker
        }
        catch{Dispose();throw;}
    }

    internal IElement? Root(nint hwnd)
    {
        Marshal.ThrowExceptionForHR(Method<GetRoot>(6)(_client,hwnd,out var root)); // ElementFromHandle
        return root;
    }

    private T Method<T>(int slot) where T:Delegate=>
        Marshal.GetDelegateForFunctionPointer<T>(Marshal.ReadIntPtr(Marshal.ReadIntPtr(_client),slot*IntPtr.Size));

    public void Dispose()
    {
        var client=Interlocked.Exchange(ref _client,0);
        if(client==0)return;
        try{if(Walker!=null&&Marshal.IsComObject(Walker))Marshal.ReleaseComObject(Walker);}
        finally{Marshal.Release(client);}
    }

    [DllImport("ole32.dll")]
    private static extern int CoCreateInstance(in Guid clsid,nint outer,uint context,in Guid iid,out nint instance);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int SetTimeout(nint client,uint milliseconds);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetWalker(nint client,[MarshalAs(UnmanagedType.Interface)]out ITreeWalker walker);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int GetRoot(nint client,nint hwnd,[MarshalAs(UnmanagedType.Interface)]out IElement? root);

    [ComImport,Guid("4042c624-389c-4afc-a630-9df854a541fc"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ITreeWalker
    {
        IElement? GetParentElement(IElement element);
        IElement? GetFirstChildElement(IElement element);
        IElement? GetLastChildElement(IElement element);
        IElement? GetNextSiblingElement(IElement element);
    }

    [ComImport,Guid("d22108aa-8ac5-49a5-837b-37bbb3d7591e"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IElement
    {
        // The first seven entries precede GetCurrentPropertyValue in the SDK interface.
        void SetFocus();
        void GetRuntimeId();
        void FindFirst();
        void FindAll();
        void FindFirstBuildCache();
        void FindAllBuildCache();
        void BuildUpdatedCache();
        [return:MarshalAs(UnmanagedType.Struct)]
        object? GetCurrentPropertyValue(int property);
    }
}

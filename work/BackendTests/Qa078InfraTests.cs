using LumiBar;

internal static class Qa078InfraTests
{
    internal static void Run(Action<bool,string> check)
    {
        check(TaskbarBrokerPolicy.IsResidentComponent("LumiBar.TaskbarBridge.v6.dll"),"QA078 the shipped native broker is recognized as resident");
        check(TaskbarBrokerPolicy.IsResidentComponent(@"C:\runtime\LumiBar.TaskbarBridge.0123456789ABCDEFABCD.dll"),"QA078 a content-addressed resident broker prevents unsafe diagnostics reinitialization");
        check(!TaskbarBrokerPolicy.IsResidentComponent("LumiBar.TaskbarBridge.not-a-hash.dll")&&
            !TaskbarBrokerPolicy.IsResidentComponent("Other.TaskbarBridge.0123456789ABCDEFABCD.dll")&&
            !TaskbarBrokerPolicy.IsResidentComponent("LumiBar.TaskbarBridge.v6.dll.bak"),"QA078 unrelated native modules cannot masquerade as a resident broker");
    }
}

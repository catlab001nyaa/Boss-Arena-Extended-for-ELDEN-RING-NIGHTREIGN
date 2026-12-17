// NRForgeHost.dll: ME3 native initializer for NIGHTREIGN Boss Arena Extended.
// ME3 calls the unmanaged export "Start" (profile: [[natives]] initializer). Start loads the fixed
// file NRForge.dll from this DLL's own folder and calls NRForge.Session.Start(). No other file,
// path, type or method can be selected: names are literals, nothing is read from arguments,
// environment, network or registry. Reflection is used only because a managed DLL cannot be
// loaded by ME3 directly; the type is resolved from that one file.
.assembly extern mscorlib {}
.assembly NRForgeHost
{
 .custom instance void [mscorlib]System.Reflection.AssemblyTitleAttribute::.ctor(string) = {string('NRForgeHost - ME3 initializer for NRForge.dll (NIGHTREIGN Boss Arena Extended)')}
 .custom instance void [mscorlib]System.Reflection.AssemblyDescriptionAttribute::.ctor(string) = {string('Start export: loads NRForge.dll from the same folder and calls NRForge.Session.Start.')}
 .custom instance void [mscorlib]System.Reflection.AssemblyProductAttribute::.ctor(string) = {string('NIGHTREIGN Boss Arena Extended (offline mod)')}
 .custom instance void [mscorlib]System.Reflection.AssemblyInformationalVersionAttribute::.ctor(string) = {string('1.2.0 Ver03-009')}
 .ver 1:1:0:0
}
.module NRForgeHost.dll
.corflags 0x0
.class public auto ansi sealed Bridge extends [mscorlib]System.Object {
 .method public static void Start() cil managed {
  .export [1] as Start
  .maxstack 5
  call class [mscorlib]System.Reflection.Assembly [mscorlib]System.Reflection.Assembly::GetExecutingAssembly()
  callvirt instance string [mscorlib]System.Reflection.Assembly::get_Location()
  call string [mscorlib]System.IO.Path::GetDirectoryName(string)
  ldstr "NRForge.dll"
  call string [mscorlib]System.IO.Path::Combine(string,string)
  call class [mscorlib]System.Reflection.Assembly [mscorlib]System.Reflection.Assembly::LoadFrom(string)
  ldstr "NRForge.Session"
  callvirt instance class [mscorlib]System.Type [mscorlib]System.Reflection.Assembly::GetType(string)
  ldstr "Start"
  callvirt instance class [mscorlib]System.Reflection.MethodInfo [mscorlib]System.Type::GetMethod(string)
  ldnull
  ldnull
  callvirt instance object [mscorlib]System.Reflection.MethodBase::Invoke(object, object[])
  pop
  ret
 }
}

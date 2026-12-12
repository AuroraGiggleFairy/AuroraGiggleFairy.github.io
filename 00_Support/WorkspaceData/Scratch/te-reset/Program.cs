using ICSharpCode.Decompiler;
using ICSharpCode.Decompiler.CSharp;
using ICSharpCode.Decompiler.TypeSystem;

string dll = args[0];
string typeName = args[1];
string methodName = args.Length > 2 ? args[2] : null;
var decompiler = new CSharpDecompiler(dll, new DecompilerSettings());
ITypeDefinition type = decompiler.TypeSystem.FindType(new FullTypeName(typeName)).GetDefinition();
if (type == null)
{
    Console.Error.WriteLine("missing " + typeName);
    return;
}
foreach (IMethod method in type.Methods)
{
    if (methodName != null && method.Name != methodName)
        continue;
    if (method.MetadataToken.IsNil)
        continue;
    Console.WriteLine("// " + method.Name);
    Console.WriteLine(decompiler.DecompileAsString(method.MetadataToken));
    Console.WriteLine();
}

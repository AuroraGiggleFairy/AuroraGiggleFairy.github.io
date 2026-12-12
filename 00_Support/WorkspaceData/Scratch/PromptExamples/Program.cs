using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

var dll = args[0];
var wanted = new HashSet<string>(args.Skip(1));
using var fs = File.OpenRead(dll);
using var pe = new PEReader(fs);
var md = pe.GetMetadataReader();

string UserString(UserStringHandle handle)
{
    return md.GetUserString(handle);
}

foreach (var handle in md.MethodDefinitions)
{
    var method = md.GetMethodDefinition(handle);
    if (method.RelativeVirtualAddress == 0)
    {
        continue;
    }
    var body = pe.GetMethodBody(method.RelativeVirtualAddress);
    var il = body.GetILContent();
    for (int i = 0; i < il.Length - 4; i++)
    {
        if (il[i] != 0x72)
        {
            continue;
        }
        int token = il[i + 1] | (il[i + 2] << 8) | (il[i + 3] << 16) | (il[i + 4] << 24);
        if ((token & 0xFF000000) != 0x70000000)
        {
            continue;
        }
        string text;
        try
        {
            text = UserString(MetadataTokens.UserStringHandle(token & 0x00FFFFFF));
        }
        catch
        {
            continue;
        }
        bool hit = wanted.Contains(text);
        if (!hit)
        {
            foreach (var name in wanted)
            {
                if (text.Contains(name, StringComparison.Ordinal))
                {
                    hit = true;
                    break;
                }
            }
        }
        if (!hit)
        {
            continue;
        }
        var type = md.GetTypeDefinition(method.GetDeclaringType());
        var typeName = md.GetString(type.Name);
        var ns = md.GetString(type.Namespace);
        var methodName = md.GetString(method.Name);
        Console.WriteLine(text + " -> " + (string.IsNullOrEmpty(ns) ? typeName : ns + "." + typeName) + "." + methodName);
    }
}

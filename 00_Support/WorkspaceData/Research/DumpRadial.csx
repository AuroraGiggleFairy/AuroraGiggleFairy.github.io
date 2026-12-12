using System;
using System.Reflection;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.IO;
using System.Linq;

var path = @"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\Assembly-CSharp.dll";
using var fs = File.OpenRead(path);
using var pe = new PEReader(fs);
var md = pe.GetMetadataReader();

TypeDefinition? radial = null;
foreach (var typeHandle in md.TypeDefinitions)
{
    var type = md.GetTypeDefinition(typeHandle);
    var name = md.GetString(type.Name);
    if (name == "XUiC_Radial")
    {
        radial = type;
        break;
    }
}
if (radial == null) { Console.WriteLine("not found"); return; }

foreach (var methodHandle in radial.Value.GetMethods())
{
    var method = md.GetMethodDefinition(methodHandle);
    var name = md.GetString(method.Name);
    if (name != "handleActivatableItemCommand" && name != "SetActivatableItemData") continue;
    Console.WriteLine("=== " + name + " ===");
    var bodyBlock = pe.GetMethodBody(method.RelativeVirtualAddress);
    var il = bodyBlock.GetILContent();
    Console.WriteLine("IL bytes " + il.Length);
    int i = 0;
    while (i < il.Length)
    {
        byte op = il[i];
        if (op == 0xFE)
        {
            i += 2;
            continue;
        }
        if (op == 0x72) // ldstr
        {
            int token = BitConverter.ToInt32(il, i + 1);
            var handle = MetadataTokens.UserStringHandle(token);
            try { Console.WriteLine("ldstr " + md.GetUserString(handle)); } catch {}
            i += 5;
            continue;
        }
        if (op == 0x28 || op == 0x6F || op == 0x73 || op == 0x7B || op == 0x7E) // call, callvirt, newobj, ldfld, ldsfld
        {
            int token = BitConverter.ToInt32(il, i + 1);
            try
            {
                var mh = MetadataTokens.EntityHandle(token);
                if (mh.Kind == HandleKind.MemberReference)
                {
                    var mr = md.GetMemberReference((MemberReferenceHandle)mh);
                    Console.WriteLine("member " + md.GetString(mr.Name));
                }
                else if (mh.Kind == HandleKind.MethodDefinition)
                {
                    var md2 = md.GetMethodDefinition((MethodDefinitionHandle)mh);
                    Console.WriteLine("method " + md.GetString(md2.Name));
                }
                else if (mh.Kind == HandleKind.FieldDefinition)
                {
                    var fd = md.GetFieldDefinition((FieldDefinitionHandle)mh);
                    Console.WriteLine("field " + md.GetString(fd.Name));
                }
            }
            catch {}
            i += 5;
            continue;
        }
        i++;
    }
}

using System;
using System.IO;
using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;

class Program
{
    static readonly string[] OneByte =
    {
        "nop","break","ldarg.0","ldarg.1","ldarg.2","ldarg.3","ldloc.0","ldloc.1","ldloc.2","ldloc.3",
        "stloc.0","stloc.1","stloc.2","stloc.3","ldarg.s","ldarga.s","starg.s","ldloc.s","ldloca.s","stloc.s",
        "ldnull","ldc.i4.m1","ldc.i4.0","ldc.i4.1","ldc.i4.2","ldc.i4.3","ldc.i4.4","ldc.i4.5","ldc.i4.6","ldc.i4.7",
        "ldc.i4.8","ldc.i4.s","ldc.i4","ldc.i8","ldc.r4","ldc.r8","?","dup","pop","jmp",
        "call","calli","ret","br.s","brfalse.s","brtrue.s","beq.s","bge.s","bgt.s","ble.s",
        "blt.s","bne.un.s","bge.un.s","bgt.un.s","ble.un.s","blt.un.s","br","brfalse","brtrue","beq"
    };

    static void Main()
    {
        var path = @"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\Assembly-CSharp.dll";
        using var fs = File.OpenRead(path);
        using var pe = new PEReader(fs);
        var md = pe.GetMetadataReader();

        foreach (var typeHandle in md.TypeDefinitions)
        {
            var type = md.GetTypeDefinition(typeHandle);
            if (md.GetString(type.Name) != "XUiC_Radial") continue;

            foreach (var methodHandle in type.GetMethods())
            {
                var method = md.GetMethodDefinition(methodHandle);
                if (md.GetString(method.Name) != "SetActivatableItemData") continue;

                var il = pe.GetMethodBody(method.RelativeVirtualAddress).GetILContent().ToArray();
                int i = 0;
                while (i < il.Length)
                {
                    int start = i;
                    byte op = il[i++];
                    string name;
                    string extra = "";
                    if (op == 0xFE)
                    {
                        byte op2 = il[i++];
                        name = "fe." + op2.ToString("X2");
                    }
                    else
                    {
                        name = op < OneByte.Length ? OneByte[op] : op.ToString("X2");
                        if (op == 0x1F) extra = " " + (sbyte)il[i++];
                        else if (op == 0x20) { extra = " " + BitConverter.ToInt32(il, i); i += 4; }
                        else if (op is 0x0E or 0x11 or 0x13) extra = " " + il[i++];
                        else if (op is >= 0x2B and <= 0x37) extra = " " + (sbyte)il[i++];
                        else if (op == 0x28 || op == 0x6F || op == 0x73 || op == 0x7B || op == 0x7E || op == 0x6C || op == 0xD0)
                        {
                            int token = BitConverter.ToInt32(il, i); i += 4;
                            extra = " " + TokenName(md, token);
                        }
                        else if (op == 0x72)
                        {
                            int token = BitConverter.ToInt32(il, i); i += 4;
                            extra = " \"" + md.GetUserString(MetadataTokens.UserStringHandle(token)) + "\"";
                        }
                    }
                    Console.WriteLine($"{start:D3}: {name}{extra}");
                }
            }
        }
    }

    static string TokenName(MetadataReader md, int token)
    {
        try
        {
            var mh = MetadataTokens.EntityHandle(token);
            if (mh.Kind == HandleKind.MemberReference)
            {
                var mr = md.GetMemberReference((MemberReferenceHandle)mh);
                return md.GetString(mr.Name);
            }
            if (mh.Kind == HandleKind.MethodDefinition)
            {
                var m = md.GetMethodDefinition((MethodDefinitionHandle)mh);
                return md.GetString(m.Name);
            }
            if (mh.Kind == HandleKind.FieldDefinition)
            {
                var f = md.GetFieldDefinition((FieldDefinitionHandle)mh);
                return md.GetString(f.Name);
            }
            if (mh.Kind == HandleKind.TypeReference)
            {
                var t = md.GetTypeReference((TypeReferenceHandle)mh);
                return md.GetString(t.Name);
            }
            if (mh.Kind == HandleKind.TypeDefinition)
            {
                var t = md.GetTypeDefinition((TypeDefinitionHandle)mh);
                return md.GetString(t.Name);
            }
            if (mh.Kind == HandleKind.StandaloneSignature) return "sig";
            return mh.Kind + ":" + token.ToString("X8");
        }
        catch (Exception ex)
        {
            return "tok " + token.ToString("X8") + " " + ex.GetType().Name;
        }
    }
}

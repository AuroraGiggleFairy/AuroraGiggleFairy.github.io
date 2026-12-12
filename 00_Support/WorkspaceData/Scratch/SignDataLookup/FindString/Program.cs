using System.Reflection.Metadata;
using System.Reflection.Metadata.Ecma335;
using System.Reflection.PortableExecutable;
using System.Text;

var dll = args[0];
if (args.Length > 1 && args[1] == "--calls")
{
    FindCalls(dll, args[2]);
    return;
}
var needle = args.Length > 1 ? args[1] : "Failed to retrieve sign data";
var file = File.ReadAllBytes(dll);
var us = ReadUserStringHeap(file);
Console.WriteLine($"#US bytes: {us.Length}");
int raw = FindUtf16(file, needle);
Console.WriteLine($"file utf16 offset: 0x{raw:X}");
var offsets = new List<int>();
int pos = 1;
int lastStart = 0;
while (pos < us.Length)
{
    int start = pos;
    if (start > 0x6DC3C && lastStart < 0x6DC3C)
        Console.WriteLine($"skipped target. last=0x{lastStart:X} this=0x{start:X} posAfterLen will follow");
    lastStart = start;
    int len = ReadCompressed(us, ref pos);
    if (len <= 0 || pos + len > us.Length) break;
    if ((len & 1) == 1 && len >= needle.Length * 2)
    {
        var text = Encoding.Unicode.GetString(us, pos, len - 1);
        if (text.Contains(needle, StringComparison.Ordinal))
        {
            offsets.Add(start);
            Console.WriteLine($"US+0x{start:X} {text}");
        }
    }
    pos += len;
}

var tokens = offsets.Select(o => 0x70000000 | o).ToHashSet();
Console.WriteLine($"tokens: {tokens.Count}");

using var fs = File.OpenRead(dll);
using var pe = new PEReader(fs);
var md = pe.GetMetadataReader();
foreach (var handle in md.MethodDefinitions)
{
    var method = md.GetMethodDefinition(handle);
    if (method.RelativeVirtualAddress == 0) continue;
    MethodBodyBlock body;
    try { body = pe.GetMethodBody(method.RelativeVirtualAddress); }
    catch { continue; }
    var il = body.GetILReader();
    int n = il.RemainingBytes;
    var bytes = new byte[n];
    for (int b = 0; b < n; b++) bytes[b] = il.ReadByte();
    for (int i = 0; i < bytes.Length - 4; i++)
    {
        if (bytes[i] != 0x72) continue;
        int token = BitConverter.ToInt32(bytes, i + 1);
        if (!tokens.Contains(token)) continue;
        var type = md.GetTypeDefinition(method.GetDeclaringType());
        var typeName = md.GetString(type.Name);
        var ns = md.GetString(type.Namespace);
        var name = md.GetString(method.Name);
        Console.WriteLine($"{ns}.{typeName}::{name}");
    }
}

static void FindCalls(string dll, string typeAndMethod)
{
    var parts = typeAndMethod.Split("::");
    using var fs = File.OpenRead(dll);
    using var pe = new PEReader(fs);
    var md = pe.GetMetadataReader();
    int target = 0;
    foreach (var handle in md.MethodDefinitions)
    {
        var method = md.GetMethodDefinition(handle);
        var type = md.GetTypeDefinition(method.GetDeclaringType());
        if (md.GetString(type.Name) != parts[0]) continue;
        if (md.GetString(method.Name) != parts[1]) continue;
        target = MetadataTokens.GetToken(handle);
        Console.WriteLine($"target 0x{target:X8}");
        break;
    }
    if (target == 0)
    {
        Console.WriteLine("method not found");
        return;
    }
    foreach (var handle in md.MethodDefinitions)
    {
        var method = md.GetMethodDefinition(handle);
        if (method.RelativeVirtualAddress == 0) continue;
        MethodBodyBlock body;
        try { body = pe.GetMethodBody(method.RelativeVirtualAddress); }
        catch { continue; }
        var il = body.GetILReader();
        int n = il.RemainingBytes;
        var bytes = new byte[n];
        for (int b = 0; b < n; b++) bytes[b] = il.ReadByte();
        for (int i = 0; i < bytes.Length - 4; i++)
        {
            byte op = bytes[i];
            if (op != 0x28 && op != 0x6F && op != 0x73) continue;
            int token = BitConverter.ToInt32(bytes, i + 1);
            if (token != target) continue;
            var type = md.GetTypeDefinition(method.GetDeclaringType());
            Console.WriteLine($"{md.GetString(type.Namespace)}.{md.GetString(type.Name)}::{md.GetString(method.Name)} op=0x{op:X2}");
        }
    }
}

static int ReadCompressed(byte[] data, ref int pos)
{
    if (pos >= data.Length) return 0;
    byte b = data[pos++];
    if ((b & 0x80) == 0) return b;
    if ((b & 0xC0) == 0x80)
    {
        if (pos >= data.Length) return 0;
        return ((b & 0x3F) << 8) | data[pos++];
    }
    if (pos + 2 >= data.Length) return 0;
    return ((b & 0x1F) << 24) | (data[pos++] << 16) | (data[pos++] << 8) | data[pos++];
}

static byte[] ReadUserStringHeap(byte[] file)
{
    int metaOff = FindAscii(file, "BSJB");
    if (metaOff < 0) throw new InvalidOperationException("metadata root not found");
    int verLen = BitConverter.ToInt32(file, metaOff + 12);
    int streamCountOff = metaOff + 16 + Align4(verLen) + 2;
    int streams = BitConverter.ToUInt16(file, streamCountOff);
    int p = streamCountOff + 2;
    for (int i = 0; i < streams; i++)
    {
        int offset = BitConverter.ToInt32(file, p);
        int size = BitConverter.ToInt32(file, p + 4);
        int nameStart = p + 8;
        int nameEnd = nameStart;
        while (file[nameEnd] != 0) nameEnd++;
        var name = Encoding.ASCII.GetString(file, nameStart, nameEnd - nameStart);
        p = Align4(nameEnd + 1);
        if (name == "#US")
        {
            Console.WriteLine($"#US file 0x{metaOff + offset:X} size 0x{size:X}");
            var heap = new byte[size];
            Buffer.BlockCopy(file, metaOff + offset, heap, 0, size);
            return heap;
        }
    }
    throw new InvalidOperationException("#US heap not found");
}

static int Align4(int n) => (n + 3) & ~3;

static int FindUtf16(byte[] file, string text)
{
    var pat = Encoding.Unicode.GetBytes(text);
    for (int i = 0; i <= file.Length - pat.Length; i++)
    {
        bool ok = true;
        for (int j = 0; j < pat.Length; j++)
        {
            if (file[i + j] != pat[j]) { ok = false; break; }
        }
        if (ok) return i;
    }
    return -1;
}

static int FindAscii(byte[] file, string text)
{
    var pat = Encoding.ASCII.GetBytes(text);
    for (int i = 0; i <= file.Length - pat.Length; i++)
    {
        bool ok = true;
        for (int j = 0; j < pat.Length; j++)
        {
            if (file[i + j] != pat[j]) { ok = false; break; }
        }
        if (ok) return i;
    }
    return -1;
}

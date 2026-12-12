using System.Reflection.Metadata;
using System.Reflection.PortableExecutable;
var path = args[0];
using var fs = File.OpenRead(path);
using var pe = new PEReader(fs);
var reader = pe.GetMetadataReader();
foreach (var h in reader.TypeDefinitions)
{
    var name = reader.GetString(reader.GetTypeDefinition(h).Name);
    if (name.Contains("DewCollector") || name.Contains("CollectorMod") || name.Contains("WorkstationTool"))
        Console.WriteLine(name);
}

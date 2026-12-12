using dnlib.DotNet;
using dnlib.DotNet.Emit;
var mod = ModuleDefMD.Load(@"C:\Program Files (x86)\Steam\steamapps\common\7 Days To Die\7DaysToDie_Data\Managed\Assembly-CSharp.dll");
var type = mod.Types.First(t => t.Name == "ChunkCluster" && t.Methods.Any(m => m.Name == ".cctor"));
var method = type.Methods.First(m => m.Name == ".cctor");
foreach (var ins in method.Body.Instructions)
{
    var op = ins.Operand?.ToString() ?? "";
    if (ins.OpCode == OpCodes.Ldstr || ins.OpCode.Name.StartsWith("ldc") || op.Contains("Layer") || op.Contains("Add"))
        Console.WriteLine(ins.OpCode + " " + ins.Operand);
}
